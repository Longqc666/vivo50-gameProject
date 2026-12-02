using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using D225.UI;

namespace D225.UI.EditorTools
{
    /// <summary>
    /// 把美术给的界面图接进 D225_Canvas：主菜单背景 + 结束界面。
    /// 菜单：D225 → 界面 → 应用主菜单与结束界面背景。可以重复运行，
    /// 已有的节点只校正参数（图片/尺寸/字号/颜色/绑定），不会重复创建。
    ///
    /// 为什么还要在这里改图片导入设置：美术提交的 PNG 是 textureType = Default，
    /// 这种贴图不能给 UI 的 Image 用（sprite 为空，画面上就是一块白），必须先转成 Sprite。
    /// </summary>
    public static class D225MenuArtBuilder
    {
        private const string CanvasPath = "Assets/Prefabs/UI/D225_Canvas.prefab";
        private const string MainMenuBgPath = "Assets/Art/UI/D225_UI_MainMenu_BG.png";
        private const string EndingBgPath = "Assets/Art/UI/D225_UI_Ending_BG.png";
        private const string FontPath = "Assets/Fonts/NotoSansCJKsc-Regular SDF.asset";

        private static readonly Color32 ButtonColor = new Color32(0x1B, 0x24, 0x30, 235);
        private static readonly Color32 ButtonTextColor = new Color32(0xE8, 0xED, 0xF2, 255);
        private static readonly Color32 TitleColor = new Color32(0xE8, 0xED, 0xF2, 255);
        private static readonly Color32 HintColor = new Color32(0x98, 0xA6, 0xB5, 255);

