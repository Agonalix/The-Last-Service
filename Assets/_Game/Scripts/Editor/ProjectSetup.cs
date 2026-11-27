using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastService.EditorTools
{
    /// <summary>Menú "The Last Service" con la configuración inicial del proyecto.</summary>
    public static class ProjectSetup
    {
        const string ScenesFolder = "Assets/_Game/Scenes";
        const string GameScene = ScenesFolder + "/Game.unity";
        const string TemplateScene = "Assets/Scenes/SampleScene.unity"; // trae cámara + Global Light 2D de URP

        [MenuItem("The Last Service/1. Configurar proyecto y crear escena Game")]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (!AssetDatabase.IsValidFolder(ScenesFolder))
                AssetDatabase.CreateFolder("Assets/_Game", "Scenes");

            if (!File.Exists(GameScene))
            {
                if (!AssetDatabase.CopyAsset(TemplateScene, GameScene))
                {
                    EditorUtility.DisplayDialog("The Last Service", "No pude copiar " + TemplateScene, "OK");
                    return;
                }
            }

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            if (Object.FindFirstObjectByType<Game>() == null)
            {
                var go = new GameObject("Game");
                go.AddComponent<Game>();
                EditorSceneManager.MarkSceneDirty(scene);
            }
            EditorSceneManager.SaveScene(scene);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(GameScene, true) };

            PlayerSettings.companyName = "Little Red Studio";
            PlayerSettings.productName = "The Last Service";
            PlayerSettings.WebGL.decompressionFallback = true; // el build carga aunque el servidor no mande Content-Encoding
            PlayerSettings.defaultWebScreenWidth = 1280;            // 16:9, igual que el arte
            PlayerSettings.defaultWebScreenHeight = 720;
            // Plantilla web con la pantalla de carga del juego (Assets/WebGLTemplates/TheLastService).
            if (Directory.Exists("Assets/WebGLTemplates/TheLastService"))
                PlayerSettings.WebGL.template = "PROJECT:TheLastService";

            if (AssetDatabase.IsValidFolder(ArtImportSettings.ArtFolder))
                AssetDatabase.ImportAsset(ArtImportSettings.ArtFolder, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);

            AssetDatabase.SaveAssets();
            Debug.Log("[The Last Service] Listo: escena Game creada, Build Settings y Player Settings actualizados. Dale Play.");
        }

        [MenuItem("The Last Service/2. Cambiar plataforma a Web")]
        public static void SwitchToWeb()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("The Last Service",
                    "No está instalado 'Web Build Support'.\nUnity Hub → Installs → 6000.0.80f1 → Add modules → Web Build Support.", "OK");
                return;
            }
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
        }
    }
}
