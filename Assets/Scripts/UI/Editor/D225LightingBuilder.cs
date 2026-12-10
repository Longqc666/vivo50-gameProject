using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using D225.UI;

namespace D225.UI.EditorTools
{
    /// <summary>
    /// 一键给场景加 2D 全局光：建 Light2D（Global）+ 挂 LightDirector + 填好三段预设。
    /// 菜单在 D225 → 灯光 下面。可以重复运行：已有的光只校正参数，不会重复建。
    ///
    /// 为什么需要这一步：URP 2D 里「没有灯」并不等于「看不清」，而是会退回全亮的默认状态，
    /// 所以光没加的时候画面看起来完全正常，很容易以为灯光已经生效了。
    /// </summary>
    public static class D225LightingBuilder
    {
        private const string LightingRootName = "--- Lighting ---";
        private const string GlobalLightName = "全局光 Global Light 2D";

        // 三段预设：停电 / 供电 / 警报。数值来自策划案 10，之前已经确认过。
        private static readonly Color32[] PresetColors =
        {
            new Color32(0x1B, 0x24, 0x30, 255), // 停电：冷蓝灰
            new Color32(0x2E, 0x3A, 0x45, 255), // 供电：稍亮
            new Color32(0x3A, 0x2A, 0x28, 255)  // 警报：偏暖偏硬
        };

        private static readonly float[] PresetIntensities = { 0.256f, 0.503f, 0.359f };
        private static readonly float[] PresetFlicker = { 0f, 0f, 0.06f };

        private static readonly string[] LevelScenes =
        {
            "Assets/Scenes/Scene_A_Dorm.unity",
            "Assets/Scenes/Scene_B_Corridor.unity",
            "Assets/Scenes/Scene_C_Hall.unity",
            // 三间邻室 + 设备间：由关卡生成器一并产出，光源要和主关卡一致，
            // 否则进了 224 这类小房间会突然变亮，跟外面断层
            "Assets/Scenes/Scene_Room_222.unity",
            "Assets/Scenes/Scene_Room_224.unity",
            "Assets/Scenes/Scene_Room_226.unity",
            "Assets/Scenes/Scene_Room_227.unity",
            "Assets/Scenes/Scene_Room_Utility.unity"
        };

        // ---------------------------------------------------------------- 当前场景

        [MenuItem("D225/灯光/1. 给当前场景加全局光", false, 100)]
        public static void BuildInCurrentScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("先退出播放模式", "播放模式下改场景不会保存，先点一下停止再运行。", "好");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("场景还没保存", "当前场景没有保存到磁盘，先按 Ctrl+S 存一下再运行。", "好");
                return;
            }

