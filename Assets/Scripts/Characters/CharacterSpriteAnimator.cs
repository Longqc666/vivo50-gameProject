using UnityEngine;

namespace D225.Characters
{
    /// <summary>
    /// 把 <see cref="CharacterFrameSet"/> 里的帧按时间播放到同一个 SpriteRenderer 上。
    /// 美术帧全部朝右，用 <see cref="SetFacing"/> 水平翻转实现左右朝向；
    /// 帧的 pivot 已统一在脚底中心，所以换帧不会上下跳。
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    [AddComponentMenu("D225/角色/帧动画播放器 (CharacterSpriteAnimator)")]
    public sealed class CharacterSpriteAnimator : MonoBehaviour
    {
        [SerializeField]
        private CharacterFrameSet frameSet;

        [SerializeField]
        private bool faceRight = true;

        [SerializeField, Min(0.1f)]
        private float playSpeed = 1f;

        private SpriteRenderer spriteRenderer;
        private CharacterClip currentClip;
        private CharacterPose currentPose;
        private float elapsed;
        private bool playing;

        public CharacterPose CurrentPose => currentPose;

        public CharacterFrameSet FrameSet => frameSet;

        public bool FaceRight => faceRight;

        public bool IsPlaying => playing;

        public Sprite CurrentSprite => spriteRenderer != null ? spriteRenderer.sprite : null;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            spriteRenderer.flipX = !faceRight;
        }

        /// <summary>挂上帧集并显示站立帧（生成器/运行时换装用）。</summary>
        public void SetFrameSet(CharacterFrameSet set, CharacterPose initialPose = CharacterPose.Idle)
        {
            frameSet = set;
            currentClip = null;
            Play(initialPose, true);
        }

        /// <summary>编辑模式下 Awake 不会执行，切换帧前统一兜底拿一次 Renderer。</summary>
        private void EnsureRenderer()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = !faceRight;
            }
        }

        public void SetPlaySpeed(float speed)
        {
            playSpeed = Mathf.Max(0.1f, speed);
        }

        public void SetFacing(bool right)
        {
            faceRight = right;
            EnsureRenderer();
        }

        /// <summary>切换姿势；同姿势重复调用不会打断当前帧。</summary>
        public bool Play(CharacterPose pose, bool restart = false)
        {
            EnsureRenderer();
            CharacterClip clip = frameSet != null ? frameSet.Get(pose) : null;
            if (clip == null)
            {
                // 缺帧时退回同角色已有的相近姿势，避免角色忽然消失
                clip = frameSet != null ? frameSet.Get(CharacterPose.Idle) : null;
                if (clip == null)
                {
                    return false;
                }
            }

            if (!restart && playing && currentClip == clip && currentPose == pose)
            {
                return true;
            }

            currentPose = pose;
            currentClip = clip;
            elapsed = 0f;
            playing = true;
            ApplyFrame();
            return true;
        }

        /// <summary>停下并保持当前帧（躲进柜子/被抓时由表现层关闭渲染，不需要调用）。</summary>
        public void Stop()
        {
            playing = false;
        }

        private void Update()
        {
            if (!playing || currentClip == null)
            {
                return;
            }

            elapsed += Time.deltaTime * playSpeed;
            ApplyFrame();
        }

        private void ApplyFrame()
        {
            EnsureRenderer();
            Sprite frame = currentClip.FrameAtTime(elapsed);
            if (frame != null)
            {
                spriteRenderer.sprite = frame;
            }
        }
    }
}
