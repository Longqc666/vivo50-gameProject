using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using D225.Interact;
using D225.UI;
using Debug = UnityEngine.Debug;

namespace D225.UI.EditorTools
{
    /// <summary>
    /// 播放模式下的背包截图：编辑器里 TMP 不会在非播放模式完整生成字形，
    /// 所以真正检查排版要走一次 Play。批处理调用 Begin()，进 Play 后自动布景、截图、退出。
    /// 正常在编辑器里用菜单也能跑：截完只退出 Play，不会关编辑器。
    /// </summary>
    public static class D225BackpackPlayPreview
    {
        private const string PendingKey = "D225.BackpackPreview.Pending";
        private const string CanvasPath = "Assets/Prefabs/UI/D225_Canvas.prefab";
        private const int Width = 1920;
        private const int Height = 1080;

        [MenuItem("D225/界面/截取背包界面预览（Play Mode）", false, 213)]
        public static void Begin()
        {
            SessionState.SetBool(PendingKey, true);
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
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
            GameObject runner = new GameObject("D225BackpackPreviewRunner");
            Object.DontDestroyOnLoad(runner);
            runner.AddComponent<PreviewRunner>();
        }

        private sealed class PreviewRunner : MonoBehaviour
        {
            private IEnumerator Start()
            {
                Application.runInBackground = true;

                string outputDir = Path.Combine(
                    Directory.GetParent(Application.dataPath).Parent.FullName,
                    "预览截图");
                Directory.CreateDirectory(outputDir);

                GameObject cameraGo = new GameObject("BackpackPreviewCamera", typeof(Camera));
                Camera camera = cameraGo.GetComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 1f);
                camera.orthographic = true;
                camera.orthographicSize = 5.4f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 100f;
                camera.cullingMask = ~0;
                camera.transform.position = new Vector3(0f, 0f, -10f);

                GameObject canvas = (GameObject)Instantiate(
                    AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPath));
                Canvas component = canvas.GetComponent<Canvas>();
                component.renderMode = RenderMode.ScreenSpaceCamera;
                component.worldCamera = camera;
                component.planeDistance = 5f;
                component.sortingOrder = 10;

                CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(Width, Height);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                GameObject player = new GameObject("PreviewPlayer");
                Inventory inventory = player.AddComponent<Inventory>();
                inventory.ConfigureStartingItems(new[]
                {
                    LoadItem("Assets/Data/Items/D225_Item_Flashlight.asset"),
                    LoadItem("Assets/Data/Items/D225_Item_Fuse.asset"),
                    LoadItem("Assets/Data/Items/D225_Item_StairKey.asset")
                });
                inventory.AddClue(LoadItem("Assets/Data/Items/D225_Clue_DormNote.asset"), out _);
                inventory.AddClue(LoadItem("Assets/Data/Items/D225_Clue_Bulletin.asset"), out _);

                // 等两帧：Awake/Start 完成，VerticalLayoutGroup 与 TMP 把网格生成出来。
                yield return null;
                yield return null;

                BackpackPanel panel = canvas.GetComponentInChildren<BackpackPanel>(true);
                panel.Open();
                Canvas.ForceUpdateCanvases();
                yield return null;
                yield return null;

                RenderTexture target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = target;
                camera.Render();
                Save(target, Path.Combine(outputDir, "背包界面-物品页.png"));

                panel.SendMessage("ShowCluesTab", SendMessageOptions.DontRequireReceiver);
                Canvas.ForceUpdateCanvases();
                yield return null;
                camera.Render();
                Save(target, Path.Combine(outputDir, "背包界面-线索页.png"));

                panel.Close();

                target.Release();
                Destroy(target);
                Destroy(canvas);
                Destroy(player);
                Destroy(cameraGo);

                Debug.Log("[D225] 播放模式背包预览已输出到 " + outputDir);

                if (Application.isBatchMode)
                {
                    // 批处理里 EditorApplication.Exit 在 Play 模式中会卡住收尾，直接结束进程。
                    Process.GetCurrentProcess().Kill();
                    yield break;
                }

                EditorApplication.ExitPlaymode();
            }

            private static ItemData LoadItem(string path)
            {
                return AssetDatabase.LoadAssetAtPath<ItemData>(path);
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
                Destroy(texture);
            }

        }
    }
}
