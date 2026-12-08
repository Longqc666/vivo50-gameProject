using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using D225.UI;

namespace D225.UI.EditorTools
{
    /// <summary>
    /// 一键生成背包界面，写进成员5 的 D225_Canvas 预制体：
    /// 半透明遮罩 + 居中面板 + 「物品 / 线索」两个页签 + 物品列表与详情 + 线索列表。
    /// 菜单：D225 → 界面 → 生成背包界面。可重复运行：整块 BackpackUI 会重建，不会碰画布里的其他页面。
    ///
    /// 场景里的 D225_Canvas 与流程外壳 D225_FlowMenu 都引用同一个预制体，
    /// 所以改这里一处，七个正式场景与流程界面都会带上背包。
    /// </summary>
    public static class D225BackpackBuilder
    {
        private const string CanvasPath = "Assets/Prefabs/UI/D225_Canvas.prefab";
        private const string FontPath = "Assets/Fonts/NotoSansCJKsc-Regular SDF.asset";

        private static readonly Color32 OverlayColor = new Color32(0x00, 0x00, 0x00, 205);
        private static readonly Color32 PanelColor = new Color32(0x0B, 0x11, 0x18, 248);
        private static readonly Color32 PanelInnerColor = new Color32(0x10, 0x16, 0x1E, 210);
        private static readonly Color32 AccentColor = new Color32(0x6F, 0xA8, 0xDC, 255);
        private static readonly Color32 TitleColor = new Color32(0xE8, 0xED, 0xF2, 255);
        private static readonly Color32 CaptionColor = new Color32(0x98, 0xA6, 0xB5, 255);
        private static readonly Color32 BodyColor = new Color32(0xD6, 0xDF, 0xE8, 255);
        private static readonly Color32 RowColor = new Color32(0x14, 0x1C, 0x26, 220);
        private static readonly Color32 TabIdleColor = new Color32(0x14, 0x1C, 0x26, 255);

        [MenuItem("D225/界面/生成背包界面", false, 210)]
        public static void Build()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
            {
                font = TMP_Settings.defaultFontAsset;
                Debug.LogWarning("[D225] 没找到中文字体 " + FontPath + "，先用默认字体，中文可能显示为方块。");
            }

            GameObject root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                Transform old = root.transform.Find("BackpackUI");
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                }

                BackpackPanel panel = BuildBackpack(root.transform, font);
                if (panel == null)
                {
                    throw new System.InvalidOperationException("[D225] 背包界面生成失败。");
                }

                EnsureHudHint(root.transform, font);

                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
                Debug.Log("[D225] 背包界面已写入 " + CanvasPath + "。物品页读取 Inventory，Tab 打开，Tab/Esc 关闭。");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>批处理/自检用：确认预制体里背包的所有引用都接好了。</summary>
        [MenuItem("D225/界面/校验背包界面", false, 211)]
        public static void Validate()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                Transform ui = FindDeep(root.transform, "BackpackUI");
                if (ui == null)
                {
                    throw new System.InvalidOperationException("[D225] BACKPACK FAIL：D225_Canvas 里没有 BackpackUI。");
                }

                BackpackPanel panel = ui.GetComponent<BackpackPanel>();
                if (panel == null)
                {
                    throw new System.InvalidOperationException("[D225] BACKPACK FAIL：BackpackUI 上没有 BackpackPanel。");
                }

                SerializedObject so = new SerializedObject(panel);
                string[] required =
                {
                    "overlayRoot", "itemsTabButton", "cluesTabButton", "itemsTabBackground", "cluesTabBackground",
                    "itemsTabLabel", "cluesTabLabel", "itemsPage", "cluesPage", "itemContent", "itemRowTemplate",
                    "emptyItemsHint", "detailIcon", "detailName", "detailKind", "detailDescription", "clueContent",
                    "clueRowTemplate", "emptyCluesHint"
                };

                foreach (string field in required)
                {
                    SerializedProperty property = so.FindProperty(field);
                    if (property == null)
                    {
                        throw new System.InvalidOperationException("[D225] BACKPACK FAIL：BackpackPanel 没有字段 " + field);
                    }

                    if (property.objectReferenceValue == null)
                    {
                        throw new System.InvalidOperationException("[D225] BACKPACK FAIL：字段 " + field + " 是空的。");
                    }
                }

