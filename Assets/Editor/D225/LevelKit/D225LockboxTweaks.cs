// D225LockboxTweaks.cs —— 楼长室 / 密码箱 / 227 纸条（2026-12-11）
//
// 本轮谜题链：
//   227 宿舍桌上读到写着 2026 的纸条
//     → 二楼走廊尽头的楼长室（原多余配电室）打开密码箱
//     → 拿到一楼大厅舍管室钥匙
//     → 进舍管室拿备用保险丝
//
// 门牌对应：
//   B/Door_227 → Scene_Room_227（227 宿舍，纸条）
//   B/Door_228 → Scene_Room_Utility（改为楼长室，密码箱）
//
// 只改数据资产并重建相关场景；运行时逻辑见 LockboxPuzzle。

using System.Linq;
using D225.Interact;
using D225.Quest;
using UnityEditor;
using UnityEngine;

namespace D225.Level.EditorTools
{
    public static class D225LockboxTweaks
    {
        const string LeaderRoomBgPath = "Assets/Art/Level/D225_BG_LeaderRoom_AI.png";
        const string DormBgPath = "Assets/Art/Level/D225_BG_Dorm_AI.png";
        const string LockboxPrefabPath = "Assets/Prefabs/Items/D225_Puzzle_Lockbox.prefab";
        const string NotePrefabPath = "Assets/Prefabs/Items/D225_Clue_Note2026.prefab";
        const string QuestControllerPath = "Assets/Prefabs/Items/D225_QuestController.prefab";
        const string UiCanvasPath = "Assets/Prefabs/UI/D225_Canvas.prefab";

        [MenuItem("D225/关卡编辑器/22. 应用楼长室 / 密码箱 / 227 纸条", priority = 42)]
        public static void ApplyMenu()
        {
            Apply(true);
            EditorUtility.DisplayDialog("楼长室与密码箱", "已更新关卡数据并重建 B / C / 楼长室 / 227 场景。", "好");
        }

        /// <summary>批处理入口。</summary>
        public static void ApplyBatch()
        {
            Apply(true);
        }

        /// <summary>只更新楼长室（调密码箱位置时用，避免重刷 B/C/227）。</summary>
        [MenuItem("D225/关卡编辑器/23. 只重建楼长室（密码箱位置）", priority = 43)]
        public static void RebuildLeaderRoomMenu()
        {
            RebuildLeaderRoomBatch();
            EditorUtility.DisplayDialog("楼长室", "已按数据资产重建楼长室，密码箱位置已更新。", "好");
        }

        /// <summary>批处理入口：只重建楼长室。</summary>
        public static void RebuildLeaderRoomBatch()
        {
            D225LevelDefinition definition = D225LevelDefinitionTool.LoadOrCreate();
            if (definition.FindScene("RUTIL") == null)
            {
                Debug.LogError("[D225] 关卡数据缺少 RUTIL，无法重建楼长室。");
                return;
            }

            Undo.RecordObject(definition, "重建楼长室");
            ApplyLeaderRoom(definition);
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();

            Debug.Log(D225LevelBuilder.BuildOneSceneByKey(
                "RUTIL", definition.ToSceneSpecs(), definition.ToEntries()));
        }

        public static void Apply(bool buildScenes)
        {
            D225LevelDefinition definition = D225LevelDefinitionTool.LoadOrCreate();
            if (definition.FindScene("B") == null || definition.FindScene("C") == null ||
                definition.FindScene("RUTIL") == null)
            {
                Debug.LogError("[D225] 关卡数据缺少 B / C / RUTIL，无法应用楼长室改造。");
                return;
            }

            Undo.RecordObject(definition, "应用楼长室 / 密码箱 / 227 纸条");

            ApplyCorridorAndKeeperDoor(definition);
            ApplyLeaderRoom(definition);
            ApplyRoom227(definition);
            D225FloorContentFixup.UpdateQuestObjectives();

            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            Debug.Log("[D225] 楼长室 / 密码箱 / 227 纸条数据已更新。");

            if (!buildScenes)
            {
                return;
            }

            foreach (string key in new[] { "B", "C", "RUTIL", "R227" })
            {
                Debug.Log(D225LevelBuilder.BuildOneSceneByKey(
                    key, definition.ToSceneSpecs(), definition.ToEntries()));
            }

            D225LevelBuilder.WriteBuildSettings(definition.ToSceneSpecs());
        }

        // ------------------------------------------------------------------ 走廊

