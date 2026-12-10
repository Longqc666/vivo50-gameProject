using NUnit.Framework;
using D225.Quest;

namespace D225.Interact.Tests
{
    /// <summary>
    /// 楼长室密码箱：227 纸条（Note2026Read）是前置；按 E 只打开拨盘，
    /// 拨对 2026 后才给舍管室钥匙（StairKeyAcquired）。
    /// </summary>
    public sealed class LockboxPuzzleTests
    {
        private TestWorld world;
        private ItemData key;
        private LockboxPuzzle lockbox;
        private bool opened;

        [SetUp]
        public void SetUp()
        {
            opened = false;
            world = new TestWorld();
            key = world.Item("item.stair_key", "舍管室钥匙", ItemCategory.Key, false, PuzzleFlag.StairKeyAcquired);

            lockbox = world.Attach<LockboxPuzzle>("密码箱");
            lockbox.Configure(key, PuzzleFlag.Note2026Read, PuzzleFlag.StairKeyAcquired);
            lockbox.Opened += _ => opened = true;
        }

        [TearDown]
        public void TearDown()
        {
            world.Dispose();
        }

        [Test]
        public void WithoutNote_ReportsMissingCodeAndStaysClosed()
        {
            Assert.AreEqual("密码箱", lockbox.DisplayName);
            Assert.AreEqual(InteractionState.Unavailable, lockbox.EvaluateState(world.Context));
            StringAssert.Contains("密码", lockbox.GetPrompt(world.Context));

            InteractionResult result = lockbox.Interact(world.Context);

            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(opened);
            Assert.IsFalse(lockbox.IsSolved);
            Assert.IsFalse(world.Inventory.Has(key));
            Assert.IsFalse(world.Quest.HasFlag(PuzzleFlag.StairKeyAcquired));
        }

        [Test]
        public void AfterReadingNote_InteractOnlyOpensDial()
        {
            world.Quest.SetFlag(PuzzleFlag.Note2026Read);

            Assert.AreEqual(InteractionState.Usable, lockbox.EvaluateState(world.Context));
            Assert.AreEqual("[E] 使用 密码箱", lockbox.GetPrompt(world.Context));

            InteractionResult result = lockbox.Interact(world.Context);

            Assert.IsTrue(result.Succeeded, result.Message);
            Assert.IsTrue(opened, "按 E 应该通知拨盘界面打开");
            Assert.IsFalse(lockbox.IsSolved, "拨盘还没输入，机关不能提前完成");
            Assert.IsFalse(world.Inventory.Has(key));
            Assert.IsFalse(world.Quest.HasFlag(PuzzleFlag.StairKeyAcquired));
        }

        [Test]
        public void WrongCode_KeepsBoxClosed()
        {
            world.Quest.SetFlag(PuzzleFlag.Note2026Read);
            lockbox.Interact(world.Context);

            InteractionResult wrong = lockbox.TryUnlock("0000", world.Context);

            Assert.IsFalse(wrong.Succeeded);
            StringAssert.Contains("密码不对", wrong.Message);
            Assert.IsFalse(lockbox.IsSolved);
            Assert.IsFalse(world.Inventory.Has(key));
            Assert.IsFalse(world.Quest.HasFlag(PuzzleFlag.StairKeyAcquired));
        }

        [Test]
        public void CorrectCode_OpensGivesKeyAndRaisesFlag()
        {
            world.Quest.SetFlag(PuzzleFlag.Note2026Read);
            lockbox.Interact(world.Context);

            InteractionResult result = lockbox.TryUnlock("2026", world.Context);

            Assert.IsTrue(result.Succeeded, result.Message);
            StringAssert.Contains("2026", result.Message);
            StringAssert.Contains("舍管室", result.Message);
            Assert.IsTrue(lockbox.IsSolved);
            Assert.IsTrue(world.Inventory.Has(key));
            Assert.IsTrue(world.Quest.HasFlag(PuzzleFlag.StairKeyAcquired));
        }

        [Test]
        public void AfterSolved_RejectsRepeatWithoutDuplicatingKey()
        {
            world.Quest.SetFlag(PuzzleFlag.Note2026Read);
            lockbox.Interact(world.Context);
            lockbox.TryUnlock("2026", world.Context);
            int flagsBeforeRepeat = world.Quest.Count;

            InteractionResult repeatInteract = lockbox.Interact(world.Context);
            InteractionResult repeatUnlock = lockbox.TryUnlock("2026", world.Context);

            Assert.IsFalse(repeatInteract.Succeeded);
            Assert.IsFalse(repeatUnlock.Succeeded);
            Assert.AreEqual(1, world.Inventory.Count(key.ItemId));
            Assert.AreEqual(flagsBeforeRepeat, world.Quest.Count, "已完成机关不应再写第二个标记");
        }
    }
}
