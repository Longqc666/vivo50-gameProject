using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using D225.Core;

namespace D225.UI
{
    /// <summary>
    /// 界面总开关：主菜单、局内 HUD、暂停、失败、结局、返回确认，以及转场黑幕。
    /// 规则只有一条——「同一时刻只有一个页面亮着，Esc 只归这里管」。
    /// 它不判断游戏逻辑（能不能重试、能不能回菜单由流程模块决定），只负责显示和冻结时间。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("D225/界面/界面路由 (UiRouter)")]
    public sealed class UiRouter : MonoBehaviour
    {
        [Header("页面（拖场景里的对象，全部 RectTransform 根节点）")]
        [SerializeField] private GameObject mainMenu;
        [SerializeField] private GameObject hud;
        [SerializeField] private GameObject pauseOverlay;
        [SerializeField] private GameObject failOverlay;
        [SerializeField] private GameObject endingOverlay;

        [Header("返回确认（二次确认小窗，可留空）")]
        [SerializeField] private GameObject backConfirm;

        [Header("转场黑幕（全屏黑色 Image + CanvasGroup）")]
        [SerializeField] private CanvasGroup fadeGroup;

        [Header("行为")]
        [Tooltip("勾上后本脚本负责把 Time.timeScale 设为 0/1。等成员6 的 GameManager 接管后取消勾选")]
        [SerializeField] private bool manageTimeScale = true;

        [SerializeField] private KeyCode pauseKey = KeyCode.Escape;

        [Tooltip("启动时是否先显示主菜单")]
        [SerializeField] private bool startInMainMenu = true;

        [Tooltip("仅用于关卡场景里自带的那份调试界面：流程层（Scene_Boot 的 GameManager）在场时自动退场。\n" +
                 "关卡场景由 D225LevelBuilder 生成，会摆一份 UI_Canvas 方便单独按播放测试；" +
                 "但流程层又会实例化 D225_FlowMenu（内部同样是这份 Canvas），两份并存就会出现" +
                 "「开始菜单盖在 HUD 上、按钮被多个 EventSystem 抢掉点不动」。\n" +
                 "流程生成的界面保持不勾选。")]
        [SerializeField] private bool standaloneOnly;

        /// <summary>流程层实例化界面时给根节点起的名字（见 GameManager.EnsureView）。</summary>
        private const string FlowViewRootName = "[D225 FlowUI]";

        /// <summary>暂停状态变化（音效、输入门禁可以订阅）。</summary>
        public event Action<bool> PausedChanged;

        /// <summary>玩家点了「从检查点重试」——具体恢复交给成员6。</summary>
        public event Action RetryRequested;

        /// <summary>玩家确认返回主菜单——具体加载场景交给成员6。</summary>
        public event Action ReturnToMenuRequested;

        public bool InGame { get; private set; }
        public bool IsPaused { get; private set; }

        /// <summary>
        /// 背包等模态界面自己接管键盘时置 true：本脚本不再处理 Esc，
        /// 否则同一次 Esc 会一边关背包一边弹出暂停菜单。
        /// </summary>
        public bool InputLocked { get; set; }

        // 失败/结局界面亮着时，Esc 不应该把玩家「救」回游戏
        private bool escLocked;
        private GameManager roomFlow;

