using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace D225.Flow
{
    internal enum EnemyJumpScare
    {
        FemaleGhost,
        FloorLeader,
        HearingBeast,
        WallCrawler,
        CeilingAmbusher,
        PowerRoomAmbusher,
        ExitWardenFemale,
    }

    /// <summary>
    /// 被抓瞬间的突脸演出：全屏盖一张鬼怪贴脸图，短暂停留后淡出，露出下面的失败页。
    ///
    /// 设计取舍：
    /// · 做成运行时叠加层（自己的 ScreenSpaceOverlay Canvas），不塞进 D225_Canvas，
    ///   这样不用改成员5 的界面预制体，也不受它的层级/遮罩影响；
    /// · 图片走 Resources 加载（把美术图复制一份到 Assets/Resources/UI/），
    ///   免去在预制体里挂序列化引用；
    /// · 全程用 unscaledTime：失败时 timeScale 可能已被压到 0，用普通时间会卡住不动。
    ///
    /// 抓捕结算成功后播放对应鬼怪的突脸，淡出后露出失败界面。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("D225/流程/突脸演出 (JumpScareOverlay)")]
    public sealed class JumpScareOverlay : MonoBehaviour
    {
        /// <summary>Resources 下的相对路径（不带扩展名）。</summary>
        private const string ResourcePath = "UI/D225_UI_JumpScare";

        private const float FadeInSeconds = 0.06f;
        private const float HoldSeconds = 0.8f;
        private const float FadeOutSeconds = 0.30f;

        /// <summary>叠在界面之上，但别高到遮蔽调试用的系统提示。</summary>
        private const int SortingOrder = 5000;

        private static JumpScareOverlay instance;
        private static readonly Dictionary<EnemyJumpScare, Sprite> Frames = new Dictionary<EnemyJumpScare, Sprite>();

        private CanvasGroup group;
        private Image image;
        private Coroutine routine;
        private bool playing;

        /// <summary>正在播突脸（流程/测试可据此跳过重复触发）。</summary>
        public static bool IsPlaying => instance != null && instance.playing;

        /// <summary>
        /// 播一次突脸。缺图或缺组件时返回 false 并只警告一次，不影响失败流程本身。
        /// </summary>
        public static bool Play() => Play(EnemyJumpScare.FemaleGhost);

        internal static bool Play(EnemyJumpScare enemy)
        {
            if (instance != null && instance.playing)
            {
                return true;
            }

            Sprite frame = LoadFrame(enemy);
            if (frame == null)
            {
                return false;
            }

            JumpScareOverlay overlay = Ensure();
            if (overlay == null)
            {
                return false;
            }

            overlay.PlayInternal(frame);
            Debug.Log($"[D225] 突脸：开始播放（{FadeInSeconds:0.00}s 切入 → {HoldSeconds:0.00}s 停留 → {FadeOutSeconds:0.00}s 淡出）。", overlay);
            return true;
        }

        private static Sprite LoadFrame(EnemyJumpScare enemy)
        {
            if (!Frames.TryGetValue(enemy, out Sprite frame))
            {
                string path = enemy == EnemyJumpScare.FemaleGhost ? ResourcePath : ResourcePath + "_" + enemy;
                frame = Resources.Load<Sprite>(path);
                Frames.Add(enemy, frame);
                if (frame == null) Debug.LogWarning("[D225] 缺少突脸图 Resources/" + path + ".png。");
            }

            return frame != null || enemy == EnemyJumpScare.FemaleGhost ? frame : LoadFrame(EnemyJumpScare.FemaleGhost);
        }

        private static JumpScareOverlay Ensure()
        {
            if (instance != null)
            {
                return instance;
            }

            var root = new GameObject("[D225 JumpScare]");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<JumpScareOverlay>();
            instance.Build();
            return instance;
        }

        private void Build()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            canvasGo.AddComponent<CanvasScaler>();
            // 突脸图按屏幕铺满即可，不需要跟随分辨率缩放
            canvasGo.AddComponent<GraphicRaycaster>();

            group = canvasGo.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            var imageGo = new GameObject("Frame");
            imageGo.transform.SetParent(canvasGo.transform, false);
            image = imageGo.AddComponent<Image>();
            image.raycastTarget = false;
            image.preserveAspect = false;

            RectTransform rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void PlayInternal(Sprite frame)
        {
            image.sprite = frame;

            if (routine != null)
            {
                StopCoroutine(routine);
            }

            routine = StartCoroutine(PlayRoutine());
        }

        private IEnumerator PlayRoutine()
        {
            playing = true;
            group.blocksRaycasts = true;

            // 切入：几乎没有过渡，突出"突然贴脸"
            float t = 0f;
            while (t < FadeInSeconds)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Clamp01(t / FadeInSeconds);
                yield return null;
            }

            group.alpha = 1f;

            // 停留：让玩家看清那张脸
            t = 0f;
            while (t < HoldSeconds)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            // 淡出：露出下面的失败页
            float from = group.alpha;
            t = 0f;
            while (t < FadeOutSeconds)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, 0f, t / FadeOutSeconds);
                yield return null;
            }

            group.alpha = 0f;
            group.blocksRaycasts = false;
            playing = false;
            image.sprite = null;
            routine = null;
            Debug.Log("[D225] 突脸：播放结束。", this);
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }
    }
}
