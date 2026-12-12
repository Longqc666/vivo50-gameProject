using System.Collections;
using System.Collections.Generic;
using D225.Interact;
using D225.Quest;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace D225.Core
{
    /// <summary>
    /// 构建后冒烟测试（T09 / T10 / T11 / T12 的回归用）：只在命令行带 <c>-d225-smoke</c> 时启动，
    /// 正常游玩、编辑器里都不会创建它。
    ///
    /// 用法：
    /// <code>
    /// D225.exe -d225-smoke -screen-width 960 -screen-height 540 -screen-fullscreen 0
    /// </code>
    ///
    /// 它会依次验证：主菜单 → 开始游戏进入 A 区 → 暂停/恢复 → 走到门口切 B 区 →
    /// B 区未开楼梯门时被拦 → 开门后切 C 区 → 撤离结算，最后写 <c>SMOKE PASS/FAIL</c> 并以退出码表明结果。
    /// 它是「能跑起来」的证据，不替代人工试玩与 PlayMode 用例。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FlowSmokeDriver : MonoBehaviour
    {
        public const string Switch = "-d225-smoke";

        private const float RegionTimeout = 25f;
        private const float WalkSpeed = 8f;

        private readonly List<string> failures = new List<string>();

        /// <summary>命令行里是否要求跑冒烟。</summary>
        public static bool Requested
        {
            get
            {
                string[] args = System.Environment.GetCommandLineArgs();
                foreach (string arg in args)
                {
                    if (string.Equals(arg, Switch, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        private void Start()
        {
            // B 区摆了活鬼怪后，脚本走位会被真抓捕打断（抓到时状态直接进 Failed），
            // 冒烟只验流程/状态机，因此期间冻结鬼怪；流程侧的抓捕结算仍由 NotifyPlayerCaught 覆盖。
            SceneManager.sceneLoaded += OnSceneLoadedForSmoke;
            FreezeEnemies();
            StartCoroutine(Run());
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoadedForSmoke;
        }

        private void OnSceneLoadedForSmoke(Scene scene, LoadSceneMode mode)
        {
            FreezeEnemies();
        }

        private void FreezeEnemies()
        {
            // EnemyAI / EnemyCatch 与各类遭遇战组件在 Assembly-CSharp（Scripts/Enemy），
            // D225.Core 不能直接引用，这里按类型名停用整只鬼怪，避免为冒烟给敌人模块加反向依赖。
            var frozenObjects = new HashSet<GameObject>();
            foreach (MonoBehaviour behaviour in FindObjectsOfType<MonoBehaviour>(true))
            {
                string typeName = behaviour.GetType().Name;
                if (typeName != "EnemyAI" &&
                    typeName != "EnemyCatch" &&
                    typeName != "EnemyPerception" &&
                    typeName != "CeilingAmbushEncounter" &&
                    typeName != "WallCrawlerEncounter")
                {
                    continue;
                }

                if (frozenObjects.Add(behaviour.gameObject))
                {
                    behaviour.gameObject.SetActive(false);
                }
            }

            if (frozenObjects.Count > 0)
            {
                Log("冒烟期间冻结鬼怪对象 " + frozenObjects.Count + " 个（真实抓捕见人工试玩）");
            }
        }

        private IEnumerator Run()
        {
            Log("冒烟开始");

            yield return WaitUntil(() => GameManager.Instance != null, 15f, "GameManager 出现");
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                yield break;
            }

            yield return new WaitForSecondsRealtime(0.6f);

            Check(manager.State == GameStateId.MainMenu, "启动后应在主菜单，实际 " + manager.State);

            // 冒烟要可重复：先清掉上次留下的本地存档，保证从 A 区入口开始
            manager.ClearSave();

            // ---- 开始游戏 → A 区（走真实按钮路径，而不是绕过界面直接 BeginGame）
            Check(FlowStartRequest.TryInvoke(), "主菜单「开始」按钮应已绑定流程（FlowStartRequest 未注册）");
            yield return WaitRegion("A", "进入 A 区");
            Check(manager.State == GameStateId.Explore, "A 区应为 Explore，实际 " + manager.State);
            Check(manager.CurrentCheckpoint != null, "进入 A 区应写入检查点");
            yield return CaptureScreenshot("smoke-a.png");

            // ---- 暂停 / 恢复（T10）
            Check(manager.RequestPause(true), "探索中应能暂停");
            Check(Mathf.Approximately(Time.timeScale, 0f), "暂停时 timeScale 应为 0");
            Check(!manager.NotifyPlayerCaught("冒烟-暂停"), "暂停时不应结算抓捕");
            Check(manager.State == GameStateId.Paused, "暂停状态应保持");
            Check(manager.RequestPause(false), "暂停后应能恢复");
            Check(Mathf.Approximately(Time.timeScale, 1f), "恢复后 timeScale 应为 1");

            // ---- A 区：没拿手电推不开宿舍门，拿到手电后走到门口 → B 区
            // 出口在左侧（ExitLeft），门线是 DormDoorX，要走到 ≤ 门线才判定离开
            yield return WalkToX(RegionCatalog.DormDoorX - 0.3f, "走向宿舍门（还没拿手电）", allowStuck: true);
            yield return new WaitForSecondsRealtime(0.8f);
            Check(manager.CurrentRegion != null && manager.CurrentRegion.Id == "A",
                  "没拿手电不应离开 A 区，实际在 " + (manager.CurrentRegion?.Id ?? "null"));

            manager.Quest.SetFlag(PuzzleFlag.FlashlightAcquired); // 模拟玩家已拾取手电
            yield return WaitRegion("B", "进入 B 区");
            Check(manager.State == GameStateId.Explore, "B 区应为 Explore");
            Check(PlayerPrefs.HasKey(GameManager.SaveKey), "进入 B 区后检查点应已写入 PlayerPrefs");
            yield return CaptureScreenshot("smoke-b2.png");

            // ---- B 区已没有坐标出口：走到走廊尽头也不会自动切区
            yield return WalkToX(43.5f, "走向下楼梯门口", allowStuck: true);
            yield return new WaitForSecondsRealtime(1.2f);
            Check(manager.CurrentRegion != null && manager.CurrentRegion.Id == "B",
                  "B 区不应再有坐标出口，实际在 " + (manager.CurrentRegion?.Id ?? "null"));

            // ---- 抓捕 → 失败 → 从检查点重试（T09）
            manager.Quest.SetFlag(PuzzleFlag.FuseAcquired); // 造一条「永久进度」，重试后必须还在
            Check(manager.NotifyPlayerCaught("冒烟-抓捕"), "探索中应能结算抓捕");
            yield return WaitUntil(() => manager.State == GameStateId.Failed, 5f, "进入失败态");
            Check(manager.State == GameStateId.Failed, "应进入 Failed，实际 " + manager.State);
            Check(Mathf.Approximately(Time.timeScale, 0f), "失败时 timeScale 应为 0");
            Check(!manager.RequestPause(true), "失败态不应还能暂停");

            Check(manager.RetryFromCheckpoint(), "失败后应能重试");
            yield return WaitUntil(
                () => manager.State == GameStateId.Explore &&
                      manager.CurrentRegion != null &&
                      manager.CurrentRegion.Id == "B",
                RegionTimeout,
                "重试后回到 B 区探索");
            yield return new WaitForSecondsRealtime(0.8f);
            Check(manager.State == GameStateId.Explore, "重试后应回到 Explore，实际 " + manager.State);
            Check(manager.CurrentCheckpoint != null &&
                  string.Equals(manager.CurrentCheckpoint.SceneId, "B", System.StringComparison.Ordinal),
                  "重试后检查点应仍在 B 区");
            Check(manager.Quest.HasFlag(PuzzleFlag.FuseAcquired), "重试后永久进度（FuseAcquired）应保留");

            // ---- 下楼梯门 → 一楼大厅（C 区）
            IInteractable downHall = FindInteractable("Door_DownHall");
            Check(downHall != null, "B 区应有一扇通往一楼大厅的下楼梯门 Door_DownHall");
            if (downHall != null)
            {
                GameObject playerObject = GameObject.FindWithTag("Player");
                InteractionResult open = downHall.Interact(InteractionContext.For(playerObject));
                Check(open.Succeeded, "下楼梯门应能打开：" + open.Message);
            }
            yield return WaitRegion("C", "进入 C 区");

            // ---- 结算（T11）：真的走进出口安全区，而不是直接写标记
            yield return CaptureScreenshot("smoke-b.png");

            EvacuationZone zone = FindObjectOfType<EvacuationZone>(true);
            Check(zone != null, "C 区应有出口安全区（EvacuationZone）");

            if (zone != null)
            {
                string feedback = null;
                zone.Feedback += message => feedback = message;
                float zoneX = zone.transform.position.x;

                // 没恢复配电：走进去应只给提示，不结算
                yield return WalkToX(zoneX, "走向出口安全区（还没恢复配电）", allowStuck: true);
                yield return new WaitForSecondsRealtime(1f);
                Check(!zone.HasEvacuated, "大门没电时不应写入 EvacuationComplete");
                Check(manager.State == GameStateId.Explore,
                      "大门没电时不应结算，实际 " + manager.State);
                Check(!string.IsNullOrEmpty(feedback), "大门没电时应有提示文本");

                // 恢复配电 → 大门自动解锁；先离开触发区再进入，才会再次 OnTriggerEnter2D
                manager.Quest.SetFlag(PuzzleFlag.PowerRestored);
                yield return WalkToX(zoneX - 1.6f, "退出触发区", allowStuck: true);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return WalkToX(zoneX, "再走进出口安全区（配电已恢复）", allowStuck: true);
                yield return WaitUntil(() => zone.HasEvacuated || manager.State == GameStateId.Ending,
                                      8f, "出口安全区结算");
                Check(zone.HasEvacuated, "配电恢复后走进安全区应写入 EvacuationComplete");
            }

            yield return WaitUntil(() => manager.State == GameStateId.Ending, 10f,
                                  "进入结算状态");
            Check(manager.State == GameStateId.Ending, "撤离完成后应为 Ending，实际 " + manager.State);
            Check(manager.Quest.HasFlag(PuzzleFlag.EvacuationComplete), "应有 EvacuationComplete 标记");
            Check(!PlayerPrefs.HasKey(GameManager.SaveKey), "通关后应清除本地存档");
            yield return CaptureScreenshot("smoke-ending.png");

            // ---- 返回主菜单
            Check(manager.ReturnToMainMenu(), "结算后应能返回主菜单");
            yield return WaitRegion(RegionCatalog.BootSceneName, "回到主菜单场景");
            yield return new WaitForSecondsRealtime(0.8f);
            Check(manager.State == GameStateId.MainMenu, "回到主菜单后状态应为 MainMenu");

            // ---- 存档续玩：写一份 C 区存档 → 再点「开始」→ 应从 C 区那个出生点继续
            var seeded = new SaveFile { sceneId = "C", spawnId = "CP_C_Hall", savedAt = "smoke" };
            PlayerPrefs.SetString(GameManager.SaveKey, seeded.ToJson());
            PlayerPrefs.Save();

            Check(FlowStartRequest.TryInvoke(), "主菜单「开始」按钮第二次应仍可用");
            yield return WaitRegion("C", "从存档继续进入 C 区");
            Check(manager.CurrentRegion != null && manager.CurrentRegion.Id == "C",
                  "有存档时应从存档区域继续，实际 " + (manager.CurrentRegion?.Id ?? "null"));
            Check(manager.CurrentCheckpoint != null &&
                  string.Equals(manager.CurrentCheckpoint.SpawnId, "CP_C_Hall", System.StringComparison.Ordinal),
                  "续玩检查点应为存档里的出生点");
            manager.ClearSave();

            // ---- 结果
            if (failures.Count == 0)
            {
                Debug.Log("SMOKE PASS：主菜单→A→暂停→B→门禁拦截→C→结算→主菜单 全链路通过");
                Application.Quit(0);
            }
            else
            {
                Debug.LogError("SMOKE FAIL（" + failures.Count + " 项）：\n · " + string.Join("\n · ", failures));
                Application.Quit(1);
            }
        }

        // ------------------------------------------------------------------ 步骤工具

        private IEnumerator WaitUntil(System.Func<bool> predicate, float timeout, string what)
        {
            float elapsed = 0f;
            while (elapsed < timeout)
            {
                if (predicate())
                {
                    yield break;
                }

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Check(false, "等待超时：" + what);
        }

        private IEnumerator WaitRegion(string sceneOrRegion, string what)
        {
            yield return WaitUntil(
                () =>
                {
                    string active = SceneManager.GetActiveScene().name;
                    RegionInfo region = RegionCatalog.GetBySceneName(active);
                    if (region != null && string.Equals(region.Id, sceneOrRegion, System.StringComparison.Ordinal))
                    {
                        return true;
                    }

                    return string.Equals(active, sceneOrRegion, System.StringComparison.Ordinal);
                },
                RegionTimeout,
                what);

            // 等切区协程收尾（淡入、恢复）
            yield return new WaitForSecondsRealtime(0.8f);
        }

        /// <summary>
        /// 把角色逐步挪到目标 X（可左可右）。关卡里有墙，角色可能到不了精确坐标
        /// （例如楼梯门在 x≈28.1、右墙内表面 28.8），因此 <paramref name="allowStuck"/> 为真时
        /// 「被墙挡住」只记一条说明，不算失败——真正的断言是「区域/触发器有没有反应」。
        /// </summary>
        private IEnumerator WalkToX(float targetX, string what, bool allowStuck = false)
        {
            string startScene = SceneManager.GetActiveScene().name;
            float elapsed = 0f;
            float lastX = float.NaN;
            float stillTime = 0f;

            while (elapsed < RegionTimeout)
            {
                // 走位过程中如果已经切到别的区域，立刻交还给下一步（避免在新场景里继续往右跑）
                if (!string.Equals(SceneManager.GetActiveScene().name, startScene, System.StringComparison.Ordinal))
                {
                    yield break;
                }

                GameObject player = GameObject.FindWithTag("Player");
                if (player == null)
                {
                    yield return null;
                    continue;
                }

                float x = player.transform.position.x;
                if (Mathf.Abs(x - targetX) <= 0.06f)
                {
                    yield break;
                }

                // 撞墙/被卡住：位置基本不动，提前结束（否则要白白等满超时）
                stillTime = Mathf.Abs(x - lastX) < 0.002f ? stillTime + Time.unscaledDeltaTime : 0f;
                lastX = x;
                if (stillTime > 1.2f)
                {
                    break;
                }

                float step = WalkSpeed * Time.unscaledDeltaTime;
                x = Mathf.MoveTowards(x, targetX, step);
                SetPosition(player, new Vector2(x, player.transform.position.y));

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (allowStuck)
            {
                Log("（" + what + "：角色被墙体挡住，未到精确坐标，属正常）");
            }
            else
            {
                Check(false, "走位超时：" + what);
            }
        }

        /// <summary>存一张运行截图到 persistentDataPath，供人工核对 HUD/界面。</summary>
        private IEnumerator CaptureScreenshot(string fileName)
        {
            string path = System.IO.Path.Combine(Application.persistentDataPath, fileName);
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            yield return null;
            Log("截图：" + path);
        }

        private static IInteractable FindInteractable(string objectName)
        {
            MonoBehaviour[] behaviours = FindObjectsOfType<MonoBehaviour>(true);
            foreach (MonoBehaviour behaviour in behaviours)
            {
                if (behaviour == null || !string.Equals(behaviour.name, objectName, System.StringComparison.Ordinal))
                {
                    continue;
                }

                if (behaviour is IInteractable interactable)
                {
                    return interactable;
                }
            }

            return null;
        }

        private static void SetPosition(GameObject player, Vector2 position)
        {
            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.velocity = Vector2.zero;
                body.position = position;
                body.simulated = true;
            }

            player.transform.position = new Vector3(position.x, position.y, player.transform.position.z);
        }

        private void Check(bool condition, string message)
        {
            if (condition)
            {
                Log("✓ " + message);
                return;
            }

            failures.Add(message);
            Debug.LogError("[D225.冒烟] ✗ " + message);
        }

        private static void Log(string message)
        {
            Debug.Log("[D225.冒烟] " + message);
        }
    }
}
