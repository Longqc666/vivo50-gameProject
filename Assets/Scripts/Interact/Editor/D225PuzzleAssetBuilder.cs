using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using D225.Quest;

namespace D225.Interact.Editor
{
    /// <summary>
    /// 一次性生成成员4 模块的物品配置与可交互物 Prefab（可重复执行，资产 GUID 保持稳定）。
    /// 手动：菜单 D225/生成交互与谜题资源；命令行：
    /// Unity.exe -batchmode -projectPath . -executeMethod D225.Interact.Editor.D225PuzzleAssetBuilder.BuildAll -quit
    /// </summary>
    public static class D225PuzzleAssetBuilder
    {
        private const string PlaceholderFolder = "Assets/Art/Placeholder";
        private const string ItemFolder = "Assets/Data/Items";
        private const string PrefabFolder = "Assets/Prefabs/Items";
        private const string IconFolder = "Assets/Art/Items";
        private const string WhiteSpritePath = PlaceholderFolder + "/D225_WhiteSquare.png";

        /// <summary>图标按 512 像素 = 1 世界单位导入，和场景里道具实例的 1 倍缩放对得上。</summary>
        private const float IconPixelsPerUnit = 512f;

        private static Sprite whiteSprite;

        [MenuItem("D225/生成交互与谜题资源")]
        public static void BuildAllFromMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog(
                "D225 交互与谜题资源",
                "已生成物品配置与 Prefab：\n" + ItemFolder + "\n" + PrefabFolder,
                "好");
        }

        /// <summary>批处理入口：不弹窗、不依赖当前打开的场景。</summary>
        public static void BuildAll()
        {
            EnsureFolder(PlaceholderFolder);
            EnsureFolder(ItemFolder);
            EnsureFolder(PrefabFolder);

            whiteSprite = CreateOrLoadWhiteSprite();

            Sprite flashlightIcon = LoadIcon("D225_Icon_Flashlight.png");
            Sprite fuseIcon = LoadIcon("D225_Icon_Fuse.png");
            Sprite stairKeyIcon = LoadIcon("D225_Icon_StairKey.png");
            Sprite dormNoteIcon = LoadIcon("D225_Icon_Clue_DormNote.png");
            Sprite bulletinIcon = LoadIcon("D225_Icon_Clue_Bulletin.png");
            Sprite shiftLogIcon = LoadIcon("D225_Icon_Clue_ShiftLog.png");

            ItemData flashlight = CreateOrLoadItem(
                ItemFolder + "/D225_Item_Flashlight.asset",
                "item.flashlight",
                "手电筒",
                "抽屉里的旧手电筒，按下开关还能亮。\n找到配电室，就能把走廊的灯修好。",
                ItemCategory.Tool,
                PuzzleFlag.FlashlightAcquired,
                PuzzleFlag.None,
                flashlightIcon);

            ItemData fuse = CreateOrLoadItem(
                ItemFolder + "/D225_Item_Fuse.asset",
                "item.fuse",
                "保险丝",
                "一楼舍管室的备用保险丝，铜丝还没烧断。\n把它装回三楼配电室的配电箱。",
                ItemCategory.PuzzleItem,
                PuzzleFlag.FuseAcquired,
                PuzzleFlag.None,
                fuseIcon);

            ItemData stairKey = CreateOrLoadItem(
                ItemFolder + "/D225_Item_StairKey.asset",
                "item.stair_key",
                "门禁钥匙",
                "一楼值班台抽屉里的门禁钥匙，挂着宿舍楼的旧牌子。\n二楼楼梯门需要它。",
                ItemCategory.Key,
                PuzzleFlag.StairKeyAcquired,
                PuzzleFlag.None,
                stairKeyIcon);

            ItemData dormNote = CreateOrLoadItem(
                ItemFolder + "/D225_Clue_DormNote.asset",
                "clue.dorm_note",
                "宿舍便笺",
                "怎么回事？怎么人没了，去224看一下吧，可能有什么信息，对了，记得拿好手电筒",
                ItemCategory.Clue,
                PuzzleFlag.None,
                PuzzleFlag.DutyNoteRead,
                dormNoteIcon);

            ItemData bulletin = CreateOrLoadItem(
                ItemFolder + "/D225_Clue_Bulletin.asset",
                "clue.bulletin",
                "走廊公告栏",
                "公告：一楼舍管室的钥匙会给楼长一把备用钥匙，如急需可寻找楼长获取。",
                ItemCategory.Clue,
                PuzzleFlag.None,
                PuzzleFlag.BulletinRead,
                bulletinIcon);

            ItemData note226 = CreateOrLoadItem(
                ItemFolder + "/D225_Clue_Note226.asset",
                "clue.note_226",
                "226 的便签",
                "诶，听说227有楼长室的密码箱的密码",
                ItemCategory.Clue,
                PuzzleFlag.None,
                PuzzleFlag.None,
                dormNoteIcon);

            ItemData shiftLog = CreateOrLoadItem(
                ItemFolder + "/D225_Clue_ShiftLog.asset",
                "clue.shift_log",
                "值班记录",
                "值班记录：22:40 楼内跳闸，配电箱保险丝熔断，替换用的保险丝放在一楼舍管室。大门没电打不开了，如果想开门需要先恢复配电。",
                ItemCategory.Clue,
                PuzzleFlag.None,
                PuzzleFlag.None,
                shiftLogIcon);

            CreatePickupPrefab("D225_Item_Flashlight", flashlight, flashlightIcon);
            CreatePickupPrefab("D225_Item_Fuse", fuse, fuseIcon);
            CreatePickupPrefab("D225_Item_StairKey", stairKey, stairKeyIcon);

            CreateCluePrefab("D225_Clue_DormNote", dormNote, dormNoteIcon);
            CreateCluePrefab("D225_Clue_Bulletin", bulletin, bulletinIcon);
            CreateCluePrefab("D225_Clue_Note226", note226, dormNoteIcon);
            CreateCluePrefab("D225_Clue_ShiftLog", shiftLog, shiftLogIcon);

            CreateFuseBoxPrefab(fuse);
            CreateStairDoorPrefab(stairKey);
            CreateExitSwitchPrefab();
            CreateHidingSpotPrefab();
            CreateEvacuationZonePrefab();
            CreateQuestControllerPrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[D225] 交互与谜题资源生成完成：物品 " + ItemFolder + "，Prefab " + PrefabFolder);
        }

