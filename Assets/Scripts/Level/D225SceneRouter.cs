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

        // 跨场景任务进度快照。每个场景各有一个 QuestLogProvider（任务进度是场景内的），
        // 所以从这里离开时把已立起的标记抄一份，进新场景时再灌回去，避免来回走一趟进度就清空。
        // 成员6 的 GameManager 接管持久化后，这两个方法可以删掉。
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

        /// <summary>进入场景后调用：把快照里的标记灌回当前场景的任务日志（幂等）。</summary>
        public static void RestoreQuestProgress(IQuestLog log)
        {
            if (log == null || CarriedFlags.Count == 0)
            {
                return;
            }

            foreach (PuzzleFlag flag in CarriedFlags)
            {
                log.SetFlag(flag);
            }
        }

        public static void Clear()
        {
            NextSpawnId = string.Empty;
            LastDoorId = string.Empty;
        }
    }
}
