using D225.Characters;
using D225.Core;
using D225.Interact;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DormLaugher : InteractableBase
{
    private enum Phase { Walking, Laughing, Sulking }

    private const string ResourceName = "D225_DormLaugher";
    private const float WalkSpeed = 0.66f;
    private const float LaughSeconds = 2.5f;
    private const float SulkSeconds = 1.65f;
    private const float FlinchSeconds = 0.19f;
    private const float HearingDistance = 5f;

    private Transform player;
    private Transform tapAnchor;
    private SpriteRenderer art;
    private AudioSource laugh;
    private CharacterClip walkClip;
    private CharacterClip laughClip;
    private CharacterClip sulkClip;
    private Phase phase;
    private float phaseTime;
    private float leftEnd;
    private float rightEnd;
    private bool walkingRight = true;
    private bool audioPaused;

    public override Transform Anchor => tapAnchor;
    public override bool IsActive => base.IsActive && art != null && phase != Phase.Sulking;

    internal void Configure(PlayerHiding target, EncounterGeometry geometry, float rightEnd)
    {
        var frames = Resources.Load<CharacterFrameSet>(ResourceName + "Frames");
        var sound = Resources.Load<AudioClip>(ResourceName + "Laugh");
        walkClip = frames != null ? frames.Get(CharacterPose.Walk) : null;
        laughClip = frames != null ? frames.Get(CharacterPose.Special) : null;
        sulkClip = frames != null ? frames.Get(CharacterPose.Alert) : null;
        if (walkClip == null || laughClip == null || sulkClip == null || sound == null)
        {
            Debug.LogError("[D225] 宿舍笑鬼缺少动作帧或笑声音效。", this);
            enabled = false;
            return;
        }

        SetDisplayName("笑鬼");
        player = target.transform;
        leftEnd = transform.position.x;
        this.rightEnd = rightEnd;

        tapAnchor = new GameObject("Tap Anchor").transform;
        tapAnchor.SetParent(transform, false);
        tapAnchor.localPosition = Vector3.up * 0.64f;

        art = geometry.Art(transform, "Dorm Laugher Art");
        laugh = gameObject.AddComponent<AudioSource>();
        laugh.playOnAwake = false;
        laugh.spatialBlend = 0f;
        laugh.clip = sound;
        UpdateVisual(walkClip);
    }

    protected override InteractionState EvaluateStateCore(InteractionContext context) => InteractionState.Usable;

    public override string GetPrompt(InteractionContext context) =>
        IsActive ? InteractionPrompt.Action("拍打", DisplayName) : string.Empty;

    protected override InteractionResult Execute(InteractionContext context)
    {
        SetPhase(Phase.Sulking);
        UpdateVisual(sulkClip);
        return InteractionResult.Ok("笑鬼低下头，委屈地攥住了手。");
    }

    private void Update()
    {
        if (art == null || player == null) return;

        bool pauseAudio = Time.timeScale == 0f || GameState.BlocksGameplayInput;
        if (pauseAudio != audioPaused)
        {
            audioPaused = pauseAudio;
            if (audioPaused) laugh.Pause();
            else laugh.UnPause();
        }
        if (audioPaused) return;

        phaseTime += Time.deltaTime;
        switch (phase)
        {
            case Phase.Walking:
                Vector3 position = transform.position;
                float destination = walkingRight ? rightEnd : leftEnd;
                position.x = Mathf.MoveTowards(position.x, destination, WalkSpeed * Time.deltaTime);
                transform.position = position;
                if (position.x == destination) SetPhase(Phase.Laughing);
                break;
            case Phase.Laughing:
                UpdateLaughVolume();
                if (phaseTime >= LaughSeconds) FinishPause();
                break;
            case Phase.Sulking:
                if (phaseTime >= SulkSeconds) FinishPause();
                break;
        }

        CharacterClip clip = phase == Phase.Walking ? walkClip : phase == Phase.Laughing ? laughClip : sulkClip;
        UpdateVisual(clip);
    }

    private void FinishPause()
    {
        if (transform.position.x == (walkingRight ? rightEnd : leftEnd)) walkingRight = !walkingRight;
        SetPhase(Phase.Walking);
    }

    private void SetPhase(Phase next)
    {
        phase = next;
        phaseTime = 0f;
        if (next == Phase.Laughing)
        {
            UpdateLaughVolume();
            laugh.Play();
        }
        else
        {
            laugh.Stop();
        }
    }

    private void UpdateLaughVolume()
    {
        float distance = Mathf.Abs(player.position.x - transform.position.x);
        laugh.volume = 0.62f * (1f - Mathf.Clamp01(distance / HearingDistance));
    }

    private void UpdateVisual(CharacterClip clip)
    {
        art.sprite = clip.FrameAtTime(phaseTime);
        art.flipX = walkingRight;
        float height = phase == Phase.Sulking ? Mathf.Lerp(0.91f, 1f, phaseTime / FlinchSeconds) : 1f;
        art.transform.localScale = new Vector3(1f, height, 1f);
    }
}
