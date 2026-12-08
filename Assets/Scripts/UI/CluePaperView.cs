using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using D225.Interact;

namespace D225.UI
{
    /// <summary>
    /// 便签纸阅读：调查线索（宿舍便笺 / 公告栏 / 值班记录）时，屏幕中央铺一张纸，
    /// 标题 + 正文按纸面排版，按 ESC 或点一下关闭。
    ///
    /// 为什么不用 UnityEvent 让关卡侧拖引用：那些线索在 Interact 程序集里，
    /// 而本脚本在默认程序集，方向只能是「UI 订阅交互事件」，所以这里在场景加载后
    /// 自动找到场景里所有 <see cref="InspectableClue"/> 并挂上 Inspected。
    ///
    /// 面板是运行时搭的，不占用任何场景 / prefab 资源，场景重建也不会丢。
    /// </summary>
    [AddComponentMenu("D225/UI/便签纸阅读 (CluePaperView)")]
    [DisallowMultipleComponent]
    public sealed class CluePaperView : MonoBehaviour
    {
        /// <summary>比 HUD 高、比换场黑幕（32000）低：换场时黑幕盖住它，平时盖住 HUD。</summary>
        private const int SortingOrder = 30500;

        /// <summary>纸张尺寸，按 1920×1080 参考分辨率。</summary>
        private static readonly Vector2 PaperSize = new Vector2(880f, 640f);

        private static CluePaperView instance;

        private readonly List<InspectableClue> bound = new List<InspectableClue>();

        private CanvasGroup group;
        private TMP_Text titleText;
        private TMP_Text bodyText;
        private TMP_Text hintText;
        private TMP_FontAsset font;

        private bool open;
        private float resumeTimeScale = 1f;
        private int openedFrame = -1;
        private int closedFrame = -1;

        /// <summary>纸张是否开着（UiRouter 用它把 ESC 让出来）。</summary>
        public static bool IsOpen => instance != null && instance.open;

        /// <summary>这一帧刚关闭（同帧 ESC 不能再触发暂停）。</summary>
        public static bool ClosedThisFrame => instance != null && instance.closedFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (instance != null)
            {
                return;
            }

            var go = new GameObject("[D225 CluePaperView]");
            go.AddComponent<CluePaperView>();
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
            if (instance == this)
            {
                instance = null;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // 极少数情况下纸张开着就切了场景（比如脚本强制切区），这里收掉，
            // 否则 timeScale 会一直被压在 0，玩家在新场景里动不了。
            Close();

            // 旧场景的线索对象已经销毁，订阅必须重挂，否则新场景里的便签点了没反应
            Unbind();
            StartCoroutine(BindNextFrame());
        }

        private IEnumerator BindNextFrame()
        {
            // 等两帧：流程层会在场景加载后建界面、摆玩家，线索对象此时才稳定
            yield return null;
            yield return null;
            Bind();
        }

        private void Bind()
        {
            Unbind();

            InspectableClue[] clues = FindObjectsByType<InspectableClue>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < clues.Length; i++)
            {
                if (clues[i] == null)
                {
                    continue;
                }

                clues[i].Inspected += OnInspected;
                bound.Add(clues[i]);
            }
        }

        private void Unbind()
        {
            for (int i = 0; i < bound.Count; i++)
            {
                if (bound[i] != null)
                {
                    bound[i].Inspected -= OnInspected;
                }
            }

            bound.Clear();
        }

        private void OnInspected(ItemData clue)
        {
            if (clue == null)
            {
                return;
            }

            Show(clue.DisplayName, clue.Description);
        }

        /// <summary>打开纸张。标题与正文都给空字符串时会显示占位文案，便于调试。</summary>
        public static void Show(string title, string body)
        {
            if (instance != null)
            {
                instance.Open(title, body);
            }
        }

