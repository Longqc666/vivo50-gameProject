using UnityEngine;

namespace D225.Characters
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterSpriteAnimator), typeof(SpriteRenderer))]
    [AddComponentMenu("D225/楼长/左右步态 (WardenFacingPlayer)")]
    public sealed class WardenFacingPlayer : MonoBehaviour
    {
        [SerializeField] private WardenFacingFrames facingFrames;

        private CharacterSpriteAnimator animator;
        private SpriteRenderer spriteRenderer;
        private CharacterFrameSet frameSet;
        private CharacterPose previousPose;
        private int phase = -1;
        private int phaseCount;
        private int offset;
        private float transitionRemaining;
        private const float TransitionSeconds = 0.15f;

        private void Awake()
        {
            animator = GetComponent<CharacterSpriteAnimator>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (facingFrames == null)
            {
                facingFrames = Resources.Load<WardenFacingFrames>("D225_WardenFacingFrames");
            }
        }

        /// <summary>运行时换皮肤时指定配套左向帧；由敌人布局表按只调用。</summary>
        public void SetFacingFrames(WardenFacingFrames frames)
        {
            facingFrames = frames;
            phase = -1;
            offset = 0;
            transitionRemaining = 0f;
        }

        private void LateUpdate()
        {
            var currentSet = animator.FrameSet;
            var pose = animator.CurrentPose;
            if (currentSet != frameSet)
            {
                frameSet = currentSet;
                phase = -1;
                offset = 0;
                transitionRemaining = 0f;
            }

            var right = currentSet != null ? currentSet.Get(pose) : null;
            var left = facingFrames != null ? facingFrames.LeftFor(pose) : null;
            if (right == null || left == null || left.Length != right.FrameCount)
            {
                phase = -1;
                offset = 0;
                transitionRemaining = 0f;
                return;
            }

            if (animator.IsPlaying)
            {
                int source = FindPhase(right, spriteRenderer.sprite);
                if (source < 0)
                {
                    return;
                }

                if (phase >= 0 && pose != previousPose)
                {
                    int equivalent = Mathf.FloorToInt(phase * (float)right.FrameCount / phaseCount);
                    offset = Wrap(equivalent - source, right.FrameCount);
                    transitionRemaining = TransitionSeconds;
                }

                phase = Wrap(source + offset, right.FrameCount);
                phaseCount = right.FrameCount;
                previousPose = pose;
            }

            if (phase < 0 || pose != previousPose)
            {
                return;
            }

            Sprite frame = animator.FaceRight ? right.FrameAt(phase) : left[phase];
            if (transitionRemaining > 0.0001f)
            {
                var bridge = facingFrames.BridgeFor(animator.FaceRight, phase, phaseCount);
                if (bridge != null)
                {
                    frame = bridge;
                }
                transitionRemaining = Mathf.Max(0f, transitionRemaining - Time.deltaTime);
            }
            if (frame != null)
            {
                spriteRenderer.sprite = frame;
                spriteRenderer.flipX = false;
            }
        }

        private static int FindPhase(CharacterClip clip, Sprite sprite)
        {
            if (sprite == null)
            {
                return -1;
            }

            for (int i = 0; i < clip.FrameCount; i++)
            {
                if (clip.FrameAt(i) == sprite)
                {
                    return i;
                }
            }

            return -1;
        }

        private static int Wrap(int index, int count)
        {
            return (index % count + count) % count;
        }
    }
}
