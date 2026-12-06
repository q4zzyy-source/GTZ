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
                EnsureRuntimeShaders();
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

        /// <summary>
        /// Материалы-шаблоны в Resources: без них Unity выкидывает шейдер Standard из сборки и всё рисуется розовым.
        /// Плюс туман не вырезается из шейдеров (иначе в сборке не будет дымки).
        /// </summary>
        public static void EnsureRuntimeShaders()
        {
            const string dir = "Assets/Resources/GTZ";
            Directory.CreateDirectory(dir);
            var std = Shader.Find("Standard");
            if (std != null)
            {
                MakeMat(dir + "/BaseStandard.mat", std, false, false);
                MakeMat(dir + "/BaseEmissive.mat", std, true, false);
                MakeMat(dir + "/BaseTextured.mat", std, false, true);
                MakeMat(dir + "/BaseTexturedEmissive.mat", std, true, true);
            }
            var sky = Shader.Find("Skybox/Procedural");
            if (sky != null && !File.Exists(dir + "/Sky.mat")) AssetDatabase.CreateAsset(new Material(sky), dir + "/Sky.mat");

            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs != null && gs.Length > 0)
            {
                var so = new SerializedObject(gs[0]);
                SetInt(so, "m_FogStripping", 1);
                SetBool(so, "m_FogKeepLinear", true);
                SetBool(so, "m_FogKeepExp", true);
                SetBool(so, "m_FogKeepExp2", true);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
        }

        static void MakeMat(string path, Shader sh, bool emissive, bool textured)
        {
            if (File.Exists(path)) return;
            var m = new Material(sh);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            if (textured) m.mainTexture = Texture2D.whiteTexture;
            AssetDatabase.CreateAsset(m, path);
        }

        static void SetInt(SerializedObject so, string name, int v) { var p = so.FindProperty(name); if (p != null) p.intValue = v; }
        static void SetBool(SerializedObject so, string name, bool v) { var p = so.FindProperty(name); if (p != null) p.boolValue = v; }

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
