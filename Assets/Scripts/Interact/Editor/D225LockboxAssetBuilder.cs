using System.IO;
using D225.Quest;
using UnityEditor;
using UnityEngine;

namespace D225.Interact.Editor
{
    /// <summary>
    /// 生成楼长室密码箱与 227 宿舍纸条的资源：
    ///   · clue.note_2026：写着 2026 的纸条（线索页）
    ///   · D225_Puzzle_Lockbox：四位密码箱（读纸条后打开，给出舍管室钥匙）
    ///   · 顺手把原来的门禁钥匙改名为「舍管室钥匙」，它不再从二楼值班台拾取。
    /// 可重复执行，资产路径与 GUID 保持稳定。
    /// </summary>
    public static class D225LockboxAssetBuilder
    {
        private const string ItemFolder = "Assets/Data/Items";
        private const string PrefabFolder = "Assets/Prefabs/Items";
        private const string NoteSpritePath = "Assets/Art/Props/D225_Prop_Note2026.png";
        private const string LockboxSpritePath = "Assets/Art/Props/D225_Prop_Lockbox.png";
        private const string StairKeyItemPath = ItemFolder + "/D225_Item_StairKey.asset";

        [MenuItem("D225/生成密码箱与 227 纸条资源")]
        public static void BuildAllFromMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog(
                "D225 密码箱与纸条",
                "已生成：\n" + ItemFolder + "/D225_Clue_Note2026.asset\n" +
                PrefabFolder + "/D225_Clue_Note2026.prefab\n" +
                PrefabFolder + "/D225_Puzzle_Lockbox.prefab",
                "好");
        }

        /// <summary>批处理入口：不弹窗、不依赖当前打开的场景。</summary>
        public static void BuildAll()
        {
            EnsureFolder(ItemFolder);
            EnsureFolder(PrefabFolder);

            Sprite noteSprite = LoadSprite(NoteSpritePath);
            Sprite lockboxSprite = LoadSprite(LockboxSpritePath);

            ItemData stairKey = AssetDatabase.LoadAssetAtPath<ItemData>(StairKeyItemPath);
            if (stairKey == null)
            {
                throw new MissingReferenceException("找不到舍管室钥匙的 ItemData：" + StairKeyItemPath);
            }

            // 这把钥匙的来源从「二楼值班台拾取」改成了「楼长室密码箱」，数据名沿用旧资产保证引用稳定。
            stairKey.Configure(
                "item.stair_key",
                "舍管室钥匙",
                "楼长室密码箱里的钥匙，铜牌上刻着「一楼舍管室」。\n一楼大厅那扇锁着的门，用它打开。",
                ItemCategory.Key,
                false,
                PuzzleFlag.StairKeyAcquired,
                PuzzleFlag.None,
                stairKey.Icon);
            EditorUtility.SetDirty(stairKey);

            ItemData note = CreateOrLoadItem(
                ItemFolder + "/D225_Clue_Note2026.asset",
                "clue.note_2026",
                "写着 2026 的纸条",
                "从笔记本上撕下来的横线纸，边角有咖啡渍。\n上面只有一行蓝圆珠笔字：2026。",
                ItemCategory.Clue,
                PuzzleFlag.None,
                PuzzleFlag.Note2026Read,
                noteSprite);

            CreateCluePrefab("D225_Clue_Note2026", note, noteSprite);
            CreateLockboxPrefab(stairKey, lockboxSprite);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[D225] 密码箱与 227 纸条资源生成完成。");
        }

        private static void CreateCluePrefab(string prefabName, ItemData clue, Sprite sprite)
        {
            GameObject root = CreateProp(prefabName, sprite);
            try
            {
                InspectableClue inspectable = root.AddComponent<InspectableClue>();
                inspectable.Configure(clue);
                SavePrefab(root, PrefabFolder + "/" + prefabName + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void CreateLockboxPrefab(ItemData key, Sprite sprite)
        {
            GameObject root = CreateProp("D225_Puzzle_Lockbox", sprite);
            try
            {
                LockboxPuzzle lockbox = root.AddComponent<LockboxPuzzle>();
                lockbox.Configure(key, PuzzleFlag.Note2026Read, PuzzleFlag.StairKeyAcquired, "2026", "舍管室钥匙");
                SavePrefab(root, PrefabFolder + "/D225_Puzzle_Lockbox.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static ItemData CreateOrLoadItem(
            string assetPath,
            string itemId,
            string displayName,
            string description,
            ItemCategory category,
            PuzzleFlag pickupFlag,
            PuzzleFlag inspectFlag,
            Sprite icon)
        {
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(assetPath);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemData>();
                AssetDatabase.CreateAsset(item, assetPath);
            }

            item.Configure(itemId, displayName, description, category, false, pickupFlag, inspectFlag, icon);
            EditorUtility.SetDirty(item);
            return item;
        }

        private static GameObject CreateProp(string name, Sprite sprite)
        {
            GameObject root = new GameObject(name);
            SpriteRenderer renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = Color.white;
            renderer.sortingOrder = 5;
            root.transform.localScale = Vector3.one;
            return root;
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new MissingReferenceException("道具图没有按 Sprite 导入：" + path);
            }

            return sprite;
        }

        private static void SavePrefab(GameObject root, string prefabPath)
        {
            EnsureFolder(Path.GetDirectoryName(prefabPath)?.Replace('\\', '/'));
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Debug.Log("[D225] 生成 Prefab " + prefabPath);
        }

        private static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || folder == "Assets" || AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
