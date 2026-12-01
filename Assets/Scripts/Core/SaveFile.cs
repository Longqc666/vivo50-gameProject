using System;
using System.Collections.Generic;
using D225.Interact;
using D225.Quest;
using UnityEngine;

namespace D225.Core
{
    /// <summary>
    /// 检查点的磁盘存档（策划案 5.6「切换场景前写入内存进度；磁盘存档属于争取完成」）。
    ///
    /// 只存「可重建」的东西：区域 ID、出生点 ID、道具/线索的 ItemId、任务标记。
    /// 物品用 ItemData 的 ItemId 存，读档时通过 GameManager 上配置的 ItemData 目录还原成资源引用，
    /// 因此存档是纯文本、可跨版本读，也不会把场景对象引用写进 PlayerPrefs。
    /// </summary>
    [Serializable]
    public sealed class SaveFile
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string sceneId = string.Empty;
        public string spawnId = string.Empty;
        public string[] itemIds = Array.Empty<string>();
        public string[] clueIds = Array.Empty<string>();
        public int[] flags = Array.Empty<int>();
        public string savedAt = string.Empty;

        /// <summary>没有任何有效进度。</summary>
        public bool IsEmpty => string.IsNullOrEmpty(sceneId) || string.IsNullOrEmpty(spawnId);

        /// <summary>从检查点快照生成存档。</summary>
        public static SaveFile FromCheckpoint(CheckpointData data)
        {
            if (data == null)
            {
                return new SaveFile();
            }

            var save = new SaveFile
            {
                sceneId = data.SceneId,
                spawnId = data.SpawnId,
                itemIds = ToIds(data.Items),
                clueIds = ToIds(data.Clues),
                flags = ToFlagIds(data.Flags),
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };

            return save;
        }

        /// <summary>
        /// 还原成检查点。<paramref name="catalog"/> 用来把 ItemId 映射回 ItemData；
        /// 找不到的物品会被跳过并给出数量，不会让读档失败。
        /// </summary>
        public CheckpointData ToCheckpoint(ItemData[] catalog, out int missingItems)
        {
            missingItems = 0;

            var resolvedItems = new List<ItemData>();
            var resolvedClues = new List<ItemData>();

            foreach (string id in itemIds ?? Array.Empty<string>())
            {
                ItemData item = Resolve(catalog, id);
                if (item != null) resolvedItems.Add(item);
                else missingItems++;
            }

            foreach (string id in clueIds ?? Array.Empty<string>())
            {
                ItemData clue = Resolve(catalog, id);
                if (clue != null) resolvedClues.Add(clue);
                else missingItems++;
            }

            var flagList = new List<PuzzleFlag>();
            foreach (int raw in flags ?? Array.Empty<int>())
            {
                var flag = (PuzzleFlag)raw;
                if (flag != PuzzleFlag.None) flagList.Add(flag);
            }

            return CheckpointData.Create(sceneId, spawnId, resolvedItems.ToArray(), resolvedClues.ToArray(),
                                         flagList.ToArray());
        }

        public string ToJson()
        {
            return JsonUtility.ToJson(this);
        }

        /// <summary>解析存档；格式不对/版本不认识/空串都返回 null，由调用方当作「没有存档」。</summary>
        public static SaveFile FromJson(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            try
            {
                SaveFile save = JsonUtility.FromJson<SaveFile>(json);
                if (save == null || save.version != CurrentVersion || save.IsEmpty)
                {
                    return null;
                }

                return save;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[D225.流程] 存档解析失败，按无存档处理：" + exception.Message);
                return null;
            }
        }

        private static ItemData Resolve(ItemData[] catalog, string id)
        {
            if (catalog == null || string.IsNullOrEmpty(id))
            {
                return null;
            }

            foreach (ItemData item in catalog)
            {
                if (item != null && string.Equals(item.ItemId, id, StringComparison.Ordinal))
                {
                    return item;
                }
            }

            return null;
        }

        private static string[] ToIds(ItemData[] items)
        {
            if (items == null || items.Length == 0)
            {
                return Array.Empty<string>();
            }

            var ids = new List<string>(items.Length);
            foreach (ItemData item in items)
            {
                if (item != null)
                {
                    ids.Add(item.ItemId);
                }
            }

            return ids.ToArray();
        }

        private static int[] ToFlagIds(PuzzleFlag[] flags)
        {
            if (flags == null || flags.Length == 0)
            {
                return Array.Empty<int>();
            }

            var values = new int[flags.Length];
            for (int i = 0; i < flags.Length; i++)
            {
                values[i] = (int)flags[i];
            }

            return values;
        }
    }
}
