// ORIGIN - framed pictures on the room walls. Painted in code by default; the OriginTheme asset can
// replace them with any images (ORIGIN > Setup Project exports the built-in ones as PNG files to start from).
// Eight small procedural textures are made once and shared, so 26 pictures cost 8 materials.
// Each room gets one picture on a solid wall, chosen from its id, so the same room always
// shows the same picture: it doubles as a landmark ("the room with the red sun").
using System.Collections.Generic;
using Origin.Core;
using UnityEngine;
using static Origin.World.CubeMetrics;

namespace Origin.World
{
    public static class Paintings
    {
        const int Res = 128;
        public const int Count = 8;
        static Material[] canvases;
        static readonly Dictionary<Texture2D, Material> themed = new Dictionary<Texture2D, Material>();

        static readonly Color Ink = new Color(0.10f, 0.09f, 0.08f);
        static readonly Color Cream = new Color(0.86f, 0.80f, 0.66f);
        static readonly Color Rust = new Color(0.68f, 0.24f, 0.14f);
        static readonly Color Teal = new Color(0.16f, 0.42f, 0.46f);
        static readonly Color Ochre = new Color(0.82f, 0.62f, 0.22f);
        static readonly Color Slate = new Color(0.24f, 0.28f, 0.34f);

        public static void Place(RoomView view, List<KeyValuePair<Dir, Transform>> solidWalls)
        {
            if (solidWalls.Count == 0) return;
            int id = view.Id;
            var wall = solidWalls[(id * 7 + 3) % solidWalls.Count];
            // The wall sconce hangs on the north wall at +x: hang the picture left of it there.
            float x = wall.Key == Dir.North ? -1.4f : 0f;
            bool wide = id % 3 != 0;
            float w = wide ? 1.5f : 1.0f, h = wide ? 1.0f : 1.3f;
            Material canvas = null;
            var theme = MaterialLibrary.Theme;
            if (theme != null && theme.paintings != null && theme.paintings.Length > 0)
            {
                var tex = theme.paintings[id % theme.paintings.Length];
                if (tex != null)
                {
                    canvas = Themed(tex);
                    // a square image keeps the built-in frame shapes; any other image gets a frame of its own aspect
                    float aspect = tex.height > 0 ? (float)tex.width / tex.height : 1f;
                    if (Mathf.Abs(aspect - 1f) > 0.05f)
                    {
                        h = 1.15f;
                        w = Mathf.Clamp(h * aspect, 0.6f, 2.0f);
                        h = Mathf.Min(1.4f, w / aspect);
                    }
                }
            }
            if (canvas == null) canvas = Canvas(id % Count);
            Build(wall.Value, canvas, new Vector3(x, 2.35f, -(T * 0.5f + 0.03f)), w, h);
        }

        static void Build(Transform wallFrame, Material canvas, Vector3 center, float w, float h)
        {
            var root = new GameObject("Picture").transform;
            root.SetParent(wallFrame, false);
            root.localPosition = center;
            var wood = MaterialLibrary.ForSurface(SurfaceKind.Wood);
            const float f = 0.08f, d = 0.05f;
            // canvas: a thin box; its -z face (upright texture on Unity's cube) faces into the room
            RoomBuilder.Box(root, "Canvas", Vector3.zero, new Vector3(w, h, 0.02f), canvas, false);
            RoomBuilder.Box(root, "FrameTop", new Vector3(0f, h * 0.5f + f * 0.5f, 0f), new Vector3(w + 2f * f, f, d), wood, false);
            RoomBuilder.Box(root, "FrameBottom", new Vector3(0f, -h * 0.5f - f * 0.5f, 0f), new Vector3(w + 2f * f, f, d), wood, false);
            RoomBuilder.Box(root, "FrameLeft", new Vector3(-w * 0.5f - f * 0.5f, 0f, 0f), new Vector3(f, h, d), wood, false);
            RoomBuilder.Box(root, "FrameRight", new Vector3(w * 0.5f + f * 0.5f, 0f, 0f), new Vector3(f, h, d), wood, false);
        }

        static Material Themed(Texture2D tex)
        {
            if (themed.TryGetValue(tex, out var m) && m != null) return m;
            m = CanvasMaterial(tex, "ORIGIN_Picture_" + tex.name);
            themed[tex] = m;
            return m;
        }

        static Material CanvasMaterial(Texture2D tex, string name)
        {
            var m = new Material(MaterialLibrary.Lit(Color.white, 0.1f)) { name = name };
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            return m;
        }

