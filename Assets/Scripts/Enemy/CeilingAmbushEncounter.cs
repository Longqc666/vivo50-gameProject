using D225.Audio;
using D225.Characters;
using D225.Flow;
using D225.Interact;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CeilingAmbushEncounter : MonoBehaviour
{
    private enum Phase { Hanging, Warning, Falling, Chase, Return, Cooldown }

    private const float WarningSeconds = 0.2f;
    private const float FallSeconds = 0.16f;
    private const float LandingWidth = 1.8f;
    private const float ActivationRadius = 2.0f;
    private const float ChaseSeconds = 0.55f;
    private const float ChaseSpeed = 2.6f;
    private const float ChaseLimit = 2.1f;
    private const float ReturnSeconds = 0.42f;
    private const float CooldownSeconds = 2.8f;
    private const float PowerRoomWarningSeconds = 0.6f;
    private const float PowerRoomChaseSpeed = 3.8f;
    private const float PowerRoomCooldownSeconds = 5f;
    private static readonly Vector2 ContactSize = new Vector2(0.78f, 0.83f);

    private PlayerHiding player;
    private Collider2D playerCollider;
    private SceneDoor roomExit;
    private EnemyJumpScare jumpScare;
    private bool entryAmbushPending;
    private Transform model;
    private SpriteRenderer art;
    private CharacterFrameSet frames;
    private CharacterClip returnClip;
    private SpriteRenderer shadow;
    private Vector2 landing;
    private Vector2 returnStart;
    private Phase phase;
    private float elapsed;

    internal void Configure(PlayerHiding target, Vector2 landingPoint, EncounterGeometry geometry, SceneDoor powerRoomDoor = null)
    {
        player = target;
        playerCollider = target.GetComponent<Collider2D>();
        roomExit = powerRoomDoor;
        entryAmbushPending = roomExit != null;
        jumpScare = entryAmbushPending ? EnemyJumpScare.PowerRoomAmbusher : EnemyJumpScare.CeilingAmbusher;
        landing = landingPoint;

        string assetName = entryAmbushPending ? "D225_CeilingAmbusher" : "D225_CeilingAmbusherC";
        frames = Resources.Load<CharacterFrameSet>(assetName + "Frames");
        var returnFrames = Resources.Load<CharacterFrameSet>(assetName + "ReturnFrames");
        returnClip = returnFrames != null ? returnFrames.Get(CharacterPose.Special) : null;
        if (frames != null && frames.Has(CharacterPose.Idle) && frames.Has(CharacterPose.Alert)
            && frames.Has(CharacterPose.Special) && frames.Has(CharacterPose.Chase)
            && frames.Has(CharacterPose.Lunge) && returnClip != null)
        {
            art = geometry.Art(transform, "Ceiling Ambusher Art");
            model = art.transform;
            model.localScale = Vector3.one * 0.85f;
        }
        else
        {
            Debug.LogWarning("[D225] 吊顶怪的动作贴图不完整：" + assetName, this);
            model = geometry.Ambusher(transform);
            model.localScale = new Vector3(1f, -1f, 1f);
        }

        shadow = geometry.Part(transform, "Locked landing area",
            landing - (Vector2)transform.position + Vector2.up * 0.055f,
            new Vector2(LandingWidth, 0.125f), new Color(0.91f, 0.52f, 0.39f, 0.88f), 0f, 12);
        shadow.enabled = false;
        UpdateVisual(entryAmbushPending ? PowerRoomWarningSeconds : WarningSeconds);
    }

    private void FixedUpdate()
    {
        if (!EnemyCatch.CanEncounterAct(player)) return;

        elapsed += Time.fixedDeltaTime;
        float playerX = player.transform.position.x;
        bool powerRoom = roomExit != null;
        float warningSeconds = powerRoom ? PowerRoomWarningSeconds : WarningSeconds;
        bool inside = Mathf.Abs(playerX - landing.x) <= (powerRoom ? 1f : ActivationRadius)
            && Mathf.Abs(player.transform.position.y - landing.y) < 1.25f;

        switch (phase)
        {
            case Phase.Hanging:
                // 进门淡入时玩家可能已经往右走，第一次仍要落地追击。
                if ((entryAmbushPending || inside) && !player.IsHidden)
                {
                    entryAmbushPending = false;
                    AudioManager.Play("enemy.222.creak");
                    if (powerRoom) roomExit.SetEncounterBlock("头顶有东西掉下来！快往右跑。");
                    shadow.color = new Color(0.62f, 0.30f, 0.35f, 0.73f);
                    shadow.enabled = true;
                    SetPhase(Phase.Warning);
                }
                break;
            case Phase.Warning:
                shadow.color = Color.Lerp(new Color(0.62f, 0.30f, 0.35f, 0.73f),
                    new Color(0.98f, 0.58f, 0.38f, 0.92f), elapsed / warningSeconds);
                if (elapsed >= warningSeconds)
                {
                    if (art == null) model.localScale = Vector3.one;
                    SetPhase(Phase.Falling);
                }
                break;
            case Phase.Falling:
                model.position = Vector2.Lerp(transform.position, landing, elapsed / FallSeconds);
                if (elapsed >= FallSeconds)
                {
                    shadow.enabled = false;
                    SetPhase(Phase.Chase);
                    if (TryCapture(landing + Vector2.up * 0.45f, new Vector2(LandingWidth, 0.9f)))
                        return;
                }
                break;
            case Phase.Chase:
                if (player.IsHidden || (!powerRoom && elapsed >= ChaseSeconds))
                {
                    if (powerRoom) roomExit.SetEncounterBlock(null);
                    returnStart = model.position;
                    SetPhase(Phase.Return);
                    break;
                }
                float x = powerRoom ? playerX : Mathf.Clamp(playerX, landing.x - ChaseLimit, landing.x + ChaseLimit);
                float speed = powerRoom ? PowerRoomChaseSpeed : ChaseSpeed;
                if (art != null && !Mathf.Approximately(x, model.position.x))
                    art.flipX = x < model.position.x;
                model.position = Vector2.MoveTowards(model.position, new Vector2(x, landing.y),
                    speed * Time.fixedDeltaTime);
                if (TryCapture((Vector2)model.position + Vector2.up * (ContactSize.y * 0.5f), ContactSize))
                    return;
                break;
            case Phase.Return:
                model.position = Vector2.Lerp(returnStart, transform.position, elapsed / ReturnSeconds);
                if (elapsed >= ReturnSeconds)
                {
                    if (art == null) model.localScale = new Vector3(1f, -1f, 1f);
                    shadow.color = new Color(0.6f, 0.81f, 0.68f, 0.65f);
                    shadow.enabled = true;
                    SetPhase(Phase.Cooldown);
                }
                break;
            case Phase.Cooldown:
                if (elapsed >= (powerRoom ? PowerRoomCooldownSeconds : CooldownSeconds))
                {
                    shadow.enabled = false;
                    SetPhase(Phase.Hanging);
                }
                break;
        }

        UpdateVisual(warningSeconds);
    }

    private bool TryCapture(Vector2 center, Vector2 size)
    {
        if (!EnemyCatch.TryCaptureInArea(player, playerCollider, center, size,
            nameof(CeilingAmbushEncounter), jumpScare))
            return false;

        if (art != null)
            art.sprite = frames.Get(CharacterPose.Lunge).FrameAt(0);
        return true;
    }

    private void UpdateVisual(float warningSeconds)
    {
        if (art == null) return;

        switch (phase)
        {
            case Phase.Warning:
                art.sprite = EncounterGeometry.FrameAtProgress(frames.Get(CharacterPose.Alert), elapsed / warningSeconds);
                break;
            case Phase.Falling:
                art.sprite = EncounterGeometry.FrameAtProgress(frames.Get(CharacterPose.Special), elapsed / FallSeconds);
                break;
            case Phase.Chase:
                art.sprite = frames.Get(CharacterPose.Chase).FrameAtTime(elapsed);
                break;
            case Phase.Return:
                art.sprite = EncounterGeometry.FrameAtProgress(returnClip, elapsed / ReturnSeconds);
                break;
            default:
                art.sprite = frames.Get(CharacterPose.Idle).FrameAtTime(elapsed);
                break;
        }
    }

    private void OnDestroy()
    {
        if (roomExit != null) roomExit.SetEncounterBlock(null);
    }

    private void SetPhase(Phase next)
    {
        phase = next;
        elapsed = 0f;
    }
}
