using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using D225.Characters;

namespace D225.Characters.Editor
{
    /// <summary>
    /// 把美术交付的角色帧（Assets/Art/Characters/Anim）配置成可直接播的 Sprite，
    /// 并生成两张帧集资产：PlayerFrames / EnemyFrames。
    ///
    /// 帧已经由 tools/artgen/normalize_frames.py 归一化过：同组统一缩放、脚底同线、水平居中，
    /// 画布 1440×1536、底部留 28 px，所以这里只要保证 pivot 落在脚底（Bottom Center 微调）即可。
    ///
    /// 菜单：D225/角色/生成角色帧资源；命令行：
    /// Unity.exe -batchmode -projectPath . -executeMethod D225.Characters.Editor.D225CharacterArtSetup.BuildAll -quit
    /// </summary>
    public static class D225CharacterArtSetup
    {
        public const string AnimFolder = "Assets/Art/Characters/Anim";
        public const string DataFolder = "Assets/Data/Characters";
        public const string PlayerFrameSetPath = DataFolder + "/D225_PlayerFrames.asset";
        public const string EnemyFrameSetPath = DataFolder + "/D225_EnemyFrames.asset";

        private const int CanvasWidth = 1440;
        private const int CanvasHeight = 1536;
        private const int BottomPadding = 28;

        // 帧里人物像素高（与 normalize_frames.py 的 target_height 一致）
        private const float PlayerFrameHeight = 1180f;
        private const float EnemyFrameHeight = 1345f;

        // 游戏里的世界身高：主角约 1.7 格、鬼怪更高
        public const float PlayerWorldHeight = 1.7f;
        public const float EnemyWorldHeight = 2.25f;

        [MenuItem("D225/角色/生成角色帧资源")]
        public static void BuildFromMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog(
                "D225 角色帧资源",
                "已导入 " + AnimFolder + " 下的帧并生成：\n"
                + PlayerFrameSetPath + "\n" + EnemyFrameSetPath
                + "\n\n可打开 D225_CharacterShowcase 场景查看。",
                "好");
        }

