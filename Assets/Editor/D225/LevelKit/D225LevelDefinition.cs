// D225LevelDefinition.cs —— 关卡数据资产（ScriptableObject）
//
// 设计目标：把原来写死在 D225LevelLayoutData.g.cs 里的坐标搬到可编辑的资产里，
// 让「关卡编辑器」窗口可以在 SceneView 里直接拖，生成场景仍然走 D225LevelBuilder。
//
// 三层关系：
//   D225_LevelDefinition.asset（本文件，唯一数据源）
//        ↓ ToSceneSpecs / ToEntries
//   D225LevelBuilder（生成器，只读数据）
//        ↓
//   Assets/Scenes/*.unity（产物，可以随时重建）
//
// 旧数据 D225LevelLayoutData.g.cs 保留不删，作为一次性的导入来源与回滚备份。

using System;
using System.Collections.Generic;
using UnityEngine;

namespace D225.Level.EditorTools
{
    /// <summary>条目类型；顺序与 D225LevelLayoutData.Kind 保持一致（转换时按名字映射，不靠序号）。</summary>
    public enum LevelEntryKind
    {
        Background,
        Collider,
        Trigger,
        Decor,
        Prefab,
        Vision,
        Checkpoint,
        Waypoint,
        Hint,
        Door,
        Spawn,
    }

    [Serializable]
    public sealed class LevelEntryData
    {
        public string scene = "A";
        public string group = "Misc";
        public LevelEntryKind kind = LevelEntryKind.Collider;
        public string name = "NewEntry";

        public float x;
        public float y;
        public float w;
        public float h;
        public float scaleX = 1f;
        public float scaleY = 1f;

        public string assetPath = string.Empty;
        public int sorting;
        public string layer = "Default";

        [TextArea(1, 4)]
        public string note = string.Empty;

        // Hint 用：额外文本；Spawn 用：spawnId（写在 extraValue 里）
        public string extraKey = string.Empty;
        public string extraValue = string.Empty;

        // Door 专用
        public string doorScene = string.Empty;
        public string doorSpawn = string.Empty;
        public string doorPlate = string.Empty;
        public bool doorLocked;
        public string doorFlag = string.Empty;

        public bool HasSize => kind == LevelEntryKind.Collider
                               || kind == LevelEntryKind.Trigger
                               || kind == LevelEntryKind.Vision
                               || kind == LevelEntryKind.Decor
                               || kind == LevelEntryKind.Hint;
    }

    [Serializable]
    public sealed class LevelSceneData
    {
        public string key = "A";
        public string title = "新区域";
        public string scenePath = "Assets/Scenes/Scene_New.unity";
        public string backgroundPath = string.Empty;
        public float width = 9.6f;
        public int backgroundCount = 1;
        public float entryX = 1.4f;
        public string goal = string.Empty;
        public string threat = string.Empty;
    }

    [CreateAssetMenu(fileName = "D225_LevelDefinition", menuName = "D225/关卡数据资产")]
    public sealed class D225LevelDefinition : ScriptableObject
    {
        public const string DefaultAssetPath = "Assets/Editor/D225/LevelKit/D225_LevelDefinition.asset";

        public List<LevelSceneData> scenes = new List<LevelSceneData>();
        public List<LevelEntryData> entries = new List<LevelEntryData>();

        public LevelSceneData FindScene(string key)
        {
            return scenes.Find(s => s != null && string.Equals(s.key, key, StringComparison.Ordinal));
        }

        public List<LevelEntryData> EntriesOf(string key)
        {
            return entries.FindAll(e => e != null && string.Equals(e.scene, key, StringComparison.Ordinal));
        }