        static void ApplyCorridorAndKeeperDoor(D225LevelDefinition definition)
        {
            LevelSceneData b = definition.FindScene("B");
            b.goal = "去 227 宿舍找密码纸条，在楼长室打开密码箱，拿到舍管室钥匙";
            b.threat = "巡逻—调查—追逐（二楼走廊）";

            Set(definition, "B", "Door_227", e =>
            {
                e.doorScene = "Scene_Room_227";
                e.doorSpawn = "RoomEntry";
                e.doorPlate = "227";
                e.doorLocked = false;
                e.doorFlag = string.Empty;
                e.note = "227 宿舍：门没锁，桌上有一张写着 2026 的纸条";
            });

            Set(definition, "B", "Door_228", e =>
            {
                e.doorScene = "Scene_Room_Utility";
                e.doorSpawn = "UtilityEntry";
                e.doorPlate = "楼长室";
                e.doorLocked = false;
                e.doorFlag = string.Empty;
                e.note = "楼长室：原二楼多余的配电室，桌上有密码箱";
            });

            Upsert(definition, Spawn("B", "Spawn_228", 14.03f, "228",
                "从楼长室回到二楼走廊的落点：楼长室门口"));

            // 门禁钥匙不再放在二楼值班台，改由楼长室密码箱给出。
            Remove(definition, "B", "Item_StairKey");

            Set(definition, "B", "Hint_Device", e =>
            {
                e.x = 12.8f;
                e.extraValue = "227 宿舍再往里是楼长室——密码箱要四位数字，密码在 227 的纸条上。";
            });

            LevelSceneData c = definition.FindScene("C");
            c.goal = "用楼长室的钥匙打开舍管室拿保险丝，再到门厅启动出口联动装置并撤离";

            Set(definition, "C", "Door_Keeper", e =>
            {
                e.doorLocked = false;
                e.doorFlag = "StairKeyAcquired";
                e.note = "舍管室：用楼长室密码箱里的钥匙开；保险丝在里面";
            });

            Set(definition, "C", "Hint_Keeper", e =>
            {
                e.extraValue = "舍管室的门锁着——钥匙在二楼楼长室的密码箱里。";
            });
        }

        // ------------------------------------------------------------------ 楼长室

        static void ApplyLeaderRoom(D225LevelDefinition definition)
        {
            LevelSceneData room = definition.FindScene("RUTIL");
            room.title = "二楼楼长室";
            room.backgroundPath = LeaderRoomBgPath;
            room.goal = "在楼长室打开密码箱，拿到一楼大厅舍管室的钥匙";
            room.threat = "密码箱一打开，楼长就从右门冲进来。往左进柜躲避";

            Remove(definition, "RUTIL", "BG_Utility");
            Upsert(definition, new LevelEntryData
            {
                scene = "RUTIL", group = "BG", kind = LevelEntryKind.Background,
                name = "BG_LeaderRoom", x = 4.8f, y = 0f, scaleX = 0.5f, scaleY = 0.5f,
                assetPath = LeaderRoomBgPath, sorting = -100, layer = "Default",
                note = "楼长室：值班桌、钥匙板、文件柜；桌上摆密码箱",
            });

            Set(definition, "RUTIL", "Wall_Left", e => e.note = "楼长室左墙");
            Set(definition, "RUTIL", "Wall_Right", e => e.note = "楼长室右墙（回走廊的门）");
            Set(definition, "RUTIL", "Ground", e => e.note = "楼长室地面");
            Set(definition, "RUTIL", "Ceiling", e => e.note = "楼长室天花板");

            Set(definition, "RUTIL", "Hiding_Locker", e =>
            {
                e.x = 2.0f;
                e.note = "楼长室墙角的储物柜：走廊来人时可以躲一下";
            });

            Set(definition, "RUTIL", "Door_ToCorridor", e =>
            {
                e.x = 8.55f;
                e.doorScene = "Scene_B_Corridor";
                e.doorSpawn = "228";
                e.doorPlate = "楼长室";
                e.doorLocked = false;
                e.doorFlag = string.Empty;
                e.note = "回二楼走廊的门（与 B 区 228 门成对）";
            });

            Set(definition, "RUTIL", "Spawn_UtilityEntry", e =>
            {
                e.x = 7.8f;
                e.note = "从走廊 228 号门（楼长室）进来时的落点";
            });

            Set(definition, "RUTIL", "CP_Utility", e => e.x = 6.9f);

            Upsert(definition, new LevelEntryData
            {
                scene = "RUTIL", group = "Interactables", kind = LevelEntryKind.Prefab,
                name = "Puzzle_Lockbox", x = 4.4f, y = -0.05f, scaleX = 0.35f, scaleY = 0.35f,
                assetPath = LockboxPrefabPath, sorting = 0, layer = "Default",
                note = "楼长室桌上的四位数字密码箱：读 227 纸条后打开，给舍管室钥匙",
            });

            Upsert(definition, Hint("RUTIL", "Hint_Leader", 4.0f,
                "楼长室的桌上放着一只密码箱——四位数字，得先找到密码。"));
            Upsert(definition, Hint("RUTIL", "Hint_Lockbox", 4.2f,
                "拨轮停在 0000。密码会不会写在 227 宿舍的纸条上？"));

            Set(definition, "RUTIL", "Hint_Utility", e =>
            {
                e.x = 3.2f;
                e.extraValue = "这里原来是二楼的配电室，配电箱搬去三楼后改成了楼长室。";
            });
        }

