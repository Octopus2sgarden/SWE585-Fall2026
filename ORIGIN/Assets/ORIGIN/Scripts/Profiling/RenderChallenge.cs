// ORIGIN - rendering technical challenge: the cost of real-time point-light shadows.
//
// Why it is a problem: a shadowed point light renders its shadow map as a cube map, i.e. 6 views.
// Every shadow-casting mesh inside the light's range is drawn again for each of those views, so the
// cost grows roughly as  (shadowed lights) x 6 x (shadow casters in range).  In URP all those views
// share one "additional lights shadow atlas"; the atlas size decides how many pixels each view gets
// (GPU fill / memory) and when the atlas is too small URP shrinks every view.
//
// The three parameters of this study (set from the F1 menu or by the benchmark runner):
//   1. ShadowedLightsPerRoom (PerfSettings)  0 / 1 / 2       -> how many cube-map shadow passes
//   2. AtlasResolution                       512 ... 4096    -> pixels per shadow view (GPU, memory)
//   3. PropShadows                           on / off        -> mitigation: small props stop casting
//                                                              shadows, only walls/floors/ceilings do
// The URP asset is changed through reflection, so this file compiles with or without URP and the
// original value is always restored afterwards (the asset is a file on disk in the Editor).
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Origin.Profiling
{
    public static class RenderChallenge
    {
        public static readonly int[] AtlasOptions = { 512, 1024, 2048, 4096 };

        /// <summary>URP additional-lights shadow atlas size. 0 = leave the URP asset as it is.</summary>
        public static int AtlasResolution = 0;
        /// <summary>Small props (crates, benches, frames, pipes ...) cast shadows.</summary>
        public static bool PropShadows = true;
        /// <summary>A renderer whose largest bounds edge is below this (metres) counts as a prop.</summary>
        public const float PropMaxSize = 1.6f;
        /// <summary>Small pieces that are still part of the room shell (door/window frames, floor strips).</summary>
        static readonly System.Collections.Generic.HashSet<string> Structural =
            new System.Collections.Generic.HashSet<string> { "Slab", "N", "S", "E", "W", "Solid", "Left", "Right", "Sill", "Lintel", "Landing" };

        public static int LastPropsChanged { get; private set; }
        public static int LastShadowCasters { get; private set; }

        const string AtlasProperty = "additionalLightsShadowmapResolution";
        static int savedAtlas = -1;

        static System.Type cachedType;
        static PropertyInfo cachedProp;

        static PropertyInfo AtlasProp(out Object asset)
        {
            asset = GraphicsSettings.currentRenderPipeline;
            if (asset == null) return null;
            var t = asset.GetType();
            if (t != cachedType)   // reflection lookup once, not every frame (the overlay calls this)
            {
                cachedType = t;
                var p = t.GetProperty(AtlasProperty, BindingFlags.Public | BindingFlags.Instance);
                cachedProp = p != null && p.CanRead && p.CanWrite && p.PropertyType == typeof(int) ? p : null;
            }
            return cachedProp;
        }

        /// <summary>Current atlas size of the active URP asset, or -1 if not URP.</summary>
        public static int CurrentAtlas()
        {
            var p = AtlasProp(out var asset);
            return p == null ? -1 : (int)p.GetValue(asset);
        }

        /// <summary>Remember the URP asset's own value once, before the first change.</summary>
        public static void SaveOriginal()
        {
            if (savedAtlas < 0) savedAtlas = CurrentAtlas();
        }

        public static void RestoreOriginal()
        {
            if (savedAtlas <= 0) return;
            var p = AtlasProp(out var asset);
            if (p != null) p.SetValue(asset, savedAtlas);
            savedAtlas = -1;
        }

        /// <summary>Apply both settings to a freshly built world. Call after every rebuild.</summary>
        public static void Apply(GameObject worldRoot)
        {
            if (AtlasResolution > 0)
            {
                var p = AtlasProp(out var asset);
                if (p != null)
                {
                    SaveOriginal();
                    p.SetValue(asset, AtlasResolution);
                }
                else Debug.LogWarning("[ORIGIN] Shadow atlas size needs URP; this parameter is ignored.");
            }

            LastPropsChanged = 0;
            LastShadowCasters = 0;
            if (worldRoot == null) return;
            foreach (var r in worldRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                var size = r.bounds.size;
                bool prop = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < PropMaxSize && !Structural.Contains(r.gameObject.name);
                if (prop && !PropShadows && r.shadowCastingMode != ShadowCastingMode.Off)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    LastPropsChanged++;
                }
                if (r.shadowCastingMode != ShadowCastingMode.Off) LastShadowCasters++;
            }
            Debug.Log($"[ORIGIN] render challenge: {Describe()}  (props made non-casting: {LastPropsChanged}, casting renderers: {LastShadowCasters})");
        }

        public static string Describe()
        {
            int atlas = CurrentAtlas();
            return $"atlas={(atlas > 0 ? atlas.ToString() : "n/a")} prop_shadows={(PropShadows ? "on" : "off")}";
        }

        public static void ResetToDefaults()
        {
            AtlasResolution = 0;
            PropShadows = true;
            RestoreOriginal();
        }
    }
}
