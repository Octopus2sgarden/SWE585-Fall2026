// ORIGIN - repeatable profiling experiments. For each configuration the cube is rebuilt, a scripted
// camera path runs for a fixed time (default 60 s), and this is repeated (default 3 times).
// Run it in a Development Build rather than the Editor for the numbers that go in the report.
using System.Collections;
using System.Collections.Generic;
using Origin.Game;
using Origin.World;
using UnityEngine;

namespace Origin.Profiling
{
    public class BenchmarkRunner : MonoBehaviour
    {
        public static BenchmarkRunner Instance { get; private set; }

        public struct Config
        {
            public string experiment, name;
            public int size, shadows;
            public bool culling, kinematic, rotations;
            public int atlas;            // URP shadow atlas size, 0 = unchanged (render challenge only)
            public bool noPropShadows;   // render challenge mitigation: props do not cast shadows
            public int cubes;            // finale: number of falling cubes, 0 = none
            public CubeRender cubeRender;
            public CubePhysics cubePhysics;
        }

        public float Duration = 60f;
        public float Warmup = 3f;
        public int Repeats = 3;
        public float RotationInterval = 6f;
        public bool Running { get; private set; }
        public string Status { get; private set; } = "idle";
        public float Progress { get; private set; }

        Coroutine routine;
        ScriptedCameraPath path;

        void Awake() => Instance = this;

        public static readonly string[] Experiments = { "final_cubes", "shadow_challenge", "cube_size", "shadow_lights", "culling", "rotation_colliders" };

        public static List<Config> ConfigsFor(string experiment)
        {
            var list = new List<Config>();
            switch (experiment)
            {
                case "final_cubes":
                {
                    // Technical challenge = the game's finale (see World/FallingCubes.cs): cubes rain into the
                    // start room. Culling ON (the game's setting), no layer turns, fixed camera in the room.
                    // Recording starts the moment the cubes start to fall.
                    Config C(int n, CubeRender r, CubePhysics p) => new Config
                    {
                        experiment = experiment, size = 3, shadows = 1, culling = true, kinematic = true,
                        cubes = n, cubeRender = r, cubePhysics = p,
                        name = n == 0 ? "no_cubes" : $"n{n}_{FallingCubeSettings.RenderName(r)}_{FallingCubeSettings.PhysicsName(p)}"
                    };
                    list.Add(C(0, CubeRender.Shared, CubePhysics.BoxDynamic));                       // reference
                    foreach (int n in new[] { 250, 1000, 2000 })                                     // the problem grows
                        list.Add(C(n, CubeRender.Naive, CubePhysics.MeshDynamic));
                    list.Add(C(2000, CubeRender.Shared, CubePhysics.MeshDynamic));                   // fix rendering
                    list.Add(C(2000, CubeRender.Instanced, CubePhysics.MeshDynamic));
                    list.Add(C(2000, CubeRender.Naive, CubePhysics.BoxDynamic));                     // fix physics
                    list.Add(C(2000, CubeRender.Naive, CubePhysics.BoxBaked));
                    foreach (int n in new[] { 250, 1000, 2000 })                                     // both fixes
                        list.Add(C(n, CubeRender.Instanced, CubePhysics.BoxBaked));
                    break;
                }
                case "shadow_challenge":
                    // Rendering challenge (see RenderChallenge.cs). Culling OFF on purpose: every room's
                    // lights are active, which is the worst case the shadow system has to survive.
                    // a) no shadows = baseline
                    list.Add(new Config { experiment = experiment, name = "L0_none", size = 3, shadows = 0, culling = false, kinematic = true, atlas = 2048 });
                    // b) shadowed lights x atlas size
                    foreach (int sh in new[] { 1, 2 })
                        foreach (int at in RenderChallenge.AtlasOptions)
                            list.Add(new Config { experiment = experiment, name = $"L{sh}_atlas{at}", size = 3, shadows = sh, culling = false, kinematic = true, atlas = at });
                    // c) mitigation: only walls/floors/ceilings cast shadows
                    foreach (int sh in new[] { 1, 2 })
                        list.Add(new Config { experiment = experiment, name = $"L{sh}_atlas2048_noprops", size = 3, shadows = sh, culling = false, kinematic = true, atlas = 2048, noPropShadows = true });
                    break;
                case "cube_size":
                    foreach (int s in new[] { 2, 3, 4, 5 })
                        list.Add(new Config { experiment = experiment, name = $"{s}x{s}x{s}", size = s, shadows = 1, culling = false, kinematic = true });
                    break;
                case "shadow_lights":
                    foreach (int sh in new[] { 0, 1, 2 })
                        list.Add(new Config { experiment = experiment, name = $"{sh}_shadowed", size = 3, shadows = sh, culling = false, kinematic = true });
                    break;
                case "culling":
                    foreach (int s in new[] { 3, 5 })
                        foreach (bool c in new[] { false, true })
                            list.Add(new Config { experiment = experiment, name = $"{s}^3_culling_{(c ? "on" : "off")}", size = s, shadows = 1, culling = c, kinematic = true });
                    break;
                case "rotation_colliders":
                    foreach (int s in new[] { 3, 5 })
                        foreach (bool k in new[] { false, true })
                            list.Add(new Config { experiment = experiment, name = $"{s}^3_{(k ? "kinematic" : "static")}", size = s, shadows = 1, culling = true, kinematic = k, rotations = true });
                    break;
            }
            return list;
        }

