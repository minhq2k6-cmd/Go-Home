using UnityEngine;

// Add to the existing dog object. Existing colliders and gameplay scripts remain attached.
[DisallowMultipleComponent]
[AddComponentMenu("GO HOME/Dog Idle And Blink")]
public sealed class GoHomeDogIdle : MonoBehaviour
{
    [Tooltip("Optional. Automatically uses the SpriteRenderer on this object or a child.")]
    public SpriteRenderer sourceRenderer;
    [Tooltip("Head height in atlas pixels. Negative values lower the head. Try -20 to -60.")]
    public float headVerticalOffset = -35f;
    [Range(0f, 6f)] public float headAngle = 2.5f;
    [Min(0.5f)] public float headCycle = 2.8f;
    public Vector2 blinkInterval = new Vector2(2.5f, 5f);
    [Range(0.06f, 0.25f)] public float blinkDuration = 0.12f;
    [Tooltip("Used when this object has no original dog sprite.")]
    public Vector2 standaloneSize = new Vector2(0.8f, 1f);

    private Transform rig, neck;
    private Vector3 restingPosition;
    private SpriteRenderer body, head;
    private Sprite bodySprite, openSprite;
    private readonly SpriteRenderer[] eyelids = new SpriteRenderer[2];
    private readonly Texture2D[] eyelidTextures = new Texture2D[2];
    private readonly Sprite[] eyelidSprites = new Sprite[2];
    private SpriteRenderer hiddenSource;
    private bool oldForceRenderingOff;
    private float phase, untilBlink, remainingBlink;

    private void OnEnable()
    {
        if (rig == null && !Build()) return;
        if (sourceRenderer != null)
        {
            hiddenSource = sourceRenderer;
            oldForceRenderingOff = hiddenSource.forceRenderingOff;
            hiddenSource.forceRenderingOff = true;
        }
        phase = 0f;
        remainingBlink = 0f;
        ScheduleBlink();
        SetBlink(false);
        neck.localRotation = Quaternion.identity;
        neck.localPosition = new Vector3(0f, headVerticalOffset / 100f, 0f);
        rig.gameObject.SetActive(true);
        CopyAppearance();
    }

    private bool Build()
    {
        Texture2D open = Resources.Load<Texture2D>("GoHomeDog/DogOpen");
        Texture2D closed = Resources.Load<Texture2D>("GoHomeDog/DogClosed");
        if (open == null || closed == null || open.width != 1774 || closed.width != 1774
            || open.height != 887 || closed.height != 887)
        {
            Debug.LogError("GO HOME Dog: Import the complete package including Resources/GoHomeDog textures.", this);
            return false;
        }
        if (sourceRenderer == null) sourceRenderer = GetComponent<SpriteRenderer>();
        if (sourceRenderer == null) sourceRenderer = GetComponentInChildren<SpriteRenderer>(true);
        Transform anchor = sourceRenderer != null ? sourceRenderer.transform : transform;
        rig = new GameObject("Dog Animated Visual").transform;
        rig.SetParent(anchor, false);
        // Atlas coordinates are fixed. Sprite.Create uses bottom-left texture coordinates.
        // Head neck = (500,650), body neck = (1300,330), measured from top-left.
        openSprite = MakeSprite(open, new Rect(150, 202, 610, 580), new Vector2(350f/610f,35f/580f));
        bodySprite = MakeSprite(open, new Rect(950,97,680,530), new Vector2(350f/680f,460f/530f));
        body = MakeRenderer("Body", rig, bodySprite);
        neck = new GameObject("Neck Pivot").transform;
        neck.SetParent(rig, false);
        head = MakeRenderer("Head And Blink", neck, openSprite);
        // Only eye-sized overlays change. The original face sprite stays fixed for the entire blink.
        CreateEyePatch(closed, new RectInt(405, 390, 105, 80), 0);
        CreateEyePatch(closed, new RectInt(580, 330, 105, 85), 1);
        SetBlink(false);

        Bounds bounds = bodySprite.bounds;
        bounds.Encapsulate(openSprite.bounds);
        Vector2 targetSize = standaloneSize;
        Vector3 targetCenter = Vector3.zero;
        if (sourceRenderer != null && sourceRenderer.sprite != null)
        {
            targetSize = sourceRenderer.sprite.bounds.size;
            targetCenter = sourceRenderer.sprite.bounds.center;
        }
        Vector3 fit = new Vector3(Mathf.Max(.001f,targetSize.x)/bounds.size.x,
                                  Mathf.Max(.001f,targetSize.y)/bounds.size.y, 1f);
        rig.localScale = fit;
        restingPosition = targetCenter - Vector3.Scale(bounds.center, fit);
        rig.localPosition = restingPosition;
        return true;
    }

