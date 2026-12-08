using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 批处理接线工具：给六个正式场景各加一个挂 <see cref="EnemySceneLayout"/> 的「Enemy Encounters」对象并保存。
///
/// 为什么要单独一个批处理入口：菜单 3 一次只能处理当前打开的场景，六个场景要开着 Unity 点六次，
/// 中途漏点、忘记 Ctrl+S 都很难发现；批处理一次性做完并且能直接从日志核对每个场景的预期鬼怪数。
///
/// 命令行调用：
/// Unity.exe -batchmode -nographics -quit -projectPath &lt;工程&gt; -executeMethod EnemyEncounterWiring.RunAll
/// </summary>
public static class EnemyEncounterWiring
{
    private static readonly string[] ScenePaths =
    {
        "Assets/Scenes/Scene_A_Dorm.unity",
        "Assets/Scenes/Scene_B_Corridor.unity",
        "Assets/Scenes/Scene_C_Hall.unity",
        "Assets/Scenes/Scene_Room_222.unity",
        "Assets/Scenes/Scene_Room_226.unity",
        "Assets/Scenes/Scene_Room_Utility.unity",
    };

    /// <summary>给六个场景补「Enemy Encounters」对象；已经接过的跳过，不重复加。</summary>
    [MenuItem("D225/鬼怪/6. 一键接线全部场景")]
    public static void WireAll()
    {
        int wired = 0;
        foreach (string path in ScenePaths)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            EnemySceneLayout existing = scene.GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<EnemySceneLayout>(true))
                .FirstOrDefault(layout => layout != null);
            if (existing != null)
            {
                Debug.Log("[D225] 已接线，跳过：" + path);
                continue;
            }

            EnemySceneLayout layout = EnemyDemoSetup.AddEncounterLayout(scene);
            if (layout == null)
            {
                Debug.LogError("[D225] 接线失败：" + path);
                continue;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            wired++;
            Debug.Log("[D225] 接线完成：" + path + "（预期鬼怪 " + EnemySceneLayout.ExpectedCount(scene.name) + " 只）");
        }

        Debug.Log("[D225] 接线结束，本次新增 " + wired + " 个场景。");
    }

    /// <summary>批处理入口：接线 + 重建音效表（把 Audio/SFX 下新增的音效登记进 D225_SfxLibrary）。</summary>
    public static void RunAll()
    {
        WireAll();
        D225.Audio.EditorTools.D225SfxBuilder.BuildLibrary();
        AssetDatabase.SaveAssets();
        Debug.Log("[D225] RunAll 结束。");
    }
}