        // ------------------------------------------------------------------ 227 宿舍

        static void ApplyRoom227(D225LevelDefinition definition)
        {
            Upsert(definition, new LevelSceneData
            {
                key = "R227",
                title = "227 宿舍",
                scenePath = "Assets/Scenes/Scene_Room_227.unity",
                backgroundPath = DormBgPath,
                width = 9.6f,
                backgroundCount = 1,
                entryX = 1.4f,
                goal = "在 227 宿舍找到写着四位数字的纸条",
                threat = "房间中间有墙缝爬行种，先照墙缝再靠近",
            });

            definition.entries.RemoveAll(e => e != null && e.scene == "R227");

            Upsert(definition, new LevelEntryData
            {
                scene = "R227", group = "BG", kind = LevelEntryKind.Background,
                name = "BG_Dorm", x = 4.8f, y = 0f, scaleX = 0.5f, scaleY = 0.5f,
                assetPath = DormBgPath, sorting = -100, layer = "Default",
                note = "227 宿舍背景（同 A 区图）",
            });
            Upsert(definition, Collider("R227", "Ground", 4.8f, -2.74f, 10.4f, 1f, "227 房间地面"));
            Upsert(definition, Collider("R227", "Wall_Left", -0.2f, 0f, 0.4f, 5.4f, "左墙内表面 x=0"));
            Upsert(definition, Collider("R227", "Wall_Right", 9.8f, 0f, 0.4f, 5.4f, "右墙内表面 x=9.6"));
            Upsert(definition, Collider("R227", "Ceiling", 4.8f, 2.6f, 10.4f, 0.4f, "防跳出画面"));

            Upsert(definition, new LevelEntryData
            {
                scene = "R227", group = "Interactables", kind = LevelEntryKind.Prefab,
                name = "Clue_Note2026", x = 6.8f, y = -0.5f, scaleX = 0.4f, scaleY = 0.4f,
                assetPath = NotePrefabPath, sorting = 0, layer = "Default",
                note = "227 宿舍桌上的纸条：写着 2026，是楼长室密码箱的密码",
            });

            Upsert(definition, Door("R227", "Door_ToCorridor", 0.49f,
                "Scene_B_Corridor", "227", "227", false, string.Empty,
                "227 的门：回 B 区走廊，落点 Spawn_227"));
            Upsert(definition, Spawn("R227", "Spawn_RoomEntry", 1.4f, "RoomEntry",
                "从走廊 227 号门进来时的落点"));
            Upsert(definition, new LevelEntryData
            {
                scene = "R227", group = "Waypoints", kind = LevelEntryKind.Waypoint,
                name = "Encounter_CrawlerCrack", x = 4.8f, y = -2.24f, scaleX = 1f, scaleY = 1f,
                layer = "Default", note = "227 房间中间的墙缝爬行种",
            });
            Upsert(definition, Checkpoint("R227", "CP_Room_227", 4.8f, "227 房间中段检查点"));

            Upsert(definition, Hint("R227", "Hint_Note", 2.4f,
                "靠窗的桌上压着一张从笔记本上撕下来的纸条。"));

            Upsert(definition, Prefab("R227", "Quest", "QuestController", QuestControllerPath,
                "任务进度根节点；每场景一个"));
            Upsert(definition, Prefab("R227", "UI", "UI_Canvas", UiCanvasPath,
                "全局 HUD；每场景一个"));
        }

        // ------------------------------------------------------------------ 小工具

        static LevelEntryData Collider(string scene, string name, float x, float y, float w, float h, string note)
        {
            return new LevelEntryData
            {
                scene = scene, group = "Collision", kind = LevelEntryKind.Collider,
                name = name, x = x, y = y, w = w, h = h, sorting = 0, layer = "Default", note = note,
            };
        }

