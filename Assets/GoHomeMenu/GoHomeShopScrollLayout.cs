using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class GoHomeShopScrollLayout : MonoBehaviour
{
    public GoHomeShopCatalog catalog;
    public ScrollRect goldScroll, boosterScroll;
    public RectTransform goldContent, boosterContent;
    public GameObject legacyGoldControls;
    private GoHomeShopController shop;
    private GoHomeBoosterShop pages;
    private int fingerprint;
    private Vector2 lastViewportWidths;
    private bool initialized;
    private readonly List<GameObject> generatedGold = new List<GameObject>();

    public int GoldCount => catalog != null && catalog.goldPacks != null ? catalog.goldPacks.Count : 0;
    public void Initialize(GoHomeShopController owner)
    {
        if (initialized) return;
        shop = owner;
        pages = GetComponent<GoHomeBoosterShop>();
        if (shop == null || pages == null || shop.shopRoot == null) return;
        if (catalog == null) catalog = Resources.Load<GoHomeShopCatalog>("ShopArt/ShopCatalog");
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<GoHomeShopCatalog>();
            catalog.SetDefaults();
        }
        Transform frame = shop.shopRoot.transform.Find("SafeArea/ShopArtwork");
        if (frame == null || pages.goldPage == null || pages.boosterPage == null) return;
        // Both pages use complete wood behind independent, rounded product cards.
        pages.goldBackdrop = pages.boosterBackdrop;
        if (goldScroll == null)
        {
            legacyGoldControls = Make("OriginalGoldControls", pages.goldPage.transform).gameObject;
            var old = new List<Transform>();
            foreach (Transform child in pages.goldPage.transform)
                if (child != legacyGoldControls.transform) old.Add(child);
            foreach (Transform child in old) child.SetParent(legacyGoldControls.transform, false);
            legacyGoldControls.SetActive(false);
            goldScroll = MakeScroll("GoldScroll", pages.goldPage.transform, 3, out var content);
            goldContent = content;
        }
        if (boosterScroll == null)
        {
            var products = new List<RectTransform>();
            foreach (Transform child in pages.boosterPage.transform)
                if (child.name.EndsWith("Product", StringComparison.Ordinal)) products.Add((RectTransform)child);
            boosterScroll = MakeScroll("BoosterScroll", pages.boosterPage.transform, 2, out var content);
            boosterContent = content;
            for (int i = 0; i < products.Count; i++)
            {
                RectTransform product = products[i];
                float x = i % 2 == 0 ? 52 : 431;
                float y = i < 2 ? 377 : 802;
                Vector2 bottomLeft = new Vector2(x, 1870 - y - 410);
                foreach (Transform child in product)
                {
                    var rect = child as RectTransform;
                    if (rect == null) continue;
                    rect.anchorMin = (Vector2.Scale(rect.anchorMin, new Vector2(841, 1870)) - bottomLeft) / new Vector2(357, 410);
                    rect.anchorMax = (Vector2.Scale(rect.anchorMax, new Vector2(841, 1870)) - bottomLeft) / new Vector2(357, 410);
                }
                product.SetParent(boosterContent, false);
                product.localScale = Vector3.one;
            }
        }
        EnsureRewardedBoosterCard();
        initialized = true;
        // Saved cards remain editable in the scene. Runtime rebuild binds the current catalog.
        if (Application.isPlaying || goldContent.childCount == 0) RebuildGold();
        else fingerprint = CatalogFingerprint();
        Canvas.ForceUpdateCanvases();
        RefreshLayout();
    }

    public void RefreshLayout()
    {
        if (!initialized) return;
        UpdateGrid(goldScroll, 3);
        UpdateGrid(boosterScroll, 2);
        if (fingerprint != CatalogFingerprint()) RebuildGold();
        if (goldContent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(goldContent);
        if (boosterContent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(boosterContent);
    }

    private void LateUpdate()
    {
        if (!initialized || shop == null || !shop.IsShowing) return;
        var widths = new Vector2(goldScroll.viewport.rect.width, boosterScroll.viewport.rect.width);
        if ((widths - lastViewportWidths).sqrMagnitude > .1f)
        {
            lastViewportWidths = widths;
            RefreshLayout();
        }
    }

    private static void UpdateGrid(ScrollRect scroll, int columns)
    {
        if (scroll == null || scroll.content == null) return;
        var grid = scroll.content.GetComponent<GridLayoutGroup>();
        float width = scroll.viewport.rect.width;
        if (width < 1) return;
        float scale = width / 801f;
        int pad = Mathf.RoundToInt(8 * scale);
        grid.padding = new RectOffset(pad, pad, pad, pad);
        grid.spacing = new Vector2(20 * scale, 20 * scale);
        grid.cellSize = new Vector2((width - pad * 2 - (columns - 1) * grid.spacing.x) / columns, 410 * scale);
    }

    private void OnEnable()
    {
        if (shop == null) shop = GetComponent<GoHomeShopController>();
        Initialize(shop);
    }

    public void RebuildGold()
    {
        if (goldContent == null) return;
        // Preserve the saved ad card so Inspector edits survive Play and catalog refreshes.
        var rewardCard = goldContent.GetComponentInChildren<GoHomeRewardedAdCard>(true);
        var old = new List<GameObject>();
        foreach (Transform child in goldContent)
            if (rewardCard == null || child != rewardCard.transform) old.Add(child.gameObject);
        foreach (var child in old)
        {
            child.SetActive(false);
            if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
        }
        generatedGold.Clear();
        if (rewardCard == null) CreateRewardedAdCard();
        else
        {
            rewardCard.transform.SetAsFirstSibling();
            var owner = GetComponent<GoHomeRewardedAdController>();
            if (owner == null) owner = gameObject.AddComponent<GoHomeRewardedAdController>();
            rewardCard.Bind(owner);
        }
        for (int i = 0; i < GoldCount; i++)
        {
            var offer = catalog.goldPacks[i];
            if (offer == null || offer.amount <= 0) continue;
            CreateGoldCard(i, offer);
        }
        fingerprint = CatalogFingerprint();
        LayoutRebuilder.ForceRebuildLayoutImmediate(goldContent);
    }


    private void CreateRewardedAdCard()
    {
        var grid = goldContent.GetComponent<ShopProductGridLayout>();
        if (grid != null) grid.fullWidthFirstRow = true;
        var owner = GetComponent<GoHomeRewardedAdController>();
        if (owner == null) owner = gameObject.AddComponent<GoHomeRewardedAdController>();

        RectTransform card = Make("RewardedAdProduct", goldContent);
        var frame = card.gameObject.AddComponent<Image>();
        frame.sprite = Resources.Load<Sprite>("ShopArt/RewardedAd/CompleteFrame");
        frame.material = Resources.Load<Material>("ShopArt/RewardedAd/CompleteFrame");
        frame.raycastTarget = false;
        frame.preserveAspect = false;

        RectTransform buttonRect = Inset("WatchAdButton", card, new Vector2(.4775f, .2275f), new Vector2(.9425f, .5175f));
        var buttonArt = buttonRect.gameObject.AddComponent<Image>();
        buttonArt.sprite = Resources.Load<Sprite>("ShopArt/RewardedAd/WatchAdButton");
        buttonArt.alphaHitTestMinimumThreshold = .1f;
        var button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonArt;
        var colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.8f, .88f, 1);
        colors.disabledColor = new Color(.55f, .55f, .55f);
        button.colors = colors;

        var remaining = Label("Remaining", card, new Vector2(.48f, .075f), new Vector2(.94f, .175f),
            "Remaining: " + owner.Remaining, 34, false);
        remaining.enableAutoSizing = false;
        remaining.overflowMode = TextOverflowModes.Overflow;
        remaining.extraPadding = true;
        var binding = card.gameObject.AddComponent<GoHomeRewardedAdCard>();
        binding.watchButton = button; binding.remainingLabel = remaining;
        binding.Bind(owner);
    }

    public void EnsureRewardedBoosterCard()
    {
        if (boosterContent == null) return;
        var grid = boosterContent.GetComponent<ShopProductGridLayout>();
        if (grid != null) grid.fullWidthFirstRow = true;
        var owner = GetComponent<GoHomeRewardedAdController>();
        if (owner == null) owner = gameObject.AddComponent<GoHomeRewardedAdController>();
        var existing = boosterContent.GetComponentInChildren<GoHomeRewardedBoosterAdCard>(true);
        if (existing != null)
        {
            existing.transform.SetAsFirstSibling();
            existing.Bind(owner);
            return;
        }

        RectTransform card = Make("RewardedBoosterProduct", boosterContent);
        card.SetAsFirstSibling();
        // Approved artwork is complete under the independently movable controls.
        var frame = card.gameObject.AddComponent<RawImage>();
        frame.texture = Resources.Load<Texture2D>("ShopArt/RewardedBooster/CompleteFrame");
        frame.material = Resources.Load<Material>("ShopArt/RewardedBooster/CompleteFrame");
        frame.raycastTarget = false;
        var buttonRect = Inset("WatchAdButton", card, new Vector2(.505f, .19f), new Vector2(.97f, .48f));
        var art = buttonRect.gameObject.AddComponent<Image>();
        art.sprite = Resources.Load<Sprite>("ShopArt/RewardedAd/WatchAdButton");
        art.alphaHitTestMinimumThreshold = .1f;
        var button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = art;
        var colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.8f, .88f, 1);
        colors.disabledColor = new Color(.55f, .55f, .55f);
        button.colors = colors;
        var remaining = Label("Remaining", card, new Vector2(.505f, .075f), new Vector2(.97f, .175f),
            "Remaining: " + owner.RemainingBoosters, 34, false);
        remaining.enableAutoSizing = false;
        remaining.overflowMode = TextOverflowModes.Overflow;
        var binding = card.gameObject.AddComponent<GoHomeRewardedBoosterAdCard>();
        binding.watchButton = button;
        binding.remainingLabel = remaining;
        binding.Bind(owner);
    }

    private void CreateGoldCard(int index, GoHomeShopCatalog.GoldPack offer)
    {
        RectTransform card = Make("GoldPack_" + offer.amount, goldContent);
        generatedGold.Add(card.gameObject);
        var background = card.gameObject.AddComponent<RawImage>();
        var completeFrame = Resources.Load<Sprite>("ShopArt/BoosterProducts/CompleteFrame");
        var productMaterial = Resources.Load<Material>("ShopArt/BoosterProducts/ProductArt");
        if (completeFrame != null)
        {
            background.texture = completeFrame.texture;
            Rect frameRect = completeFrame.textureRect;
            background.uvRect = new Rect(frameRect.x / completeFrame.texture.width, frameRect.y / completeFrame.texture.height,
                frameRect.width / completeFrame.texture.width, frameRect.height / completeFrame.texture.height);
            background.material = productMaterial;
        }
        else
        {
            background.texture = Texture2D.whiteTexture;
            background.material = Resources.Load<Material>("ShopArt/BoosterShopCard");
        }
        background.raycastTarget = false;

        var art = Inset("Illustration", card, new Vector2(.075f, .38f), new Vector2(.925f, .91f)).gameObject.AddComponent<RawImage>();
        art.texture = offer.customArtwork != null ? offer.customArtwork : Resources.Load<Texture2D>("ShopArt/ShopReference");
        int picture = Mathf.Clamp(offer.artworkIndex, 0, 5);
        float[] columns = { 38, 312, 585 };
        Rect crop = new Rect(columns[picture % 3], picture < 3 ? 426 : 840, 220, 178);
        art.uvRect = offer.customArtwork != null ? new Rect(0, 0, 1, 1)
            : new Rect(crop.x / 841, 1 - crop.yMax / 1870, crop.width / 841, crop.height / 1870);
        art.raycastTarget = false;

        Label("GoldAmount", card, new Vector2(.06f, .27f), new Vector2(.94f, .37f),
            offer.amount.ToString("N0", CultureInfo.InvariantCulture), 49, false);
        RectTransform buyRect = Inset("BuyButton", card, new Vector2(.075f, .07f), new Vector2(.925f, .25f));
        var image = buyRect.gameObject.AddComponent<Image>();
        image.sprite = Resources.Load<Sprite>("ShopArt/BoosterProducts/BrownBuyButton") ?? Resources.Load<Sprite>("GoHomeMenu/Generated/MenuSprite5");
        image.material = productMaterial;
        // Generated menu sprites are .asset files and remain stable across screen sizes.
        if (image.sprite == null && pages != null) image.sprite = pages.selectedTab;
        image.type = Image.Type.Simple;
        var button = buyRect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.8f, .88f, 1); button.colors = colors;
        button.onClick.AddListener(() => {
            if (shop.clickAudio != null) shop.clickAudio.PlayUIClick();
            shop.PreviewPack(index);
        });
        Label("Price", buyRect, new Vector2(.025f, .08f), new Vector2(.975f, .93f), offer.price, 34, true);
    }

    private TMP_Text Label(string name, Transform parent, Vector2 min, Vector2 max, string value, float size, bool blue)
    {
        var label = Inset(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = Resources.Load<TMP_FontAsset>("GoHomeMenu/Generated/MenuFont");
        label.fontSharedMaterial = Resources.Load<Material>(blue ? "ShopArt/BoosterShopPriceText" : "ShopArt/BoosterShopBrownText");
        label.text = value;
        label.color = blue ? Color.white : new Color32(111, 50, 16, 255);
        label.fontSize = label.fontSizeMax = size; label.fontSizeMin = size * .55f;
        label.enableAutoSizing = true; label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap; label.raycastTarget = false;
        label.extraPadding = true;
        return label;
    }

    private ScrollRect MakeScroll(string name, Transform parent, int columns, out RectTransform content)
    {
        RectTransform root = Make(name, parent);
        root.anchorMin = new Vector2(20f / 841, 1 - 1214f / 1870);
        root.anchorMax = new Vector2(821f / 841, 1 - 374f / 1870);
        root.offsetMin = root.offsetMax = Vector2.zero;
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = new Color(1, 1, 1, .001f);
        root.gameObject.AddComponent<RectMask2D>();
        var scroll = root.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false; scroll.vertical = true;
        scroll.viewport = root;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.elasticity = .1f; scroll.inertia = true;
        scroll.decelerationRate = .135f; scroll.scrollSensitivity = 45;
        // Match the map's existing gesture/inertia tuning.
        var map = shop.menuSafeArea != null ? shop.menuSafeArea.GetComponentInChildren<ScrollRect>(true) : null;
        if (map != null)
        {
            scroll.elasticity = map.elasticity; scroll.inertia = map.inertia;
            scroll.decelerationRate = map.decelerationRate;
            scroll.scrollSensitivity = map.scrollSensitivity;
        }
        content = Make("Content", root);
        content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one;
        content.pivot = new Vector2(.5f, 1);
        content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
        var grid = content.gameObject.AddComponent<ShopProductGridLayout>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = columns;
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.childAlignment = TextAnchor.UpperCenter;
        grid.padding = new RectOffset(8, 8, 8, 8);
        grid.spacing = new Vector2(20, 20);
        grid.cellSize = new Vector2((801 - 16 - (columns - 1) * 20) / columns, 410);
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;
        return scroll;
    }

    private int CatalogFingerprint()
    {
        unchecked
        {
            int result = GoldCount;
            if (catalog == null || catalog.goldPacks == null) return result;
            foreach (var offer in catalog.goldPacks)
            {
                if (offer == null) continue;
                result = result * 31 + offer.amount;
                result = result * 31 + (offer.price ?? "").GetHashCode();
                result = result * 31 + offer.artworkIndex;
                result = result * 31 + (offer.customArtwork != null ? offer.customArtwork.GetInstanceID() : 0);
            }
            return result;
        }
    }

    private static RectTransform Make(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.gameObject.layer = 5; rect.SetParent(parent, false); return rect;
    }
    private static RectTransform Inset(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = Make(name, parent);
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero; return rect;
    }
}
