using UnityEditor;
using UnityEngine;
using D225.Characters;

namespace D225.Characters.Editor
{
    /// <summary>
    /// 把正式主角 Prefab（Assets/Prefabs/Player.prefab）从「白方块 + 眼睛」占位换成角色帧美术：
    /// 根节点保留移动/碰撞/交互组件，另挂一个 Visual 子节点，用 CharacterSpriteAnimator 播
    /// D225_PlayerFrames，由 PlayerCharacterVisual 读刚体速度切站立/走/跑。
    ///
    /// 接法与鬼怪 Prefab（D225_Enemy）和联调场景（D225SandboxSceneBuilder.AttachPlayerVisual）一致，
    /// 七个正式场景都是该 Prefab 的实例，改完 Prefab 即全部生效。
    ///
    /// 菜单：D225/角色/主角接入正式美术；命令行：
    /// Unity.exe -batchmode -projectPath . -executeMethod D225.Characters.Editor.D225PlayerPrefabArtSetup.Apply -quit
    /// </summary>
    public static class D225PlayerPrefabArtSetup
    {
        public const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";

        /// <summary>与联调场景、鬼怪一致：角色画在背景与道具之上。</summary>
        public const int VisualSortingOrder = 10;

        /// <summary>走/跑分界：PlayerController 走路 3.0、奔跑 4.7。</summary>
        public const float RunAnimationThreshold = 3.9f;

        /// <summary>碰撞盒：主角世界身高 1.7，pivot 在脚底，盒子从脚底往上长。</summary>
        public static readonly Vector2 ColliderSize =
            new Vector2(0.55f, D225CharacterArtSetup.PlayerWorldHeight);

        /// <summary>主角 Prefab 根节点的固定摆放：整体下移 0.4、放大到 1.6 倍（美术与碰撞盒一起缩放）。</summary>
        public static readonly Vector3 PlayerLocalPosition = new Vector3(0f, -0.4f, 0f);
        public static readonly Vector3 PlayerLocalScale = new Vector3(1.6f, 1.6f, 1f);

        [MenuItem("D225/角色/主角接入正式美术")]
        public static void ApplyFromMenu()
        {
            Apply();
            EditorUtility.DisplayDialog(
                "D225 主角美术",
                "已把 " + PlayerPrefabPath + " 的占位色块换成角色帧，\n"
                + "七个正式场景里的主角会一起更新。",
                "好");
        }

        /// <summary>把主角 Prefab 的 Visual 接上角色帧（可重复执行）。</summary>
        public static void Apply()
        {
            CharacterFrameSet frames = AssetDatabase.LoadAssetAtPath<CharacterFrameSet>(
                D225CharacterArtSetup.PlayerFrameSetPath);
            if (frames == null)
            {
                throw new MissingReferenceException(
                    "缺少主角帧集 " + D225CharacterArtSetup.PlayerFrameSetPath
                    + "，先执行 D225/角色/生成角色帧资源。");
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (root == null)
            {
                throw new MissingReferenceException("读不到主角 Prefab：" + PlayerPrefabPath);
            }

            try
            {
                // 帧是 1.7 世界单位高、pivot 在脚底；根节点按项目约定的整体偏移与缩放摆放
                root.transform.localPosition = PlayerLocalPosition;
                root.transform.localScale = PlayerLocalScale;

                BoxCollider2D box = root.GetComponent<BoxCollider2D>();
                if (box != null)
                {
                    box.size = ColliderSize;
                    box.offset = new Vector2(0f, D225CharacterArtSetup.PlayerWorldHeight * 0.5f);
                }
                else
                {
                    Debug.LogWarning("[D225] 主角 Prefab 没有 BoxCollider2D，碰撞盒未调整。");
                }

                // 关掉占位色块与「眼睛」，但不删组件：场景里可能还留着对它们的引用
                SpriteRenderer placeholder = root.GetComponent<SpriteRenderer>();
                if (placeholder != null)
                {
                    placeholder.enabled = false;
                }

                Transform eye = root.transform.Find("Eye");
                if (eye != null)
                {
                    eye.gameObject.SetActive(false);
                }

                // 旧的 PlayerVisual 每帧把根 SpriteRenderer 涂成绿/青/橙，接了正式美术就没有意义
                foreach (MonoBehaviour behaviour in root.GetComponents<MonoBehaviour>())
                {
                    if (behaviour != null && behaviour.GetType().Name == "PlayerVisual")
                    {
                        behaviour.enabled = false;
                    }
                }

                CharacterSpriteAnimator animator = EnsureVisual(root.transform, frames);
                PlayerCharacterVisual presenter = root.GetComponent<PlayerCharacterVisual>();
                if (presenter == null)
                {
                    presenter = root.AddComponent<PlayerCharacterVisual>();
                }

                presenter.Configure(animator, 0.15f, RunAnimationThreshold);

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                Debug.Log("[D225] 主角 Prefab 已接入正式美术：Visual（" + frames.name
                    + "）+ PlayerCharacterVisual，碰撞盒 " + ColliderSize.x + "×" + ColliderSize.y);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static CharacterSpriteAnimator EnsureVisual(Transform root, CharacterFrameSet frames)
        {
            Transform visual = root.Find("Visual");
            if (visual == null)
            {
                GameObject go = new GameObject("Visual");
                visual = go.transform;
                visual.SetParent(root, false);
            }

            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one;

            SpriteRenderer renderer = visual.GetComponent<SpriteRenderer>();
            if (renderer == null)
            {
                renderer = visual.gameObject.AddComponent<SpriteRenderer>();
            }

            renderer.enabled = true;
            renderer.color = Color.white;
            renderer.sortingOrder = VisualSortingOrder;

            CharacterSpriteAnimator animator = visual.GetComponent<CharacterSpriteAnimator>();
            if (animator == null)
            {
                animator = visual.gameObject.AddComponent<CharacterSpriteAnimator>();
            }

            animator.SetFrameSet(frames, CharacterPose.Idle);
            return animator;
        }
    }
}