        private static void CreatePickupPrefab(string prefabName, ItemData item, Sprite icon)
        {
            GameObject root = CreateProp(prefabName);
            try
            {
                ApplyIcon(root, icon);
                PickupItem pickup = root.AddComponent<PickupItem>();
                pickup.Configure(item);
                SavePrefab(root, PrefabFolder + "/" + prefabName + ".prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CreateCluePrefab(string prefabName, ItemData clue, Sprite icon)
        {
            GameObject root = CreateProp(prefabName);
            try
            {
                ApplyIcon(root, icon);
                InspectableClue inspectable = root.AddComponent<InspectableClue>();
                inspectable.Configure(clue);
                SavePrefab(root, PrefabFolder + "/" + prefabName + ".prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CreateFuseBoxPrefab(ItemData fuse)
        {
            GameObject root = CreateProp("D225_Puzzle_FuseBox", new Color(0.32f, 0.38f, 0.42f), new Vector2(0.8f, 1f));
            try
            {
                FuseBoxPuzzle box = root.AddComponent<FuseBoxPuzzle>();
                box.SetDisplayName("配电箱");
                box.Configure(fuse.ItemId, fuse.DisplayName, PuzzleFlag.PowerRestored);
                SavePrefab(root, PrefabFolder + "/D225_Puzzle_FuseBox.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CreateStairDoorPrefab(ItemData key)
        {
            GameObject root = CreateProp("D225_Puzzle_StairDoor", new Color(0.45f, 0.32f, 0.22f), new Vector2(1.1f, 2.4f));
            try
            {
                StairDoorPuzzle door = root.AddComponent<StairDoorPuzzle>();
                door.SetDisplayName("楼梯门禁");
                door.Configure(key.ItemId, key.DisplayName, PuzzleFlag.StairDoorUnlocked);
                SavePrefab(root, PrefabFolder + "/D225_Puzzle_StairDoor.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CreateExitSwitchPrefab()
        {
            GameObject root = CreateProp("D225_Puzzle_ExitSwitch", new Color(0.72f, 0.22f, 0.2f), new Vector2(0.55f, 0.7f));
            try
            {
                ExitSwitchPuzzle exit = root.AddComponent<ExitSwitchPuzzle>();
                exit.SetDisplayName("出口联动装置");
                exit.Configure(PuzzleFlag.ExitUnlocked);
                SavePrefab(root, PrefabFolder + "/D225_Puzzle_ExitSwitch.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CreateHidingSpotPrefab()
        {
            GameObject root = CreateProp("D225_Hiding_Locker", new Color(0.26f, 0.42f, 0.56f), new Vector2(1f, 2f));
            try
            {
                GameObject hidePoint = new GameObject("HidePoint");
                hidePoint.transform.SetParent(root.transform, false);
                hidePoint.transform.localPosition = new Vector3(0f, -0.1f, 0f);

                HidingSpot spot = root.AddComponent<HidingSpot>();
                spot.SetDisplayName("储物柜");
                spot.Configure(hidePoint.transform, false, PuzzleFlag.FirstHiding);
                SavePrefab(root, PrefabFolder + "/D225_Hiding_Locker.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CreateEvacuationZonePrefab()
        {
            GameObject root = new GameObject("D225_Trigger_Evacuation");
            root.transform.localScale = new Vector3(3f, 4f, 1f);
            try
            {
                BoxCollider2D zoneCollider = root.AddComponent<BoxCollider2D>();
                zoneCollider.isTrigger = true;
                zoneCollider.size = Vector2.one;

                EvacuationZone zone = root.AddComponent<EvacuationZone>();
                zone.Configure(null, "Player", "大门没有电，打不开：先去恢复配电。");
                SavePrefab(root, PrefabFolder + "/D225_Trigger_Evacuation.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CreateQuestControllerPrefab()
        {
            GameObject root = new GameObject("D225_QuestController");
            try
            {
                QuestLogProvider provider = root.AddComponent<QuestLogProvider>();
                provider.Configure(new PuzzleFlag[0]);

                PuzzleObjectiveTracker tracker = root.AddComponent<PuzzleObjectiveTracker>();
                tracker.Configure(
                    provider,
                    new[]
                    {
                        new ObjectiveStep { completedFlag = PuzzleFlag.FlashlightAcquired, objective = "调查 225 宿舍桌面，找到手电筒" },
                        new ObjectiveStep { completedFlag = PuzzleFlag.DutyNoteRead, objective = "读一下桌面便笺，去 224 宿舍看看" },
                        new ObjectiveStep { completedFlag = PuzzleFlag.FuseAcquired, objective = "去二楼设备间找备用保险丝" },
                        new ObjectiveStep { completedFlag = PuzzleFlag.PowerRestored, objective = "把保险丝装回走廊的配电箱，恢复局部供电" },
                        new ObjectiveStep { completedFlag = PuzzleFlag.StairKeyAcquired, objective = "在一楼值班台找到门禁钥匙" },
                        new ObjectiveStep { completedFlag = PuzzleFlag.StairDoorUnlocked, objective = "用钥匙打开二楼楼梯门" },
                        new ObjectiveStep { completedFlag = PuzzleFlag.EvacuationComplete, objective = "从一楼大厅的大门离开" }
                    });
                SavePrefab(root, PrefabFolder + "/D225_QuestController.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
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

            item.Configure(itemId, displayName, description, category, false, pickupFlag, inspectFlag,
                icon != null ? icon : whiteSprite);
            EditorUtility.SetDirty(item);
            return item;
        }

        /// <summary>道具图标专用：不要颜色底、按图标原样摆放。</summary>
        private static GameObject CreateProp(string name)
        {
            GameObject root = new GameObject(name);
            root.AddComponent<SpriteRenderer>();
            return root;
        }

        private static GameObject CreateProp(string name, Color color, Vector2 size)
        {
            GameObject root = new GameObject(name);
            SpriteRenderer renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = whiteSprite;
            renderer.color = color;
            root.transform.localScale = new Vector3(size.x, size.y, 1f);
            return root;
        }

        private static void ApplyIcon(GameObject root, Sprite icon)
        {
            SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
            renderer.sprite = icon;
            renderer.color = Color.white;
            renderer.sortingOrder = 5;

            // 图标 512 px 按 512 PPU 导入 = 1 世界单位；场景里的道具实例本来就按 1 倍缩放摆放
            root.transform.localScale = Vector3.one;
        }

        /// <summary>读取道具图标并保证它是 Sprite（透明背景、无 mipmap、居中 pivot）。</summary>
        private static Sprite LoadIcon(string fileName)
        {
            string path = IconFolder + "/" + fileName;
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                throw new FileNotFoundException("找不到道具图标：" + path);
            }

            EnsureIconImport(importer);

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new MissingReferenceException("道具图标导入失败：" + path);
            }

            return sprite;
        }

        private static void EnsureIconImport(TextureImporter importer)
        {
            TextureImporterSettings current = new TextureImporterSettings();
            importer.ReadTextureSettings(current);
            bool upToDate = importer.textureType == TextureImporterType.Sprite
                && importer.spriteImportMode == SpriteImportMode.Single
                && Mathf.Approximately(importer.spritePixelsPerUnit, IconPixelsPerUnit)
                && current.spriteAlignment == (int)SpriteAlignment.Center
                && importer.alphaIsTransparency
                && !importer.mipmapEnabled
                && importer.maxTextureSize == 2048;
            if (upToDate)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = IconPixelsPerUnit;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.npotScale = TextureImporterNPOTScale.None;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            settings.spriteExtrude = 1;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static void SavePrefab(GameObject root, string prefabPath)
        {
            EnsureFolder(Path.GetDirectoryName(prefabPath)?.Replace('\\', '/'));
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Debug.Log("[D225] 生成 Prefab " + prefabPath);
        }

        private static Sprite CreateOrLoadWhiteSprite()
        {
            if (!File.Exists(WhiteSpritePath))
            {
                const int size = 32;
                Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color32[] pixels = new Color32[size * size];
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = new Color32(255, 255, 255, 255);
                }

                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(WhiteSpritePath, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
            }

            AssetDatabase.ImportAsset(WhiteSpritePath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(WhiteSpritePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 32f;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            if (sprite == null)
            {
                throw new InvalidOperationException("占位白色 Sprite 导入失败：" + WhiteSpritePath);
            }

            return sprite;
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
