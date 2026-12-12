using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace D225.Interact.Tests
{
    /// <summary>
    /// 道具图标接入：7 个道具 / 线索 Prefab 的 SpriteRenderer 与对应 <see cref="ItemData.icon"/>
    /// 都要指向 <c>Assets/Art/Items</c> 的美术图，而不是白色方块占位。
    /// 走 <c>D225/生成交互与谜题资源</c> 重建时如果丢了这层接线，这里会先红。
    /// </summary>
    public sealed class ItemIconArtTests
    {
        private const string PrefabRoot = "Assets/Prefabs/Items/";
        private const string DataRoot = "Assets/Data/Items/";
        private const string IconRoot = "Assets/Art/Items/";
        private const float IconPixelsPerUnit = 512f;

        private static readonly string[,] Pairs =
        {
            { "D225_Item_Flashlight", "D225_Icon_Flashlight" },
            { "D225_Item_Fuse", "D225_Icon_Fuse" },
            { "D225_Item_StairKey", "D225_Icon_StairKey" },
            { "D225_Clue_DormNote", "D225_Icon_Clue_DormNote" },
            { "D225_Clue_Bulletin", "D225_Icon_Clue_Bulletin" },
            { "D225_Clue_Note226", "D225_Icon_Clue_DormNote" },
            { "D225_Clue_ShiftLog", "D225_Icon_Clue_ShiftLog" },
        };

        [Test]
        public void Prefabs_UseIconSprites()
        {
            for (int i = 0; i < Pairs.GetLength(0); i++)
            {
                string prefabName = Pairs[i, 0];
                Sprite icon = LoadIcon(Pairs[i, 1]);

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    PrefabRoot + prefabName + ".prefab");
                Assert.IsNotNull(prefab, "缺少 Prefab：" + prefabName);

                SpriteRenderer renderer = prefab.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(renderer, prefabName + " 没有 SpriteRenderer");
                Assert.AreSame(icon, renderer.sprite, prefabName + " 还在用占位色块");
                Assert.AreEqual(Color.white, renderer.color, prefabName + " 的图标被染色了");
                Assert.AreEqual(Vector3.one, prefab.transform.localScale, prefabName + " 的图标被缩放会变形");
                Assert.AreEqual(5, renderer.sortingOrder, prefabName + " 应画在背景之上、角色之下");
            }
        }

        [Test]
        public void ItemData_Icons_AreWired()
        {
            for (int i = 0; i < Pairs.GetLength(0); i++)
            {
                string assetName = Pairs[i, 0];
                Sprite icon = LoadIcon(Pairs[i, 1]);

                ItemData data = AssetDatabase.LoadAssetAtPath<ItemData>(
                    DataRoot + assetName + ".asset");
                Assert.IsNotNull(data, "缺少物品数据：" + assetName);
                Assert.AreSame(icon, data.Icon, assetName + " 的 ItemData.icon 没有接上图标");
            }
        }

        private static Sprite LoadIcon(string fileName)
        {
            string path = IconRoot + fileName + ".png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Assert.IsNotNull(sprite, "图标没有按 Sprite 导入：" + path);

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.IsNotNull(importer, "缺少导入器：" + path);
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType);
            Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode);
            Assert.AreEqual(IconPixelsPerUnit, importer.spritePixelsPerUnit, 0.01f);
            Assert.IsTrue(importer.alphaIsTransparency, path + " 没有开透明");
            Assert.IsFalse(importer.mipmapEnabled, path + " 不该开 mipmap");

            return sprite;
        }
    }
}
