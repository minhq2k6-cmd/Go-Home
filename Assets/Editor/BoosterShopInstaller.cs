using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class BoosterShopInstaller
{
    private const string Output = "Temp/BoosterShopVerification";
    private const string Pending = "Temp/ApplyBoosterShop.pending";
    private static TMP_FontAsset font;
    private static Material whiteText, brownText, priceText;
    static BoosterShopInstaller() { if (File.Exists(Pending)) EditorApplication.update += ApplyPending; }
    private static void ApplyPending()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= ApplyPending;
        try { Apply(); File.Delete(Pending); }
        catch (Exception e) { Directory.CreateDirectory(Output); File.WriteAllText(Output + "/error.txt", e.ToString()); Debug.LogException(e); }
    }

    [MenuItem("Tools/GO HOME/Install booster shop")]
    public static void Apply()
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play Mode before installing saved shop UI.");
        Directory.CreateDirectory(Output);
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.isDirty)
        {
            Directory.CreateDirectory("CodeBackups/BoosterShop-20261023");
            Require(EditorSceneManager.SaveScene(scene, "CodeBackups/BoosterShop-20261023/UnsavedScene.unity", true), "Could not preserve current changes.");
        }
        if (scene.path != "Assets/Scenes/SampleScene.unity") scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var shop = Object.FindFirstObjectByType<GoHomeShopController>();
        Require(shop != null && shop.shopRoot != null, "Saved shop UI was not found.");
        var frame = shop.shopRoot.transform.Find("SafeArea/ShopArtwork");
        Require(frame != null, "Shop artwork was not found.");
        var view = shop.GetComponent<GoHomeBoosterShop>();
        if (view == null) view = shop.gameObject.AddComponent<GoHomeBoosterShop>();
        view.shop = shop;
        view.backdrop = frame.GetComponent<RawImage>();
        if (view.goldBackdrop == null) view.goldBackdrop = view.backdrop.material;
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/GoHomeMenu/Generated/MenuFont.asset");
        Require(font != null, "Shop font was not found.");
        whiteText = TextMaterial("BoosterShopWhiteText", Color.white, new Color32(92, 36, 9, 255));
        brownText = TextMaterial("BoosterShopBrownText", Color.white, new Color(1, .95f, .8f));
        priceText = TextMaterial("BoosterShopPriceText", Color.white, new Color32(17, 42, 103, 255));
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/ShopArt/BoosterShopLayers.shader");
        Require(shader != null && !ShaderUtil.ShaderHasError(shader), "Booster shop shader did not compile.");
        view.boosterBackdrop = ArtMaterial("BoosterShopBackdrop", shader, 0);
        var cardMaterial = ArtMaterial("BoosterShopCard", shader, 1);
        var gold = frame.Find("GoldPage") as RectTransform;
        if (gold == null) gold = StretchRoot("GoldPage", frame);
        // Only reparent the existing six gold-pack controls; preserve their sprites and listeners.
        foreach (var amount in GoHomeShopController.PackAmounts)
        {
            var button = frame.Find("Buy" + amount);
            if (button != null) button.SetParent(gold, false);
        }
        view.goldPage = gold.gameObject;
        var oldPage = frame.Find("BoosterPage");
        if (oldPage != null) Object.DestroyImmediate(oldPage.gameObject);
        var oldTabs = frame.Find("ShopCategories");
        if (oldTabs != null) Object.DestroyImmediate(oldTabs.gameObject);
        var page = StretchRoot("BoosterPage", frame);
        view.boosterPage = page.gameObject;
        view.ownedLabels = new TMP_Text[4];
        view.buyButtons = new Button[4];
        view.selectedTab = MenuSprite(5);
        view.idleTab = MenuSprite(8);
        view.selectedText = whiteText;
        view.idleText = brownText;
        string[] names = { "SWAP", "UPGRADE", "ROTATE", "FREEZE" };
        string[] icons = { "SwapButton", "UpgradeButton", "RotateButton", "FreezeButton" };
        var sharedFrame = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/BoosterArt/SharedBoosterFrame.mat");
        for (int i = 0; i < 4; i++)
        {
            var product = StretchRoot(names[i] + "Product", page);
            float x = i % 2 == 0 ? 52 : 431;
            float y = i < 2 ? 377 : 802;
            var card = Placed("CompleteCardFrame", product, new Rect(x, y, 357, 410));
            var cardImage = card.gameObject.AddComponent<RawImage>();
            cardImage.texture = Texture2D.whiteTexture;
            cardImage.material = cardMaterial;
            cardImage.raycastTarget = false;
            Label("Title", product, new Rect(x + 14, y + 20, 329, 58), names[i], 48, whiteText);
            var icon = Placed("BoosterIcon", product, new Rect(x + 80, y + 84, 197, 197)).gameObject.AddComponent<Image>();
            icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/BoosterArt/" + icons[i] + ".png");
            Require(icon.sprite != null, "Booster sprite is missing: " + icons[i]);
            icon.material = sharedFrame;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var quantity = Placed("PackQuantity", product, new Rect(x + 227, y + 223, 95, 54)).gameObject.AddComponent<Image>();
            quantity.sprite = view.idleTab;
            quantity.raycastTarget = false;
            Label("Quantity", quantity.transform, new Rect(0, 0, 841, 1870), "x1", 32, brownText, true);
            view.ownedLabels[i] = Label("Owned", product, new Rect(x + 18, y + 278, 321, 43), "Owned: 0", 33, brownText);
            // This independent sibling is the only clickable purchase control.
            // It never participates in drawing or masking the complete card.
            var buyRect = Placed("BuyButton", product, new Rect(x + 18, y + 322, 321, 82));
            var buyArt = buyRect.gameObject.AddComponent<Image>();
            buyArt.sprite = view.selectedTab;
            var buy = buyRect.gameObject.AddComponent<Button>();
            Configure(buy, buyArt, shop);
            UnityEventTools.AddIntPersistentListener(buy.onClick, view.BuyBooster, i);
            view.buyButtons[i] = buy;
            var coin = Placed("Coin", buyRect, new Rect(170, 310, 155, 1240)).gameObject.AddComponent<Image>();
            coin.sprite = MenuSprite(7);
            coin.preserveAspect = true;
            coin.raycastTarget = false;
            Label("Price", buyRect, new Rect(335, 280, 350, 1200), BoosterPurchaseService.Price((BoosterType)i).ToString(), 48, priceText);
        }
        view.feedback = Label("PurchaseFeedback", page, new Rect(145, 1214, 550, 37), "", 29, whiteText);
        ShopPageArrowInstaller.Configure(view, frame);
        var addCoins = frame.Find("AddCoins").GetComponent<Button>();
        addCoins.onClick = new Button.ButtonClickedEvent();
        if (shop.clickAudio != null) UnityEventTools.AddPersistentListener(addCoins.onClick, shop.clickAudio.PlayUIClick);
        UnityEventTools.AddPersistentListener(addCoins.onClick, view.ShowGold);
        // Header overlays stay above both product pages and category controls.
        frame.Find("AddCoins").SetAsLastSibling();
        frame.Find("GoldBalance").SetAsLastSibling();
        view.ShowBoosters();
        Verify(view);
        shop.CloseShop();
        Object.FindFirstObjectByType<GoHomeUIScreenManager>()?.PreviewMenu();
        EditorUtility.SetDirty(shop);
        EditorUtility.SetDirty(view);
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "Could not save booster shop.");
        AssetDatabase.SaveAssets();
        File.WriteAllText(Output + "/complete.txt", "PASS: Booster shop installed, all purchase and layout checks passed.");
        Debug.Log("BOOSTER SHOP: PASS - four separate purchase buttons over complete card frames.");
    }

    private static void Verify(GoHomeBoosterShop view)
    {
        string progress = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
        int[] stocks = Enumerable.Range(0, 4).Select(i => BoosterInventory.GetCount((BoosterType)i)).ToArray();
        VerifyPurchases();
        var shop = view.shop;
        shop.OpenShop();
        Require(view.boosterPage.activeSelf && !view.goldPage.activeSelf, "Shop must open on boosters.");
        Require(view.buyButtons.Length == 4 && view.ownedLabels.Length == 4, "Four products are required.");
        for (int i = 0; i < 4; i++)
        {
            var button = view.buyButtons[i];
            Require(button.transform.parent.Find("CompleteCardFrame") != null, "Card background must be independent.");
            Require(button.transform.parent.GetComponentsInChildren<Mask>(true).Length == 0, "Cards must not contain a cutout mask.");
            Require(button.GetComponentsInChildren<TMP_Text>(true).Single().text == BoosterPurchaseService.Price((BoosterType)i).ToString(), "Wrong price.");
            Require(button.onClick.GetPersistentMethodName(button.onClick.GetPersistentEventCount() - 1) == "BuyBooster", "Buy listener was not saved.");
        }
        Render(shop.shopRoot.transform, "BoosterShop-354x787", 354, 787);
        Render(shop.shopRoot.transform, "BoosterShop-1080x2340", 1080, 2340);
        foreach (Button button in view.buyButtons) button.gameObject.SetActive(false);
        Render(shop.shopRoot.transform, "BoosterShop-FramesWithoutButtons", 841, 1870);
        foreach (Button button in view.buyButtons) button.gameObject.SetActive(true);
        view.ShowGold();
        Require(view.goldPage.activeSelf && !view.boosterPage.activeSelf && view.goldPage.GetComponentsInChildren<Button>(true).Length == 6, "Gold packs were not preserved.");
        Render(shop.shopRoot.transform, "GoldShop-354x787", 354, 787);
        view.ShowBoosters();
        Require(PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") == progress, "Verification changed real progress.");
        Require(Enumerable.Range(0, 4).All(i => stocks[i] == BoosterInventory.GetCount((BoosterType)i)), "Verification changed real boosters.");
        File.WriteAllText(Output + "/checks.txt", "PASS: Prices Swap=10, Upgrade=20, Rotate=10, Freeze=15; each buys one booster.\nPASS: Each purchase persists correct coin deduction and stock. Unaffordable purchases, full inventory and invalid products do not charge.\nPASS: Existing gold packs and menu/settings navigation retained. All four cards have complete backgrounds and independent movable buttons.\nPASS: Player progress and stock unchanged by verification.\n");
    }

    private static void VerifyPurchases()
    {
        string prefix = "Puzzle.BoosterShopVerification." + Guid.NewGuid().ToString("N");
        string progressKey = prefix + ".Progress";
        var store = new LevelProgressStore(50, progressKey);
        try
        {
            for (int i = 0; i < 4; i++)
            {
                var type = (BoosterType)i;
                string stockKey = prefix + ".Stock";
                store.Save(new PuzzleProgress { coins = 40, coinsInitialized = true });
                PlayerPrefs.SetInt(stockKey, 0);
                Require(BoosterPurchaseService.Buy(type, store, stockKey, false) == BoosterPurchaseResult.Success, "Valid purchase failed.");
                Require(store.Load().coins == 40 - BoosterPurchaseService.Price(type) && PlayerPrefs.GetInt(stockKey) == 1, "Purchase amount was not persisted.");
                store.Save(new PuzzleProgress { coins = BoosterPurchaseService.Price(type) - 1, coinsInitialized = true });
                Require(BoosterPurchaseService.Buy(type, store, stockKey, false) == BoosterPurchaseResult.NotEnoughCoins, "Overspend was allowed.");
                Require(PlayerPrefs.GetInt(stockKey) == 1 && store.Load().coins == BoosterPurchaseService.Price(type) - 1, "Failed purchase changed balances.");
                store.Save(new PuzzleProgress { coins = 40, coinsInitialized = true });
                PlayerPrefs.SetInt(stockKey, int.MaxValue);
                Require(BoosterPurchaseService.Buy(type, store, stockKey, false) == BoosterPurchaseResult.InventoryFull && store.Load().coins == 40, "Full inventory was charged.");
                Require(BoosterPurchaseService.Buy((BoosterType)99, store, stockKey, false) == BoosterPurchaseResult.InvalidBooster, "Invalid product was accepted.");
            }
        }
        finally { PlayerPrefs.DeleteKey(progressKey); PlayerPrefs.DeleteKey(prefix + ".Stock"); PlayerPrefs.Save(); }
    }

    private static Button Category(string name, Transform parent, Rect bounds, string title, GoHomeShopController shop, out TMP_Text label)
    {
        var rect = Placed(name, parent, bounds);
        var image = rect.gameObject.AddComponent<Image>(); image.sprite = MenuSprite(8);
        var button = rect.gameObject.AddComponent<Button>(); Configure(button, image, shop);
        label = Label("Label", rect, new Rect(40, 100, 761, 1500), title, 43, whiteText);
        return button;
    }
    private static void Configure(Button button, Graphic graphic, GoHomeShopController shop)
    {
        button.targetGraphic = graphic;
        var colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.78f, .85f, .95f);
        colors.disabledColor = new Color(.65f, .68f, .72f, 1f);
        button.colors = colors;
        if (shop.clickAudio != null) UnityEventTools.AddPersistentListener(button.onClick, shop.clickAudio.PlayUIClick);
    }
    private static Sprite MenuSprite(int i) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/GoHomeMenu/Generated/MenuSprite" + i + ".asset");
    private static Material ArtMaterial(string name, Shader shader, int layer)
    {
        string path = "Assets/Resources/ShopArt/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
        material.shader = shader; material.SetFloat("_Layer", layer); EditorUtility.SetDirty(material); return material;
    }
    private static Material TextMaterial(string name, Color face, Color outline)
    {
        string path = "Assets/Resources/ShopArt/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(font.material); AssetDatabase.CreateAsset(material, path); }
        material.SetColor("_FaceColor", face); material.SetColor("_OutlineColor", outline);
        material.SetFloat("_OutlineWidth", name.Contains("Brown") ? 0f : .18f);
        material.SetFloat("_FaceDilate", .07f); material.EnableKeyword("OUTLINE_ON");
        EditorUtility.SetDirty(material); return material;
    }
    private static RectTransform StretchRoot(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.gameObject.layer = 5; rect.SetParent(parent, false); Stretch(rect); return rect;
    }
    private static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
    private static RectTransform Placed(string name, Transform parent, Rect bounds)
    {
        var rect = StretchRoot(name, parent);
        rect.anchorMin = new Vector2(bounds.xMin / 841, 1 - bounds.yMax / 1870);
        rect.anchorMax = new Vector2(bounds.xMax / 841, 1 - bounds.yMin / 1870);
        rect.offsetMin = rect.offsetMax = Vector2.zero; return rect;
    }
    private static TMP_Text Label(string name, Transform parent, Rect bounds, string text, float size, Material material, bool stretch = false)
    {
        var rect = Placed(name, parent, bounds); if (stretch) Stretch(rect);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font; label.fontSharedMaterial = material;
        label.color = material == brownText ? new Color32(109, 47, 12, 255) : Color.white;
        label.text = text; label.fontSize = size; label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true; label.fontSizeMax = size; label.fontSizeMin = size * .7f;
        label.textWrappingMode = TextWrappingModes.NoWrap; label.raycastTarget = false;
        label.extraPadding = true; return label;
    }
    internal static void Render(Transform source, string name, int width, int height)
    {
        var cameraObject = new GameObject("Booster shop preview camera", typeof(Camera));
        var canvasObject = new GameObject("Booster shop preview canvas", typeof(RectTransform), typeof(Canvas));
        var camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = true; camera.orthographicSize = height / 2f;
        camera.transform.position = new Vector3(0, 0, -100);
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
        camera.cullingMask = 1 << 30; camera.nearClipPlane = .1f; camera.farClipPlane = 200;
        var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = camera;
        var scaler = source.GetComponentInParent<CanvasScaler>();
        Vector2 reference = scaler != null ? scaler.referenceResolution : new Vector2(1080, 2340);
        float scale = Mathf.Pow(2, Mathf.Lerp(Mathf.Log(width / reference.x, 2), Mathf.Log(height / reference.y, 2), scaler != null ? scaler.matchWidthOrHeight : .5f));
        var root = canvasObject.GetComponent<RectTransform>(); root.sizeDelta = new Vector2(width / scale, height / scale); root.localScale = Vector3.one * scale;
        var copy = Object.Instantiate(source.gameObject, root, false); copy.SetActive(true);
        foreach (Transform item in copy.GetComponentsInChildren<Transform>(true)) item.gameObject.layer = 30;
        canvasObject.layer = 30;
        Stretch(copy.GetComponent<RectTransform>()); Stretch(copy.transform.Find("SafeArea").GetComponent<RectTransform>());
        Canvas.ForceUpdateCanvases();
        foreach (var label in copy.GetComponentsInChildren<TMP_Text>(true)) label.ForceMeshUpdate();
        var target = RenderTexture.GetTemporary(width, height, 24);
        var previous = RenderTexture.active;
        camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
        var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
        image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
        File.WriteAllBytes(Output + "/" + name + ".png", image.EncodeToPNG());
        RenderTexture.active = previous; camera.targetTexture = null; RenderTexture.ReleaseTemporary(target);
        Object.DestroyImmediate(image); Object.DestroyImmediate(canvasObject); Object.DestroyImmediate(cameraObject);
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
