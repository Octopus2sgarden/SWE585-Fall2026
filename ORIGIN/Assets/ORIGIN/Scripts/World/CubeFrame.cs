// ORIGIN - glowing seams on the outside of the cube, so the 3x3x3 structure reads clearly
// in the menu orbit and the ending shot. Each layer owns its own seams (parented to the layer
// pivot), so they turn with the layer, tinted with that layer's light colour.
// Only shown from outside: during play the walls hide them anyway, so they are switched off.
using System.Collections.Generic;
using UnityEngine;
using static Origin.World.CubeMetrics;

namespace Origin.World
{
    public static class CubeFrame
    {
        const float W = 0.22f;      // seam thickness
        const float Out = 0.08f;    // how far the seams stand off the walls

        public static List<GameObject> Build(CubeWorld world)
        {
            var parts = new List<GameObject>();
            int n = world.Grid.Size;
            float e = n * Pitch * 0.5f;
            float o = e + Out;
            float len = 2f * e + 2f * W;
            for (int y = 0; y < n; y++)
            {
                var pivot = world.LayerPivots[y];
                var mat = MaterialLibrary.Glow(RoomBuilder.LayerLightColor(y, n), 1.6f);
                var root = new GameObject("Seams").transform;
                root.SetParent(pivot, false);
                parts.Add(root.gameObject);

                // two horizontal rings per layer (slightly inset, so a dark gap shows between layers)
                foreach (float hy in new[] { W * 0.5f + 0.06f, Height - W * 0.5f - 0.06f })
                {
                    Bar(root, new Vector3(0f, hy, o), new Vector3(len, W, W), mat);
                    Bar(root, new Vector3(0f, hy, -o), new Vector3(len, W, W), mat);
                    Bar(root, new Vector3(o, hy, 0f), new Vector3(W, W, len), mat);
                    Bar(root, new Vector3(-o, hy, 0f), new Vector3(W, W, len), mat);
                }
                // vertical seams at every cell boundary on the four side faces
                for (int i = 0; i <= n; i++)
                {
                    float k = -e + i * Pitch;
                    var size = new Vector3(W, Height - 0.12f, W);
                    float cy = Height * 0.5f;
                    Bar(root, new Vector3(k, cy, o), size, mat);
                    Bar(root, new Vector3(k, cy, -o), size, mat);
                    Bar(root, new Vector3(o, cy, k), size, mat);
                    Bar(root, new Vector3(-o, cy, k), size, mat);
                }
                // grid on the roof of the top layer and the underside of the bottom layer
                if (y == n - 1 || y == 0)
                {
                    float gy = y == n - 1 ? Height + Out : -Out;
                    for (int i = 0; i <= n; i++)
                    {
                        float k = -e + i * Pitch;
                        Bar(root, new Vector3(k, gy, 0f), new Vector3(W, W, len), mat);
                        Bar(root, new Vector3(0f, gy, k), new Vector3(len, W, W), mat);
                    }
                }
            }
            return parts;
        }

        static void Bar(Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            var go = RoomBuilder.Box(parent, "Seam", pos, size, mat, false);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
