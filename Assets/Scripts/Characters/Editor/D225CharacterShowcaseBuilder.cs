using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using D225.Characters;

namespace D225.Characters.Editor
{
    /// <summary>
    /// 生成角色帧展示场景，用来在一屏里核对主角/鬼怪的帧是否统一（身高、脚底线、朝向）。
    /// 场景本身不参与正式关卡，仅作验收与录屏素材。
    ///
    /// 命令行：
    /// Unity.exe -batchmode -projectPath . -executeMethod D225.Characters.Editor.D225CharacterShowcaseBuilder.BuildAll -quit
    /// </summary>
    public static class D225CharacterShowcaseBuilder
    {
        public const string ScenePath = "Assets/Scenes/D225_CharacterShowcase.unity";
        private const string WhiteSpritePath = "Assets/Art/Placeholder/D225_WhiteSquare.png";
        private const float GroundY = 0f;

        [MenuItem("D225/角色/生成角色帧展示场景")]
        public static void BuildFromMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog(
                "D225 角色展示场景",
                "已生成：\n" + ScenePath + "\n\n按 Play 看帧动画，编辑模式下只显示每组的首帧。",
                "好");
        }

        /// <summary>重建展示场景并输出两组帧的对照截图。</summary>
        public static void BuildAll()
        {
            D225CharacterArtSetup.BuildAll();

            CharacterFrameSet player = AssetDatabase.LoadAssetAtPath<CharacterFrameSet>(
                D225CharacterArtSetup.PlayerFrameSetPath);
            CharacterFrameSet enemy = AssetDatabase.LoadAssetAtPath<CharacterFrameSet>(
                D225CharacterArtSetup.EnemyFrameSetPath);
            Sprite white = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            if (player == null || enemy == null || white == null)
            {
                throw new MissingReferenceException("角色帧资源或占位白图缺失，先执行 D225/角色/生成角色帧资源");
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera camera = CreateCamera();
            CreateGround(white);

            // 主角：Idle / Walk / Run，按帧宽度留 1.1 格间距
            CreateCharacter("Player_Idle", player, CharacterPose.Idle, -4.2f, 10);
            CreateCharacter("Player_Walk", player, CharacterPose.Walk, -3.0f, 10);
            CreateCharacter("Player_Run", player, CharacterPose.Run, -1.7f, 10);

            // 鬼怪：Idle / Walk / Chase / Lunge，鬼怪更高更宽，间距 1.5
            CreateCharacter("Enemy_Idle", enemy, CharacterPose.Idle, 1.5f, 10);
            CreateCharacter("Enemy_Walk", enemy, CharacterPose.Walk, 3.0f, 10);
            CreateCharacter("Enemy_Chase", enemy, CharacterPose.Chase, 4.5f, 10);
            CreateCharacter("Enemy_Lunge", enemy, CharacterPose.Lunge, 6.0f, 10);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            RegisterScene();
            Debug.Log("[D225] 已生成角色展示场景 " + ScenePath);
        }

        /// <summary>生成后把两组角色渲染成 PNG，输出到仓库上一级目录（与联调场景预览同一套命名）。</summary>
        public static void CapturePreviews()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Camera camera = Camera.main;
            if (camera == null)
            {
                throw new MissingComponentException("展示场景中没有 Main Camera");
            }

            camera.aspect = 16f / 9f;
            string root = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
            string[] names = { "player_frames", "enemy_frames" };
            float[] centers = { -2.9f, 3.7f };

            RenderTexture target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            for (int i = 0; i < names.Length; i++)
            {
                camera.transform.position = new Vector3(centers[i], 1.25f, -10f);
                camera.targetTexture = target;
                camera.Render();

                RenderTexture.active = target;
                Texture2D texture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0f, 0f, 1920f, 1080f), 0, 0);
                texture.Apply();
                File.WriteAllBytes(Path.Combine(root, "_preview_" + names[i] + ".png"), texture.EncodeToPNG());

                Object.DestroyImmediate(texture);
                camera.targetTexture = null;
                RenderTexture.active = null;
            }

            Object.DestroyImmediate(target);
            Debug.Log("[D225] 角色帧预览图已输出到 " + root);
        }

        /// <summary>一次生成展示场景并输出对照图（批处理入口）。</summary>
        public static void BuildAllWithPreviews()
        {
            BuildAll();
            CapturePreviews();
        }

        private static Camera CreateCamera()
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.position = new Vector3(-2.9f, 1.25f, -10f);

            Camera camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 1.9f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.06f, 0.07f, 0.08f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            go.AddComponent<AudioListener>();
            return camera;
        }

        private static void CreateGround(Sprite white)
        {
            GameObject go = new GameObject("Ground");
            go.transform.position = new Vector3(1f, GroundY - 0.05f, 0f);
            // 白图 32px @100PPU = 0.32 格，拉长到整屏宽
            go.transform.localScale = new Vector3(48f, 0.3f, 1f);

            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = white;
            renderer.color = new Color(0.24f, 0.27f, 0.3f);
            renderer.sortingOrder = 0;
        }

        private static void CreateCharacter(string name, CharacterFrameSet set, CharacterPose pose, float x, int sortingOrder)
        {
            GameObject go = new GameObject(name);
            go.transform.position = new Vector3(x, GroundY, 0f);

            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;

            // 先把首帧直接写上（场景保存/编辑模式下没有 Update，靠它先把画面撑起来）
            CharacterClip clip = set.Get(pose);
            if (clip != null)
            {
                renderer.sprite = clip.FrameAt(0);
            }

            CharacterSpriteAnimator animator = go.AddComponent<CharacterSpriteAnimator>();
            animator.SetFrameSet(set, pose);
            EditorUtility.SetDirty(renderer);
        }

        private static void RegisterScene()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(entry => entry.path == ScenePath))
            {
                return;
            }

            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
