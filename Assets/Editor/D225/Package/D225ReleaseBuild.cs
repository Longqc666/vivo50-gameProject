using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace D225.EditorTools
{
    /// <summary>打包《逃离宿舍楼》Windows 版：只带正式流程场景，输出到 Build/逃离宿舍楼。</summary>
    public static class D225ReleaseBuild
    {
        private const string ProductName = "逃离宿舍楼";
        private const string OutputDir = "Build/逃离宿舍楼";

        private static readonly string[] Scenes =
        {
            "Assets/Scenes/Scene_Boot.unity",
            "Assets/Scenes/Scene_A_Dorm.unity",
            "Assets/Scenes/Scene_B_Corridor.unity",
            "Assets/Scenes/Scene_C_Hall.unity",
            "Assets/Scenes/Scene_Room_224.unity",
            "Assets/Scenes/Scene_Room_226.unity",
            "Assets/Scenes/Scene_Room_222.unity",
            "Assets/Scenes/Scene_Room_Utility.unity",
            "Assets/Scenes/Scene_Floor3_Power.unity",
            "Assets/Scenes/Scene_Floor1_Keeper.unity",
            "Assets/Scenes/Scene_Floor3_Corridor.unity",
            "Assets/Scenes/Scene_Room_227.unity",
        };

        [MenuItem("D225/流程/10. 打包《逃离宿舍楼》")]
        public static void BuildMenu()
        {
            bool success = Build(out string message);
            EditorUtility.DisplayDialog("打包《逃离宿舍楼》", message, "好");
            if (!success)
            {
                Debug.LogError(message);
            }
        }

        /// <summary>批处理入口：不弹窗，失败时返回非零退出码。</summary>
        public static void BuildBatch()
        {
            bool success = Build(out string message);
            Debug.Log(message);
            if (!success)
            {
                EditorApplication.Exit(1);
            }
        }

        private static bool Build(out string message)
        {
            PlayerSettings.productName = ProductName;
            AssetDatabase.SaveAssets();

            Directory.CreateDirectory(OutputDir);
            string exePath = Path.Combine(OutputDir, ProductName + ".exe");
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            message = $"【{ProductName} 打包】\n结果：{summary.result}\n产物：{exePath}\n" +
                      $"大小：{summary.totalSize / (1024f * 1024f):0.0} MB\n用时：{summary.totalTime}";
            return summary.result == BuildResult.Succeeded;
        }
    }
}
