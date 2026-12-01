// D225SceneAudit.cs —— 场景引用完整性自检（成员3 临时工具，不进正式包）
// 用途：一次性扫出场景里所有 MonoBehaviour 的空引用字段，避免"试一个修一个"。
//
// 用法（菜单）：D225/关卡/8. 审计场景引用
// 用法（批处理）：Unity.exe -batchmode -quit -executeMethod D225.Level.EditorTools.D225SceneAudit.Run -logFile -

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace D225.Level.EditorTools
{
    public static class D225SceneAudit
    {
        static readonly string[] Scenes =
        {
            "Assets/Scenes/Scene_A_Dorm.unity",
            "Assets/Scenes/Scene_B_Corridor.unity",
            "Assets/Scenes/Scene_C_Hall.unity",
            "Assets/Scenes/Scene_Room_224.unity",
            "Assets/Scenes/Scene_Room_226.unity",
            "Assets/Scenes/Scene_Room_222.unity",
        };

        // 这些字段允许为空（可选配置）
        static readonly HashSet<string> Optional = new HashSet<string>
        {
            "m_Script", "facingMarker", "initialPatrolIndex", "onSolved",
            "tutorialHint", "hintText", "promptText",
        };

        [MenuItem("D225/关卡/8. 审计场景引用")]
        public static void Run()
        {
            var report = new StringBuilder();
            int totalNull = 0;

            foreach (var path in Scenes)
            {
                if (!System.IO.File.Exists(path))
                {
                    report.AppendLine($"## {System.IO.Path.GetFileName(path)} —— 文件不存在，跳过");
                    continue;
                }

                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var lines = new List<string>();

                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (mb == null) continue;
                        var typeName = mb.GetType().Name;
                        var so = new SerializedObject(mb);
                        var prop = so.GetIterator();
                        bool enterChildren = true;
                        while (prop.NextVisible(enterChildren))
                        {
                            enterChildren = false;
                            if (prop.propertyType != SerializedPropertyType.ObjectReference) continue;
                            if (prop.name == "m_Script") continue;
                            if (prop.objectReferenceValue != null) continue;
                            if (Optional.Contains(prop.name)) continue;
                            // 数组/列表本身为空不算，元素为空才算
                            if (prop.name == "Array") continue;
                            lines.Add($"  {GetPath(mb.transform)}  [{typeName}]  {prop.name}");
                            totalNull++;
                        }
                    }
                }

                report.AppendLine($"## {System.IO.Path.GetFileName(path)} —— {lines.Count} 处空引用");
                foreach (var l in lines) report.AppendLine(l);
            }

            report.AppendLine();
            report.AppendLine($"### 合计 {totalNull} 处空引用");

            var outPath = "Assets/../d225-audit.txt";
            System.IO.File.WriteAllText(outPath, report.ToString(), Encoding.UTF8);
            Debug.Log("[D225-AUDIT] 写入 " + System.IO.Path.GetFullPath(outPath));
            Debug.Log(report.ToString());

            // 回到空场景，避免把审计结果存进场景
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static string GetPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Insert(0, t.name); t = t.parent; }
            return string.Join("/", parts);
        }
    }
}
