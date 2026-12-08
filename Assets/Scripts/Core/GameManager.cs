using System.Collections;
using System.Collections.Generic;
using D225.Interact;
using D225.Quest;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace D225.Core
{
    /// <summary>
    /// 流程总控（成员6）：状态机、任务状态、场景衔接、检查点、失败重试与结算。
    ///
    /// 设计约束（便于其他人接入，也便于自测）：
    /// · 唯一负责写 <c>Time.timeScale</c> 的组件；暂停/失败/结算/切场景时置 0，探索时置 1。
    ///   成员1 的移动与交互都按 <c>Time.deltaTime</c>、<c>Time.timeScale</c> 工作，因此不改他们的脚本也能冻结。
    /// · 不直接引用成员1/2/5 的具体类型：只通过 <see cref="IGameFlowView"/>、<see cref="IQuestLog"/>
    ///   和 Unity 消息（<c>SendMessage("ResetAfterFailure")</c>）对接。
    /// · 区域出口按坐标判定（<see cref="RegionCatalog"/>），因此不需要往成员3 的场景里加组件。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("D225/流程/流程总控 (GameManager)")]
    public sealed class GameManager : MonoBehaviour
    {
        public const float DefaultFadeSeconds = 0.45f;

        private static GameManager instance;

        /// <summary>
        /// 跨场景搬运的任务标记。每个关卡场景各有一个 QuestLogProvider（成员4 的 Prefab），
        /// 场景一卸载进度就跟着没了；切场景时在这里存一份、到新场景再写回去。
        /// </summary>
        private readonly HashSet<PuzzleFlag> carriedFlags = new HashSet<PuzzleFlag>();

        /// <summary>
        /// 跨场景搬运的道具 id。背包挂在每个场景的 Player 上，场景一卸载就没了；
        /// 场景门（SceneDoor）换场景不走 StartTransition，检查点那套恢复不会执行，
        /// 所以这里在场景加载时订阅背包变化、进新场景再补回去（保险丝要从一楼带到三楼）。
        /// </summary>
        private readonly HashSet<string> carriedItemIds = new HashSet<string>(System.StringComparer.Ordinal);

        private Inventory boundInventory;

        [Header("表现层（拖入 Assets/Prefabs/UI/D225_FlowMenu.prefab；留空则只有逻辑没有界面）")]
        [SerializeField] private GameObject flowMenuPrefab;

        [Header("启动")]
        [Tooltip("在 Scene_Boot 里先显示主菜单；关闭则直接进 A 区。")]
        [SerializeField] private bool startInMainMenu = true;

        internal const string SaveKey = "D225.save.v1";

        [Header("存档（检查点落盘）")]
        [Tooltip("把检查点写进 PlayerPrefs：退出游戏后仍保留，通关（结算）时自动清除。")]
        [SerializeField] private bool persistCheckpoint = true;

        [Tooltip("再次打开游戏点「开始」时，从存档的检查点继续；关闭则每次都从 A 区入口开始。")]
        [SerializeField] private bool resumeFromSave = true;

        [Tooltip("读档时把 ItemId 还原成 ItemData 用；由「D225/流程/2」装配器自动填充 Assets/Data/Items 下的全部配置。")]
        [SerializeField] private ItemData[] itemCatalog = new ItemData[0];

        [Header("调试")]
        [SerializeField] private bool verboseLog = true;

        private readonly GameStateMachine machine = new GameStateMachine(GameStateId.Init);
        private readonly CheckpointBook checkpoints = new CheckpointBook();
        private readonly List<CheckpointPoint> sceneCheckpoints = new List<CheckpointPoint>();

        private QuestJournal quest;
        private IGameFlowView view;
        private GameObject viewInstance;
        private Transform player;
        private Inventory playerInventory;
        private RegionInfo currentRegion;
        private Coroutine transition;
        private bool busy;
        private string lastBlockedExitReason;

        // 读档专用：存档里记的玩家坐标。只在「从存档进游戏」那一次生效，
        // 用完立刻清掉，免得之后的换区/重试把玩家又拽回老位置。
        private bool hasPendingPosition;
        private Vector2 pendingPosition;

        /// <summary>全局单例；没有流程的关卡场景里为 null。</summary>
        public static GameManager Instance => instance;

        public GameStateMachine Machine => machine;

        public GameStateId State => machine.Current;

        public QuestJournal Quest => quest;

        public CheckpointBook Checkpoints => checkpoints;

        public RegionInfo CurrentRegion => currentRegion;

        public CheckpointData CurrentCheckpoint => checkpoints.Current;

        /// <summary>是否正在切场景/重试（此时输入与抓捕都不应生效）。</summary>
        public bool IsBusy => busy || transition != null;

        public event System.Action<GameStateId, GameStateId> StateChanged;

        public event System.Action<CheckpointData> CheckpointSaved;

        // ================================================================== 生命周期

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Debug.LogWarning("[D225.流程] 已存在 GameManager，销毁重复实例。", this);
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);

            machine.Changed += HandleStateChanged;
            machine.Rejected += (target, reason) => Log("状态迁移被拒绝：" + reason, true);

            SceneManager.sceneLoaded += HandleSceneLoaded;

            // 构建后冒烟（T09/T10/T11/T12）：只有命令行带 -d225-smoke 时才挂上去
            if (FlowSmokeDriver.Requested && GetComponent<FlowSmokeDriver>() == null)
            {
                gameObject.AddComponent<FlowSmokeDriver>();
            }
        }

        private void Start()
        {
            RebindQuest();

            if (string.Equals(SceneManager.GetActiveScene().name, RegionCatalog.BootSceneName,
                              System.StringComparison.Ordinal))
            {
                if (startInMainMenu)
                {
                    EnterMainMenu();
                }
                else
                {
                    BeginGame();
                }
            }
            else
            {
                AdoptCurrentScene();
            }
        }

        private void OnDestroy()
        {
            if (instance != this)
            {
                return;
            }

            instance = null;
            SceneManager.sceneLoaded -= HandleSceneLoaded;

            ReleaseQuest();

            DestroyView();
            Time.timeScale = 1f;
            GameState.Publish(GameStateId.Init);
        }

        private void Update()
        {
            if (machine.Current != GameStateId.Explore || IsBusy)
            {
                return;
            }

            TrackCheckpoints();
            CheckRegionExit();
        }

        // ================================================================== 对外流程 API

        /// <summary>主菜单「开始游戏」：有新存档就从存档检查点继续，否则从第一区入口开始。</summary>
        public bool BeginGame()
        {
            if (machine.Current == GameStateId.Explore || IsBusy)
            {
                Log("BeginGame 被忽略：已经在游戏中或正在加载。", true);
                return false;
            }

            ResetSession();

            RegionInfo first = RegionCatalog.Get(RegionCatalog.FirstRegionId);
            if (first == null)
            {
                Log("区域表里没有第一区，无法开始游戏。", true);
                return false;
            }

            RegionInfo target = first;
            string spawnId = first.EntrySpawnId;

            if (TryApplySave(out RegionInfo savedRegion, out string savedSpawn))
            {
                target = savedRegion;
                spawnId = savedSpawn;
            }

            StartTransition(target, spawnId, replaceCheckpoint: true);
            return true;
        }

        /// <summary>
        /// 暂停开关。只允许探索↔暂停这一对；失败/结算/加载中一律忽略
        /// （对应异常清单里的「暂停仍被抓」「切场景期间重复触发」）。
        /// </summary>
        public bool RequestPause(bool paused)
        {
            if (paused)
            {
                if (machine.Current != GameStateId.Explore || IsBusy)
                {
                    return false;
                }

                // 暂停时落一次盘。暂停是玩家「要离开」最明确的信号，
                // 不写的话存档还停在刚进场景那一刻，读档自然回到门口。
                SaveCheckpointNow(null);

                return machine.TryEnter(GameStateId.Paused, out _);
            }

            if (machine.Current != GameStateId.Paused)
            {
                return false;
            }

            return machine.TryEnter(GameStateId.Explore, out _);
        }

        /// <summary>
        /// 成员2 在抓捕判定成立时调用。<paramref name="source"/> 只用于日志。
        /// 非探索态（暂停、加载中、已经失败）一律不结算，避免「暂停仍被抓」。
        /// </summary>
        public bool NotifyPlayerCaught(string source = null)
        {
            if (machine.Current != GameStateId.Explore)
            {
                Log("抓捕结算被忽略：当前状态 " + machine.Current + "（来源 " + (source ?? "未知") + "）。", true);
                return false;
            }

            if (IsBusy)
            {
                Log("抓捕结算被忽略：场景切换/重试进行中（来源 " + (source ?? "未知") + "）。", true);
                return false;
            }

            // 被抓的位置不能写进存档：那是危险点，下次读档一进去就会被同一只鬼再抓一次
            SaveCheckpointNow(null, recordPosition: false);

            if (!machine.TryEnter(GameStateId.Failed, out string reason))
            {
                Log("进入失败态失败：" + reason, true);
                return false;
            }

            return true;
        }

        /// <summary>失败页「从检查点重试」。</summary>
        public bool RetryFromCheckpoint()
        {
            if (machine.Current != GameStateId.Failed)
            {
                Log("重试被忽略：当前状态 " + machine.Current + "。", true);
                return false;
            }

            if (IsBusy)
            {
                Log("重试被忽略：已经在加载中。", true);
                return false;
            }

            CheckpointData checkpoint = checkpoints.Current;
            RegionInfo target = null;
            string spawnId = null;

            if (checkpoint != null)
            {
                target = RegionCatalog.Get(checkpoint.SceneId);
                spawnId = checkpoint.SpawnId;
            }

            if (target == null)
            {
                Log("没有可用的检查点，重试退化为「从本区入口重新开始」。", true);
                target = currentRegion ?? RegionCatalog.Get(RegionCatalog.FirstRegionId);
                spawnId = target.EntrySpawnId;
                StartTransition(target, spawnId, replaceCheckpoint: true);
                return target != null;
            }

            StartTransition(target, spawnId, replaceCheckpoint: false, isRetry: true);
            return true;
        }

        /// <summary>暂停/失败页「返回主菜单」。</summary>
        public bool ReturnToMainMenu()
        {
            if (IsBusy)
            {
                return false;
            }

            if (machine.Current == GameStateId.MainMenu)
            {
                return false;
            }

            GameStateId previousState = machine.Current;

            if (machine.Current != GameStateId.Init &&
                !machine.TryEnter(GameStateId.MainMenu, out string reason))
            {
                Log("返回主菜单被拒绝：" + reason, true);
                return false;
            }

            // 回主菜单前再落一次盘：从探索态直接返回（没经过暂停页）时，
            // 上面那次暂停存档根本没发生，不补这一步读档还是会回到门口。
            // 结算/失败态不写，免得把已经结束的进度又存回去。
            if (previousState == GameStateId.Explore || previousState == GameStateId.Paused)
            {
                SaveCheckpointNow(null);
            }

            ResetSession();
            StartCoroutine(LoadBootRoutine());
            return true;
        }

        /// <summary>撤离成功（EvacuationZone 写 EvacuationComplete 时自动触发，也可手动调）。</summary>
        public bool NotifyEvacuated()
        {
            if (machine.Current != GameStateId.Explore)
            {
                Log("结算被忽略：当前状态 " + machine.Current + "。", true);
                return false;
            }

            return machine.TryEnter(GameStateId.Ending, out _);
        }

        /// <summary>存档当前检查点；<paramref name="bestSpawnId"/> 为空时取「已通过的最靠右检查点」。</summary>
        /// <param name="recordPosition">
        /// 是否连玩家坐标一起存。暂停/回主菜单要存（读档回到上次站的地方）；
        /// 被抓时不要存——那是危险位置，读档一进去就会被再抓一次。
        /// </param>
        public bool SaveCheckpointNow(string bestSpawnId, bool recordPosition = true)
        {
            RegionInfo region = currentRegion;
            if (region == null)
            {
                return false;
            }

            string spawnId = bestSpawnId;
            int order = 0;

            if (string.IsNullOrEmpty(spawnId))
            {
                CheckpointPoint best = FindBestCheckpoint(out order);
                spawnId = best != null ? best.SpawnId : region.EntrySpawnId;
            }
            else
            {
                CheckpointPoint named = FindCheckpoint(spawnId);
                if (named != null)
                {
                    order = named.Order;
                }
            }

            CheckpointData data = checkpoints.Save(region.Id, spawnId, ResolveInventory(), quest, order);
            CheckpointSaved?.Invoke(data);
            PersistSave(data, recordPosition);
            Log("检查点已保存：" + data + (recordPosition ? "（含坐标）" : "（仅锚点）"));
            return true;
        }

        /// <summary>清除本地存档（新开局、通关、或调试时用）。</summary>
        public void ClearSave()
        {
            if (!PlayerPrefs.HasKey(SaveKey))
            {
                return;
            }

            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            Log("本地存档已清除。");
        }

        [ContextMenu("清除本地存档")]
        private void ClearSaveFromContextMenu()
        {
            ClearSave();
        }

        /// <summary>读档：把检查点与任务标记灌回本局；返回是否有可用存档。</summary>
        private bool TryApplySave(out RegionInfo region, out string spawnId)
        {
            region = null;
            spawnId = null;

            if (!persistCheckpoint)
            {
                return false;
            }

            SaveFile save = SaveFile.FromJson(PlayerPrefs.GetString(SaveKey, string.Empty));
            if (save == null)
            {
                return false;
            }

            region = RegionCatalog.Get(save.sceneId);
            if (region == null)
            {
                Log("存档指向的区域「" + save.sceneId + "」不在区域表里，忽略该存档。", true);
                return false;
            }

            CheckpointData data = save.ToCheckpoint(itemCatalog, out int missing);
            checkpoints.Restore(data);
            quest.Restore(data.Flags);
            spawnId = data.SpawnId;

            // 有坐标就优先用坐标（v2 存档）；老存档没有坐标，退回 spawnId 指的检查点
            if (save.hasPosition && IsFinite(save.posX) && IsFinite(save.posY))
            {
                pendingPosition = new Vector2(save.posX, save.posY);
                hasPendingPosition = true;
            }

            Log("从存档继续：" + data.SceneId + "/" + data.SpawnId +
                (hasPendingPosition
                    ? "（上次位置 " + pendingPosition.x.ToString("0.00") + ", " +
                      pendingPosition.y.ToString("0.00") + "）"
                    : "（旧存档没有坐标，回检查点）") +
                "，标记 " + data.Flags.Length + " 个" +
                (missing > 0 ? "，" + missing + " 个物品不在 ItemData 目录里" : string.Empty));
            return true;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private void PersistSave(CheckpointData data, bool recordPosition)
        {
            if (!persistCheckpoint || data == null ||
                string.IsNullOrEmpty(data.SceneId) || string.IsNullOrEmpty(data.SpawnId))
            {
                return;
            }

            SaveFile save = SaveFile.FromCheckpoint(data);

            // spawnId 只是「最近通过的检查点锚点」，玩家可能已经走出去很远，
            // 所以每次落盘都额外记下当前坐标，读档才能站回原处。
            if (recordPosition && player != null)
            {
                save.hasPosition = true;
                save.posX = player.position.x;
                save.posY = player.position.y;
            }

            PlayerPrefs.SetString(SaveKey, save.ToJson());
            PlayerPrefs.Save();
        }

        /// <summary>读档进场景后，用存档里的坐标盖掉锚点坐标（锚点只作兜底）。</summary>
        private void ApplyPendingPosition()
        {
            if (!hasPendingPosition)
            {
                return;
            }

            hasPendingPosition = false;

            if (player == null)
            {
                return;
            }

            // 读档坐标是玩家真正站过的位置，正常情况下本来就贴地；
            // 但旧档没存坐标时回落到锚点，地面高度一改同样会悬空，所以这里也过一遍贴地。
            Vector2 stand = SnapToGround(pendingPosition);

            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.velocity = Vector2.zero;
                body.position = stand;
            }

            player.position = stand;
            Log("读档回到上次位置 (" + pendingPosition.x.ToString("0.00") + ", " +
                pendingPosition.y.ToString("0.00") + ")");
        }

        // ================================================================== 场景

        private void AdoptCurrentScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            RegionInfo region = RegionCatalog.GetBySceneName(scene.name);

            if (region == null)
            {
                Log("场景「" + scene.name + "」不在区域表里：流程不接管。", true);
                GameState.Publish(GameStateId.Init);
                return;
            }

            currentRegion = region;
            EnsureView();
            CacheSceneActors();

            if (machine.Current != GameStateId.Explore)
            {
                machine.ForceSet(GameStateId.Init);
                machine.TryEnter(GameStateId.Explore, out _);
            }

            SaveCheckpointNow(region.EntrySpawnId);
        }

        private void StartTransition(RegionInfo region, string spawnId, bool replaceCheckpoint,
                                     bool isRetry = false)
        {
            if (region == null)
            {
                Log("切场景失败：目标区域为空。", true);
                return;
            }

            if (transition != null)
            {
                Log("切场景被忽略：上一次切换还没结束。", true);
                return;
            }

            transition = StartCoroutine(TransitionRoutine(region, spawnId, replaceCheckpoint, isRetry));
        }

        private IEnumerator TransitionRoutine(RegionInfo region, string spawnId, bool replaceCheckpoint,
                                             bool isRetry)
        {
            busy = true;
            Time.timeScale = 0f; // 淡出与加载期间冻结：成员1 的脚本按 timeScale 自动停手

            // 场景一卸载，本关的 QuestLogProvider 就没了：切之前先抄一份永久标记
            CaptureCarriedFlags();

            if (view != null)
            {
                yield return view.FadeOut(DefaultFadeSeconds);
                view.SetFadeInstant(1f);
            }

            // 同区重试也重载场景：鬼怪位置、消耗品等临时状态靠重载重置（策划案 5.6）
            AsyncOperation load = SceneManager.LoadSceneAsync(region.SceneName, LoadSceneMode.Single);
            if (load == null)
            {
                Log("场景「" + region.SceneName + "」加载失败：Build Settings 里可能没有它。", true);
                busy = false;
                transition = null;
                Time.timeScale = 1f;
                yield break;
            }

            while (!load.isDone)
            {
                yield return null;
            }

            // 等一帧，确保新场景物体的 Awake/OnEnable 都跑完
            yield return null;

            currentRegion = region;
            CacheSceneActors();
            PlacePlayer(spawnId);

            // 读档时覆盖掉锚点坐标：PlacePlayer 只是兜底，坐标才是「上次的位置」
            ApplyPendingPosition();

            RestoreFromCheckpoint(restoreInventory: true);
            RestoreCarriedInventory();

            if (replaceCheckpoint)
            {
                SaveCheckpointNow(spawnId);
            }

            ResetSceneActors(isRetry);

            if (machine.Current != GameStateId.Explore)
            {
                machine.ForceSet(GameStateId.Init);
                machine.TryEnter(GameStateId.Explore, out _);
            }

            Time.timeScale = 1f;
            busy = false;
            transition = null;

            if (view != null)
            {
                yield return view.FadeIn(DefaultFadeSeconds);
            }

            Log("进入 " + region.Id + " 区，出生点 " + spawnId);
        }

        private IEnumerator LoadBootRoutine()
        {
            busy = true;
            Time.timeScale = 0f;

            // 回主菜单等于重开一局：跨场景抄下的标记不能再带到下一局
            carriedFlags.Clear();

            if (view != null)
            {
                yield return view.FadeOut(DefaultFadeSeconds);
            }

            DestroyView();

            if (!string.Equals(SceneManager.GetActiveScene().name, RegionCatalog.BootSceneName,
                               System.StringComparison.Ordinal))
            {
                AsyncOperation load = SceneManager.LoadSceneAsync(RegionCatalog.BootSceneName, LoadSceneMode.Single);
                if (load != null)
                {
                    while (!load.isDone)
                    {
                        yield return null;
                    }
                }
                else
                {
                    Log("主菜单场景 Scene_Boot 不在 Build Settings 里。", true);
                }
            }

            yield return null;

            currentRegion = null;
            player = null;
            playerInventory = null;
            sceneCheckpoints.Clear();
            busy = false;
            Time.timeScale = 1f;

            machine.ForceSet(GameStateId.Init);
            machine.TryEnter(GameStateId.MainMenu, out _);
            GameState.Publish(GameStateId.MainMenu);

            EnsureView();
            if (view != null)
            {
                view.ShowMainMenu();
                yield return view.FadeIn(DefaultFadeSeconds);
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (instance != this)
            {
                return;
            }

            RebindQuest();
            // 旧场景的界面会随场景卸载一起销毁；这里丢掉死引用，稍后按新场景重建
            DestroyView();

            if (string.Equals(scene.name, RegionCatalog.BootSceneName, System.StringComparison.Ordinal))
            {
                currentRegion = null;
                player = null;
                playerInventory = null;
                sceneCheckpoints.Clear();

                if (!busy)
                {
                    machine.ForceSet(GameStateId.Init);
                    machine.TryEnter(GameStateId.MainMenu, out _);
                    GameState.Publish(GameStateId.MainMenu);
                    EnsureView();
                    view?.ShowMainMenu();
                    Time.timeScale = 1f;
                }

                return;
            }

            RegionInfo region = RegionCatalog.GetBySceneName(scene.name);
            BindInventoryFromScene();

            if (region == null)
            {
                // 邻室 / 设备间这类可选房间不在区域表里，流程不接管；
                // 但把跨场景抄下的标记与道具灌进去，免得这些房间里的交互读不到前面的进度。
                ApplyCarriedFlags();
                RestoreCarriedInventory();
                return;
            }

            currentRegion = region;
            CacheSceneActors();

            // 新场景的进度来源是全新的：把切场景前抄下的标记写回
            ApplyCarriedFlags();
            RestoreCarriedInventory();

            // 每个关卡场景都要有自己的界面实例（HUD 绑的是本场景的角色），
            // 切区过程中也要建好，否则淡入后玩家看不到任务栏/耐力条。
            EnsureView();
            view?.ShowGameplay();

            if (!busy)
            {
                // 这里刻意不再调 RestoreFromCheckpoint：它会用检查点快照覆盖任务进度，
                // 从关卡内的场景门（SceneDoor）切过来时会把门里刚拿到的进度（例如刚捡的保险丝）
                // 盖回旧状态。进度已由上面的 ApplyCarriedFlags() 按跨场景携带的标记恢复。
                machine.ForceSet(GameStateId.Init);
                machine.TryEnter(GameStateId.Explore, out _);
                Time.timeScale = 1f;
                view?.ShowGameplay();
            }
        }

        // ================================================================== 内部：状态/表现

        private void EnterMainMenu()
        {
            EnsureView();
            machine.ForceSet(GameStateId.Init);
            machine.TryEnter(GameStateId.MainMenu, out _);
            GameState.Publish(GameStateId.MainMenu);
            Time.timeScale = 1f;

            if (view != null)
            {
                view.ShowMainMenu();
                view.SetFadeInstant(0f);
            }
        }

        private void HandleStateChanged(GameStateId previous, GameStateId next)
        {
            GameState.Publish(next);
            StateChanged?.Invoke(previous, next);

            switch (next)
            {
                case GameStateId.Paused:
                case GameStateId.Failed:
                case GameStateId.Ending:
                    Time.timeScale = 0f;
                    break;
                default:
                    Time.timeScale = 1f;
                    break;
            }

            if (view != null)
            {
                switch (next)
                {
                    case GameStateId.MainMenu:
                        view.ShowMainMenu();
                        break;
                    case GameStateId.Explore:
                        if (previous == GameStateId.Paused)
                        {
                            view.ShowPause(false);
                        }
                        else
                        {
                            view.ShowGameplay();
                        }
                        break;
                    case GameStateId.Paused:
                        view.ShowPause(true);
                        break;
                    case GameStateId.Failed:
                        view.ShowFail();
                        break;
                    case GameStateId.Ending:
                        view.ShowEnding();
                        break;
                }
            }

            // 通关即视为一局结束：清掉本地存档，下次点「开始」从 A 区重新来
            if (next == GameStateId.Ending)
            {
                ClearSave();
            }

            Log("状态：" + previous + " → " + next);
        }

        private void HandleFlagRaised(PuzzleFlag flag)
        {
            if (flag != PuzzleFlag.EvacuationComplete)
            {
                return;
            }

            if (machine.Current == GameStateId.Explore && !IsBusy)
            {
                machine.TryEnter(GameStateId.Ending, out _);
            }
        }

        /// <summary>切场景前：把当前场景的永久标记存下来。</summary>
        private void CaptureCarriedFlags()
        {
            carriedFlags.Clear();

            IQuestLog log = QuestLogLocator.Resolve();
            if (log == null)
            {
                return;
            }

            foreach (PuzzleFlag flag in log.RaisedFlags)
            {
                carriedFlags.Add(flag);
            }

            Log("存档任务标记 " + carriedFlags.Count + " 个，切场景后写回。");
        }

        /// <summary>新场景加载后：把存下的标记写回本场景的进度来源。</summary>
        private void ApplyCarriedFlags()
        {
            if (carriedFlags.Count == 0)
            {
                return;
            }

            IQuestLog log = QuestLogLocator.Resolve();
            if (log == null)
            {
                return;
            }

            int applied = 0;
            foreach (PuzzleFlag flag in carriedFlags)
            {
                if (!log.HasFlag(flag) && log.SetFlag(flag))
                {
                    applied++;
                }
            }

            if (applied > 0)
            {
                Log("跨场景恢复任务标记 " + applied + " 个。");
            }
        }

        private void RebindQuest()
        {
            ReleaseQuest();
            QuestLogLocator.InvalidateCache();
            quest = QuestJournal.ForCurrentScene();
            quest.FlagRaised += HandleFlagRaised;
        }

        private void ReleaseQuest()
        {
            if (quest == null)
            {
                return;
            }

            quest.FlagRaised -= HandleFlagRaised;
            quest.Dispose();
            quest = null;
        }

        private void EnsureView()
        {
            // 接口引用不会像 UnityEngine.Object 那样把「已销毁」判成 null，这里显式清一次
            if (view is UnityEngine.Object unityView && unityView == null)
            {
                view = null;
                viewInstance = null;
            }

            if (view != null || flowMenuPrefab == null)
            {
                return;
            }

            viewInstance = Instantiate(flowMenuPrefab);
            viewInstance.name = "[D225 FlowUI]";
            view = viewInstance.GetComponentInChildren<IGameFlowView>(true);

            if (view == null)
            {
                Log("D225_FlowMenu.prefab 里没有 IGameFlowView 实现，界面不可用。", true);
            }
        }

        private void DestroyView()
        {
            if (viewInstance != null)
            {
                Destroy(viewInstance);
            }

            viewInstance = null;
            view = null;
        }

        // ================================================================== 内部：场景对象

        /// <summary>订阅当前场景玩家的背包，把入包/出包记进跨场景清单（不清空旧清单）。</summary>
        private void BindInventoryFromScene()
        {
            GameObject playerObject = GameObject.FindWithTag("Player");
            Inventory inventory = playerObject != null
                ? playerObject.GetComponentInChildren<Inventory>(true)
                : null;

            if (boundInventory == inventory)
            {
                playerInventory = inventory;
                return;
            }

            if (boundInventory != null)
            {
                boundInventory.ItemAdded -= HandleCarriedItemAdded;
                boundInventory.ItemRemoved -= HandleCarriedItemRemoved;
            }

            boundInventory = inventory;
            playerInventory = inventory;

            if (inventory != null)
            {
                inventory.ItemAdded += HandleCarriedItemAdded;
                inventory.ItemRemoved += HandleCarriedItemRemoved;
            }
        }

        private void HandleCarriedItemAdded(ItemData item, int count)
        {
            if (item != null)
            {
                carriedItemIds.Add(item.ItemId);
            }
        }

        private void HandleCarriedItemRemoved(ItemData item, int remaining)
        {
            if (item != null && remaining <= 0)
            {
                carriedItemIds.Remove(item.ItemId);
            }
        }

        /// <summary>把跨场景带来的道具补进当前背包；重复的会被 Inventory.TryAdd 拒绝，因此可重复调用。</summary>
        private void RestoreCarriedInventory()
        {
            Inventory inventory = ResolveInventory();
            if (inventory == null || carriedItemIds.Count == 0)
            {
                return;
            }

            int restored = 0;
            // 用快照遍历：TryAdd 会触发 ItemAdded，事件里可能改 carriedItemIds
            foreach (string itemId in new List<string>(carriedItemIds))
            {
                ItemData data = FindItemData(itemId);
                if (data == null)
                {
                    Log("跨场景道具「" + itemId + "」不在 ItemData 目录里，无法恢复。", true);
                    continue;
                }

                if (inventory.TryAdd(data, out _))
                {
                    restored++;
                }
            }

            if (restored > 0)
            {
                Log("跨场景恢复道具 " + restored + " 件。");
            }
        }

        private ItemData FindItemData(string itemId)
        {
            if (itemCatalog == null)
            {
                return null;
            }

            foreach (ItemData item in itemCatalog)
            {
                if (item != null && string.Equals(item.ItemId, itemId, System.StringComparison.Ordinal))
                {
                    return item;
                }
            }

            return null;
        }

        private void CacheSceneActors()
        {
            sceneCheckpoints.Clear();

            GameObject playerObject = GameObject.FindWithTag("Player");
            player = playerObject != null ? playerObject.transform : null;
            playerInventory = playerObject != null
                ? playerObject.GetComponentInChildren<Inventory>(true)
                : null;

            if (player == null)
            {
                Log("场景里没有 Player 标签的对象：出生点与检查点恢复会跳过。", true);
            }

            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                CollectCheckpoints(root.transform);
            }

            sceneCheckpoints.Sort((a, b) => a.X.CompareTo(b.X));
            for (int i = 0; i < sceneCheckpoints.Count; i++)
            {
                sceneCheckpoints[i].Order = i;
            }
        }

        private void CollectCheckpoints(Transform node)
        {
            if (node.name.StartsWith("CP_", System.StringComparison.Ordinal))
            {
                sceneCheckpoints.Add(new CheckpointPoint(node.name, node.position.x, node.position.y));
                return;
            }

            for (int i = 0; i < node.childCount; i++)
            {
                CollectCheckpoints(node.GetChild(i));
            }
        }

        private void PlacePlayer(string spawnId)
        {
            if (player == null)
            {
                return;
            }

            Vector2 position = new Vector2(1.2f, -1.04f); // 关卡数据里的默认站姿
            CheckpointPoint point = FindCheckpoint(spawnId);
            if (point != null)
            {
                position = new Vector2(point.X, point.Y);
            }
            else
            {
                Log("没有找到出生点 " + spawnId + "，使用默认坐标 (1.2, -1.04)。", true);
            }

            // 落点是「站立锚点」，但地面碰撞体会被关卡调整（v0.5 把七个场景的顶面从 -1.84 下调到 -2.24），
            // 锚点没跟着改，直接落位就会悬空 1.2 米再自由落体（约 0.5 秒），看起来像「从天上掉下来」。
            // 这里向下投射贴到实际地面，地面以后再怎么调都不用改落点数据。
            position = SnapToGround(position);

            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.velocity = Vector2.zero;
                body.position = position;
                body.simulated = true;
            }

            player.position = position;
        }

        /// <summary>
        /// 把落点贴到实际地面。具体实现收在 <see cref="GroundSnap"/>：
        /// 门口进房间走的是 SceneSpawnPoint，两条路共用同一套规则，免得各写一份、各自踩坑。
        /// </summary>
        private Vector2 SnapToGround(Vector2 anchor)
        {
            return GroundSnap.Snap(anchor, player);
        }

        private Inventory ResolveInventory()
        {
            if (playerInventory != null)
            {
                return playerInventory;
            }

            if (player == null)
            {
                return null;
            }

            playerInventory = player.GetComponentInChildren<Inventory>(true);
            return playerInventory;
        }

        private void RestoreFromCheckpoint(bool restoreInventory)
        {
            CheckpointData checkpoint = checkpoints.Current;
            if (checkpoint == null)
            {
                return;
            }

            checkpoint.RestoreQuest(quest);

            if (!restoreInventory)
            {
                return;
            }

            int restored = checkpoint.RestoreInventory(ResolveInventory());
            Log("检查点恢复：道具 " + restored + " 件、标记 " + checkpoint.Flags.Length + " 个。");
        }

        /// <summary>
        /// 重试/换区后重置场景内的临时状态：躲藏占用、抓捕锁定、失败复位。
        /// 用 Unity 消息而不是强类型引用，避免把成员1 的玩家脚本绑进流程模块。
        /// </summary>
        private void ResetSceneActors(bool isRetry)
        {
            foreach (HidingSpot spot in FindObjectsOfType<HidingSpot>(true))
            {
                spot.ForceRelease();
            }

            if (player != null)
            {
                Rigidbody2D body = player.GetComponent<Rigidbody2D>();
                if (body != null)
                {
                    body.velocity = Vector2.zero;
                }

                player.SendMessage("ResetAfterFailure", SendMessageOptions.DontRequireReceiver);
            }

            if (isRetry)
            {
                Log("重试：已释放躲藏占用并复位玩家临时状态。");
            }
        }

        private void TrackCheckpoints()
        {
            if (player == null || currentRegion == null || sceneCheckpoints.Count == 0)
            {
                return;
            }

            CheckpointPoint best = FindBestCheckpoint(out int order);
            if (best == null)
            {
                return;
            }

            CheckpointData current = checkpoints.Current;
            if (current != null &&
                string.Equals(current.SceneId, currentRegion.Id, System.StringComparison.Ordinal) &&
                string.Equals(current.SpawnId, best.SpawnId, System.StringComparison.Ordinal))
            {
                return;
            }

            checkpoints.Save(currentRegion.Id, best.SpawnId, ResolveInventory(), quest, order);
            Log("通过检查点 " + best.SpawnId + "（x=" + best.X.ToString("0.00") + "）");
        }

        private CheckpointPoint FindBestCheckpoint(out int orderOut)
        {
            orderOut = 0;
            CheckpointPoint best = null;

            if (player == null)
            {
                return null;
            }

            float x = player.position.x;
            foreach (CheckpointPoint point in sceneCheckpoints)
            {
                if (x + 0.05f >= point.X && (best == null || point.Order > best.Order))
                {
                    best = point;
                }
            }

            if (best != null)
            {
                orderOut = best.Order;
            }

            return best;
        }

        private CheckpointPoint FindCheckpoint(string spawnId)
        {
            if (string.IsNullOrEmpty(spawnId))
            {
                return null;
            }

            foreach (CheckpointPoint point in sceneCheckpoints)
            {
                if (string.Equals(point.SpawnId, spawnId, System.StringComparison.Ordinal))
                {
                    return point;
                }
            }

            return null;
        }

        private void CheckRegionExit()
        {
            if (currentRegion == null || player == null)
            {
                return;
            }

            if (!RegionCatalog.TryResolveExit(currentRegion.Id, player.position.x, quest,
                                               out RegionInfo next, out string reason))
            {
                if (!string.IsNullOrEmpty(reason) &&
                    !string.Equals(reason, lastBlockedExitReason, System.StringComparison.Ordinal))
                {
                    lastBlockedExitReason = reason;
                    Log("出口条件未满足：" + reason, true);
                }

                return;
            }

            lastBlockedExitReason = null;
            Log("离开 " + currentRegion.Id + " 区，前往 " + next.Id + " 区");
            StartTransition(next, next.EntrySpawnId, replaceCheckpoint: true);
        }

        private void ResetSession()
        {
            checkpoints.Clear();
            sceneCheckpoints.Clear();
            lastBlockedExitReason = null;

            // 新一局/回主菜单：上一局背包里跨场景带过来的道具不能带进下一局
            carriedItemIds.Clear();

            // 新一局/重试/回主菜单都不该再带着上次读档的坐标
            hasPendingPosition = false;

            if (quest != null && quest.Clear() > 0)
            {
                Log("新一局：清空任务标记。");
            }
        }

        private void Log(string message, bool warning = false)
        {
            if (!verboseLog && !warning)
            {
                return;
            }

            if (warning)
            {
                Debug.LogWarning("[D225.流程] " + message, this);
            }
            else
            {
                Debug.Log("[D225.流程] " + message, this);
            }
        }

        // ================================================================== 内部：数据结构

        private sealed class CheckpointPoint
        {
            public CheckpointPoint(string spawnId, float x, float y)
            {
                SpawnId = spawnId;
                X = x;
                Y = y;
            }

            public string SpawnId { get; }

            public float X { get; }

            public float Y { get; }

            public int Order { get; set; }
        }
    }
}
