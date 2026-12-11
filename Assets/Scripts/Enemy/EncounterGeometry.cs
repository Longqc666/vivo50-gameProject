using D225.Characters;
using UnityEngine;

/// <summary>创建鬼怪的精灵、提示和素材缺失时的占位表现。</summary>
internal sealed class EncounterGeometry
{
    private readonly Sprite sprite;
    private readonly Material material;
    private readonly SpriteRenderer lightingReference;

    public EncounterGeometry(SpriteRenderer source, SpriteRenderer lightingReference)
    {
        sprite = source.sprite;
        material = source.sharedMaterial;
        this.lightingReference = lightingReference;
    }

    public SpriteRenderer Art(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        MatchCharacterLighting(renderer);
        renderer.sortingOrder = 10;
        return renderer;
    }

    public void MatchCharacterLighting(SpriteRenderer renderer)
    {
        renderer.sharedMaterial = lightingReference != null ? lightingReference.sharedMaterial : material;
        if (lightingReference != null) renderer.sortingLayerID = lightingReference.sortingLayerID;
    }

    public static Sprite FrameAtProgress(CharacterClip clip, float progress)
    {
        int index = Mathf.FloorToInt(Mathf.Clamp01(progress) * clip.FrameCount);
        return clip.FrameAt(Mathf.Min(index, clip.FrameCount - 1));
    }

    public SpriteRenderer Part(Transform parent, string name, Vector2 position, Vector2 size,
        Color color, float angle = 0f, int order = 10)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        go.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = material;
        renderer.sortingOrder = order;
        renderer.color = color;
        return renderer;
    }

    public Transform Beast(Transform parent, out SpriteRenderer ear)
    {
        var root = new GameObject("Hearing Beast Model").transform;
        root.SetParent(parent, false);
        var fur = new Color(0.28f, 0.40f, 0.40f);
        var shade = new Color(0.16f, 0.23f, 0.28f);
        for (int leg = 0; leg < 4; leg++)
            Part(root, "Paw " + (leg + 1), new Vector2(-0.49f + leg * 0.27f, 0.19f),
                new Vector2(0.14f, 0.38f), leg % 2 == 0 ? shade : fur, leg % 2 == 0 ? -17f : 12f);
        Part(root, "Arched back", new Vector2(-0.13f, 0.56f), new Vector2(1.08f, 0.48f), fur, -10f);
        Part(root, "Head", new Vector2(0.47f, 0.47f), new Vector2(0.53f, 0.30f), shade, -11f);
        Part(root, "Far ear", new Vector2(0.32f, 0.73f), new Vector2(0.13f, 0.38f), shade, 40f);
        ear = Part(root, "Near ear", new Vector2(0.46f, 0.73f), new Vector2(0.15f, 0.42f),
            new Color(0.60f, 0.70f, 0.67f), 40f);
        return root;
    }

    public Transform Crawler(Transform parent)
    {
        var root = new GameObject("Crawler Model").transform;
        root.SetParent(parent, false);
        Color plate = new Color(0.68f, 0.51f, 0.33f);
        for (int segment = 0; segment < 4; segment++)
        {
            float x = -0.48f + 0.26f * segment;
            Part(root, "Short legs", new Vector2(x, 0.14f), new Vector2(0.12f, 0.26f),
                new Color(0.38f, 0.28f, 0.23f), segment % 2 == 0 ? 26f : -26f);
            Part(root, "Body plate", new Vector2(x, 0.32f), new Vector2(0.38f, 0.31f),
                plate * (segment % 2 == 0 ? 0.85f : 1f), -11f + 7f * segment);
        }
        Part(root, "Head", new Vector2(0.52f, 0.40f), new Vector2(0.28f, 0.25f), plate);
        Part(root, "Upper antenna", new Vector2(0.71f, 0.55f), new Vector2(0.38f, 0.035f), plate, 30f);
        Part(root, "Lower antenna", new Vector2(0.74f, 0.40f), new Vector2(0.39f, 0.035f), plate, -8f);
        return root;
    }

    public Transform Ambusher(Transform parent)
    {
        var root = new GameObject("Ceiling Ambusher Model").transform;
        root.SetParent(parent, false);
        var hide = new Color(0.44f, 0.36f, 0.51f);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Part(root, "Upper limb", new Vector2(sign * 0.29f, 0.72f),
                new Vector2(0.14f, 0.84f), hide, sign * 34f);
            Part(root, "Lower limb", new Vector2(sign * 0.42f, 0.31f),
                new Vector2(0.11f, 0.75f), hide, -sign * 38f);
        }
        Part(root, "Body", new Vector2(0f, 0.83f), new Vector2(0.38f, 0.83f), hide);
        Part(root, "Head", new Vector2(0f, 0.37f), new Vector2(0.29f, 0.30f),
            new Color(0.72f, 0.65f, 0.72f));
        return root;
    }
}
