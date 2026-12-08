using D225.Interact;
using UnityEditor;
using UnityEngine;

namespace D225.Flashlight.EditorTools
{
    /// <summary>
    /// 把手电组件接进玩家 Prefab。
    ///
    /// 为什么不手改 YAML：Player.prefab 上有十几个组件和子节点，手改 fileID/GUID 很容易把
    /// Prefab 写坏；用 PrefabUtility 加载后 AddComponent 再存回去，Unity 自己负责序列化。
    /// 可重复运行：已经有组件就只补音效和关键参数，不会重复挂。
    ///
    /// 菜单：D225 → 手电筒 → 1. 接入 Player 预制体。
    /// 批处理：-executeMethod D225.Flashlight.EditorTools.D225FlashlightBuilder.Build
    /// </summary>
    public static class D225FlashlightBuilder
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string ToggleClipPath = "Assets/Audio/SFX/ui.flashlight.wav";

        /// <summary>
        /// 批处理入口：先把新音效扫进音效表，再把手电接到玩家 Prefab。
        /// 菜单里也留一份，换音效后点一次即可。
        /// </summary>
        [MenuItem("D225/手电筒/3. 重建音效表并接入", false, 202)]
        public static void RebuildAll()
        {
            D225.Audio.EditorTools.D225SfxBuilder.BuildLibrary();
            Build();
            Validate();
        }

        [MenuItem("D225/手电筒/1. 接入 Player 预制体", false, 200)]
        public static void Build()
        {            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (root == null)
            {
                Debug.LogError("[D225] 打不开 " + PlayerPrefabPath + "，手电没有接上。");
                return;
            }

            try
            {
                Inventory inventory = root.GetComponent<Inventory>();
                if (inventory == null)
                {
                    Debug.LogError("[D225] Player.prefab 上没有 Inventory，手电挂不上（它依赖背包判断有没有拾取）。");
                    return;
                }

                PlayerFlashlight flashlight = root.GetComponent<PlayerFlashlight>();
                bool created = flashlight == null;
                if (created)
                {
                    flashlight = root.AddComponent<PlayerFlashlight>();
                }

                SerializedObject so = new SerializedObject(flashlight);
                SetString(so, "flashlightItemId", PlayerFlashlight.DefaultItemId);
                SetInt(so, "toggleKey", (int)KeyCode.F);

                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ToggleClipPath);
                if (clip != null)
                {
                    SetObject(so, "toggleClip", clip);
                }
                else
                {
                    Debug.LogWarning("[D225] 没找到 " + ToggleClipPath + "，手电开关会没有声音。");
                }

                // 只在新建时写一套光形参数；之后美术/策划在检查器里调过的值不覆盖。
                if (created)
                {
                    SetFloat(so, "lightIntensity", 1.35f);
                    SetFloat(so, "outerRadius", 5f);
                    SetFloat(so, "innerRadius", 0.35f);
                    SetFloat(so, "innerAngle", 26f);
                    SetFloat(so, "outerAngle", 58f);
                    SetFloat(so, "falloffIntensity", 0.45f);
                    SetVector2(so, "shoulderOffset", new Vector2(0.2f, 0.95f));
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                AssetDatabase.SaveAssets();

                Debug.Log("[D225] 手电已接入 Player.prefab（" + (created ? "新建组件" : "补全参数") +
                          "），按键 " + KeyCode.F + "，音效 " + (clip != null ? clip.name : "缺失") + "。");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem("D225/手电筒/2. 检查 Player 预制体接线", false, 201)]
        public static void Validate()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            PlayerFlashlight flashlight = prefab != null ? prefab.GetComponent<PlayerFlashlight>() : null;

            if (flashlight == null)
            {
                Debug.LogError("[D225] Player.prefab 上没有 PlayerFlashlight。");
                return;
            }

            SerializedObject so = new SerializedObject(flashlight);
            Debug.Log("[D225] 手电接线检查：item=" + so.FindProperty("flashlightItemId").stringValue +
                      "，key=" + (KeyCode)so.FindProperty("toggleKey").intValue +
                      "，clip=" + (so.FindProperty("toggleClip").objectReferenceValue != null ? "有" : "缺失"));
        }

        private static void SetString(SerializedObject so, string name, string value)
        {
            SerializedProperty property = so.FindProperty(name);
            if (property != null)
            {
                property.stringValue = value;
            }
        }

        private static void SetInt(SerializedObject so, string name, int value)
        {
            SerializedProperty property = so.FindProperty(name);
            if (property != null)
            {
                property.intValue = value;
            }
        }

        private static void SetFloat(SerializedObject so, string name, float value)
        {
            SerializedProperty property = so.FindProperty(name);
            if (property != null)
            {
                property.floatValue = value;
            }
        }

        private static void SetVector2(SerializedObject so, string name, Vector2 value)
        {
            SerializedProperty property = so.FindProperty(name);
            if (property != null)
            {
                property.vector2Value = value;
            }
        }

        private static void SetObject(SerializedObject so, string name, Object value)
        {
            SerializedProperty property = so.FindProperty(name);
            if (property != null)
            {
                property.objectReferenceValue = value;
            }
        }
    }
}
