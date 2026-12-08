namespace D225.Interact
{
    /// <summary>
    /// 手电筒的「现在不能开」状态来源。
    /// PlayerController（控制锁）与 PlayerHiding（柜子里 / 被抓）都实现它，
    /// 手电筒只认这个接口，不需要反过来引用玩家模块，EditMode 测试也能塞一个假的进来。
    /// </summary>
    public interface IFlashlightBlocker
    {
        /// <summary>true 时手电不能切换，已经亮着的也会暂时压暗。</summary>
        bool BlocksFlashlight { get; }
    }
}
