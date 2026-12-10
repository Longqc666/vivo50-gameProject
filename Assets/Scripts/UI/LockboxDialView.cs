using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using D225.Interact;

namespace D225.UI
{
    /// <summary>
    /// 密码箱拨盘界面：玩家对 <see cref="LockboxPuzzle"/> 按 E 后弹出，
    /// 四个数字轮可上下拨动，输入 2026 后确认才真正打开密码箱。
    ///
    /// 界面运行时搭建，不占 Prefab / 场景资源；自动绑定当前场景里所有密码箱，
    /// 切场景时解除旧订阅并重新绑定（和 <see cref="CluePaperView"/> 同一套思路）。
    /// 打开时把 timeScale 冻到 0，Esc 由本界面接管。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("D225/界面/密码箱拨盘 (LockboxDialView)")]
    public sealed class LockboxDialView : MonoBehaviour
    {
        private const int SortingOrder = 30600;
        private const int DigitCount = 4;

        private static readonly Color PanelColor = new Color(0.10f, 0.12f, 0.11f, 0.98f);
        private static readonly Color InnerColor = new Color(0.14f, 0.16f, 0.15f, 1f);
        private static readonly Color TextColor = new Color(0.88f, 0.89f, 0.84f, 1f);
        private static readonly Color MutedColor = new Color(0.60f, 0.64f, 0.60f, 1f);
        private static readonly Color AccentColor = new Color(0.80f, 0.66f, 0.38f, 1f);
        private static readonly Color ErrorColor = new Color(0.88f, 0.40f, 0.34f, 1f);
        private static readonly Color SuccessColor = new Color(0.48f, 0.80f, 0.54f, 1f);
        private static readonly Color DialIdleColor = new Color(0.07f, 0.08f, 0.08f, 1f);
        private static readonly Color DialSelectedColor = new Color(0.25f, 0.27f, 0.19f, 1f);

        private static LockboxDialView instance;

        private readonly List<LockboxPuzzle> bound = new List<LockboxPuzzle>();
        private readonly int[] digits = new int[DigitCount];
        private readonly TMP_Text[] digitTexts = new TMP_Text[DigitCount];
        private readonly Image[] dialBackgrounds = new Image[DigitCount];

        private CanvasGroup group;
        private RectTransform panel;
        private Vector2 panelHome;
        private TMP_Text titleText;
        private TMP_Text feedbackText;
        private TMP_Text hintText;
        private TMP_FontAsset font;

        private LockboxPuzzle current;
        private UiRouter router;
        private Coroutine shakeRoutine;
        private bool open;
        private bool busy;
        private int selected;
        private int openedFrame = -1;
        private float resumeTimeScale = 1f;

        /// <summary>拨盘是否开着（UiRouter 用它让出 Esc）。</summary>
        public static bool IsOpen => instance != null && instance.open;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (instance != null)
            {
                return;
            }

            var go = new GameObject("[D225 LockboxDialView]");
            go.AddComponent<LockboxDialView>();
            DontDestroyOnLoad(go);
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            StartCoroutine(BindNextFrame());
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Unbind();
            CloseImmediate();

            if (instance == this)
            {
                instance = null;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CloseImmediate();
            Unbind();
            StartCoroutine(BindNextFrame());
        }

        private IEnumerator BindNextFrame()
        {
            // 等流程层把房间和玩家摆稳
            yield return null;
            yield return null;
            Bind();
        }

        private void Bind()
        {
            Unbind();

            LockboxPuzzle[] boxes = FindObjectsByType<LockboxPuzzle>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < boxes.Length; i++)
            {
                if (boxes[i] == null)
                {
                    continue;
                }

                boxes[i].Opened += OnLockboxOpened;
                bound.Add(boxes[i]);
            }
        }

        private void Unbind()
        {
            for (int i = 0; i < bound.Count; i++)
            {
                if (bound[i] != null)
                {
                    bound[i].Opened -= OnLockboxOpened;
                }
            }

            bound.Clear();
        }

