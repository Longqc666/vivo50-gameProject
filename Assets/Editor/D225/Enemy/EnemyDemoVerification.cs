using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using D225.Core;
using D225.Characters;
using D225.Interact;
using D225.Quest;
using D225.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class EnemyDemoVerification
{
    private const string PendingKey = "D225.EnemyVerification.Pending";
    private const string FlowTestKey = "D225.EnemyVerification.FlowTest";
    private const string LogPath = "Logs/D225EnemyVerification.txt";
    private static readonly List<string> Results = new List<string>();
    private static IEnumerator<Func<bool>> steps;
    private static Func<bool> ready;
    private static double deadline;
    private static string waitingFor;
    private static bool verifyingFlow;

    static EnemyDemoVerification()
    {
        if (SessionState.GetBool(PendingKey, false)) Hook();
    }

    [MenuItem("D225/鬼怪/2. 验证测试场景")]
    public static void RunMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        StartChecks();
    }

    public static void RunBatch() => StartChecks();

    private static void StartChecks()
    {
        SessionState.SetBool(FlowTestKey, false);
        EnemyDemoSetup.OpenOrCreate();
        Results.Clear();
        if (Application.isBatchMode)
        {
            VerifyLevelBindings();
            EnemyDemoSetup.OpenOrCreate();
            Directory.CreateDirectory("Logs");
            File.WriteAllLines(LogPath, Results);
        }
        SessionState.SetBool(PendingKey, true);
        Hook();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("D225/鬼怪/5. 验证抓捕与检查点")]
    public static void RunFlowMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        RunFlowBatch();
    }

    public static void RunFlowBatch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_B_Corridor.unity");
        SessionState.SetBool(FlowTestKey, true);
        SessionState.SetBool(PendingKey, true);
        Hook();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("D225/鬼怪/4. 验证正式场景接线")]
    public static void VerifyOfficialScenes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
        Results.Clear();
        try
        {
            VerifyLevelBindings();
        }
        catch (Exception error)
        {
            Results.Add("FAIL  " + error.Message);
            Debug.LogException(error);
        }
        finally
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/D225EnemyOfficialBindings.txt", Results);
            EditorSceneManager.RestoreSceneManagerSetup(previous);
        }
    }

    private static void VerifyLevelBindings()
    {
        VerifyLevelLayout("Scene_A_Dorm", 0, 0.375f);
        VerifyLevelLayout("Scene_B_Corridor", 2, 3.2f, 21.4f);
        VerifyLevelLayout("Scene_C_Hall", 2, 7.25f);
        VerifyLevelLayout("Scene_Room_222", 1);
        VerifyLevelLayout("Scene_Room_224", 0);
        VerifyLevelLayout("Scene_Room_226", 1);
        VerifyLevelLayout("Scene_Room_227", 1);
        VerifyLevelLayout("Scene_Floor3_Corridor", 1);
        VerifyLevelLayout("Scene_Floor3_Power", 1, 7.6f);
        VerifyLevelLayout("Scene_Room_Utility", 1, 2.0f);
    }

    private static void VerifyLevelLayout(string sceneName, int expectedEnemies, params float[] expectedLockers)
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + sceneName + ".unity");
        var roots = scene.GetRootGameObjects();
        var layouts = roots.SelectMany(root => root.GetComponentsInChildren<EnemySceneLayout>(true)).ToArray();
        Check(EnemySceneLayout.ExpectedCount(sceneName) == expectedEnemies, sceneName + $" expects {expectedEnemies} encounter actors");
        // 出生房不再生成鬼怪（只有宿舍笑鬼这类互动物），但「Enemy Encounters」布局对象本身仍要保留。
        int expectedLayouts = expectedEnemies > 0 || sceneName == "Scene_A_Dorm" ? 1 : 0;
        Check(layouts.Length == expectedLayouts
            && layouts.All(layout => layout.HasEnemyPrefab), sceneName + " has the expected encounter layout and prefab");
        Check(!roots.Any(root => root.GetComponentInChildren<EnemyAI>(true) != null),
            sceneName + " has no legacy ghost competing with encounter placement");
        Check(roots.SelectMany(root => root.GetComponentsInChildren<PlayerHiding>())
            .Count(player => player.CompareTag("Player")) == 1, sceneName + " has one bound player candidate");
        var lockers = roots.SelectMany(root => root.GetComponentsInChildren<HidingSpot>(true))
            .Select(spot => spot.transform.position.x).OrderBy(x => x).ToArray();
        Check(lockers.Length == expectedLockers.Length && lockers.Zip(expectedLockers, Mathf.Approximately).All(match => match),
            sceneName + " has the planned locker positions");
        switch (sceneName)
        {
            case "Scene_C_Hall":
                VerifyAnchor(roots, "CP_C_Hall", new Vector2(21.6f, -1.04f));
                break;
            case "Scene_Room_227":
                VerifyAnchor(roots, "Encounter_CrawlerCrack", new Vector2(4.8f, -2.24f));
                break;
            case "Scene_Floor3_Power":
                VerifyAnchor(roots, "Encounter_AmbusherCeiling", new Vector2(1.4f, 2.4f));
                VerifyAnchor(roots, "Encounter_AmbusherLanding", new Vector2(1.4f, -2.24f));
                break;
        }
    }

    private static void VerifyAnchor(GameObject[] roots, string name, Vector2 position)
    {
        Transform point = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .SingleOrDefault(candidate => candidate.name == name);
        Check(point != null && Vector2.Distance(point.position, position) < 0.01f, name + " is at its planned position");
    }

    private static void Hook()
    {
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    private static void OnPlayMode(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        if (!SessionState.GetBool(PendingKey, false)) return;
        Results.Clear();
        verifyingFlow = SessionState.GetBool(FlowTestKey, false);
        if (!verifyingFlow && Application.isBatchMode && File.Exists(LogPath)) Results.AddRange(File.ReadAllLines(LogPath));
        SessionState.SetBool(PendingKey, false);
        SessionState.SetBool(FlowTestKey, false);
        Application.runInBackground = true;
        steps = (verifyingFlow ? CheckFlow() : CheckPlay()).GetEnumerator();
        ready = null;
        EditorApplication.update += Advance;
    }

    private static void Advance()
    {
        try
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Play Mode stopped before verification finished.");
            if (ready != null && !ready())
            {
                if (EditorApplication.timeSinceStartup >= deadline) throw new TimeoutException(waitingFor);
                return;
            }
            if (steps.MoveNext()) ready = steps.Current;
            else Finish(null);
        }
        catch (Exception error)
        {
            Finish(error);
        }
    }

    private static IEnumerable<Func<bool>> CheckFlow()
    {
        GameObject menu = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/D225_FlowMenu.prefab");
        Check(menu != null, "T09 production flow menu prefab exists");
        // 直接进入 B 区并让真实 GameManager 接管，使用正式失败界面和重载检查点。
        GameManager manager = new GameObject("Enemy flow verification").AddComponent<GameManager>();
        var managerSetup = new SerializedObject(manager);
        managerSetup.FindProperty("flowMenuPrefab").objectReferenceValue = menu;
        managerSetup.FindProperty("persistCheckpoint").boolValue = false;
        managerSetup.ApplyModifiedPropertiesWithoutUndo();
        yield return WaitFor(() => manager.State == GameStateId.Explore && !manager.IsBusy, 5, "official corridor enters Explore");
        Check(manager.CurrentRegion != null && manager.CurrentRegion.Id == "B", "T09 GameManager adopts B region");

        EnemyAI[] corridorGhosts = UnityEngine.Object.FindObjectsOfType<EnemyAI>();
        Check(corridorGhosts.Length == 2, "B spawns both corridor ghosts");
        EnemyAI ghost = corridorGhosts.Single(enemy => enemy.name == "Enemy_CorridorFront");
        EnemyAI rear = corridorGhosts.Single(enemy => enemy.name == EnemySceneLayout.LeaderGhostName);
        VerifyPatrolRoute(ghost, 3.1f, 13.05f);
        VerifyPatrolRoute(rear, 14.85f, 26.1f);
        PlayerHiding player = UnityEngine.Object.FindObjectOfType<PlayerHiding>();
        Check(ghost != null && player != null, "T09 real B ghost and player exist");
        var frontBody = ghost.GetComponent<Rigidbody2D>();
        var rearBody = rear.GetComponent<Rigidbody2D>();
        yield return WaitFor(() => frontBody.velocity.x >= 2.9f && rearBody.velocity.x >= 4.1f,
            2, "both B ghosts move at their faster patrol speeds");
        ghost.ResetToSpawn();
        Warp(ghost.transform, new Vector2(4.65f, -1.04f));
        Warp(player.transform, new Vector2(8.25f, -1.04f));
        yield return WaitFor(() => ghost.State == EnemyAI.EnemyState.Chase, 4, "B front ghost sees the player and starts chasing");
        Check(!Physics2D.GetIgnoreCollision(ghost.GetComponent<Collider2D>(), player.GetComponent<Collider2D>()),
            "B front ghost keeps physical contact with the player");

        Warp(player.transform, new Vector2(9.35f, -1.04f));
        float curtainCheckAt = Time.time + 0.15f;
        yield return WaitFor(() => Time.time >= curtainCheckAt, 2, "move beyond the curtain");
        Check(ghost.State == EnemyAI.EnemyState.Chase && frontBody.velocity.x >= 4.9f && !player.IsCatchLocked,
            "B front ghost keeps its faster chase speed through the curtain");

        var frontLocker = UnityEngine.Object.FindObjectsOfType<HidingSpot>()
            .Single(spot => Mathf.Approximately(spot.transform.position.x, 3.2f));
        var frontInteraction = InteractionContext.For(player.gameObject);
        Warp(player.transform, new Vector2(frontLocker.transform.position.x, -1.04f));
        Check(frontLocker.Interact(frontInteraction).Succeeded && player.IsHidden, "B player can hide from the front ghost");
        yield return WaitFor(() => ghost.State == EnemyAI.EnemyState.Investigate, 2,
            "hiding breaks the front ghost's pursuit");
        Check(frontLocker.Interact(frontInteraction).Succeeded && !player.IsHidden, "B player can leave the front locker");

        Check(!Physics2D.GetIgnoreCollision(rear.GetComponent<Collider2D>(), player.GetComponent<Collider2D>()),
            "the corridor leader keeps dangerous close contact during patrol");
        Warp(player.transform, new Vector2(2.6f, -1.04f));

        EnemyCatch catcher = ghost.GetComponent<EnemyCatch>();
        int caughtCount = 0;
        catcher.PlayerCaught += _ => caughtCount++;
        manager.Quest.SetFlag(PuzzleFlag.FuseAcquired);
        Check(manager.RequestPause(true), "T10 real flow can pause");
        ghost.ResetToSpawn();
        Warp(player.transform, new Vector2(4.9f, -1.04f));
        Vector2 frozenPosition = ghost.transform.position;
        double pauseUntil = EditorApplication.timeSinceStartup + 0.35;
        yield return WaitFor(() => EditorApplication.timeSinceStartup >= pauseUntil, 2, "observe paused corridor");
        Check(!ghost.CanAct && !catcher.HasCaught && !player.IsCatchLocked
            && Vector2.Distance(ghost.transform.position, frozenPosition) < 0.01f, "T10 pause freezes real ghost and prevents capture");
        Check(manager.RequestPause(false), "T10 real flow can resume");

        yield return WaitFor(() => manager.State == GameStateId.Failed, 6, "front ghost contact enters Failed");
        Check(ghost.State == EnemyAI.EnemyState.Patrol && catcher.HasCaught && player.IsCatchLocked
            && caughtCount == 1 && Mathf.Approximately(Time.timeScale, 0f),
            "T09 contact from behind during patrol catches once, locks the player and freezes the game");
        UiRouter router = UnityEngine.Object.FindObjectOfType<UiRouter>(true);
        Check(router != null, "T09 official UiRouter is present");
        var overlay = new SerializedObject(router).FindProperty("failOverlay").objectReferenceValue as GameObject;
        Check(overlay != null && overlay.activeInHierarchy, "T09 failure interface is visible");
        Check(manager.CurrentCheckpoint != null && manager.CurrentCheckpoint.SceneId == "B", "T09 checkpoint recorded in B");
        string spawnId = manager.CurrentCheckpoint.SpawnId;
        int oldGhostId = ghost.GetInstanceID();
        router.RequestRetry();
        yield return WaitFor(() => manager.State == GameStateId.Explore && !manager.IsBusy
            && manager.CurrentRegion != null && manager.CurrentRegion.Id == "B", 20, "official retry completes scene reload");
        corridorGhosts = UnityEngine.Object.FindObjectsOfType<EnemyAI>();
        Check(corridorGhosts.Length == 2 && corridorGhosts.All(enemy => !enemy.GetComponent<EnemyCatch>().HasCaught),
            "B retry restores both ghosts and clears their capture state");
        ghost = corridorGhosts.Single(enemy => enemy.name == "Enemy_CorridorFront");
        player = UnityEngine.Object.FindObjectOfType<PlayerHiding>();
        GameObject spawn = GameObject.Find(spawnId);
        Check(ghost != null && ghost.GetInstanceID() != oldGhostId && !ghost.GetComponent<EnemyCatch>().HasCaught
            && player != null && !player.IsCatchLocked && !player.IsHidden, "T09 retry creates reset ghost and player");
        Check(spawn != null && Mathf.Abs(spawn.transform.position.x - player.transform.position.x) < 0.5f,
            "T09 player returns to recorded checkpoint");
        Check(manager.Quest.HasFlag(PuzzleFlag.FuseAcquired) && Mathf.Approximately(Time.timeScale, 1f),
            "T09 retry preserves quest flag and restores game time");

        var room227Door = GameObject.Find("Door_227").GetComponent<SceneDoor>();
        Warp(player.transform, new Vector2(room227Door.transform.position.x, -1.04f));
        Check(room227Door.Interact(InteractionContext.For(player.gameObject)).Succeeded,
            "B player can leave the corridor through the real 227 door");
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "Scene_Room_227" && !SceneTransitioner.IsBusy,
            10, "enter room 227");
        var crawler = UnityEngine.Object.FindObjectOfType<WallCrawlerEncounter>();
        Check(crawler != null && Mathf.Approximately(crawler.transform.position.x, 4.8f),
            "227 spawns the wall crawler in the middle of the room");
        player = UnityEngine.Object.FindObjectOfType<PlayerHiding>();
        var roomExit = UnityEngine.Object.FindObjectOfType<SceneDoor>();
        Check(roomExit.Interact(InteractionContext.For(player.gameObject)).Succeeded, "227 retains its exit");
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "Scene_B_Corridor" && !SceneTransitioner.IsBusy,
            10, "return from 227 to B");
        player = UnityEngine.Object.FindObjectOfType<PlayerHiding>();
        var leaderDoor = GameObject.Find("Door_228").GetComponent<SceneDoor>();
        Warp(player.transform, new Vector2(leaderDoor.transform.position.x, -1.04f));
        Check(leaderDoor.Interact(InteractionContext.For(player.gameObject)).Succeeded, "B connects to the leader's room");
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "Scene_Room_Utility" && !SceneTransitioner.IsBusy,
            10, "enter the leader's room");
        var intruder = UnityEngine.Object.FindObjectOfType<EnemyAI>(true);
        Check(intruder != null && intruder.name == EnemySceneLayout.LeaderGhostName && !intruder.gameObject.activeSelf,
            "the leader remains outside before the lockbox is opened");
        player = UnityEngine.Object.FindObjectOfType<PlayerHiding>();
        var lockbox = UnityEngine.Object.FindObjectOfType<LockboxPuzzle>();
        var leaderExit = UnityEngine.Object.FindObjectOfType<SceneDoor>();
        Warp(player.transform, new Vector2(lockbox.transform.position.x, -1.04f));
        var leaderInteraction = InteractionContext.For(player.gameObject);
        manager.Quest.SetFlag(PuzzleFlag.Note2026Read);
        Check(!lockbox.TryUnlock("0000", leaderInteraction).Succeeded
            && leaderExit.EvaluateState(leaderInteraction) == InteractionState.Usable,
            "a wrong code leaves the door and leader encounter alone");
        Check(lockbox.TryUnlock(lockbox.Code, leaderInteraction).Succeeded
            && !leaderExit.Interact(leaderInteraction).Succeeded,
            "solving the lockbox blocks an immediate exit through the right door");
        var locker = UnityEngine.Object.FindObjectOfType<HidingSpot>();
        Warp(player.transform, new Vector2(locker.transform.position.x, -1.04f));
        Check(locker.transform.position.x < lockbox.transform.position.x
            && locker.Interact(leaderInteraction).Succeeded && player.IsHidden,
            "the player can hide in the locker left of the lockbox");
        yield return WaitFor(() => intruder.gameObject.activeInHierarchy, 5, "the leader enters through the right door");
        yield return WaitFor(() => !intruder.gameObject.activeSelf, 10, "the leader searches and leaves");
        Check(leaderExit.EvaluateState(leaderInteraction) == InteractionState.Usable
            && manager.Quest.HasFlag(PuzzleFlag.StairKeyAcquired) && !player.IsCatchLocked,
            "successful hiding reopens the door and retains the key");
        Check(manager.Quest.SetFlag(PuzzleFlag.PowerRestored), "the flow fixture advances past restored power");

        D225.Level.D225SceneRouter.SnapshotQuestProgress(manager.Quest);
        SceneManager.LoadScene("Scene_Room_226");
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "Scene_Room_226", 10, "enter the hearing-only room");
        EnemyAI listener = UnityEngine.Object.FindObjectOfType<EnemyAI>();
        player = UnityEngine.Object.FindObjectOfType<PlayerHiding>();
        Vector2 entrance = new Vector2(1.4f, -2.23f);
        Warp(player.transform, entrance);
        float deskX = GameObject.Find("Clue_Bulletin").transform.position.x;
        float homeX = GameObject.Find("Encounter_HearingBeastHome").transform.position.x;
        yield return WaitFor(() => Mathf.Abs(listener.transform.position.x - deskX) < 0.15f,
            6, "226 patrol reaches the desk clue");
        yield return WaitFor(() => Mathf.Abs(listener.transform.position.x - homeX) < 0.15f,
            6, "226 patrol turns and returns to its home point");
        Check(listener.State == EnemyAI.EnemyState.Patrol && !player.IsCatchLocked,
            "226 patrols past the clue while a silent player remains undetected");
        const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        var controller = player.GetComponent<PlayerController>();
        var body = player.GetComponent<Rigidbody2D>();
        var running = typeof(PlayerController).GetField("isRunning", privateInstance);
        var noise = player.GetComponent<PlayerNoise>();
        var emitNoise = typeof(PlayerNoise).GetMethod("Update", privateInstance);
        Vector2 walkingOrigin = new Vector2(homeX - 2.8f, -2.23f);
        Warp(player.transform, walkingOrigin);
        running.SetValue(controller, false);
        body.velocity = Vector2.right;
        emitNoise.Invoke(noise, null);
        Check(listener.IsListeningWarning && !player.IsCatchLocked, "226 raises its ears before acting on a footstep");
        yield return WaitFor(() => listener.State == EnemyAI.EnemyState.Investigate, 3, "226 ends its listening warning");
        Check(listener.State == EnemyAI.EnemyState.Investigate
            && Vector2.Distance(listener.InvestigationPoint, walkingOrigin) < 0.1f,
            "226 hears walking outside the old two-unit range");

        listener.ResetToSpawn();
        Warp(player.transform, entrance);
        controller.enabled = false; // Keep the test's input and velocity stable across physics ticks.
        running.SetValue(controller, true);
        body.velocity = Vector2.left;
        yield return WaitFor(() => listener.State == EnemyAI.EnemyState.Chase,
            2, "226 immediately hears a sprint at the room entrance");
        Rigidbody2D listenerBody = listener.GetComponent<Rigidbody2D>();
        float initialSpeed = Mathf.Abs(listenerBody.velocity.x);
        yield return WaitFor(() => Mathf.Abs(listenerBody.velocity.x) > initialSpeed + 0.4f,
            2, "226 accelerates while the player keeps running");
        running.SetValue(controller, false);
        float keepChasingUntil = Time.time + 0.20f;
        yield return WaitFor(() => Time.time >= keepChasingUntil, 2, "release Shift while still moving");
        Check(listener.State == EnemyAI.EnemyState.Chase && !player.IsCatchLocked,
            "226 keeps chasing while the player is still walking");
        body.velocity = Vector2.zero;
        yield return WaitFor(() => listener.State == EnemyAI.EnemyState.Return ||
            listener.State == EnemyAI.EnemyState.Patrol, 2, "226 resumes its route after the player stops");
        Check(!player.IsCatchLocked && Mathf.Abs(listenerBody.velocity.x) <= 1.91f,
            "226 returns to patrol speed after losing the player's footsteps");

        string roomRetrySpawn = manager.CurrentCheckpoint.SpawnId;
        Warp(player.transform, listener.transform.position);
        running.SetValue(controller, true);
        body.velocity = Vector2.right;
        yield return WaitFor(() => manager.State == GameStateId.Failed, 5, "real hearing ghost contact fails the side-room encounter");
        GameObject roomFailPanel = UnityEngine.Object.FindObjectsOfType<UiRouter>()
            .Where(ui => ui.gameObject.scene == SceneManager.GetActiveScene())
            .Select(ui => new SerializedObject(ui).FindProperty("failOverlay").objectReferenceValue as GameObject)
            .FirstOrDefault(panel => panel != null && panel.activeInHierarchy);
        Check(roomFailPanel != null, "side-room capture has a visible retry panel");
        Check(manager.CurrentCheckpoint.SpawnId == roomRetrySpawn, "side-room capture keeps the regional checkpoint");
        UnityEngine.UI.Button roomRetry = roomFailPanel.GetComponentsInChildren<UnityEngine.UI.Button>()
            .SingleOrDefault(button => button.name == "Continuebtn");
        Check(roomRetry != null && roomRetry.IsInteractable(), "side-room retry button is interactable");
        roomRetry.onClick.Invoke();
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "Scene_B_Corridor"
            && manager.State == GameStateId.Explore && !manager.IsBusy, 20, "side-room retry returns to B");
        Check(manager.Quest.HasFlag(PuzzleFlag.PowerRestored), "side-room retry preserves restored power");

        var stairDoor = GameObject.Find("Puzzle_StairDoor");
        Check(stairDoor != null, "B stair door exists");
        manager.Quest.SetFlag(PuzzleFlag.StairDoorUnlocked);
        player = UnityEngine.Object.FindObjectOfType<PlayerHiding>();
        Warp(player.transform, new Vector2(27.95f, -1.04f));
        yield return WaitFor(() => manager.CurrentRegion?.Id == "C"
            && manager.State == GameStateId.Explore && !manager.IsBusy, 20, "enter C through the real region transition");
        var hallGhost = UnityEngine.Object.FindObjectOfType<EnemyAI>();
        VerifyPatrolRoute(hallGhost, 5.75f, 16.4f);
        Check(manager.Quest.HasFlag(PuzzleFlag.PowerRestored), "the same run carries power into C");

        // 模拟上次走房门后没有被消费的快照与出生点，再从实际主菜单开新局。
        D225.Level.D225SceneRouter.SnapshotQuestProgress(manager.Quest);
        D225.Level.D225SceneRouter.Depart("FromCorridor", "Door_225");
        Check(manager.ReturnToMainMenu(), "return to the main menu");
        yield return WaitFor(() => manager.State == GameStateId.MainMenu && !manager.IsBusy,
            15, "new-game menu is ready");
        var newGameButton = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Button>(true)
            .Single(button => button.name == "BtnNewgame" && button.gameObject.activeInHierarchy);
        newGameButton.onClick.Invoke();
        yield return WaitFor(() => manager.CurrentRegion?.Id == "A"
            && manager.State == GameStateId.Explore && !manager.IsBusy, 20, "new-game button starts A");
        Check(!manager.Quest.HasFlag(PuzzleFlag.PowerRestored) && !manager.Quest.HasFlag(PuzzleFlag.FuseAcquired)
            && !manager.Quest.HasFlag(PuzzleFlag.StairDoorUnlocked), "new game discards the previous run's room progress");
        player = UnityEngine.Object.FindObjectOfType<PlayerHiding>();
        Check(Mathf.Abs(player.transform.position.x - 2.2f) < 0.2f, "new game discards the previous door spawn");
        var dormGhost = UnityEngine.Object.FindObjectOfType<EnemyAI>();
        VerifyPatrolRoute(dormGhost, 7.1f, 8.35f);
        var dormGhostBody = dormGhost.GetComponent<Rigidbody2D>();
        Warp(player.transform, new Vector2(5.25f, -1.04f));
        float prePickupCheckAt = Time.time + 0.65f;
        yield return WaitFor(() => Time.time >= prePickupCheckAt
            && Mathf.Abs(dormGhostBody.velocity.x) > 0.1f, 3, "dorm ghost moves before the flashlight pickup");
        Check(dormGhost.State == EnemyAI.EnemyState.Patrol && !player.IsCatchLocked
            && Mathf.Abs(dormGhostBody.velocity.x) < 1f, "dorm ghost stays in a slow patrol before pickup");
        var flashlight = GameObject.Find("Item_Flashlight").GetComponent<PickupItem>();
        Warp(player.transform, new Vector2(3.7f, -1.04f));
        Check(flashlight.Interact(InteractionContext.For(player.gameObject)).Succeeded
            && dormGhost.State == EnemyAI.EnemyState.Chase, "picking up the flashlight immediately starts the dorm chase");
        yield return WaitFor(() => dormGhostBody.velocity.x < -4f, 3, "dorm ghost rushes towards the player");

        D225.Level.D225SceneRouter.SnapshotQuestProgress(manager.Quest);
        SceneManager.LoadScene("Scene_Floor3_Power");
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "Scene_Floor3_Power", 10, "enter the power room in the new run");
        Check(!manager.Quest.HasFlag(PuzzleFlag.PowerRestored)
            && !UnityEngine.Object.FindObjectOfType<FuseBoxPuzzle>().IsSolved,
            "the new run's fuse box is unpowered and ready for a new fuse");
        var ambusher = UnityEngine.Object.FindObjectOfType<CeilingAmbushEncounter>();
        Check(ambusher != null && Mathf.Approximately(ambusher.transform.position.x, 1.4f),
            "the power room spawns the ceiling ambusher above the entry");
        yield return WaitFor(() => manager.State == GameStateId.Failed, 5, "standing at the power room entrance is fatal");
    }

    private static void VerifyPatrolRoute(EnemyAI enemy, params float[] expectedX)
    {
        var configured = new SerializedObject(enemy);
        SerializedProperty route = configured.FindProperty("patrolPoints");
        Check(route.arraySize == expectedX.Length && Enumerable.Range(0, route.arraySize).All(i =>
        {
            var point = route.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
            return point != null && point.gameObject.scene == enemy.gameObject.scene
                && Mathf.Approximately(point.position.x, expectedX[i]);
        }), enemy.name + " has its own ordered patrol points");
        Check(HasCompleteEnemyArt(enemy, enemy.GetComponentInChildren<CharacterSpriteAnimator>()),
            enemy.name + " uses the real ghost frame set");
    }

    private static IEnumerable<Func<bool>> CheckPlay()
    {
        EnemyAI ai = UnityEngine.Object.FindObjectOfType<EnemyAI>();
        CharacterSpriteAnimator ghostArt = ai.GetComponentInChildren<CharacterSpriteAnimator>(true);
        Check(HasCompleteEnemyArt(ai, ghostArt) && ghostArt.CurrentSprite != null
            && !ai.GetComponent<SpriteRenderer>().enabled, "M4 real ghost art is visible and placeholder is hidden");
        EnemyPerception sight = ai.GetComponent<EnemyPerception>();
        EnemyCatch catcher = ai.GetComponent<EnemyCatch>();
        EnemyDemoSession demo = UnityEngine.Object.FindObjectOfType<EnemyDemoSession>();
        PlayerHiding player = UnityEngine.Object.FindObjectOfType<PlayerHiding>();
        PlayerNoise noise = player.GetComponent<PlayerNoise>();
        PlayerController controller = player.GetComponent<PlayerController>();
        PlayerDetection detection = player.GetComponent<PlayerDetection>();
        Rigidbody2D body = player.GetComponent<Rigidbody2D>();
        Collider2D playerCollider = player.GetComponent<Collider2D>();
        HidingSpot locker = UnityEngine.Object.FindObjectOfType<HidingSpot>();
        GameObject wall = Array.Find(UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects(),
            root => root.name == "Sight_Blocker");
        int caughtCount = 0;
        int firstDetectionCount = 0;
        catcher.PlayerCaught += _ => caughtCount++;
        detection.FirstDetected += () => firstDetectionCount++;
        var context = InteractionContext.For(player.gameObject);

        const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        FieldInfo dwell = typeof(EnemyAI).GetField("patrolPauseDuration", privateInstance);
        FieldInfo remaining = typeof(EnemyAI).GetField("patrolWaitRemaining", privateInstance);
        FieldInfo searchTimerField = typeof(EnemyAI).GetField("searchTimer", privateInstance);
        float configuredSearchDuration = (float)typeof(EnemyAI).GetField("searchDuration", privateInstance).GetValue(ai);
        Rigidbody2D ghostBody = ai.GetComponent<Rigidbody2D>();
        Collider2D floor = GameObject.Find("Ground").GetComponent<Collider2D>();
        // Contact caches may change across a Physics2D step. Let the player settle,
        // and also accept a resting body within the engine's small contact separation.
        yield return WaitFor(() => IsSupportedByFloor(body, playerCollider, floor), 3,
            "Demo player settles on the corridor floor");
        Check(IsSupportedByFloor(body, playerCollider, floor),
            "Demo player spawn is supported by the corridor floor");
        Check(locker.Interact(context).Succeeded && player.IsHidden, "T04 hidden player does not interrupt patrol");
        dwell.SetValue(ai, 0.6f);
        yield return WaitFor(() => ghostArt.CurrentPose == CharacterPose.Walk && ghostArt.FaceRight, 2, "M4 art walks toward right waypoint");
        Check(ghostArt.CurrentSprite != null && ghostArt.IsPlaying, "M4 patrol uses real walk animation");
        yield return WaitFor(() => ai.transform.position.x > 5.5f, 8, "patrol reaches right waypoint");
        yield return WaitFor(() => (float)remaining.GetValue(ai) > 0f, 2, "patrol starts waiting at waypoint");
        Check(ai.State == EnemyAI.EnemyState.Patrol && Mathf.Abs(ghostBody.velocity.x) < 0.01f, "T04 ghost pauses at a waypoint");
        yield return WaitFor(() => ghostArt.CurrentPose == CharacterPose.Idle, 1, "M4 waypoint wait selects idle");
        Check(ghostArt.CurrentSprite != null, "M4 stopped ghost displays idle pose");
        float waitStart = Time.fixedTime;
        float waitLeft = (float)remaining.GetValue(ai);
        yield return WaitFor(() => ghostBody.velocity.x < -0.1f, 2, "patrol resumes after waypoint wait");
        Check(Time.fixedTime - waitStart >= waitLeft - 0.04f, "T04 ghost resumes after configured wait");
        dwell.SetValue(ai, 0f);
        yield return WaitFor(() => ghostArt.CurrentPose == CharacterPose.Walk && !ghostArt.FaceRight, 2, "M4 ghost reverses art when walking left");
        Check(ghostArt.CurrentSprite != null, "M4 real animation flips with patrol direction");

        yield return WaitFor(() => ai.transform.position.x < -10.25f, 12, "patrol turns and reaches left waypoint");
        Check(ai.State == EnemyAI.EnemyState.Patrol, "T04 patrol completes both directions");

        demo.Retry();
        Vector2 point = ai.transform.position;
        Warp(player.transform, point + Vector2.right * 2.8f);
        Check(sight.CanSee(player, 1), "T05 clear front can be seen");
        Warp(player.transform, point - Vector2.right * 2.8f);
        Check(!sight.CanSee(player, 1), "T05 behind is rejected");
        Warp(player.transform, point + Vector2.right * 4.6f);
        Check(!sight.CanSee(player, 1), "T05 beyond 4.5 units is rejected");
        Warp(player.transform, point + new Vector2(2f, 1.5f));
        Check(!sight.CanSee(player, 1), "T05 other height is rejected");
        Warp(player.transform, point + Vector2.right * 2.8f);
        SetWall(wall, 1.5f, false, 0);
        Check(!sight.CanSee(player, 1), "T05 solid wall blocks sight");
        SetWall(wall, 1.5f, true, 0);
        Check(sight.CanSee(player, 1), "T05 ordinary trigger does not block sight");
        int curtainLayer = LayerMask.NameToLayer("VisionBlocker");
        Check(curtainLayer >= 0, "level VisionBlocker layer exists");
        SetWall(wall, 1.5f, true, curtainLayer);
        Check(!sight.CanSee(player, 1), "T05 VisionBlocker trigger cuts sight");
        wall.SetActive(false);
        Physics2D.SyncTransforms();

        float exposureStart = Time.fixedTime;
        yield return WaitFor(() => ai.State == EnemyAI.EnemyState.Chase, 3, "continuous exposure starts Chase");
        Check(Time.fixedTime - exposureStart >= 0.33f && firstDetectionCount == 1, "T05 recognition threshold and player detection callback");
        yield return WaitFor(() => ghostArt.CurrentPose == CharacterPose.Chase, 1, "M4 chase selects chase animation");
        Check(ghostArt.CurrentSprite != null && ghostArt.FaceRight, "M4 real chase sprite follows target direction");
        float playerX = player.transform.position.x;
        SetWall(wall, (ai.transform.position.x + playerX) * 0.5f, false, 0);
        yield return WaitFor(() => ai.State == EnemyAI.EnemyState.Investigate, 3, "occlusion starts last-sighting search");
        Vector2 remembered = ai.InvestigationPoint;
        Check(Mathf.Abs(remembered.x - playerX) < 0.1f, "T05 records last visible location");
        // The revised patrol reaches the left end of the corridor, so a player
        // standing at x=-10 can be detected again during the return. Hide the
        // player using the actual locker interface to isolate the Return test.
        Warp(player.transform, new Vector2(locker.transform.position.x, body.position.y));
        Check(locker.Interact(context).Succeeded && player.IsHidden, "T05 player remains hidden while the ghost searches");
        yield return WaitFor(() => ai.State == EnemyAI.EnemyState.Return, Math.Max(8, configuredSearchDuration + 5),
            "blocked last-sighting search still terminates");
        Check((float)searchTimerField.GetValue(ai) >= configuredSearchDuration
            && ai.InvestigationPoint == remembered, "T05 search remembers the location and times out at configured duration");
        wall.SetActive(false);
        Physics2D.SyncTransforms();
        yield return WaitFor(() => ai.State == EnemyAI.EnemyState.Patrol, 8, "return reaches patrol waypoint");
        Check(true, "T05 Return resumes patrol");

        demo.Retry();
        TestNoise(ai, player, noise, body, controller);
        demo.Retry();
        Check(locker.Interact(context).Succeeded && player.IsHidden, "T06 actual locker enters hiding");
        Check(!sight.CanSee(player, -1), "T06 hidden target is excluded from vision");

        // 模拟已丢失目标的最后位置，验证鬼怪经过柜子后继续向前，
        // 而不是搜索结束就立即回头。
        MethodInfo beginInvestigation = typeof(EnemyAI).GetMethod("BeginInvestigation", privateInstance);
        beginInvestigation.Invoke(ai, new object[] { (Vector2)locker.HidePoint.position });
        yield return WaitFor(() => ai.State == EnemyAI.EnemyState.Return, Math.Max(12, configuredSearchDuration + 8), "T06 investigation finishes near locker");
        yield return WaitFor(() => ai.State == EnemyAI.EnemyState.Return && ghostBody.velocity.x < -0.1f,
            2, "T06 resumes moving in the same direction");
        Check(true, "T06 after searching, ghost continues forward");
        yield return WaitFor(() => ghostArt.CurrentPose == CharacterPose.Walk && !ghostArt.FaceRight, 1, "M4 returning ghost walks");
        Check(ghostArt.CurrentSprite != null, "M4 return reuses walk animation");
        yield return WaitFor(() => ai.State == EnemyAI.EnemyState.Patrol && ghostBody.velocity.x > 0.1f,
            6, "T06 turns only at the far patrol endpoint");
        Check(ghostBody.position.x < -10.2f, "T06 ghost reverses at the patrol endpoint, not the locker");
        demo.Retry();
        Check(!locker.IsOccupied && !player.IsHidden && !controller.IsControlLocked, "T06 retry releases locker and restores player");

        point = ai.transform.position;
        Warp(player.transform, point + Vector2.right * 2.8f);
        yield return WaitFor(() => ai.State == EnemyAI.EnemyState.Chase, 3, "prepare contact check in Chase");
        BoxCollider2D wallCollider = wall.GetComponent<BoxCollider2D>();
        Collider2D ghostCollider = ai.GetComponent<Collider2D>();
        float edge = ghostCollider.bounds.max.x;
        float halfPlayer = playerCollider.bounds.extents.x;
        Warp(player.transform, new Vector2(edge + halfPlayer + 0.05f, ai.transform.position.y));
        wall.transform.localScale = new Vector3(0.04f, 3f, 1f);
        SetWall(wall, edge + 0.025f, false, 0);
        var testCatch = typeof(EnemyCatch).GetMethod("TryCatch", BindingFlags.Instance | BindingFlags.NonPublic);
        Check(!wallCollider.isTrigger && ghostCollider.Distance(playerCollider).distance <= 0.12f
            && !(bool)testCatch.Invoke(catcher, new object[] { player, playerCollider }) && caughtCount == 0,
            "T09 nearby collider across solid wall is not caught");
        wall.SetActive(false);
        Physics2D.SyncTransforms();

        Time.timeScale = 0f;
        Vector2 pausedPosition = ai.transform.position;
        double pausedUntil = EditorApplication.timeSinceStartup + 0.35;
        yield return WaitFor(() => EditorApplication.timeSinceStartup > pausedUntil, 3, "paused update");
        Check(ai.State == EnemyAI.EnemyState.Chase && !catcher.HasCaught && (Vector2)ai.transform.position == pausedPosition,
            "T10 pause freezes Chase and prevents catch");
        Time.timeScale = 1f;
        yield return WaitFor(() => caughtCount == 1, 3, "actual FixedUpdate catches on resume");
        Check(player.IsCatchLocked && controller.IsControlLocked && !locker.Interact(context).Succeeded,
            "T06/T09 catch locks player before hiding or movement");
        yield return WaitFor(() => ghostArt.CurrentPose == CharacterPose.Lunge, 1, "M4 caught player selects lunge");
        Check(ghostArt.CurrentSprite != null, "M4 successful catch displays lunge frame");
        float caughtUntil = Time.fixedTime + 0.2f;
        yield return WaitFor(() => Time.fixedTime >= caughtUntil, 3, "later physics steps after catch");
        Check(caughtCount == 1, "T09 catch callback fires once");
        demo.Retry();
        Check(ai.State == EnemyAI.EnemyState.Patrol && !catcher.HasCaught && !player.IsCatchLocked
            && !controller.IsControlLocked && Vector2.Distance(ai.transform.position, point) < 0.02f,
            "T09 demo retry restores ghost and player to spawn");
        Check(ghostArt.CurrentPose == CharacterPose.Idle && ghostArt.CurrentSprite != null && ghostArt.FaceRight,
            "M4 retry resets pose and facing");
    }

    private static bool HasCompleteEnemyArt(EnemyAI ai, CharacterSpriteAnimator animator)
    {
        if (animator == null || animator.FrameSet == null
            || ai.GetComponentInChildren<EnemyCharacterVisual>(true) == null)
            return false;
        SpriteRenderer sprite = animator.GetComponent<SpriteRenderer>();
        if (sprite == null || !sprite.enabled || sprite.sprite == null)
            return false;
        foreach (CharacterPose pose in new[] { CharacterPose.Idle, CharacterPose.Walk, CharacterPose.Chase, CharacterPose.Lunge })
        {
            CharacterClip clip = animator.FrameSet.Get(pose);
            if (clip == null) return false;
            for (int i = 0; i < clip.FrameCount; i++)
                if (clip.FrameAt(i) == null) return false;
        }
        return true;
    }

    private static bool IsSupportedByFloor(Rigidbody2D body, Collider2D player, Collider2D floor)
    {
        if (!body.simulated || !player.enabled || !floor.enabled || player.isTrigger || floor.isTrigger
            || Physics2D.GetIgnoreLayerCollision(player.gameObject.layer, floor.gameObject.layer))
            return false;

        ColliderDistance2D gap = player.Distance(floor);
        return gap.isValid && player.bounds.center.y > floor.bounds.center.y
            && player.bounds.max.x > floor.bounds.min.x && player.bounds.min.x < floor.bounds.max.x
            && Mathf.Abs(body.velocity.y) < 0.1f
            && (player.IsTouching(floor) || Mathf.Abs(gap.distance) <= 0.04f);
    }

    private static void TestNoise(EnemyAI ai, PlayerHiding player, PlayerNoise noise, Rigidbody2D body, PlayerController controller)
    {
        Vector2 source = (Vector2)ai.transform.position + Vector2.left * 3f;
        Warp(player.transform, source);
        const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        MethodInfo updateNoise = typeof(PlayerNoise).GetMethod("Update", privateInstance);
        FieldInfo running = typeof(PlayerController).GetField("isRunning", privateInstance);
        float radius = 0f;
        Vector2 emittedPosition = Vector2.zero;
        Action<GameObject, Vector2, float> collect = (actor, position, value) =>
        {
            if (actor != player.gameObject) return;
            radius = value;
            emittedPosition = position;
        };
        PlayerNoise.NoiseEmitted += collect;
        try
        {
            // A previous Play Mode frame may have left a footstep cooldown active.
            // Re-enable the real component to clear its own timer before testing each emission.
            noise.enabled = false;
            noise.enabled = true;
            body.velocity = Vector2.right;
            running.SetValue(controller, false);
            // SendMessage("Update") also runs PlayerController.Update and reads the keyboard.
            // Invoke only PlayerNoise.Update to test the real event with a controlled movement state.
            updateNoise.Invoke(noise, null);
            Check(radius == 2f, $"T05 walk event radius is 2 (actual {radius}, moving {controller.IsMoving}, locked {controller.IsControlLocked}, hidden {player.IsHidden}, caught {player.IsCatchLocked}, simulated {body.simulated}, timeScale {Time.timeScale})");
            Check(ai.State == EnemyAI.EnemyState.Patrol, $"T05 walk is out of range (actual {ai.State})");
            noise.enabled = false;
            noise.enabled = true;
            radius = 0f;
            body.velocity = Vector2.right;
            running.SetValue(controller, true);
            updateNoise.Invoke(noise, null);
            Check(radius == 5f, $"T05 sprint event radius is 5 (actual {radius})");
            Check(ai.State == EnemyAI.EnemyState.Investigate, $"T05 sprint starts Investigate (actual {ai.State})");
            Check(Vector2.Distance(emittedPosition, source) < 0.01f && Vector2.Distance(ai.InvestigationPoint, emittedPosition) < 0.01f,
                $"T05 sprint records sound origin (expected {source}, emitted {emittedPosition}, investigated {ai.InvestigationPoint})");
        }
        finally
        {
            PlayerNoise.NoiseEmitted -= collect;
        }
    }

    private static void SetWall(GameObject wall, float x, bool trigger, int layer)
    {
        wall.transform.position = new Vector3(x, 0.7f, 0f);
        wall.layer = layer;
        wall.GetComponent<BoxCollider2D>().isTrigger = trigger;
        wall.SetActive(true);
        Physics2D.SyncTransforms();
    }

    private static void Warp(Transform actor, Vector2 position)
    {
        Rigidbody2D body = actor.GetComponent<Rigidbody2D>();
        body.interpolation = RigidbodyInterpolation2D.None;
        actor.position = new Vector3(position.x, position.y, actor.position.z);
        body.position = position;
        body.velocity = Vector2.zero;
        Physics2D.SyncTransforms();
    }

    private static Func<bool> WaitFor(Func<bool> condition, double seconds, string description)
    {
        deadline = EditorApplication.timeSinceStartup + seconds;
        waitingFor = description;
        return condition;
    }

    private static void Check(bool passed, string description)
    {
        if (!passed) throw new InvalidOperationException(description);
        Results.Add("PASS  " + description);
        Debug.Log("[Enemy Verify] PASS  " + description);
    }

    private static void Finish(Exception error)
    {
        Time.timeScale = 1f;
        EditorApplication.update -= Advance;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        steps?.Dispose();
        if (error != null)
        {
            Results.Add("FAIL  " + error.Message);
            Debug.LogException(error);
        }
        Directory.CreateDirectory("Logs");
        File.WriteAllLines(verifyingFlow ? "Logs/D225EnemyFlowVerification.txt" : LogPath, Results);
        if (Application.isBatchMode) EditorApplication.Exit(error == null ? 0 : 1);
        else EditorApplication.isPlaying = false;
    }
}