        static Material Canvas(int index)
        {
            if (canvases == null) canvases = new Material[Count];
            if (canvases[index] != null) return canvases[index];
            canvases[index] = CanvasMaterial(Generate(index, false), "ORIGIN_Picture" + index);
            return canvases[index];
        }

        /// <summary>Paints one of the built-in pictures. readable = keep the CPU copy (the editor saves it as a PNG).</summary>
        public static Texture2D Generate(int index, bool readable)
        {
            var tex = new Texture2D(Res, Res, TextureFormat.RGBA32, true) { name = "ORIGIN_Picture" + index, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[Res * Res];
            for (int j = 0; j < Res; j++)
                for (int i = 0; i < Res; i++)
                {
                    float u = (i + 0.5f) / Res, v = (j + 0.5f) / Res;
                    var col = Paint(index, u, v);
                    // canvas grain and a dark vignette so it reads as an old painting
                    float grain = Mathf.PerlinNoise(i * 0.35f + index * 13f, j * 0.35f) * 0.12f - 0.06f;
                    float vig = 1f - 0.35f * Mathf.Pow(Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f, 3f);
                    col = (col + new Color(grain, grain, grain)) * vig;
                    col.a = 1f;
                    px[j * Res + i] = col;
                }
            tex.SetPixels32(px);
            tex.Apply(true, !readable);   // upload with mipmaps; free the CPU copy unless it is needed
            return tex;
        }

        static Color Paint(int index, float u, float v)
        {
            float cx = u - 0.5f, cy = v - 0.5f;
            float r = Mathf.Sqrt(cx * cx + cy * cy);
            switch (index)
            {
                case 0: // red sun over a dark sea
                {
                    var sky = Color.Lerp(Ochre, Cream, v);
                    if (v < 0.38f) return Color.Lerp(Slate, Ink, (0.38f - v) * 2f) + (Mathf.Sin(v * 90f) > 0.85f ? new Color(0.08f, 0.08f, 0.08f) : Color.clear);
                    float sun = Vector2.Distance(new Vector2(u, v), new Vector2(0.62f, 0.55f));
                    return sun < 0.16f ? Rust : sky;
                }
                case 1: // a 3x3 grid with one cell missing: the cube seen from above
                {
                    int gx = Mathf.Min(2, (int)(u * 3f)), gy = Mathf.Min(2, (int)(v * 3f));
                    float fx = u * 3f - gx, fy = v * 3f - gy;
                    bool line = fx < 0.08f || fx > 0.92f || fy < 0.08f || fy > 0.92f;
                    if (line) return Ink;
                    if (gx == 1 && gy == 1) return Ink * 1.4f;
                    return (gx + gy) % 2 == 0 ? Teal : Cream;
                }
                case 2: // concentric rings
                    return Mathf.Repeat(r * 9f, 1f) < 0.5f ? Rust : Cream;
                case 3: // blocks of colour
                {
                    if (Mathf.Abs(u - 0.34f) < 0.02f || Mathf.Abs(v - 0.62f) < 0.02f || (u > 0.34f && Mathf.Abs(u - 0.74f) < 0.02f) || (u < 0.34f && Mathf.Abs(v - 0.28f) < 0.02f)) return Ink;
                    if (u < 0.34f && v > 0.62f) return Rust;
                    if (u > 0.74f && v < 0.62f) return Teal;
                    if (u < 0.34f && v < 0.28f) return Ochre;
                    return Cream;
                }
                case 4: // stairs that only go down
                {
                    int step = (int)(u * 6f);
                    float top = 0.85f - step * 0.12f;
                    return v < top ? Color.Lerp(Slate, Ink, u) : Color.Lerp(Cream, Ochre, v);
                }
                case 5: // spiral
                {
                    float a = Mathf.Atan2(cy, cx) / (2f * Mathf.PI) + 0.5f;
                    return Mathf.Repeat(r * 6f - a, 1f) < 0.45f ? Teal : Cream;
                }
                case 6: // an eye
                {
                    float ex = cx / 0.42f, ey = cy / 0.22f;
                    float e = ex * ex + ey * ey;
                    if (e > 1f) return Color.Lerp(Slate, Ink, r);
                    if (r < 0.07f) return Ink;
                    if (r < 0.16f) return Teal;
                    return Cream;
                }
                default: // falling diagonal stripes
                    return Mathf.Repeat((u + v) * 5f, 1f) < 0.5f ? Ochre : Slate;
            }
        }
    }
}
