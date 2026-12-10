using D225.Audio;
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
    private static readonly Vector2 ContactSize = new Vector2(0.78f, 0.83f);

    private PlayerHiding player;
    private Collider2D playerCollider;
    private Transform model;
    private SpriteRenderer shadow;
    private Vector2 landing;
    private Vector2 returnStart;
    private Phase phase;
    private float elapsed;

    internal void Configure(PlayerHiding target, Vector2 landingPoint, EncounterGeometry geometry)
    {
        player = target;
        playerCollider = target.GetComponent<Collider2D>();
        landing = landingPoint;
        model = geometry.Ambusher(transform);
        model.localScale = new Vector3(1f, -1f, 1f);
        shadow = geometry.Part(transform, "Locked landing area",
            landing - (Vector2)transform.position + Vector2.up * 0.055f,
            new Vector2(LandingWidth, 0.125f), new Color(0.91f, 0.52f, 0.39f, 0.88f), 0f, 12);
        shadow.enabled = false;
    }

    private void FixedUpdate()
    {
        if (!EnemyCatch.CanEncounterAct(player)) return;

        elapsed += Time.fixedDeltaTime;
        float playerX = player.transform.position.x;
        bool inside = Mathf.Abs(playerX - landing.x) <= ActivationRadius
            && Mathf.Abs(player.transform.position.y - landing.y) < 1.25f;

        switch (phase)
        {
            case Phase.Hanging:
                if (inside && !player.IsHidden)
                {
                    AudioManager.Play("enemy.222.creak");
                    shadow.color = new Color(0.62f, 0.30f, 0.35f, 0.73f);
                    shadow.enabled = true;
                    SetPhase(Phase.Warning);
                }
                break;
            case Phase.Warning:
                shadow.color = Color.Lerp(new Color(0.62f, 0.30f, 0.35f, 0.73f),
                    new Color(0.98f, 0.58f, 0.38f, 0.92f), elapsed / WarningSeconds);
                if (elapsed >= WarningSeconds)
                {
                    model.localScale = Vector3.one;
                    SetPhase(Phase.Falling);
                }
                break;
            case Phase.Falling:
                model.position = Vector2.Lerp(transform.position, landing, elapsed / FallSeconds);
                if (elapsed >= FallSeconds)
                {
                    shadow.enabled = false;
                    SetPhase(Phase.Chase);
                    EnemyCatch.TryCaptureInArea(player, playerCollider, landing + Vector2.up * 0.45f,
                        new Vector2(LandingWidth, 0.9f), nameof(CeilingAmbushEncounter));
                }
                break;
            case Phase.Chase:
                if (player.IsHidden || elapsed >= ChaseSeconds)
                {
                    returnStart = model.position;
                    SetPhase(Phase.Return);
                    break;
                }
                float x = Mathf.Clamp(playerX, landing.x - ChaseLimit, landing.x + ChaseLimit);
                model.position = Vector2.MoveTowards(model.position, new Vector2(x, landing.y),
                    ChaseSpeed * Time.fixedDeltaTime);
                EnemyCatch.TryCaptureInArea(player, playerCollider,
                    (Vector2)model.position + Vector2.up * (ContactSize.y * 0.5f),
                    ContactSize, nameof(CeilingAmbushEncounter));
                break;
            case Phase.Return:
                model.position = Vector2.Lerp(returnStart, transform.position, elapsed / ReturnSeconds);
                if (elapsed >= ReturnSeconds)
                {
                    model.localScale = new Vector3(1f, -1f, 1f);
                    shadow.color = new Color(0.6f, 0.81f, 0.68f, 0.65f);
                    shadow.enabled = true;
                    SetPhase(Phase.Cooldown);
                }
                break;
            case Phase.Cooldown:
                if (elapsed >= CooldownSeconds)
                {
                    shadow.enabled = false;
                    SetPhase(Phase.Hanging);
                }
                break;
        }
    }

    private void SetPhase(Phase next)
    {
        phase = next;
        elapsed = 0f;
    }
}
