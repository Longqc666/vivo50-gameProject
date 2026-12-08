using System;
using UnityEngine;

namespace D225.Characters
{
    /// <summary>
    /// 一套皮肤的手绘左向帧（朝右帧在 CharacterFrameSet 里，朝左帧放这里）。
    /// 左向帧数必须和对应姿势的朝右帧数一致，否则左右步态会自动跳过、退回镜像翻转。
    /// </summary>
    [CreateAssetMenu(menuName = "D225/角色左向帧集", fileName = "CharacterFacingFrames")]
    public sealed class WardenFacingFrames : ScriptableObject
    {
        [SerializeField] private Sprite[] walkLeft = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] chaseLeft = Array.Empty<Sprite>();

        [SerializeField] private Sprite[] bridgeRight = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] bridgeLeft = Array.Empty<Sprite>();

        internal Sprite BridgeFor(bool faceRight, int phase, int count)
        {
            var frames = faceRight ? bridgeRight : bridgeLeft;
            if (frames == null || frames.Length == 0 || count < 1)
            {
                return null;
            }

            return frames[Mathf.FloorToInt(phase * (float)frames.Length / count)];
        }

        internal Sprite[] LeftFor(CharacterPose pose)
        {
            switch (pose)
            {
                case CharacterPose.Walk: return walkLeft;
                case CharacterPose.Chase: return chaseLeft;
                default: return Array.Empty<Sprite>();
            }
        }
    }
}
