using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public class SecretCard : MonoBehaviour
{
    public static event System.Action OnTwigsReleased;
    public static event System.Action OnLeavesReleased;

    private const float RevealEffectDelay = 0.5f;
    private const float RevealSoundLead = 0.5f;

    private SecretRevealState state;
    private bool originalImageEnabled;
    private int remainingLayers;
    private int visibleLayers;
    private Sprite coverWithTwigs;
    private Sprite coverWithLeaves;
    private Sprite[] flyingTwigSprites;
    private Sprite[] flyingLeafSprites;
    private readonly List<GameObject> activeBursts = new List<GameObject>();

    private static readonly Vector2[] TwigOffsets =
    {
        new Vector2(-0.21f, 0.27f),
        new Vector2(0.19f, 0.29f),
        new Vector2(0.24f, 0.03f),
        new Vector2(-0.30f, -0.10f),
        new Vector2(-0.08f, -0.28f),
        new Vector2(0.25f, -0.18f)
    };

    [SerializeField] private SpriteRenderer pathImage;
    [SerializeField] private GameObject coverRoot;
    [SerializeField] private SpriteRenderer coverImage;
    [SerializeField] private TMP_Text coverLabel;

    public bool IsOriginallyNormal => state == null || state.IsOriginallyNormal;
    public bool IsHidden => state != null && !state.IsRevealed;
    public SecretType Type => state != null ? state.Type : SecretType.Normal;

    public void Configure(SecretType type)
    {
        Configure(type, null, null);
    }

    public void Configure(
        SecretType type,
        Sprite twigsSprite,
        Sprite leavesSprite,
        Sprite[] twigDebris = null,
        Sprite[] leafDebris = null)
    {
        if (state != null)
        {
            ClearEffects();
            ShowRealPath();
        }

        coverWithTwigs = twigsSprite;
        coverWithLeaves = leavesSprite;
        flyingTwigSprites = twigDebris;
        flyingLeafSprites = leafDebris;
        pathImage = GetComponent<SpriteRenderer>();
        originalImageEnabled = pathImage != null && pathImage.enabled;
        state = new SecretRevealState(type);
        remainingLayers = state.RequiredOtherPlacements;
        visibleLayers = remainingLayers;

        if (!IsHidden || pathImage == null) return;

        if (coverRoot == null || coverImage == null)
        {
            Debug.LogError("SecretCard: chưa gán Cover Root hoặc Cover Image.", this);
            return;
        }

        pathImage.enabled = false;
        coverRoot.SetActive(true);

        if (coverLabel != null) coverLabel.enabled = false;

        UpdateCoverSprite();
        SyncSorting();
    }

    // count is the number of successful placements in this hand, including this card.
    public void RevealAfterOtherPlacements(int count)
    {
        if (!IsHidden) return;

        int nextLayers = state.RequiredOtherPlacements - Mathf.Max(0, count);
        nextLayers = Mathf.Clamp(nextLayers, 0, remainingLayers);
        if (nextLayers == remainingLayers) return;

        int previousLayers = remainingLayers;
        remainingLayers = nextLayers;
        state.ObserveOtherPlacements(count);
        ScheduleCoverTransition(previousLayers, nextLayers);
    }

    public void Reveal()
    {
        if (state == null)
        {
            ShowRealPath();
            return;
        }

        if (!IsHidden) return;

        int previousLayers = remainingLayers;
        state.Reveal();
        remainingLayers = 0;
        ScheduleCoverTransition(previousLayers, 0);
    }

    private void ScheduleCoverTransition(int previousLayers, int nextLayers)
    {
        if (isActiveAndEnabled)
        {
            StartCoroutine(ApplyCoverAfterDelay(previousLayers, nextLayers));
        }
        else
        {
            ApplyCoverLayers(nextLayers);
        }
    }

    private IEnumerator ApplyCoverAfterDelay(int previousLayers, int nextLayers)
    {
        float effectDelay = Mathf.Max(0f, RevealEffectDelay);
        float soundDelay = Mathf.Clamp(effectDelay - RevealSoundLead, 0f, effectDelay);
        if (soundDelay > 0f)
        {
            yield return new WaitForSeconds(soundDelay);
        }

        // Use the committed layer change so quick placements play each sound once.
        PlayRevealSounds(previousLayers, nextLayers);

        float remainingDelay = effectDelay - soundDelay;
        if (remainingDelay > 0f)
        {
            yield return new WaitForSeconds(remainingDelay);
        }

        // Ignore an older transition if the cover has already opened further.
        if (nextLayers >= visibleLayers) yield break;

        PlayRevealEffects(visibleLayers, nextLayers);
        ApplyCoverLayers(nextLayers);
    }

    private void ApplyCoverLayers(int layers)
    {
        visibleLayers = layers;

        if (visibleLayers == 0)
        {
            ShowRealPath();
        }
        else
        {
            UpdateCoverSprite();
        }
    }

    private void UpdateCoverSprite()
    {
        if (coverImage == null) return;

        bool showTwigs = visibleLayers == 2;
        Sprite sprite = showTwigs ? coverWithTwigs : coverWithLeaves;

        if (sprite == null)
        {
            string path = showTwigs ? "SecretArt/Cover_Twigs" : "SecretArt/Cover_Leaves";
            sprite = Resources.Load<Sprite>(path);
        }

        if (sprite == null)
        {
            Debug.LogError("SecretCard: chưa gán sprite lớp che trên GridManager.", this);
            return;
        }

        coverImage.sprite = sprite;
        coverImage.color = Color.white;
        if (pathImage != null && pathImage.sharedMaterial != null)
        {
            coverImage.sharedMaterial = pathImage.sharedMaterial;
        }
    }

    private void PlayRevealSounds(int previousLayers, int nextLayers)
    {
        if (previousLayers == 2 && nextLayers < 2)
        {
            OnTwigsReleased?.Invoke();
        }

        if (previousLayers > 0 && nextLayers == 0)
        {
            OnLeavesReleased?.Invoke();
        }
    }

    private void PlayRevealEffects(int previousLayers, int nextLayers)
    {
        if (previousLayers == 2 && nextLayers < 2)
        {
            PlayFlyingSprites(flyingTwigSprites, true);
        }

        if (previousLayers > 0 && nextLayers == 0)
        {
            PlayFlyingSprites(flyingLeafSprites, false);
        }
    }

    private void PlayFlyingSprites(Sprite[] sprites, bool twigs)
    {
        if (!isActiveAndEnabled || coverImage == null || coverImage.sprite == null ||
            sprites == null || sprites.Length == 0)
        {
            return;
        }

        Sprite fallback = System.Array.Find(sprites, sprite => sprite != null);
        if (fallback == null) return;

        Bounds bounds = coverImage.sprite.bounds;
        Transform coverTransform = coverImage.transform;
        float width = coverTransform.TransformVector(Vector3.right * bounds.size.x).magnitude;
        float height = coverTransform.TransformVector(Vector3.up * bounds.size.y).magnitude;
        float tileSize = Mathf.Min(width, height);
        if (tileSize <= 0f) return;

        var burst = new GameObject(twigs ? "Flying Secret Twigs" : "Flying Secret Leaves");
        LevelSession.OwnRuntimeObject(burst);
        burst.transform.position = coverTransform.TransformPoint(bounds.center);
        activeBursts.Add(burst);

        int count = twigs ? TwigOffsets.Length : 10;
        var renderers = new SpriteRenderer[count];
        var offsets = new Vector2[count];
        var directions = new Vector2[count];

        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.PI * 2f / count;
            Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 offset = twigs ? TwigOffsets[i] : radial * (i % 2 == 0 ? 0.16f : 0.29f);
            offsets[i] = new Vector2(offset.x * width, offset.y * height);
            directions[i] = offset.normalized;

            var piece = new GameObject(twigs ? "Twig" : "Leaf");
            piece.layer = coverImage.gameObject.layer;
            piece.transform.SetParent(burst.transform, false);
            piece.transform.localPosition = offsets[i];

            SpriteRenderer spriteRenderer = piece.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprites[i % sprites.Length];
            if (spriteRenderer.sprite == null) spriteRenderer.sprite = fallback;
            if (coverImage.sharedMaterial != null)
            {
                spriteRenderer.sharedMaterial = coverImage.sharedMaterial;
            }
            spriteRenderer.sortingLayerID = coverImage.sortingLayerID;
            spriteRenderer.sortingOrder = coverImage.sortingOrder + 2;

            Vector3 spriteSize = spriteRenderer.sprite.bounds.size;
            float maxDimension = Mathf.Max(spriteSize.x, spriteSize.y);
            float pieceSize = tileSize * (twigs ? 0.29f : 0.25f);
            piece.transform.localScale = Vector3.one * (pieceSize / Mathf.Max(0.001f, maxDimension));
            piece.transform.localRotation = Quaternion.Euler(0f, 0f, i * 47f);
            renderers[i] = spriteRenderer;
        }

        StartCoroutine(AnimateFlyingSprites(burst, renderers, offsets, directions, tileSize, twigs));
    }

    private IEnumerator AnimateFlyingSprites(
        GameObject burst,
        SpriteRenderer[] pieces,
        Vector2[] offsets,
        Vector2[] directions,
        float tileSize,
        bool twigs)
    {
        float duration = twigs ? 0.48f : 0.65f;
        float elapsed = 0f;

        while (elapsed < duration && burst != null)
        {
            yield return null;
            if (burst == null) break;

            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float travel = 1f - (1f - progress) * (1f - progress);
            float lift = (twigs ? 0.30f : 0.48f) * Mathf.Sin(progress * Mathf.PI * 0.65f);
            float alpha = 1f - Mathf.InverseLerp(0.45f, 1f, progress);

            for (int i = 0; i < pieces.Length; i++)
            {
                SpriteRenderer piece = pieces[i];
                if (piece == null) continue;

                float distance = (twigs ? 0.70f : 0.95f) + (i % 3) * 0.12f;
                Vector2 flight = directions[i] * (travel * distance);
                flight.y += lift;
                piece.transform.localPosition = offsets[i] + flight * tileSize;

                float spin = (i % 2 == 0 ? 1f : -1f) * (twigs ? 150f : 240f);
                piece.transform.localRotation = Quaternion.Euler(0f, 0f, i * 47f + spin * progress);
                piece.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        activeBursts.Remove(burst);
        if (burst != null) Destroy(burst);
    }

    private void OnEnable()
    {
        if (state != null && visibleLayers != remainingLayers)
        {
            ApplyCoverLayers(remainingLayers);
        }
    }

    private void OnDisable()
    {
        ClearEffects();
    }

    private void ClearEffects()
    {
        StopAllCoroutines();
        foreach (GameObject burst in activeBursts)
        {
            if (burst != null) Destroy(burst);
        }
        activeBursts.Clear();
    }

    private void ShowRealPath()
    {
        if (pathImage != null) pathImage.enabled = originalImageEnabled;
        if (coverRoot != null) coverRoot.SetActive(false);
    }

    private void LateUpdate()
    {
        if (visibleLayers > 0) SyncSorting();
    }

    private void SyncSorting()
    {
        if (pathImage == null || coverImage == null) return;

        coverImage.sortingLayerID = pathImage.sortingLayerID;
        coverImage.sortingOrder = pathImage.sortingOrder + 1;
    }
}
