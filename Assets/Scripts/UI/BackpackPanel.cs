using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using D225.Interact;

namespace D225.UI
{
    /// <summary>
    /// 背包界面（策划案 8：背包 / 线索页）：Tab 打开，Tab 或 Esc 关闭。
    ///
    /// 只做「把 Inventory 里已经有的东西摆出来」：物品名称、图标、数量、说明，
    /// 以及单独一页的线索。拾取、去重、消耗、谜题条件全部由 <see cref="Inventory"/> 负责，
    /// 这里不写任何玩法判定，也不直接改背包内容。
    ///
    /// 打开时把 timeScale 冻结到 0：PlayerInteractor 在 timeScale == 0 时会自己停手，
    /// 所以不需要再改玩家脚本；关闭时恢复打开前的值。Esc 由本脚本接管，
    /// 同时把 <see cref="UiRouter.InputLocked"/> 置 true，避免同一次 Esc 又弹出暂停菜单。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("D225/界面/背包面板 (BackpackPanel)")]
    public sealed class BackpackPanel : MonoBehaviour
    {
        private static readonly Color32 TabActiveBg = new Color32(0x2B, 0x44, 0x5C, 255);
        private static readonly Color32 TabIdleBg = new Color32(0x14, 0x1C, 0x26, 255);
        private static readonly Color32 TabActiveText = new Color32(0xE8, 0xED, 0xF2, 255);
        private static readonly Color32 TabIdleText = new Color32(0x98, 0xA6, 0xB5, 255);
        private static readonly Color32 RowNormalBg = new Color32(0x14, 0x1C, 0x26, 220);
        private static readonly Color32 RowSelectedBg = new Color32(0x2B, 0x44, 0x5C, 245);

        [Header("面板根节点（打开/关闭只切它，脚本自己所在的节点必须保持激活）")]
        [SerializeField] private GameObject overlayRoot;

        [Header("页签")]
        [SerializeField] private Button itemsTabButton;
        [SerializeField] private Button cluesTabButton;
        [SerializeField] private Image itemsTabBackground;
        [SerializeField] private Image cluesTabBackground;
        [SerializeField] private TMP_Text itemsTabLabel;
        [SerializeField] private TMP_Text cluesTabLabel;
        [SerializeField] private GameObject itemsPage;
        [SerializeField] private GameObject cluesPage;

        [Header("物品列表")]
        [SerializeField] private RectTransform itemContent;
        [SerializeField] private GameObject itemRowTemplate;
        [SerializeField] private GameObject emptyItemsHint;

        [Header("物品详情")]
        [SerializeField] private Image detailIcon;
        [SerializeField] private TMP_Text detailName;
        [SerializeField] private TMP_Text detailKind;
        [SerializeField] private TMP_Text detailDescription;

        [Header("线索列表")]
        [SerializeField] private RectTransform clueContent;
        [SerializeField] private GameObject clueRowTemplate;
        [SerializeField] private GameObject emptyCluesHint;

        [Header("按键")]
        [SerializeField] private KeyCode toggleKey = KeyCode.Tab;
        [SerializeField] private KeyCode closeKey = KeyCode.Escape;

        private UiRouter router;
        private Inventory inventory;
        private readonly List<GameObject> itemRows = new List<GameObject>();
        private readonly List<GameObject> clueRows = new List<GameObject>();
        private readonly List<ItemData> rowItems = new List<ItemData>();
        private ItemData selectedItem;
        private bool isOpen;
        private bool ready;
        private float savedTimeScale = 1f;

        public bool IsOpen => isOpen;

        private void Awake()
        {
            if (overlayRoot == null || itemContent == null || itemRowTemplate == null ||
                clueContent == null || clueRowTemplate == null ||
                itemsPage == null || cluesPage == null)
            {
                Debug.LogError("[D225] BackpackPanel 引用不完整：请执行菜单 D225 → 界面 → 生成背包界面。", this);
                enabled = false;
                return;
            }

            if (itemsTabButton != null)
            {
                itemsTabButton.onClick.AddListener(ShowItemsTab);
            }

            if (cluesTabButton != null)
            {
                cluesTabButton.onClick.AddListener(ShowCluesTab);
            }

            overlayRoot.SetActive(false);
            ready = true;
        }

