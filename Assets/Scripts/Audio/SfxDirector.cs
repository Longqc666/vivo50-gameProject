using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using D225.Interact;
using D225.Quest;

namespace D225.Audio
{
    /// <summary>
    /// 音效导演：负责「什么时候响什么」，音效本身交给 <see cref="AudioManager"/>。
    ///
    /// 它只听别人的事件，不自作判断：
    /// · 背包 <see cref="Inventory.ItemAdded"/> → 拾取音
    /// · 背包 <see cref="Inventory.ClueAdded"/> → 线索音
    /// · 任务日志 <see cref="IQuestLog.FlagRaised"/> → 供电恢复、楼梯门解锁
    /// · 当前场景名 → 切换区域环境声（宿舍 / 走廊 / 门厅）
    ///
    /// 键名全部写在这里而不是散落到各处，改音频时只改音效表和这几个字符串。
    /// 由 <see cref="AudioBootstrap"/> 自动创建，不需要手动摆进场景。
    /// </summary>
    [AddComponentMenu("D225/音频/音效导演 (SfxDirector)")]
    [DisallowMultipleComponent]
    public sealed class SfxDirector : MonoBehaviour
    {
        [Header("数据源（留空则自动查找）")]
        [SerializeField] private Inventory inventory;

        [Header("一次性音效的键名（必须与音效表里一致）")]
        [SerializeField] private string pickupKey = "ui.pickup";
        [SerializeField] private string clueKey = "ui.clue";
        [SerializeField] private string powerKey = "world.power";
        [SerializeField] private string doorKey = "world.door";

        [Header("区域环境声（按场景名切换）")]
        [SerializeField] private string dormAmbience = "amb.dorm";
        [SerializeField] private string corridorAmbience = "amb.corridor";
        [SerializeField] private string hallAmbience = "amb.hall";

        /// <summary>切场景后多少秒内不响应任务标记（存档恢复灌进来的那批）。</summary>
        private const float RestoreGuardSeconds = 0.9f;

        private IQuestLog log;
        private Coroutine bindRoutine;

        /// <summary>
        /// 刚切完场景的一小段静默期：这段时间内收到的任务标记一律不配音。
        ///
        /// 存档恢复是「把携带的标记逐个 SetFlag 灌进新场景」，会触发 FlagRaised。
        /// 这些不是玩家当下做的事，配了音就是「人已经进屋了，门才响」——
        /// 因为恢复发生在加载后第 2~3 帧，晚于 <see cref="BindAfterRestore"/> 的绑定。
        /// 玩家在淡入的 0.5 秒内动不了、也做不成任何解锁动作，所以这段时间静音是安全的。
        /// </summary>
        private float restoreGuardUntil;

        private void OnEnable()
        {
            // 这个对象由 AudioBootstrap 建在 DontDestroyOnLoad 上，切场景不会重建，
            // 所以必须自己盯场景加载，否则会一直订阅着上个场景里已被销毁的背包和任务日志。
            SceneManager.sceneLoaded += HandleSceneLoaded;
            Bind();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            StopBindRoutine();
            Unbind();
        }

        /// <summary>
        /// 切场景后重新绑定。
        /// 背包和 QuestLogProvider 都是场景内对象，旧场景一卸载引用就失效；
        /// 不重绑的话，新场景里的拾取、接电、开门都会静音，
        /// 环境声也会一直停在上一个区域（原来只在 OnEnable 调了一次）。
        /// </summary>
        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // 恢复型标记会在加载后几帧才灌进来，晚于绑定；用一段静默期把它们挡掉
            restoreGuardUntil = Time.unscaledTime + RestoreGuardSeconds;

            Unbind();
            StopBindRoutine();
            bindRoutine = StartCoroutine(BindAfterRestore());
        }

        /// <summary>
        /// 场景加载后先等两帧再绑定。
        /// 流程层在加载完成后会紧接着 PlacePlayer → RestoreFromCheckpoint，
        /// 恢复档里的标记是逐个 SetFlag 写进去的，会触发 FlagRaised。
        /// 这时候要是已经订阅上了，接电、开门的音效就会在切场景时莫名响一遍。
        /// 晚两帧绑定让这些「恢复型」标记落在订阅之前，自然被跳过；
        /// 而真实交互不可能发生在这两帧里，不会漏播。
        /// </summary>
        private IEnumerator BindAfterRestore()
        {
            yield return null;
            yield return null;

            bindRoutine = null;
            Bind();
        }

        private void StopBindRoutine()
        {
            if (bindRoutine != null)
            {
                StopCoroutine(bindRoutine);
                bindRoutine = null;
            }
        }

        private void Bind()
        {
            if (inventory == null)
            {
                inventory = FindObjectOfType<Inventory>();
            }

            if (inventory != null)
            {
                inventory.ItemAdded += OnItemAdded;
                inventory.ClueAdded += OnClueAdded;
            }

            log = QuestLogLocator.Resolve();
            if (log != null)
            {
                log.FlagRaised += OnFlag;
            }

            ApplySceneAmbience();
        }

        private void Unbind()
        {
            // 订阅与取消必须成对，否则切场景后事件会打到已经销毁的对象上
            if (inventory != null)
            {
                inventory.ItemAdded -= OnItemAdded;
                inventory.ClueAdded -= OnClueAdded;
            }

            if (log != null)
            {
                log.FlagRaised -= OnFlag;
            }

            // 旧场景的组件已经销毁，引用必须丢掉，下次 Bind 才会重新找
            inventory = null;
            log = null;
        }

        private void OnItemAdded(ItemData item, int count)
        {
            AudioManager.Play(pickupKey);
        }

        private void OnClueAdded(ItemData clue)
        {
            AudioManager.Play(clueKey);
        }

        private void OnFlag(PuzzleFlag flag)
        {
            // 切场景后的恢复期：这些标记是从存档里灌回来的，不是玩家刚做的
            if (Time.unscaledTime < restoreGuardUntil)
            {
                return;
            }

            switch (flag)
            {
                case PuzzleFlag.PowerRestored:
                    AudioManager.Play(powerKey);
                    break;

                case PuzzleFlag.StairDoorUnlocked:
                    AudioManager.Play(doorKey);
                    break;
            }
        }

        /// <summary>进入区域时换环境声；同一个键不会重复淡入（AudioManager 内部会处理）。</summary>
        private void ApplySceneAmbience()
        {
            string scene = SceneManager.GetActiveScene().name;
            string key = dormAmbience;

            if (scene.Contains("Corridor"))
            {
                key = corridorAmbience;
            }
            else if (scene.Contains("Hall"))
            {
                key = hallAmbience;
            }

            AudioManager.SetAmbienceKey(key);
        }

        /// <summary>给成员2 的鬼怪 AI 用：进入追逐 = true，摆脱 = false（内部淡入淡出，不会叠加两条）。</summary>
        public static void SetChase(bool active)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetChase(active);
            }
        }
    }
}
