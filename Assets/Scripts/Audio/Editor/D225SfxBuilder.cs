using System.IO;
using D225.Audio;
using UnityEditor;
using UnityEngine;

namespace D225.Audio.EditorTools
{
    /// <summary>
    /// 音效表生成器：扫描 <c>Assets/Audio</c> 下的音频文件，按「文件名即键名」自动生成
    /// <c>Assets/Resources/D225_SfxLibrary.asset</c>。
    ///
    /// 为什么要有这一步：音效表里 14 个条目要在检查器里一条条填键名和拖文件，容易漏、容易拼错；
    /// 文件名本来就是键名（例如 <c>ui.pickup.ogg</c>），扫一遍就够了。
    /// 换音频只要替换同名文件，再点一次菜单。
    ///
    /// 这个脚本只存在于编辑器，打包成游戏时不会被包含。
    /// </summary>
    public static class D225SfxBuilder
    {
        private const string AudioRoot = "Assets/Audio";
        private const string ResourcesDir = "Assets/Resources";
        private const string LibraryPath = ResourcesDir + "/D225_SfxLibrary.asset";

        [MenuItem("D225/音频/生成音效表")]
        public static void BuildLibrary()
        {
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot });
            if (guids.Length == 0)
            {
                Debug.LogWarning("[D225] " + AudioRoot + " 下没有音频文件，先把素材放进去。");
                return;
            }

            if (!AssetDatabase.IsValidFolder(ResourcesDir))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }

            SfxLibrary library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<SfxLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            var entries = new System.Collections.Generic.List<SfxLibrary.Entry>();
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null)
                {
                    continue;
                }

                string key = Path.GetFileNameWithoutExtension(path);
                entries.Add(new SfxLibrary.Entry
                {
                    key = key,
                    clip = clip,
                    volume = DefaultVolume(key)
                });
            }

            entries.Sort((a, b) => string.CompareOrdinal(a.key, b.key));

            SerializedObject so = new SerializedObject(library);
            SerializedProperty array = so.FindProperty("entries");
            array.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++)
            {
                SerializedProperty item = array.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("key").stringValue = entries[i].key;
                item.FindPropertyRelative("clip").objectReferenceValue = entries[i].clip;
                item.FindPropertyRelative("volume").floatValue = entries[i].volume;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();

            Debug.Log("[D225] 音效表生成完成：共 " + entries.Count + " 条 → " + LibraryPath);
        }

        /// <summary>一次性音效响一点，循环的环境声压到背景，心跳居中。</summary>
        private static float DefaultVolume(string key)
        {
            if (key.StartsWith("amb."))
            {
                return 0.35f;
            }

            if (key.StartsWith("chase."))
            {
                return 0.5f;
            }

            return 0.8f;
        }
    }
}
