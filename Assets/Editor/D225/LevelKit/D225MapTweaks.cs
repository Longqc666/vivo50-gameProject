// D225MapTweaks.cs —— 二楼楼梯直通、一楼舍管室门、三楼走廊（2026-12-08）
//
// 本轮布局：
//   二楼走廊（B，5 屏）：走廊 ×3 → 上楼梯（→三楼走廊）→ 下楼梯（→一楼大厅）
//   一楼（C，3 屏）：楼梯间 → 一楼走廊（舍管室门口，GroundHall 背景）→ 门厅
//   三楼走廊（F3C，2 屏）：下楼梯（回二楼）→ 走廊（配电室 + 两扇锁门）
//
// 规则改动：
//   · 二楼到一楼大厅不再经过「钥匙 + 供电」的楼梯门，下楼梯直接进 C 区；
//   · 门禁钥匙改为开一楼舍管室的门（C 区新增 Door_Keeper，requiredFlag = StairKeyAcquired）；
//   · 出口联动装置只要求供电。
//
// 只改数据资产并重建相关场景；RegionCatalog / 测试在别处同步改。

using System.Linq;
using D225.Interact;
using UnityEditor;
using UnityEngine;

namespace D225.Level.EditorTools
{
    public static class D225MapTweaks
    {
        const string CorridorPath = "Assets/Art/Level/D225_BG_Corridor_AI.png";
        const string StairsUpPath = "Assets/Art/Level/D225_BG_StairsUp_AI.png";
        const string StairsDownPath = "Assets/Art/Level/D225_BG_Stairs_AI.png";
        const string GroundHallPath = "Assets/Art/Level/D225_BG_GroundHall_AI.png";
        const string KeeperRoomPath = "Assets/Art/Level/D225_BG_KeeperRoom_AI.png";

        [MenuItem("D225/关卡编辑器/20. 应用二楼楼梯 / 一楼舍管室 / 三楼走廊", priority = 40)]
        public static void ApplyDesignMenu()
        {
            ApplyDesign(true);
        }

        /// <summary>批处理入口。</summary>
        public static void ApplyDesignBatch()
        {
            ApplyDesign(true);
        }

        /// <summary>按数据资产校验门与出生点（批处理用）。</summary>
        public static void ValidateAssetBatch()
        {
            D225LevelDefinition definition = D225LevelDefinitionTool.LoadOrCreate();
            Debug.Log(D225FloorContentFixup.Validate(definition.ToSceneSpecs(), definition.ToEntries()));
        }

        [MenuItem("D225/关卡编辑器/21. 一楼走廊换二楼背景 + 舍管室换新美术", priority = 41)]
        public static void ApplyKeeperArtMenu()
        {
            ApplyKeeperArt(true);
        }

        /// <summary>一楼走廊那屏改用二楼走廊图；舍管室换成新的 D225_BG_KeeperRoom_AI。</summary>
        public static void ApplyKeeperArtBatch()
        {
            ApplyKeeperArt(true);
        }

        public static void ApplyKeeperArt(bool buildScenes)
        {
            D225LevelDefinition definition = D225LevelDefinitionTool.LoadOrCreate();
            Undo.RecordObject(definition, "一楼走廊 / 舍管室换图");

            // 一楼走廊：和二楼同一张走廊图，舍管室门正对图上最右边那扇门（x=17.4）
            Remove(definition, "C", "BG_GroundHall");
            Upsert(definition, new LevelEntryData
            {
                scene = "C", group = "BG", kind = LevelEntryKind.Background,
                name = "BG_Corridor1F", x = 14.4f, y = 0f, scaleX = 0.5f, scaleY = 0.5f,
                assetPath = CorridorPath, sorting = -100, layer = "Default",
                note = "一楼走廊：复用二楼走廊图；最右边那扇门就是舍管室",
            });

            // 舍管室：换成专用美术图（钥匙板、值班台、床）
            Remove(definition, "F1K", "BG_Dorm");
            Upsert(definition, new LevelEntryData
            {
                scene = "F1K", group = "BG", kind = LevelEntryKind.Background,
                name = "BG_KeeperRoom", x = 4.8f, y = 0f, scaleX = 0.5f, scaleY = 0.5f,
                assetPath = KeeperRoomPath, sorting = -100, layer = "Default",
                note = "舍管室：左边是门，中间值班台，右边能坐的床",
            });

            // 门对上新图左边的门；玩家从门口进来落在 1.5
            Set(definition, "F1K", "Door_ToCorridor", e => e.x = 1.05f);
            Set(definition, "F1K", "Spawn_KeeperEntry", e => e.x = 1.8f);

            // 保险丝放在值班台桌面上（图里桌面的高度约 y=-0.2）
            Set(definition, "F1K", "Item_Fuse", e => { e.x = 4.6f; e.y = -0.15f; });
            Set(definition, "F1K", "CP_F1K_Entry", e => e.x = 4.8f);
            Set(definition, "F1K", "Hint_Fuse", e =>
            {
                e.x = 2.6f;
                e.extraValue = "值班台上有备用保险丝——拿走它，去三楼配电室装上";
            });

            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            Debug.Log("[D225] 一楼走廊改用二楼走廊图，舍管室换成新美术图。");

            if (!buildScenes)
            {
                return;
            }

            foreach (string key in new[] { "C", "F1K" })
            {
                Debug.Log(D225LevelBuilder.BuildOneSceneByKey(
                    key, definition.ToSceneSpecs(), definition.ToEntries()));
            }

            D225LevelBuilder.WriteBuildSettings(definition.ToSceneSpecs());
        }

