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
    private static readonly Vector2 StrikeSize = new Vector2(1.65f, 1.25f);

    private PlayerHiding player;
    private PlayerFlashlight flashlight;
    private Collider2D playerCollider;
    private IQuestLog quest;
    private Transform model;
    private SpriteRenderer cue;
    private Phase phase;
    private float elapsed;
    private float exposure;

    internal void Configure(PlayerHiding target, EncounterGeometry geometry)
    {
        player = target;
        flashlight = target.GetComponent<PlayerFlashlight>();
        playerCollider = target.GetComponent<Collider2D>();
        model = geometry.Crawler(transform);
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
                model.localPosition = Vector3.Lerp(Vector3.zero, Vector3.down * 0.52f, elapsed / RetractSeconds);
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
        bool nearby = !player.IsHidden && Mathf.Abs(offset) <= CueRadius;
        bool powered = quest.HasFlag(PuzzleFlag.PowerRestored);
        float requiredExposure = powered ? PoweredExposureSeconds : DarkExposureSeconds;
        bool lit = nearby && flashlight != null && flashlight.Illuminates(origin + Vector2.up * AimHeight);
        exposure = lit ? exposure + Time.fixedDeltaTime : 0f;
        if (exposure >= requiredExposure)
        {
            model.localScale = new Vector3(offset < 0f ? -1f : 1f, 0.65f, 1f);
            SetPhase(powered ? Phase.Clear : Phase.Retract);
            return;
        }

        cue.enabled = nearby;
        cue.color = Color.Lerp(new Color(0.83f, 0.40f, 0.17f), new Color(0.97f, 0.91f, 0.55f),
            exposure / requiredExposure);
        // 供电会让它缩在缝内，贴近裂缝时仍要先用手电压制。
        if (nearby && EnemyCatch.TryCaptureInArea(player, playerCollider,
            origin + Vector2.up * (StrikeSize.y * 0.5f), StrikeSize, nameof(WallCrawlerEncounter)))
        {
            float direction = offset < 0f ? -1f : 1f;
            model.localPosition = Vector3.right * (direction * 0.38f);
            model.localScale = new Vector3(direction, 1f, 1f);
            model.gameObject.SetActive(true);
        }
    }

    private void SetPhase(Phase next)
    {
        phase = next;
        elapsed = 0f;
        model.localPosition = Vector3.zero;
        if (next == Phase.Hidden)
            exposure = 0f;
        model.gameObject.SetActive(next == Phase.Retract);
        cue.enabled = next != Phase.Hidden;
        cue.color = next == Phase.Clear ? new Color(0.6f, 0.81f, 0.68f) : new Color(0.83f, 0.40f, 0.17f);
    }
}
