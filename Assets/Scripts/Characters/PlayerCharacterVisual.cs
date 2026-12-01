using UnityEngine;

namespace D225.Characters
{
    /// <summary>
    /// 根据刚体水平速度给主角挑姿势：几乎不动 → Idle，走 → Walk，跑 → Run，并按速度方向翻面。
    /// 只读 Rigidbody2D.velocity，不接管移动，所以既能用在联调占位角色（SandboxPlayer）上，
    /// 也能直接接到成员1 的正式 PlayerController 上。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [AddComponentMenu("D225/角色/主角表现 (PlayerCharacterVisual)")]
    public sealed class PlayerCharacterVisual : MonoBehaviour
    {
        [SerializeField]
        private CharacterSpriteAnimator animator;

        [SerializeField, Min(0f)]
        private float movingThreshold = 0.15f;

        [SerializeField, Min(0f)]
        private float runThreshold = 3.9f;

        private Rigidbody2D body;

        public CharacterPose CurrentPose => animator != null ? animator.CurrentPose : CharacterPose.Idle;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            if (animator == null)
            {
                animator = GetComponentInChildren<CharacterSpriteAnimator>();
            }
        }

        /// <summary>生成器用：直接指定动画器与走/跑的速度分界。</summary>
        public void Configure(CharacterSpriteAnimator target, float walkThreshold, float sprintThreshold)
        {
            animator = target;
            movingThreshold = Mathf.Max(0f, walkThreshold);
            runThreshold = Mathf.Max(movingThreshold, sprintThreshold);
        }

        private void Update()
        {
            if (body == null)
            {
                return;
            }

            Evaluate(body.velocity.x);
        }

        /// <summary>按水平速度挑姿势（拆出来便于自动化测试与外部复用）。</summary>
        public void Evaluate(float horizontalVelocity)
        {
            if (animator == null)
            {
                return;
            }

            float speed = Mathf.Abs(horizontalVelocity);
            if (speed < movingThreshold)
            {
                animator.Play(CharacterPose.Idle);
                return;
            }

            animator.SetFacing(horizontalVelocity > 0f);
            animator.Play(speed >= runThreshold ? CharacterPose.Run : CharacterPose.Walk);
        }
    }
}
