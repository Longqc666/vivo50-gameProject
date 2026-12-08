using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using D225.Interact;

namespace D225.Interact.Tests
{
    /// <summary>
    /// 手电筒行为：没有物品时拒绝、拾取后 F 开关、光锥朝向、躲藏/暂停阻挡、销毁时不漏灯。
    /// 场景里的真实按键由 PlayerController 的输入处理，这里直接调 Toggle/FaceDirection，
    /// 不依赖 Input 状态，EditMode 里也能稳定跑。
    /// </summary>
    public sealed class PlayerFlashlightTests
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";

        private TestWorld world;
        private PlayerFlashlight flashlight;
        private ItemData flashlightItem;

        [SetUp]
        public void SetUp()
        {
            world = new TestWorld();
            world.Actor.AddComponent<Rigidbody2D>();

            flashlight = world.Actor.AddComponent<PlayerFlashlight>();
            flashlight.Initialize();

            flashlightItem = world.Item(PlayerFlashlight.DefaultItemId, "手电筒", ItemCategory.Tool);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            world.Dispose();
        }

        private void GiveFlashlight()
        {
            Assert.IsTrue(world.Inventory.TryAdd(flashlightItem, out string reason), reason);
            Assert.IsTrue(flashlight.HasFlashlight);
        }

        [Test]
        public void StartsOffWithoutFlashlight_AndBeamIsHidden()
        {
            Assert.IsFalse(flashlight.HasFlashlight);
            Assert.IsFalse(flashlight.IsOn);
            Assert.IsNotNull(flashlight.BeamLight);
            Assert.IsFalse(flashlight.BeamLight.enabled);
        }

        [Test]
        public void BeamUsesConePointLight()
        {
            Light2D beam = flashlight.BeamLight;

            Assert.AreEqual(Light2D.LightType.Point, beam.lightType);
            Assert.Greater(beam.pointLightOuterAngle, beam.pointLightInnerAngle);
            Assert.Greater(beam.pointLightOuterRadius, beam.pointLightInnerRadius);
            Assert.AreEqual(1, beam.lightOrder);
        }

        [Test]
        public void ToggleWithoutFlashlight_ShowsHintAndStaysOff()
        {
            Assert.IsFalse(flashlight.Toggle());
            Assert.IsFalse(flashlight.IsOn);
            StringAssert.Contains("手电筒", flashlight.LastFeedback);
        }

        [Test]
        public void ToggleWithFlashlight_TurnsBeamOnAndOff()
        {
            GiveFlashlight();

            Assert.IsTrue(flashlight.Toggle());
            Assert.IsTrue(flashlight.IsOn);
            Assert.IsTrue(flashlight.BeamLight.enabled);
            StringAssert.Contains("开", flashlight.LastFeedback);

            Assert.IsTrue(flashlight.Toggle());
            Assert.IsFalse(flashlight.IsOn);
            Assert.IsFalse(flashlight.BeamLight.enabled);
            StringAssert.Contains("关", flashlight.LastFeedback);
        }

        [Test]
        public void BeamTurnsToFaceDirection()
        {
            GiveFlashlight();

            flashlight.FaceDirection(1);
            Assert.Greater(flashlight.BeamLight.transform.up.x, 0.99f);

            flashlight.FaceDirection(-1);
            Assert.Less(flashlight.BeamLight.transform.up.x, -0.99f);
            Assert.AreEqual(-1, flashlight.Facing);
        }

        [Test]
        public void BlockerPreventsToggle_AndSuppressesBeam()
        {
            GiveFlashlight();

            FakeFlashlightBlocker blocker = world.Actor.AddComponent<FakeFlashlightBlocker>();
            blocker.BlocksFlashlight = true;
            flashlight.RefreshBlockers();

            Assert.IsTrue(flashlight.IsBlocked);
            Assert.IsFalse(flashlight.Toggle());
            Assert.IsFalse(flashlight.IsOn);
        }

        [Test]
        public void PausedTimePreventsToggle()
        {
            GiveFlashlight();

            Time.timeScale = 0f;
            Assert.IsFalse(flashlight.Toggle());
            Assert.IsFalse(flashlight.IsOn);
        }

        [Test]
        public void DisposeBeam_RemovesRuntimeLight()
        {
            GiveFlashlight();
            flashlight.Toggle();

            Light2D beam = flashlight.BeamLight;
            flashlight.DisposeBeam();

            Assert.IsTrue(beam == null, "手电的灯没有销毁，会漏到下一个场景。");
        }

        [Test]
        public void PlayerPrefab_HasFlashlightWiredToFKey()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(prefab, "找不到 Player.prefab");

            PlayerFlashlight wired = prefab.GetComponent<PlayerFlashlight>();
            Assert.IsNotNull(wired, "Player.prefab 上没有 PlayerFlashlight，游戏里按 F 不会有反应。");

            SerializedObject so = new SerializedObject(wired);
            Assert.AreEqual(PlayerFlashlight.DefaultItemId, so.FindProperty("flashlightItemId").stringValue);
            Assert.AreEqual((int)KeyCode.F, so.FindProperty("toggleKey").intValue);
            Assert.IsNotNull(so.FindProperty("toggleClip").objectReferenceValue, "手电开关没有音效。");
        }

        private sealed class FakeFlashlightBlocker : MonoBehaviour, IFlashlightBlocker
        {
            public bool BlocksFlashlight { get; set; }
        }
    }
}