        private void OnLockboxOpened(LockboxPuzzle box)
        {
            if (box == null)
            {
                return;
            }

            Open(box);
        }

        private void Open(LockboxPuzzle box)
        {
            if (open)
            {
                return;
            }

            EnsureBuilt();

            current = box;
            busy = false;
            selected = 0;
            for (int i = 0; i < DigitCount; i++)
            {
                digits[i] = 0;
            }

            titleText.text = string.IsNullOrWhiteSpace(box.DisplayName) ? "密码箱" : box.DisplayName;
            hintText.text = "A / D 选择 · W / S 拨动 · 数字键直接输入 · Enter 确认 · Esc 离开";
            SetFeedback("四个锁轮都停在 0。", MutedColor);
            UpdateDialVisuals();
            SetControlsInteractable(true);

            if (!open)
            {
                resumeTimeScale = Time.timeScale;
            }

            open = true;
            openedFrame = Time.frameCount;
            Time.timeScale = 0f;

            router = FindObjectOfType<UiRouter>(true);
            if (router != null)
            {
                router.InputLocked = true;
            }

            group.alpha = 1f;
            group.blocksRaycasts = true;
            group.interactable = true;
        }

        private void Close()
        {
            if (!open)
            {
                return;
            }

            open = false;
            busy = false;
            current = null;

            if (shakeRoutine != null)
            {
                StopCoroutine(shakeRoutine);
                shakeRoutine = null;
            }

            if (panel != null)
            {
                panel.anchoredPosition = panelHome;
            }

            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            if (router != null)
            {
                router.InputLocked = false;
            }

            Time.timeScale = resumeTimeScale;
        }

        /// <summary>切场景 / 销毁时用：不恢复旧场景的 timeScale，避免把转场冻住。</summary>
        private void CloseImmediate()
        {
            if (!open)
            {
                return;
            }

            open = false;
            busy = false;
            current = null;

            if (group != null)
            {
                group.alpha = 0f;
                group.blocksRaycasts = false;
                group.interactable = false;
            }

            if (router != null)
            {
                router.InputLocked = false;
            }
        }

        private void Update()
        {
            if (!open || Time.frameCount == openedFrame)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }

