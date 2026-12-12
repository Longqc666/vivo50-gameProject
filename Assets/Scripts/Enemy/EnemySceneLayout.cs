using System;
using System.Collections;
using System.Linq;
using D225.Audio;
using D225.Characters;
using D225.Flow;
using D225.Interact;
using D225.Quest;
using D225.UI;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class EnemySceneLayout : MonoBehaviour
{
    private const float GroundedY = -1.04f;
    public const string LeaderGhostName = "楼长鬼怪";
    public const string FemaleDormWardenName = "女舍管";
    private const string BeastHomePoint = "Encounter_HearingBeastHome";
    private const string CrawlerCrackPoint = "Encounter_CrawlerCrack";
    private const string AmbusherCeilingPoint = "Encounter_AmbusherCeiling";
    private const string AmbusherLandingPoint = "Encounter_AmbusherLanding";
    private const string RoomExitName = "Door_ToCorridor";
    private static readonly Vector2 HearingBeastHitbox = new Vector2(1.18f, 0.58f);

    [SerializeField] private EnemyAI enemyPrefab;

    /// <summary>
    /// 按「这一只鬼叫什么」给它指定皮肤（帧集）。留空表示沿用预制体自带的帧集。
    /// 名字就是下面 Place 里传的 actorName，例如 Enemy_Dorm、楼长鬼怪。
    /// </summary>
    [Serializable]
    public sealed class OutfitBinding
    {
        [Tooltip("Place 里传的 actorName，例如 Enemy_Dorm / 楼长鬼怪")]
        public string actorName;

        [Tooltip("这只鬼用的帧集；留空表示用预制体默认皮肤")]
        public CharacterFrameSet frames;

        [Tooltip("这套皮肤的手绘左向帧集；留空会关掉左右步态、退回镜像翻转")]
        public WardenFacingFrames facingFrames;
    }

    [Tooltip("按鬼的名字覆盖皮肤；不填的名字用预制体默认皮肤")]
    [SerializeField] private OutfitBinding[] outfits = new OutfitBinding[0];

    private EnemyAI encounter;
    private InspectableClue dormNote;
    private IQuestLog quest;
    private LockboxPuzzle leaderLockbox;
    private SceneDoor leaderRoomDoor;
    private HidingSpot leaderRoomLocker;
    private Transform crouchedArt;
    private Vector3 standingScale;

    public bool HasEnemyPrefab => enemyPrefab != null;

    public static int ExpectedCount(string sceneName)
    {
        switch (sceneName)
        {
            case "Scene_B_Corridor": return 2;
            case "Scene_C_Hall": return 2;
            case "Scene_Room_222":
            case "Scene_Room_226":
            case "Scene_Room_227":
            case "Scene_Floor3_Corridor":
            case "Scene_Floor3_Power":
            case "Scene_Room_Utility": return 1;
            default: return 0;
        }
    }

    public void Configure(EnemyAI prefab) => enemyPrefab = prefab;

    private void Awake()
    {
        if (enemyPrefab == null)
        {
            Debug.LogError("[D225] Enemy scene layout is missing its enemy prefab.", this);
            return;
        }

        PlayerHiding player = gameObject.scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<PlayerHiding>())
            .FirstOrDefault(actor => actor.CompareTag("Player"));
        if (player == null)
        {
            Debug.LogError("[D225] Enemy scene layout requires the scene player.", this);
            return;
        }

        switch (gameObject.scene.name)
        {
            case "Scene_A_Dorm":
                // 出生房只放宿舍笑鬼：会走动、停下笑，拍一下会低头委屈，不追人不抓人。
                var dormGround = FindInScene<BoxCollider2D>(collider => collider.name == "Ground");
                float floorY = dormGround != null ? dormGround.bounds.max.y : -2.24f;
                AddEncounter<DormLaugher>("Dorm Laugher", new Vector2(4.9f, floorY))
                    .Configure(player, CreateGeometry(player), rightEnd: 6.35f);
                break;
            case "Scene_B_Corridor":
                var front = Place(player, "Enemy_CorridorFront", 5.2f, 1, 1, EnemyAI.Senses.Sight,
                    3.05f, 5.05f, 4.2f, new Vector2(1.7f, 13.85f), true, new[] { 3.1f, 13.05f },
                    new Vector2(0.87f, 1.07f), new Color(0.88f, 0.94f, 1f));
                front.ConfigureCorridorPatrol(1.2f, chaseUntilHidden: true);
                front.GetComponent<EnemyCatch>().SetContactTolerance(0.22f);

                PlaceLeader(player, 20.8f, 1, 1, new Vector2(13.9f, 27.05f),
                    new[] { 14.85f, 26.1f }, inRoom: false);
                break;
            case "Scene_C_Hall":
                // 女舍管的显示比例按帧集画布调整，碰撞盒独立配置。
                encounter = Place(player, FemaleDormWardenName, 12.75f, 1, 1, EnemyAI.Senses.SightAndHearing,
                    2f, 4.3f, 4.5f, new Vector2(5.1f, 17f), true, new[] { 5.75f, 16.4f },
                    new Vector2(1.08f, 1.24f), Color.white,
                    hitboxScale: new Vector2(1.08f, 1.18f));
                encounter.ConfigureCorridorPatrol(2.2f, catchOnContact: true, sightRecognitionTime: 0.22f);
                encounter.GetComponent<EnemyCatch>().SetContactTolerance(0.26f);
                encounter.GetComponent<EnemyCatch>().SetJumpScare(EnemyJumpScare.FemaleDormWarden);
                MatchPlayerMaterial(encounter, player);
                PlaceAmbusher(player);
                break;
            case "Scene_Room_Utility":
                SetUpLeaderRoom(player);
                break;
            case "Scene_Room_222":
                encounter = Place(player, "Enemy_Room222", 8.2f, 0, -1, EnemyAI.Senses.Sight,
                    1.7f, 4f, 4.5f, new Vector2(1.8f, 8.7f), false, new[] { 8.2f },
                    new Vector2(0.94f, 0.89f), new Color(1f, 0.83f, 0.78f));
                dormNote = gameObject.scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<InspectableClue>())
                    .FirstOrDefault(clue => clue.name == "Clue_DormNote");
                crouchedArt = encounter.GetComponentInChildren<CharacterSpriteAnimator>(true)?.transform;
                if (crouchedArt != null)
                {
                    standingScale = crouchedArt.localScale;
                    crouchedArt.localScale = new Vector3(standingScale.x, standingScale.y * 0.6f, standingScale.z);
                }
                break;
            case "Scene_Room_226":
                if (TryGetPoint(BeastHomePoint, out Vector2 home) &&
                    TryGetPoint("Clue_Bulletin", out Vector2 deskClue))
                {
                    var beast = Place(player, "Enemy_Room226", home.x, 0, -1, EnemyAI.Senses.Hearing,
                        1.9f, 4.2f, 0f, new Vector2(0f, 9.6f), true, new[] { deskClue.x, home.x },
                        Vector2.one, Color.white, hitboxScale: HearingBeastHitbox, spawnY: home.y);
                    ConfigureHearingBeast(beast, player);
                }
                break;
            case "Scene_Room_227":
            case "Scene_Floor3_Corridor":
                if (TryGetPoint(CrawlerCrackPoint, out Vector2 crack))
                {
                    AddEncounter<WallCrawlerEncounter>("Enemy_WallCrawler", crack)
                        .Configure(player, CreateGeometry(player));
                }
                break;
            case "Scene_Floor3_Power":
                var powerRoomDoor = FindInScene<SceneDoor>(door => door.name == RoomExitName);
                if (powerRoomDoor != null) PlaceAmbusher(player, powerRoomDoor);
                else Debug.LogError("[D225] 配电室吊顶怪需要接入入口的房门。", this);
                break;
        }
    }

    private void ConfigureHearingBeast(EnemyAI beast, PlayerHiding player)
    {
        beast.ConfigureHearingBeast(player.GetComponent<PlayerController>(), CreateGeometry(player));
        beast.GetComponent<EnemyCatch>().SetJumpScare(EnemyJumpScare.HearingBeast);
    }

    private void PlaceAmbusher(PlayerHiding player, SceneDoor powerRoomDoor = null)
    {
        if (TryGetPoint(AmbusherCeilingPoint, out Vector2 ceiling) &&
            TryGetPoint(AmbusherLandingPoint, out Vector2 landing))
        {
            AddEncounter<CeilingAmbushEncounter>("Enemy_CeilingAmbusher", ceiling)
                .Configure(player, landing, CreateGeometry(player), powerRoomDoor);
        }
    }

    private EnemyAI PlaceLeader(PlayerHiding player, float x, int firstPoint, int facing,
        Vector2 territory, float[] route, bool inRoom)
    {
        var leader = Place(player, LeaderGhostName, x, firstPoint, facing, EnemyAI.Senses.SightAndHearing,
            4.15f, 6.2f, 5.8f, territory, !inRoom, route,
            new Vector2(0.76f, 1.24f), new Color(0.86f, 0.98f, 1f),
            hitboxScale: new Vector2(1.13f, 0.96f));
        leader.ConfigureCorridorPatrol(0.9f, noiseThreshold: 2f, chaseUntilHidden: inRoom,
            catchOnContact: true, sightRecognitionTime: 0.18f);
        EnemyCatch leaderCatch = leader.GetComponent<EnemyCatch>();
        leaderCatch.SetContactTolerance(0.32f);
        leaderCatch.SetJumpScare(EnemyJumpScare.FloorLeader);
        MatchPlayerMaterial(leader, player);
        return leader;
    }

    /// <summary>让鬼的渲染器用玩家同一个材质，房间灯光和手电才能照出同样的明暗。</summary>
    private static void MatchPlayerMaterial(EnemyAI enemy, PlayerHiding player)
    {
        var playerArt = player.GetComponentInChildren<CharacterSpriteAnimator>(true);
        var enemyArt = enemy.GetComponentInChildren<CharacterSpriteAnimator>(true);
        if (playerArt != null && enemyArt != null)
            enemyArt.GetComponent<SpriteRenderer>().sharedMaterial =
                playerArt.GetComponent<SpriteRenderer>().sharedMaterial;
    }

    private void SetUpLeaderRoom(PlayerHiding player)
    {
        leaderLockbox = FindInScene<LockboxPuzzle>();
        leaderRoomDoor = FindInScene<SceneDoor>(door => door.name == RoomExitName);
        if (leaderLockbox != null)
            leaderRoomLocker = FindInScene<HidingSpot>(spot => spot.transform.position.x < leaderLockbox.transform.position.x);
        if (leaderLockbox == null || leaderRoomDoor == null || leaderRoomLocker == null)
        {
            Debug.LogError("[D225] 楼长室伏击需要密码箱、出口门和储物柜。", this);
            return;
        }

        float doorX = leaderRoomDoor.transform.position.x;
        encounter = PlaceLeader(player, doorX, 0, -1, new Vector2(0.4f, 9.2f), new[] { doorX }, inRoom: true);
        encounter.gameObject.SetActive(false);
        leaderLockbox.Solved += OnLockboxSolved;
    }

    private T FindInScene<T>(Func<T, bool> matches = null) where T : Component =>
        gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true))
            .FirstOrDefault(component => matches == null || matches(component));

    private T AddEncounter<T>(string actorName, Vector2 position) where T : MonoBehaviour
    {
        var actor = new GameObject(actorName);
        actor.transform.SetParent(transform, false);
        actor.transform.position = position;
        return actor.AddComponent<T>();
    }

    private EncounterGeometry CreateGeometry(PlayerHiding player)
    {
        var playerArt = player.GetComponentInChildren<CharacterSpriteAnimator>(true);
        return new EncounterGeometry(enemyPrefab.GetComponent<SpriteRenderer>(),
            playerArt != null ? playerArt.GetComponent<SpriteRenderer>() : null);
    }

    private bool TryGetPoint(string pointName, out Vector2 position)
    {
        Transform point = gameObject.scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(candidate => candidate.name == pointName);
        position = point != null ? (Vector2)point.position : Vector2.zero;
        if (point == null)
            Debug.LogError("[D225] Missing encounter waypoint " + pointName + " in " + gameObject.scene.name, this);
        return point != null;
    }

    private OutfitBinding FindOutfit(string actorName)
    {
        if (outfits == null || string.IsNullOrEmpty(actorName))
        {
            return null;
        }

        for (int i = 0; i < outfits.Length; i++)
        {
            OutfitBinding binding = outfits[i];
            if (binding != null && string.Equals(binding.actorName, actorName, StringComparison.Ordinal))
            {
                return binding;
            }
        }

        return null;
    }

    private EnemyAI Place(PlayerHiding player, string actorName, float x, int firstPoint, int facing,
        EnemyAI.Senses senses, float patrol, float chase, float vision, Vector2 territory, bool active,
        float[] route, Vector2 silhouette, Color tint, Vector2? hitboxScale = null, float spawnY = GroundedY)
    {
        GameObject group = new GameObject(actorName + " Route");
        group.transform.SetParent(transform, false);
        group.SetActive(false);

        Transform[] points = new Transform[route.Length];
        for (int i = 0; i < route.Length; i++)
        {
            Transform point = new GameObject("Patrol " + (i + 1)).transform;
            point.SetParent(group.transform, false);
            point.position = new Vector3(route[i], spawnY, 0f);
            points[i] = point;
        }

        EnemyAI enemy = Instantiate(enemyPrefab, new Vector3(x, spawnY, 0f), Quaternion.identity, group.transform);
        enemy.name = actorName;
        enemy.ConfigureEncounter(player, points, firstPoint, facing, senses, patrol, chase, territory, active);
        enemy.GetComponent<EnemyPerception>().SetSightRange(vision);

        CharacterSpriteAnimator art = enemy.GetComponentInChildren<CharacterSpriteAnimator>(true);
        if (art != null)
        {
            OutfitBinding outfit = FindOutfit(actorName) ??
                (actorName == LeaderGhostName ? FindOutfit("Enemy_CorridorRear") : null);
            if (outfit != null)
            {
                if (outfit.frames != null)
                {
                    art.SetFrameSet(outfit.frames);
                }

                WardenFacingPlayer facingPlayer = art.GetComponent<WardenFacingPlayer>();
                if (facingPlayer != null)
                {
                    if (outfit.facingFrames != null)
                    {
                        facingPlayer.enabled = true;
                        facingPlayer.SetFacingFrames(outfit.facingFrames);
                    }
                    else
                    {
                        // 这套皮肤没配左向帧：关掉左右步态，免得拿默认楼长的左向帧去套别的皮肤。
                        facingPlayer.enabled = false;
                    }
                }
            }

            Vector3 scale = art.transform.localScale;
            art.transform.localScale = new Vector3(scale.x * silhouette.x, scale.y * silhouette.y, scale.z);
            art.GetComponent<SpriteRenderer>().color = tint;
        }

        Vector2 collisionScale = hitboxScale ?? silhouette;
        if (collisionScale.y < 1f && enemy.TryGetComponent(out BoxCollider2D box))
        {
            float height = box.size.y * collisionScale.y;
            box.offset -= new Vector2(0f, (box.size.y - height) * 0.5f);
            box.size = new Vector2(box.size.x * collisionScale.x, height);
        }

        group.SetActive(true);
        return enemy;
    }

    private IEnumerator Start()
    {
        if (leaderLockbox != null) yield break;

        // 等场景门和流程系统补回已有标记，再订阅本次现场的触发。
        yield return null;
        quest = QuestLogLocator.Resolve();
        quest.FlagRaised += OnFlagRaised;
        if (dormNote != null)
        {
            dormNote.Inspected += OnDormNoteRead;
            if (quest.HasFlag(PuzzleFlag.Room222AmbushStarted)) encounter.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (quest != null) quest.FlagRaised -= OnFlagRaised;
        if (dormNote != null) dormNote.Inspected -= OnDormNoteRead;
        if (leaderLockbox != null) leaderLockbox.Solved -= OnLockboxSolved;
        if (leaderRoomDoor != null) leaderRoomDoor.SetEncounterBlock(null);
    }

    private void OnFlagRaised(PuzzleFlag flag)
    {
        switch (gameObject.scene.name)
        {
            case "Scene_C_Hall" when flag == PuzzleFlag.ExitUnlocked && encounter.State != EnemyAI.EnemyState.Chase:
                encounter.InvestigateCue(15.4f);
                break;
        }
    }

    private void OnDormNoteRead(ItemData _)
    {
        if (quest.SetFlag(PuzzleFlag.Room222AmbushStarted)) StartCoroutine(DormAmbush());
    }

    private IEnumerator DormAmbush()
    {
        AudioManager.Play("enemy.222.creak");
        yield return new WaitForSeconds(1.2f);
        if (crouchedArt != null) crouchedArt.localScale = standingScale;
        yield return new WaitForSeconds(0.55f);
        encounter.SetSimulationActive(true);
        encounter.InvestigateCue(6.8f);
    }

    private void OnLockboxSolved(PuzzleFlag _)
    {
        leaderRoomDoor.SetEncounterBlock("楼长就在门外！快躲进左边的储物柜。");
        FindInScene<SubtitleView>()?.PlayLine(string.Empty, "门外有脚步！快躲进左边的储物柜。");
        StartCoroutine(LeaderIntrusion());
    }

    private IEnumerator LeaderIntrusion()
    {
        AudioManager.Play("enemy.utility.knock");
        yield return new WaitForSeconds(0.65f);
        encounter.gameObject.SetActive(true);
        encounter.SetSimulationActive(true);
        encounter.InvestigateCue(leaderRoomLocker.transform.position.x);
        encounter.ActivateAndPursue();

        // 丢失玩家后沿来路退回右侧房门。
        float doorX = leaderRoomDoor.transform.position.x;
        yield return new WaitUntil(() => encounter.State == EnemyAI.EnemyState.Patrol
            && Mathf.Abs(encounter.transform.position.x - doorX) <= 0.2f);
        encounter.gameObject.SetActive(false);
        leaderRoomDoor.SetEncounterBlock(null);
    }
}
