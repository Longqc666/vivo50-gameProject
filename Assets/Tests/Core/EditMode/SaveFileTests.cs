using NUnit.Framework;
using UnityEngine;
using D225.Core;
using D225.Interact;
using D225.Quest;

namespace D225.Core.Tests
{
    /// <summary>
    /// 检查点落盘用例（策划案 5.6「争取完成」；分工表 6-4）：
    /// 存档只存 ItemId/标记，读档时按 ItemData 目录还原；空/坏存档一律当作「没有存档」。
    /// </summary>
    public sealed class SaveFileTests
    {
        private ItemData fuse;
        private ItemData note;
        private ItemData[] catalog;

        [SetUp]
        public void SetUp()
        {
            fuse = ScriptableObject.CreateInstance<ItemData>();
            fuse.Configure("item.fuse", "保险丝", "测试用保险丝", ItemCategory.PuzzleItem);

            note = ScriptableObject.CreateInstance<ItemData>();
            note.Configure("item.note", "宿舍便笺", "测试用线索", ItemCategory.Clue);

            catalog = new[] { fuse, note };
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(fuse);
            Object.DestroyImmediate(note);
        }

        private CheckpointData MakeCheckpoint()
        {
            return CheckpointData.Create(
                "B",
                "CP_B_Mid",
                new[] { fuse },
                new[] { note },
                new[] { PuzzleFlag.FuseAcquired, PuzzleFlag.PowerRestored });
        }

        [Test]
        public void FromCheckpoint_StoresIdsAndFlags()
        {
            SaveFile save = SaveFile.FromCheckpoint(MakeCheckpoint());

            Assert.AreEqual("B", save.sceneId);
            Assert.AreEqual("CP_B_Mid", save.spawnId);
            CollectionAssert.AreEqual(new[] { "item.fuse" }, save.itemIds);
            CollectionAssert.AreEqual(new[] { "item.note" }, save.clueIds);
            CollectionAssert.AreEqual(new[] { (int)PuzzleFlag.FuseAcquired, (int)PuzzleFlag.PowerRestored },
                                      save.flags);
            Assert.IsFalse(save.IsEmpty);
        }

        [Test]
        public void JsonRoundTrip_KeepsEverything()
        {
            SaveFile original = SaveFile.FromCheckpoint(MakeCheckpoint());
            SaveFile restored = SaveFile.FromJson(original.ToJson());

            Assert.IsNotNull(restored);
            Assert.AreEqual("B", restored.sceneId);
            Assert.AreEqual("CP_B_Mid", restored.spawnId);
            CollectionAssert.AreEqual(original.itemIds, restored.itemIds);
            CollectionAssert.AreEqual(original.flags, restored.flags);
        }

        [Test]
        public void ToCheckpoint_ResolvesCatalogByItemId()
        {
            SaveFile save = SaveFile.FromCheckpoint(MakeCheckpoint());

            CheckpointData data = save.ToCheckpoint(catalog, out int missing);

            Assert.AreEqual(0, missing);
            Assert.AreEqual("B", data.SceneId);
            Assert.AreEqual("CP_B_Mid", data.SpawnId);
            Assert.AreSame(fuse, data.Items[0]);
            Assert.AreSame(note, data.Clues[0]);
            CollectionAssert.AreEqual(new[] { PuzzleFlag.FuseAcquired, PuzzleFlag.PowerRestored }, data.Flags);
        }

        [Test]
        public void ToCheckpoint_SkipsUnknownItemsWithoutFailing()
        {
            SaveFile save = SaveFile.FromCheckpoint(MakeCheckpoint());

            // 目录里没有 fuse（比如资源被改名/删除）
            CheckpointData data = save.ToCheckpoint(new[] { note }, out int missing);

            Assert.AreEqual(1, missing);
            Assert.AreEqual(0, data.Items.Length);
            Assert.AreEqual(1, data.Clues.Length);
        }

        [Test]
        public void FromJson_EmptyOrNull_ReturnsNull()
        {
            Assert.IsNull(SaveFile.FromJson(null));
            Assert.IsNull(SaveFile.FromJson(string.Empty));
        }

        [Test]
        public void FromJson_Garbage_ReturnsNull()
        {
            Assert.IsNull(SaveFile.FromJson("{not a save}"));
        }

        [Test]
        public void FromJson_UnknownVersion_ReturnsNull()
        {
            var save = new SaveFile { sceneId = "A", spawnId = "CP_A_Spawn", version = 99 };
            Assert.IsNull(SaveFile.FromJson(save.ToJson()));
        }

        [Test]
        public void FromJson_MissingScene_ReturnsNull()
        {
            var save = new SaveFile { sceneId = "A", spawnId = string.Empty };
            Assert.IsNull(SaveFile.FromJson(save.ToJson()));
        }

        [Test]
        public void FromCheckpoint_Null_ReturnsEmptySave()
        {
            SaveFile save = SaveFile.FromCheckpoint(null);
            Assert.IsTrue(save.IsEmpty);
        }

        [Test]
        public void RestoreQuest_WritesFlagsIntoNewJournal()
        {
            CheckpointData data = SaveFile.FromCheckpoint(MakeCheckpoint()).ToCheckpoint(catalog, out _);

            var log = new QuestLog();
            var journal = new QuestJournal(log);
            int added = data.RestoreQuest(journal);

            Assert.AreEqual(2, added);
            Assert.IsTrue(journal.HasFlag(PuzzleFlag.FuseAcquired));
            Assert.IsTrue(journal.HasFlag(PuzzleFlag.PowerRestored));
            journal.Dispose();
        }

        [Test]
        public void RestoreInventory_PutsItemsBack()
        {
            CheckpointData data = SaveFile.FromCheckpoint(MakeCheckpoint()).ToCheckpoint(catalog, out _);

            var go = new GameObject("SaveFileTestInventory");
            var inventory = go.AddComponent<Inventory>();
            int restored = data.RestoreInventory(inventory);

            Assert.AreEqual(1, restored);
            Assert.IsTrue(inventory.Has("item.fuse"));
            Object.DestroyImmediate(go);
        }
    }
}