        public static void ApplyDesign(bool buildScenes)
        {
            D225LevelDefinition definition = D225LevelDefinitionTool.LoadOrCreate();
            if (definition.FindScene("B") == null || definition.FindScene("C") == null)
            {
                Debug.LogError("[D225] 关卡数据里缺少 B 或 C 区。");
                return;
            }

            Undo.RecordObject(definition, "应用二楼楼梯 / 一楼舍管室 / 三楼走廊");

            ApplySecondFloor(definition);
            ApplyFirstFloor(definition);
            ApplyKeeperRoom(definition);
            ApplyThirdFloor(definition);
            ApplyPowerRoom(definition);
            ApplyExitSwitchPrefab();

            D225FloorContentFixup.UpdateQuestObjectives();

            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            Debug.Log("[D225] 二楼楼梯 / 一楼舍管室 / 三楼走廊的数据已更新。");

            if (!buildScenes)
            {
                return;
            }

            string[] keys = { "F3C", "B", "C", "F1K", "F3" };
            foreach (string key in keys)
            {
                string report = D225LevelBuilder.BuildOneSceneByKey(
                    key, definition.ToSceneSpecs(), definition.ToEntries());
                Debug.Log(report);
            }

            D225LevelBuilder.WriteBuildSettings(definition.ToSceneSpecs());
        }

        // ------------------------------------------------------------------ 二楼

        static void ApplySecondFloor(D225LevelDefinition definition)
        {
            LevelSceneData b = definition.FindScene("B");
            b.width = 48f;
            b.backgroundCount = 5;
            b.title = "区域B 二楼走廊与楼梯";

            Set(definition, "B", "Ground", e => { e.x = 24f; e.w = 49.6f; });
            Set(definition, "B", "Ceiling", e => { e.x = 24f; e.w = 49.6f; });
            Set(definition, "B", "Wall_Right", e => e.x = 48.8f);

            // 上楼梯 → 三楼走廊
            Set(definition, "B", "Door_Stairs3F", e =>
            {
                e.x = 32.8f;
                e.doorPlate = "三楼";
                e.doorScene = "Scene_Floor3_Corridor";
                e.doorSpawn = "3FEntry";
                e.note = "上楼梯：通往三楼走廊，配电室在走廊尽头";
            });
            Set(definition, "B", "Spawn_From3F", e => e.x = 32.8f);

            // 下楼梯 → 一楼大厅（C 区）
            Remove(definition, "B", "Door_Keeper");
            Upsert(definition, Door("B", "Door_DownHall", 42.7f,
                "Scene_C_Hall", "FromStairs", "一楼大厅", false, string.Empty,
                "下楼梯：直接通往一楼大厅（C 区楼梯间）"));

            // 二楼不再有「钥匙 + 供电」的楼梯门，回程落点统一在 42.7
            Remove(definition, "B", "Puzzle_StairDoor");
            Remove(definition, "B", "Spawn_FromKeeper");
            Set(definition, "B", "Spawn_FromStairs", e => e.x = 42.7f);
            Set(definition, "B", "CP_B_Stair", e => e.x = 42.7f);

            Upsert(definition, Hint("B", "Hint_StairsUp", 30.4f,
                "上楼梯：三楼走廊。配电室在走廊尽头。"));
            Upsert(definition, Hint("B", "Hint_StairsDown", 40.4f,
                "下楼梯：一楼大厅。舍管室在一楼，钥匙在二楼楼长室的密码箱里。"));
        }

        // ------------------------------------------------------------------ 一楼

