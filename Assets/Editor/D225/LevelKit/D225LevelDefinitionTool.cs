// D225LevelDefinitionTool.cs —— 关卡数据资产的批处理入口与自检（2026-12-08）
//
// 菜单：D225/关卡编辑器/1. 从旧数据重建资产
//       D225/关卡编辑器/2. 用资产生成全部场景
//       D225/关卡编辑器/9. 自检（导入比对 + 预览生成）
//
// 命令行：Unity.exe -batchmode -quit -projectPath <工程>
//   -executeMethod D225.Level.EditorTools.D225LevelDefinitionTool.SelfCheck -logFile -

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using D225.Interact;
using D225.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace D225.Level.EditorTools
{
    public static class D225LevelDefinitionTool
    {
        [MenuItem("D225/关卡编辑器/1. 从旧数据重建资产", priority = 20)]
        public static void RebuildAssetFromLegacy()
        {
            D225LevelDefinition definition = LoadOrCreate();
            Undo.RecordObject(definition, "从旧数据重建关卡资产");
            definition.ImportFromLegacy();
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            Debug.Log($"[D225] 关卡资产已从旧数据重建：{definition.scenes.Count} 个场景、" +
                      $"{definition.entries.Count} 条数据。");
        }

        [MenuItem("D225/关卡编辑器/2. 用资产生成全部场景", priority = 21)]
        public static void BuildAllFromAsset()
        {
            D225LevelDefinition definition = LoadOrCreate();
            string report = D225LevelBuilder.BuildAllScenes(definition.ToSceneSpecs(), definition.ToEntries());
            D225LevelBuilder.WriteBuildSettings(definition.ToSceneSpecs());
            Debug.Log(report);
        }

        public static D225LevelDefinition LoadOrCreate()
        {
            D225LevelDefinition definition =
                AssetDatabase.LoadAssetAtPath<D225LevelDefinition>(D225LevelDefinition.DefaultAssetPath);
            if (definition != null)
            {
                return definition;
            }

            string folder = Path.GetDirectoryName(D225LevelDefinition.DefaultAssetPath)
                ?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(folder) && !AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'),
                    Path.GetFileName(folder));
            }

            definition = D225LevelDefinition.CreateEmpty();
            definition.ImportFromLegacy();
            AssetDatabase.CreateAsset(definition, D225LevelDefinition.DefaultAssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[D225] 已创建关卡资产：" + D225LevelDefinition.DefaultAssetPath);
            return definition;
        }

        // ---------------------------------------------------------------- 自检

        [MenuItem("D225/关卡编辑器/9. 自检（导入比对 + 预览生成）", priority = 29)]
        public static void SelfCheck()
        {
            var problems = new List<string>();
            var sb = new StringBuilder();
            sb.AppendLine("【D225 关卡编辑器自检】");

            D225LevelDefinition definition = LoadOrCreate();
            definition.ImportFromLegacy();
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();

            // ---- 1. 场景表
            if (definition.scenes.Count != D225LevelLayoutData.Scenes.Length)
            {
                problems.Add($"场景数不一致：资产 {definition.scenes.Count} / 旧数据 {D225LevelLayoutData.Scenes.Length}");
            }
            else
            {
                for (int i = 0; i < definition.scenes.Count; i++)
                {
                    LevelSceneData a = definition.scenes[i];
                    D225LevelLayoutData.SceneSpec b = D225LevelLayoutData.Scenes[i];
                    if (a.key != b.Key || a.scenePath != b.ScenePath || Mathf.Abs(a.width - b.Width) > 0.0001f)
                    {
                        problems.Add($"场景 #{i} 不一致：{a.key}/{a.scenePath}");
                    }
                }
            }

            // ---- 2. 条目逐条比对
            if (definition.entries.Count != D225LevelLayoutData.Entries.Length)
            {
                problems.Add($"条目数不一致：资产 {definition.entries.Count} / 旧数据 {D225LevelLayoutData.Entries.Length}");
            }
            else
            {
                for (int i = 0; i < definition.entries.Count; i++)
                {
                    LevelEntryData a = definition.entries[i];
                    D225LevelLayoutData.Entry b = D225LevelLayoutData.Entries[i];
                    if (!SameEntry(a, b))
                    {
                        problems.Add($"条目 #{i} 不一致：{a.scene}/{a.name}");
                    }
                }
            }

            // ---- 3. 用资产数据预览生成一屏（不碰正式场景）
            const string previewPath = "Assets/Scenes/_Preview_LevelEditor.unity";
            try
            {
                D225LevelLayoutData.SceneSpec[] specs = definition.ToSceneSpecs();
                D225LevelLayoutData.SceneSpec template = specs.FirstOrDefault(s => s.Key == "F1K")
                                                          ?? specs.FirstOrDefault();
                if (template == null)
                {
                    problems.Add("资产里没有场景，无法预览生成。");
                }
                else
                {
                    var preview = new D225LevelLayoutData.SceneSpec
                    {
                        Key = template.Key,
                        Title = template.Title + "（预览）",
                        ScenePath = previewPath,
                        BackgroundPath = template.BackgroundPath,
                        Width = template.Width,
                        BackgroundCount = template.BackgroundCount,
                        EntryX = template.EntryX,
                        Goal = template.Goal,
                        Threat = template.Threat,
                    };

                    var previewEntries = definition.ToEntries()
                        .Where(e => e.Scene == template.Key).ToArray();

                    D225LevelBuilder.BuildOneScene(preview, previewEntries);

                    if (!File.Exists(previewPath))
                    {
                        problems.Add("预览场景没有生成：" + previewPath);
                    }
                    else
                    {
                        EditorSceneManager.OpenScene(previewPath, OpenSceneMode.Single);
                        int doors = UnityEngine.Object.FindObjectsOfType<SceneDoor>(true).Length;
                        int spawns = UnityEngine.Object.FindObjectsOfType<SceneSpawnPoint>(true).Length;
                        int expectedDoors = previewEntries.Count(e => e.ObjectKind == D225LevelLayoutData.Kind.Door);
                        int expectedSpawns = previewEntries.Count(e => e.ObjectKind == D225LevelLayoutData.Kind.Spawn);

                        if (doors != expectedDoors)
                        {
                            problems.Add($"预览场景门数量 {doors}，应为 {expectedDoors}");
                        }

                        if (spawns != expectedSpawns)
                        {
                            problems.Add($"预览场景出生点数量 {spawns}，应为 {expectedSpawns}");
                        }

                        sb.AppendLine($"· 预览生成：{template.Key}，门 {doors}/{expectedDoors}，出生点 {spawns}/{expectedSpawns}");
                    }
                }
            }
            catch (Exception ex)
            {
                problems.Add("预览生成抛异常：" + ex.Message);
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (File.Exists(previewPath))
                {
                    AssetDatabase.DeleteAsset(previewPath);
                }

                AssetDatabase.Refresh();
            }

            if (problems.Count == 0)
            {
                sb.AppendLine($"PASS：{definition.scenes.Count} 个场景、{definition.entries.Count} 条数据与旧数据一致，预览生成正常。");
                Debug.Log(sb.ToString());
            }
            else
            {
                foreach (string problem in problems)
                {
                    sb.AppendLine("✗ " + problem);
                }

                sb.AppendLine($"FAIL：{problems.Count} 个问题。");
                Debug.LogError(sb.ToString());
            }
        }

        static bool SameEntry(LevelEntryData a, D225LevelLayoutData.Entry b)
        {
            return string.Equals(a.scene, b.Scene, StringComparison.Ordinal)
                   && string.Equals(a.group, b.Group, StringComparison.Ordinal)
                   && a.kind == D225LevelDefinition.FromLegacyKind(b.ObjectKind)
                   && string.Equals(a.name, b.Name, StringComparison.Ordinal)
                   && Mathf.Abs(a.x - b.X) < 0.0001f
                   && Mathf.Abs(a.y - b.Y) < 0.0001f
                   && Mathf.Abs(a.w - b.W) < 0.0001f
                   && Mathf.Abs(a.h - b.H) < 0.0001f
                   && Mathf.Abs(a.scaleX - b.ScaleX) < 0.0001f
                   && Mathf.Abs(a.scaleY - b.ScaleY) < 0.0001f
                   && string.Equals(a.assetPath, b.AssetPath, StringComparison.Ordinal)
                   && a.sorting == b.Sorting
                   && string.Equals(a.layer, b.Layer, StringComparison.Ordinal)
                   && string.Equals(a.note, b.Note, StringComparison.Ordinal)
                   && string.Equals(a.extraKey, b.ExtraKey, StringComparison.Ordinal)
                   && string.Equals(a.extraValue, b.ExtraValue, StringComparison.Ordinal)
                   && string.Equals(a.doorScene, b.DoorScene, StringComparison.Ordinal)
                   && string.Equals(a.doorSpawn, b.DoorSpawn, StringComparison.Ordinal)
                   && string.Equals(a.doorPlate, b.DoorPlate, StringComparison.Ordinal)
                   && a.doorLocked == b.DoorLocked
                   && string.Equals(a.doorFlag, b.DoorFlag, StringComparison.Ordinal);
        }
    }
}
