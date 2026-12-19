// ORIGIN - F1 debug / profiling menu. Sets the profiling parameters at run time, starts the
// benchmark, shows a live overlay (F2) and has a few testing shortcuts.
using System.Collections.Generic;
using Origin.Core;
using Origin.Game;
using Origin.Player;
using Origin.World;
using UnityEngine;

namespace Origin.Profiling
{
    public class DebugMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        bool overlay;
        Rect window = new Rect(20, 20, 560, 700);
        Vector2 scroll;
        readonly Dictionary<string, bool> selected = new Dictionary<string, bool>();
        string solvability = "";

        void Awake()
        {
            foreach (var e in BenchmarkRunner.Experiments) selected[e] = e == "final_cubes";
        }

        void Update()
        {
            if (InputAdapter.DebugMenu()) IsOpen = !IsOpen;
            if (InputAdapter.FpsOverlay()) overlay = !overlay;
        }

        void OnGUI()
        {
            GUI.matrix = Matrix4x4.identity;
            if (overlay || (BenchmarkRunner.Instance != null && BenchmarkRunner.Instance.Running)) DrawOverlay();
            if (IsOpen) window = GUI.Window(585, window, DrawWindow, "ORIGIN  ·  profiling & debug (F1)");
        }

        void DrawOverlay()
        {
            var pl = PerfLogger.Instance;
            if (pl == null) return;
            var s = pl.Last;
            var b = GameBootstrap.Instance;
            int vis = b != null && b.Culler != null ? b.Culler.VisibleCount : -1;
            string txt = $"{pl.SmoothedFps:0} fps   {s.frameMs:0.0} ms   CPU {s.cpuMs:0.0}   GPU {s.gpuMs:0.0}\n" +
                         $"batches {s.batches}   setpass {s.setPass}   draws {s.drawCalls}   shadow casters {s.shadowCasters}\n" +
                         $"physics {s.physicsMs:0.00} ms   mem {s.usedMemMB:0} MB   rooms drawn {vis}{(s.rotating ? "   [TURNING]" : "")}\n" +
                         PerfSettings.Describe() + "  " + RenderChallenge.Describe() +
                         (FallingCubes.Active != null ? $"\n{FallingCubeSettings.Describe()}  bodies {FallingCubes.Active.Bodies}  model: {FallingCubes.Active.Source}" : "");
            if (BenchmarkRunner.Instance != null && BenchmarkRunner.Instance.Running) txt += "\n" + BenchmarkRunner.Instance.Status;
            var r = new Rect(Screen.width - 620, 10, 610, 130);
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x + 8, r.y + 4, r.width - 16, r.height - 8), txt);
        }

        static int Choice(string label, int value, int[] options)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(190));
            foreach (var o in options)
                if (GUILayout.Toggle(value == o, o.ToString(), "Button", GUILayout.Width(50))) value = o;
            GUILayout.EndHorizontal();
            return value;
        }

        static int Choice3(string label, int value, string[] names)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(190));
            for (int i = 0; i < names.Length; i++)
                if (GUILayout.Toggle(value == i, names[i], "Button", GUILayout.Width(110))) value = i;
            GUILayout.EndHorizontal();
            return value;
        }

        void DrawWindow(int id)
        {
            var runner = BenchmarkRunner.Instance;
            var boot = GameBootstrap.Instance;
            scroll = GUILayout.BeginScrollView(scroll);

            GUILayout.Label("PARAMETERS  (applied when the cube is rebuilt)");
            PerfSettings.CubeSize = Choice("Cube size (test only)", PerfSettings.CubeSize, new[] { 2, 3, 4, 5 });
            PerfSettings.ShadowedLightsPerRoom = Choice("Shadowed lights / room", PerfSettings.ShadowedLightsPerRoom, new[] { 0, 1, 2 });
            PerfSettings.VisibilityCulling = GUILayout.Toggle(PerfSettings.VisibilityCulling, " Visibility culling (applies live)");
            PerfSettings.KinematicLayers = GUILayout.Toggle(PerfSettings.KinematicLayers, " Kinematic Rigidbody per layer (off = static colliders)");
            GUILayout.Label("Render challenge (point-light shadows):");
            RenderChallenge.AtlasResolution = Choice($"Shadow atlas (now {RenderChallenge.CurrentAtlas()})", RenderChallenge.AtlasResolution, RenderChallenge.AtlasOptions);
            RenderChallenge.PropShadows = GUILayout.Toggle(RenderChallenge.PropShadows, " Small props cast shadows (off = walls only)");
            GUILayout.Label("Finale: falling cubes (also used by the real game):");
            {
                int[] counts = { -1, 250, 1000, 2000 };
                string[] names = { $"theme ({FallingCubeSettings.EffectiveCount()})", "250", "1000", "2000" };
                int idx = System.Array.IndexOf(counts, FallingCubeSettings.Count);
                idx = Choice3("Cubes", idx < 0 ? 0 : idx, names);
                FallingCubeSettings.Count = counts[idx];
            }
            FallingCubeSettings.Render = (CubeRender)Choice3("Rendering", (int)FallingCubeSettings.Render, new[] { "naive", "shared", "instanced" });
            FallingCubeSettings.Physics = (CubePhysics)Choice3("Physics", (int)FallingCubeSettings.Physics, new[] { "mesh_dynamic", "box_dynamic", "box_baked" });
            GUILayout.BeginHorizontal();
            GUI.enabled = !runner.Running;
            if (GUILayout.Button("Free-fly with these settings")) runner.FreeFly();
            if (GUILayout.Button("Watch the finale (cube rain)")) runner.WatchFinale();
            if (GUILayout.Button("Play the game with these")) { runner.Stop(); boot.StartGame(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Reset to game defaults")) { PerfSettings.ResetToGameDefaults(); RenderChallenge.ResetToDefaults(); FallingCubeSettings.ResetToDefaults(); }

            GUILayout.Space(10);
            GUILayout.Label("BENCHMARK  (scripted camera path, CSV output)");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Duration", GUILayout.Width(80));
            foreach (var d in new[] { 10f, 30f, 60f })
                if (GUILayout.Toggle(Mathf.Approximately(runner.Duration, d), d + " s", "Button")) runner.Duration = d;
            GUILayout.Label("  Repeats", GUILayout.Width(70));
            foreach (var r in new[] { 1, 3 })
                if (GUILayout.Toggle(runner.Repeats == r, r.ToString(), "Button")) runner.Repeats = r;
            GUILayout.EndHorizontal();
            foreach (var e in BenchmarkRunner.Experiments)
            {
                int n = BenchmarkRunner.ConfigsFor(e).Count;
                selected[e] = GUILayout.Toggle(selected[e], $" {e}  ({n} configs)");
            }
            int cfgs = 0;
            foreach (var e in BenchmarkRunner.Experiments) if (selected[e]) cfgs += BenchmarkRunner.ConfigsFor(e).Count;
            float minutes = cfgs * runner.Repeats * (runner.Duration + runner.Warmup + 1f) / 60f;
            GUILayout.Label($"Estimated time: {minutes:0} min");
            GUILayout.BeginHorizontal();
            GUI.enabled = !runner.Running;
            if (GUILayout.Button("Run selected"))
            {
                var list = new List<string>();
                foreach (var e in BenchmarkRunner.Experiments) if (selected[e]) list.Add(e);
                runner.Run(list);
            }
            GUI.enabled = true;
            if (GUILayout.Button("Stop")) { runner.Stop(); boot.ReturnToMenu(); }
            GUILayout.EndHorizontal();
            GUILayout.Label(runner.Status);
            if (PerfLogger.Instance != null)
            {
                GUILayout.Label(PerfLogger.Instance.LastSummary);
                GUILayout.Label("Output: " + PerfLogger.Instance.OutputDir);
                if (GUILayout.Button("Open output folder"))
                {
                    System.IO.Directory.CreateDirectory(PerfLogger.Instance.OutputDir);
                    Application.OpenURL("file://" + PerfLogger.Instance.OutputDir);
                }
            }
            if (!Debug.isDebugBuild || Application.isEditor)
                GUILayout.Label(Application.isEditor ? "Note: Editor numbers include Editor overhead. Use a Development Build for the report."
                                                     : "Note: not a Development Build, some render counters may read -1.");

            GUILayout.Space(10);
            GUILayout.Label("TESTING SHORTCUTS");
            var gm = GameManager.Instance;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Turn next layer now") && boot.Rotation != null && !boot.Rotation.IsRotating)
                boot.Rotation.ForceNextTurn();
            if (GUILayout.Button("Give all fragments") && gm != null)
                while (gm.KeysCollected < gm.KeysRequired) gm.CollectKey();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Teleport to start room") && PlayerController.Active != null && boot.World != null && boot.World.StartRoom >= 0)
            {
                var t = boot.World.Rooms[boot.World.StartRoom].transform;
                PlayerController.Active.Teleport(t.TransformPoint(new Vector3(0.5f, 0.25f, 0.5f)), t.eulerAngles.y);
            }
            if (GUILayout.Button("Check solvability"))
                solvability = Solvability.Check(boot.World != null && boot.World.Grid.Size == 3 ? boot.World.Layout : DefaultLayouts.Origin3()).ToString();
            GUILayout.EndHorizontal();
            if (boot.Rotation != null && boot.Rotation.Running && boot.World != null)
                GUILayout.Label($"Next turn: layer {boot.Rotation.NextStep.layer} {(boot.Rotation.NextStep.clockwise ? "clockwise" : "counter-clockwise")} in {boot.Rotation.TimeToNextTurn:0.0} s   ·   turns done {boot.Rotation.TurnsDone}");
            if (PlayerController.Active != null && boot.World != null && PlayerController.Active.CurrentRoom >= 0)
            {
                var g = boot.World.Grid;
                int r = PlayerController.Active.CurrentRoom;
                GUILayout.Label($"Player in room {r} '{g.Def(r).name}' at {g.PositionOf(r)} orientation {g.OrientationOf(r)}");
            }
            if (!string.IsNullOrEmpty(solvability)) GUILayout.TextArea(solvability);

            GUILayout.EndScrollView();
            GUI.DragWindow();
        }
    }
}
