using D225.Interact;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class WallCrawlerEncounter : MonoBehaviour
{
    private enum Phase { Hidden, Warning, Crawl, Retract, Clear }

    private const float WarningSeconds = 0.65f;
    private const float ExposureSeconds = 0.4f;
    private const float ClearSeconds = 2.5f;
    private const float RetractSeconds = 0.34f;
    private const float TriggerRadius = 3.05f;
    private const float Reach = 1.55f;
    private const float CrawlSpeed = 1.35f;
    private static readonly Vector2 BodySize = new Vector2(1.12f, 0.47f);

    private PlayerHiding player;
    private PlayerFlashlight flashlight;
    private Collider2D playerCollider;
    private Transform model;
    private SpriteRenderer cue;
    private Phase phase;
    private float elapsed;
    private float exposure;
    private int direction;

    internal void Configure(PlayerHiding target, EncounterGeometry geometry)
    {
        player = target;
        flashlight = target.GetComponent<PlayerFlashlight>();
        playerCollider = target.GetComponent<Collider2D>();
        model = geometry.Crawler(transform);
        geometry.Part(transform, "Wall fissure", new Vector2(0f, 0.41f), new Vector2(0.09f, 0.87f),
            new Color(0.12f, 0.09f, 0.09f), 11f, 4);
        geometry.Part(transform, "Crack branch", new Vector2(0.15f, 0.48f), new Vector2(0.38f, 0.04f),
            new Color(0.22f, 0.15f, 0.12f), 49f, 4);
        cue = geometry.Part(transform, "Light response", new Vector2(0f, 0.035f), new Vector2(0.6f, 0.06f),
            new Color(0.98f, 0.7f, 0.33f), 0f, 12);
        SetPhase(Phase.Hidden);
    }

    private void FixedUpdate()
    {
        if (!EnemyCatch.CanEncounterAct(player)) return;

        Vector2 origin = transform.position;
        float offset = player.transform.position.x - origin.x;
        bool nearby = !player.IsHidden && Mathf.Abs(offset) <= TriggerRadius
            && Mathf.Abs(player.transform.position.y - origin.y) < 1.2f;
        elapsed += Time.fixedDeltaTime;

        switch (phase)
        {
            case Phase.Hidden:
                if (nearby)
                {
                    direction = offset < 0f ? -1 : 1;
                    SetPhase(Phase.Warning);
                }
                break;
            case Phase.Warning:
            case Phase.Crawl:
                UpdateActive(origin, nearby);
                break;
            case Phase.Retract:
                model.localPosition = Vector3.MoveTowards(model.localPosition, Vector3.zero, 7f * Time.fixedDeltaTime);
                if (elapsed >= RetractSeconds) SetPhase(Phase.Clear);
                break;
            case Phase.Clear:
                if (elapsed >= ClearSeconds) SetPhase(Phase.Hidden);
                break;
        }
    }

    private void UpdateActive(Vector2 origin, bool nearby)
    {
        Vector2 lightTarget = model.TransformPoint(new Vector3(0.52f, 0.43f, 0f));
        bool lit = flashlight != null && flashlight.Illuminates(lightTarget);
        exposure = lit ? exposure + Time.fixedDeltaTime : 0f;
        if (exposure >= ExposureSeconds)
        {
            SetPhase(Phase.Retract);
            return;
        }
        if (!nearby)
        {
            SetPhase(Phase.Retract);
            return;
        }

        cue.color = Color.Lerp(new Color(0.83f, 0.40f, 0.17f), new Color(0.97f, 0.91f, 0.55f),
            exposure / ExposureSeconds);
        UpdateFacing();

        if (phase == Phase.Warning)
        {
            model.localPosition = Vector3.right * (direction * 0.12f);
            if (elapsed >= WarningSeconds) SetPhase(Phase.Crawl);
            return;
        }

        float goal = Mathf.Clamp(player.transform.position.x - origin.x, -Reach, Reach);
        model.localPosition = Vector3.MoveTowards(model.localPosition, Vector3.right * goal,
            (lit ? 0.52f : CrawlSpeed) * Time.fixedDeltaTime);
        Vector2 center = (Vector2)model.position + Vector2.up * (BodySize.y * 0.5f);
        EnemyCatch.TryCaptureInArea(player, playerCollider, center, BodySize, nameof(WallCrawlerEncounter));
    }

    private void UpdateFacing()
    {
        float difference = player.transform.position.x - model.position.x;
        if (Mathf.Abs(difference) > 0.16f)
            direction = difference < 0f ? -1 : 1;
        Vector3 scale = model.localScale;
        scale.x = direction * Mathf.Abs(scale.x);
        model.localScale = scale;
    }

    private void SetPhase(Phase next)
    {
        phase = next;
        elapsed = 0f;
        if (next == Phase.Hidden || next == Phase.Clear)
            model.localPosition = Vector3.zero;
        if (next == Phase.Hidden)
            exposure = 0f;
        model.gameObject.SetActive(next == Phase.Warning || next == Phase.Crawl || next == Phase.Retract);
        if (next == Phase.Warning)
            model.localScale = new Vector3(direction * 0.53f, 0.67f, 1f);
        if (next == Phase.Crawl)
            model.localScale = new Vector3(direction, 1f, 1f);
        cue.enabled = next != Phase.Hidden;
        cue.color = next == Phase.Clear ? new Color(0.6f, 0.81f, 0.68f) : new Color(0.83f, 0.40f, 0.17f);
    }
}
