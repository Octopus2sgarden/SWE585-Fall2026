// ORIGIN - editor tools: one-click project setup (scene, materials, theme asset), solvability check, default layout asset.
using System.IO;
using Origin.Core;
using Origin.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Origin.EditorTools
{
    public static class OriginEditorMenu
    {
        const string Root = "Assets/ORIGIN";
        const string ScenePath = Root + "/Scenes/Origin.unity";

        [MenuItem("ORIGIN/Setup Project (scene, materials, settings)", priority = 1)]
        public static void SetupProject()
        {
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Resources");
            Directory.CreateDirectory(Root + "/Layouts");
            AssetDatabase.Refresh();

            CreateMaterials();
            EnableUrpShadows();
            PlayerSettings.enableFrameTimingStats = true;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var go = new GameObject("ORIGIN");
            var boot = go.AddComponent<GameBootstrap>();
            boot.layoutAsset = CreateDefaultLayoutAsset(false);
            boot.theme = OriginThemeTools.CreateOrUpdate();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[ORIGIN] Project set up. Scene saved to " + ScenePath + ". Press Play.");
            EditorUtility.DisplayDialog("ORIGIN", "Setup complete.\n\nScene: " + ScenePath +
                "\nArt assets: " + OriginThemeTools.ThemePath + "\n\nPress Play to start. F1 opens the profiling menu.", "OK");
        }

        static void CreateMaterials()
        {
            // A primitive always gets the active pipeline's default material (URP Lit or built-in Standard).
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Material baseMat = probe.GetComponent<Renderer>().sharedMaterial;
            Object.DestroyImmediate(probe);
            if (baseMat == null) { Debug.LogWarning("[ORIGIN] Could not find a default material; runtime fallback will be used."); return; }

            var lit = new Material(baseMat) { name = "ORIGIN_Lit" };
            AssetDatabase.CreateAsset(lit, Root + "/Resources/ORIGIN_Lit.mat");

            var emissive = new Material(baseMat) { name = "ORIGIN_Emissive" };
            emissive.EnableKeyword("_EMISSION");
            emissive.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (emissive.HasProperty("_EmissionColor")) emissive.SetColor("_EmissionColor", Color.white);
            AssetDatabase.CreateAsset(emissive, Root + "/Resources/ORIGIN_Emissive.mat");
        }

        /// <summary>URP: allow shadows on point lights (needed for the shadowed-lights experiment).</summary>
        static void EnableUrpShadows()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null) return; // built-in pipeline: point light shadows work out of the box
            var so = new SerializedObject(rp);
            void SetBool(string name, bool v) { var p = so.FindProperty(name); if (p != null) p.boolValue = v; }
            void SetInt(string name, int v) { var p = so.FindProperty(name); if (p != null) p.intValue = v; }
            SetInt("m_AdditionalLightsRenderingMode", 1);   // per pixel
            SetBool("m_AdditionalLightShadowsSupported", true);
            SetInt("m_AdditionalLightsPerObjectLimit", 8);
            SetInt("m_AdditionalLightsShadowmapResolution", 4096);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);
            Debug.Log("[ORIGIN] URP asset '" + rp.name + "': additional light shadows enabled.");
        }

        [MenuItem("ORIGIN/Create Default Layout Asset", priority = 20)]
        static void CreateLayoutMenu() => Selection.activeObject = CreateDefaultLayoutAsset(true);

        static CubeLayout CreateDefaultLayoutAsset(bool forceNew)
        {
            Directory.CreateDirectory(Root + "/Layouts");
            string path = Root + "/Layouts/Origin3.asset";
            var existing = AssetDatabase.LoadAssetAtPath<CubeLayout>(path);
            if (existing != null && !forceNew) return existing;
            if (existing != null) path = AssetDatabase.GenerateUniqueAssetPath(path);
            var asset = ScriptableObject.CreateInstance<CubeLayout>();
            asset.data = DefaultLayouts.Origin3();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return asset;
        }

        [MenuItem("ORIGIN/Check Solvability", priority = 21)]
        public static void CheckSolvability()
        {
            var layout = Selection.activeObject as CubeLayout;
            var data = layout != null ? layout.data : DefaultLayouts.Origin3();
            Report(data, layout != null ? layout.name : "built-in Origin layout");
        }

        public static void Report(LayoutData data, string name)
        {
            var rep = Solvability.Check(data);
            Debug.Log($"[ORIGIN] Solvability of {name}:\n{rep}");
            EditorUtility.DisplayDialog("ORIGIN solvability",
                $"{name}\n\nSolvable: {rep.Solvable}\nCycle: {rep.period} turns\nSoft-lock states: {rep.softLockNodes}\n" +
                $"Rooms that can never reach the start: {(rep.roomsNeverReachingStart.Count == 0 ? "none" : string.Join(",", rep.roomsNeverReachingStart))}\n" +
                $"Shortest full run: {rep.solution.Count} moves, waits {rep.solutionRotationsWaited} turns\n\n(full route in the Console)", "OK");
        }
    }

    [CustomEditor(typeof(CubeLayout))]
    public class CubeLayoutEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            if (GUILayout.Button("Check solvability (simulate the full cycle)"))
                OriginEditorMenu.Report(((CubeLayout)target).data, target.name);
        }
    }
}
