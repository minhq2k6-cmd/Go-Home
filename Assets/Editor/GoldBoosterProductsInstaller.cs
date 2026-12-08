using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class GoldBoosterProductsInstaller
{
    const string Output = "Temp/GoldBoosterProducts";
    const string Art = "Assets/Resources/ShopArt/BoosterProducts/";
    static GoldBoosterProductsInstaller()
    {
        if (File.Exists(Output + "/AfterCompile.pending"))
        {
            File.Delete(Output + "/AfterCompile.pending");
            File.WriteAllText(Output + "/Apply.pending", "Apply approved four booster cards");
        }
        EditorApplication.update += Check;
    }
    static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    static void Check()
    {
        if (!File.Exists(Output + "/Apply.pending") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(Output + "/Apply.pending");
        try { Apply(); }
        catch (Exception e) { File.WriteAllText(Output + "/error.txt", e.ToString()); Debug.LogException(e); }
    }
    [MenuItem("Tools/GO HOME/Apply approved gold booster product cards")]
    public static void Apply()
    {
        Directory.CreateDirectory(Output);
        Directory.CreateDirectory("Temp/BoosterShopVerification");
        GameplayReplayVerifier.ValidateGameplayReferences();
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Require(scene.path == "Assets/Scenes/SampleScene.unity", "Open SampleScene.");
        if (scene.isDirty) Require(EditorSceneManager.SaveScene(scene, "CodeBackups/GoldBoosterProducts-20261023/UnsavedScene.unity", true), "Could not preserve unsaved edits.");
        var view = Object.FindFirstObjectByType<GoHomeBoosterShop>(FindObjectsInactive.Include);
        Require(view != null && view.buyButtons.Length == 4, "Four booster products required.");
        var layout = view.GetComponent<GoHomeShopScrollLayout>();
        var coinAd = layout.goldContent.GetComponentInChildren<GoHomeRewardedAdCard>(true);
        var boosterAd = layout.boosterContent.GetComponentInChildren<GoHomeRewardedBoosterAdCard>(true);
        string coinBefore = Snapshot(coinAd.transform), adBefore = Snapshot(boosterAd.transform);
        string progress = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
        int[] stock = Enumerable.Range(0, 4).Select(i => BoosterInventory.GetCount((BoosterType)i)).ToArray();
        int coins = CoinWallet.Balance;
        string[] events = view.buyButtons.Select(b => JsonUtility.ToJson(b.onClick)).ToArray();
        Rect[] bounds = ImportAtlas();
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Art + "ProductArt.shader");
        Require(shader != null && !ShaderUtil.ShaderHasError(shader), "Product shader failed.");
        var material = AssetDatabase.LoadAssetAtPath<Material>(Art + "ProductArt.mat");
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, Art + "ProductArt.mat"); }
        material.shader = shader; EditorUtility.SetDirty(material);
        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Atlas.png");
        var buttonSprite = Resources.Load<Sprite>("ShopArt/BoosterProducts/BrownBuyButton") ?? AssetDatabase.LoadAssetAtPath<Sprite>(Art + "BuyButton.asset");
        var titleMaterial = Resources.Load<Material>("ShopArt/BoosterShopWhiteText");
        var priceMaterial = Resources.Load<Material>("ShopArt/BoosterShopPriceText");
        string[] titles = { "SWAP", "UPGRADE", "ROTATE", "FREEZE" };
        for (int i = 0; i < 4; i++)
        {
            var button = view.buyButtons[i];
            var product = button.transform.parent;
            Require(product.name == titles[i] + "Product", "Product order changed.");
            var frame = product.Find("CompleteCardFrame").GetComponent<RawImage>();
            Require(frame != null && frame.transform.parent == product, "Independent complete frame missing.");
            frame.texture = atlas;
            frame.uvRect = new Rect(bounds[0].x / atlas.width, bounds[0].y / atlas.height, bounds[0].width / atlas.width, bounds[0].height / atlas.height);
            frame.material = material; frame.color = Color.white; frame.raycastTarget = false;
            Place((RectTransform)frame.transform, Vector2.zero, Vector2.one);
            frame.transform.SetAsFirstSibling();
            StyleLabel(product.Find("Title"), new Vector2(.06f, .825f), new Vector2(.94f, .955f), 48, titleMaterial);
            Place((RectTransform)product.Find("BoosterIcon"), new Vector2(.235f, .365f), new Vector2(.765f, .795f));
            Place((RectTransform)product.Find("PackQuantity"), new Vector2(.64f, .365f), new Vector2(.90f, .475f));
            var quantity = product.Find("PackQuantity/Quantity").GetComponent<TMP_Text>();
            Place(quantity.rectTransform, Vector2.zero, Vector2.one);
            quantity.fontSize = 32; quantity.enableAutoSizing = false; quantity.alignment = TextAlignmentOptions.Center;
            StyleLabel(product.Find("Owned"), new Vector2(.07f, .267f), new Vector2(.93f, .345f), 33, null);
            Place((RectTransform)button.transform, new Vector2(.085f, .065f), new Vector2(.915f, .25f));
            var image = button.GetComponent<Image>();
            image.sprite = buttonSprite; image.material = material; image.type = Image.Type.Simple;
            image.preserveAspect = false; image.color = Color.white; image.raycastTarget = true;
            image.alphaHitTestMinimumThreshold = .1f; button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.82f, .9f, 1);
            colors.disabledColor = new Color(.78f, .82f, .9f, 1);
            button.colors = colors;
            Place((RectTransform)button.transform.Find("Coin"), new Vector2(.18f, .14f), new Vector2(.36f, .86f));
            StyleLabel(button.transform.Find("Price"), new Vector2(.43f, .08f), new Vector2(.78f, .92f), 48, priceMaterial);
            Require(button.transform.Find("Price").GetComponent<TMP_Text>().text == BoosterPurchaseService.Price((BoosterType)i).ToString(), "Saved price mismatch.");
            Require(JsonUtility.ToJson(button.onClick) == events[i], "Purchase listener changed.");
            Require(product.GetComponentsInChildren<Mask>(true).Length == 0, "Frame cutout mask found.");
            foreach (var component in product.GetComponentsInChildren<Component>(true)) if (component != null) EditorUtility.SetDirty(component);
        }
        Require(Snapshot(coinAd.transform) == coinBefore && Snapshot(boosterAd.transform) == adBefore, "Rewarded ad cards changed.");
        Require(layout.boosterContent.childCount == 5, "Booster offer count changed.");
        Require(PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") == progress && CoinWallet.Balance == coins
            && Enumerable.Range(0, 4).All(i => BoosterInventory.GetCount((BoosterType)i) == stock[i]), "Player data changed.");
        GameplayReplayVerifier.ValidateGameplayReferences();
        VerifyFrame(atlas, bounds[0]);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "Could not save approved cards.");
        RenderPreviews(view, layout, scene);
        Require(PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") == progress && CoinWallet.Balance == coins
            && Enumerable.Range(0, 4).All(i => BoosterInventory.GetCount((BoosterType)i) == stock[i]), "Preview changed player data.");
        GameplayReplayVerifier.ValidateGameplayReferences();
        Require(EditorSceneManager.SaveScene(scene), "Could not save restored shop preview state.");
        if (File.Exists(Output + "/error.txt")) File.Delete(Output + "/error.txt");
        File.WriteAllText(Output + "/complete.txt", "PASS: All four approved gold product frames and separate blue/gold purchase buttons installed. Original booster icons, prices (10/20/10/15), quantities, inventory bindings and purchase listeners preserved. Opaque cream fills cover the full area behind buttons. Native previews of both rows, moved button and hidden controls rendered. Rewarded ad cards, progress, coins, stock and gameplay references unchanged.");
        Debug.Log("GOLD BOOSTER PRODUCT CARDS: PASS");
    }
    static void RenderPreviews(GoHomeBoosterShop view, GoHomeShopScrollLayout layout, UnityEngine.SceneManagement.Scene scene)
    {
        bool root = view.shop.shopRoot.activeSelf, gold = view.goldPage.activeSelf, booster = view.boosterPage.activeSelf;
        string category = view.categoryLabel.text;
        var backdrop = view.backdrop.material;
        Vector2 scroll = layout.boosterContent.anchoredPosition;
        var menuRect = (RectTransform)view.buyButtons[0].transform;
        Vector2 position = menuRect.anchoredPosition;
        bool[] active = view.buyButtons.Select(b => b.gameObject.activeSelf).ToArray();
        try
        {
            view.shop.shopRoot.SetActive(true);
            view.goldPage.SetActive(false); view.boosterPage.SetActive(true);
            view.categoryLabel.text = "BOOSTERS"; view.backdrop.material = view.boosterBackdrop;
            Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(layout.boosterContent);
            layout.boosterScroll.verticalNormalizedPosition = 1;
            BoosterShopInstaller.Render(view.shop.shopRoot.transform, "GoldProducts-Top", 354, 787);
            layout.boosterScroll.verticalNormalizedPosition = 0;
            BoosterShopInstaller.Render(view.shop.shopRoot.transform, "GoldProducts-Bottom", 354, 787);
            foreach (var button in view.buyButtons) button.gameObject.SetActive(false);
            BoosterShopInstaller.Render(view.shop.shopRoot.transform, "GoldProducts-CompleteFramesWithoutButtons", 841, 1870);
            for (int i = 0; i < 4; i++) view.buyButtons[i].gameObject.SetActive(active[i]);
            menuRect.anchoredPosition += new Vector2(0, 22);
            layout.boosterScroll.verticalNormalizedPosition = .35f;
            BoosterShopInstaller.Render(view.shop.shopRoot.transform, "GoldProducts-MovedButton", 841, 1870);
        }
        finally
        {
            menuRect.anchoredPosition = position;
            for (int i = 0; i < 4; i++) view.buyButtons[i].gameObject.SetActive(active[i]);
            layout.boosterContent.anchoredPosition = scroll;
            view.goldPage.SetActive(gold); view.boosterPage.SetActive(booster);
            view.categoryLabel.text = category; view.backdrop.material = backdrop;
            view.shop.shopRoot.SetActive(root);

        }
    }
    static string Snapshot(Transform root)
    {
        return string.Join("\n", root.GetComponentsInChildren<Component>(true).Where(c => c != null).Select(c => c.GetInstanceID() + ":" + EditorJsonUtility.ToJson(c)));
    }
    static void Place(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
    static void StyleLabel(Transform item, Vector2 min, Vector2 max, float size, Material material)
    {
        var label = item.GetComponent<TMP_Text>();
        Place(label.rectTransform, min, max);
        if (material != null) label.fontSharedMaterial = material;
        label.fontSize = size; label.enableAutoSizing = false;
        label.alignment = TextAlignmentOptions.Center; label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow; label.extraPadding = true;
        label.raycastTarget = false;
    }
    static void VerifyFrame(Texture2D texture, Rect frame)
    {
        foreach (float x in new[] { .2f, .5f, .8f })
        foreach (float y in new[] { .12f, .22f, .5f })
        {
            Color pixel = texture.GetPixel((int)(frame.x + x * frame.width), (int)(frame.y + y * frame.height));
            Require(pixel.a > .8f && pixel.r > .8f && pixel.g > .65f && pixel.b > .3f, "Frame is not filled beneath the independent button.");
        }
    }
    static Rect[] ImportAtlas()
    {
        string path = Art + "Atlas.png";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default; importer.isReadable = true;
        importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 2048; importer.SaveAndReimport();
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Color32[] pixels = texture.GetPixels32();
        int width = texture.width, height = texture.height, start = -1;
        var runs = new List<Vector2Int>();
        for (int y = 0; y <= height; y++)
        {
            int count = 0;
            if (y < height) for (int x = 0; x < width; x++) if (pixels[y * width + x].a > 128) count++;
            bool on = count > width / 30;
            if (on && start < 0) start = y;
            if (!on && start >= 0) { if (y - start > height / 14) runs.Add(new Vector2Int(start, y)); start = -1; }
        }
        Require(runs.Count == 2, "Expected separate complete frame and button silhouettes.");
        runs.Sort((a, b) => (b.y - b.x).CompareTo(a.y - a.x));
        var bounds = new Rect[2];
        string[] names = { "CompleteFrame", "BuyButton" };
        for (int i = 0; i < 2; i++)
        {
            int left = width, right = -1;
            for (int y = runs[i].x; y < runs[i].y; y++)
            for (int x = 0; x < width; x++)
                if (pixels[y * width + x].a > 128) { left = Mathf.Min(left, x); right = Mathf.Max(right, x); }
            bounds[i] = new Rect(Mathf.Max(0, left - 2), Mathf.Max(0, runs[i].x - 2), Mathf.Min(width, right + 3) - Mathf.Max(0, left - 2), Mathf.Min(height, runs[i].y + 2) - Mathf.Max(0, runs[i].x - 2));
            var sprite = Sprite.Create(texture, bounds[i], new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect); sprite.name = names[i];
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(Art + names[i] + ".asset");
            if (existing != null) { EditorUtility.CopySerialized(sprite, existing); Object.DestroyImmediate(sprite); EditorUtility.SetDirty(existing); }
            else AssetDatabase.CreateAsset(sprite, Art + names[i] + ".asset");
        }
        return bounds;
    }
}
