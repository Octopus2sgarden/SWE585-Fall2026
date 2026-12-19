// ORIGIN - the only component the scene needs. Creates the persistent systems, builds the cube,
// and runs the three "camera stories": main menu (orbit outside), play (first person) and the
// ending (camera pulls back out of the exit door to show the cube from outside).
using System.Collections;
using Origin.Audio;
using Origin.Core;
using Origin.Player;
using Origin.Profiling;
using Origin.UI;
using Origin.World;
using UnityEngine;

namespace Origin.Game
{
    public class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        [Header("Level (optional - the designed 3x3x3 layout is used when empty)")]
        public CubeLayout layoutAsset;
        [Tooltip("Music box melody looping from the start room. Off: playtest found it took the tension away.")]
        public bool playMusicBox = false;

        [Header("Art: materials, light colours, paintings, sounds and props (optional)")]
        [Tooltip("ORIGIN > Setup Project creates Assets/ORIGIN_Content/OriginTheme.asset. Empty: everything is built in code.")]
        public OriginTheme theme;

        [Header("Older single sound slots (the theme's sound slots win)")]
        public AudioClip musicBoxClip;
        public AudioClip whisperClip;
        public AudioClip chimeClip;
        public AudioClip windClip;

        public Camera Cam { get; private set; }
        public CubeWorld World { get; private set; }
        public RotationController Rotation { get; private set; }
        public VisibilityCuller Culler { get; private set; }

        GameObject worldRoot;
        Light moon;
        GameManager gm;
        GameUI ui;
        AudioDirector audioDirector;
        Coroutine cameraStory;

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = -1;
            Settings.Load();
            MaterialLibrary.Theme = theme;
            MaterialLibrary.Clear();
            ProceduralAudio.ClearOverrides();
            ProceduralAudio.Override(Sfx.MusicBox, musicBoxClip);
            ProceduralAudio.Override(Sfx.Whisper, whisperClip);
            ProceduralAudio.Override(Sfx.Chime, chimeClip);
            ProceduralAudio.Override(Sfx.Wind, windClip);
            if (theme != null)
                foreach (Sfx s in System.Enum.GetValues(typeof(Sfx))) ProceduralAudio.Override(s, theme.Clip(s));
            // Synthesize every clip now: generating the rumble on the first turn caused a visible hitch.
            foreach (Sfx s in System.Enum.GetValues(typeof(Sfx))) ProceduralAudio.Get(s);

