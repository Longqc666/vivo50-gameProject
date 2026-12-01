namespace D225.Characters
{
    /// <summary>角色表现层使用的姿势（对应美术交付的动画帧组）。</summary>
    public enum CharacterPose
    {
        /// <summary>站立呼吸。</summary>
        Idle = 0,

        /// <summary>走路循环。</summary>
        Walk = 1,

        /// <summary>奔跑循环。</summary>
        Run = 2,

        /// <summary>鬼怪追逐。</summary>
        Chase = 3,

        /// <summary>鬼怪扑击。</summary>
        Lunge = 4,
    }
}
