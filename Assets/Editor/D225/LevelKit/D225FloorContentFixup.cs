// D225FloorContentFixup.cs —— 三层楼改造的内容修正（2026-12-07）
//
// 本轮把配电室从二楼设备间搬到三楼，保险丝放到一楼舍管室，因此：
//   · 任务栏的 7 条目标顺序与文案要跟着改（原来写死「二楼设备间」「走廊的配电箱」）；
//   · 改完 UI 之后重建场景，让新目标随预制体进入七个场景。
//
// 用法（Unity 菜单）：
//   D225/关卡/4. 刷新任务文案（三层楼）
//
// 命令行：
//   Unity.exe -batchmode -quit -projectPath <工程>
//     -executeMethod D225.Level.EditorTools.D225FloorContentFixup.BuildFloors -logFile -

using System.Collections.Generic;
using System.IO;
using System.Text;
using D225.Interact;
using D225.Level;
using D225.Quest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace D225.Level.EditorTools
{
    public static class D225FloorContentFixup
    {
        const string QuestControllerPath = "Assets/Prefabs/Items/D225_QuestController.prefab";

        // 依赖顺序：手电 → 便笺 → 227 密码纸条 → 楼长室密码箱取钥匙 → 舍管室保险丝 → 三楼供电 → 一楼大厅出口。
        static readonly (PuzzleFlag flag, string text)[] Objectives =
        {
            (PuzzleFlag.FlashlightAcquired, "调查 225 宿舍桌面，找到手电筒"),
            (PuzzleFlag.DutyNoteRead, "读一下桌面便笺，去 224 宿舍看看"),
            (PuzzleFlag.Note2026Read, "去 227 宿舍，找到写着四位数字的纸条"),
            (PuzzleFlag.StairKeyAcquired, "打开二楼楼长室的密码箱，拿到舍管室钥匙"),
            (PuzzleFlag.FuseAcquired, "下一楼，用钥匙打开舍管室，找到备用保险丝"),
            (PuzzleFlag.PowerRestored, "上三楼配电室，把保险丝装进配电箱恢复供电"),
            (PuzzleFlag.EvacuationComplete, "从一楼大厅的大门离开"),
        };

        [MenuItem("D225/关卡/5. 校验场景门与出生点", priority = 14)]
        public static void ValidateMenu()
        {
            string report = Validate();
            Debug.Log(report);
            EditorUtility.DisplayDialog("关卡校验", report, "好");
        }

        /// <summary>批处理入口：只校验，不弹窗。</summary>
        public static void ValidateBatch()
        {
            Debug.Log(Validate());
        }

        /// <summary>
        /// 逐个打开关卡场景，检查每扇场景门的目标场景是否存在、目标出生点 id 是否真的在那边。
        /// 手工拖场景最容易错的就是「门指向的 spawnId 和目标场景里的 id 差一个字」，跑一次就能定位。
        /// </summary>
        public static string Validate()
        {
            return Validate(D225LevelLayoutData.Scenes, D225LevelLayoutData.Entries);
        }

        /// <summary>按给定关卡数据校验（关卡编辑器用）。</summary>
        public static string Validate(D225LevelLayoutData.SceneSpec[] sceneSpecs,
                                      D225LevelLayoutData.Entry[] entries)
        {
            var report = new StringBuilder("【D225 场景门校验】\n");
            var spawnIds = new Dictionary<string, HashSet<string>>();
            int checkedDoors = 0;
            int problems = 0;

            foreach (D225LevelLayoutData.SceneSpec spec in sceneSpecs)
            {
                if (!File.Exists(spec.ScenePath))
                {
                    report.AppendLine("✗ 场景缺失：" + spec.ScenePath);
                    problems++;
                    continue;
                }

                EditorSceneManager.OpenScene(spec.ScenePath, OpenSceneMode.Single);
                foreach (SceneDoor door in Object.FindObjectsOfType<SceneDoor>(true))
                {
                    if (string.IsNullOrEmpty(door.SceneName))
                    {
                        if (!door.IsLocked)
                        {
                            report.AppendLine("✗ " + spec.Key + "/" + door.name + "：没有目标场景，也不是锁门。");
                            problems++;
                        }

                        continue;
                    }

                    checkedDoors++;
                    string targetPath = "Assets/Scenes/" + door.SceneName + ".unity";
                    if (!File.Exists(targetPath))
                    {
                        report.AppendLine("✗ " + spec.Key + "/" + door.name + " → 场景不存在：" + door.SceneName);
                        problems++;
                        continue;
                    }

                    HashSet<string> ids = GetSpawnIds(door.SceneName, spawnIds);
                    if (!string.IsNullOrEmpty(door.SpawnId) && !ids.Contains(door.SpawnId))
                    {
                        report.AppendLine("✗ " + spec.Key + "/" + door.name + " → " + door.SceneName +
                                          " 里没有出生点「" + door.SpawnId + "」（那边有：" +
                                          string.Join(", ", ids) + "）");
                        problems++;
                    }
                }
            }

            foreach (D225LevelLayoutData.SceneSpec spec in sceneSpecs)
            {
                bool inBuild = false;
                foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                {
                    if (string.Equals(scene.path, spec.ScenePath, System.StringComparison.OrdinalIgnoreCase))
                    {
                        inBuild = true;
                        break;
                    }
                }

                if (!inBuild)
                {
                    report.AppendLine("✗ 不在 Build Settings：" + spec.ScenePath);
                    problems++;
                }
            }

            report.AppendLine(problems == 0
                ? $"全部通过：{sceneSpecs.Length} 个场景、{checkedDoors} 扇门。"
                : $"发现 {problems} 个问题。");
            return report.ToString();
        }

        static HashSet<string> GetSpawnIds(string sceneName, Dictionary<string, HashSet<string>> cache)
        {
            if (cache.TryGetValue(sceneName, out HashSet<string> cached))
            {
                return cached;
            }

            var ids = new HashSet<string>();
            string path = "Assets/Scenes/" + sceneName + ".unity";
            if (File.Exists(path))
            {
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (SceneSpawnPoint point in Object.FindObjectsOfType<SceneSpawnPoint>(true))
                {
                    if (!string.IsNullOrEmpty(point.SpawnId))
                    {
                        ids.Add(point.SpawnId);
                    }
                }
            }

            cache[sceneName] = ids;
            return ids;
        }

        [MenuItem("D225/关卡/4. 刷新任务文案（三层楼）", priority = 13)]
        public static void UpdateQuestObjectivesMenu()
        {
            bool ok = UpdateQuestObjectives();
            EditorUtility.DisplayDialog("任务文案",
                ok ? "已更新 D225_QuestController.prefab 的目标。" : "更新失败，请看 Console。", "好");
        }

        /// <summary>批处理入口：先改任务文案，再重建九个关卡场景并写入 Build Settings。</summary>
        public static void BuildFloors()
        {
            Debug.Log("[D225] ===== 三层楼改造：刷新任务文案 =====");
            UpdateQuestObjectives();
            Debug.Log("[D225] ===== 三层楼改造：重建关卡场景 =====");
            D225LevelBuilder.BuildAll();
        }

        public static bool UpdateQuestObjectives()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(QuestControllerPath);
            if (prefab == null)
            {
                Debug.LogError("[D225] 找不到任务预制体：" + QuestControllerPath);
                return false;
            }

            PuzzleObjectiveTracker tracker = prefab.GetComponentInChildren<PuzzleObjectiveTracker>(true);
            if (tracker == null)
            {
                Debug.LogError("[D225] " + QuestControllerPath + " 上没有 PuzzleObjectiveTracker。");
                return false;
            }

            var so = new SerializedObject(tracker);
            SerializedProperty steps = so.FindProperty("steps");
            if (steps == null)
            {
                Debug.LogError("[D225] PuzzleObjectiveTracker 找不到 steps 字段（字段改名了？）。");
                return false;
            }

            steps.arraySize = Objectives.Length;
            for (int i = 0; i < Objectives.Length; i++)
            {
                SerializedProperty step = steps.GetArrayElementAtIndex(i);
                step.FindPropertyRelative("completedFlag").enumValueIndex = (int)Objectives[i].flag;
                step.FindPropertyRelative("objective").stringValue = Objectives[i].text;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tracker);
            AssetDatabase.SaveAssets();

            Debug.Log("[D225] 任务文案已更新为三层楼顺序：" + Objectives.Length + " 条。");
            return true;
        }
    }
}