            bool created = ApplyToScene();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            string hint = created ? "全局光已建好并保存。" : "全局光已经存在，参数已按预设校正并保存。";
            EditorUtility.DisplayDialog(
                "灯光接好了",
                hint + "\n\n现在点播放，画面应该会立刻变暗、变冷 —— 这就是灯生效了。\n" +
                "如果画面一点变化都没有，跑一下 D225 → 灯光 → 3. 检查为什么灯不亮。",
                "知道了");
        }

        // ---------------------------------------------------------------- 批量

        [MenuItem("D225/灯光/2. 给全部关卡场景都加", false, 101)]
        public static void BuildInAllLevels()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("先退出播放模式", "播放模式下改场景不会保存。", "好");
                return;
            }

            if (!EditorUtility.DisplayDialog(
                    "会改动全部关卡场景",
                    "将依次打开并保存：\n" + string.Join("\n", LevelScenes) +
                    "\n\n这些场景是关卡搭建的资产，改动会进 git。" +
                    "如果成员3 也在改这些场景，建议先用「1. 给当前场景加全局光」逐个确认。\n\n继续吗？",
                    "继续", "取消"))
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string originalScene = SceneManager.GetActiveScene().path;
            int touched = 0;
            var missing = new StringBuilder();

            foreach (string path in LevelScenes)
            {
                if (!System.IO.File.Exists(path))
                {
                    missing.AppendLine(path);
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                ApplyToScene();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                touched++;
            }

            // 回到用户原来在编辑的场景，别把人扔在别的关卡里
            if (!string.IsNullOrEmpty(originalScene) && System.IO.File.Exists(originalScene))
            {
                EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
            }

            string msg = "处理了 " + touched + " 个场景，全局光和灯光导演都已接好。";
            if (missing.Length > 0)
            {
                msg += "\n\n没找到：\n" + missing;
            }

            EditorUtility.DisplayDialog("批量完成", msg, "好");
        }

        // ---------------------------------------------------------------- 诊断

        [MenuItem("D225/灯光/3. 检查为什么灯不亮", false, 102)]
        public static void Diagnose()
        {
            var report = new StringBuilder();

            // 1) 渲染管线是不是 URP 2D
            RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null)
            {
                report.AppendLine("✗ 当前用的是内置管线（Built-in），2D 灯光完全不起作用。");
            }
            else
            {
                string rendererName = "未知";
                var so = new SerializedObject(rp);
                SerializedProperty list = so.FindProperty("m_RendererDataList");
                if (list != null && list.arraySize > 0)
                {
                    Object data = list.GetArrayElementAtIndex(0).objectReferenceValue;
                    if (data != null)
                    {
                        rendererName = data.GetType().Name;
                    }
                }

                bool is2D = rendererName.Contains("Renderer2D");
                report.AppendLine((is2D ? "✓ " : "✗ ") + "渲染管线：" + rp.name + " / 渲染器：" + rendererName +
                                  (is2D ? "（2D，正常）" : "（不是 2D 渲染器，Light2D 不会生效）"));
            }

            // 2) 场景里有没有 Light2D
            Light2D[] lights = Object.FindObjectsOfType<Light2D>(true);
            int globalCount = 0;
            foreach (Light2D l in lights)
            {
                if (l.lightType == Light2D.LightType.Global)
                {
                    globalCount++;
                }
            }

            if (globalCount == 0)
            {
                report.AppendLine("✗ 当前场景没有 Global Light 2D，这就是灯没生效的原因。");
            }
            else
            {
                report.AppendLine("✓ 当前场景有 " + globalCount + " 个全局光，共 " + lights.Length + " 个 Light2D。");
                foreach (Light2D l in lights)
                {
                    report.AppendLine("    · " + l.gameObject.name + "  type=" + l.lightType +
                                      "  intensity=" + l.intensity.ToString("0.000") +
                                      "  blendStyle=" + l.blendStyleIndex +
                                      "  enabled=" + l.enabled);
                }
            }

            // 3) 灯光导演有没有接上引用
            LightDirector director = Object.FindObjectOfType<LightDirector>(true);
            if (director == null)
            {
                report.AppendLine("✗ 场景里没有 LightDirector，灯不会随剧情切状态。");
            }
            else
            {
                report.AppendLine("✓ 灯光导演在 " + director.gameObject.name + " 上。");
            }

            // 4) 精灵材质必须是受光材质，否则再亮也不受影响
            SpriteRenderer[] sprites = Object.FindObjectsOfType<SpriteRenderer>(true);
            int lit = 0;
            int unlit = 0;
            foreach (SpriteRenderer sr in sprites)
            {
                if (sr.sharedMaterial == null || sr.sharedMaterial.shader == null)
                {
                    unlit++;
                    continue;
                }

                string shaderName = sr.sharedMaterial.shader.name;
                if (shaderName.Contains("Sprite-Lit") || shaderName.Contains("Lit-Default") ||
                    shaderName.Contains("Sprites/Lit"))
                {
                    lit++;
                }
                else
                {
                    unlit++;
                }
            }

            report.AppendLine("精灵材质：受光 " + lit + " 个，不受光 " + unlit + " 个（共 " + sprites.Length + " 个）。");
            if (lit == 0 && sprites.Length > 0)
            {
                report.AppendLine("✗ 没有任何精灵使用受光材质，灯光不会影响画面。把材质的 Shader 换成 Sprite-Lit-Default。");
            }
            else if (unlit > 0)
            {
                report.AppendLine("  （不受光的那些在灯光下不会有明暗变化，多半是 UI 或特效，一般无所谓）");
            }

            Debug.Log("[D225 灯光诊断]\n" + report);
            EditorUtility.DisplayDialog(
                "灯光诊断（详细内容在 Console）",
                report.Length > 1200 ? report.ToString(0, 1200) + "\n..." : report.ToString(),
                "好");
        }

        // ---------------------------------------------------------------- 核心

        /// <summary>
        /// 给当前打开的场景加光。返回 true 表示这次是新建的。
        ///
        /// 公开给关卡生成器（D225LevelBuilder）调用：关卡场景是脚本「重建」出来的，
        /// 手动在场景里加的灯每次重建都会被覆盖掉，所以建灯这步必须挂在生成流程里。
        /// 本方法不弹窗、不保存场景，由调用方统一 MarkSceneDirty / SaveScene。
        /// </summary>
        public static bool ApplyToScene()
        {
            GameObject root = FindRoot(LightingRootName);
            bool createdRoot = false;
            if (root == null)
            {
                root = new GameObject(LightingRootName);
                root.transform.position = Vector3.zero;
                Undo.RegisterCreatedObjectUndo(root, "创建灯光根节点");
                createdRoot = true;
            }

            Light2D light = FindGlobalLight(root);
            bool createdLight = false;
            if (light == null)
            {
                var lightGo = new GameObject(GlobalLightName);
                lightGo.transform.SetParent(root.transform, false);
                light = lightGo.AddComponent<Light2D>();
                createdLight = true;
            }

            ConfigureLight(light);

            LightDirector director = root.GetComponent<LightDirector>();
            if (director == null)
            {
                director = root.AddComponent<LightDirector>();
            }

            ConfigureDirector(director, light);

            EditorUtility.SetDirty(root);
            EditorUtility.SetDirty(light);
            EditorUtility.SetDirty(director);

            Debug.Log("[D225] 灯光已接好：" + root.name + " / " + light.name +
                      "，预设 停电/供电/警报 已填。");
            return createdRoot || createdLight;
        }

        private static GameObject FindRoot(string name)
        {
            foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name == name)
                {
                    return go;
                }
            }

            return null;
        }

        private static Light2D FindGlobalLight(GameObject root)
        {
            // 名字可能被手动改过，所以按类型找，不认名字。
            // 先在整场景里找：万一成员3 自己加过一盏全局光，直接复用，
            // 不然两盏全局光叠在一起，画面会暗到发黑。
            foreach (Light2D l in Object.FindObjectsOfType<Light2D>(true))
            {
                if (l.lightType == Light2D.LightType.Global)
                {
                    return l;
                }
            }

            // 退一步：自己 root 下已经有灯但类型不对（比如之前建成了点光），直接拿来改正
            Light2D[] children = root.GetComponentsInChildren<Light2D>(true);
            return children.Length > 0 ? children[0] : null;
        }

        private static void ConfigureLight(Light2D light)
        {
            var so = new SerializedObject(light);

            // Global = 4，铺满整个屏幕、跟着镜头走，不需要摆位置
            SetEnum(so, "m_LightType", (int)Light2D.LightType.Global);
            SetColor(so, "m_Color", PresetColors[0]);
            SetFloat(so, "m_Intensity", PresetIntensities[0]);

            // 0 = Multiply（乘法混色）。全局光必须用乘法，用 Additive 会把画面越照越白。
            SetInt(so, "m_BlendStyleIndex", 0);

            SetBool(so, "m_LightVolumeIntensityEnabled", false);
            SetBool(so, "m_ShadowIntensityEnabled", false);
            SetInt(so, "m_LightOrder", 0);

            // 必须显式告诉这盏灯照哪些 Sorting Layer，否则可能一个都不照
            SerializedProperty layers = so.FindProperty("m_ApplyToSortingLayers");
            if (layers != null)
            {
                SortingLayer[] all = SortingLayer.layers;
                layers.arraySize = all.Length;
                for (int i = 0; i < all.Length; i++)
                {
                    layers.GetArrayElementAtIndex(i).intValue = all[i].id;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureDirector(LightDirector director, Light2D light)
        {
            var so = new SerializedObject(director);

            SerializedProperty lightProp = so.FindProperty("globalLight");
            if (lightProp != null)
            {
                lightProp.objectReferenceValue = light;
            }

            SetFloat(so, "transitionSeconds", 1.2f);
            SetFloat(so, "minimumIntensity", 0.15f);
            SetBool(so, "followQuestFlags", true);

            SerializedProperty presets = so.FindProperty("presets");
            if (presets != null)
            {
                presets.arraySize = PresetColors.Length;
                for (int i = 0; i < PresetColors.Length; i++)
                {
                    SerializedProperty e = presets.GetArrayElementAtIndex(i);
                    SetRelativeColor(e, "color", PresetColors[i]);
                    SetRelativeFloat(e, "intensity", PresetIntensities[i]);
                    SetRelativeFloat(e, "flicker", PresetFlicker[i]);
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- 序列化小工具

        private static void SetEnum(SerializedObject so, string name, int value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null)
            {
                p.enumValueIndex = value;
            }
        }

        private static void SetInt(SerializedObject so, string name, int value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null)
            {
                p.intValue = value;
            }
        }

        private static void SetFloat(SerializedObject so, string name, float value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null)
            {
                p.floatValue = value;
            }
        }

        private static void SetBool(SerializedObject so, string name, bool value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null)
            {
                p.boolValue = value;
            }
        }

        private static void SetColor(SerializedObject so, string name, Color32 value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null)
            {
                p.colorValue = value;
            }
        }

        private static void SetRelativeFloat(SerializedProperty parent, string name, float value)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null)
            {
                p.floatValue = value;
            }
        }

        private static void SetRelativeColor(SerializedProperty parent, string name, Color32 value)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null)
            {
                p.colorValue = value;
            }
        }
    }
}