                Transform overlay = FindDeep(ui, "Overlay");
                if (overlay == null || overlay.gameObject.activeSelf)
                {
                    throw new System.InvalidOperationException("[D225] BACKPACK FAIL：Overlay 应存在且默认关闭。");
                }

                Transform row = FindDeep(ui, "ItemRowTemplate");
                if (row == null || row.gameObject.activeSelf)
                {
                    throw new System.InvalidOperationException("[D225] BACKPACK FAIL：ItemRowTemplate 应存在且默认隐藏。");
                }

                Transform hint = FindDeep(root.transform, "BackpackHint");
                if (hint == null)
                {
                    throw new System.InvalidOperationException("[D225] BACKPACK FAIL：HUD 上缺少 [Tab] 背包 提示。");
                }

                Debug.Log("[D225] BACKPACK PASS：背包界面引用完整，Overlay 默认关闭，HUD 提示已就位。");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------------------------------------------------------------- 构建

        private static BackpackPanel BuildBackpack(Transform canvas, TMP_FontAsset font)
        {
            GameObject ui = NewUI("BackpackUI", canvas);
            Stretch(ui.GetComponent<RectTransform>());

            GameObject overlay = NewUI("Overlay", ui.transform);
            Stretch(overlay.GetComponent<RectTransform>());
            Image overlayImage = AddImage(overlay, OverlayColor, true);
            overlayImage.color = OverlayColor;

            GameObject panel = NewUI("Panel", overlay.transform);
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(1180f, 640f);
            AddImage(panel, PanelColor, true);

            // 顶部细亮线，和 HUD 的冷色保持同一套
            GameObject accent = NewUI("Accent", panel.transform);
            RectTransform accentRect = accent.GetComponent<RectTransform>();
            accentRect.anchorMin = new Vector2(0f, 1f);
            accentRect.anchorMax = new Vector2(1f, 1f);
            accentRect.pivot = new Vector2(0.5f, 1f);
            accentRect.offsetMin = new Vector2(0f, -3f);
            accentRect.offsetMax = Vector2.zero;
            AddImage(accent, AccentColor, false);

            GameObject title = Text("Title", panel.transform, "背包", font, 38f, TitleColor, TextAlignmentOptions.Left);
            Corner(title.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(36f, -22f), new Vector2(300f, 50f));
            title.GetComponent<TMP_Text>().fontStyle = FontStyles.Bold;

            GameObject closeHint = Text("CloseHint", panel.transform, "Tab / Esc 关闭", font, 18f, CaptionColor, TextAlignmentOptions.Right);
            Corner(closeHint.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-36f, -34f), new Vector2(320f, 30f));

            // ---------- 页签 ----------
            GameObject tabRow = NewUI("TabRow", panel.transform);
            Corner(tabRow.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(36f, -112f), new Vector2(300f, 48f));

            Button itemsButton = MakeTab(tabRow.transform, "BtnItems", "物品", font, new Vector2(0f, 0f), out Image itemsBackground, out TMP_Text itemsLabel);
            Button cluesButton = MakeTab(tabRow.transform, "BtnClues", "线索", font, new Vector2(144f, 0f), out Image cluesBackground, out TMP_Text cluesLabel);

            // ---------- 内容区 ----------
            GameObject content = NewUI("Content", panel.transform);
            Stretch(content.GetComponent<RectTransform>(), 36f, 30f, 36f, 180f);

            GameObject itemsPage = NewUI("ItemsPage", content.transform);
            Stretch(itemsPage.GetComponent<RectTransform>());

            RectTransform itemContent = BuildList(itemsPage.transform, "ItemList", font, 500f, out GameObject itemRowTemplate, out GameObject emptyItems);
            BuildDetail(itemsPage.transform, font);

            GameObject cluesPage = NewUI("CluesPage", content.transform);
            Stretch(cluesPage.GetComponent<RectTransform>());

            RectTransform clueContent = BuildClueList(cluesPage.transform, font, out GameObject clueRowTemplate, out GameObject emptyClues);

