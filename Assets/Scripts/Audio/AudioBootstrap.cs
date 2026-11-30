using UnityEngine;

namespace D225.Audio
{
    /// <summary>
    /// 音频启动器：任何场景启动时，确保场景里有一个 <see cref="AudioManager"/>，并把音效表塞给它。
    ///
    /// 为什么不在场景里摆一个：
    /// 正式流程的界面与常驻对象是 <c>GameManager</c> 用代码 Instantiate 的，编辑器里没有机会摆；
    /// 关卡场景 A/B/C 又不在我们手上，不该为了一个音频对象去改别人的场景。
    /// 用 <c>RuntimeInitializeOnLoadMethod</c> 就能做到「零场景改动、每个场景都有声音」。
    ///
    /// 音效表固定放在 <c>Assets/Resources/D225_SfxLibrary.asset</c>，
    /// 换音频只改这张表，不用改代码、不用重新拖引用。
    /// </summary>
    public static class AudioBootstrap
    {
        /// <summary>音效表在 Resources 下的路径（不带扩展名）。</summary>
        public const string LibraryResourcePath = "D225_SfxLibrary";

        private const string RootName = "[D225 Audio]";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureAudio()
        {
            // 已经有人建过了（比如你在场景里手动摆了一个），就什么都不做，避免两份同时响
            if (AudioManager.Instance != null)
            {
                return;
            }

            GameObject root = new GameObject(RootName);
            AudioManager manager = root.AddComponent<AudioManager>();
            manager.SetLibrary(Resources.Load<SfxLibrary>(LibraryResourcePath));

            // 跨场景常驻：切区时环境声可以淡入淡出，而不是被硬切断
            Object.DontDestroyOnLoad(root);

            // 音效导演也一起建出来，负责「谁在什么时候响」；它自己会去找背包和任务日志
            root.AddComponent<SfxDirector>();
        }
    }
}