        public void Run(IEnumerable<string> experiments)
        {
            if (Running) return;
            var configs = new List<Config>();
            foreach (var e in experiments) configs.AddRange(ConfigsFor(e));
            if (configs.Count == 0) return;
            routine = StartCoroutine(RunAll(configs));
        }

        /// <summary>Fly through the cube with the current settings without recording (for watching the Profiler live).</summary>
        public void FreeFly()
        {
            Stop();
            var world = GameBootstrap.Instance.BuildBenchmarkWorld();
            RenderChallenge.Apply(world.gameObject);
            SetupCamera(world);
            GameBootstrap.Instance.Rotation.IntervalOverride = RotationInterval;
            GameBootstrap.Instance.Rotation.EarlyFirstTurn = false;
            GameBootstrap.Instance.Rotation.Begin();
            Status = "free fly: " + PerfSettings.Describe();
        }

        /// <summary>Plays the finale's cube rain in the start room with the F1 settings (for the Profiler / screenshots).</summary>
        public void WatchFinale()
        {
            Stop();
            var world = GameBootstrap.Instance.BuildBenchmarkWorld();
            RenderChallenge.Apply(world.gameObject);
            GameBootstrap.Instance.Rotation.Running = false;
            var room = SetupFinaleCamera(world);
            FallingCubes.Begin(room);
            Status = "finale (live): " + FallingCubeSettings.Describe() + "  " + PerfSettings.Describe();
        }

        public void Stop()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (PerfLogger.Instance != null) PerfLogger.Instance.CancelRun();
            if (path != null) Destroy(path);
            if (finaleCam != null) Destroy(finaleCam);
            Running = false;
            RenderChallenge.RestoreOriginal();
            Status = "idle";
        }

        FinaleCamera finaleCam;

        RoomView SetupFinaleCamera(CubeWorld world)
        {
            var room = world.Rooms[world.StartRoom >= 0 ? world.StartRoom : 0];
            var cam = GameBootstrap.Instance.Cam;
            cam.transform.SetParent(null, true);
            if (path != null) Destroy(path);
            if (finaleCam != null) Destroy(finaleCam);
            finaleCam = cam.gameObject.AddComponent<FinaleCamera>();
            finaleCam.Room = room.transform;
            return room;
        }

