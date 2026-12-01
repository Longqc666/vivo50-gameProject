using UnityEngine;

namespace D225.Characters
{
    /// <summary>
    /// 鬼怪表现层接口：只负责播帧与朝向，巡逻/追逐/扑击的判定仍归敌人 AI（成员2）。
    /// AI 在自己的状态切换处调用 <see cref="SetPose"/> / <see cref="Face"/> 即可。
    /// </summary>
    [AddComponentMenu("D225/角色/鬼怪表现 (EnemyCharacterVisual)")]
    public sealed class EnemyCharacterVisual : MonoBehaviour
    {
        [SerializeField]
        private CharacterSpriteAnimator animator;

        public CharacterPose CurrentPose => animator != null ? animator.CurrentPose : CharacterPose.Idle;

        private void Awake()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<CharacterSpriteAnimator>();
            }
        }

        public void Configure(CharacterSpriteAnimator target)
        {
            animator = target;
        }

        /// <summary>切换姿势（Idle / Walk / Chase / Lunge）。</summary>
        public void SetPose(CharacterPose pose, bool restart = false)
        {
            if (animator != null)
            {
                animator.Play(pose, restart);
            }
        }

        /// <summary>按移动方向翻面；x 为 0 时保持当前朝向。</summary>
        public void Face(Vector2 direction)
        {
            if (animator != null && Mathf.Abs(direction.x) > 0.001f)
            {
                animator.SetFacing(direction.x > 0f);
            }
        }

        /// <summary>盯着某个目标（例如玩家）翻面。</summary>
        public void FaceTarget(Transform target)
        {
            if (animator != null && target != null)
            {
                animator.SetFacing(target.position.x >= transform.position.x);
            }
        }

        public bool IsPlaying(CharacterPose pose)
        {
            return animator != null && animator.CurrentPose == pose && animator.IsPlaying;
        }
    }
}
