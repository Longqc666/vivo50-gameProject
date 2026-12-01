using System;
using UnityEngine;

namespace D225.Characters
{
    /// <summary>一组同姿势的动画帧：帧序列 + 播放速度 + 是否循环。</summary>
    [Serializable]
    public sealed class CharacterClip
    {
        [SerializeField]
        private string displayName = string.Empty;

        [SerializeField]
        private Sprite[] frames = Array.Empty<Sprite>();

        [SerializeField, Min(0.1f)]
        private float fps = 8f;

        [SerializeField]
        private bool loop = true;

        public string DisplayName => displayName;

        public float Fps => fps;

        public bool Loop => loop;

        public int FrameCount => frames == null ? 0 : frames.Length;

        public bool IsValid => FrameCount > 0;

        /// <summary>取第 index 帧（自动对帧数取模，循环播放用）。</summary>
        public Sprite FrameAt(int index)
        {
            if (!IsValid)
            {
                return null;
            }

            int wrapped = ((index % FrameCount) + FrameCount) % FrameCount;
            return frames[wrapped];
        }

        /// <summary>按经过时长取帧；不循环的动画播到最后一帧后停留。</summary>
        public Sprite FrameAtTime(float seconds)
        {
            if (!IsValid)
            {
                return null;
            }

            int index = Mathf.FloorToInt(Mathf.Max(0f, seconds) * fps);
            if (!loop && index >= FrameCount)
            {
                index = FrameCount - 1;
            }

            return FrameAt(index);
        }

        /// <summary>编辑器/生成器用：一次性写入帧数据。</summary>
        public void Configure(string name, Sprite[] clipFrames, float clipFps, bool isLoop)
        {
            displayName = name ?? string.Empty;
            frames = clipFrames ?? Array.Empty<Sprite>();
            fps = Mathf.Max(0.1f, clipFps);
            loop = isLoop;
        }
    }
}