            if (busy)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
            {
                MoveSelection(-1);
            }
            else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
            {
                MoveSelection(1);
            }

            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            {
                StepDigit(selected, 1);
            }
            else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                StepDigit(selected, -1);
            }

            for (int i = 0; i < 10; i++)
            {
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0 + i)) ||
                    Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad0 + i)))
                {
                    TypeDigit(i);
                }
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
                Input.GetKeyDown(KeyCode.E))
            {
                Confirm();
            }
        }

        private void MoveSelection(int delta)
        {
            selected = (selected + delta + DigitCount) % DigitCount;
            UpdateDialVisuals();
        }

        private void StepDigit(int index, int delta)
        {
            selected = index;
            digits[index] = (digits[index] + delta + 10) % 10;
            SetFeedback(string.Empty, MutedColor);
            UpdateDialVisuals();
        }

        private void TypeDigit(int digit)
        {
            digits[selected] = digit;
            if (selected < DigitCount - 1)
            {
                selected++;
            }

            SetFeedback(string.Empty, MutedColor);
            UpdateDialVisuals();
        }

        private void Confirm()
        {
            if (current == null || busy)
            {
                return;
            }

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                PlayerInteractor interactor = FindObjectOfType<PlayerInteractor>();
                player = interactor != null ? interactor.gameObject : null;
            }

            InteractionContext context = player != null ? InteractionContext.For(player) : default;
            InteractionResult result = current.TryUnlock(CodeText(), context);

            SetFeedback(result.Message, result.Succeeded ? SuccessColor : ErrorColor);

            if (result.Succeeded)
            {
                busy = true;
                SetControlsInteractable(false);
                StartCoroutine(CloseAfterSeconds(1.05f));
            }
            else if (shakeRoutine != null)
            {
                StopCoroutine(shakeRoutine);
                shakeRoutine = StartCoroutine(ShakePanel());
            }
            else
            {
                shakeRoutine = StartCoroutine(ShakePanel());
            }
        }

        private IEnumerator CloseAfterSeconds(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            Close();
        }

        private IEnumerator ShakePanel()
        {
            const float duration = 0.18f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float offset = Mathf.Sin(elapsed / duration * Mathf.PI * 6f) * 8f;
                panel.anchoredPosition = panelHome + new Vector2(offset, 0f);
                yield return null;
            }

            panel.anchoredPosition = panelHome;
            shakeRoutine = null;
        }

        private string CodeText()
        {
            return string.Concat(digits[0], digits[1], digits[2], digits[3]);
        }

        private void SetControlsInteractable(bool value)
        {
            if (group != null)
            {
                group.interactable = value;
            }
        }

        private void SetFeedback(string message, Color color)
        {
            if (feedbackText == null)
            {
                return;
            }

            feedbackText.text = message ?? string.Empty;
            feedbackText.color = color;
        }

        private void UpdateDialVisuals()
        {
            for (int i = 0; i < DigitCount; i++)
            {
                if (digitTexts[i] != null)
                {
                    digitTexts[i].text = digits[i].ToString();
                }

                if (dialBackgrounds[i] != null)
                {
                    dialBackgrounds[i].color = i == selected ? DialSelectedColor : DialIdleColor;
                }
            }
        }

        // ---------- 界面搭建 ----------

        private void EnsureBuilt()
        {
            if (group != null)
            {
                return;
            }

            font = ResolveFont();

            var canvasGo = new GameObject("LockboxDialCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            group = canvasGo.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            RectTransform dim = NewRect("Dim", canvasGo.transform);
            Stretch(dim);
            Image dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.76f);
            dimImage.raycastTarget = true;

            panel = NewRect("Panel", canvasGo.transform);
            Center(panel, new Vector2(820f, 620f));
            panelHome = panel.anchoredPosition;
            Image panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.color = PanelColor;
            panelImage.raycastTarget = true;

            RectTransform inner = NewRect("Inner", panel);
            Stretch(inner);
            inner.offsetMin = new Vector2(5f, 5f);
            inner.offsetMax = new Vector2(-5f, -5f);
            Image innerImage = inner.gameObject.AddComponent<Image>();
            innerImage.color = InnerColor;
            innerImage.raycastTarget = false;

            titleText = NewText("Title", panel, 44f, TextColor, TextAlignmentOptions.Center);
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.sizeDelta = new Vector2(720f, 60f);
            titleRect.anchoredPosition = new Vector2(0f, -42f);

            TMP_Text subtitle = NewText("Subtitle", panel, 22f, MutedColor, TextAlignmentOptions.Center);
            RectTransform subtitleRect = subtitle.rectTransform;
            subtitleRect.anchorMin = new Vector2(0.5f, 1f);
            subtitleRect.anchorMax = new Vector2(0.5f, 1f);
            subtitleRect.pivot = new Vector2(0.5f, 1f);
            subtitleRect.sizeDelta = new Vector2(720f, 32f);
            subtitleRect.anchoredPosition = new Vector2(0f, -104f);
            subtitle.text = "四位数字拨轮 · 读到密码后按轮位拨动";

            RectTransform dialRow = NewRect("Dials", panel);
            Center(dialRow, new Vector2(640f, 260f));
            dialRow.anchoredPosition = new Vector2(0f, 6f);

            for (int i = 0; i < DigitCount; i++)
            {
                int index = i;
                float x = -225f + i * 150f;

                RectTransform column = NewRect("Dial_" + i, dialRow);
                column.anchorMin = new Vector2(0.5f, 0.5f);
                column.anchorMax = new Vector2(0.5f, 0.5f);
                column.pivot = new Vector2(0.5f, 0.5f);
                column.sizeDelta = new Vector2(126f, 236f);
                column.anchoredPosition = new Vector2(x, 0f);

                Image columnImage = column.gameObject.AddComponent<Image>();
                columnImage.color = DialIdleColor;
                columnImage.raycastTarget = false;
                dialBackgrounds[i] = columnImage;

                Button up = NewButton("Up_" + i, column, new Vector2(96f, 44f),
                    new Vector2(0f, 84f), "▲", new Color(0.20f, 0.22f, 0.20f, 1f), AccentColor, 26f,
                    () => StepDigit(index, 1));
                up.name = "Up_" + i;

                TMP_Text digitText = NewText("Digit_" + i, column, 84f, TextColor, TextAlignmentOptions.Center);
                RectTransform digitRect = digitText.rectTransform;
                Center(digitRect, new Vector2(120f, 110f));
                digitText.fontStyle = FontStyles.Bold;
                digitText.raycastTarget = true;
                digitTexts[i] = digitText;

                Button digitButton = digitText.gameObject.AddComponent<Button>();
                digitButton.targetGraphic = digitText;
                digitButton.transition = Selectable.Transition.None;
                digitButton.onClick.AddListener(() =>
                {
                    selected = index;
                    UpdateDialVisuals();
                });

                Button down = NewButton("Down_" + i, column, new Vector2(96f, 44f),
                    new Vector2(0f, -84f), "▼", new Color(0.20f, 0.22f, 0.20f, 1f), AccentColor, 26f,
                    () => StepDigit(index, -1));
                down.name = "Down_" + i;
            }

            feedbackText = NewText("Feedback", panel, 24f, MutedColor, TextAlignmentOptions.Center);
            RectTransform feedbackRect = feedbackText.rectTransform;
            feedbackRect.anchorMin = new Vector2(0.5f, 0f);
            feedbackRect.anchorMax = new Vector2(0.5f, 0f);
            feedbackRect.pivot = new Vector2(0.5f, 0f);
            feedbackRect.sizeDelta = new Vector2(720f, 34f);
            feedbackRect.anchoredPosition = new Vector2(0f, 150f);

            hintText = NewText("Hint", panel, 19f, MutedColor, TextAlignmentOptions.Center);
            RectTransform hintRect = hintText.rectTransform;
            hintRect.anchorMin = new Vector2(0.5f, 0f);
            hintRect.anchorMax = new Vector2(0.5f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.sizeDelta = new Vector2(760f, 30f);
            hintRect.anchoredPosition = new Vector2(0f, 108f);

            NewButton("Confirm", panel, new Vector2(190f, 56f), new Vector2(110f, -250f),
                "确认", new Color(0.45f, 0.34f, 0.18f, 1f), new Color(1f, 0.94f, 0.82f), 26f, Confirm);

            NewButton("Close", panel, new Vector2(190f, 56f), new Vector2(-110f, -250f),
                "离开", new Color(0.25f, 0.28f, 0.27f, 1f), TextColor, 24f, Close);
        }

        private Button NewButton(string name, Transform parent, Vector2 size, Vector2 position,
                                 string label, Color background, Color textColor, float fontSize,
                                 UnityAction onClick)
        {
            RectTransform rt = NewRect(name, parent);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = position;

            Image image = rt.gameObject.AddComponent<Image>();
            image.color = background;

            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(onClick);

            TMP_Text text = NewText("Label", rt, fontSize, textColor, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
            text.text = label;
            text.raycastTarget = false;

            return button;
        }

        private TMP_Text NewText(string name, Transform parent, float size, Color color,
                                 TextAlignmentOptions alignment)
        {
            RectTransform rt = NewRect(name, parent);
            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static void Center(RectTransform rt, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static TMP_FontAsset ResolveFont()
        {
            TMP_Text[] all = Resources.FindObjectsOfTypeAll<TMP_Text>();
            for (int i = 0; i < all.Length; i++)
            {
                TMP_FontAsset candidate = all[i] != null ? all[i].font : null;
                if (candidate == null || candidate.name == null)
                {
                    continue;
                }

                string n = candidate.name;
                if (n.IndexOf("CJK", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Noto", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return candidate;
                }
            }

            return TMP_Settings.defaultFontAsset;
        }
    }
}
