using UnityEngine;
using D225.Interact;

[RequireComponent(typeof(PlayerController))]
[RequireComponent(typeof(Inventory))]
public class PlayerInteractor : MonoBehaviour
{
    [Header("交互设置")]
    [SerializeField] private float interactRadius = 1.2f;

    [Tooltip("没有碰撞盒时，交互判定点从脚底往上抬的高度。有碰撞盒时直接用碰撞盒中心。")]
    [SerializeField] private float chestOffset = 0.85f;

    [Header("运行时观察")]
    [SerializeField] private string currentPrompt;
    [SerializeField] private string lastFeedback;

    private PlayerController controller;
    private InteractionContext context;
    private MonoBehaviour[] candidates;
    private Collider2D bodyCollider;

    public string CurrentPrompt => currentPrompt;
    public string LastFeedback => lastFeedback;
    public int FeedbackVersion { get; private set; }

    /// <summary>
    /// 交互判定点：角色胸口，不是脚底。
    /// 主角帧的 pivot 在脚底、根节点贴地，如果直接拿 transform.position 量距离，
    /// 站在门/桌边也会差出小半人高，按 E 就没反应。
    /// </summary>
    private Vector2 InteractionOrigin =>
        bodyCollider != null
            ? (Vector2)bodyCollider.bounds.center
            : (Vector2)transform.position + Vector2.up * chestOffset;

    private void Start()
    {
        controller = GetComponent<PlayerController>();
        bodyCollider = GetComponent<Collider2D>();
        RefreshInteractionContext();
        RefreshTargets();
    }

    public void RefreshInteractionContext()
    {
        context = InteractionContext.For(gameObject);
    }

    // 新增交互物或加载区域后，可以再次调用
    public void RefreshTargets()
    {
        candidates = FindObjectsOfType<MonoBehaviour>(true);
    }

    private void Update()
    {
        PlayerHiding hiding = GetComponent<PlayerHiding>();

        bool isHidden = hiding != null && hiding.IsHidden;
        bool isCaught = hiding != null && hiding.IsCatchLocked;

        if (Time.timeScale == 0f ||
            isCaught ||
            (controller.IsControlLocked && !isHidden))
        {
            currentPrompt = string.Empty;
            return;
        }

        // 躲藏时只操作当前柜子，防止误拾取旁边的物品
        IInteractable target = isHidden
            ? hiding.CurrentSpot
            : FindNearest();
        currentPrompt = target != null
            ? target.GetPrompt(context)
            : string.Empty;

        if (target != null && Input.GetKeyDown(KeyCode.E))
        {
            InteractionResult result = target.Interact(context);

            if (result.HasMessage)
            {
                lastFeedback = result.Message;
                FeedbackVersion++;
                Debug.Log("玩家交互：" + result.Message, this);
            }
        }
    }

    private IInteractable FindNearest()
    {
        IInteractable nearest = null;
        float nearestDistance = interactRadius;
        Vector2 origin = InteractionOrigin;

        foreach (MonoBehaviour candidate in candidates)
        {
            // 同时排除已销毁、关闭或禁用的组件
            if (candidate == null || !candidate.isActiveAndEnabled)
                continue;

            if (!(candidate is IInteractable interactable))
                continue;

            if (!interactable.IsActive || interactable.Anchor == null)
                continue;

            float distance = Vector2.Distance(
                origin,
                interactable.Anchor.position
            );

            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                nearest = interactable;
            }
        }

        return nearest;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(InteractionOrigin, interactRadius);
    }
}