            Cam = Camera.main;
            if (Cam == null)
            {
                var cg = new GameObject("Main Camera") { tag = "MainCamera" };
                Cam = cg.AddComponent<Camera>();
            }
            if (Cam.GetComponent<AudioListener>() == null) Cam.gameObject.AddComponent<AudioListener>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Color.black;
            Cam.farClipPlane = 400f;

            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) l.gameObject.SetActive(false); // template sun

            var mg = new GameObject("Moon");
            mg.transform.SetParent(transform, false);
            mg.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            moon = mg.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.7f, 0.78f, 0.95f);
            moon.intensity = 0.9f;
            moon.shadows = LightShadows.Soft;

            gm = gameObject.AddComponent<GameManager>();
            gameObject.AddComponent<NoteManager>();
            ui = gameObject.AddComponent<GameUI>();
            gameObject.AddComponent<DemoDirector>();
            audioDirector = gameObject.AddComponent<AudioDirector>();
            gameObject.AddComponent<PerfLogger>();
            gameObject.AddComponent<BenchmarkRunner>();
            gameObject.AddComponent<DebugMenu>();
        }

        void Start() => ReturnToMenu();

        LayoutData GameLayout()
        {
            if (layoutAsset == null) return DefaultLayouts.Origin3();
            var d = layoutAsset.data;
            // A broken or half-imported layout asset (e.g. after replacing the scripts) must not break the game.
            string problem = null;
            if (d == null || d.rooms == null || d.rooms.Count == 0 || d.routine == null || d.routine.Count == 0) problem = "it is empty";
            else
            {
                try { new CubeGrid(d); }
                catch (System.Exception e) { problem = e.Message; }
            }
            if (problem != null)
            {
                Debug.LogWarning($"[ORIGIN] Layout asset '{layoutAsset.name}' cannot be used ({problem}). Using the built-in Origin layout. " +
                                 "Fix: delete Assets/ORIGIN/Layouts and run ORIGIN > Setup Project again.");
                return DefaultLayouts.Origin3();
            }
            // Assets created before the easier tuning still hold 30 s turns / 8 s rhythm doors.
            if (d.rotationInterval >= 30f && d.rhythmOpenSeconds <= 8f)
            {
                d.rotationInterval = 18f;
                d.rhythmOpenSeconds = 14f;
                Debug.Log("[ORIGIN] Layout asset used the old timings; using 18 s turns and 14 s rhythm doors.");
            }
            return d;
        }

        void SubscribePersistent()
        {
            GameEvents.ClearAll();
            gm.Subscribe();
            ui.Subscribe();
            audioDirector.Subscribe();
            GetComponent<PerfLogger>().Subscribe();
            GameEvents.OnStateChanged += OnStateChanged;
        }

        /// <summary>Destroys the current cube and builds a new one from a layout.</summary>
        public CubeWorld BuildWorld(LayoutData layout)
        {
            if (cameraStory != null) { StopCoroutine(cameraStory); cameraStory = null; }
            Cam.transform.SetParent(null, true);
            var flyPath = Cam.GetComponent<ScriptedCameraPath>();
            if (flyPath != null) Destroy(flyPath);
            if (worldRoot != null) Destroy(worldRoot);
            SubscribePersistent();

            worldRoot = new GameObject("World");
            World = CubeWorld.Build(layout, worldRoot.transform);
            audioDirector.World = World;

            Rotation = worldRoot.AddComponent<RotationController>();
            Rotation.World = World;
            Culler = worldRoot.AddComponent<VisibilityCuller>();
            Culler.World = World;
            Culler.Observer = Cam.transform;
            var lighting = worldRoot.AddComponent<LayerLighting>();
            lighting.World = World;

            if (NoteManager.Instance != null) NoteManager.Instance.Init(layout.notes);
            gm.ResetRun(Mathf.Max(1, CountKeys(layout)));
            AttachLoops(layout);
            return World;
        }

        static int CountKeys(LayoutData l)
        {
            int n = 0;
            foreach (var r in l.rooms) if (r.type == RoomType.Key) n++;
            return n;
        }

        void AttachLoops(LayoutData layout)
        {
            // the music box from the start room (the song comes from the exit). Off by default since
            // playtesting: silence with only chimes, grinding and wind keeps the tension.
            if (playMusicBox && World.StartRoom >= 0)
                AudioDirector.Loop(World.Rooms[World.StartRoom].transform, new Vector3(0f, 1.4f, 0f), Sfx.MusicBox, 0.6f, 2.5f, 48f);
            // the whispered version and the wind near the ladder to nowhere
            foreach (var r in World.Rooms)
                if (r.Ladder != null && r.Ladder.LeadsNowhere)
                {
                    AudioDirector.Loop(r.transform, new Vector3(0f, CubeMetrics.CeilingBottom - 0.4f, 0f), Sfx.Whisper, 0.5f, 1f, 9f);
                    AudioDirector.Loop(r.transform, new Vector3(0f, CubeMetrics.Height + 0.5f, 0f), Sfx.Wind, 0.35f, 1f, 7f);
                }
        }

        void SetEnvironment(bool outside)
        {
            moon.enabled = outside;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = outside ? new Color(0.16f, 0.17f, 0.2f) : new Color(0.035f, 0.035f, 0.04f);
            RenderSettings.fog = !outside;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.black;
            RenderSettings.fogDensity = 0.045f;
            if (Culler != null) Culler.ForceAllVisible = outside;
            if (World != null) World.SetExteriorVisible(outside);
        }

        // ------------------------------------------------------------------ menu

        public void ReturnToMenu()
        {
            Time.timeScale = 1f;
            gm.SetState(GameState.MainMenu);
            BuildWorld(GameLayout());
            SetEnvironment(true);
            Rotation.IntervalOverride = 9f;
            Rotation.EarlyFirstTurn = false;
            Rotation.Begin();
            ui.FadeFromBlack(1.5f);
            cameraStory = StartCoroutine(Orbit(0f));
        }

        IEnumerator Orbit(float startAngle)
        {
            float a = startAngle;
            while (true)
            {
                a += Time.unscaledDeltaTime * 5f;
                float r = World.Extent * 3.6f;
                var c = World.Center;
                var pos = c + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, World.Extent * 1.3f, -r);
                Cam.transform.position = pos;
                Cam.transform.LookAt(c);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ play

        public void StartGame()
        {
            Time.timeScale = 1f;
            PerfSettings.CubeSize = 3;
            StartCoroutine(StartGameRoutine());
        }

        IEnumerator StartGameRoutine()
        {
            ui.FadeToBlack(0.5f);
            yield return new WaitForSecondsRealtime(0.55f);
            gm.SetState(GameState.MainMenu); // allowed from any state; resets the FSM cleanly
            BuildWorld(GameLayout());
            SetEnvironment(false);

            var start = World.Rooms[Mathf.Max(0, World.StartRoom)].transform;
            var feet = start.TransformPoint(new Vector3(-0.6f, CubeMetrics.FloorTop + 0.02f, -0.8f));
            var fwd = start.forward;
            var player = PlayerController.Spawn(World, Cam, feet, Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg);
            player.transform.SetParent(worldRoot.transform, true);

            Rotation.IntervalOverride = -1f;
            Rotation.EarlyFirstTurn = true;
            Rotation.Begin();

            gm.SetState(GameState.Intro);
            ui.FadeFromBlack(3.5f);
            // wake up: lying on the floor, looking at the grate in the ceiling, then sitting up
            float t = 0f;
            player.LieDown = 1f;
            player.SetLook(player.transform.eulerAngles.y, -75f);
            while (t < 1f)
            {
                // the F1 menu can rebuild the cube (free-fly, finale, benchmark) during the wake-up: stop here
                if (player == null || (gm.State != GameState.Intro && gm.State != GameState.Paused)) yield break;
                t += Time.deltaTime / 4.5f;
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.35f) / 0.65f));
                player.LieDown = 1f - e;
                player.SetLook(player.transform.eulerAngles.y, Mathf.Lerp(-75f, 0f, e));
                yield return null;
            }
            if (player == null || (gm.State != GameState.Intro && gm.State != GameState.Paused)) yield break;
            player.LieDown = 0f;
            gm.SetState(GameState.Playing);
        }

        // ------------------------------------------------------------------ ending

        void OnStateChanged(GameState from, GameState to)
        {
            if (to == GameState.Ending) cameraStory = StartCoroutine(EndingRoutine());
        }

        IEnumerator EndingRoutine()
        {
            var player = PlayerController.Active;
            var exit = World.StartRoom >= 0 ? World.Rooms[World.StartRoom].Exit : null;
            var outward = exit != null ? exit.transform.forward : Vector3.back;
            var c = World.Center;
            var b = c + outward * World.Extent * 3.4f + Vector3.up * World.Extent * 1.4f;
            Vector3 a;
            float t;

            if (exit != null)
            {
                var frame = exit.transform;
                // where the player stepped out, in the door frame's space (+z = outside)
                var pl = player != null ? frame.InverseTransformPoint(player.transform.position) : new Vector3(0f, 0f, 1f);

                // 1. cut: fade out, swap the first-person camera for the body
                ui.FadeToBlack(0.45f);
                yield return new WaitForSecondsRealtime(0.5f);
                Cam.transform.SetParent(null, true);
                if (player != null) Destroy(player.gameObject);
                var figure = EndingFigure.Build(frame, Mathf.Clamp(pl.x, -0.5f, 0.5f), Mathf.Clamp(pl.z, 0f, 0.6f) - 0.9f);

                // 2. from inside the start room: the figure walks out into the light, its shadow stretching ahead
                var camFrom = frame.TransformPoint(new Vector3(0.45f, CubeMetrics.T + 1.55f, -3.1f));
                var camTo = frame.TransformPoint(new Vector3(0.25f, CubeMetrics.T + 1.5f, -2.2f));
                var lookAt = frame.TransformPoint(new Vector3(0f, CubeMetrics.T + 1.1f, 3f));
                Cam.transform.position = camFrom;
                Cam.transform.rotation = Quaternion.LookRotation(lookAt - camFrom);
                ui.FadeTo(0f, 1.2f);
                figure.WalkTo(2.1f, 0.8f);
                t = 0f;
                while (t < 1f)
                {
                    t += Time.deltaTime / 4.2f;
                    Cam.transform.position = Vector3.Lerp(camFrom, camTo, Mathf.SmoothStep(0f, 1f, t));
                    yield return null;
                }

                // 3. follow through the doorway, above the figure's head
                a = frame.TransformPoint(new Vector3(0f, CubeMetrics.T + 2.15f, 0.1f));
                var from = Cam.transform.position;
                var fromRot = Cam.transform.rotation;
                var aRot = Quaternion.LookRotation(frame.TransformPoint(new Vector3(0f, CubeMetrics.T, 3.5f)) - a);
                t = 0f;
                while (t < 1f)
                {
                    t += Time.deltaTime / 2f;
                    float e = Mathf.SmoothStep(0f, 1f, t);
                    Cam.transform.position = Vector3.Lerp(from, a, e);
                    Cam.transform.rotation = Quaternion.Slerp(fromRot, aRot, e);
                    yield return null;
                }
            }
            else
            {
                Cam.transform.SetParent(null, true);
                if (player != null) Destroy(player.gameObject);
                a = Cam.transform.position;
            }
            // outside now: show the cube
            SetEnvironment(true);
            Rotation.IntervalOverride = 6f;
            t = 0f;
            var r0 = Cam.transform.rotation;
            while (t < 1f)
            {
                t += Time.deltaTime / 6f;
                float e = Mathf.SmoothStep(0f, 1f, t);
                Cam.transform.position = Vector3.Lerp(a, b, e);
                Cam.transform.rotation = Quaternion.Slerp(r0, Quaternion.LookRotation(c - Cam.transform.position), Mathf.Clamp01(e * 1.6f));
                yield return null;
            }
            gm.SetState(GameState.End);
            var flat = b - c; flat.y = 0f;
            float angle = Vector3.SignedAngle(Vector3.back, flat, Vector3.up);
            while (true)
            {
                angle += Time.unscaledDeltaTime * 4f;
                var pos = c + Quaternion.Euler(0f, angle, 0f) * (Vector3.back * flat.magnitude) + Vector3.up * (b.y - c.y);
                Cam.transform.position = Vector3.Lerp(Cam.transform.position, pos, Time.unscaledDeltaTime * 2f);
                Cam.transform.LookAt(c);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ benchmark support

        /// <summary>Builds a cube for profiling with the current PerfSettings. No player, no menu.</summary>
        public CubeWorld BuildBenchmarkWorld()
        {
            Time.timeScale = 1f;
            gm.SetState(GameState.Benchmark);
            var layout = PerfSettings.CubeSize == 3 ? GameLayout() : DefaultLayouts.Generated(PerfSettings.CubeSize);
            BuildWorld(layout);
            SetEnvironment(false);
            Culler.ForceAllVisible = false;
            ui.FadeTo(0f, 0.01f);
            return World;
        }
    }
}
