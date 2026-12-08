// D225LevelEditorWindow.cs —— 关卡编辑器窗口（2026-12-08）
//
// 目标：不用再手写 D225LevelLayoutData.g.cs 的坐标，在 SceneView 里点/拖就能改关卡数据，
// 改完一键生成场景。数据存在 D225LevelDefinition.asset 里（唯一数据源），生成场景只是产物。
//
// 打开：菜单 D225/关卡编辑器/打开关卡编辑器

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace D225.Level.EditorTools
{
    public sealed class D225LevelEditorWindow : EditorWindow
    {
        const float LeftWidth = 300f;
        const float GroundTopY = -2.24f;

        D225LevelDefinition definition;
        LevelSceneData currentScene;
        LevelEntryData selectedEntry;

        Vector2 sceneScroll;
        Vector2 entryScroll;
        Vector2 inspectorScroll;

        string status = string.Empty;
        bool showHelp = true;

        [MenuItem("D225/关卡编辑器/打开关卡编辑器", priority = 0)]
        public static void Open()
        {
            var window = GetWindow<D225LevelEditorWindow>("D225 关卡编辑器");
            window.minSize = new Vector2(900f, 520f);
            window.Show();
        }

        void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            if (definition == null)
            {
                definition = AssetDatabase.LoadAssetAtPath<D225LevelDefinition>(
                    D225LevelDefinition.DefaultAssetPath);
            }

            if (currentScene == null && definition != null && definition.scenes.Count > 0)
            {
                currentScene = definition.scenes[0];
            }
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
        }

        // ==================================================================== 窗口

        void OnGUI()
        {
            DrawToolbar();

            if (definition == null)
            {
                EditorGUILayout.HelpBox(
                    "还没有关卡数据资产。点工具栏的「新建 / 载入资产」——会从旧的 D225LevelLayoutData.g.cs " +
                    "导入一份完整数据，旧文件不会被改动。", MessageType.Info);
                return;
            }

            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.BeginVertical(GUILayout.Width(LeftWidth));
            DrawSceneList();
            DrawEntryList();
            EditorGUILayout.EndVertical();

            EditorGUILayout.BeginVertical();
            DrawInspector();
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(status))
            {
                EditorGUILayout.HelpBox(status, MessageType.None);
            }
        }

        void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            definition = (D225LevelDefinition)EditorGUILayout.ObjectField(
                definition, typeof(D225LevelDefinition), false, GUILayout.Width(260f));

            if (GUILayout.Button("新建 / 载入资产", EditorStyles.toolbarButton, GUILayout.Width(110f)))
            {
                CreateOrLoadAsset();
            }

            if (GUILayout.Button("从旧数据导入", EditorStyles.toolbarButton, GUILayout.Width(100f)) && definition != null)
            {
                if (EditorUtility.DisplayDialog("从旧数据导入",
                        "用 D225LevelLayoutData.g.cs 的当前内容覆盖资产里的全部数据？\n（旧文件本身不会被改动）", "覆盖", "取消"))
                {
                    Undo.RecordObject(definition, "导入旧关卡数据");
                    definition.ImportFromLegacy();
                    Dirty();
                    status = $"已导入 {definition.scenes.Count} 个场景、{definition.entries.Count} 条数据。";
                }
            }

            if (GUILayout.Button("保存", EditorStyles.toolbarButton, GUILayout.Width(50f)))
            {
                Save();
            }

            GUILayout.Space(8);
            if (GUILayout.Button("生成全部场景", EditorStyles.toolbarButton, GUILayout.Width(100f)))
            {
                BuildAll();
            }

            if (GUILayout.Button("生成当前场景", EditorStyles.toolbarButton, GUILayout.Width(100f)))
            {
                BuildCurrent();
            }

            if (GUILayout.Button("校验", EditorStyles.toolbarButton, GUILayout.Width(50f)))
            {
                Validate();
            }

            GUILayout.FlexibleSpace();
            showHelp = GUILayout.Toggle(showHelp, "帮助", EditorStyles.toolbarButton, GUILayout.Width(45f));

            EditorGUILayout.EndHorizontal();

            if (showHelp)
            {
                EditorGUILayout.HelpBox(
                    "① 左边选场景 → 点「打开」，SceneView 会画出这一屏的条目。\n" +
                    "② 圆点=条目；选中后拖中心移动，拖右侧/上侧小方块改宽高（按住 Ctrl 吸附 0.1）。\n" +
                    "③ 改完点「生成当前场景」写回 Unity 场景；「生成全部场景」会重建所有关卡场景。",
                    MessageType.None);
            }
        }

        // -------------------------------------------------------------------- 左栏

        void DrawSceneList()
        {
            EditorGUILayout.LabelField("场景", EditorStyles.boldLabel);

            sceneScroll = EditorGUILayout.BeginScrollView(sceneScroll, GUILayout.Height(190f));
            foreach (LevelSceneData scene in definition.scenes)
            {
                EditorGUILayout.BeginHorizontal();

                bool isCurrent = scene == currentScene;
                if (GUILayout.Toggle(isCurrent, scene.key + " · " + scene.title, "Button") && !isCurrent)
                {
                    currentScene = scene;
                    selectedEntry = null;
                    GUI.FocusControl(null);
                }

                if (GUILayout.Button("打开", EditorStyles.miniButton, GUILayout.Width(42f)))
                {
                    OpenSceneAsset(scene);
                }

                if (GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(22f)))
                {
                    if (EditorUtility.DisplayDialog("删除场景",
                            $"从数据里删掉「{scene.title}」以及它的 {definition.CountEntriesOf(scene.key)} 条数据？\n场景文件本身不会删。",
                            "删除", "取消"))
                    {
                        Undo.RecordObject(definition, "删除场景");
                        definition.entries.RemoveAll(e => e != null && e.scene == scene.key);
                        definition.scenes.Remove(scene);
                        currentScene = definition.scenes.Count > 0 ? definition.scenes[0] : null;
                        selectedEntry = null;
                        Dirty();
                    }
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("＋ 新增场景"))
            {
                Undo.RecordObject(definition, "新增场景");
                var scene = new LevelSceneData
                {
                    key = "NEW" + (definition.scenes.Count + 1),
                    title = "新区域",
                    scenePath = "Assets/Scenes/Scene_New.unity",
                    width = 9.6f,
                    backgroundCount = 1,
                    entryX = 1.4f,
                };
                definition.scenes.Add(scene);
                currentScene = scene;
                selectedEntry = null;
                Dirty();
            }

            if (GUILayout.Button("打开当前场景") && currentScene != null)
            {
                OpenSceneAsset(currentScene);
            }

            EditorGUILayout.EndHorizontal();

            if (currentScene != null)
            {
                DrawSceneFields(currentScene);
            }
        }

        void DrawSceneFields(LevelSceneData scene)
        {
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("场景属性", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            string key = EditorGUILayout.TextField("Key", scene.key);
            string title = EditorGUILayout.TextField("标题", scene.title);
            string scenePath = EditorGUILayout.TextField("场景路径", scene.scenePath);
            string bgPath = EditorGUILayout.TextField("背景图", scene.backgroundPath);
            float width = EditorGUILayout.FloatField("总宽", scene.width);
            int bgCount = EditorGUILayout.IntField("背景张数", scene.backgroundCount);
            float entryX = EditorGUILayout.FloatField("入口 X", scene.entryX);
            string goal = EditorGUILayout.TextField("目标", scene.goal);
            string threat = EditorGUILayout.TextField("威胁", scene.threat);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(definition, "编辑场景属性");
                string oldKey = scene.key;
                scene.key = key;
                scene.title = title;
                scene.scenePath = scenePath;
                scene.backgroundPath = bgPath;
                scene.width = width;
                scene.backgroundCount = bgCount;
                scene.entryX = entryX;
                scene.goal = goal;
                scene.threat = threat;

                if (!string.Equals(oldKey, scene.key, StringComparison.Ordinal))
                {
                    foreach (LevelEntryData entry in definition.entries)
                    {
                        if (entry != null && string.Equals(entry.scene, oldKey, StringComparison.Ordinal))
                        {
                            entry.scene = scene.key;
                        }
                    }
                }

                Dirty();
            }
        }

        void DrawEntryList()
        {
            if (currentScene == null)
            {
                return;
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField($"条目（{definition.CountEntriesOf(currentScene.key)}）", EditorStyles.boldLabel);

            entryScroll = EditorGUILayout.BeginScrollView(entryScroll, GUILayout.ExpandHeight(true));
            string lastGroup = null;

            foreach (LevelEntryData entry in definition.entries)
            {
                if (entry == null || !string.Equals(entry.scene, currentScene.key, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!string.Equals(lastGroup, entry.group, StringComparison.Ordinal))
                {
                    lastGroup = entry.group;
                    EditorGUILayout.LabelField("— " + entry.group, EditorStyles.miniBoldLabel);
                }

                EditorGUILayout.BeginHorizontal();
                Color old = GUI.backgroundColor;
                GUI.backgroundColor = KindColor(entry.kind);

                bool isSelected = entry == selectedEntry;
                if (GUILayout.Toggle(isSelected, entry.name, "Button") && !isSelected)
                {
                    selectedEntry = entry;
                    GUI.FocusControl(null);
                }

                GUI.backgroundColor = old;

                if (GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(20f)))
                {
                    Undo.RecordObject(definition, "删除条目");
                    definition.entries.Remove(entry);
                    if (selectedEntry == entry)
                    {
                        selectedEntry = null;
                    }

                    Dirty();
                    break;
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("＋ 添加"))
            {
                ShowAddMenu();
            }

            EditorGUI.BeginDisabledGroup(selectedEntry == null);
            if (GUILayout.Button("复制") && selectedEntry != null)
            {
                Undo.RecordObject(definition, "复制条目");
                LevelEntryData copy = Clone(selectedEntry);
                copy.name += "_Copy";
                definition.entries.Insert(definition.entries.IndexOf(selectedEntry) + 1, copy);
                selectedEntry = copy;
                Dirty();
            }

            if (GUILayout.Button("删除") && selectedEntry != null)
            {
                Undo.RecordObject(definition, "删除条目");
                definition.entries.Remove(selectedEntry);
                selectedEntry = null;
                Dirty();
            }

            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }

        void ShowAddMenu()
        {
            var menu = new GenericMenu();
            foreach (LevelEntryKind kind in Enum.GetValues(typeof(LevelEntryKind)))
            {
                LevelEntryKind captured = kind;
                menu.AddItem(new GUIContent(kind.ToString()), false, () =>
                {
                    Undo.RecordObject(definition, "添加条目");
                    LevelEntryData entry = CreateEntry(currentScene, captured);
                    definition.entries.Add(entry);
                    selectedEntry = entry;
                    Dirty();
                });
            }

            menu.ShowAsContext();
        }

        static LevelEntryData CreateEntry(LevelSceneData scene, LevelEntryKind kind)
        {
            var entry = new LevelEntryData
            {
                scene = scene.key,
                kind = kind,
                name = kind.ToString(),
                x = scene.entryX,
                y = -1.04f,
                group = DefaultGroup(kind),
                layer = kind == LevelEntryKind.Vision ? "VisionBlocker" : "Default",
            };

            switch (kind)
            {
                case LevelEntryKind.Background:
                    entry.name = "BG_New";
                    entry.x = scene.width * 0.5f;
                    entry.y = 0f;
                    entry.scaleX = 0.5f;
                    entry.scaleY = 0.5f;
                    entry.sorting = -100;
                    entry.assetPath = scene.backgroundPath;
                    break;
                case LevelEntryKind.Collider:
                    entry.name = "Collider";
                    entry.w = 2f;
                    entry.h = 2f;
                    break;
                case LevelEntryKind.Trigger:
                    entry.name = "Trigger";
                    entry.w = 2f;
                    entry.h = 2f;
                    break;
                case LevelEntryKind.Decor:
                    entry.name = "Decor";
                    entry.w = 2f;
                    entry.h = 2f;
                    entry.sorting = 0;
                    break;
                case LevelEntryKind.Prefab:
                    entry.name = "Prefab";
                    entry.assetPath = "Assets/Prefabs/Items/";
                    break;
                case LevelEntryKind.Vision:
                    entry.name = "Vision";
                    entry.w = 0.5f;
                    entry.h = 4f;
                    break;
                case LevelEntryKind.Checkpoint:
                    entry.name = "CP_New";
                    entry.group = "Checkpoints";
                    break;
                case LevelEntryKind.Waypoint:
                    entry.name = "Patrol_WP_1";
                    entry.group = "Waypoints";
                    break;
                case LevelEntryKind.Hint:
                    entry.name = "Hint_New";
                    entry.w = 1.6f;
                    entry.h = 2.4f;
                    entry.extraKey = "Text";
                    entry.extraValue = "提示文本";
                    break;
                case LevelEntryKind.Door:
                    entry.name = "Door_New";
                    entry.y = -0.5f;
                    entry.w = 0.99f;
                    entry.h = 2.68f;
                    entry.sorting = -45;
                    entry.doorPlate = "000";
                    break;
                case LevelEntryKind.Spawn:
                    entry.name = "Spawn_New";
                    entry.w = 0.4f;
                    entry.h = 1.6f;
                    entry.extraKey = "Spawn";
                    entry.extraValue = "NewSpawn";
                    break;
            }

            return entry;
        }

        static string DefaultGroup(LevelEntryKind kind)
        {
            switch (kind)
            {
                case LevelEntryKind.Background: return "BG";
                case LevelEntryKind.Collider: return "Collision";
                case LevelEntryKind.Trigger: return "Triggers";
                case LevelEntryKind.Decor: return "Decor";
                case LevelEntryKind.Prefab: return "Interactables";
                case LevelEntryKind.Vision: return "Vision";
                case LevelEntryKind.Checkpoint: return "Checkpoints";
                case LevelEntryKind.Waypoint: return "Waypoints";
                case LevelEntryKind.Hint: return "Hints";
                case LevelEntryKind.Door: return "Doors";
                case LevelEntryKind.Spawn: return "Spawns";
                default: return "Misc";
            }
        }

        // -------------------------------------------------------------------- 右栏

        void DrawInspector()
        {
            if (selectedEntry == null)
            {
                EditorGUILayout.HelpBox("左边选一条数据，这里改它的字段；SceneView 里也能直接拖。", MessageType.Info);
                return;
            }

            inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);

            EditorGUILayout.LabelField(selectedEntry.name, EditorStyles.boldLabel);
            EditorGUILayout.Space(4f);

            EditorGUI.BeginChangeCheck();

            var sceneKeys = new List<string>();
            foreach (LevelSceneData scene in definition.scenes)
            {
                sceneKeys.Add(scene.key);
            }

            int sceneIndex = Mathf.Max(0, sceneKeys.IndexOf(selectedEntry.scene));
            sceneIndex = EditorGUILayout.Popup("所属场景", sceneIndex, sceneKeys.ToArray());
            string group = EditorGUILayout.TextField("分组", selectedEntry.group);
            LevelEntryKind kind = (LevelEntryKind)EditorGUILayout.EnumPopup("类型", selectedEntry.kind);
            string name = EditorGUILayout.TextField("名字", selectedEntry.name);
            float x = EditorGUILayout.FloatField("X", selectedEntry.x);
            float y = EditorGUILayout.FloatField("Y", selectedEntry.y);

            EditorGUILayout.Space(4f);

            float w = selectedEntry.w;
            float h = selectedEntry.h;
            float scaleX = selectedEntry.scaleX;
            float scaleY = selectedEntry.scaleY;
            int sorting = selectedEntry.sorting;
            string layer = selectedEntry.layer;
            string assetPath = selectedEntry.assetPath;

            if (kind == LevelEntryKind.Collider || kind == LevelEntryKind.Trigger
                || kind == LevelEntryKind.Vision || kind == LevelEntryKind.Decor
                || kind == LevelEntryKind.Hint)
            {
                w = EditorGUILayout.FloatField("宽 W", selectedEntry.w);
                h = EditorGUILayout.FloatField("高 H", selectedEntry.h);
            }

            if (kind == LevelEntryKind.Background || kind == LevelEntryKind.Decor
                || kind == LevelEntryKind.Prefab || kind == LevelEntryKind.Vision
                || kind == LevelEntryKind.Door)
            {
                sorting = EditorGUILayout.IntField("Sorting", selectedEntry.sorting);
            }

            if (kind == LevelEntryKind.Background || kind == LevelEntryKind.Prefab)
            {
                scaleX = EditorGUILayout.FloatField("Scale X", selectedEntry.scaleX);
                scaleY = EditorGUILayout.FloatField("Scale Y", selectedEntry.scaleY);
                assetPath = EditorGUILayout.TextField("资源路径", selectedEntry.assetPath);

                UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath);
                var picked = (UnityEngine.Object)EditorGUILayout.ObjectField(
                    "选择资源", asset, typeof(UnityEngine.Object), false);
                if (picked != null)
                {
                    string pickedPath = AssetDatabase.GetAssetPath(picked);
                    if (!string.IsNullOrEmpty(pickedPath))
                    {
                        assetPath = pickedPath;
                    }
                }
            }

            string extraKey = selectedEntry.extraKey;
            string extraValue = selectedEntry.extraValue;
            if (kind == LevelEntryKind.Hint)
            {
                extraKey = EditorGUILayout.TextField("文本键", selectedEntry.extraKey);
                extraValue = EditorGUILayout.TextField("提示内容", selectedEntry.extraValue);
            }
            else if (kind == LevelEntryKind.Spawn)
            {
                extraValue = EditorGUILayout.TextField("出生点 Id", selectedEntry.extraValue);
            }

            string doorScene = selectedEntry.doorScene;
            string doorSpawn = selectedEntry.doorSpawn;
            string doorPlate = selectedEntry.doorPlate;
            bool doorLocked = selectedEntry.doorLocked;
            string doorFlag = selectedEntry.doorFlag;

            if (kind == LevelEntryKind.Door)
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("门", EditorStyles.boldLabel);
                doorPlate = EditorGUILayout.TextField("门牌", selectedEntry.doorPlate);
                doorScene = EditorGUILayout.TextField("目标场景", selectedEntry.doorScene);
                doorSpawn = EditorGUILayout.TextField("目标出生点", selectedEntry.doorSpawn);
                doorLocked = EditorGUILayout.Toggle("锁着", selectedEntry.doorLocked);
                doorFlag = EditorGUILayout.TextField("需要标记", selectedEntry.doorFlag);
            }

            string note = EditorGUILayout.TextField("备注", selectedEntry.note);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(definition, "编辑关卡条目");
                selectedEntry.scene = sceneKeys.Count > 0 ? sceneKeys[sceneIndex] : selectedEntry.scene;
                selectedEntry.group = group;
                selectedEntry.kind = kind;
                selectedEntry.name = name;
                selectedEntry.x = x;
                selectedEntry.y = y;
                selectedEntry.w = w;
                selectedEntry.h = h;
                selectedEntry.scaleX = scaleX;
                selectedEntry.scaleY = scaleY;
                selectedEntry.sorting = sorting;
                selectedEntry.layer = layer;
                selectedEntry.assetPath = assetPath;
                selectedEntry.extraKey = extraKey;
                selectedEntry.extraValue = extraValue;
                selectedEntry.doorScene = doorScene;
                selectedEntry.doorSpawn = doorSpawn;
                selectedEntry.doorPlate = doorPlate;
                selectedEntry.doorLocked = doorLocked;
                selectedEntry.doorFlag = doorFlag;
                selectedEntry.note = note;
                Dirty();
            }

            EditorGUILayout.Space(8f);
            if (GUILayout.Button("在 SceneView 里框住它"))
            {
                var view = SceneView.lastActiveSceneView;
                if (view != null)
                {
                    view.LookAt(new Vector3(selectedEntry.x, selectedEntry.y, 0f), view.rotation, 8f);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        // ==================================================================== SceneView

        void OnSceneGUI(SceneView view)
        {
            if (definition == null)
            {
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            LevelSceneData scene = definition.scenes.Find(s => s != null &&
                string.Equals(s.scenePath, active.path, StringComparison.OrdinalIgnoreCase));
            if (scene == null)
            {
                return;
            }

            DrawGuides(scene);

            foreach (LevelEntryData entry in definition.entries)
            {
                if (entry == null || !string.Equals(entry.scene, scene.key, StringComparison.Ordinal))
                {
                    continue;
                }

                DrawEntry(entry);
            }

            Handles.BeginGUI();
            GUILayout.Label("关卡编辑器：点圆点选中 → 拖中心移动 / 拖右·上小方块改尺寸（Ctrl 吸附 0.1）",
                EditorStyles.helpBox, GUILayout.Width(520f));
            Handles.EndGUI();
        }

        void DrawGuides(LevelSceneData scene)
        {
            Handles.color = new Color(1f, 1f, 1f, 0.18f);
            Handles.DrawLine(new Vector3(0f, GroundTopY, 0f), new Vector3(scene.width, GroundTopY, 0f));

            for (float x = 0f; x <= scene.width + 0.01f; x += 9.6f)
            {
                Handles.color = new Color(0.3f, 0.8f, 1f, 0.18f);
                Handles.DrawDottedLine(new Vector3(x, -6f, 0f), new Vector3(x, 4f, 0f), 4f);
            }
        }

        void DrawEntry(LevelEntryData entry)
        {
            Vector3 position = new Vector3(entry.x, entry.y, 0f);
            bool isSelected = entry == selectedEntry;
            Color color = KindColor(entry.kind);

            if (entry.HasSize && entry.w > 0f && entry.h > 0f)
            {
                Handles.color = new Color(color.r, color.g, color.b, isSelected ? 0.95f : 0.35f);
                Handles.DrawWireCube(position, new Vector3(entry.w, entry.h, 0f));
            }

            float handleSize = HandleUtility.GetHandleSize(position) * 0.075f;
            Handles.color = color;

            if (!isSelected)
            {
                if (Handles.Button(position, Quaternion.identity, handleSize, handleSize, Handles.CircleHandleCap))
                {
                    selectedEntry = entry;
                    Repaint();
                    SceneView.RepaintAll();
                }
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.PositionHandle(position, Quaternion.identity);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(definition, "移动关卡条目");
                    entry.x = Snap(moved.x);
                    entry.y = Snap(moved.y);
                    Dirty();
                }
            }

            if (isSelected && entry.HasSize)
            {
                DrawResizeHandles(entry, handleSize, position);
            }

            string label = entry.name;
            if (entry.kind == LevelEntryKind.Door && !string.IsNullOrEmpty(entry.doorPlate))
            {
                label += " · " + entry.doorPlate;
            }

            Vector3 labelPosition = position + Vector3.up * (entry.HasSize ? entry.h * 0.5f + 0.18f : 0.2f);
            Handles.Label(labelPosition, label, EditorStyles.whiteMiniLabel);
        }

        void DrawResizeHandles(LevelEntryData entry, float handleSize, Vector3 position)
        {
            Handles.color = Color.yellow;

            Vector3 rightEdge = position + Vector3.right * (entry.w * 0.5f);
            EditorGUI.BeginChangeCheck();
            var fmh_734_70_639323303744572293 = Quaternion.identity; Vector3 draggedRight = Handles.FreeMoveHandle(rightEdge, handleSize * 0.8f,
                Vector3.zero, Handles.RectangleHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(definition, "改条目宽度");
                entry.w = Mathf.Max(0.05f, Snap((draggedRight.x - entry.x) * 2f));
                Dirty();
            }

            Vector3 topEdge = position + Vector3.up * (entry.h * 0.5f);
            EditorGUI.BeginChangeCheck();
            var fmh_745_66_639323303744594149 = Quaternion.identity; Vector3 draggedTop = Handles.FreeMoveHandle(topEdge, handleSize * 0.8f,
                Vector3.zero, Handles.RectangleHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(definition, "改条目高度");
                entry.h = Mathf.Max(0.05f, Snap((draggedTop.y - entry.y) * 2f));
                Dirty();
            }
        }

        float Snap(float value)
        {
            return Event.current != null && Event.current.control
                ? Mathf.Round(value * 10f) / 10f
                : value;
        }

        // ==================================================================== 动作

        void CreateOrLoadAsset()
        {
            string path = D225LevelDefinition.DefaultAssetPath;
            D225LevelDefinition existing = AssetDatabase.LoadAssetAtPath<D225LevelDefinition>(path);
            if (existing != null)
            {
                definition = existing;
                currentScene = definition.scenes.Count > 0 ? definition.scenes[0] : null;
                status = "已载入现有资产：" + path;
                return;
            }

            D225LevelDefinition created = D225LevelDefinition.CreateEmpty();
            created.ImportFromLegacy();
            AssetDatabase.CreateAsset(created, path);
            AssetDatabase.SaveAssets();
            definition = created;
            currentScene = definition.scenes.Count > 0 ? definition.scenes[0] : null;
            Selection.activeObject = created;
            status = $"已创建 {path}（从旧数据导入 {definition.entries.Count} 条）。";
            EditorGUIUtility.PingObject(created);
        }

        void Save()
        {
            if (definition == null)
            {
                return;
            }

            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            status = "已保存 " + AssetDatabase.GetAssetPath(definition);
        }

        void BuildAll()
        {
            if (definition == null)
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (!EditorUtility.DisplayDialog("生成全部场景",
                    "会按资产里的数据覆盖重建全部关卡场景（当前场景里的手改会丢）。继续？", "生成", "取消"))
            {
                return;
            }

            Save();
            string report = D225LevelBuilder.BuildAllScenes(definition.ToSceneSpecs(), definition.ToEntries());
            D225LevelBuilder.WriteBuildSettings(definition.ToSceneSpecs());
            Debug.Log(report);
            status = report;
        }

        void BuildCurrent()
        {
            if (definition == null || currentScene == null)
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (!EditorUtility.DisplayDialog("生成当前场景",
                    $"覆盖重建「{currentScene.title}」？场景里手摆的改动会丢。", "生成", "取消"))
            {
                return;
            }

            Save();
            string report = D225LevelBuilder.BuildOneSceneByKey(
                currentScene.key, definition.ToSceneSpecs(), definition.ToEntries());
            Debug.Log(report);
            status = report;
        }

        void Validate()
        {
            if (definition == null)
            {
                return;
            }

            string report = D225FloorContentFixup.Validate(definition.ToSceneSpecs(), definition.ToEntries());
            Debug.Log(report);
            status = report;
        }

        void OpenSceneAsset(LevelSceneData scene)
        {
            if (scene == null || !System.IO.File.Exists(scene.scenePath))
            {
                status = "场景文件不存在：" + (scene != null ? scene.scenePath : "(空)") + "，先生成一次。";
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EditorSceneManager.OpenScene(scene.scenePath, OpenSceneMode.Single);
            currentScene = scene;
            selectedEntry = null;
            status = "已打开 " + scene.scenePath;
        }

        void Dirty()
        {
            if (definition != null)
            {
                EditorUtility.SetDirty(definition);
            }

            SceneView.RepaintAll();
            Repaint();
        }

        static LevelEntryData Clone(LevelEntryData source)
        {
            return new LevelEntryData
            {
                scene = source.scene,
                group = source.group,
                kind = source.kind,
                name = source.name,
                x = source.x,
                y = source.y,
                w = source.w,
                h = source.h,
                scaleX = source.scaleX,
                scaleY = source.scaleY,
                assetPath = source.assetPath,
                sorting = source.sorting,
                layer = source.layer,
                note = source.note,
                extraKey = source.extraKey,
                extraValue = source.extraValue,
                doorScene = source.doorScene,
                doorSpawn = source.doorSpawn,
                doorPlate = source.doorPlate,
                doorLocked = source.doorLocked,
                doorFlag = source.doorFlag,
            };
        }

        static Color KindColor(LevelEntryKind kind)
        {
            switch (kind)
            {
                case LevelEntryKind.Background: return new Color(0.45f, 0.65f, 0.95f);
                case LevelEntryKind.Collider: return new Color(0.55f, 0.55f, 0.60f);
                case LevelEntryKind.Trigger: return new Color(0.95f, 0.85f, 0.35f);
                case LevelEntryKind.Decor: return new Color(0.50f, 0.50f, 0.55f);
                case LevelEntryKind.Prefab: return new Color(0.55f, 0.85f, 0.60f);
                case LevelEntryKind.Vision: return new Color(0.35f, 0.85f, 0.95f);
                case LevelEntryKind.Checkpoint: return new Color(0.30f, 0.90f, 0.50f);
                case LevelEntryKind.Waypoint: return new Color(0.95f, 0.45f, 0.60f);
                case LevelEntryKind.Hint: return new Color(1.00f, 0.90f, 0.55f);
                case LevelEntryKind.Door: return new Color(1.00f, 0.65f, 0.30f);
                case LevelEntryKind.Spawn: return new Color(0.40f, 0.75f, 1.00f);
                default: return Color.white;
            }
        }
    }
}
