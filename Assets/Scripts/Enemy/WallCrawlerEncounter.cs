using D225.Characters;
using D225.Flow;
using D225.Interact;
using D225.Quest;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class WallCrawlerEncounter : MonoBehaviour
{
    private enum Phase { Hidden, Retract, Clear }

    private const float DarkExposureSeconds = 0.85f;
    private const float PoweredExposureSeconds = 0.2f;
    private const float ClearSeconds = 3.2f;
    private const float RetractSeconds = 0.22f;
    private const float CueRadius = 4.6f;
    private const float AimHeight = 1.3f;
    private const float VisibleRiseRadius = 2.4f;
    private const float FullRiseDistance = 1.1f;
    private const float LitBodyOffset = 0.75f;
    private static readonly Vector2 StrikeSize = new Vector2(1.65f, 1.25f);

    private PlayerHiding player;
    private PlayerFlashlight flashlight;
    private Collider2D playerCollider;
    private IQuestLog quest;
    private Transform model;
    private SpriteRenderer art;
    private CharacterClip riseClip;
    private CharacterClip lightClip;
    private CharacterClip retractClip;
    private CharacterClip captureClip;
    private SpriteRenderer cue;
    private Phase phase;
    private float elapsed;
    private float exposure;

    internal void Configure(PlayerHiding target, EncounterGeometry geometry)
    {
        player = target;
        flashlight = target.GetComponent<PlayerFlashlight>();
        playerCollider = target.GetComponent<Collider2D>();

        var frames = Resources.Load<CharacterFrameSet>("D225_WallCrawlerCFrames");
        var retractFrames = Resources.Load<CharacterFrameSet>("D225_WallCrawlerCRetractFrames");
        riseClip = frames != null ? frames.Get(CharacterPose.Special) : null;
        lightClip = frames != null ? frames.Get(CharacterPose.Alert) : null;
        captureClip = frames != null ? frames.Get(CharacterPose.Lunge) : null;
        retractClip = retractFrames != null ? retractFrames.Get(CharacterPose.Special) : null;
        if (riseClip != null && lightClip != null && captureClip != null && retractClip != null)
        {
            art = geometry.Art(transform, "Wall Crawler Art");
            model = art.transform;
            model.localScale = Vector3.one * 0.9f;
        }
        else
        {
            Debug.LogWarning("[D225] 墙缝爬行怪的动作贴图不完整，使用占位模型。", this);
            model = geometry.Crawler(transform);
        }

        cue = geometry.Part(transform, "Light response", new Vector2(0f, 0.035f), new Vector2(0.6f, 0.06f),
            new Color(0.98f, 0.7f, 0.33f), 0f, 12);
        SetPhase(Phase.Hidden);
    }

    private void Start() => quest = QuestLogLocator.Resolve();

    private void FixedUpdate()
    {
        if (!EnemyCatch.CanEncounterAct(player)) return;

        Vector2 origin = transform.position;
        elapsed += Time.fixedDeltaTime;

        switch (phase)
        {
            case Phase.Hidden:
                CheckLightAndContact(origin);
                break;
            case Phase.Retract:
                float retractProgress = elapsed / RetractSeconds;
                if (art != null)
                    art.sprite = EncounterGeometry.FrameAtProgress(retractClip, retractProgress);
                else
                    model.localPosition = Vector3.Lerp(Vector3.zero, Vector3.down * 0.52f, retractProgress);
                if (elapsed >= RetractSeconds) SetPhase(Phase.Clear);
                break;
            case Phase.Clear:
                if (elapsed >= ClearSeconds) SetPhase(Phase.Hidden);
                break;
        }
    }

    private void CheckLightAndContact(Vector2 origin)
    {
        Vector2 playerPosition = player.transform.position;
        float offset = playerPosition.x - origin.x;
        float direction = offset < 0f ? -1f : 1f;
        bool nearby = !player.IsHidden && Mathf.Abs(offset) <= CueRadius;
        bool powered = quest.HasFlag(PuzzleFlag.PowerRestored);
        float requiredExposure = powered ? PoweredExposureSeconds : DarkExposureSeconds;
        bool lit = nearby && flashlight != null && flashlight.Illuminates(origin + Vector2.up * AimHeight);
        exposure = lit ? exposure + Time.fixedDeltaTime : 0f;
        if (exposure >= requiredExposure)
        {
            if (art != null)
                art.flipX = direction < 0f;
            else
                model.localScale = new Vector3(direction, 0.65f, 1f);
            SetPhase(powered ? Phase.Clear : Phase.Retract);
            return;
        }

        cue.enabled = nearby;
        cue.color = Color.Lerp(new Color(0.83f, 0.40f, 0.17f), new Color(0.97f, 0.91f, 0.55f),
            exposure / requiredExposure);

        // 供电会让它缩在缝内，贴近裂缝时仍要先用手电压制。
        if (nearby && EnemyCatch.TryCaptureInArea(player, playerCollider,
            origin + Vector2.up * (StrikeSize.y * 0.5f), StrikeSize,
            nameof(WallCrawlerEncounter), EnemyJumpScare.WallCrawler))
        {
            model.localPosition = Vector3.right * (direction * 0.38f);
            if (art != null)
            {
                art.flipX = direction < 0f;
                art.sprite = captureClip.FrameAt(0);
            }
            else
            {
                model.localScale = new Vector3(direction, 1f, 1f);
            }
            model.gameObject.SetActive(true);
            return;
        }

        if (art != null)
            UpdateRiseVisual(nearby && !powered, Mathf.Abs(offset), direction, exposure / requiredExposure);
    }

    private void UpdateRiseVisual(bool canShow, float distance, float direction, float lightProgress)
    {
        // 与裂缝的距离只推进画面，实际抓捕仍由 StrikeSize 判定。
        float proximity = Mathf.InverseLerp(VisibleRiseRadius, FullRiseDistance, distance);
        model.gameObject.SetActive(canShow && (proximity > 0f || lightProgress > 0f));
        if (!model.gameObject.activeSelf) return;

        art.flipX = direction < 0f;
        if (lightProgress >= 0.65f)
        {
            model.localPosition = Vector3.right * (direction * LitBodyOffset);
            art.sprite = EncounterGeometry.FrameAtProgress(lightClip, Mathf.InverseLerp(0.65f, 1f, lightProgress));
        }
        else
        {
            model.localPosition = Vector3.zero;
            art.sprite = EncounterGeometry.FrameAtProgress(riseClip, Mathf.Max(proximity, lightProgress / 0.65f));
        }
    }

    private void SetPhase(Phase next)
    {
        phase = next;
        elapsed = 0f;
        model.localPosition = Vector3.zero;
        if (next == Phase.Hidden)
            exposure = 0f;
        if (art != null && next == Phase.Retract)
            art.sprite = retractClip.FrameAt(0);
        model.gameObject.SetActive(next == Phase.Retract);
        cue.enabled = next != Phase.Hidden;
        cue.color = next == Phase.Clear ? new Color(0.6f, 0.81f, 0.68f) : new Color(0.83f, 0.40f, 0.17f);
    }
}
