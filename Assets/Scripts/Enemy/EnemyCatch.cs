using System;
using D225.Core;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Collider2D))]
public sealed class EnemyCatch : MonoBehaviour
{
    [SerializeField, Min(0f)] private float contactTolerance = 0.12f;

    private EnemyAI enemy;
    private EnemyPerception perception;
    private Collider2D bodyCollider;

    public bool HasCaught { get; private set; }
    public event Action<PlayerHiding> PlayerCaught;

    private void Awake()
    {
        enemy = GetComponent<EnemyAI>();
        perception = GetComponent<EnemyPerception>();
        bodyCollider = GetComponent<Collider2D>();
    }

    internal bool TryCatch(PlayerHiding player, Collider2D playerCollider)
    {
        if (HasCaught || !enemy.CanAct || !enemy.CanCatch
            || player == null || player.IsHidden || player.IsCatchLocked || playerCollider == null
            || !enemy.ContainsX(player.transform.position.x))
            return false;

        ColliderDistance2D contact = bodyCollider.Distance(playerCollider);
        if (!contact.isValid || contact.distance > contactTolerance || !perception.HasClearLineTo(player.transform))
            return false;

        // 正式流程必须接受抓捕才锁定玩家；没有流程单例时保留独立场景行为。
        GameManager manager = GameManager.Instance;
        if (manager != null && !manager.NotifyPlayerCaught("EnemyAI"))
            return false;

        HasCaught = true;
        player.SetCatchLocked(true);
        // 同一轮只发出一次本地抓捕事件，事件订阅者看到的玩家已锁定。
        PlayerCaught?.Invoke(player);
        return true;
    }

    internal void ResetLatch() => HasCaught = false;
}
