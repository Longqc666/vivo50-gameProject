using TMPro;
using UnityEngine;

namespace D225.UI
{
    /// <summary>
    /// 场景内的浮动提示文字：玩家走进触发区才显示，离开就淡出。
    ///
    /// 由关卡生成器（D225LevelBuilder.CreateHint）自动挂上，文案来自关卡数据的 ExtraValue。
    /// 之前生成器只建了触发区、没建文字，所以「靠近物品后按 E 调查或拾取」这类说明
    /// 在场景里一个都看不到。
    ///
    /// 不接管 HUD 的 [E] 交互提示（那个由 D225Hud 读 PlayerInteractor 显示），
    /// 这里只负责摆在场景里的说明文字。
    /// </summary>
    [AddComponentMenu("D225/界面/场景提示 (HintTrigger)")]
    public sealed class HintTrigger : MonoBehaviour
    {
        [Tooltip("要显隐的文字；留空时自动取子物体上的 TMP。")]
        [SerializeField] private TMP_Text target;

        [Tooltip("淡入淡出时长（秒）。0 表示直接切换。")]
        [SerializeField] private float fadeSeconds = 0.18f;

        private float alpha;
        private float goal;

        /// <summary>生成器在装配时调用。</summary>
        public void Configure(TMP_Text text)
        {
            target = text;
        }

        private void Awake()
        {
            if (target == null)
            {
                target = GetComponentInChildren<TMP_Text>(true);
            }

            // 初始隐藏：没进过触发区不该看到提示
            alpha = 0f;
            goal = 0f;
            Apply();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsPlayer(other))
            {
                return;
            }

            goal = 1f;
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!IsPlayer(other))
            {
                return;
            }

            goal = 0f;
        }

        private void Update()
        {
            if (Mathf.Approximately(alpha, goal))
            {
                return;
            }

            if (fadeSeconds <= 0f)
            {
                alpha = goal;
            }
            else
            {
                // 用 unscaledDeltaTime：暂停（timeScale = 0）时提示也能正常淡出，
                // 否则暂停页背后会留着半透明的提示文字。
                alpha = Mathf.MoveTowards(alpha, goal, Time.unscaledDeltaTime / fadeSeconds);
            }

            Apply();
        }

        private void Apply()
        {
            if (target == null)
            {
                return;
            }

            Color c = target.color;
            c.a = alpha;
            target.color = c;
            target.enabled = alpha > 0.001f;
        }

        private static bool IsPlayer(Collider2D other)
        {
            if (other == null)
            {
                return false;
            }

            // 玩家的碰撞体可能挂在子物体上（tag 不是 Player），所以再沿刚体找一次
            if (other.CompareTag("Player"))
            {
                return true;
            }

            Rigidbody2D body = other.attachedRigidbody;
            return body != null && body.CompareTag("Player");
        }

        public TMP_Text Target => target;
    }
}