        static void ApplyFirstFloor(D225LevelDefinition definition)
        {
            LevelSceneData c = definition.FindScene("C");
            c.width = 28.8f;
            c.backgroundCount = 3;
            c.title = "区域C 一楼楼梯间、走廊与门厅";

            // 原来的「楼梯间 + 门厅」中间插一屏一楼走廊（GroundHall），舍管室的门开在这一屏
            Upsert(definition, new LevelEntryData
            {
                scene = "C", group = "BG", kind = LevelEntryKind.Background,
                name = "BG_GroundHall", x = 14.4f, y = 0f, scaleX = 0.5f, scaleY = 0.5f,
                assetPath = GroundHallPath, sorting = -100, layer = "Default",
                note = "一楼走廊：左边通楼梯间，右边的门洞就是舍管室，再往右是门厅",
            });

            // 门厅那一屏（原 9.6–19.2）整体右移 9.6，变成 19.2–28.8
            Shift(definition, "C", "BG_Lobby", 9.6f);
            Shift(definition, "C", "Hiding_Locker_1", 9.6f);
            Shift(definition, "C", "Hiding_Locker_2", 9.6f);
            Shift(definition, "C", "Puzzle_ExitSwitch", 9.6f);
            Shift(definition, "C", "Trigger_Evacuation", 9.6f);
            Shift(definition, "C", "CP_C_Hall", 9.6f);
            Shift(definition, "C", "Patrol_WP_2", 9.6f);
            Shift(definition, "C", "Patrol_WP_3", 9.6f);

            Set(definition, "C", "Ground", e => { e.x = 14.4f; e.w = 30.0f; });
            Set(definition, "C", "Ceiling", e => { e.x = 12.8f; e.w = 25.6f; });
            Set(definition, "C", "Wall_Far", e => e.x = 29.0f);
            Set(definition, "C", "Vision_Hall", e => e.x = 18.8f);

            // 舍管室的门：开在一楼走廊右侧门洞，需要楼长室密码箱里的钥匙
            Upsert(definition, Door("C", "Door_Keeper", 17.4f,
                "Scene_Floor1_Keeper", "KeeperEntry", "舍管室", false, "StairKeyAcquired",
                "舍管室：用楼长室密码箱里的钥匙开；保险丝在里面的桌上"));
            Upsert(definition, Spawn("C", "Spawn_FromKeeper", 17.4f, "FromKeeper",
                "从舍管室回到一楼走廊的落点"));
            Upsert(definition, Hint("C", "Hint_Keeper", 15.6f,
                "舍管室的门锁着——钥匙在二楼楼长室的密码箱里。"));
        }

        static void ApplyKeeperRoom(D225LevelDefinition definition)
        {
            Set(definition, "F1K", "Door_ToCorridor", e =>
            {
                e.doorScene = "Scene_C_Hall";
                e.doorSpawn = "FromKeeper";
                e.doorPlate = "一楼走廊";
                e.note = "出门回一楼走廊（舍管室门洞）";
            });
        }

        // ------------------------------------------------------------------ 三楼

