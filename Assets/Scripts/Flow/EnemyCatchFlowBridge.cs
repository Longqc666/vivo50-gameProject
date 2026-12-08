using UnityEngine;
using UnityEngine.SceneManagement;

namespace D225.Flow
{
    /// <summary>
    /// 抓捕 → 失败流程的桥：把成员2 的 <see cref="EnemyCatch.PlayerCaught"/> 接到
    /// <see cref="D225.Core.GameManager.NotifyPlayerCaught"/>。
    ///
    /// 为什么需要这一层：
    /// · 成员2 的抓捕组件只负责「判定成立并发事件」，正式场景的失败结算由流程模块负责
    ///   （`EnemyDemoSession` 里也写了「正式场景由流程模块接收抓捕通知」）；
    /// · 流程模块在 <c>D225.Core</c> 程序集，不能反向引用 Assembly-CSharp 里的 `EnemyCatch`，
    ///   所以由这一层（同在 Assembly-CSharp）做订阅，流程侧仍然只依赖 `NotifyPlayerCaught`。
    ///
    /// 只在流程启动场景（Scene_Boot）挂一次，之后 DontDestroyOnLoad，每次场景加载后扫描一次抓捕源；
    /// 另外每秒补扫一遍，覆盖运行时生成的鬼怪。没有 GameManager 的场景（单独打开关卡调试）不会创建它。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("D225/流程/抓捕接失败流程 (EnemyCatchFlowBridge)")]
    public sealed class EnemyCatchFlowBridge : MonoBehaviour
    {
        private const float RescanInterval = 1f;
        private float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Ensure()
        {
            // 与 GameManager 的启动条件保持一致：只在主菜单场景建一次，之后常驻。
            // 不依赖 GameManager 已经创建（RuntimeInitializeOnLoadMethod 的执行顺序不确定）。
            bool flowScene =
                string.Equals(SceneManager.GetActiveScene().name, D225.Core.RegionCatalog.BootSceneName,
                              System.StringComparison.Ordinal);

            if (!flowScene && D225.Core.GameManager.Instance == null)
            {
                return;
            }

            if (FindObjectOfType<EnemyCatchFlowBridge>() != null)
            {
                return;
            }

            var root = new GameObject("[D225 EnemyBridge]");
            DontDestroyOnLoad(root);
            root.AddComponent<EnemyCatchFlowBridge>();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScan)
            {
                return;
            }

            nextScan = Time.unscaledTime + RescanInterval;
            AttachAll();
        }

        private void AttachAll()
        {
            if (D225.Core.GameManager.Instance == null)
            {
                return;
            }

            int attached = 0;
            foreach (EnemyCatch catcher in FindObjectsOfType<EnemyCatch>(true))
            {
                if (catcher.GetComponent<CatchHook>() != null)
                {
                    continue;
                }

                catcher.gameObject.AddComponent<CatchHook>();
                attached++;
            }

            if (attached > 0)
            {
                Debug.Log("[D225.流程] 已接管 " + attached + " 个抓捕源：抓到玩家后会进入 Failed 并可从检查点重试。");
            }
        }

        /// <summary>挂在鬼怪身上，只做「事件转发」这一件事。</summary>
        private sealed class CatchHook : MonoBehaviour
        {
            private EnemyCatch catcher;

            private void Awake()
            {
                catcher = GetComponent<EnemyCatch>();
                if (catcher != null)
                {
                    catcher.PlayerCaught += HandleCaught;
                }
            }

            private void OnDestroy()
            {
                if (catcher != null)
                {
                    catcher.PlayerCaught -= HandleCaught;
                }
            }

            private void HandleCaught(PlayerHiding player)
            {
                D225.Core.GameManager manager = D225.Core.GameManager.Instance;
                if (manager == null)
                {
                    return;
                }

                // 注意：EnemyCatch.TryCatch 内部已经用 "EnemyAI" 调过一次 NotifyPlayerCaught
                // 并完成了结算，成功后才发这个事件。所以这里再调一次必然被状态机忽略
                // （日志里那条「抓捕结算被忽略（来源 EnemyCatch）」就是这么来的）。
                // 事件本身已经代表「这次抓捕成立、玩家已锁定」，直接看流程状态即可。
                if (manager.State != D225.Core.GameStateId.Failed)
                {
                    Debug.LogWarning("[D225.流程] 抓捕事件到达，但流程不在失败态（可能暂停/加载中），不播突脸。", this);
                    return;
                }

                // 结算已经完成，突脸盖在失败页之上，淡出后露出失败页。
                bool played = JumpScareOverlay.Play();
                Debug.Log("[D225.流程] 抓捕已结算，突脸播放=" + played + "。", this);
            }
        }
    }
}
