using System;
using D225.Core;
using D225.Flow;
using D225.UI;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Collider2D))]
public sealed class EnemyCatch : MonoBehaviour
{
    [SerializeField, Min(0f)] private float contactTolerance = 0.12f;

    private EnemyAI enemy;
    private Collider2D bodyCollider;
    private EnemyJumpScare jumpScare;

    public bool HasCaught { get; private set; }
    public event Action<PlayerHiding> PlayerCaught;

    private void Awake()
    {
        enemy = GetComponent<EnemyAI>();
        bodyCollider = GetComponent<Collider2D>();
    }

    internal bool TryCatch(PlayerHiding player, Collider2D playerCollider)
    {
        if (HasCaught || !enemy.CanCatch || !enemy.CanAct
            || player == null || player.IsHidden || player.IsCatchLocked || playerCollider == null)
            return false;

        ColliderDistance2D contact = bodyCollider.Distance(playerCollider);
        if (!contact.isValid || contact.distance > contactTolerance || !enemy.HasCapturePath(player.transform))
            return false;

        if (!TryLockPlayer(player, nameof(EnemyAI), jumpScare))
            return false;

        HasCaught = true;
        // 同一轮只发出一次本地抓捕事件，事件订阅者看到的玩家已锁定。
        PlayerCaught?.Invoke(player);
        return true;
    }

    internal static bool CanEncounterAct(PlayerHiding player)
    {
        GameManager manager = GameManager.Instance;
        return player != null && player.isActiveAndEnabled && !player.IsCatchLocked &&
            Time.timeScale > 0f && !SceneTransitioner.IsBusy &&
            (manager == null || (manager.State == GameStateId.Explore && !manager.IsBusy));
    }

    internal static bool TryCaptureInArea(PlayerHiding player, Collider2D collider,
        Vector2 center, Vector2 size, string source, EnemyJumpScare jumpScare)
    {
        if (player.IsHidden || collider == null || !collider.enabled) return false;

        Bounds attack = new Bounds(center, new Vector3(size.x, size.y, 1f));
        return attack.Intersects(collider.bounds) && TryLockPlayer(player, source, jumpScare);
    }

    private static bool TryLockPlayer(PlayerHiding player, string source, EnemyJumpScare jumpScare)
    {
        // 正式流程接受抓捕后才锁定玩家；独立场景也能调试抓捕。
        if (player.IsHidden || player.IsCatchLocked) return false;
        GameManager manager = GameManager.Instance;
        if (manager != null && !manager.NotifyPlayerCaught(source)) return false;
        player.SetCatchLocked(true);
        if (manager != null) JumpScareOverlay.Play(jumpScare);
        return true;
    }

    internal void SetContactTolerance(float tolerance) => contactTolerance = tolerance;

    internal void SetJumpScare(EnemyJumpScare portrait) => jumpScare = portrait;

    internal void ResetLatch() => HasCaught = false;
}
