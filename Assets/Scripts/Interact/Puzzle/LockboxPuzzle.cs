using System;
using UnityEngine;
using D225.Quest;

namespace D225.Interact
{
    /// <summary>
    /// 楼长室的四位数字密码箱：先在 227 宿舍读到写着 2026 的纸条，按 E 后由 UI 弹出拨盘，
    /// 拨对 2026 才打开，拿到一楼大厅舍管室的钥匙（<see cref="PuzzleFlag.StairKeyAcquired"/>）。
    /// </summary>
    [AddComponentMenu("D225/谜题/密码箱 (LockboxPuzzle)")]
    public sealed class LockboxPuzzle : PuzzleGate
    {
        [Header("密码条件")]
        [Tooltip("必须先生效的线索标记；None 表示不要求线索。")]
        [SerializeField]
        private PuzzleFlag requiredClueFlag = PuzzleFlag.Note2026Read;

        [Tooltip("密码，由拨盘界面逐位输入。")]
        [SerializeField]
        private string code = "2026";

        [Header("奖励")]
        [Tooltip("打开后放进背包的物品，必须与舍管室门的需求一致。")]
        [SerializeField]
        private ItemData rewardItem;

        [SerializeField]
        private string rewardDisplayName = "舍管室钥匙";

        /// <summary>玩家按 E、条件满足时触发；拨盘界面订阅它来显示。</summary>
        public event Action<LockboxPuzzle> Opened;

        /// <summary>需要先读到的线索标记。</summary>
        public PuzzleFlag RequiredClueFlag => requiredClueFlag;

        /// <summary>正确密码。</summary>
        public string Code => code;

        /// <summary>打开后给出的物品。</summary>
        public ItemData RewardItem => rewardItem;

        /// <summary>奖励的显示名。</summary>
        public string RewardDisplayName => rewardDisplayName;

        /// <summary>密码箱不在 Apply 时直接完成，要等拨盘输入正确。</summary>
        protected override bool CompletesOnApply => false;

        protected override bool TryGetBlocker(InteractionContext context, out string reason)
        {
            if (context.Quest == null)
            {
                reason = "密码箱：读取不到任务状态，请检查场景里的任务进度来源。";
                return true;
            }

            if (requiredClueFlag != PuzzleFlag.None && !context.Quest.HasFlag(requiredClueFlag))
            {
                reason = "密码箱的四个拨轮都停在 0——先找找密码写在哪里。";
                return true;
            }

            if (rewardItem == null)
            {
                reason = "密码箱：奖励物品没有配置。";
                return true;
            }

            reason = string.Empty;
            return false;
        }

        protected override InteractionResult Apply(InteractionContext context)
        {
            if (Opened == null)
            {
                Debug.LogWarning("[D225] 密码箱没有拨盘界面订阅，玩家将无法输入密码。", this);
                return InteractionResult.Rejected("密码箱的拨轮卡住了，暂时打不开。");
            }

            Opened.Invoke(this);
            return InteractionResult.Ok("你蹲下来，拨动密码箱的四位锁轮。");
        }

        /// <summary>
        /// 拨盘界面确认时调用：密码正确才加物品、写标记并完成机关。
        /// 失败只返回原因，不改任何状态。
        /// </summary>
        public InteractionResult TryUnlock(string enteredCode, InteractionContext context)
        {
            if (IsSolved)
            {
                return InteractionResult.Rejected("密码箱已经打开了。");
            }

            if (requiredClueFlag != PuzzleFlag.None &&
                (context.Quest == null || !context.Quest.HasFlag(requiredClueFlag)))
            {
                return InteractionResult.Rejected("密码箱的四个拨轮都停在 0——先找找密码写在哪里。");
            }

            if (string.IsNullOrEmpty(enteredCode) || !string.Equals(enteredCode, code, StringComparison.Ordinal))
            {
                return InteractionResult.Rejected("锁轮咔哒一响，又弹回原位——密码不对。");
            }

            if (context.Inventory == null)
            {
                return InteractionResult.Rejected("密码箱：背包未初始化");
            }

            if (rewardItem == null)
            {
                return InteractionResult.Rejected("密码箱：奖励物品没有配置。");
            }

            if (!context.Inventory.TryAdd(rewardItem, out string reason))
            {
                return InteractionResult.Rejected(reason);
            }

            return CompleteSolved(context,
                "你把四个锁轮依次拨到 " + code + "，锁扣「咔哒」一声弹开。里面是一把" + rewardDisplayName + "。");
        }

        /// <summary>编辑器工具与自测使用：一次配好线索条件、密码与奖励。</summary>
        public void Configure(ItemData reward, PuzzleFlag clueFlag, PuzzleFlag resultFlag,
                              string codeValue = "2026", string rewardName = "舍管室钥匙")
        {
            displayName = "密码箱";
            rewardItem = reward;
            requiredClueFlag = clueFlag;
            flagToRaise = resultFlag;
            code = string.IsNullOrWhiteSpace(codeValue) ? "2026" : codeValue;
            rewardDisplayName = string.IsNullOrWhiteSpace(rewardName) ? "舍管室钥匙" : rewardName;
        }
    }
}
