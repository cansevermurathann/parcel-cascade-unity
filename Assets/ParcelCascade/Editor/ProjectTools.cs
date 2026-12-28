using System.IO;
using ParcelCascade.Unity;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ParcelCascade.Editor
{
    public static class ProjectTools
    {
        [MenuItem("Parcel Cascade/Create Editable Level Catalog")]
        public static void CreateCatalog()
        {
            const string path = "Assets/Resources/LevelCatalog.asset";
            if (AssetDatabase.LoadAssetAtPath<LevelCatalog>(path) != null) { Selection.activeObject = AssetDatabase.LoadAssetAtPath<LevelCatalog>(path); return; }
            Directory.CreateDirectory("Assets/Resources");
            var catalog = ScriptableObject.CreateInstance<LevelCatalog>();
            AssetDatabase.CreateAsset(catalog, path); AssetDatabase.SaveAssets(); Selection.activeObject = catalog;
        }

        [MenuItem("Parcel Cascade/Open Game Scene")]
        public static void OpenScene() => EditorSceneManager.OpenScene("Assets/Scenes/ParcelCascade.unity");

        [MenuItem("Parcel Cascade/Build Windows Prototype")]
        public static void BuildWindows()
        {
            Directory.CreateDirectory("Builds/Windows");
            var report = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/ParcelCascade.unity" },
                "Builds/Windows/ParcelCascade.exe", BuildTarget.StandaloneWindows64, BuildOptions.Development);
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Unity build failed.");
        }
    }
}
