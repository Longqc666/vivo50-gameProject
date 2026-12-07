using System.Collections.Generic;
using D225.Quest;
using UnityEngine;

namespace D225.Level
{
    /// <summary>
    /// 跨场景跳转的路由信息：SceneDoor 写入，SceneSpawnPoint 读取。
    /// 成员6 接管场景切换时可以直接替换本类，只要保留 Depart / NextSpawnId 的语义。
    /// </summary>
    public static class D225SceneRouter
    {
        /// <summary>目标场景里要使用的出生点 id；为空表示沿用场景默认位置。</summary>
        public static string NextSpawnId = string.Empty;

        /// <summary>玩家刚才离开的那扇门（留给成员6 做过场与返回定位）。</summary>
        public static string LastDoorId = string.Empty;

        // 场景门携带一次跳转的任务进度，下一场景的出生点负责接收。
        private static readonly HashSet<PuzzleFlag> CarriedFlags = new HashSet<PuzzleFlag>();

        public static void Depart(string spawnId, string doorId)
        {
            NextSpawnId = spawnId ?? string.Empty;
            LastDoorId = doorId ?? string.Empty;
        }

        /// <summary>离开场景前调用：把当前进度抄进快照。</summary>
        public static void SnapshotQuestProgress(IQuestLog log)
        {
            CarriedFlags.Clear();
            if (log == null)
            {
                return;
            }

            foreach (PuzzleFlag flag in log.RaisedFlags)
            {
                CarriedFlags.Add(flag);
            }
        }

        /// <summary>将本次房门跳转的快照交给目标场景，同一个快照只消费一次。</summary>
        public static void RestoreQuestProgress(IQuestLog log)
        {
            if (log == null || CarriedFlags.Count == 0)
            {
                return;
            }

            var flags = new List<PuzzleFlag>(CarriedFlags);
            CarriedFlags.Clear();
            foreach (PuzzleFlag flag in flags)
            {
                log.SetFlag(flag);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetSession()
        {
            Clear();
            CarriedFlags.Clear();
        }

        public static void Clear()
        {
            NextSpawnId = string.Empty;
            LastDoorId = string.Empty;
        }
    }
}