        [MenuItem("D225/界面/应用主菜单与结束界面背景", false, 200)]
        public static void Apply()
        {
            Sprite menuSprite = EnsureSprite(MainMenuBgPath);
            Sprite endingSprite = EnsureSprite(EndingBgPath);

            if (menuSprite == null || endingSprite == null)
            {
                EditorUtility.DisplayDialog(
                    "图片没找到",
                    "缺这张图之一：\n" + MainMenuBgPath + "\n" + EndingBgPath +
                    "\n\n先确认美术资源已经拉下来。", "好");
                return;
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
            {
                font = TMP_Settings.defaultFontAsset;
                Debug.LogWarning("[D225] 没找到中文字体 " + FontPath + "，先用默认字体，中文可能显示为方块。");
            }

            GameObject root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                Transform mainMenus = root.transform.Find("MainMenus");
                if (mainMenus == null)
                {
                    Debug.LogError("[D225] D225_Canvas 里没有 MainMenus，先跑 D225 → 生成局内 HUD 把界面骨架补齐。");
                    return;
                }

                BuildMainMenuBackground(mainMenus, menuSprite);
                GameObject ending = BuildEndingOverlay(root.transform, endingSprite, font);
                WireRouter(root, ending);

                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog(
                "背景接好了",
                "主菜单背景：D225_UI_MainMenu_BG\n" +
                "结束界面：新建 EndingOverlay（背景 + 标题 + 返回按钮），已接到 UiRouter.endingOverlay\n\n" +
                "打开 Scene_Boot 播放就能看到。结束界面平时是隐藏的，通关时由流程模块打开。",
                "好");
        }

        // ---------------------------------------------------------------- 主菜单

        private static void BuildMainMenuBackground(Transform mainMenus, Sprite sprite)
        {
            GameObject go = EnsureChild(mainMenus, "MainMenuBG", typeof(Image));
            RectTransform rect = go.GetComponent<RectTransform>();
            Stretch(rect);

            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;   // 背景铺满，允许拉伸
            image.color = Color.white;
            image.raycastTarget = false;    // 背景不能挡住标题和按钮的点击

            // 压到最底层，标题和按钮才会显示在图上
            go.transform.SetAsFirstSibling();
        }

        // ---------------------------------------------------------------- 结束界面

        private static GameObject BuildEndingOverlay(Transform canvasRoot, Sprite sprite, TMP_FontAsset font)
        {
            GameObject overlay = EnsureChild(canvasRoot, "EndingOverlay", null);
            Stretch(overlay.GetComponent<RectTransform>());

            // 背景
            GameObject bg = EnsureChild(overlay.transform, "EndingBG", typeof(Image));
            Stretch(bg.GetComponent<RectTransform>());
            Image bgImage = bg.GetComponent<Image>();
            bgImage.sprite = sprite;
            bgImage.type = Image.Type.Simple;
            bgImage.preserveAspect = false;
            bgImage.color = Color.white;
            // 这一层要吃掉点击，否则背后的游戏画面还可能被点到
            bgImage.raycastTarget = true;
            bg.transform.SetAsFirstSibling();

            // 标题
            GameObject title = EnsureText(overlay.transform, "EndingTitle", font, "逃离成功", 72f, TitleColor);
            Place(title.GetComponent<RectTransform>(), new Vector2(0f, 180f), new Vector2(1200f, 130f));

            // 副标题
            GameObject hint = EnsureText(overlay.transform, "EndingHint", font, "你走出了这栋楼。天快亮了。", 32f, HintColor);
            Place(hint.GetComponent<RectTransform>(), new Vector2(0f, 60f), new Vector2(1200f, 60f));

            // 返回主菜单按钮
            GameObject button = EnsureButton(overlay.transform, "BtnEndBack", "返回主菜单", font);
            Place(button.GetComponent<RectTransform>(), new Vector2(0f, -150f), new Vector2(320f, 72f));

            // 结束界面本身默认隐藏，通关时由 UiRouter.ShowEnding() 打开
            overlay.SetActive(false);
            overlay.transform.SetAsLastSibling(); // 盖在暂停/失败页之上

            return overlay;
        }

        private static void WireRouter(GameObject root, GameObject ending)
        {
            UiRouter router = root.GetComponentInChildren<UiRouter>(true);
            if (router == null)
            {
                Debug.LogWarning("[D225] D225_Canvas 上没有 UiRouter，结束界面需要手动拖到 endingOverlay。");
                return;
            }

            SerializedObject so = new SerializedObject(router);
            SerializedProperty prop = so.FindProperty("endingOverlay");
            if (prop != null)
            {
                prop.objectReferenceValue = ending;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 返回按钮：复用暂停页那条「返回主菜单」链路（会走流程层的 ReturnToMainMenu）
            Transform button = ending.transform.Find("BtnEndBack");
            if (button == null)
            {
                return;
            }

            Button btn = button.GetComponent<Button>();
            if (btn != null)
            {
                // 先清空，避免重复运行叠加监听
                btn.onClick = new Button.ButtonClickedEvent();
                UnityEventTools.AddPersistentListener(btn.onClick, router.ConfirmBackToMenu);
            }
        }

        // ---------------------------------------------------------------- 图片导入

        private static Sprite EnsureSprite(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[D225] 找不到图片 " + assetPath);
                return null;
            }

            bool dirty = false;

            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }

            if (importer.maxTextureSize < 2048)
            {
                importer.maxTextureSize = 2048;
                dirty = true;
            }

            if (!importer.mipmapEnabled)
            {
                // UI 图不需要 mipmap，关掉更省内存也更清晰
                importer.mipmapEnabled = false;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        // ---------------------------------------------------------------- 构建工具

        private static GameObject EnsureChild(Transform parent, string name, System.Type componentType)
        {
            Transform found = parent.Find(name);
            GameObject go;

            if (found != null)
            {
                go = found.gameObject;
            }
            else
            {
                go = componentType == null
                    ? new GameObject(name, typeof(RectTransform))
                    : new GameObject(name, typeof(RectTransform), componentType);
                go.transform.SetParent(parent, false);
            }

            if (componentType != null && go.GetComponent(componentType) == null)
            {
                go.AddComponent(componentType);
            }

            return go;
        }

        private static GameObject EnsureText(Transform parent, string name, TMP_FontAsset font,
                                             string content, float size, Color32 color)
        {
            GameObject go = EnsureChild(parent, name, typeof(TextMeshProUGUI));
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();

            if (font != null)
            {
                tmp.font = font;
                // 只设 font 不设材质，TMP 可能继续用旧字体的贴图，文字会显示成方块
                tmp.fontSharedMaterial = font.material;
            }

            tmp.text = content;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            tmp.enableWordWrapping = false;

            return go;
        }

        private static GameObject EnsureButton(Transform parent, string name, string label, TMP_FontAsset font)
        {
            GameObject go = EnsureChild(parent, name, typeof(Image));

            Image image = go.GetComponent<Image>();
            image.color = ButtonColor;
            image.type = Image.Type.Simple;

            Button button = go.GetComponent<Button>();
            if (button == null)
            {
                button = go.AddComponent<Button>();
            }

            button.targetGraphic = image;

            // 文字子物体沿用现有按钮的命名，方便别处按名字找
            GameObject text = EnsureChild(go.transform, "Text (TMP)", typeof(TextMeshProUGUI));
            Stretch(text.GetComponent<RectTransform>());

            TextMeshProUGUI tmp = text.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
                tmp.fontSharedMaterial = font.material;
            }

            tmp.text = label;
            tmp.fontSize = 34f;
            tmp.color = ButtonTextColor;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            return go;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }
    }
}