        void SetupCamera(Origin.World.CubeWorld world)
        {
            if (finaleCam != null) Destroy(finaleCam);
            var cam = GameBootstrap.Instance.Cam;
            cam.transform.SetParent(null, true);
            if (path != null) Destroy(path);
            path = cam.gameObject.AddComponent<ScriptedCameraPath>();
            path.Target = cam.transform;
            path.Build(world);
        }

        IEnumerator RunAll(List<Config> configs)
        {
            Running = true;
            int saveSize = PerfSettings.CubeSize, saveShadows = PerfSettings.ShadowedLightsPerRoom;
            bool saveCull = PerfSettings.VisibilityCulling, saveKin = PerfSettings.KinematicLayers;
            int saveAtlas = RenderChallenge.AtlasResolution; bool saveProps = RenderChallenge.PropShadows;
            int saveCubes = FallingCubeSettings.Count; var saveCR = FallingCubeSettings.Render; var saveCP = FallingCubeSettings.Physics;
            RenderChallenge.SaveOriginal();
            int total = configs.Count * Repeats, done = 0;

            foreach (var c in configs)
            {
                for (int r = 1; r <= Repeats; r++)
                {
                    PerfSettings.CubeSize = c.size;
                    PerfSettings.ShadowedLightsPerRoom = c.shadows;
                    PerfSettings.VisibilityCulling = c.culling;
                    PerfSettings.KinematicLayers = c.kinematic;
                    RenderChallenge.AtlasResolution = c.atlas;
                    RenderChallenge.PropShadows = !c.noPropShadows;
                    FallingCubeSettings.Count = c.cubes; FallingCubeSettings.Render = c.cubeRender; FallingCubeSettings.Physics = c.cubePhysics;
                    var world = GameBootstrap.Instance.BuildBenchmarkWorld();
                    RenderChallenge.Apply(world.gameObject);
                    bool finaleRun = c.experiment == "final_cubes";
                    RoomView finaleRoom = finaleRun ? SetupFinaleCamera(world) : null;
                    if (!finaleRun) SetupCamera(world);
                    var rot = GameBootstrap.Instance.Rotation;
                    rot.EarlyFirstTurn = false;
                    rot.IntervalOverride = RotationInterval;
                    if (c.rotations) rot.Begin(); else rot.Running = false;

                    Status = $"{c.experiment} / {c.name}  run {r}/{Repeats}  (warm-up)";
                    yield return new WaitForSecondsRealtime(Warmup);
                    System.GC.Collect();
                    PerfLogger.Instance.BeginRun(c.experiment, c.name, r);
                    // finale: the rain starts with the recording (t = 0 in the CSV = first cube); the pile is
                    // pushed every few seconds, standing in for the player wading through it
                    if (finaleRun && c.cubes > 0) FallingCubes.Begin(finaleRoom, true);
                    float t0 = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - t0 < Duration)
                    {
                        float u = (Time.realtimeSinceStartup - t0) / Duration;
                        Progress = (done + u) / total;
                        Status = $"{c.experiment} / {c.name}  run {r}/{Repeats}  {Mathf.RoundToInt(u * 100)}%";
                        yield return null;
                    }
                    PerfLogger.Instance.EndRun();
                    done++;
                }
            }

            PerfSettings.CubeSize = saveSize; PerfSettings.ShadowedLightsPerRoom = saveShadows;
            PerfSettings.VisibilityCulling = saveCull; PerfSettings.KinematicLayers = saveKin;
            RenderChallenge.AtlasResolution = saveAtlas; RenderChallenge.PropShadows = saveProps;
            RenderChallenge.RestoreOriginal();
            FallingCubeSettings.Count = saveCubes; FallingCubeSettings.Render = saveCR; FallingCubeSettings.Physics = saveCP;
            if (path != null) Destroy(path);
            if (finaleCam != null) Destroy(finaleCam);
            Running = false;
            Progress = 1f;
            Status = "finished - CSV files in " + PerfLogger.Instance.OutputDir;
            GameBootstrap.Instance.ReturnToMenu();
        }
    }
}