        static void ApplyThirdFloor(D225LevelDefinition definition)
        {
            Upsert(definition, new LevelSceneData
            {
                key = "F3C",
                title = "三楼走廊",
                scenePath = "Assets/Scenes/Scene_Floor3_Corridor.unity",
                backgroundPath = StairsDownPath,
                width = 19.2f,
                backgroundCount = 2,
                entryX = 1.4f,
                goal = "穿过三楼走廊，进配电室把保险丝装进配电箱",
                threat = "墙脚有爬行种，可用手电照退",
            });

            Upsert(definition, new LevelEntryData
            {
                scene = "F3C", group = "BG", kind = LevelEntryKind.Background,
                name = "BG_StairsDown", x = 4.8f, y = 0f, scaleX = 0.5f, scaleY = 0.5f,
                assetPath = StairsDownPath, sorting = -100, layer = "Default",
                note = "三楼楼梯口：下楼的楼梯，回二楼",
            });
            Upsert(definition, new LevelEntryData
            {
                scene = "F3C", group = "BG", kind = LevelEntryKind.Background,
                name = "BG_Corridor", x = 14.4f, y = 0f, scaleX = 0.5f, scaleY = 0.5f,
                assetPath = CorridorPath, sorting = -100, layer = "Default",
                note = "三楼走廊：配电室和两间锁着的房门",
            });

            Upsert(definition, Collider("F3C", "Ground", 9.6f, -2.74f, 20.4f, 1f, "三楼地面"));
            Upsert(definition, Collider("F3C", "Wall_Left", -0.2f, 0f, 0.4f, 5.4f, "左墙"));
            Upsert(definition, Collider("F3C", "Wall_Right", 19.4f, 0f, 0.4f, 5.4f, "右墙，内表面 19.2"));
            Upsert(definition, Collider("F3C", "Ceiling", 9.6f, 2.6f, 20.4f, 0.4f, "天花板"));

            if (!definition.entries.Exists(e => e != null && e.scene == "F3C" && e.name == "Encounter_CrawlerCrack"))
            {
                Upsert(definition, new LevelEntryData
                {
                    scene = "F3C", group = "Waypoints", kind = LevelEntryKind.Waypoint,
                    name = "Encounter_CrawlerCrack", x = 8.6f, y = -2.24f,
                    note = "墙脚裂缝与爬行种起点，在楼梯和配电室门之间。",
                });
            }

            Upsert(definition, Door("F3C", "Door_Down2F", 4.3f,
                "Scene_B_Corridor", "From3F", "2F", false, string.Empty,
                "下楼回二楼走廊（后楼梯）"));
            Upsert(definition, Door("F3C", "Door_Power", 14.4f,
                "Scene_Floor3_Power", "3FEntry", "配电室", false, string.Empty,
                "配电室：保险丝装进配电箱的地方"));
            Upsert(definition, Door("F3C", "Door_301", 11.8f,
                string.Empty, string.Empty, "301", true, string.Empty,
                "301：锁着，打不开（占位，制造走廊纵深感）"));
            Upsert(definition, Door("F3C", "Door_302", 17.2f,
                string.Empty, string.Empty, "302", true, string.Empty,
                "302：锁着，打不开（占位）"));

            Upsert(definition, Spawn("F3C", "Spawn_3FEntry", 1.4f, "3FEntry",
                "从二楼后楼梯上来时的落点"));
            Upsert(definition, Spawn("F3C", "Spawn_FromPower", 14.4f, "FromPower",
                "从配电室回到三楼走廊的落点"));

            Upsert(definition, Hint("F3C", "Hint_3F", 2.4f,
                "配电室在走廊尽头；保险丝要先去一楼舍管室拿。"));

            Upsert(definition, QuestController("F3C"));
            Upsert(definition, UiCanvas("F3C"));
        }

        static void ApplyPowerRoom(D225LevelDefinition definition)
        {
            Set(definition, "F3", "Door_ToCorridor", e =>
            {
                e.doorScene = "Scene_Floor3_Corridor";
                e.doorSpawn = "FromPower";
                e.doorPlate = "三楼";
                e.note = "出门回三楼走廊";
            });
        }

        // ------------------------------------------------------------------ 出口开关

        static void ApplyExitSwitchPrefab()
        {
            const string path = "Assets/Prefabs/Items/D225_Puzzle_ExitSwitch.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning("[D225] 找不到 " + path);
                return;
            }

            ExitSwitchPuzzle puzzle = prefab.GetComponent<ExitSwitchPuzzle>();
            if (puzzle == null)
            {
                Debug.LogWarning("[D225] 出口开关预制体上没有 ExitSwitchPuzzle。");
                return;
            }

            var so = new SerializedObject(puzzle);
            SerializedProperty property = so.FindProperty("requireStairDoor");
            if (property != null && property.boolValue)
            {
                property.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(puzzle);
                AssetDatabase.SaveAssets();
                Debug.Log("[D225] 出口开关已改成只要求供电（楼梯门被楼梯取代）。");
            }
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

        static LevelEntryData Hint(string scene, string name, float x, string text)
        {
            return new LevelEntryData
            {
                scene = scene, group = "Hints", kind = LevelEntryKind.Hint,
                name = name, x = x, y = -1.04f, w = 1.6f, h = 2.4f, sorting = 0, layer = "Default",
                extraKey = "Text", extraValue = text, note = "路牌提示",
            };
        }

        static LevelEntryData QuestController(string scene)
        {
            return new LevelEntryData
            {
                scene = scene, group = "Quest", kind = LevelEntryKind.Prefab,
                name = "QuestController", x = 0f, y = 0f, scaleX = 1f, scaleY = 1f,
                assetPath = "Assets/Prefabs/Items/D225_QuestController.prefab", sorting = 0,
                layer = "Default", note = "任务进度根节点；每场景一个",
            };
        }

        static LevelEntryData UiCanvas(string scene)
        {
            return new LevelEntryData
            {
                scene = scene, group = "UI", kind = LevelEntryKind.Prefab,
                name = "UI_Canvas", x = 0f, y = 0f, scaleX = 1f, scaleY = 1f,
                assetPath = "Assets/Prefabs/UI/D225_Canvas.prefab", sorting = 0,
                layer = "Default", note = "全局 HUD；每场景一个",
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

        static void Shift(D225LevelDefinition definition, string scene, string name, float dx)
        {
            Set(definition, scene, name, e => e.x += dx);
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