            BackpackPanel panelComponent = ui.AddComponent<BackpackPanel>();
            SerializedObject so = new SerializedObject(panelComponent);
            SetRef(so, "overlayRoot", overlay);
            SetRef(so, "itemsTabButton", itemsButton);
            SetRef(so, "cluesTabButton", cluesButton);
            SetRef(so, "itemsTabBackground", itemsBackground);
            SetRef(so, "cluesTabBackground", cluesBackground);
            SetRef(so, "itemsTabLabel", itemsLabel);
            SetRef(so, "cluesTabLabel", cluesLabel);
            SetRef(so, "itemsPage", itemsPage);
            SetRef(so, "cluesPage", cluesPage);
            SetRef(so, "itemContent", itemContent);
            SetRef(so, "itemRowTemplate", itemRowTemplate);
            SetRef(so, "emptyItemsHint", emptyItems);
            SetRef(so, "detailIcon", FindDeep(itemsPage.transform, "DetailIcon").GetComponent<Image>());
            SetRef(so, "detailName", FindDeep(itemsPage.transform, "DetailName").GetComponent<TMP_Text>());
            SetRef(so, "detailKind", FindDeep(itemsPage.transform, "DetailKind").GetComponent<TMP_Text>());
            SetRef(so, "detailDescription", FindDeep(itemsPage.transform, "DetailDescription").GetComponent<TMP_Text>());
            SetRef(so, "clueContent", clueContent);
            SetRef(so, "clueRowTemplate", clueRowTemplate);
            SetRef(so, "emptyCluesHint", emptyClues);
            so.ApplyModifiedPropertiesWithoutUndo();

