using UnityEngine;

namespace D225.Characters
{
    /// <summary>
    /// 一个角色的全部动画帧组（主角只用 Idle/Walk/Run，鬼怪用 Idle/Walk/Chase/Lunge）。
    /// 由 `D225/角色/生成角色帧资源` 根据 Assets/Art/Characters/Anim 下的图片生成。
    /// </summary>
    [CreateAssetMenu(menuName = "D225/角色帧集", fileName = "CharacterFrames")]
    public sealed class CharacterFrameSet : ScriptableObject
    {
        [SerializeField]
        private string characterName = string.Empty;

        [SerializeField]
        private CharacterClip idle = new CharacterClip();

        [SerializeField]
        private CharacterClip walk = new CharacterClip();

        [SerializeField]
        private CharacterClip run = new CharacterClip();

        [SerializeField]
        private CharacterClip chase = new CharacterClip();

        [SerializeField]
        private CharacterClip lunge = new CharacterClip();

        [SerializeField]
        private CharacterClip alert = new CharacterClip();

        [SerializeField]
        private CharacterClip special = new CharacterClip();

        public string CharacterName => characterName;

        /// <summary>取某个姿势的帧组；该角色没有这个姿势时返回 null。</summary>
        public CharacterClip Get(CharacterPose pose)
        {
            CharacterClip clip;
            switch (pose)
            {
                case CharacterPose.Idle:
                    clip = idle;
                    break;
                case CharacterPose.Walk:
                    clip = walk;
                    break;
                case CharacterPose.Run:
                    clip = run;
                    break;
                case CharacterPose.Chase:
                    clip = chase;
                    break;
                case CharacterPose.Lunge:
                    clip = lunge;
                    break;
                case CharacterPose.Alert:
                    clip = alert;
                    break;
                case CharacterPose.Special:
                    clip = special;
                    break;
                default:
                    return null;
            }

            return clip != null && clip.IsValid ? clip : null;
        }

        public bool Has(CharacterPose pose)
        {
            return Get(pose) != null;
        }

        /// <summary>编辑器/生成器用：一次性写入全部帧组。</summary>
        public void Configure(
            string name,
            CharacterClip idleClip,
            CharacterClip walkClip,
            CharacterClip runClip,
            CharacterClip chaseClip,
            CharacterClip lungeClip)
        {
            characterName = name ?? string.Empty;
            idle = idleClip ?? new CharacterClip();
            walk = walkClip ?? new CharacterClip();
            run = runClip ?? new CharacterClip();
            chase = chaseClip ?? new CharacterClip();
            lunge = lungeClip ?? new CharacterClip();
        }

        /// <summary>
        /// 可选的两种扩展姿势：警觉（Alert）和专属一次性动作（Special）。
        /// 不填时 Get 返回 null，播放器会自动退回 Idle，所以老资产不用改。
        /// </summary>
        public void SetOptionalClips(CharacterClip alertClip, CharacterClip specialClip)
        {
            alert = alertClip ?? new CharacterClip();
            special = specialClip ?? new CharacterClip();
        }
    }
}
