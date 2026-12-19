// ORIGIN - in-game performance logging, written to CSV next to the Unity Profiler captures.
// Per frame: frame time, CPU main thread, GPU time (FrameTimingManager), batches, SetPass calls,
// draw calls, triangles, shadow casters, memory and physics time; plus whether a layer is turning.
// Render counters need a Development Build (or the Editor); enable Player Settings >
// "Frame Timing Stats" for GPU time (ORIGIN > Setup Project does this).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Origin.Game;
using Unity.Profiling;
using UnityEngine;

namespace Origin.Profiling
{
    public class PerfLogger : MonoBehaviour
    {
        public static PerfLogger Instance { get; private set; }

        public struct Sample
        {
            public float t, frameMs, cpuMs, gpuMs, physicsMs;
            public long batches, setPass, drawCalls, triangles, shadowCasters;
            public float usedMemMB, gcMemMB;
            public bool rotating;
        }

        ProfilerRecorder mainThread, batches, setPass, drawCalls, triangles, shadowCasters, usedMem, gcMem, physProc, physSim, physSync;
        readonly FrameTiming[] timings = new FrameTiming[1];

        readonly List<Sample> samples = new List<Sample>(8192);
        bool recording;
        float recordStart;
        string experiment, config;
        int repeat;
        bool rotating;

