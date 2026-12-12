using System.Collections.Generic;
using D225.Characters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 按表给楼长和女舍管绑定皮肤。
///
/// 为什么要有这个工具：EnemySceneLayout 的 outfits 是按场景、按鬼名配置的，
/// 六个场景手动一条条填容易漏、也容易把名字打错；这里把「哪个场景哪只鬼换皮肤」写成表，
/// 跑一次就按表重建所有场景的 outfits，可重复执行。
///
/// 命令行：Unity.exe -batchmode -nographics -quit -projectPath &lt;工程&gt; -executeMethod EnemyOutfitSetup.ApplyAll
/// </summary>
public static class EnemyOutfitSetup
{
    private const string WardenFramesPath = "Assets/D225_ZombieWarden/D225_ZombieWardenFrames.asset";
    private const string WardenFacingPath = "Assets/D225_ZombieWarden/Resources/D225_WardenFacingFrames.asset";
    private const string FemaleDormWardenFramesPath = "Assets/D225_FemaleDormWarden/Resources/D225_FemaleDormWardenFrames.asset";

    /// <summary>哪个场景的哪只鬼换成楼长皮肤。没列出的鬼保持旧贴图。</summary>
    private static readonly Dictionary<string, string[]> WardenActorsByScene = new Dictionary<string, string[]>
    {
        { "Assets/Scenes/Scene_A_Dorm.unity", new string[0] },
        { "Assets/Scenes/Scene_B_Corridor.unity", new[] { EnemySceneLayout.LeaderGhostName } },
        { "Assets/Scenes/Scene_C_Hall.unity", new string[0] },
        // 222（蹲姿伏击）和 226（纯听觉）留给后面的伏击种 / 听声兽
        { "Assets/Scenes/Scene_Room_222.unity", new string[0] },
        { "Assets/Scenes/Scene_Room_226.unity", new string[0] },
        { "Assets/Scenes/Scene_Room_Utility.unity", new[] { EnemySceneLayout.LeaderGhostName } },
    };

    /// <summary>女舍管的场景绑定使用右向帧的镜像。</summary>
    private static readonly Dictionary<string, string[]> FemaleDormWardenActorsByScene = new Dictionary<string, string[]>
    {
        { "Assets/Scenes/Scene_C_Hall.unity", new[] { EnemySceneLayout.FemaleDormWardenName } },
    };

    [MenuItem("D225/鬼怪/7. 一键配置楼长皮肤（按表）")]
    public static void ApplyAll()
    {
        var frames = AssetDatabase.LoadAssetAtPath<CharacterFrameSet>(WardenFramesPath);
        var facing = AssetDatabase.LoadAssetAtPath<D225.Characters.WardenFacingFrames>(WardenFacingPath);
        if (frames == null || facing == null)
        {
            Debug.LogError("[D225] 找不到楼长帧集或左向帧集：" + WardenFramesPath + " / " + WardenFacingPath);
            return;
        }

        int changed = 0;
        foreach (KeyValuePair<string, string[]> entry in WardenActorsByScene)
        {
            if (!System.IO.File.Exists(entry.Key))
            {
                Debug.LogWarning("[D225] 场景不存在，跳过：" + entry.Key);
                continue;
            }

            Scene scene = EditorSceneManager.OpenScene(entry.Key, OpenSceneMode.Single);
            EnemySceneLayout layout = FindLayout(scene);
            if (layout == null)
            {
                Debug.LogWarning("[D225] 场景里没有 EnemySceneLayout，跳过：" + entry.Key);
                continue;
            }

            string[] actors = entry.Value;
            ApplyOutfits(layout, actors, frames, facing);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            changed++;
            Debug.Log("[D225] 已配置 " + entry.Key + "：" + (actors.Length == 0 ? "保持旧贴图" : string.Join("、", actors) + " 用楼长皮肤"));
        }

        var femaleDormWardenFrames = AssetDatabase.LoadAssetAtPath<CharacterFrameSet>(FemaleDormWardenFramesPath);
        if (femaleDormWardenFrames == null)
        {
            Debug.LogError("[D225] 找不到女舍管帧集：" + FemaleDormWardenFramesPath);
            return;
        }

        foreach (KeyValuePair<string, string[]> entry in FemaleDormWardenActorsByScene)
        {
            if (!System.IO.File.Exists(entry.Key))
            {
                Debug.LogWarning("[D225] 场景不存在，跳过：" + entry.Key);
                continue;
            }

            Scene scene = EditorSceneManager.OpenScene(entry.Key, OpenSceneMode.Single);
            EnemySceneLayout layout = FindLayout(scene);
            if (layout == null)
            {
                Debug.LogWarning("[D225] 场景里没有 EnemySceneLayout，跳过：" + entry.Key);
                continue;
            }

            ApplyOutfits(layout, entry.Value, femaleDormWardenFrames, null);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            changed++;
            Debug.Log("[D225] 已配置 " + entry.Key + "：" + string.Join("、", entry.Value) + " 用女舍管皮肤");
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[D225] 皮肤配置结束，处理了 " + changed + " 个场景。");
    }

    internal static void ApplyForNewLayout(string scenePath, EnemySceneLayout layout)
    {
        if (FemaleDormWardenActorsByScene.TryGetValue(scenePath, out string[] femaleDormWardenActors) && femaleDormWardenActors.Length > 0)
        {
            var femaleDormWardenFrames = AssetDatabase.LoadAssetAtPath<CharacterFrameSet>(FemaleDormWardenFramesPath);
            if (femaleDormWardenFrames != null)
            {
                ApplyOutfits(layout, femaleDormWardenActors, femaleDormWardenFrames, null);
                return;
            }

            Debug.LogError("[D225] 找不到女舍管帧集：" + FemaleDormWardenFramesPath, layout);
            return;
        }

        if (!WardenActorsByScene.TryGetValue(scenePath, out string[] actors) || actors.Length == 0) return;

        var frames = AssetDatabase.LoadAssetAtPath<CharacterFrameSet>(WardenFramesPath);
        var facing = AssetDatabase.LoadAssetAtPath<WardenFacingFrames>(WardenFacingPath);
        if (frames == null || facing == null)
        {
            Debug.LogError("[D225] 找不到楼长鬼怪的双向动画资源。", layout);
            return;
        }

        ApplyOutfits(layout, actors, frames, facing);
    }

    private static void ApplyOutfits(EnemySceneLayout layout, string[] actors, CharacterFrameSet frames,
        WardenFacingFrames facing)
    {
        var serialized = new SerializedObject(layout);
        SerializedProperty outfits = serialized.FindProperty("outfits");
        outfits.arraySize = actors.Length;
        for (int i = 0; i < actors.Length; i++)
        {
            SerializedProperty item = outfits.GetArrayElementAtIndex(i);
            item.FindPropertyRelative("actorName").stringValue = actors[i];
            item.FindPropertyRelative("frames").objectReferenceValue = frames;
            item.FindPropertyRelative("facingFrames").objectReferenceValue = facing;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static EnemySceneLayout FindLayout(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            EnemySceneLayout layout = root.GetComponentInChildren<EnemySceneLayout>(true);
            if (layout != null)
            {
                return layout;
            }
        }

        return null;
    }
}
