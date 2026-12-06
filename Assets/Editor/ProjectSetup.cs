#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GTZ.EditorTools
{
    /// <summary>
    /// При первом открытии проекта создаёт сцену Assets/Scenes/Zhytomyr.unity и добавляет её в Build Settings.
    /// Сама сцена пустая — весь мир строится кодом при нажатии Play (GameManager.Boot).
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/Zhytomyr.unity";

        static ProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(ScenePath)) CreateScene(true);
                EnsureLegacyInput();
            };
        }

        [MenuItem("GTZ/Створити або відкрити сцену Житомира")]
        public static void OpenOrCreate()
        {
            if (!File.Exists(ScenePath)) CreateScene(true);
            else EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("GTZ/Скинути збереження (PlayerPrefs)")]
        public static void ResetSave()
        {
            PlayerPrefs.DeleteAll();
            Debug.Log("[GTZ] Збереження скинуто");
        }

        /// <summary>Гарантирует наличие сцены (используется и сборкой из лаунчера).</summary>
        public static void EnsureScene()
        {
            if (!File.Exists(ScenePath)) CreateScene(false);
            else if (EditorBuildSettings.scenes.Length == 0)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        /// <summary>
        /// Игра читает клавиатуру через старый Input Manager. Если проект создан с «только Input System»,
        /// переключаем на Input Manager (0 = старый, 1 = новый, 2 = оба).
        /// </summary>
        public static void EnsureLegacyInput()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop != null && prop.intValue == 1)
            {
                prop.intValue = 0;
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[GTZ] Active Input Handling -> Input Manager (Old)");
            }
        }

        static void CreateScene(bool open)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var go = new GameObject("GTZ_Game");
            go.AddComponent<GameManager>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "GTZ Zhytomyr";
            PlayerSettings.companyName = "GTZ";
            AssetDatabase.Refresh();
            Debug.Log("[GTZ] Сцену створено: " + ScenePath + ". Натисніть Play.");
        }
    }
}
#endif
