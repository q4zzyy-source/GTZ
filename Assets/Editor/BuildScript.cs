#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GTZ.EditorTools
{
    /// <summary>
    /// Сборка игры под Windows. Вызывается из меню GTZ или лаунчером:
    /// Unity.exe -batchmode -quit -projectPath ... -executeMethod GTZ.EditorTools.BuildScript.BuildWindows
    /// </summary>
    public static class BuildScript
    {
        public const string OutputPath = "Build/Windows/GTZ.exe";

        [MenuItem("GTZ/Зібрати гру (Windows)")]
        public static void BuildWindows()
        {
            BuildTo(OutputPath);
        }

        /// <summary>Облачная сборка (GitHub Actions / GameCI): путь приходит в -customBuildPath.</summary>
        public static void BuildCI()
        {
            string path = GetArg("-customBuildPath");
            BuildTo(string.IsNullOrEmpty(path) ? OutputPath : path);
        }

        static string GetArg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        static void BuildTo(string outputPath)
        {
            ProjectSetup.EnsureScene();
            ProjectSetup.EnsureLegacyInput();
            ProjectSetup.EnsureRuntimeShaders();
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            PlayerSettings.productName = "GTZ Zhytomyr";
            PlayerSettings.companyName = "GTZ";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log("[GTZ] BUILD " + (ok ? "SUCCEEDED" : "FAILED") + ": " + report.summary.result + " -> " + outputPath);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
#endif