        private void Open(string title, string body)
        {
            EnsureBuilt();

            titleText.text = string.IsNullOrWhiteSpace(title) ? "便签" : title;
            bodyText.text = string.IsNullOrWhiteSpace(body) ? "（这张纸上没有写字。）" : body;

            if (!open)
            {
                // 记下原来的 timeScale：在暂停菜单里看便签，关掉之后应该还是暂停
                resumeTimeScale = Time.timeScale;
            }

            open = true;
            openedFrame = Time.frameCount;
            Time.timeScale = 0f;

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
            closedFrame = Time.frameCount;
            Time.timeScale = resumeTimeScale;

            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        private void Update()
        {
            if (!open || Time.frameCount == openedFrame)
            {
                // 打开的那一帧不处理：调查用的是 E 键，同帧还会带着一次按下
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(0))
            {
                Close();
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

            var canvasGo = new GameObject("CluePaperCanvas", typeof(RectTransform));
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

            // 全屏压暗
            RectTransform dim = NewRect("Dim", canvasGo.transform);
            Stretch(dim);
            Image dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.72f);
            dimImage.raycastTarget = true;

            // 纸后面的投影：先建，渲染在纸下面
            RectTransform shadow = NewRect("PaperShadow", canvasGo.transform);
            Center(shadow, PaperSize);
            shadow.anchoredPosition = new Vector2(14f, -18f);
            shadow.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            Image shadowImage = shadow.gameObject.AddComponent<Image>();
            shadowImage.color = new Color(0f, 0f, 0f, 0.28f);
            shadowImage.raycastTarget = false;

            RectTransform paper = NewRect("Paper", canvasGo.transform);
            Center(paper, PaperSize);
            paper.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            Image paperImage = paper.gameObject.AddComponent<Image>();
            paperImage.color = new Color(0.96f, 0.93f, 0.86f, 1f);
            paperImage.raycastTarget = true;

            // 纸面上沿一道细边，避免纯色块显得太假
            RectTransform edge = NewRect("Edge", paper);
            edge.anchorMin = new Vector2(0f, 1f);
            edge.anchorMax = new Vector2(1f, 1f);
            edge.pivot = new Vector2(0.5f, 1f);
            edge.sizeDelta = new Vector2(0f, 6f);
            edge.anchoredPosition = Vector2.zero;
            Image edgeImage = edge.gameObject.AddComponent<Image>();
            edgeImage.color = new Color(0.62f, 0.55f, 0.44f, 0.55f);
            edgeImage.raycastTarget = false;

            // 标题
            titleText = NewText("Title", paper, 46f, new Color(0.24f, 0.18f, 0.14f));
            titleText.fontStyle = FontStyles.Bold;

            // 分隔线
            RectTransform line = NewRect("Rule", paper);
            line.anchorMin = new Vector2(0f, 1f);
            line.anchorMax = new Vector2(1f, 1f);
            line.pivot = new Vector2(0.5f, 1f);
            line.sizeDelta = new Vector2(-140f, 3f);
            line.anchoredPosition = new Vector2(0f, -132f);
            Image lineImage = line.gameObject.AddComponent<Image>();
            lineImage.color = new Color(0.42f, 0.34f, 0.26f, 0.45f);
            lineImage.raycastTarget = false;

            // 正文
            bodyText = NewText("Body", paper, 34f, new Color(0.22f, 0.19f, 0.16f));
            bodyText.lineSpacing = 14f;

            // 底部提示
            hintText = NewText("Hint", paper, 24f, new Color(0.45f, 0.40f, 0.35f));
            hintText.text = "按 ESC 或点一下关闭";
            hintText.alignment = TextAlignmentOptions.Bottom;
            hintText.raycastTarget = false;
        }

        private TMP_Text NewText(string name, Transform parent, float size, Color color)
        {
            RectTransform rt = NewRect(name, parent);

            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);

            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.raycastTarget = false;

            // 横向 sizeDelta -120 = 纸张左右各留 60 的内边距；纵向位置按用途区分
            switch (name)
            {
                case "Title":
                    rt.sizeDelta = new Vector2(-120f, 70f);
                    rt.anchoredPosition = new Vector2(0f, -54f);
                    break;

                case "Body":
                    rt.sizeDelta = new Vector2(-120f, 400f);
                    rt.anchoredPosition = new Vector2(0f, -156f);
                    break;

                case "Hint":
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(1f, 0f);
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.sizeDelta = new Vector2(-120f, 34f);
                    rt.anchoredPosition = new Vector2(0f, 34f);
                    break;
            }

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

        /// <summary>
        /// 拿项目里的中文字体。TMP 的默认字体是 LiberationSans（没有汉字），
        /// 直接用会整篇方块，所以从已经加载的界面文字里借一份带 CJK 的字体。
        /// </summary>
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