        private void Update()
        {
            if (!ready)
            {
                return;
            }

            if (!isOpen)
            {
                if (Input.GetKeyDown(toggleKey) && CanOpen())
                {
                    Open();
                }

                return;
            }

            if (Input.GetKeyDown(closeKey) || Input.GetKeyDown(toggleKey))
            {
                Close();
            }
        }

        /// <summary>暂停、转场、主菜单、被冻结时都不允许打开背包。</summary>
        private bool CanOpen()
        {
            // 便签纸这类模态界面开着时不要叠上来。
            // 眼下 Time.timeScale > 0f 这条已经间接挡住了（便签会把 timeScale 冻到 0），
            // 但那是副作用、不是契约：哪天便签改成不冻时间，两层模态就会叠着，
            // 而背包关闭时会把 timeScale 强制拉回 1，纸还挡在屏幕上、游戏却已经解冻了。
            if (CluePaperView.IsOpen)
            {
                return false;
            }

            if (router == null)
            {
                router = FindObjectOfType<UiRouter>(true);
            }

            if (router != null && (!router.InGame || router.IsPaused))
            {
                return false;
            }

            return Time.timeScale > 0f;
        }

        public void Open()
        {
            if (isOpen || !ready)
            {
                return;
            }

            ResolveInventory();
            isOpen = true;
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;

            if (router == null)
            {
                router = FindObjectOfType<UiRouter>(true);
            }

            if (router != null)
            {
                router.InputLocked = true;
            }

            overlayRoot.SetActive(true);
            ShowItemsTab();
            RefreshAll();
        }

        public void Close()
        {
            if (!isOpen)
            {
                return;
            }

            isOpen = false;
            overlayRoot.SetActive(false);

            if (router != null)
            {
                router.InputLocked = false;
            }

            Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
            savedTimeScale = 1f;
        }

        private void OnDisable()
        {
            // 场景卸载 / 界面整体关闭时兜底，避免把 timeScale 永远留在 0。
            if (!isOpen)
            {
                return;
            }

            isOpen = false;
            if (router != null)
            {
                router.InputLocked = false;
            }

            Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
            savedTimeScale = 1f;
        }

        private void ResolveInventory()
        {
            if (inventory == null)
            {
                inventory = FindObjectOfType<Inventory>();
            }

            if (inventory == null)
            {
                Debug.LogWarning("[D225] 背包界面没找到 Inventory：场景里的玩家是否挂了背包组件？", this);
            }
        }

        private void RefreshAll()
        {
            RebuildItems();
            RebuildClues();
        }

        // ---------------------------------------------------------------- 物品页

        private void ShowItemsTab()
        {
            if (itemsPage == null || cluesPage == null)
            {
                return;
            }

            itemsPage.SetActive(true);
            cluesPage.SetActive(false);
            ApplyTabStyle(true);
        }

        private void ShowCluesTab()
        {
            if (itemsPage == null || cluesPage == null)
            {
                return;
            }

            itemsPage.SetActive(false);
            cluesPage.SetActive(true);
            ApplyTabStyle(false);
        }

        private void ApplyTabStyle(bool itemsActive)
        {
            SetTabColor(itemsTabBackground, itemsTabLabel, itemsActive);
            SetTabColor(cluesTabBackground, cluesTabLabel, !itemsActive);
        }

        private static void SetTabColor(Image background, TMP_Text label, bool active)
        {
            if (background != null)
            {
                background.color = active ? TabActiveBg : TabIdleBg;
            }

            if (label != null)
            {
                label.color = active ? TabActiveText : TabIdleText;
            }
        }