        /// <summary>导入角色帧并重建两张帧集资产（可重复执行）。</summary>
        public static void BuildAll()
        {
            float playerPpu = PlayerFrameHeight / PlayerWorldHeight;
            float enemyPpu = EnemyFrameHeight / EnemyWorldHeight;

            string[] playerFrames =
            {
                "D225_Player_Idle.png",
                "D225_Player_Walk1.png",
                "D225_Player_Walk2.png",
                "D225_Player_Walk3.png",
                "D225_Player_Walk4.png",
                "D225_Player_Run1.png",
                "D225_Player_Run2.png",
                "D225_Player_Run3.png",
                "D225_Player_Run4.png",
            };
            string[] enemyFrames =
            {
                "D225_Enemy_Idle.png",
                "D225_Enemy_Walk1.png",
                "D225_Enemy_Walk2.png",
                "D225_Enemy_Walk3.png",
                "D225_Enemy_Walk4.png",
                "D225_Enemy_Chase.png",
                "D225_Enemy_Chase2.png",
                "D225_Enemy_Lunge.png",
            };

            foreach (string file in playerFrames)
            {
                EnsureFrameImport(AnimFolder + "/" + file, playerPpu);
            }

            foreach (string file in enemyFrames)
            {
                EnsureFrameImport(AnimFolder + "/" + file, enemyPpu);
            }

            EnsureFolder(DataFolder);
            BuildPlayerFrameSet();
            BuildEnemyFrameSet();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[D225] 角色帧资源已生成：主角 " + PlayerWorldHeight + " 格、鬼怪 "
                + EnemyWorldHeight + " 格（PPU " + Mathf.RoundToInt(playerPpu) + " / "
                + Mathf.RoundToInt(enemyPpu) + "）");
        }

        /// <summary>把一帧图片设成 Sprite：脚底对齐 pivot、Scale 1、不压 mipmap。</summary>
        public static void EnsureFrameImport(string path, float pixelsPerUnit)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                throw new FileNotFoundException("找不到角色帧：" + path + "（先跑 tools/artgen/normalize_frames.py）");
            }

            float roundedPpu = Mathf.Round(pixelsPerUnit);
            float pivotY = (float)BottomPadding / CanvasHeight;

            // 已经有正确设置就不重导：重导会替换 Sprite 实例，正在生成场景里的引用会变成空引用
            TextureImporterSettings current = new TextureImporterSettings();
            importer.ReadTextureSettings(current);
            bool upToDate = importer.textureType == TextureImporterType.Sprite
                && importer.spriteImportMode == SpriteImportMode.Single
                && Mathf.Approximately(importer.spritePixelsPerUnit, roundedPpu)
                && current.spriteAlignment == (int)SpriteAlignment.Custom
                && Mathf.Abs(current.spritePivot.x - 0.5f) < 0.0001f
                && Mathf.Abs(current.spritePivot.y - pivotY) < 0.0001f
                && importer.alphaIsTransparency
                && !importer.mipmapEnabled
                && importer.maxTextureSize == 2048;
            if (upToDate)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = roundedPpu;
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
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            // 归一化时脚底固定距画布底边 28 px，pivot 放在脚底而不是画布底边
            settings.spritePivot = new Vector2(0.5f, pivotY);
            settings.spriteExtrude = 1;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static void BuildPlayerFrameSet()
        {
            CharacterClip idle = Clip("站立", 1f, true, "D225_Player_Idle.png");
            // 走路 4 帧：接触(左前) → 经过(右脚抬起) → 接触(右前) → 经过(左脚抬起)
            // 8 fps 下一个循环 0.5s，与 SandboxPlayer 走路 3.0 单位/秒的步频匹配
            CharacterClip walk = Clip("走路", 8f, true,
                "D225_Player_Walk1.png",
                "D225_Player_Walk3.png",
                "D225_Player_Walk2.png",
                "D225_Player_Walk4.png");
            // 跑步 4 帧：12 fps 下一个循环约 0.33s
            CharacterClip run = Clip("奔跑", 12f, true,
                "D225_Player_Run1.png",
                "D225_Player_Run2.png",
                "D225_Player_Run3.png",
                "D225_Player_Run4.png");

            CharacterFrameSet set = LoadOrCreate<CharacterFrameSet>(PlayerFrameSetPath);
            set.Configure("主角", idle, walk, run, null, null);
            EditorUtility.SetDirty(set);
        }

        private static void BuildEnemyFrameSet()
        {
            CharacterClip idle = Clip("巡逻站姿", 1f, true, "D225_Enemy_Idle.png");
            // 鬼怪 4 帧拖步放慢到 6 fps（一个循环 0.67s），慢一点更瘆人
            CharacterClip walk = Clip("巡逻走", 6f, true,
                "D225_Enemy_Walk1.png",
                "D225_Enemy_Walk3.png",
                "D225_Enemy_Walk2.png",
                "D225_Enemy_Walk4.png");
            CharacterClip chase = Clip("追逐", 10f, true,
                "D225_Enemy_Chase.png",
                "D225_Enemy_Chase2.png");
            CharacterClip lunge = Clip("扑击", 6f, false, "D225_Enemy_Lunge.png");

            CharacterFrameSet set = LoadOrCreate<CharacterFrameSet>(EnemyFrameSetPath);
            set.Configure("鬼怪", idle, walk, null, chase, lunge);
            EditorUtility.SetDirty(set);
        }

        private static CharacterClip Clip(string label, float fps, bool loop, params string[] fileNames)
        {
            Sprite[] sprites = new Sprite[fileNames.Length];
            for (int i = 0; i < fileNames.Length; i++)
            {
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(AnimFolder + "/" + fileNames[i]);
                if (sprites[i] == null)
                {
                    throw new MissingReferenceException("角色帧导入失败：" + fileNames[i]);
                }
            }

            CharacterClip clip = new CharacterClip();
            clip.Configure(label, sprites, fps, loop);
            return clip;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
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
