using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using D225.Audio;

namespace D225.UI
{
    /// <summary>
    /// 换场过渡：全屏黑幕「淡出 → 异步加载 → 淡入」，并在推门时播开门声。
    ///
    /// 之前 <see cref="D225.Interact.SceneDoor"/> 里是 SceneManager.LoadScene 同步加载，
    /// 一帧就换完，观感像瞬移；这里把那一行换成 <see cref="Load"/> 就有真正的过场。
    ///
    /// 自带实例（RuntimeInitializeOnLoadMethod），不依赖场景，也不占场景里的对象；
    /// 遮罩 sortingOrder 高于所有界面，所以流程界面、结束页都会被它盖住。
    /// </summary>
    [AddComponentMenu("D225/UI/换场过渡 (SceneTransitioner)")]
    [DisallowMultipleComponent]
    public sealed class SceneTransitioner : MonoBehaviour
    {
        /// <summary>画面变黑的时长。太短会像闪一下，太长会让玩家等。</summary>
        public const float FadeOutSeconds = 0.35f;

        /// <summary>新场景亮起来的时长，比淡出略长，进入感更缓。</summary>
        public const float FadeInSeconds = 0.50f;

        /// <summary>推门音效的键名，对应 Assets/Resources/D225_SfxLibrary.asset 里的条目。</summary>
        public const string DoorSfxKey = "world.door";

        private static SceneTransitioner instance;

        private CanvasGroup curtain;
        private bool busy;

        /// <summary>正在换场（淡出/加载/淡入期间为 true）。</summary>
        public static bool IsBusy => instance != null && instance.busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (instance != null)
            {
                return;
            }

            var go = new GameObject("[D225 SceneTransitioner]");
            go.AddComponent<SceneTransitioner>();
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
            BuildCurtain();
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        /// <summary>
        /// 带过场地切场景。门、边界、任何「要换场景」的地方都可以调这里。
        /// 找不到过渡实例时（例如在编辑器里单独跑测试）退回直接加载，不会卡住流程。
        /// </summary>
        public static void Load(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                Debug.LogError("[D225] 换场失败：场景名为空。");
                return;
            }

            if (instance == null)
            {
                SceneManager.LoadScene(sceneName);
                return;
            }

            if (instance.busy)
            {
                // 淡出过程中重复触发（连按 E、门触发区重叠）直接忽略，避免叠两次加载
                return;
            }

            instance.StartCoroutine(instance.LoadRoutine(sceneName));
        }

        /// <summary>
        /// 给流程层（GameManager → IGameFlowView）用的淡入淡出入口。
        /// 场景里的 UI_Canvas 没配转场黑幕时，<see cref="UiRouter"/> 会转到这里，
        /// 否则区域之间的切换会静默跳过过渡，看起来同样像瞬移。
        /// </summary>
        public static IEnumerator FadeTo(float target, float seconds)
        {
            if (instance == null)
            {
                yield break;
            }

            float from = instance.curtain != null ? instance.curtain.alpha : 0f;
            yield return instance.Fade(from, target, seconds);
        }

        /// <summary>给流程层用：立刻把黑幕设到指定透明度（加载前拉满，避免露出空白画面）。</summary>
        public static void SetInstant(float alpha)
        {
            if (instance != null)
            {
                instance.SetAlpha(alpha);
            }
        }

        private IEnumerator LoadRoutine(string sceneName)
        {
            busy = true;

            // 先响开门声：推门这个动作发生在画面变黑之前，声音不能被黑屏吞掉
            AudioManager.Play(DoorSfxKey);

            yield return Fade(0f, 1f, FadeOutSeconds);

            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (load == null)
            {
                Debug.LogError("[D225] 换场失败：场景「" + sceneName + "」不在 Build Settings 里。");
                yield return Fade(1f, 0f, FadeInSeconds);
                busy = false;
                yield break;
            }

            while (!load.isDone)
            {
                yield return null;
            }

            // 等一帧，让新场景的 Awake/OnEnable 和流程层的落位都跑完，再亮画面
            yield return null;

            yield return Fade(1f, 0f, FadeInSeconds);

            busy = false;
        }

        /// <summary>
        /// 用 unscaledDeltaTime：换场期间即便 Time.timeScale 被流程层设成 0，黑幕也照样走。
        /// </summary>
        private IEnumerator Fade(float from, float to, float seconds)
        {
            if (curtain == null || seconds <= 0f)
            {
                SetAlpha(to);
                yield break;
            }

            curtain.blocksRaycasts = true;
            float elapsed = 0f;

            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                SetAlpha(Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / seconds)));
                yield return null;
            }

            SetAlpha(to);
        }

        private void SetAlpha(float value)
        {
            if (curtain == null)
            {
                return;
            }

            curtain.alpha = Mathf.Clamp01(value);
            // 全黑时才吃点击，半透明阶段不挡住界面上的按钮
            curtain.blocksRaycasts = curtain.alpha > 0.01f;
        }

        private void BuildCurtain()
        {
            var canvasGo = new GameObject("CurtainCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;   // 盖住 HUD、菜单、结束页
            canvasGo.AddComponent<GraphicRaycaster>();

            curtain = canvasGo.AddComponent<CanvasGroup>();
            curtain.alpha = 0f;
            curtain.blocksRaycasts = false;
            curtain.interactable = false;

            var imageGo = new GameObject("Black", typeof(RectTransform));
            imageGo.transform.SetParent(canvasGo.transform, false);

            var rect = (RectTransform)imageGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = imageGo.AddComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
        }
    }
}