        public Sample Last { get; private set; }
        public float SmoothedFps { get; private set; }
        public string OutputDir { get; private set; }
        public bool Recording => recording;
        public string LastSummary { get; private set; } = "";

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        void Awake()
        {
            Instance = this;
            OutputDir = Path.Combine(Application.persistentDataPath, "ORIGIN_Profiling", DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        }

        void OnEnable()
        {
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            shadowCasters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
            usedMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            gcMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Reserved Memory");
            physProc = ProfilerRecorder.StartNew(ProfilerCategory.Physics, "Physics.Processing");
            physSim = ProfilerRecorder.StartNew(ProfilerCategory.Physics, "Physics.Simulate");
            physSync = ProfilerRecorder.StartNew(ProfilerCategory.Physics, "Physics.SyncColliderTransform");
        }

        void OnDisable()
        {
            mainThread.Dispose(); batches.Dispose(); setPass.Dispose(); drawCalls.Dispose(); triangles.Dispose();
            shadowCasters.Dispose(); usedMem.Dispose(); gcMem.Dispose(); physProc.Dispose(); physSim.Dispose(); physSync.Dispose();
        }

        public void Subscribe()
        {
            GameEvents.OnRotationStarted += (l, cw) => rotating = true;
            GameEvents.OnRotationComplete += l => rotating = false;
        }

        static long Val(ProfilerRecorder r) => r.Valid ? r.LastValue : -1;
        static float NsToMs(long ns) => ns < 0 ? -1f : ns / 1e6f;

        void Update()
        {
            FrameTimingManager.CaptureFrameTimings();
            float gpu = -1f, cpu = -1f;
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
            {
                gpu = (float)timings[0].gpuFrameTime;
                cpu = (float)timings[0].cpuFrameTime;
            }
            float physics = -1f;
            long p1 = Val(physProc), p2 = Val(physSim), p3 = Val(physSync);
            // Physics.Processing (or Physics.Simulate on versions without it) + collider transform sync
            long main = p1 >= 0 ? p1 : p2;
            if (main >= 0 || p3 >= 0) physics = NsToMs(Math.Max(0L, main) + Math.Max(0L, p3));

            float mainMs = mainThread.Valid ? NsToMs(mainThread.LastValue) : cpu;
            var s = new Sample
            {
                t = recording ? Time.realtimeSinceStartup - recordStart : 0f,
                frameMs = Time.unscaledDeltaTime * 1000f,
                cpuMs = mainMs,
                gpuMs = gpu,
                physicsMs = physics,
                batches = Val(batches),
                setPass = Val(setPass),
                drawCalls = Val(drawCalls),
                triangles = Val(triangles),
                shadowCasters = Val(shadowCasters),
                usedMemMB = usedMem.Valid ? usedMem.LastValue / (1024f * 1024f) : -1f,
                gcMemMB = gcMem.Valid ? gcMem.LastValue / (1024f * 1024f) : -1f,
                rotating = rotating
            };
            Last = s;
            float fps = s.frameMs > 0f ? 1000f / s.frameMs : 0f;
            SmoothedFps = Mathf.Lerp(SmoothedFps <= 0f ? fps : SmoothedFps, fps, 0.05f);
            if (recording) samples.Add(s);
        }

        public void BeginRun(string experimentName, string configName, int repeatIndex)
        {
            experiment = experimentName; config = configName; repeat = repeatIndex;
            samples.Clear();
            recording = true;
            recordStart = Time.realtimeSinceStartup;
        }

        public void EndRun()
        {
            if (!recording) return;
            recording = false;
            Directory.CreateDirectory(OutputDir);
            WriteFrames();
            WriteSummary();
        }

        public void CancelRun() { recording = false; samples.Clear(); }

        void WriteFrames()
        {
            string path = Path.Combine(OutputDir, $"frames_{experiment}.csv");
            bool header = !File.Exists(path);
            var sb = new StringBuilder();
            if (header) sb.AppendLine("experiment,config,repeat,size,shadow_lights,culling,colliders,atlas,prop_shadows,cubes,cube_render,cube_physics,t,frame_ms,cpu_main_ms,gpu_ms,physics_ms,batches,setpass,draw_calls,triangles,shadow_casters,used_mem_mb,gc_mem_mb,rotating");
            string cfg = ConfigColumns();
            foreach (var s in samples)
                sb.AppendLine(string.Join(",", experiment, config, repeat.ToString(Inv), cfg,
                    F(s.t), F(s.frameMs), F(s.cpuMs), F(s.gpuMs), F(s.physicsMs),
                    s.batches.ToString(Inv), s.setPass.ToString(Inv), s.drawCalls.ToString(Inv), s.triangles.ToString(Inv), s.shadowCasters.ToString(Inv),
                    F(s.usedMemMB), F(s.gcMemMB), s.rotating ? "1" : "0"));
            File.AppendAllText(path, sb.ToString());
        }

        static string ConfigColumns() =>
            string.Join(",", PerfSettings.CubeSize.ToString(Inv), PerfSettings.ShadowedLightsPerRoom.ToString(Inv),
                PerfSettings.VisibilityCulling ? "on" : "off", PerfSettings.KinematicLayers ? "kinematic" : "static",
                RenderChallenge.CurrentAtlas().ToString(Inv), RenderChallenge.PropShadows ? "on" : "off",
                Origin.World.FallingCubes.Active != null ? Origin.World.FallingCubes.Active.Count.ToString(Inv) : "0",
                Origin.World.FallingCubes.Active != null ? Origin.World.FallingCubeSettings.RenderName(Origin.World.FallingCubes.Active.Render) : "-",
                Origin.World.FallingCubes.Active != null ? Origin.World.FallingCubeSettings.PhysicsName(Origin.World.FallingCubes.Active.Physics) : "-");

        static string F(float v) => v.ToString("0.###", Inv);

        static float Avg(IEnumerable<float> xs) { var a = xs.Where(x => x >= 0f).ToList(); return a.Count == 0 ? -1f : a.Average(); }
        static float AvgL(IEnumerable<long> xs) { var a = xs.Where(x => x >= 0).ToList(); return a.Count == 0 ? -1f : (float)a.Average(); }

        void WriteSummary()
        {
            if (samples.Count == 0) return;
            var ft = samples.Select(s => s.frameMs).OrderByDescending(x => x).ToList();
            float total = samples.Sum(s => s.frameMs) / 1000f;
            float avgFps = samples.Count / Mathf.Max(0.001f, total);
            int worst = Mathf.Max(1, samples.Count / 100);
            float low1 = 1000f / ft.Take(worst).Average();
            var rot = samples.Where(s => s.rotating).ToList();
            var still = samples.Where(s => !s.rotating).ToList();

            string path = Path.Combine(OutputDir, "summary.csv");
            bool header = !File.Exists(path);
            var sb = new StringBuilder();
            if (header) sb.AppendLine("experiment,config,repeat,size,shadow_lights,culling,colliders,atlas,prop_shadows,cubes,cube_render,cube_physics,frames,avg_fps,low1_fps,avg_frame_ms,avg_cpu_main_ms,avg_gpu_ms,avg_batches,avg_setpass,avg_draw_calls,avg_triangles,avg_shadow_casters,peak_used_mem_mb,avg_physics_ms,rot_frames,rot_avg_frame_ms,rot_max_frame_ms,rot_avg_physics_ms,rot_max_physics_ms,still_avg_frame_ms,still_avg_physics_ms");
            sb.AppendLine(string.Join(",", experiment, config, repeat.ToString(Inv), ConfigColumns(),
                samples.Count.ToString(Inv), F(avgFps), F(low1), F(Avg(samples.Select(s => s.frameMs))), F(Avg(samples.Select(s => s.cpuMs))),
                F(Avg(samples.Select(s => s.gpuMs))), F(AvgL(samples.Select(s => s.batches))), F(AvgL(samples.Select(s => s.setPass))),
                F(AvgL(samples.Select(s => s.drawCalls))), F(AvgL(samples.Select(s => s.triangles))), F(AvgL(samples.Select(s => s.shadowCasters))),
                F(samples.Max(s => s.usedMemMB)), F(Avg(samples.Select(s => s.physicsMs))),
                rot.Count.ToString(Inv),
                F(rot.Count > 0 ? rot.Average(s => s.frameMs) : -1f), F(rot.Count > 0 ? rot.Max(s => s.frameMs) : -1f),
                F(rot.Count > 0 ? Avg(rot.Select(s => s.physicsMs)) : -1f), F(rot.Count > 0 ? rot.Max(s => s.physicsMs) : -1f),
                F(still.Count > 0 ? still.Average(s => s.frameMs) : -1f), F(still.Count > 0 ? Avg(still.Select(s => s.physicsMs)) : -1f)));
            File.AppendAllText(path, sb.ToString());
            LastSummary = $"{experiment}/{config} #{repeat}: {avgFps:0.0} fps avg, {low1:0.0} 1% low, GPU {Avg(samples.Select(s => s.gpuMs)):0.00} ms";
            Debug.Log("[ORIGIN profiling] " + LastSummary);
        }
    }
}
