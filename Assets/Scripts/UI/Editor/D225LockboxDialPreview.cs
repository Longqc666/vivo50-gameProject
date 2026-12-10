using System.Collections;
using System.Diagnostics;
using System.IO;
using D225.Interact;
using D225.Quest;
using D225.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

namespace D225.UI.EditorTools
{
    /// <summary>
    /// 密码箱拨盘界面的 Play Mode 预览：编辑器里 TMP 在非播放模式不会完整生成字形，
    /// 所以真正检查排版要走一次 Play。批处理调用 Begin()，进 Play 后自动布景、截图、退出。
    /// 与 <see cref="D225BackpackPlayPreview"/> 同一套做法，只用于验收，不影响正式流程。
    /// </summary>
    public static class D225LockboxDialPreview
    {
        private const string PendingKey = "D225.LockboxDialPreview.Pending";
        private const string KeyItemPath = "Assets/Data/Items/D225_Item_StairKey.asset";
        private const int Width = 1600;
        private const int Height = 900;

        [MenuItem("D225/界面/截取密码箱拨盘预览（Play Mode）", false, 214)]
        public static void Begin()
        {
            SessionState.SetBool(PendingKey, true);
            EditorApplication.delayCall += () =>
            {
                // 打开有 HUD 的房间场景：拨盘界面靠场景里的 TMP 文字借中文字体，
                // 空场景会退回 LiberationSans，预览里全是方块。
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                        "Assets/Scenes/Scene_Room_Utility.unity",
                        UnityEditor.SceneManagement.OpenSceneMode.Single);
                    EditorApplication.EnterPlaymode();
                }
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnPlayModeStart()
        {
            if (!SessionState.GetBool(PendingKey, false))
            {
                return;
            }

            SessionState.SetBool(PendingKey, false);
            GameObject runner = new GameObject("D225LockboxDialPreviewRunner");
            Object.DontDestroyOnLoad(runner);
            runner.AddComponent<PreviewRunner>();
        }

        private sealed class PreviewRunner : MonoBehaviour
        {
            private IEnumerator Start()
            {
                Application.runInBackground = true;

                // 先造好密码箱，再等 LockboxDialView 的场景绑定完成。
                GameObject player = new GameObject("PreviewPlayer");
                Inventory inventory = player.AddComponent<Inventory>();
                inventory.ConfigureStartingItems(new ItemData[0]);

                var boxGo = new GameObject("PreviewLockbox");
                LockboxPuzzle box = boxGo.AddComponent<LockboxPuzzle>();
                ItemData key = AssetDatabase.LoadAssetAtPath<ItemData>(KeyItemPath);
                box.Configure(key, PuzzleFlag.Note2026Read, PuzzleFlag.StairKeyAcquired);

                QuestLog quest = new QuestLog();
                quest.SetFlag(PuzzleFlag.Note2026Read);

                yield return null;
                yield return null;
                yield return null;

                LockboxDialView view = Object.FindObjectOfType<LockboxDialView>(true);
                if (view == null)
                {
                    Debug.LogError("[D225] 预览失败：没有找到 LockboxDialView 单例。");
                    Finish();
                    yield break;
                }

                box.Interact(new InteractionContext(player, inventory, quest));
                yield return null;

                Canvas canvas = view.GetComponentInChildren<Canvas>(true);
                if (canvas == null)
                {
                    Debug.LogError("[D225] 预览失败：拨盘界面没有生成 Canvas。");
                    Finish();
                    yield break;
                }

                GameObject cameraGo = new GameObject("DialPreviewCamera", typeof(Camera));
                Camera camera = cameraGo.GetComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.02f, 0.03f, 0.04f, 1f);
                camera.orthographic = true;
                camera.orthographicSize = 5.4f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 100f;
                camera.cullingMask = ~0;
                camera.transform.position = new Vector3(0f, 0f, -10f);

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 5f;
                canvas.sortingOrder = 100;

                Canvas.ForceUpdateCanvases();
                yield return null;
                yield return null;

                string outputDir = Path.Combine(
                    Directory.GetParent(Application.dataPath).Parent.FullName,
                    "预览截图");
                Directory.CreateDirectory(outputDir);

                RenderTexture target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = target;
                camera.Render();
                Save(target, Path.Combine(outputDir, "密码箱拨盘.png"));

                target.Release();
                Object.Destroy(target);
                Object.Destroy(canvas.gameObject);
                Object.Destroy(boxGo);
                Object.Destroy(player);
                Object.Destroy(cameraGo);

                Debug.Log("[D225] 密码箱拨盘预览已输出到 " + outputDir);
                Finish();
            }

            private static void Save(RenderTexture target, string path)
            {
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = target;
                Texture2D texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                RenderTexture.active = previous;
                Object.Destroy(texture);
            }

            private static void Finish()
            {
                if (Application.isBatchMode)
                {
                    Process.GetCurrentProcess().Kill();
                    return;
                }

                EditorApplication.ExitPlaymode();
            }
        }
    }
}
