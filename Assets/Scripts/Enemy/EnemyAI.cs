using System;
using D225.Core;
using D225.Characters;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D), typeof(EnemyPerception), typeof(EnemyCatch))]
public sealed class EnemyAI : MonoBehaviour
{
    public enum EnemyState { Patrol, Investigate, Chase, Return }
    public enum Senses { SightAndHearing, Sight, Hearing }

    [Header("场景引用")]
    [SerializeField] private PlayerHiding target;
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private Transform facingMarker;
    [SerializeField, Min(0)] private int initialPatrolIndex;
    [SerializeField] private int initialPatrolStep = 1;

    [Header("行为参数")]
    [SerializeField, Min(0f)] private float patrolSpeed = 2.1f;
    [SerializeField, Min(0f)] private float chaseSpeed = 4.1f;
    [SerializeField, Min(0f)] private float recognitionTime = 0.35f;
    [SerializeField, Min(0f)] private float searchDuration = 3f;
    [SerializeField, Min(0f)] private float patrolPauseDuration;
    [SerializeField, Min(0.01f)] private float arrivalDistance = 0.15f;

    [Header("运行时观察")]
    [SerializeField] private EnemyState currentState;
    [SerializeField] private int facingDirection = 1;
    [SerializeField] private Vector2 investigationPoint;
    [SerializeField] private float searchTimer;

    private Rigidbody2D body;
    private EnemyPerception perception;
    private EnemyCatch catcher;
    private Collider2D bodyCollider;
    private Collider2D targetCollider;
    private PlayerDetection targetDetection;
    private SpriteRenderer visual;
    private EnemyCharacterVisual characterVisual;
    private Vector2 spawnPosition;
    private int spawnFacing;
    private int patrolIndex;
    private int patrolStep = 1;
    private Vector2 lastSeenPosition;
    private float recognitionTimer;
    private float noProgressTimer;
    private float previousInvestigationDistance;
    private float patrolWaitRemaining;
    private bool simulationActive = true;
    private bool triggeredPursuit;
    private bool playerDetectionEnabled = true;
    private bool pursueUntilHidden;
    private bool catchOnContact;
    private Senses senses;
    private bool canPassPlayer;
    private float minimumNoiseRadius;
    private float hearingSensitivity = 1f;
    private const float HearingWarningSeconds = 0.3f;
    private const float BeastChaseAcceleration = 2.4f;
    private const float BeastChaseSpeedLimit = 6.8f;
    private const float BeastStopGraceSeconds = 0.16f;
    private PlayerController hearingBeastController;
    private Transform hearingBeastModel;
    private SpriteRenderer hearingBeastEar;
    private float hearingWarningRemaining;
    private float hearingBeastChaseTime;
    private float hearingBeastQuietTime;
    private Vector2 territory = new Vector2(float.NegativeInfinity, float.PositiveInfinity);

    public EnemyState State => currentState;
    public Vector2 InvestigationPoint => investigationPoint;
    public bool IsListeningWarning => hearingWarningRemaining > 0f;
    internal bool CanCatch => playerDetectionEnabled && (pursueUntilHidden || catchOnContact || currentState == EnemyState.Chase
        || (senses == Senses.Hearing && currentState == EnemyState.Investigate));

    private bool PursuesBeyondTerritory => pursueUntilHidden
        && (currentState == EnemyState.Chase || currentState == EnemyState.Investigate);
    public bool CanAct
    {
        get
        {
            GameManager manager = GameManager.Instance;
            return isActiveAndEnabled && simulationActive && Time.timeScale > 0f
                && (manager == null || (manager.State == GameStateId.Explore && !manager.IsBusy));
        }
    }
    public event Action<EnemyState> StateChanged;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        perception = GetComponent<EnemyPerception>();
        catcher = GetComponent<EnemyCatch>();
        visual = GetComponent<SpriteRenderer>();
        InitializeCharacterVisual();
        spawnPosition = body.position;
        spawnFacing = facingDirection < 0 ? -1 : 1;
        if (target == null || patrolPoints == null || patrolPoints.Length == 0 || Array.Exists(patrolPoints, p => p == null))
        {
            Debug.LogError("[EnemyAI] Assign a player and ordered patrol points on the scene instance.", this);
            enabled = false;
            return;
        }

