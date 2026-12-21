#nullable enable
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Glinianka.EditorTools
{
    /// <summary>
    /// Konfiguracja projektu (zadanie "Projekt Unity, Meta XR SDK, repozytorium, CI"):
    /// trzy sceny w Build Settings, PlayerSettings, Active Input Handling = Both (klawiatura w podgladzie + Input System).
    /// Uruchamiane automatycznie raz na sesje edytora oraz z menu Glinianka/Setup Project.
    /// Batchmode: Unity.exe -batchmode -quit -projectPath . -executeMethod Glinianka.EditorTools.ProjectSetup.Setup
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public static readonly string[] ScenePaths =
        {
            "Assets/Scenes/Pracownia.unity",
            "Assets/Scenes/Piecownia.unity",
            "Assets/Scenes/StanowiskoMalarskie.unity"
        };

        private const string SessionKey = "Glinianka.ProjectSetup.Done";

        static ProjectSetup()
        {
            EditorApplication.delayCall += AutoSetupOnce;
        }

        private static void AutoSetupOnce()
        {
            if (SessionState.GetBool(SessionKey, false)) return;
            SessionState.SetBool(SessionKey, true);
            EnsureBuildSettings();
            EnsureInputHandling();
        }

        [MenuItem("Glinianka/Setup Project (scenes + build settings)")]
        public static void Setup()
        {
            EnsureScenes();
            EnsureBuildSettings();
            EnsureInputHandling();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[Glinianka] Projekt skonfigurowany: sceny w Build Settings, Active Input Handling = Both.");
        }

        /// <summary>Tworzy brakujace sceny (Pracownia, Piecownia, StanowiskoMalarskie) z korzeniem sceny.</summary>
        public static void EnsureScenes()
        {
            Directory.CreateDirectory("Assets/Scenes");
            foreach (string path in ScenePaths)
            {
                if (File.Exists(path)) continue;
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var root = new GameObject("SceneRoot");
                root.transform.position = Vector3.zero;
                EditorSceneManager.SaveScene(scene, path);
                Debug.Log("[Glinianka] Utworzono scene " + path);
            }
        }

        /// <summary>Ustawia trzy sceny w Build Settings (kolejnosc: Pracownia, Piecownia, StanowiskoMalarskie).</summary>
        public static void EnsureBuildSettings()
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            foreach (string path in ScenePaths)
            {
                object? asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                if (asset != null) list.Add(new EditorBuildSettingsScene(path, true));
            }
            if (list.Count == 0) return;
            bool same = EditorBuildSettings.scenes.Length == list.Count;
            if (same)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (EditorBuildSettings.scenes[i].path != list[i].path || !EditorBuildSettings.scenes[i].enabled) { same = false; break; }
                }
            }
            if (!same) EditorBuildSettings.scenes = list.ToArray();
        }

        /// <summary>Active Input Handling = Both (2): legacy Input dla klawiatury w podgladzie i Input System dla XR.</summary>
        public static void EnsureInputHandling()
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            SerializedProperty? prop = so.FindProperty("activeInputHandler");
            if (prop != null && prop.intValue != 2)
            {
                prop.intValue = 2;
                so.ApplyModifiedProperties();
            }
        }

        /// <summary>Podstawowe ustawienia gracza (nazwa, firma, docelowe 60 FPS).</summary>
        public static void ConfigurePlayer()
        {
            if (PlayerSettings.productName != "Glinianka VR") PlayerSettings.productName = "Glinianka VR";
            if (PlayerSettings.companyName != "ClayCraft") PlayerSettings.companyName = "ClayCraft";
        }
    }
}
