// ORIGIN - turns the code-built look into real, editable assets.
// Creates Assets/ORIGIN_Content/ with the OriginTheme asset, one .mat file per surface, the eight
// built-in paintings as PNG files and the synthesized sounds as WAV files. The folder lives outside
// Assets/ORIGIN on purpose: replacing the scripts during an update never touches the user's art.
// Running it again only fills in what is missing; it never overwrites edited files.
using System.IO;
using Origin.Audio;
using Origin.World;
using UnityEditor;
using UnityEngine;

namespace Origin.EditorTools
{
    public static class OriginThemeTools
    {
        public const string ContentRoot = "Assets/ORIGIN_Content";
        public const string ThemePath = ContentRoot + "/OriginTheme.asset";
        const string MaterialDir = ContentRoot + "/Materials";
        const string PaintingDir = ContentRoot + "/Paintings";
        const string SoundDir = ContentRoot + "/Sounds/Built-in (reference)";
        const string PropDir = ContentRoot + "/Props";

        [MenuItem("ORIGIN/Create or Update Theme (art assets)", priority = 10)]
        static void CreateOrUpdateMenu()
        {
            var theme = CreateOrUpdate();
            Selection.activeObject = theme;
            EditorGUIUtility.PingObject(theme);
        }

        [MenuItem("ORIGIN/Select Theme", priority = 11)]
        static void SelectTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<OriginTheme>(ThemePath);
            if (theme == null) theme = CreateOrUpdate();
            Selection.activeObject = theme;
            EditorGUIUtility.PingObject(theme);
        }

        /// <summary>Makes sure the theme and its starter files exist and every empty slot that has a starter file is filled.</summary>
        public static OriginTheme CreateOrUpdate()
        {
            foreach (var d in new[] { ContentRoot, MaterialDir, PaintingDir, SoundDir, PropDir }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();

            var theme = AssetDatabase.LoadAssetAtPath<OriginTheme>(ThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<OriginTheme>();
                theme.EnsureSoundSlots();
                AssetDatabase.CreateAsset(theme, ThemePath);
            }

            CreateSurfaceMaterials(theme);
            ExportPaintings(theme);
            ExportSounds(false);
            WriteReadme();

            theme.EnsureSoundSlots();
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ORIGIN] Theme ready: " + ThemePath + " (materials, paintings, sound slots, prop slots).");
            return theme;
        }

        static Material BaseLit()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/ORIGIN/Resources/ORIGIN_Lit.mat");
            if (m != null) return m;
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            m = probe.GetComponent<Renderer>().sharedMaterial;
            Object.DestroyImmediate(probe);
            return m;
        }

        static void CreateSurfaceMaterials(OriginTheme theme)
        {
            var baseMat = BaseLit();
            if (baseMat == null) { Debug.LogWarning("[ORIGIN] No default material found; surface materials were not created."); return; }
            foreach (SurfaceKind s in System.Enum.GetValues(typeof(SurfaceKind)))
            {
                if (theme.Get(s) != null) continue;   // the user already chose one
                string path = $"{MaterialDir}/Surface_{s}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(baseMat) { name = "Surface_" + s };
                    MaterialLibrary.Defaults(s, out var c, out var sm, out var met);
                    MaterialLibrary.Configure(mat, c, sm, met);
                    AssetDatabase.CreateAsset(mat, path);
                }
                theme.Set(s, mat);
            }
        }

        static void ExportPaintings(OriginTheme theme)
        {
            var textures = new Texture2D[Paintings.Count];
            for (int i = 0; i < Paintings.Count; i++)
            {
                string path = $"{PaintingDir}/Painting_{i}.png";
                if (!File.Exists(path))
                {
                    var tex = Paintings.Generate(i, true);
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    AssetDatabase.ImportAsset(path);
                    if (AssetImporter.GetAtPath(path) is TextureImporter imp)
                    {
                        imp.wrapMode = TextureWrapMode.Clamp;
                        imp.mipmapEnabled = true;
                        imp.SaveAndReimport();
                    }
                }
                textures[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            if (theme.paintings == null || theme.paintings.Length == 0) theme.paintings = textures;
        }

        /// <summary>Writes every synthesized sound as a 16-bit WAV, as a reference to listen to or edit.
        /// They are not put in the slots: empty slots already play exactly these sounds.</summary>
        public static void ExportSounds(bool overwrite)
        {
            Directory.CreateDirectory(SoundDir);
            foreach (Sfx s in System.Enum.GetValues(typeof(Sfx)))
            {
                string path = $"{SoundDir}/{s}.wav";
                if (File.Exists(path) && !overwrite) continue;
                var clip = ProceduralAudio.Builtin(s);
                if (clip == null) continue;
                var data = new float[clip.samples * clip.channels];
                if (!clip.GetData(data, 0)) continue;
                WriteWav(path, data, clip.channels, clip.frequency);
            }
            AssetDatabase.Refresh();
        }

        static void WriteWav(string path, float[] samples, int channels, int rate)
        {
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int dataBytes = samples.Length * 2;
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + dataBytes);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                w.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                w.Write(16);
                w.Write((short)1);               // PCM
                w.Write((short)channels);
                w.Write(rate);
                w.Write(rate * channels * 2);    // byte rate
                w.Write((short)(channels * 2));  // block align
                w.Write((short)16);              // bits per sample
                w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                w.Write(dataBytes);
                foreach (var f in samples) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(f, -1f, 1f) * 32767f));
            }
        }

        static void WriteReadme()
        {
            string path = ContentRoot + "/README.txt";
            if (File.Exists(path)) return;
            File.WriteAllText(path,
                "ORIGIN content - your art lives here (outside Assets/ORIGIN, so script updates never delete it).\n\n" +
                "OriginTheme.asset   click it: every slot is in the Inspector. Empty slot = the built-in version.\n" +
                "Materials/          one material per surface. Change colour, drop a texture into Base Map / Normal Map.\n" +
                "Paintings/          the 8 built-in paintings as PNG. Paint over them or put your own images in the theme.\n" +
                "Sounds/Built-in/    the synthesized sounds as WAV, for reference. Drag your own clip into a sound slot.\n" +
                "Props/              put your models / prefabs here, then drag them into the Props slots.\n\n" +
                "Changes show up the next time you press Play.\n");
        }
    }

    [CustomEditor(typeof(OriginTheme))]
    public class OriginThemeEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("Empty slot = built-in version made in code. Changes apply the next time you press Play.", MessageType.Info);
            DrawDefaultInspector();
            EditorGUILayout.Space();
            if (GUILayout.Button("Fill empty slots with the starter files"))
                OriginThemeTools.CreateOrUpdate();
            if (GUILayout.Button("Re-export built-in sounds as WAV (overwrite)"))
                OriginThemeTools.ExportSounds(true);
            if (GUILayout.Button("Open the content folder"))
                EditorUtility.RevealInFinder(OriginThemeTools.ContentRoot + "/OriginTheme.asset");
        }
    }
}