        public int CountEntriesOf(string key)
        {
            int count = 0;
            foreach (LevelEntryData entry in entries)
            {
                if (entry != null && string.Equals(entry.scene, key, StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

        // ------------------------------------------------------------------ 转换

        public D225LevelLayoutData.SceneSpec[] ToSceneSpecs()
        {
            var result = new D225LevelLayoutData.SceneSpec[scenes.Count];
            for (int i = 0; i < scenes.Count; i++)
            {
                LevelSceneData s = scenes[i];
                result[i] = new D225LevelLayoutData.SceneSpec
                {
                    Key = s.key,
                    Title = s.title,
                    ScenePath = s.scenePath,
                    BackgroundPath = s.backgroundPath,
                    Width = s.width,
                    BackgroundCount = s.backgroundCount,
                    EntryX = s.entryX,
                    Goal = s.goal,
                    Threat = s.threat,
                };
            }

            return result;
        }

        public D225LevelLayoutData.Entry[] ToEntries()
        {
            var result = new D225LevelLayoutData.Entry[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                LevelEntryData e = entries[i];
                result[i] = new D225LevelLayoutData.Entry(
                    e.scene, e.group, ToLegacyKind(e.kind), e.name,
                    e.x, e.y, e.w, e.h, e.scaleX, e.scaleY,
                    e.assetPath, e.sorting, e.layer, e.note,
                    e.extraKey, e.extraValue,
                    e.doorScene, e.doorSpawn, e.doorPlate, e.doorLocked, e.doorFlag);
            }

            return result;
        }

        public static D225LevelLayoutData.Kind ToLegacyKind(LevelEntryKind kind)
        {
            switch (kind)
            {
                case LevelEntryKind.Background: return D225LevelLayoutData.Kind.Background;
                case LevelEntryKind.Collider: return D225LevelLayoutData.Kind.Collider;
                case LevelEntryKind.Trigger: return D225LevelLayoutData.Kind.Trigger;
                case LevelEntryKind.Decor: return D225LevelLayoutData.Kind.Decor;
                case LevelEntryKind.Prefab: return D225LevelLayoutData.Kind.Prefab;
                case LevelEntryKind.Vision: return D225LevelLayoutData.Kind.Vision;
                case LevelEntryKind.Checkpoint: return D225LevelLayoutData.Kind.Checkpoint;
                case LevelEntryKind.Waypoint: return D225LevelLayoutData.Kind.Waypoint;
                case LevelEntryKind.Hint: return D225LevelLayoutData.Kind.Hint;
                case LevelEntryKind.Door: return D225LevelLayoutData.Kind.Door;
                case LevelEntryKind.Spawn: return D225LevelLayoutData.Kind.Spawn;
                default: return D225LevelLayoutData.Kind.Decor;
            }
        }

        public static LevelEntryKind FromLegacyKind(D225LevelLayoutData.Kind kind)
        {
            return (LevelEntryKind)(int)kind; // 两个枚举顺序一致，见文件头说明
        }

        // ------------------------------------------------------------------ 导入

        /// <summary>用旧的 D225LevelLayoutData 覆盖本资产（一次性迁移 / 回滚用）。</summary>
        public void ImportFromLegacy()
        {
            scenes.Clear();
            entries.Clear();

            foreach (D225LevelLayoutData.SceneSpec spec in D225LevelLayoutData.Scenes)
            {
                scenes.Add(new LevelSceneData
                {
                    key = spec.Key,
                    title = spec.Title,
                    scenePath = spec.ScenePath,
                    backgroundPath = spec.BackgroundPath,
                    width = spec.Width,
                    backgroundCount = spec.BackgroundCount,
                    entryX = spec.EntryX,
                    goal = spec.Goal,
                    threat = spec.Threat,
                });
            }

            foreach (D225LevelLayoutData.Entry entry in D225LevelLayoutData.Entries)
            {
                entries.Add(new LevelEntryData
                {
                    scene = entry.Scene,
                    group = entry.Group,
                    kind = FromLegacyKind(entry.ObjectKind),
                    name = entry.Name,
                    x = entry.X,
                    y = entry.Y,
                    w = entry.W,
                    h = entry.H,
                    scaleX = entry.ScaleX,
                    scaleY = entry.ScaleY,
                    assetPath = entry.AssetPath,
                    sorting = entry.Sorting,
                    layer = entry.Layer,
                    note = entry.Note,
                    extraKey = entry.ExtraKey,
                    extraValue = entry.ExtraValue,
                    doorScene = entry.DoorScene,
                    doorSpawn = entry.DoorSpawn,
                    doorPlate = entry.DoorPlate,
                    doorLocked = entry.DoorLocked,
                    doorFlag = entry.DoorFlag,
                });
            }
        }

        public static D225LevelDefinition CreateEmpty()
        {
            var def = CreateInstance<D225LevelDefinition>();
            def.ImportFromLegacy();
            return def;
        }
    }
}