        private void RebuildItems()
        {
            ClearRows(itemRows);
            rowItems.Clear();
            selectedItem = null;

            IReadOnlyList<ItemData> items = inventory != null ? inventory.Items : null;
            bool any = items != null && items.Count > 0;

            if (emptyItemsHint != null)
            {
                emptyItemsHint.SetActive(!any);
            }

            if (!any)
            {
                ShowDetail(null);
                return;
            }

            for (int i = 0; i < items.Count; i++)
            {
                ItemData item = items[i];
                if (item == null)
                {
                    continue;
                }

                GameObject row = Instantiate(itemRowTemplate, itemContent);
                row.name = "Item_" + item.ItemId;
                row.SetActive(true);

                Image background = row.GetComponent<Image>();
                if (background != null)
                {
                    background.color = RowNormalBg;
                }

                Image icon = FindComponent<Image>(row.transform, "Icon");
                if (icon != null)
                {
                    icon.sprite = item.Icon;
                    icon.enabled = item.Icon != null;
                }

                TMP_Text label = FindComponent<TMP_Text>(row.transform, "Name");
                if (label != null)
                {
                    label.text = item.DisplayName;
                }

                TMP_Text count = FindComponent<TMP_Text>(row.transform, "Count");
                if (count != null)
                {
                    int amount = inventory.Count(item.ItemId);
                    count.text = amount > 1 ? "×" + amount : string.Empty;
                }

                Button button = row.GetComponent<Button>();
                if (button != null)
                {
                    ItemData captured = item;
                    button.onClick.AddListener(() => SelectItem(captured));
                }

                itemRows.Add(row);
                rowItems.Add(item);
            }

            if (rowItems.Count > 0)
            {
                SelectItem(rowItems[0]);
            }
            else
            {
                ShowDetail(null);
            }
        }

        private void SelectItem(ItemData item)
        {
            selectedItem = item;

            for (int i = 0; i < itemRows.Count && i < rowItems.Count; i++)
            {
                Image background = itemRows[i].GetComponent<Image>();
                if (background != null)
                {
                    background.color = rowItems[i] == selectedItem ? RowSelectedBg : RowNormalBg;
                }
            }

            ShowDetail(item);
        }

        private void ShowDetail(ItemData item)
        {
            if (detailName == null || detailKind == null || detailDescription == null)
            {
                return;
            }

            if (item == null)
            {
                if (detailIcon != null)
                {
                    detailIcon.enabled = false;
                }

                detailName.text = "背包里还没有物品";
                detailKind.text = string.Empty;
                detailDescription.text = "在场景里靠近物品按 E 拾取；手电筒、保险丝、钥匙等都会收进这里。";
                return;
            }

            if (detailIcon != null)
            {
                detailIcon.sprite = item.Icon;
                detailIcon.enabled = item.Icon != null;
            }

            detailName.text = item.DisplayName;
            detailKind.text = CategoryLabel(item.Category);
            detailDescription.text = string.IsNullOrEmpty(item.Description)
                ? "（这件物品没有更多说明）"
                : item.Description;
        }

        // ---------------------------------------------------------------- 线索页

        private void RebuildClues()
        {
            ClearRows(clueRows);

            IReadOnlyList<ItemData> clues = inventory != null ? inventory.Clues : null;
            bool any = clues != null && clues.Count > 0;

            if (emptyCluesHint != null)
            {
                emptyCluesHint.SetActive(!any);
            }

            if (!any)
            {
                return;
            }

            for (int i = 0; i < clues.Count; i++)
            {
                ItemData clue = clues[i];
                if (clue == null)
                {
                    continue;
                }

                GameObject row = Instantiate(clueRowTemplate, clueContent);
                row.name = "Clue_" + clue.ItemId;
                row.SetActive(true);

                TMP_Text name = FindComponent<TMP_Text>(row.transform, "Name");
                if (name != null)
                {
                    name.text = clue.DisplayName;
                }

                TMP_Text description = FindComponent<TMP_Text>(row.transform, "Desc");
                if (description != null)
                {
                    description.text = string.IsNullOrEmpty(clue.Description)
                        ? "（没有内容）"
                        : clue.Description;
                }

                clueRows.Add(row);
            }
        }

        // ---------------------------------------------------------------- 工具

        private void ClearRows(List<GameObject> rows)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] != null)
                {
                    rows[i].transform.SetParent(null, false);
                    Destroy(rows[i]);
                }
            }

            rows.Clear();
        }

        private static string CategoryLabel(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Tool:
                    return "工具";
                case ItemCategory.PuzzleItem:
                    return "谜题道具";
                case ItemCategory.Key:
                    return "钥匙";
                case ItemCategory.Clue:
                    return "线索";
                default:
                    return string.Empty;
            }
        }

        private static T FindComponent<T>(Transform root, string childName) where T : Component
        {
            Transform child = root.Find(childName);
            return child != null ? child.GetComponent<T>() : null;
        }
    }
}
