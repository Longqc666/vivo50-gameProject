using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace D225.Interact
{
    /// <summary>
    /// 手电筒（策划案 4-3）：拾取 <c>item.flashlight</c> 后按 F 开关，
    /// 用一盏 2D 聚光灯（Light2D Point）打出锥形光，并播放开关音。
    ///
    /// 灯不挂在玩家节点下面：玩家 Prefab 带 1.6 缩放，挂成子物体会把灯的半径和朝向一起缩放；
    /// 这里在世界里单独建一盏灯，每帧只读玩家坐标，缩放和翻转都不会影响光形。
    /// 灯是运行时对象，玩家被销毁（切场景、重试）时一起销毁，不会漏到下一个场景。
    ///
    /// 只依赖 <see cref="Inventory"/> 和 <see cref="IFlashlightBlocker"/>：
    /// 是否躲藏、是否被锁控制由玩家脚本通过接口告诉它，HUD 通过 <see cref="Toggled"/> /
    /// <see cref="Feedback"/> 订阅，模块之间没有强耦合。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Inventory))]
    [AddComponentMenu("D225/玩家/手电筒 (PlayerFlashlight)")]
    public sealed class PlayerFlashlight : MonoBehaviour
    {
        /// <summary>手电在 ItemData 里的唯一键。</summary>
        public const string DefaultItemId = "item.flashlight";

        [Header("物品与按键")]
        [SerializeField] private string flashlightItemId = DefaultItemId;
        [SerializeField] private KeyCode toggleKey = KeyCode.F;

        [Header("光形")]
        [SerializeField] private Color lightColor = new Color(1f, 0.93f, 0.76f, 1f);
        [SerializeField, Min(0f)] private float lightIntensity = 1.35f;
        [SerializeField, Min(0.1f)] private float outerRadius = 5f;
        [SerializeField, Min(0f)] private float innerRadius = 0.35f;
        [SerializeField, Range(0f, 360f)] private float innerAngle = 26f;
        [SerializeField, Range(0f, 360f)] private float outerAngle = 58f;
        [SerializeField, Range(0f, 1f)] private float falloffIntensity = 0.45f;

        [Tooltip("光锥起点：相对玩家脚底（根节点）的偏移。x 会按朝向左右翻转。")]
        [SerializeField] private Vector2 shoulderOffset = new Vector2(0.2f, 1.4f);

        [Header("开关反馈")]
        [SerializeField] private AudioClip toggleClip;
        [SerializeField, Range(0f, 1f)] private float toggleVolume = 0.85f;
        [SerializeField] private string missingItemMessage = "身上没有手电筒，先去桌上找找。";
        [SerializeField] private string switchOnMessage = "手电筒：开（再按 F 关闭）";
        [SerializeField] private string switchOffMessage = "手电筒：关";

        [Header("初始状态")]
        [Tooltip("一般保持关闭；打开时要求背包里已经拿到手电。")]
        [SerializeField] private bool startOn;

        private Inventory inventory;
        private Rigidbody2D body;
        private IFlashlightBlocker[] blockers = new IFlashlightBlocker[0];
        private Light2D beam;
        private AudioSource audioSource;
        private int facing = 1;
        private bool isOn;
        private bool initialized;
        private string lastFeedback;
        private readonly List<RaycastHit2D> illuminationHits = new List<RaycastHit2D>();

        /// <summary>手电当前是否打开（不代表一定看得见：躲藏时会被压暗）。</summary>
        public bool IsOn => isOn;

        /// <summary>背包里是否已经有手电。</summary>
        public bool HasFlashlight => inventory != null && inventory.Has(flashlightItemId);

        /// <summary>运行时那盏 2D 聚光灯，测试和调试用。</summary>
        public Light2D BeamLight
        {
            get
            {
                Initialize();
                return beam;
            }
        }

        /// <summary>当前朝向：1 向右，-1 向左。</summary>
        public int Facing
        {
            get
            {
                Initialize();
                return facing;
            }
        }

        public string FlashlightItemId => flashlightItemId;

        public KeyCode ToggleKey => toggleKey;

        public AudioClip ToggleClip => toggleClip;

        /// <summary>最近一条给玩家看的反馈（HUD 也会通过事件收到）。</summary>
        public string LastFeedback => lastFeedback;

        /// <summary>开 / 关状态变化。</summary>
        public event Action<bool> Toggled;

        /// <summary>需要弹给玩家看的文字（没有手电、开关成功）。</summary>
        public event Action<string> Feedback;

        /// <summary>判定目标是否在当前光锥内，并检查实体墙与视线遮挡物。</summary>
        public bool Illuminates(Vector2 point)
        {
            if (beam == null || !beam.enabled || IsBeamBlocked) return false;

            Vector2 origin = beam.transform.position;
            Vector2 offset = point - origin;
            float distance = offset.magnitude;
            if (distance < 0.001f) return true;
            if (distance > outerRadius || Vector2.Angle(beam.transform.up, offset) > outerAngle * 0.5f)
                return false;

            int curtainLayer = LayerMask.NameToLayer("VisionBlocker");
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(LayerMask.GetMask("Default", "VisionBlocker"));
            Physics2D.Raycast(origin, offset / distance, filter, illuminationHits, distance);
            foreach (RaycastHit2D hit in illuminationHits)
            {
                Collider2D collider = hit.collider;
                if (!collider.transform.IsChildOf(transform) &&
                    (!collider.isTrigger || collider.gameObject.layer == curtainLayer))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// 现在能否切换：暂停（timeScale = 0）、躲藏、被抓或控制锁定时都不行。
        /// 光束是否显示单独判断，暂停时已经亮着的灯不会突然黑掉。
        /// </summary>
        public bool IsBlocked
        {
            get
            {
                Initialize();

                if (Time.timeScale <= 0f)
                {
                    return true;
                }

                return IsBeamBlocked;
            }
        }

        private bool IsBeamBlocked
        {
            get
            {
                for (int i = 0; i < blockers.Length; i++)
                {
                    if (blockers[i] != null && blockers[i].BlocksFlashlight)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        private void Awake()
        {
            Initialize();
        }

        private void OnDestroy()
        {
            DisposeBeam();
        }

        /// <summary>
        /// 销毁运行时那盏灯。玩家被销毁（切场景、重试）时由 OnDestroy 自动调用；
        /// 公开出来也让 EditMode 测试能验证「灯不会漏在场景里」。
        /// </summary>
        public void DisposeBeam()
        {
            if (beam == null)
            {
                return;
            }

            // EditMode 里 Destroy 不会真的删对象，只能 DestroyImmediate；
            // 运行时仍然走 Destroy，避免在播放中同步销毁造成卡顿。
            if (Application.isPlaying)
            {
                Destroy(beam.gameObject);
            }
            else
            {
                DestroyImmediate(beam.gameObject);
            }

            beam = null;
        }

        /// <summary>懒惰初始化：EditMode 测试不会走 Awake，公开方法会先调这里。</summary>
        public void Initialize()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;
            inventory = GetComponent<Inventory>();
            body = GetComponent<Rigidbody2D>();
            RefreshBlockers();
            EnsureAudio();
            EnsureBeam();

            isOn = startOn && HasFlashlight;
            ApplyBeamState();
        }

        /// <summary>玩家脚本或测试动态增删阻挡者后重新收集一次。</summary>
        public void RefreshBlockers()
        {
            blockers = GetComponents<IFlashlightBlocker>();
        }

        private void Update()
        {
            Initialize();

            TrackFacing();
            ApplyBeamState();

            if (Input.GetKeyDown(toggleKey))
            {
                Toggle();
            }
        }

        /// <summary>
        /// 切换开关。返回是否真的切换了：没有手电或被挡住时返回 false，并给出原因。
        /// 供 F 键、测试和以后的「背包里点使用」共用。
        /// </summary>
        public bool Toggle()
        {
            Initialize();

            if (!HasFlashlight)
            {
                PlayClick(0.35f);
                Report(missingItemMessage);
                return false;
            }

            if (IsBlocked)
            {
                return false;
            }

            SetOn(!isOn);
            PlayClick(1f);
            Report(isOn ? switchOnMessage : switchOffMessage);
            return true;
        }

        /// <summary>直接设定开关（不播音效、不弹反馈），返回状态是否变化。</summary>
        public bool SetOn(bool on)
        {
            Initialize();

            bool changed = isOn != on;
            isOn = on;
            ApplyBeamState();

            if (changed)
            {
                Toggled?.Invoke(isOn);
            }

            return changed;
        }

        /// <summary>朝向变化时调用：光锥立刻转到对应方向。</summary>
        public void FaceDirection(int direction)
        {
            if (direction == 0)
            {
                return;
            }

            facing = direction > 0 ? 1 : -1;
            ApplyLightTransform();
        }

        private void TrackFacing()
        {
            // 先看实际速度：碰撞、击退时速度比按键更可信；站定后再看输入，避免松手后朝向乱跳。
            if (body != null && Mathf.Abs(body.velocity.x) > 0.05f)
            {
                facing = body.velocity.x > 0f ? 1 : -1;
                return;
            }

            float horizontal = Input.GetAxisRaw("Horizontal");
            if (Mathf.Abs(horizontal) > 0.01f)
            {
                facing = horizontal > 0f ? 1 : -1;
            }
        }

        private void EnsureBeam()
        {
            if (beam != null)
            {
                return;
            }

            GameObject lightObject = new GameObject("Flashlight Beam 2D");
            lightObject.transform.SetParent(null, false);

            beam = lightObject.AddComponent<Light2D>();
            beam.lightType = Light2D.LightType.Point;
            beam.blendStyleIndex = 0;
            beam.color = lightColor;
            beam.intensity = lightIntensity;
            beam.pointLightInnerRadius = innerRadius;
            beam.pointLightOuterRadius = outerRadius;
            beam.pointLightInnerAngle = innerAngle;
            beam.pointLightOuterAngle = outerAngle;
            beam.falloffIntensity = falloffIntensity;
            beam.shadowsEnabled = false;
            beam.volumetricShadowsEnabled = false;
            beam.lightOrder = 1;

            ApplyLightTransform();
        }

        private void EnsureAudio()
        {
            if (toggleClip == null)
            {
                return;
            }

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }

            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
        }

        private void ApplyBeamState()
        {
            if (beam == null)
            {
                return;
            }

            beam.enabled = isOn && HasFlashlight && !IsBeamBlocked;
            ApplyLightTransform();
        }

        private void ApplyLightTransform()
        {
            if (beam == null)
            {
                return;
            }

            Vector3 origin = transform.position;
            float side = facing >= 0 ? 1f : -1f;
            beam.transform.position = new Vector3(
                origin.x + shoulderOffset.x * side,
                origin.y + shoulderOffset.y,
                origin.z
            );

            // URP 2D 的点光锥以本地 +Y 为中心，向右照就是绕 Z 转 -90°。
            beam.transform.rotation = Quaternion.Euler(0f, 0f, side > 0f ? -90f : 90f);
        }

        private void PlayClick(float volumeScale)
        {
            if (toggleClip == null || audioSource == null)
            {
                return;
            }

            audioSource.PlayOneShot(toggleClip, Mathf.Clamp01(toggleVolume * volumeScale));
        }

        private void Report(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            lastFeedback = message;
            Feedback?.Invoke(message);
        }
    }
}
