using D225.Quest;
using UnityEngine;

namespace D225.Level
{
    /// <summary>
    /// 场景出生点：带 id 的空物体。跨场景跳转后，若路由里记录的 id 与自身一致，
    /// 就把玩家挪到这里（随后清空路由）。场景里放多个也只有匹配的那个生效。
    ///
    /// 注意：这个类必须单独一个文件、且**文件名与类名一致**。若把 MonoBehaviour 塞进别的
    /// 文件名不对的 .cs 里，Unity 无法用 guid 引用它，保存场景时会退化成内联 MonoScript，
    /// 运行时表现为 `The referenced script (Unknown) on this Behaviour is missing!`，
    /// 组件等于不存在（Start 不会执行）。
    /// </summary>
    [AddComponentMenu("D225/关卡/场景出生点 (SceneSpawnPoint)")]
    public sealed class SceneSpawnPoint : MonoBehaviour
    {
        [Tooltip("出生点 id，与 SceneDoor 的「目标出生点」对应，例如 225 / 224 / 楼梯口。")]
        [SerializeField] private string spawnId = string.Empty;

        private void Start()
        {
            // 先恢复任务进度：不管这次从哪个出生点进来，进度都要接上。
            // 场景里有多个出生点时会被调用多次，RestoreQuestProgress 是幂等的。
            D225SceneRouter.RestoreQuestProgress(QuestLogLocator.Resolve());

            if (string.IsNullOrEmpty(spawnId))
            {
                return;
            }

            if (D225SceneRouter.NextSpawnId != spawnId)
            {
                // 诊断用：切场景后如果没落在预期出生点，这行会说明当时期望的是谁。
                Debug.Log("[D225] 出生点 " + spawnId + " 跳过：本次期望「"
                    + (string.IsNullOrEmpty(D225SceneRouter.NextSpawnId) ? "（空）" : D225SceneRouter.NextSpawnId)
                    + "」，最后一个门「" + (string.IsNullOrEmpty(D225SceneRouter.LastDoorId) ? "（空）" : D225SceneRouter.LastDoorId) + "」。", this);
                return;
            }

            GameObject player = GameObject.FindWithTag("Player");
            if (player == null)
            {
                Debug.LogWarning("[D225] 场景出生点找不到 Player，保持场景默认位置：" + name, this);
                D225SceneRouter.Clear();
                return;
            }

            // 落点 y 是关卡手填的（一直是 -1.04），地面碰撞体却会被单独调整（现在是 -2.24）。
            // 不贴地的话玩家会被放到离地 1.2 米的位置，然后自由落体约 0.5 秒，看起来像从天上掉下来。
            // 这里和 GameManager 走区域切换时共用同一套贴地规则。
            Vector2 stand = D225.Core.GroundSnap.Snap(transform.position, player.transform);

            player.transform.position = stand;

            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.position = stand;
                body.velocity = Vector2.zero;
            }

            Debug.Log("[D225] 玩家从 " + spawnId + " 出生点进入场景。", this);
            D225SceneRouter.Clear();
        }

        /// <summary>编辑器工具与自测使用。</summary>
        public void SetSpawnId(string id)
        {
            spawnId = id;
        }

        public string SpawnId => spawnId;
    }
}
