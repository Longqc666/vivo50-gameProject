using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace D225.Characters.Tests
{
    public sealed class CharacterAnimationTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in created)
            {
                if (item != null)
                {
                    Object.DestroyImmediate(item);
                }
            }

            created.Clear();
        }

        [Test]
        public void FrameAt_WrapsAroundBothDirections()
        {
            CharacterClip clip = MakeClip("走", 6f, true, 1, 2, 3);

            Assert.AreSame(clip.FrameAt(0), clip.FrameAt(3));
            Assert.AreSame(clip.FrameAt(1), clip.FrameAt(4));
            Assert.AreSame(clip.FrameAt(2), clip.FrameAt(-1));
        }

        [Test]
        public void FrameAtTime_UsesFps()
        {
            CharacterClip clip = MakeClip("走", 4f, true, 1, 2);

            // 4 fps：0~0.25s 第 0 帧，0.25~0.5s 第 1 帧
            Assert.AreSame(clip.FrameAt(0), clip.FrameAtTime(0f));
            Assert.AreSame(clip.FrameAt(0), clip.FrameAtTime(0.24f));
            Assert.AreSame(clip.FrameAt(1), clip.FrameAtTime(0.26f));
        }

        [Test]
        public void FrameAtTime_NonLoop_HoldsLastFrame()
        {
            CharacterClip clip = MakeClip("扑击", 6f, false, 1, 2, 3);

            Assert.AreSame(clip.FrameAt(2), clip.FrameAtTime(10f));
        }

        [Test]
        public void FrameSet_ReturnsOnlyConfiguredPoses()
        {
            CharacterFrameSet set = ScriptableObject.CreateInstance<CharacterFrameSet>();
            created.Add(set);
            set.Configure("主角", MakeClip("站立", 1f, true, 1), MakeClip("走路", 6f, true, 2, 3), null, null, null);

            Assert.IsNotNull(set.Get(CharacterPose.Idle));
            Assert.IsNotNull(set.Get(CharacterPose.Walk));
            Assert.IsNull(set.Get(CharacterPose.Chase));
            Assert.IsFalse(set.Has(CharacterPose.Lunge));
        }

        [Test]
        public void Animator_PlayWithoutPose_FallsBackToIdle()
        {
            CharacterFrameSet set = ScriptableObject.CreateInstance<CharacterFrameSet>();
            created.Add(set);
            set.Configure("鬼怪", MakeClip("站立", 1f, true, 1), null, null, null, null);

            CharacterSpriteAnimator animator = CreateAnimator(set, CharacterPose.Idle);

            Assert.IsTrue(animator.Play(CharacterPose.Chase));
            Assert.AreEqual(CharacterPose.Chase, animator.CurrentPose);
            Assert.AreSame(set.Get(CharacterPose.Idle).FrameAt(0), animator.CurrentSprite);
        }

        [Test]
        public void Animator_SetFacing_FlipsSprite()
        {
            CharacterFrameSet set = ScriptableObject.CreateInstance<CharacterFrameSet>();
            created.Add(set);
            set.Configure("主角", MakeClip("站立", 1f, true, 1), null, null, null, null);

            CharacterSpriteAnimator animator = CreateAnimator(set, CharacterPose.Idle);
            SpriteRenderer renderer = animator.GetComponent<SpriteRenderer>();

            animator.SetFacing(false);
            Assert.IsTrue(renderer.flipX);
            Assert.IsFalse(animator.FaceRight);

            animator.SetFacing(true);
            Assert.IsFalse(renderer.flipX);
        }

        [Test]
        public void PlayerVisual_MapsSpeedToPose()
        {
            CharacterFrameSet set = ScriptableObject.CreateInstance<CharacterFrameSet>();
            created.Add(set);
            set.Configure(
                "主角",
                MakeClip("站立", 1f, true, 1),
                MakeClip("走路", 6f, true, 2, 3),
                MakeClip("奔跑", 9f, true, 4, 5),
                null,
                null);

            GameObject player = new GameObject("PlayerTest");
            created.Add(player);
            player.AddComponent<Rigidbody2D>();
            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(player.transform, false);
            visual.AddComponent<SpriteRenderer>();
            CharacterSpriteAnimator animator = visual.AddComponent<CharacterSpriteAnimator>();
            animator.SetFrameSet(set, CharacterPose.Idle);

            PlayerCharacterVisual presenter = player.AddComponent<PlayerCharacterVisual>();
            presenter.Configure(animator, 0.15f, 3.9f);

            presenter.Evaluate(0f);
            Assert.AreEqual(CharacterPose.Idle, animator.CurrentPose);

            presenter.Evaluate(3.0f);
            Assert.AreEqual(CharacterPose.Walk, animator.CurrentPose);
            Assert.IsTrue(animator.FaceRight);

            presenter.Evaluate(-4.7f);
            Assert.AreEqual(CharacterPose.Run, animator.CurrentPose);
            Assert.IsFalse(animator.FaceRight);
        }

        private CharacterSpriteAnimator CreateAnimator(CharacterFrameSet set, CharacterPose pose)
        {
            GameObject go = new GameObject("AnimatorTest");
            created.Add(go);
            go.AddComponent<SpriteRenderer>();
            CharacterSpriteAnimator animator = go.AddComponent<CharacterSpriteAnimator>();
            animator.SetFrameSet(set, pose);
            return animator;
        }

        /// <summary>用 1×1 小贴图现场造几帧，避免测试依赖美术文件。</summary>
        private CharacterClip MakeClip(string name, float fps, bool loop, int frameSeed)
        {
            return MakeClip(name, fps, loop, new[] { frameSeed });
        }

        private CharacterClip MakeClip(string name, float fps, bool loop, params int[] frameSeeds)
        {
            Sprite[] sprites = new Sprite[frameSeeds.Length];
            for (int i = 0; i < frameSeeds.Length; i++)
            {
                Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                texture.name = name + "_" + frameSeeds[i];
                created.Add(texture);
                Sprite sprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, 4f, 4f),
                    new Vector2(0.5f, 0f),
                    100f);
                sprite.name = texture.name;
                created.Add(sprite);
                sprites[i] = sprite;
            }

            CharacterClip clip = new CharacterClip();
            clip.Configure(name, sprites, fps, loop);
            return clip;
        }
    }
}
