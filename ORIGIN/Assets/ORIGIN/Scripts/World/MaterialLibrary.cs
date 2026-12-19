// ORIGIN - creates the few materials the procedural world needs, or hands out the ones from the OriginTheme asset.
// The base material comes from the active render pipeline (URP or built-in), so the same code
// works in both. ORIGIN > Setup Project writes Resources/ORIGIN_Lit and ORIGIN_Emissive so that the
// right shader variants are always included in builds.
using System.Collections.Generic;
using UnityEngine;

namespace Origin.World
{
    public static class MaterialLibrary
    {
        static Material baseLit, baseEmissive;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static readonly Color WallInner = new Color(0.46f, 0.45f, 0.42f);
        public static readonly Color WallOuter = new Color(0.18f, 0.42f, 0.46f);  // painted teal: an outer face
        public static readonly Color Floor = new Color(0.27f, 0.26f, 0.25f);
        public static readonly Color Ceiling = new Color(0.33f, 0.33f, 0.32f);
        public static readonly Color Metal = new Color(0.2f, 0.2f, 0.22f);
        public static readonly Color Door = new Color(0.36f, 0.31f, 0.27f);
        public static readonly Color Brass = new Color(0.62f, 0.48f, 0.22f);
        public static readonly Color Wood = new Color(0.36f, 0.24f, 0.15f);
        public static readonly Color Chalk = new Color(0.92f, 0.92f, 0.88f);
        public static readonly Color Paper = new Color(0.86f, 0.82f, 0.7f);

        /// <summary>Optional art asset (materials, light colours, paintings, sounds, props). Set by GameBootstrap.</summary>
        public static OriginTheme Theme;

        static readonly Dictionary<Vector3Int, Mesh> tiledCubes = new Dictionary<Vector3Int, Mesh>();

        public static void Clear() { cache.Clear(); tiledCubes.Clear(); }

        /// <summary>Built-in look of each surface: colour, smoothness, metallic.</summary>
        public static void Defaults(SurfaceKind s, out Color c, out float smoothness, out float metallic)
        {
            metallic = 0f;
            switch (s)
            {
                case SurfaceKind.WallInner: c = WallInner; smoothness = 0.15f; break;
                case SurfaceKind.WallOuter: c = WallOuter; smoothness = 0.25f; break;
                case SurfaceKind.Floor: c = Floor; smoothness = 0.1f; break;
                case SurfaceKind.Ceiling: c = Ceiling; smoothness = 0.1f; break;
                case SurfaceKind.Metal: c = Metal; smoothness = 0.55f; metallic = 0.8f; break;
                case SurfaceKind.Door: c = Door; smoothness = 0.3f; metallic = 0.3f; break;
                case SurfaceKind.Wood: c = Wood; smoothness = 0.25f; break;
                default: c = Brass; smoothness = 0.6f; metallic = 0.9f; break;
            }
        }

        /// <summary>The theme's material for a surface, or the built-in colour when the slot is empty.</summary>
        public static Material ForSurface(SurfaceKind s)
        {
            var m = Theme != null ? Theme.Get(s) : null;
            if (m != null) return m;
            Defaults(s, out var c, out var sm, out var met);
            return Lit(c, sm, met);
        }

        /// <summary>Sets colour, smoothness and metallic on a URP Lit or built-in Standard material.</summary>
        public static void Configure(Material m, Color c, float smoothness, float metallic)
        {
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        }

        /// <summary>
        /// Gives a scaled primitive cube UVs measured in metres, so a texture repeats every
        /// Theme.textureTileMetres instead of being stretched over an 8 m wall. One mesh per box size
        /// is shared (about 20 sizes in the whole cube). Without a theme nothing changes.
        /// </summary>
        public static void TileUVs(GameObject box)
        {
            if (Theme == null) return;
            var mf = box.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var s = box.transform.localScale;
            float tile = Mathf.Max(0.1f, Theme.textureTileMetres);
            var key = new Vector3Int(Mathf.RoundToInt(s.x * 1000f), Mathf.RoundToInt(s.y * 1000f), Mathf.RoundToInt(s.z * 1000f));
            if (!tiledCubes.TryGetValue(key, out var mesh) || mesh == null)
            {
                var src = mf.sharedMesh;
                mesh = Object.Instantiate(src);
                mesh.name = "ORIGIN_TiledCube";
                var v = src.vertices; var n = src.normals; var uv = src.uv;
                var outUv = new Vector2[uv.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    var an = new Vector3(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z));
                    int axisN = an.x > an.y && an.x > an.z ? 0 : (an.y > an.z ? 1 : 2);
                    int a = (axisN + 1) % 3, b = (axisN + 2) % 3;
                    // find the corner of the same face that differs only in u: that edge tells which axis u follows
                    int uAxis = a;
                    for (int j = 0; j < v.Length; j++)
                    {
                        if (j == i || Vector3.Dot(n[i], n[j]) < 0.99f) continue;
                        if (Mathf.Abs(uv[i].y - uv[j].y) > 0.01f || Mathf.Abs(uv[i].x - uv[j].x) < 0.5f) continue;
                        var d = v[j] - v[i];
                        uAxis = Mathf.Abs(d[a]) >= Mathf.Abs(d[b]) ? a : b;
                        break;
                    }
                    int vAxis = uAxis == a ? b : a;
                    outUv[i] = new Vector2(uv[i].x * s[uAxis], uv[i].y * s[vAxis]) / tile;
                }
                mesh.uv = outUv;
                tiledCubes[key] = mesh;
            }
            mf.sharedMesh = mesh;
        }

        static void EnsureBases()
        {
            if (baseLit == null)
            {
                baseLit = Resources.Load<Material>("ORIGIN_Lit");
                if (baseLit == null)
                {
                    var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    baseLit = new Material(probe.GetComponent<Renderer>().sharedMaterial);
                    Object.Destroy(probe);
                }
            }
            if (baseEmissive == null)
            {
                baseEmissive = Resources.Load<Material>("ORIGIN_Emissive");
                if (baseEmissive == null) baseEmissive = baseLit;
            }
        }

        public static Material Lit(Color c, float smoothness = 0.2f, float metallic = 0f)
        {
            string key = $"L{c}{smoothness}{metallic}";
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            EnsureBases();
            m = new Material(baseLit) { name = "ORIGIN_" + key };
            Configure(m, c, smoothness, metallic);
            cache[key] = m;
            return m;
        }

        /// <summary>Glowing material. Falls back to a bright lit colour if no emissive base exists.</summary>
        public static Material Glow(Color c, float intensity = 2f)
        {
            string key = $"G{c}{intensity}";
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            EnsureBases();
            m = new Material(baseEmissive) { name = "ORIGIN_" + key };
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", c * intensity);
            }
            cache[key] = m;
            return m;
        }
    }
}