    // Top-left atlas coordinates, matching the unchanged head pivot at (500,650).
    // Feathered edges blend the small eyelid patches into the original fur.
    // Texture reads and sprite creation happen once, never during Update.
    private void CreateEyePatch(Texture2D atlas, RectInt topRect, int index)
    {
        Color[] pixels = atlas.GetPixels(topRect.x, atlas.height - topRect.yMax,
                                          topRect.width, topRect.height);
        for (int y = 0; y < topRect.height; y++)
        {
            for (int x = 0; x < topRect.width; x++)
            {
                float edge = Mathf.Min(Mathf.Min(x, topRect.width - 1 - x),
                                       Mathf.Min(y, topRect.height - 1 - y));
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 8f));
                int p = y * topRect.width + x;
                pixels[p].a *= alpha;
            }
        }
        Texture2D texture = new Texture2D(topRect.width, topRect.height, TextureFormat.RGBA32, false);
        texture.name = "Dog Eyelid " + index;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        eyelidTextures[index] = texture;
        Sprite sprite = MakeSprite(texture, new Rect(0, 0, topRect.width, topRect.height), new Vector2(.5f, .5f));
        eyelidSprites[index] = sprite;
        SpriteRenderer renderer = MakeRenderer("Eyelid " + index, head.transform, sprite);
        renderer.transform.localPosition = new Vector3(
            (topRect.x + topRect.width * .5f - 500f) / 100f,
            (650f - topRect.y - topRect.height * .5f) / 100f, 0f);
        renderer.sortingOrder = head.sortingOrder + 1;
        eyelids[index] = renderer;
    }

    private void SetBlink(bool closed)
    {
        for (int i = 0; i < eyelids.Length; i++)
            if (eyelids[i] != null) eyelids[i].gameObject.SetActive(closed);
    }

    private static Sprite MakeSprite(Texture2D texture, Rect rect, Vector2 pivot)
    {
        return Sprite.Create(texture, rect, pivot, 100f, 0, SpriteMeshType.FullRect);
    }

    private static SpriteRenderer MakeRenderer(string label, Transform parent, Sprite sprite)
    {
        GameObject child = new GameObject(label);
        child.transform.SetParent(parent, false);
        SpriteRenderer renderer = child.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = label == "Head And Blink" ? 1 : 0;
        return renderer;
    }

    private void Update()
    {
        if (rig == null) return;
        neck.localPosition = new Vector3(0f, headVerticalOffset / 100f, 0f);
        float dt = Time.deltaTime;
        phase = Mathf.Repeat(phase + dt / Mathf.Max(.5f, headCycle), 1f);
        // Continuous sine motion starts at rest, with no coroutine restarts or abrupt direction changes.
        neck.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(phase*Mathf.PI*2f)*headAngle);
        if (remainingBlink > 0f)
        {
            remainingBlink -= dt;
            if (remainingBlink <= 0f)
            {
                SetBlink(false);
                ScheduleBlink();
            }
        }
        else
        {
            untilBlink -= dt;
            if (untilBlink <= 0f)
            {
                SetBlink(true);
                remainingBlink = Mathf.Max(.06f, blinkDuration);
            }
        }
    }

    private void LateUpdate() { if (rig != null) CopyAppearance(); }

    private void ScheduleBlink()
    {
        float low = Mathf.Max(.5f, Mathf.Min(blinkInterval.x, blinkInterval.y));
        float high = Mathf.Max(low, Mathf.Max(blinkInterval.x, blinkInterval.y));
        untilBlink = Random.Range(low, high);
    }

    private void CopyAppearance()
    {
        if (sourceRenderer == null) return;
        body.sortingLayerID = head.sortingLayerID = sourceRenderer.sortingLayerID;
        body.sortingOrder = sourceRenderer.sortingOrder;
        head.sortingOrder = sourceRenderer.sortingOrder + 1;
        body.color = head.color = sourceRenderer.color;
        body.enabled = head.enabled = sourceRenderer.enabled;
        body.sharedMaterial = head.sharedMaterial = sourceRenderer.sharedMaterial;
        body.maskInteraction = head.maskInteraction = sourceRenderer.maskInteraction;
        for (int i = 0; i < eyelids.Length; i++)
        {
            if (eyelids[i] == null) continue;
            eyelids[i].sortingLayerID = head.sortingLayerID;
            eyelids[i].sortingOrder = head.sortingOrder + 1;
            eyelids[i].color = head.color;
            eyelids[i].enabled = head.enabled;
            eyelids[i].sharedMaterial = head.sharedMaterial;
            eyelids[i].maskInteraction = head.maskInteraction;
        }
        // Reflect the complete rig, preserving the neck/body connection.
        Vector3 scale = rig.localScale;
        scale.x = Mathf.Abs(scale.x) * (sourceRenderer.flipX ? -1f : 1f);
        scale.y = Mathf.Abs(scale.y) * (sourceRenderer.flipY ? -1f : 1f);
        rig.localScale = scale;
        rig.localPosition = new Vector3(restingPosition.x * (sourceRenderer.flipX ? -1f : 1f),
                                        restingPosition.y * (sourceRenderer.flipY ? -1f : 1f), restingPosition.z);
    }

    private void OnDisable()
    {
        if (rig != null) rig.gameObject.SetActive(false);
        if (hiddenSource != null) hiddenSource.forceRenderingOff = oldForceRenderingOff;
        hiddenSource = null;
    }

    private void OnDestroy()
    {
        if (rig != null) Destroy(rig.gameObject);
        if (bodySprite != null) Destroy(bodySprite);
        if (openSprite != null) Destroy(openSprite);
        for (int i = 0; i < eyelids.Length; i++)
        {
            if (eyelidSprites[i] != null) Destroy(eyelidSprites[i]);
            if (eyelidTextures[i] != null) Destroy(eyelidTextures[i]);
        }
    }
}
