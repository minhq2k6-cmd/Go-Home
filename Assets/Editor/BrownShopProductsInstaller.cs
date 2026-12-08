using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class BrownShopProductsInstaller
{
    const string Art = "Assets/Resources/ShopArt/BoosterProducts/";
    const string Output = "Temp/BrownShopProducts";
    static BrownShopProductsInstaller()
    {
        if (File.Exists(Output + "/AfterCompile.pending")) { File.Delete(Output + "/AfterCompile.pending"); File.WriteAllText(Output + "/Apply.pending", "Apply brown purchase buttons and gold coin frames"); }
        EditorApplication.update += Check;
    }
    static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Check()
    {
        if (!File.Exists(Output + "/Apply.pending") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(Output + "/Apply.pending");
        try { Apply(); }
        catch (Exception e) { File.WriteAllText(Output + "/error.txt", e.ToString()); Debug.LogException(e); }
    }
    static string Snapshot(Transform root) => string.Join("\n", root.GetComponentsInChildren<Component>(true).Where(c => c != null).Select(c => c.GetInstanceID() + ":" + EditorJsonUtility.ToJson(c)));
    [MenuItem("Tools/GO HOME/Apply brown shop purchase buttons")]
    public static void Apply()
    {
        Directory.CreateDirectory(Output); Directory.CreateDirectory("Temp/BoosterShopVerification");
        GameplayReplayVerifier.ValidateGameplayReferences();
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Need(scene.path == "Assets/Scenes/SampleScene.unity", "Open SampleScene.");
        if (scene.isDirty) Need(EditorSceneManager.SaveScene(scene, "CodeBackups/BrownShopProducts-20261023/UnsavedScene.unity", true), "Could not preserve unsaved changes.");
        var view = Object.FindFirstObjectByType<GoHomeBoosterShop>(FindObjectsInactive.Include);
        var layout = view.GetComponent<GoHomeShopScrollLayout>();
        var coinAd = layout.goldContent.GetComponentInChildren<GoHomeRewardedAdCard>(true);
        var boosterAd = layout.boosterContent.GetComponentInChildren<GoHomeRewardedBoosterAdCard>(true);
        string ad1 = Snapshot(coinAd.transform), ad2 = Snapshot(boosterAd.transform);
        string progress = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
        int balance = CoinWallet.Balance;
        int[] stocks = Enumerable.Range(0, 4).Select(i => BoosterInventory.GetCount((BoosterType)i)).ToArray();
        var sprite = ImportButton();
        var complete = Resources.Load<Sprite>("ShopArt/BoosterProducts/CompleteFrame");
        var material = Resources.Load<Material>("ShopArt/BoosterProducts/ProductArt");
        Need(complete != null && material != null && !ShaderUtil.ShaderHasError(material.shader), "Complete product artwork missing.");
        string[] boosterEvents = view.buyButtons.Select(b => JsonUtility.ToJson(b.onClick)).ToArray();
        string[] owned = view.ownedLabels.Select(t => EditorJsonUtility.ToJson(t)).ToArray();
        foreach (var button in view.buyButtons) SetButton(button, sprite, material);
        var products = layout.goldContent.Cast<Transform>().Where(t => t.name.StartsWith("GoldPack_", StringComparison.Ordinal)).ToArray();
        Need(products.Length == layout.GoldCount, "Saved coin offers differ from catalog.");
        foreach (var product in products)
        {
            var button = product.Find("BuyButton").GetComponent<Button>();
            string events = JsonUtility.ToJson(button.onClick);
            string price = product.Find("BuyButton/Price").GetComponent<TMP_Text>().text;
            var frame = product.GetComponent<RawImage>();
            var region = complete.textureRect; var texture = complete.texture;
            frame.texture = texture; frame.material = material; frame.color = Color.white; frame.raycastTarget = false;
            frame.uvRect = new Rect(region.x / texture.width, region.y / texture.height, region.width / texture.width, region.height / texture.height);
            Place((RectTransform)product.Find("Illustration"), new Vector2(.075f, .38f), new Vector2(.925f, .91f));
            Place((RectTransform)product.Find("GoldAmount"), new Vector2(.06f, .27f), new Vector2(.94f, .37f));
            Place((RectTransform)button.transform, new Vector2(.075f, .07f), new Vector2(.925f, .25f));
            SetButton(button, sprite, material);
            Need(JsonUtility.ToJson(button.onClick) == events && product.Find("BuyButton/Price").GetComponent<TMP_Text>().text == price, "Coin price or action changed.");
            Need(product.GetComponentsInChildren<Mask>(true).Length == 0, "Coin card background contains a cutout.");
            EditorUtility.SetDirty(frame);
            foreach (var rect in product.GetComponentsInChildren<RectTransform>(true)) EditorUtility.SetDirty(rect);
        }
        for (int i = 0; i < 4; i++)
            Need(JsonUtility.ToJson(view.buyButtons[i].onClick) == boosterEvents[i] && EditorJsonUtility.ToJson(view.ownedLabels[i]) == owned[i], "Booster action or inventory label changed.");
        Need(Snapshot(coinAd.transform) == ad1 && Snapshot(boosterAd.transform) == ad2, "Rewarded ad cards changed.");
        Need(layout.goldContent.childCount == products.Length + 1 && layout.boosterContent.childCount == 5, "Offer count changed.");
        GameplayReplayVerifier.ValidateGameplayReferences();
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
        Need(EditorSceneManager.SaveScene(scene), "Scene save failed.");
        Render(view, layout, products.Select(p => p.Find("BuyButton").GetComponent<Button>()).Concat(view.buyButtons).ToArray());
        Need(PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") == progress && CoinWallet.Balance == balance
            && Enumerable.Range(0,4).All(i => BoosterInventory.GetCount((BoosterType)i) == stocks[i]), "Player data changed.");
        GameplayReplayVerifier.ValidateGameplayReferences();
        Need(EditorSceneManager.SaveScene(scene), "Could not save restored preview state.");
        if (File.Exists(Output + "/error.txt")) File.Delete(Output + "/error.txt");
        File.WriteAllText(Output + "/complete.txt", "PASS: Six gold coin offers use complete gold frames and independent blue purchase buttons with brown rims. All four booster purchase buttons use the same brown-rim artwork; booster frames remain gold. Original illustrations, prices, owned labels, quantities, click actions, catalog, scroll layout, rewarded ad controls and player data preserved. Both pages and complete frames with purchase buttons hidden rendered natively.");
        Debug.Log("BROWN SHOP PURCHASE BUTTONS: PASS");
    }
    static void SetButton(Button button, Sprite sprite, Material material)
    {
        var image = button.GetComponent<Image>();
        image.sprite = sprite; image.material = material; image.type = Image.Type.Simple; image.preserveAspect = false;
        image.alphaHitTestMinimumThreshold = .1f;
        EditorUtility.SetDirty(image);
    }
    static void Place(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
    static Sprite ImportButton()
    {
        string path = Art + "BrownButtonArt.png";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default; importer.isReadable = true;
        importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 2048; importer.SaveAndReimport();
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path); var pixels = texture.GetPixels32();
        int left = texture.width, bottom = texture.height, right = -1, top = -1;
        for (int y = 0; y < texture.height; y++)
        for (int x = 0; x < texture.width; x++)
            if (pixels[y * texture.width + x].a > 128) { left = Mathf.Min(left,x); right = Mathf.Max(right,x); bottom = Mathf.Min(bottom,y); top = Mathf.Max(top,y); }
        Need(right > left && top > bottom, "Brown button silhouette missing.");
        var rect = new Rect(Mathf.Max(0,left-2),Mathf.Max(0,bottom-2),Mathf.Min(texture.width,right+3)-Mathf.Max(0,left-2),Mathf.Min(texture.height,top+3)-Mathf.Max(0,bottom-2));
        var created = Sprite.Create(texture,rect,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect); created.name = "BrownBuyButton";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "BrownBuyButton.asset");
        if (existing == null) { AssetDatabase.CreateAsset(created,Art + "BrownBuyButton.asset"); return created; }
        EditorUtility.CopySerialized(created,existing); Object.DestroyImmediate(created); EditorUtility.SetDirty(existing); return existing;
    }
    static void Render(GoHomeBoosterShop view, GoHomeShopScrollLayout layout, Button[] buttons)
    {
        bool root = view.shop.shopRoot.activeSelf, gold = view.goldPage.activeSelf, booster = view.boosterPage.activeSelf;
        string category = view.categoryLabel.text; var backdrop = view.backdrop.material;
        Vector2 goldPosition = layout.goldContent.anchoredPosition, boosterPosition = layout.boosterContent.anchoredPosition;
        bool[] active = buttons.Select(b => b.gameObject.activeSelf).ToArray();
        try
        {
            view.shop.shopRoot.SetActive(true); view.backdrop.material = view.boosterBackdrop;
            for (int page = 0; page < 2; page++)
            {
                view.goldPage.SetActive(page == 0); view.boosterPage.SetActive(page == 1);
                view.categoryLabel.text = page == 0 ? "GOLD PACKS" : "BOOSTERS";
                var scroll = page == 0 ? layout.goldScroll : layout.boosterScroll;
                Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                scroll.verticalNormalizedPosition = 1;
                BoosterShopInstaller.Render(view.shop.shopRoot.transform, page == 0 ? "BrownShop-Gold-Top" : "BrownShop-Boosters-Top",354,787);
                scroll.verticalNormalizedPosition = 0;
                BoosterShopInstaller.Render(view.shop.shopRoot.transform, page == 0 ? "BrownShop-Gold-Bottom" : "BrownShop-Boosters-Bottom",354,787);
                foreach (var button in buttons) button.gameObject.SetActive(false);
                BoosterShopInstaller.Render(view.shop.shopRoot.transform, page == 0 ? "BrownShop-Gold-CompleteFrames" : "BrownShop-Boosters-CompleteFrames",841,1870);
                for(int i=0;i<buttons.Length;i++) buttons[i].gameObject.SetActive(active[i]);
            }
        }
        finally
        {
            for(int i=0;i<buttons.Length;i++) buttons[i].gameObject.SetActive(active[i]);
            layout.goldContent.anchoredPosition = goldPosition; layout.boosterContent.anchoredPosition = boosterPosition;
            view.goldPage.SetActive(gold); view.boosterPage.SetActive(booster);
            view.categoryLabel.text = category; view.backdrop.material = backdrop; view.shop.shopRoot.SetActive(root);
        }
    }
}