        static LevelEntryData Door(string scene, string name, float x, string target, string spawn,
                                   string plate, bool locked, string flag, string note)
        {
            return new LevelEntryData
            {
                scene = scene, group = "Doors", kind = LevelEntryKind.Door,
                name = name, x = x, y = -0.5f, w = 0.99f, h = 2.68f, sorting = -45, layer = "Default",
                doorScene = target, doorSpawn = spawn, doorPlate = plate, doorLocked = locked,
                doorFlag = flag, note = note,
            };
        }

        static LevelEntryData Spawn(string scene, string name, float x, string spawnId, string note)
        {
            return new LevelEntryData
            {
                scene = scene, group = "Spawns", kind = LevelEntryKind.Spawn,
                name = name, x = x, y = -1.04f, w = 0.4f, h = 1.6f, sorting = 0, layer = "Default",
                extraKey = "Spawn", extraValue = spawnId, note = note,
            };
        }

        static LevelEntryData Checkpoint(string scene, string name, float x, string note)
        {
            return new LevelEntryData
            {
                scene = scene, group = "Checkpoints", kind = LevelEntryKind.Checkpoint,
                name = name, x = x, y = -1.04f, sorting = 0, layer = "Default", note = note,
            };
        }

        static LevelEntryData Hint(string scene, string name, float x, string text)
        {
            return new LevelEntryData
            {
                scene = scene, group = "Hints", kind = LevelEntryKind.Hint,
                name = name, x = x, y = -1.04f, w = 1.6f, h = 2.4f, sorting = 0, layer = "Default",
                extraKey = "Text", extraValue = text, note = "路牌提示",
            };
        }

        static LevelEntryData Prefab(string scene, string group, string name, string path, string note)
        {
            return new LevelEntryData
            {
                scene = scene, group = group, kind = LevelEntryKind.Prefab,
                name = name, x = 0f, y = 0f, scaleX = 1f, scaleY = 1f,
                assetPath = path, sorting = 0, layer = "Default", note = note,
            };
        }

        static void Set(D225LevelDefinition definition, string scene, string name,
                        System.Action<LevelEntryData> apply)
        {
            LevelEntryData entry = definition.entries.FirstOrDefault(
                e => e != null && e.scene == scene && e.name == name);
            if (entry == null)
            {
                Debug.LogWarning($"[D225] 数据里找不到 {scene}/{name}，跳过。");
                return;
            }

            apply(entry);
        }

        static void Remove(D225LevelDefinition definition, string scene, string name)
        {
            int removed = definition.entries.RemoveAll(
                e => e != null && e.scene == scene && e.name == name);
            if (removed == 0)
            {
                Debug.LogWarning($"[D225] 要删除的 {scene}/{name} 不存在。");
            }
        }

        static void Upsert(D225LevelDefinition definition, LevelEntryData entry)
        {
            LevelEntryData existing = definition.entries.FirstOrDefault(
                e => e != null && e.scene == entry.scene && e.name == entry.name);
            if (existing == null)
            {
                definition.entries.Add(entry);
                return;
            }

            existing.group = entry.group;
            existing.kind = entry.kind;
            existing.x = entry.x;
            existing.y = entry.y;
            existing.w = entry.w;
            existing.h = entry.h;
            existing.scaleX = entry.scaleX;
            existing.scaleY = entry.scaleY;
            existing.assetPath = entry.assetPath;
            existing.sorting = entry.sorting;
            existing.layer = entry.layer;
            existing.note = entry.note;
            existing.extraKey = entry.extraKey;
            existing.extraValue = entry.extraValue;
            existing.doorScene = entry.doorScene;
            existing.doorSpawn = entry.doorSpawn;
            existing.doorPlate = entry.doorPlate;
            existing.doorLocked = entry.doorLocked;
            existing.doorFlag = entry.doorFlag;
        }

        static void Upsert(D225LevelDefinition definition, LevelSceneData scene)
        {
            LevelSceneData existing = definition.FindScene(scene.key);
            if (existing == null)
            {
                definition.scenes.Add(scene);
                return;
            }

            existing.title = scene.title;
            existing.scenePath = scene.scenePath;
            existing.backgroundPath = scene.backgroundPath;
            existing.width = scene.width;
            existing.backgroundCount = scene.backgroundCount;
            existing.entryX = scene.entryX;
            existing.goal = scene.goal;
            existing.threat = scene.threat;
        }
    }
}