        private void Awake()
        {
            // 生成器已显式标记过的，在这里退场，连一帧都不显示。
            // 但必须排除「流程不接管」的房间场景：邻室与设备间不在区域表里，
            // GameManager 不会给它们建界面，场景自带这份就是唯一的 HUD。
            // 早先这里只判断 standaloneOnly + GameManager 是否存在，
            // 结果进设备间时把这份也销毁了，画面上一个 UI 都没有（没耐力条、没 [E] 提示、拾取也没反馈）。
            if (!standaloneOnly || GameManager.Instance == null)
            {
                return;
            }

            if (RegionCatalog.GetBySceneName(SceneManager.GetActiveScene().name) == null)
            {
                return; // 房间场景：保留这份界面
            }

            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Start()
        {
            // 旧场景里没有 standaloneOnly 标记时，靠层级兜底判断是不是重复界面
            if (IsDuplicateSceneView())
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            // 关卡场景里的界面是流程层重建的：HandleSceneLoaded 实例化预制体后会立刻调
            // ShowGameplay()，但新实例的 Start 要晚一帧才跑。如果 Start 无条件按
            // startInMainMenu 显示主菜单，换区（B→C）就会先切到 HUD、下一帧又被拉回主菜单、
            // 再被适配器切回来——中间那一下就是玩家看到的「闪一帧主菜单」。
            // 所以只要流程层已经在局内，就直接显示局内界面。
            GameManager manager = GameManager.Instance;
            if (manager != null && IsGameplayState(manager.State))
            {
                ShowGameplayImmediate();
                // 邻室使用自己的 Canvas，GameManager 不会给这份界面创建流程适配器。
                string sceneName = gameObject.scene.name;
                if (sceneName != RegionCatalog.BootSceneName && RegionCatalog.GetBySceneName(sceneName) == null)
                {
                    roomFlow = manager;
                    roomFlow.StateChanged += HandleRoomStateChanged;
                    if (roomFlow.State == GameStateId.Failed)
                        ShowFail();
                }
                return;
            }

            if (startInMainMenu)
            {
                ShowMainMenu();
            }
            else
            {
                StartGame();
            }
        }

        private void OnDestroy()
        {
            if (roomFlow != null)
                roomFlow.StateChanged -= HandleRoomStateChanged;
        }

        private void HandleRoomStateChanged(GameStateId previous, GameStateId next)
        {
            if (next == GameStateId.Failed && isActiveAndEnabled)
                ShowFail();
        }

        /// <summary>
        /// 判断这份界面是不是「关卡场景自带、需要让位给流程层」的那一份。
        ///
        /// 关卡场景由 D225LevelBuilder 生成，里面摆了一份 UI_Canvas，方便单独打开关卡按播放调试；
        /// 而流程层（Scene_Boot 里的 GameManager）会实例化 D225_FlowMenu，里面嵌套的正是同一个 Canvas。
        /// 两份并存的症状：场景那份按 startInMainMenu 弹出开始菜单盖在 HUD 上，
        /// 各自的 EventSystem 再加上关卡生成器建的一共三个抢输入，结果哪一份的按钮都点不动。
        ///
        /// 流程创建的那份挂在 "[D225 FlowUI]" 下（GameManager.EnsureView 改的名），场景自带的不是。
        /// 没有流程层时（单独打开关卡调试）一律保留。
        /// </summary>
        private bool IsDuplicateSceneView()
        {
            if (GameManager.Instance == null)
            {
                return false;
            }

            // 流程只接管区域表里的 A/B/C。邻室（222/224/226）与设备间不在表里，
            // GameManager.HandleSceneLoaded 遇到它们会直接 return，不会实例化 D225_FlowMenu ——
            // 这种情况下场景自带的这份就是房间里唯一的界面，必须保留，
            // 否则走进房间会突然没有 HUD（血量、任务栏全消失）。
            if (RegionCatalog.GetBySceneName(SceneManager.GetActiveScene().name) == null)
            {
                return false;
            }

            if (standaloneOnly)
            {
                return true;
            }

            return transform.root == null ||
                   !string.Equals(transform.root.name, FlowViewRootName, StringComparison.Ordinal);
        }

        /// <summary>这些状态说明玩家已经在局内，界面不该先退回主菜单。</summary>
        private static bool IsGameplayState(GameStateId state)
        {
            return state == GameStateId.Explore ||
                   state == GameStateId.Paused ||
                   state == GameStateId.Failed ||
                   state == GameStateId.Ending;
        }

        /// <summary>
        /// 直接切到局内页面，但不碰 Time.timeScale。
        /// 切场景期间它必须是 0，等流程层加载完、把玩家摆到出生点之后才恢复成 1；
        /// 这里要是顺手设回 1，玩家会在还没定位的时候先动起来。
        /// </summary>
        private void ShowGameplayImmediate()
        {
            InGame = true;
            escLocked = false;
            IsPaused = false;

            SetActive(mainMenu, false);
            SetActive(hud, true);
            SetActive(pauseOverlay, false);
            SetActive(failOverlay, false);
            SetActive(endingOverlay, false);
            SetActive(backConfirm, false);
        }

        private void Update()
        {
            if (!InGame || escLocked || InputLocked)
            {
                return;
            }

            if (backConfirm != null && backConfirm.activeSelf)
            {
                return; // 确认框开着时，Esc 交给确认框自己处理
            }

            if (CluePaperView.IsOpen || CluePaperView.ClosedThisFrame || LockboxDialView.IsOpen)
            {
                // 便签纸 / 密码箱拨盘开着时 Esc 归它们关；刚关掉的那一帧也不该顺手把游戏暂停了
                return;
            }

            if (Input.GetKeyDown(pauseKey))
            {
                if (IsPaused)
                {
                    Resume();
                }
                else
                {
                    Pause();
                }
            }
        }

        // ---------- 主流程 ----------

        public void ShowMainMenu()
        {
            InGame = false;
            escLocked = false;
            SetActive(mainMenu, true);
            SetActive(hud, false);
            SetActive(pauseOverlay, false);
            SetActive(failOverlay, false);
            SetActive(endingOverlay, false);
            SetActive(backConfirm, false);

            // 这里以前调 ApplyPause(false)，会同时做两件错事：
            //   1) 把 Time.timeScale 恢复成 1 —— 主菜单背后的人物、敌人立刻又能动；
            //   2) 抛 PausedChanged(false)，流程适配器据此把状态从 Paused 拉回 Explore，
            //      紧接着 ReturnToMainMenu 想从 Explore 进 MainMenu 会被状态机拒绝，场景永远不卸载。
            // 主菜单不是「恢复游戏」，所以只清自己的显示状态，时间和流程状态都不该在这里动。
            IsPaused = false;

            // 没有流程层时（直接打开 A/B/C 关卡按播放调试），没人会卸载场景，只能界面层自己把游戏按住。
            // 有 GameManager 时它会在 LoadBootRoutine / TransitionRoutine 里接管时间，这里别抢它的活。
            if (GameManager.Instance == null)
            {
                FreezeGameplay();
            }
        }

        public void StartGame()
        {
            InGame = true;
            escLocked = false;
            SetActive(mainMenu, false);
            SetActive(hud, true);
            SetActive(pauseOverlay, false);
            SetActive(failOverlay, false);
            SetActive(endingOverlay, false);
            SetActive(backConfirm, false);
            ApplyPause(false);
        }

        /// <summary>
        /// 主菜单「开始新游戏」：丢掉本地存档，从 A 区入口重新开始。
        ///
        /// 为什么要单独一个方法：流程模块的 BeginGame 是「有存档就续玩」，
        /// 玩家点「开始游戏」却跳回上次的 B 区会被当成 bug，所以新游戏必须先 ClearSave。
        /// 没有 GameManager 时（编辑器里单独打开 UI 场景调界面）退回旧的 StartGame。
        ///
        /// 注意：不要把这个方法接到名为 Start 的按钮上——流程适配器会给 Start 追加
        /// BeginGame，两个一起调会重复触发。新按钮用名字 BtnNewGame。
        /// </summary>
        public void NewGame()
        {
            GameManager manager = GameManager.Instance;
            if (manager != null)
            {
                manager.ClearSave();
                manager.BeginGame();
                return;
            }

            StartGame();
        }

        public void Pause()
        {
            if (!InGame || IsPaused)
            {
                return;
            }

            SetActive(pauseOverlay, true);
            ApplyPause(true);
        }

        public void Resume()
        {
            if (!IsPaused)
            {
                return;
            }

            SetActive(pauseOverlay, false);
            SetActive(backConfirm, false);
            ApplyPause(false);
        }

        public void ShowFail()
        {
            SetActive(pauseOverlay, false);
            SetActive(failOverlay, true);
            escLocked = true;
            ApplyPause(true);
        }

        public void ShowEnding()
        {
            SetActive(pauseOverlay, false);
            SetActive(endingOverlay, true);
            escLocked = true;
            ApplyPause(true);
        }

        /// <summary>失败界面的「重试检查点」按钮绑这个。</summary>
        public void RequestRetry()
        {
            if (roomFlow != null && roomFlow.State == GameStateId.Failed)
            {
                roomFlow.RetryFromCheckpoint();
                return;
            }

            SetActive(failOverlay, false);
            SetActive(endingOverlay, false);
            escLocked = false;
            ApplyPause(false);
            RetryRequested?.Invoke();
        }

        /// <summary>暂停界面的「返回主菜单」按钮绑这个（会先弹二次确认）。</summary>
        public void AskBackToMenu()
        {
            if (backConfirm != null)
            {
                SetActive(backConfirm, true);
                return;
            }

            ConfirmBackToMenu();
        }

        public void CancelBack()
        {
            SetActive(backConfirm, false);
        }

        public void ConfirmBackToMenu()
        {
            SetActive(backConfirm, false);
            ShowMainMenu();

            // 先让流程层去卸载场景（它会从 Paused 正常进 MainMenu），再兜一层
            ReturnToMenuRequested?.Invoke();
            StartCoroutine(FreezeIfFlowDidNotTakeOver());
        }

        /// <summary>
        /// 返回主菜单的兜底：如果流程层没接手（状态机拒绝迁移、Scene_Boot 不在 Build Settings、
        /// 或者压根没有 GameManager），一帧后自己把游戏冻住。
        /// 没有这层保护就会出现「主菜单盖在上面，人物在下面继续走」。
        /// </summary>
        private IEnumerator FreezeIfFlowDidNotTakeOver()
        {
            yield return null;

            GameManager manager = GameManager.Instance;
            if (manager != null && manager.State == GameStateId.MainMenu)
            {
                yield break; // 流程层已经接手，时间交给它管
            }

            FreezeGameplay();
        }

        /// <summary>
        /// 把还在跑的游戏按住：时间缩放归零 + 清掉刚体残余速度。
        /// 只冻时间不够 —— 下次「继续游戏」时刚体还带着上次的速度，人物会自己滑一段。
        /// </summary>
        private void FreezeGameplay()
        {
            if (manageTimeScale)
            {
                Time.timeScale = 0f;
            }

            foreach (Rigidbody2D body in FindObjectsOfType<Rigidbody2D>())
            {
                body.velocity = Vector2.zero;
                body.angularVelocity = 0f;
            }
        }

        // ---------- 转场黑幕 ----------

        public IEnumerator FadeOut(float seconds = 0.6f)
        {
            yield return FadeTo(1f, seconds);
        }

        public IEnumerator FadeIn(float seconds = 0.6f)
        {
            yield return FadeTo(0f, seconds);
        }

        /// <summary>切场景前先把黑幕拉满，避免加载时露出空白画面。</summary>
        /// <summary>
        /// 主菜单「退出游戏」：编辑器里停止播放，打包成 exe 后真正退出。
        /// 之前这里是空的，导致流程模块只能把按钮当成占位关掉（生成器按名字 End 隐藏它）。
        /// </summary>
        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void SetFadeInstant(float alpha)
        {
            if (fadeGroup == null)
            {
                // 场景里的 UI_Canvas 没拖转场黑幕时，交给独立的 SceneTransitioner。
                // 不转的话流程层的 FadeOut/FadeIn 会静默跳过，切区域看起来像瞬移。
                SceneTransitioner.SetInstant(alpha);
                return;
            }

            fadeGroup.alpha = Mathf.Clamp01(alpha);
            fadeGroup.blocksRaycasts = alpha > 0.01f;
        }

        private IEnumerator FadeTo(float target, float seconds)
        {
            if (fadeGroup == null)
            {
                // 同上：没配黑幕就走 SceneTransitioner 的全屏遮罩，保证过渡一定存在
                yield return SceneTransitioner.FadeTo(target, seconds);
                yield break;
            }

            fadeGroup.blocksRaycasts = true;
            float from = fadeGroup.alpha;
            float duration = Mathf.Max(0.01f, seconds);
            float t = 0f;

            while (t < duration)
            {
                // 界面动画一律用 unscaledDeltaTime，暂停时也能正常淡入淡出
                t += Time.unscaledDeltaTime;
                fadeGroup.alpha = Mathf.Lerp(from, target, t / duration);
                yield return null;
            }

            fadeGroup.alpha = target;
            fadeGroup.blocksRaycasts = target > 0.01f;
        }

        // ---------- 内部 ----------

        private void ApplyPause(bool paused)
        {
            IsPaused = paused;

            if (manageTimeScale)
            {
                Time.timeScale = paused ? 0f : 1f;
            }

            PausedChanged?.Invoke(paused);
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }
    }
}
