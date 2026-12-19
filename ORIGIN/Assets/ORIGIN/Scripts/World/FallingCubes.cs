// ORIGIN - the finale: when the third fragment is placed, the start room shudders and thousands of
// small cubes rain down from the ceiling. Then the exit door opens and the player wades out through them.
//
// It is also the project's rendering/physics technical challenge. Every cube is a real physics
// object, so the scene costs on three sides at once:
//   rendering  - one draw per cube, again for every shadow view of the room's point light (6 faces);
//                with "naive" materials each cube also has its own material copy,
//   physics    - convex mesh colliders cost more to test than boxes, and the whole pile is simulated,
//   scale      - everything grows with the number of cubes.
// Parameters (F1 menu, or the "final_cubes" benchmark):
//   1. Count    how many cubes (game default: OriginTheme.fallingCubeCount)
//   2. Render   Naive      each cube gets its own material copy (renderer.materials, a classic mistake)
//               Shared     all cubes share one material (URP's SRP Batcher can batch them)
//               Instanced  cubes have no renderer of their own; this component draws them all with
//                          GPU instancing (Graphics.RenderMeshInstanced, up to 1023 per call)
//   3. Physics  MeshDynamic  rigidbody + convex mesh collider per cube (game default: the player can push
//                            them, and in our measurements a pile of convex cubes cost half the physics time of boxes)
//               BoxDynamic   rigidbody + box collider per cube
//               BoxBaked     cubes fall and settle, then their rigidbodies are removed: static boxes remain
// Model and material come from the OriginTheme ("Final: falling cubes"); empty = a plain cube with the
// room's own wall material, so the finale keeps the game's look.
using System;
using System.Collections;
using System.Collections.Generic;
using Origin.Player;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Origin.World
{
    public enum CubeRender { Naive, Shared, Instanced }
    public enum CubePhysics { MeshDynamic, BoxDynamic, BoxBaked }

    public static class FallingCubeSettings
    {
        public const int DefaultCount = 800;
        /// <summary>-1 = use the theme's count (or 800 without a theme).</summary>
        public static int Count = -1;
        public static CubeRender Render = CubeRender.Instanced;
        public static CubePhysics Physics = CubePhysics.MeshDynamic;   // measured cheaper than boxes for piles (19 Dec run)

        public static int EffectiveCount()
        {
            if (Count >= 0) return Count;
            var t = MaterialLibrary.Theme;
            return t != null ? t.fallingCubeCount : DefaultCount;
        }

        public static string RenderName(CubeRender r) => r == CubeRender.Naive ? "naive" : (r == CubeRender.Shared ? "shared" : "instanced");
        public static string PhysicsName(CubePhysics p) => p == CubePhysics.MeshDynamic ? "mesh_dynamic" : (p == CubePhysics.BoxDynamic ? "box_dynamic" : "box_baked");
        public static string Describe() => $"cubes={EffectiveCount()} render={RenderName(Render)} physics={PhysicsName(Physics)}";
        public static void ResetToDefaults() { Count = -1; Render = CubeRender.Instanced; Physics = CubePhysics.MeshDynamic; }
    }

    public class FallingCubes : MonoBehaviour
    {
        public const float PourDuration = 2.2f;   // cubes keep coming loose for this long
        public const float SettleTime = 2.5f;     // after the pour; baked mode freezes the pile then
        public const float ShockInterval = 4f;    // benchmark only: stands in for the player wading through

        public static FallingCubes Active { get; private set; }

        public int Count { get; private set; }
        public int Spawned { get; private set; }
        public int Bodies => bodies.Count;
        public bool PourDone => Spawned >= Count;
        public float PourEndTime { get; private set; } = float.MaxValue;
        public RoomView Room { get; private set; }
        public CubeRender Render { get; private set; }
        public CubePhysics Physics { get; private set; }
        public string Source { get; private set; } = "";

        bool shocks, baked;
        float startTime, nextShock;
        GameObject model;
        Material overrideMat, plainMat;
        float size;
        static Mesh cubeMesh;
        readonly List<Rigidbody> bodies = new List<Rigidbody>();

        // ---------- instanced drawing ----------
        const int MaxPerCall = 1023;
        class Group
        {
            public Mesh mesh; public int sub; public Material mat; public RenderParams rp;
            public readonly List<Transform> parts = new List<Transform>();
        }
        readonly List<Group> groups = new List<Group>();
        readonly Matrix4x4[] matrices = new Matrix4x4[MaxPerCall];
        static readonly Dictionary<Material, Material> instancedCopies = new Dictionary<Material, Material>();

        /// <summary>Starts the cube rain in a room with the current FallingCubeSettings.</summary>
        /// <param name="benchmarkShocks">Push the pile every few seconds (benchmark: replaces the player).</param>
        public static FallingCubes Begin(RoomView room, bool benchmarkShocks = false)
        {
            if (room == null) return null;
            var go = new GameObject("FallingCubes");
            go.transform.SetParent(room.transform, false);
            var f = go.AddComponent<FallingCubes>();
            f.Init(room, FallingCubeSettings.EffectiveCount(), FallingCubeSettings.Render, FallingCubeSettings.Physics, benchmarkShocks);
            return f;
        }

        void OnDestroy() { if (Active == this) Active = null; }

        void Init(RoomView room, int count, CubeRender r, CubePhysics p, bool benchmarkShocks)
        {
            Active = this;
            Room = room; Count = Mathf.Max(0, count); Render = r; Physics = p; shocks = benchmarkShocks;
            var theme = MaterialLibrary.Theme;
            size = theme != null ? theme.fallingCubeSize : 0.22f;
            model = theme != null ? theme.fallingCubeModel : null;
            overrideMat = theme != null ? theme.fallingCubeMaterial : null;
            plainMat = overrideMat != null ? overrideMat : MaterialLibrary.ForSurface(SurfaceKind.WallInner);
            Source = model != null ? "theme model '" + model.name + "'" : "built-in cube";
            startTime = Time.time;
            nextShock = Time.time + PourDuration + SettleTime;
            Random.InitState(585);   // same rain every run
            Debug.Log($"[ORIGIN] falling cubes: {Count} ({Source}), {FallingCubeSettings.RenderName(r)}, {FallingCubeSettings.PhysicsName(p)}");
        }

        void Update()
        {
            // pour: spawn a share of the cubes every frame, just under the ceiling
            if (Spawned < Count)
            {
                float u = Mathf.Clamp01((Time.time - startTime) / PourDuration);
                int target = u >= 1f ? Count : Mathf.CeilToInt(Count * u);
                while (Spawned < target) SpawnOne(Spawned++);
                if (Spawned >= Count) PourEndTime = Time.time;
            }

            if (!baked && Physics == CubePhysics.BoxBaked && PourDone && Time.time - PourEndTime > SettleTime)
            {
                foreach (var rb in bodies) if (rb != null) Destroy(rb);
                bodies.Clear();
                baked = true;
            }

            if (shocks && Time.time >= nextShock)
            {
                nextShock = Time.time + ShockInterval;
                if (bodies.Count > 0)
                {
                    var p = Room.transform.TransformPoint(new Vector3(Random.Range(-2f, 2f), CubeMetrics.FloorTop, Random.Range(-2f, 2f)));
                    foreach (var rb in bodies) if (rb != null) rb.AddExplosionForce(3f, p, 3.5f, 0.5f, ForceMode.Impulse);
                }
            }
        }

        void SpawnOne(int i)
        {
            const float area = 3.4f;
            var local = new Vector3(Random.Range(-area, area), CubeMetrics.CeilingBottom - 0.25f - Random.Range(0f, 0.5f), Random.Range(-area, area));
            var rot = Random.rotationUniform;
            GameObject go;
            if (model != null)
            {
                go = Instantiate(model, transform, false);
                foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
                go.transform.localRotation = Quaternion.identity;
                if (PropUtil.LocalBounds(go, go.transform, out var b))
                {
                    float largest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    if (largest > 1e-4f) go.transform.localScale = model.transform.localScale * (size / largest);
                }
                if (overrideMat != null)
                    foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mats = mr.sharedMaterials;
                        for (int k = 0; k < mats.Length; k++) mats[k] = overrideMat;
                        mr.sharedMaterials = mats;
                    }
            }
            else
            {
                if (cubeMesh == null)
                {
                    var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cubeMesh = probe.GetComponent<MeshFilter>().sharedMesh;
                    Destroy(probe);
                }
                go = new GameObject("Cube");
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * size;
                go.AddComponent<MeshFilter>().sharedMesh = cubeMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = plainMat;
            }
            go.name = "FallingCube" + i;
            go.transform.localPosition = local;
            go.transform.localRotation = rot;
            SetupPhysics(go);
            SetupRendering(go);
        }

        void SetupPhysics(GameObject go)
        {
            if (Physics == CubePhysics.MeshDynamic)
            {
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = true;   // dynamic bodies need convex mesh colliders
                }
            }
            else if (PropUtil.LocalBounds(go, go.transform, out var b))
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.center = b.center;
                bc.size = b.size;
            }
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            rb.AddTorque(Random.insideUnitSphere * 0.05f, ForceMode.Impulse);
            bodies.Add(rb);
        }

        void SetupRendering(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                if (Render == CubeRender.Instanced)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var mats = r.sharedMaterials;
                        for (int s = 0; s < mats.Length && s < mf.sharedMesh.subMeshCount; s++)
                            if (mats[s] != null) GroupFor(mf.sharedMesh, s, mats[s]).parts.Add(r.transform);
                        Destroy(r);   // drawn by LateUpdate below instead
                        continue;
                    }
                }
                else if (Render == CubeRender.Naive)
                {
                    // renderer.materials silently clones every material: one unique material per cube.
                    // The tiny brightness change keeps the look but makes each copy really different.
                    float tint = Random.Range(0.94f, 1.06f);
                    foreach (var m in r.materials)
                    {
                        var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.color : Color.white);
                        c = new Color(c.r * tint, c.g * tint, c.b * tint, c.a);
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                        if (m.HasProperty("_Color")) m.color = c;
                    }
                }
                Room.AddRenderer(r);   // hidden together with its room by the visibility culling
            }
        }

        Group GroupFor(Mesh mesh, int sub, Material src)
        {
            var mat = InstancedCopy(src);
            foreach (var g in groups) if (g.mesh == mesh && g.sub == sub && g.mat == mat) return g;
            var room = Room.transform;
            var ng = new Group
            {
                mesh = mesh, sub = sub, mat = mat,
                rp = new RenderParams(mat)
                {
                    shadowCastingMode = ShadowCastingMode.On,
                    receiveShadows = true,
                    worldBounds = new Bounds(room.TransformPoint(new Vector3(0f, CubeMetrics.Height * 0.5f, 0f)),
                                             new Vector3(CubeMetrics.Pitch * 1.6f, CubeMetrics.Height * 1.5f, CubeMetrics.Pitch * 1.6f)),
                }
            };
            groups.Add(ng);
            return ng;
        }

        static Material InstancedCopy(Material src)
        {
            if (!instancedCopies.TryGetValue(src, out var m) || m == null)
            {
                m = src.enableInstancing ? src : new Material(src) { name = src.name + " (instanced)", enableInstancing = true };
                instancedCopies[src] = m;
            }
            return m;
        }

        void LateUpdate()
        {
            if (groups.Count == 0 || (Room != null && !Room.Visible)) return;
            foreach (var g in groups)
            {
                int n = g.parts.Count;
                for (int start = 0; start < n; start += MaxPerCall)
                {
                    int c = Mathf.Min(MaxPerCall, n - start);
                    for (int k = 0; k < c; k++) matrices[k] = g.parts[start + k].localToWorldMatrix;
                    Graphics.RenderMeshInstanced(g.rp, g.mesh, g.sub, matrices, c);
                }
            }
        }

        // ---------------------------------------------------------------- finale helpers

        /// <summary>Keeps the player's own view shake going (PlayerController.AddShake) for a while.</summary>
        public static IEnumerator ShakeCamera(float seconds, float amount)
        {
            float t = 0f;
            while (t < seconds)
            {
                var p = PlayerController.Active;
                if (p != null) p.AddShake(amount);
                t += Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>Waits for the pour to finish plus an extra delay.</summary>
        public IEnumerator WaitForPour(float extra)
        {
            while (!PourDone) yield return null;
            yield return new WaitForSeconds(extra);
        }

        public float Elapsed => Time.time - startTime;
    }
}
