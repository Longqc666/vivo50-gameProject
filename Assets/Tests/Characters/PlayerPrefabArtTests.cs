using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using D225.Characters;

namespace D225.Characters.Tests
{
    /// <summary>
    /// 守住「主角 Prefab 用正式美术、不再退回色块」这条线：
    /// 七个正式场景都是 Player.prefab 的实例，Prefab 接线一断，游戏里就会重新出现白方块 + 眼睛。
    /// </summary>
    public sealed class PlayerPrefabArtTests
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const float WorldHeight = 1.7f;

        [Test]
        public void PlayerPrefab_HasVisualWiredToFrameSet()
        {
            GameObject prefab = LoadPlayerPrefab();

            Transform visual = prefab.transform.Find("Visual");
            Assert.IsNotNull(visual, "主角 Prefab 缺少 Visual 子节点");

            CharacterSpriteAnimator animator = visual.GetComponent<CharacterSpriteAnimator>();
            Assert.IsNotNull(animator, "Visual 上没有 CharacterSpriteAnimator");

            CharacterFrameSet frames = ReadObject(animator, "frameSet") as CharacterFrameSet;
            Assert.IsNotNull(frames, "CharacterSpriteAnimator 没有挂主角帧集");
            Assert.IsNotNull(frames.Get(CharacterPose.Idle));
            Assert.IsNotNull(frames.Get(CharacterPose.Walk));
            Assert.IsNotNull(frames.Get(CharacterPose.Run));

            PlayerCharacterVisual presenter = prefab.GetComponent<PlayerCharacterVisual>();
            Assert.IsNotNull(presenter, "主角根节点没有 PlayerCharacterVisual");
            Assert.AreSame(
                animator,
                ReadObject(presenter, "animator"),
                "PlayerCharacterVisual 没有指向 Visual 上的动画器");
        }

        [Test]
        public void PlayerPrefab_PlaceholderIsGone()
        {
            GameObject prefab = LoadPlayerPrefab();

            SpriteRenderer placeholder = prefab.GetComponent<SpriteRenderer>();
            Assert.IsTrue(
                placeholder == null || !placeholder.enabled,
                "根节点上的占位色块仍然开着，会盖住角色美术");

            Transform eye = prefab.transform.Find("Eye");
            Assert.IsTrue(
                eye == null || !eye.gameObject.activeSelf,
                "占位的眼睛还是激活状态");
        }

        [Test]
        public void PlayerPrefab_ColliderAndHeightMatchFrames()
        {
            GameObject prefab = LoadPlayerPrefab();

            // 项目约定：主角整体下移 0.4、放大 1.6 倍（美术与碰撞盒一起缩放）
            Assert.AreEqual(0f, prefab.transform.localPosition.x, 0.001f);
            Assert.AreEqual(-0.4f, prefab.transform.localPosition.y, 0.001f);
            Assert.AreEqual(1.6f, prefab.transform.localScale.x, 0.001f);
            Assert.AreEqual(1.6f, prefab.transform.localScale.y, 0.001f);

            BoxCollider2D box = prefab.GetComponent<BoxCollider2D>();
            Assert.IsNotNull(box);
            Assert.AreEqual(0.55f, box.size.x, 0.001f);
            Assert.AreEqual(WorldHeight, box.size.y, 0.001f);
            Assert.AreEqual(WorldHeight * 0.5f, box.offset.y, 0.001f);

            // 世界身高 = 帧高 1.7 × 根节点缩放 1.6 = 2.72，和美术比例一致
            Assert.AreEqual(
                2.72f,
                box.size.y * prefab.transform.localScale.y,
                0.01f);

            SpriteRenderer visual = prefab.transform.Find("Visual").GetComponent<SpriteRenderer>();
            Assert.AreEqual(10, visual.sortingOrder, "角色应画在背景之上");
            Assert.IsTrue(visual.enabled);
        }

        [Test]
        public void EnemyPrefab_TransformIsNormalized()
        {
            // 项目约定：鬼怪根节点 (0, -0.75)，缩放保持原来的 (0.8, 1.6)；
            // Visual 仍用 (1.25, 0.625) 反向补偿，整体视觉是 1:1。
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/Enemy/D225_Enemy.prefab");
            Assert.IsNotNull(prefab, "读不到鬼怪 Prefab");

            Assert.AreEqual(new Vector3(0f, -0.75f, 0f), prefab.transform.localPosition);
            Assert.AreEqual(new Vector3(0.8f, 1.6f, 1f), prefab.transform.localScale);

            Transform visual = prefab.transform.Find("Visual");
            Assert.IsNotNull(visual, "鬼怪 Prefab 缺少 Visual 子节点");
            Assert.AreEqual(new Vector3(0f, -0.5f, 0f), visual.localPosition);
            Assert.AreEqual(new Vector3(1.25f, 0.625f, 1f), visual.localScale);
        }

        private static GameObject LoadPlayerPrefab()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(prefab, "读不到 " + PlayerPrefabPath);
            return prefab;
        }

        private static Object ReadObject(Object target, string field)
        {
            SerializedProperty property = new SerializedObject(target).FindProperty(field);
            Assert.IsNotNull(property, target.GetType().Name + " 缺少字段 " + field);
            return property.objectReferenceValue;
        }
    }
}