            cluesPage.SetActive(false);
            overlay.SetActive(false);
            return panelComponent;
        }

        private static RectTransform BuildList(
            Transform page,
            string name,
            TMP_FontAsset font,
            float width,
            out GameObject rowTemplate,
            out GameObject emptyHint)
        {
            GameObject list = NewUI(name, page);
            RectTransform listRect = list.GetComponent<RectTransform>();
            listRect.anchorMin = new Vector2(0f, 0f);
            listRect.anchorMax = new Vector2(0f, 1f);
            listRect.pivot = new Vector2(0f, 0.5f);
            listRect.sizeDelta = new Vector2(width, 0f);
            listRect.anchoredPosition = Vector2.zero;
            AddImage(list, PanelInnerColor, true);

            GameObject viewport = NewUI("Viewport", list.transform);
            Stretch(viewport.GetComponent<RectTransform>(), 8f, 8f, 8f, 8f);
            Image viewportImage = AddImage(viewport, new Color32(0, 0, 0, 0), true);
            viewportImage.color = new Color32(0, 0, 0, 0);
            viewport.AddComponent<RectMask2D>();

            GameObject contentGo = NewUI("Content", viewport.transform);
            RectTransform content = contentGo.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            VerticalLayoutGroup layout = contentGo.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 0, 8);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = list.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.inertia = true;

            rowTemplate = BuildItemRow(content, font);
            rowTemplate.SetActive(false);

            emptyHint = Text("EmptyItemsHint", list.transform,
                "背包里还没有物品\n在场景里靠近物品按 E 拾取", font, 22f, CaptionColor, TextAlignmentOptions.Center);
            RectTransform hintRect = emptyHint.GetComponent<RectTransform>();
            hintRect.anchorMin = new Vector2(0.5f, 0.5f);
            hintRect.anchorMax = new Vector2(0.5f, 0.5f);
            hintRect.pivot = new Vector2(0.5f, 0.5f);
            hintRect.anchoredPosition = Vector2.zero;
            hintRect.sizeDelta = new Vector2(width - 60f, 120f);

            return content;
        }

        private static GameObject BuildItemRow(Transform parent, TMP_FontAsset font)
        {
            GameObject row = NewUI("ItemRowTemplate", parent);
            RectTransform rect = row.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(480f, 76f);

            Image background = AddImage(row, RowColor, true);
            Button button = row.AddComponent<Button>();
            button.targetGraphic = background;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            LayoutElement element = row.AddComponent<LayoutElement>();
            element.preferredHeight = 76f;
            element.minHeight = 76f;

            GameObject icon = NewUI("Icon", row.transform);
            RectTransform iconRect = icon.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(14f, 0f);
            iconRect.sizeDelta = new Vector2(52f, 52f);
            Image iconImage = AddImage(icon, Color.white, false);
            iconImage.preserveAspect = true;

            GameObject name = Text("Name", row.transform, "手电筒", font, 24f, TitleColor, TextAlignmentOptions.Left);
            RectTransform nameRect = name.GetComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 0.5f);
            nameRect.anchorMax = new Vector2(1f, 0.5f);
            nameRect.pivot = new Vector2(0f, 0.5f);
            nameRect.offsetMin = new Vector2(80f, -16f);
            nameRect.offsetMax = new Vector2(-70f, 16f);

            GameObject count = Text("Count", row.transform, "×1", font, 20f, CaptionColor, TextAlignmentOptions.Right);
            Corner(count.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(60f, 30f));

            return row;
        }

        private static void BuildDetail(Transform page, TMP_FontAsset font)
        {
            GameObject detail = NewUI("Detail", page);
            RectTransform detailRect = detail.GetComponent<RectTransform>();
            detailRect.anchorMin = new Vector2(1f, 0f);
            detailRect.anchorMax = new Vector2(1f, 1f);
            detailRect.pivot = new Vector2(1f, 0.5f);
            detailRect.sizeDelta = new Vector2(580f, 0f);
            detailRect.anchoredPosition = Vector2.zero;
            AddImage(detail, PanelInnerColor, false);

            GameObject icon = NewUI("DetailIcon", detail.transform);
            RectTransform iconRect = icon.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 1f);
            iconRect.anchorMax = new Vector2(0f, 1f);
            iconRect.pivot = new Vector2(0f, 1f);
            iconRect.anchoredPosition = new Vector2(28f, -28f);
            iconRect.sizeDelta = new Vector2(150f, 150f);
            Image iconImage = AddImage(icon, Color.white, false);
            iconImage.preserveAspect = true;

            GameObject name = Text("DetailName", detail.transform, "手电筒", font, 30f, TitleColor, TextAlignmentOptions.Left);
            Corner(name.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(198f, -34f), new Vector2(354f, 46f));
            name.GetComponent<TMP_Text>().fontStyle = FontStyles.Bold;

            GameObject kind = Text("DetailKind", detail.transform, "工具", font, 18f, CaptionColor, TextAlignmentOptions.Left);
            Corner(kind.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(198f, -86f), new Vector2(354f, 28f));

            GameObject description = Text("DetailDescription", detail.transform,
                "抽屉里的旧手电筒，按下开关还能亮。", font, 20f, BodyColor, TextAlignmentOptions.TopLeft);
            RectTransform descriptionRect = description.GetComponent<RectTransform>();
            descriptionRect.anchorMin = Vector2.zero;
            descriptionRect.anchorMax = Vector2.one;
            descriptionRect.pivot = new Vector2(0.5f, 0.5f);
            descriptionRect.offsetMin = new Vector2(28f, 28f);
            descriptionRect.offsetMax = new Vector2(-28f, -200f);
            TMP_Text descriptionText = description.GetComponent<TMP_Text>();
            descriptionText.enableWordWrapping = true;
            descriptionText.overflowMode = TextOverflowModes.Ellipsis;
            descriptionText.lineSpacing = 8f;
        }

        private static RectTransform BuildClueList(Transform page, TMP_FontAsset font, out GameObject rowTemplate, out GameObject emptyHint)
        {
            GameObject list = NewUI("ClueList", page);
            Stretch(list.GetComponent<RectTransform>());
            AddImage(list, PanelInnerColor, true);

            GameObject viewport = NewUI("Viewport", list.transform);
            Stretch(viewport.GetComponent<RectTransform>(), 8f, 8f, 8f, 8f);
            Image viewportImage = AddImage(viewport, new Color32(0, 0, 0, 0), true);
            viewportImage.color = new Color32(0, 0, 0, 0);
            viewport.AddComponent<RectMask2D>();

            GameObject contentGo = NewUI("Content", viewport.transform);
            RectTransform content = contentGo.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            VerticalLayoutGroup layout = contentGo.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 0, 8);
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = list.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.inertia = true;

            GameObject row = NewUI("ClueRowTemplate", content);
            RectTransform rowRect = row.GetComponent<RectTransform>();
            rowRect.sizeDelta = new Vector2(1060f, 112f);
            AddImage(row, RowColor, false);
            LayoutElement element = row.AddComponent<LayoutElement>();
            element.preferredHeight = 112f;
            element.minHeight = 112f;

            GameObject name = Text("Name", row.transform, "宿舍便笺", font, 24f, TitleColor, TextAlignmentOptions.Left);
            RectTransform nameRect = name.GetComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 1f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0f, 1f);
            nameRect.offsetMin = new Vector2(20f, -44f);
            nameRect.offsetMax = new Vector2(-20f, -10f);
            name.GetComponent<TMP_Text>().fontStyle = FontStyles.Bold;

            GameObject desc = Text("Desc", row.transform,
                "（线索内容）", font, 18f, CaptionColor, TextAlignmentOptions.TopLeft);
            RectTransform descRect = desc.GetComponent<RectTransform>();
            descRect.anchorMin = new Vector2(0f, 1f);
            descRect.anchorMax = new Vector2(1f, 1f);
            descRect.pivot = new Vector2(0f, 1f);
            descRect.offsetMin = new Vector2(20f, -98f);
            descRect.offsetMax = new Vector2(-20f, -48f);
            desc.GetComponent<TMP_Text>().enableWordWrapping = true;
            desc.GetComponent<TMP_Text>().overflowMode = TextOverflowModes.Ellipsis;

            rowTemplate = row;
            row.SetActive(false);

            emptyHint = Text("EmptyCluesHint", list.transform,
                "还没有记下任何线索\n调查纸条、公告栏后会收进这里", font, 22f, CaptionColor, TextAlignmentOptions.Center);
            RectTransform hintRect = emptyHint.GetComponent<RectTransform>();
            hintRect.anchorMin = new Vector2(0.5f, 0.5f);
            hintRect.anchorMax = new Vector2(0.5f, 0.5f);
            hintRect.pivot = new Vector2(0.5f, 0.5f);
            hintRect.anchoredPosition = Vector2.zero;
            hintRect.sizeDelta = new Vector2(800f, 120f);

            return content;
        }

        private static Button MakeTab(
            Transform parent,
            string name,
            string label,
            TMP_FontAsset font,
            Vector2 position,
            out Image background,
            out TMP_Text text)
        {
            GameObject go = NewUI(name, parent);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(132f, 48f);

            background = AddImage(go, TabIdleColor, true);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = background;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            GameObject labelGo = Text("Label", go.transform, label, font, 22f, CaptionColor, TextAlignmentOptions.Center);
            Stretch(labelGo.GetComponent<RectTransform>());
            text = labelGo.GetComponent<TMP_Text>();
            return button;
        }

        // ---------------------------------------------------------------- HUD 提示

        private static void EnsureHudHint(Transform canvas, TMP_FontAsset font)
        {
            Transform hud = FindDeep(canvas, "HUD");
            if (hud == null)
            {
                Debug.LogWarning("[D225] D225_Canvas 里没有 HUD，跳过 [Tab] 背包 提示。");
                return;
            }

            Transform existing = hud.Find("BackpackHint");
            GameObject hint = existing != null ? existing.gameObject : Text("BackpackHint", hud, "[Tab] 背包", font, 20f, CaptionColor, TextAlignmentOptions.Right);

            TMP_Text text = hint.GetComponent<TMP_Text>();
            text.text = "[Tab] 背包";
            text.font = font;
            text.fontSize = 20f;
            text.color = CaptionColor;
            text.alignment = TextAlignmentOptions.Right;

            RectTransform rect = hint.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-24f, 24f);
            rect.sizeDelta = new Vector2(220f, 30f);

            hint.transform.SetAsLastSibling();
        }

        // ---------------------------------------------------------------- 工具

        private static GameObject NewUI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Image AddImage(GameObject go, Color32 color, bool raycastTarget)
        {
            Image image = go.GetComponent<Image>();
            if (image == null)
            {
                image = go.AddComponent<Image>();
            }

            image.color = color;
            image.raycastTarget = raycastTarget;
            image.sprite = null;
            image.type = Image.Type.Simple;
            return image;
        }

        private static GameObject Text(
            string name,
            Transform parent,
            string content,
            TMP_FontAsset font,
            float size,
            Color32 color,
            TextAlignmentOptions alignment)
        {
            GameObject go = NewUI(name, parent);
            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.text = content;
            if (font != null)
            {
                text.font = font;
            }

            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.enableWordWrapping = true;
            // 单行标题/名字的矩形常常比行高略矮，用 Ellipsis 时 TMP 会把整行都裁掉；
            // 这里默认 Overflow，多行说明在调用处再单独改回 Ellipsis。
            text.overflowMode = TextOverflowModes.Overflow;
            return go;
        }

        private static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static void Corner(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform hit = FindDeep(root.GetChild(i), name);
                if (hit != null)
                {
                    return hit;
                }
            }

            return null;
        }

        private static void SetRef(SerializedObject so, string field, Object value)
        {
            SerializedProperty property = so.FindProperty(field);
            if (property == null)
            {
                throw new System.InvalidOperationException("[D225] BackpackPanel 上没有字段 " + field);
            }

            property.objectReferenceValue = value;
        }
    }
}