        bodyCollider = GetComponent<Collider2D>();
        targetCollider = target.GetComponent<Collider2D>();
        targetDetection = target.GetComponent<PlayerDetection>();
        ResetToSpawn();
    }

    private void OnEnable() => PlayerNoise.NoiseEmitted += OnNoiseEmitted;

    private void Start()
    {
        // 真正激活后再判定一次：实例化时父节点未激活，Awake 那次判断可能不准，
        // 紫色调试方块和朝向白点会叠在美术帧上（B 区前段那只的"粉块"）。
        InitializeCharacterVisual();
    }

    private void OnDisable()
    {
        PlayerNoise.NoiseEmitted -= OnNoiseEmitted;
        if (body != null)
            StopMoving();
    }

    private void FixedUpdate()
    {
        if (!CanAct || catcher.HasCaught || target == null || target.IsCatchLocked)
        {
            StopMoving();
            return;
        }

        if (hearingBeastController != null)
        {
            if (!EnemyCatch.CanEncounterAct(target))
            {
                StopMoving();
                return;
            }

            UpdateHearingBeastPursuit();
        }

        if (IsListeningWarning)
        {
            StopMoving();
            hearingWarningRemaining = Mathf.Max(0f, hearingWarningRemaining - Time.fixedDeltaTime);
            if (!IsListeningWarning) BeginInvestigation(investigationPoint);
            return;
        }

        // 躲藏会暂时关闭玩家物理。恢复模拟后重新应用这对碰撞体的忽略设置。
        if (canPassPlayer && !target.IsHidden && targetCollider != null && targetCollider.enabled
            && !Physics2D.GetIgnoreCollision(bodyCollider, targetCollider))
            Physics2D.IgnoreCollision(bodyCollider, targetCollider);

        Vector2 targetPosition = target.transform.position;
        bool canTrack = CanTrackTarget(targetPosition.x);
        if (!canTrack) triggeredPursuit = false;
        recognitionTimer = canTrack ? recognitionTimer + Time.fixedDeltaTime : 0f;
        if (canTrack && (currentState == EnemyState.Chase || recognitionTimer >= recognitionTime))
        {
            lastSeenPosition = targetPosition;
            ChangeState(EnemyState.Chase);
        }
        else if (currentState == EnemyState.Chase && senses != Senses.Hearing)
        {
            BeginInvestigation(lastSeenPosition);
        }

        if (catcher.TryCatch(target, targetCollider))
        {
            StopMoving();
            return;
        }

        switch (currentState)
        {
            case EnemyState.Patrol:
                FollowPatrol();
                break;
            case EnemyState.Investigate:
                Investigate();
                break;
            case EnemyState.Chase:
                if (hearingBeastController != null)
                {
                    float speed = Mathf.Min(BeastChaseSpeedLimit,
                        chaseSpeed + hearingBeastChaseTime * BeastChaseAcceleration);
                    if (perception.HasFreePathTo(lastSeenPosition.x, target.transform))
                        MoveTo(lastSeenPosition, speed);
                    else
                        StopMoving();
                }
                else if (senses == Senses.Hearing && (HorizontalDistance(lastSeenPosition) <= arrivalDistance
                    || !perception.HasFreePathTo(lastSeenPosition.x, target.transform)))
                    BeginInvestigation(lastSeenPosition);
                else
                    MoveTo(lastSeenPosition, chaseSpeed);
                break;
            case EnemyState.Return:
                Vector2 routePoint = patrolPoints[patrolIndex].position;
                if (HorizontalDistance(routePoint) <= arrivalDistance)
                    ChangeState(EnemyState.Patrol);
                MoveTo(routePoint, patrolSpeed);
                break;
        }
    }

    private void UpdateHearingBeastPursuit()
    {
        Vector2 playerPosition = target.transform.position;
        bool canHearPlayer = playerDetectionEnabled && !target.IsHidden &&
            target.gameObject.scene == gameObject.scene && ContainsX(playerPosition.x);
        bool moving = canHearPlayer && !hearingBeastController.IsControlLocked && hearingBeastController.IsMoving;

        // 奔跑声在本房间内即时触发，开始追击后持续移动的脚步都会更新声源。
        if (moving && (hearingBeastController.IsRunning || currentState == EnemyState.Chase))
        {
            hearingWarningRemaining = 0f;
            lastSeenPosition = playerPosition;
            ChangeState(EnemyState.Chase);
        }

        if (currentState != EnemyState.Chase) return;

        hearingBeastQuietTime = moving ? 0f : hearingBeastQuietTime + Time.fixedDeltaTime;
        if (!canHearPlayer || hearingBeastQuietTime >= BeastStopGraceSeconds)
        {
            // 去最近的路点恢复往返，免得掉头时又从原路线的另一端重新走。
            patrolIndex = HorizontalDistance(patrolPoints[0].position) <= HorizontalDistance(patrolPoints[1].position)
                ? 0 : 1;
            ChangeState(EnemyState.Return);
            return;
        }

        hearingBeastChaseTime += Time.fixedDeltaTime;
    }

    private bool CanTrackTarget(float targetX)
    {
        if (!playerDetectionEnabled || senses == Senses.Hearing || target.IsHidden)
            return false;
        if (pursueUntilHidden && currentState == EnemyState.Chase)
            return perception.HasFreePathTo(targetX, target.transform);
        return ContainsX(targetX) && (triggeredPursuit
            ? perception.HasClearLineTo(target.transform)
            : perception.CanSee(target, facingDirection));
    }

    private void OnNoiseEmitted(GameObject source, Vector2 position, float radius)
    {
        if (!playerDetectionEnabled || senses == Senses.Sight || target == null || source != target.gameObject
            || target.IsHidden || target.IsCatchLocked || !CanAct || catcher.HasCaught
            || radius <= 0f || radius < minimumNoiseRadius || !ContainsX(position.x))
            return;

        bool sprint = radius >= 3f;
        if (hearingBeastController != null && (sprint || currentState == EnemyState.Chase ||
            !EnemyCatch.CanEncounterAct(target)))
            return;

        float heardRadius = radius * hearingSensitivity;
        if ((body.position - position).sqrMagnitude > heardRadius * heardRadius)
            return;

        if (hearingBeastController != null && (IsListeningWarning ||
            currentState == EnemyState.Patrol || currentState == EnemyState.Return))
        {
            if (!IsListeningWarning) hearingWarningRemaining = HearingWarningSeconds;
            investigationPoint = position;
            facingDirection = position.x < body.position.x ? -1 : 1;
            return;
        }

        RespondToNoise(position, sprint);
    }

    private void RespondToNoise(Vector2 position, bool sprint)
    {
        if (senses == Senses.Hearing && (sprint || currentState == EnemyState.Chase))
        {
            lastSeenPosition = position;
            ChangeState(EnemyState.Chase);
            return;
        }

        if (currentState == EnemyState.Chase) return;

        if (currentState != EnemyState.Investigate || Vector2.Distance(investigationPoint, position) > arrivalDistance)
            BeginInvestigation(position);
    }

    private void BeginInvestigation(Vector2 position)
    {
        investigationPoint = position;
        searchTimer = 0f;
        noProgressTimer = 0f;
        previousInvestigationDistance = HorizontalDistance(position);
        ChangeState(EnemyState.Investigate);
    }

    private void Investigate()
    {
        float distance = HorizontalDistance(investigationPoint);
        noProgressTimer = previousInvestigationDistance - distance > 0.002f ? 0f : noProgressTimer + Time.fixedDeltaTime;
        previousInvestigationDistance = distance;

        // 固定路点无法绕开实体墙。受阻时在可达侧搜索，避免卡在调查态。
        if (distance <= arrivalDistance || noProgressTimer >= 0.6f)
        {
            StopMoving();
            searchTimer += Time.fixedDeltaTime;
            if (searchTimer >= searchDuration)
            {
                patrolIndex = FindResumePatrolPoint();
                ChangeState(EnemyState.Return);
            }
            return;
        }

        MoveTo(investigationPoint, patrolSpeed);
    }

    private void FollowPatrol()
    {
        if (patrolWaitRemaining > 0f)
        {
            patrolWaitRemaining = Mathf.Max(0f, patrolWaitRemaining - Time.fixedDeltaTime);
            StopMoving();
            return;
        }
        if (patrolPoints.Length > 1 && HorizontalDistance(patrolPoints[patrolIndex].position) <= arrivalDistance)
        {
            if (patrolIndex == 0) patrolStep = 1;
            else if (patrolIndex == patrolPoints.Length - 1) patrolStep = -1;
            patrolIndex += patrolStep;
            if (patrolPauseDuration > 0f)
            {
                patrolWaitRemaining = patrolPauseDuration;
                StopMoving();
                return;
            }
        }
        MoveTo(patrolPoints[patrolIndex].position, patrolSpeed);
    }

    private int FindResumePatrolPoint()
    {
        int direction = facingDirection < 0 ? -1 : 1;
        int nearest = patrolIndex;
        int forward = -1;
        float nearestDistance = float.PositiveInfinity;
        float forwardDistance = float.PositiveInfinity;

        // 搜索结束后，优先选择当前方向上最近的可达路点。
        // 只有前方没有可达路点（已到端点或被墙阻挡）才折返。
        for (int index = 0; index < patrolPoints.Length; index++)
        {
            Vector2 point = patrolPoints[index].position;
            float offset = point.x - body.position.x;
            float distance = Mathf.Abs(offset);
            if (!perception.HasFreePathTo(point.x, target.transform))
                continue;

            if (distance < nearestDistance)
            {
                nearest = index;
                nearestDistance = distance;
            }

            if (offset * direction > arrivalDistance && distance < forwardDistance)
            {
                forward = index;
                forwardDistance = distance;
            }
        }

        int next = forward >= 0 ? forward : nearest;
        int resumeDirection = forward >= 0 ? direction : -direction;

        // 路点数组既可能从左到右，也可能从右到左。
        // 同步巡逻步进方向，避免到达中间路点后又突然掉头。
        float nextX = patrolPoints[next].position.x;
        if (next + 1 < patrolPoints.Length
            && (patrolPoints[next + 1].position.x - nextX) * resumeDirection > 0f)
            patrolStep = 1;
        else if (next > 0
            && (patrolPoints[next - 1].position.x - nextX) * resumeDirection > 0f)
            patrolStep = -1;

        return next;
    }

    private float HorizontalDistance(Vector2 position) => Mathf.Abs(position.x - body.position.x);

    private void MoveTo(Vector2 position, float speed)
    {
        float destinationX = PursuesBeyondTerritory ? position.x : Mathf.Clamp(position.x, territory.x, territory.y);
        float offsetX = destinationX - body.position.x;
        float velocityX = Mathf.Abs(offsetX) <= arrivalDistance ? 0f : Mathf.Clamp(offsetX / Time.fixedDeltaTime, -speed, speed);
        body.velocity = new Vector2(velocityX, body.velocity.y);
        if (Mathf.Abs(velocityX) > 0.01f)
        {
            facingDirection = velocityX > 0f ? 1 : -1;
            RefreshMarker();
        }
    }

    private void StopMoving() => body.velocity = new Vector2(0f, body.velocity.y);

    private bool ContainsX(float x) => x >= territory.x && x <= territory.y;

    internal bool HasCapturePath(Transform player) => (PursuesBeyondTerritory || ContainsX(player.position.x))
        && (pursueUntilHidden || catchOnContact
            ? perception.HasFreePathTo(player.position.x, player)
            : perception.HasClearLineTo(player));

    // 场景装配在激活实例之前调用，确保 Awake 读到各自的路线与感知配置。
    internal void ConfigureEncounter(PlayerHiding player, Transform[] route, int firstPoint,
        int facing, Senses perceptionMode, float patrol, float chase, Vector2 range, bool active)
    {
        target = player;
        patrolPoints = route;
        initialPatrolIndex = firstPoint;
        initialPatrolStep = facing;
        facingDirection = facing;
        senses = perceptionMode;
        patrolSpeed = patrol;
        chaseSpeed = chase;
        territory = range;
        simulationActive = active;
        patrolPauseDuration = 0.25f;
    }

    internal void ConfigureCorridorPatrol(float turnaroundPause, float noiseThreshold = 0f, bool chaseUntilHidden = false,
        bool catchOnContact = false, float sightRecognitionTime = 0.7f)
    {
        patrolPauseDuration = turnaroundPause;
        recognitionTime = sightRecognitionTime;
        minimumNoiseRadius = noiseThreshold;
        pursueUntilHidden = chaseUntilHidden;
        this.catchOnContact = catchOnContact;
        canPassPlayer = !chaseUntilHidden && !catchOnContact;
    }

    internal void SetHearingSensitivity(float multiplier) => hearingSensitivity = multiplier;

    internal void ConfigureHearingBeast(PlayerController controller, EncounterGeometry geometry)
    {
        hearingBeastController = controller;
        SetHearingSensitivity(1.6f);
        arrivalDistance = 0.07f;
        searchDuration = 1f;
        canPassPlayer = true;

        var box = GetComponent<BoxCollider2D>();
        Vector3 feet = new Vector3(box.offset.x, box.offset.y - box.size.y * 0.5f, 0f);
        var animator = GetComponentInChildren<CharacterSpriteAnimator>(true);
        var frames = Resources.Load<CharacterFrameSet>("D225_HearingBeastFrames");
        if (animator != null && frames != null
            && HasVisualClip(frames, CharacterPose.Idle)
            && HasVisualClip(frames, CharacterPose.Walk)
            && HasVisualClip(frames, CharacterPose.Alert)
            && HasVisualClip(frames, CharacterPose.Chase)
            && HasVisualClip(frames, CharacterPose.Lunge))
        {
            var wardenFacing = animator.GetComponent<WardenFacingPlayer>();
            if (wardenFacing != null) wardenFacing.enabled = false;
            animator.SetFrameSet(frames);
            animator.transform.position = transform.TransformPoint(feet);
            animator.transform.localScale *= 0.8f;
            geometry.MatchCharacterLighting(animator.GetComponent<SpriteRenderer>());
        }
        else
        {
            Debug.LogWarning("[D225] 听声兽的动作贴图不完整，使用占位模型。", this);
            hearingBeastModel = geometry.Beast(transform, out hearingBeastEar);
            hearingBeastModel.localPosition = feet;
        }

        InitializeCharacterVisual();
        RefreshCharacterVisual(true);
    }

    internal void SetPlayerDetectionEnabled(bool enabled) => playerDetectionEnabled = enabled;

    internal void ActivateAndPursue()
    {
        SetPlayerDetectionEnabled(true);
        if (!CanAct || target == null || target.IsHidden || target.IsCatchLocked
            || !ContainsX(target.transform.position.x) || !perception.HasClearLineTo(target.transform))
            return;

        // 事件已经暴露了玩家，立即追赶；进入柜子或切断视线后恢复普通感知。
        triggeredPursuit = true;
        lastSeenPosition = target.transform.position;
        ChangeState(EnemyState.Chase);
    }

    internal void InvestigateCue(float x)
    {
        if (ContainsX(x)) BeginInvestigation(new Vector2(x, body.position.y));
    }

    public void SetSimulationActive(bool active)
    {
        simulationActive = active;
        if (!active && body != null)
            StopMoving();
    }

    public void ResetToSpawn()
    {
        body.position = spawnPosition;
        transform.position = new Vector3(spawnPosition.x, spawnPosition.y, transform.position.z);
        body.velocity = Vector2.zero;
        triggeredPursuit = false;
        recognitionTimer = 0f;
        searchTimer = 0f;
        noProgressTimer = 0f;
        previousInvestigationDistance = 0f;
        patrolWaitRemaining = 0f;
        hearingWarningRemaining = 0f;
        hearingBeastChaseTime = 0f;
        hearingBeastQuietTime = 0f;
        lastSeenPosition = spawnPosition;
        investigationPoint = spawnPosition;
        patrolIndex = Mathf.Clamp(initialPatrolIndex, 0, patrolPoints.Length - 1);
        patrolStep = initialPatrolStep < 0 ? -1 : 1;
        facingDirection = spawnFacing;
        catcher.ResetLatch();
        RefreshMarker();
        ChangeState(EnemyState.Patrol);
        RefreshColor();
        RefreshCharacterVisual(true);
    }

    // 美术表现是可选层：只读取既有 AI 状态与移动速度，不改变物理与感知。
    private void InitializeCharacterVisual()
    {
        EnemyCharacterVisual candidate = GetComponentInChildren<EnemyCharacterVisual>(true);
        CharacterSpriteAnimator animator = candidate != null
            ? candidate.GetComponentInChildren<CharacterSpriteAnimator>(true) : null;
        CharacterFrameSet frames = animator != null ? animator.FrameSet : null;
        // 只看数据有没有，不看 isActiveAndEnabled：EnemySceneLayout 在未激活的父节点下实例化鬼怪，
        // Awake 阶段组件的 active 状态可能还是 false，会误判成"没有美术"而启用调试方块。
        bool ready = hearingBeastModel == null && candidate != null
            && animator != null && frames != null
            && HasVisualClip(frames, CharacterPose.Idle)
            && HasVisualClip(frames, CharacterPose.Walk)
            && HasVisualClip(frames, CharacterPose.Chase)
            && HasVisualClip(frames, CharacterPose.Lunge);

        characterVisual = ready ? candidate : null;
        // 帧集缺失时保留原有彩色调试形象，避免鬼怪变成不可见的碰撞体。
        if (visual != null) visual.enabled = !ready && hearingBeastModel == null;
        if (facingMarker != null)
        {
            SpriteRenderer marker = facingMarker.GetComponent<SpriteRenderer>();
            if (marker != null) marker.enabled = !ready && hearingBeastModel == null;
        }
        if (animator != null)
        {
            SpriteRenderer artRenderer = animator.GetComponent<SpriteRenderer>();
            if (artRenderer != null) artRenderer.enabled = ready;
        }
    }

    private static bool HasVisualClip(CharacterFrameSet frames, CharacterPose pose)
    {
        CharacterClip clip = frames.Get(pose);
        if (clip == null) return false;
        for (int i = 0; i < clip.FrameCount; i++)
            if (clip.FrameAt(i) == null) return false;
        return true;
    }

    private void LateUpdate()
    {
        RefreshCharacterVisual(false);
        if (hearingBeastModel == null) return;

        hearingBeastModel.localScale = new Vector3(facingDirection, 1f, 1f);
        hearingBeastEar.transform.localRotation = Quaternion.Euler(0f, 0f, IsListeningWarning ? 3f : 40f);
        hearingBeastEar.color = IsListeningWarning
            ? new Color(0.97f, 0.72f, 0.35f)
            : new Color(0.60f, 0.70f, 0.67f);
    }

    private void RefreshCharacterVisual(bool restart)
    {
        if (characterVisual == null || body == null || catcher == null) return;
        CharacterPose pose;
        if (catcher.HasCaught)
            pose = CharacterPose.Lunge; // 失败冻结前显示扑击帧，动画不改变抓捕判定。
        else
        {
            if (!restart && !CanAct) return; // 暂停保留当前帧。
            if (hearingBeastController != null && IsListeningWarning)
                pose = CharacterPose.Alert;
            else if (currentState == EnemyState.Chase)
                pose = CharacterPose.Chase;
            else
                pose = Mathf.Abs(body.velocity.x) > 0.05f ? CharacterPose.Walk : CharacterPose.Idle;
        }
        characterVisual.Face(new Vector2(facingDirection, 0f));
        characterVisual.SetPose(pose, restart);
    }

    private void ChangeState(EnemyState next)
    {
        if (currentState == next) return;
        currentState = next;
        patrolWaitRemaining = 0f;
        hearingBeastChaseTime = 0f;
        hearingBeastQuietTime = 0f;
        RefreshColor();
        if (next == EnemyState.Chase && targetDetection != null)
            targetDetection.NotifyDetected();
        StateChanged?.Invoke(next);
    }

    private void RefreshColor()
    {
        if (visual == null) return;
        switch (currentState)
        {
            case EnemyState.Chase: visual.color = new Color(0.96f, 0.30f, 0.35f); break;
            case EnemyState.Investigate: visual.color = new Color(1f, 0.79f, 0.36f); break;
            case EnemyState.Return: visual.color = new Color(0.33f, 0.84f, 0.92f); break;
            default: visual.color = new Color(0.67f, 0.42f, 1f); break;
        }
    }

    private void RefreshMarker()
    {
        if (facingMarker != null)
            facingMarker.localPosition = new Vector3(facingDirection * 0.65f, 0.22f, -0.1f);
    }

    private void OnDrawGizmosSelected()
    {
        if (patrolPoints == null) return;
        Gizmos.color = Color.cyan;
        for (int index = 0; index < patrolPoints.Length; index++)
        {
            Transform point = patrolPoints[index];
            if (point == null) continue;
            Gizmos.DrawWireSphere(point.position, 0.2f);
            if (index > 0 && patrolPoints[index - 1] != null)
                Gizmos.DrawLine(patrolPoints[index - 1].position, point.position);
        }
    }
}
