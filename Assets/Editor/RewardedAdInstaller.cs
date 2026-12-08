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
public static class RewardedAdInstaller
{
    const string Pending = "Temp/RewardedAdWork/Apply.pending";
    const string Art = "Assets/Resources/ShopArt/RewardedAd/";
    const string Output = "Temp/RewardedAdWork/Verification";
    static RewardedAdInstaller()
    {
        const string retry = "Temp/RewardedAdWork/ReapplyAfterCompile.pending";
        if (File.Exists(retry)) { File.Delete(retry); File.WriteAllText(Pending, "Apply imported final reward card"); }
        EditorApplication.update += CheckPending;
    }
    static void CheckPending()
    {
        if (!File.Exists(Pending) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.ExitPlaymode(); return; }
        File.Delete(Pending);
        try { Apply(); }
        catch (Exception e) { Directory.CreateDirectory(Output); File.WriteAllText(Output + "/error.txt", e.ToString()); Debug.LogException(e); }
    }

    [MenuItem("Tools/GO HOME/Install rewarded coin card")]
    public static void Apply()
    {
        Directory.CreateDirectory(Output);
        Directory.CreateDirectory("Temp/BoosterShopVerification");
        CleanPreviewObjects();
        ImportArt();
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.isDirty)
        {
            Directory.CreateDirectory("CodeBackups/RewardedAd-20261023");
            Require(EditorSceneManager.SaveScene(scene, "CodeBackups/RewardedAd-20261023/UnsavedScene.unity", true), "Could not preserve current scene.");
        }
        if (scene.path != "Assets/Scenes/SampleScene.unity") scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var shop = Object.FindFirstObjectByType<GoHomeShopController>();
        Require(shop != null, "Shop controller missing.");
        var layout = shop.GetComponent<GoHomeShopScrollLayout>();
        Require(layout != null, "Scrolling shop missing.");
        layout.Initialize(shop); layout.RebuildGold();
        var pages = shop.GetComponent<GoHomeBoosterShop>();
        shop.OpenShop(); pages.ShowGold();
        Canvas.ForceUpdateCanvases(); layout.RefreshLayout();
        layout.goldScroll.verticalNormalizedPosition = 1;
        Verify(layout, shop);
        VerifyDailyLimit();
        Render(shop.shopRoot.transform, "RewardedAd-GoldShop", 841, 1870);
        Render(shop.shopRoot.transform, "RewardedAd-GoldShop-354", 354, 787);
        var card = layout.goldContent.GetChild(0).GetComponent<GoHomeRewardedAdCard>();
        card.watchButton.gameObject.SetActive(false);
        card.remainingLabel.gameObject.SetActive(false);
        RenderCard((RectTransform)card.transform, "CompleteFrame-WithoutButtonOrCaption");
        card.watchButton.gameObject.SetActive(true);
        card.remainingLabel.gameObject.SetActive(true);
        RenderCard((RectTransform)card.transform, "RewardedCard");
        layout.goldScroll.verticalNormalizedPosition = 0;
        Render(shop.shopRoot.transform, "RewardedAd-GoldShop-Scrolled", 841, 1870);
        layout.goldScroll.verticalNormalizedPosition = 1;
        pages.ShowBoosters();
        shop.CloseShop();
        Object.FindFirstObjectByType<GoHomeUIScreenManager>()?.PreviewMenu();
        EditorUtility.SetDirty(layout);
        EditorUtility.SetDirty(shop.GetComponent<GoHomeRewardedAdController>());
        GameplayReplayVerifier.ValidateGameplayReferences();
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "Could not save reward shop.");
        AssetDatabase.SaveAssets();
        if (File.Exists(Output + "/error.txt")) File.Delete(Output + "/error.txt");
        File.WriteAllText(Output + "/complete.txt",
            "PASS: First full-width coin offer has same height as a regular pack; existing packs and vertical scrolling preserved. Complete opaque frame has no baked button or caption. WATCH AD is a separate movable child; Remaining is real TMP text and glyph a is valid. Daily two-view limit, +5 completion reward, duplicate rejection and next-day reset tested with isolated keys. Real wallet/progress unchanged. Ad SDK adapter is not assigned.");
        Debug.Log("REWARDED COIN CARD: PASS");
    }

    static void ImportArt()
    {
        foreach (string name in new[] { "CompleteFrame", "WatchAdButton" })
        {
            string path = Art + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Require(importer != null, "Missing reward art.");
            importer.isReadable = name == "WatchAdButton";
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings); importer.SaveAndReimport();
        }
    }

    static void Verify(GoHomeShopScrollLayout layout, GoHomeShopController shop)
    {
        Require(layout.goldContent.GetChild(0).name == "RewardedAdProduct", "Ad is not the first coin offer.");
        var card = layout.goldContent.GetChild(0).GetComponent<GoHomeRewardedAdCard>();
        var frame = card.GetComponent<Image>();
        Require(frame.sprite != null && card.watchButton.GetComponent<Image>().sprite != null, "Separated art missing.");
        Require(frame.sprite != card.watchButton.GetComponent<Image>().sprite, "Frame and button must be independent assets.");
        Require(card.transform.GetComponentsInChildren<Mask>(true).Length == 0, "Button must not cut the frame.");
        Require(card.watchButton.transform.parent == card.transform && card.remainingLabel.transform.parent == card.transform, "Button and caption must be independent siblings.");
        var regular = layout.goldContent.Cast<Transform>().First(t => t.name.StartsWith("GoldPack_")) as RectTransform;
        var rect = card.transform as RectTransform;
        Require(Mathf.Abs(rect.rect.height - regular.rect.height) < .5f, "Reward height differs from a normal pack.");
        var grid = layout.goldContent.GetComponent<ShopProductGridLayout>();
        Require(Mathf.Abs(rect.rect.width - (layout.goldContent.rect.width - grid.padding.horizontal)) < .5f, "Reward is not full width.");
        Require(layout.goldContent.Cast<Transform>().Count(t => t.name.StartsWith("GoldPack_")) == layout.GoldCount, "Gold offers changed.");
        Require(layout.goldContent.rect.height > layout.goldScroll.viewport.rect.height, "Gold list is not scrollable.");
        card.remainingLabel.ForceMeshUpdate(true, true);
        Require(card.remainingLabel.text == "Remaining: " + card.controller.Remaining, "Counter text is wrong.");
        Require(card.remainingLabel.font.HasCharacter('a'), "Font lacks the letter a.");
        var a = card.remainingLabel.textInfo.characterInfo.First(c => c.character == 'a');
        Require(a.isVisible && a.textElement != null && a.textElement.glyph != null, "Letter a is missing.");
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Require(texture.LoadImage(File.ReadAllBytes(Art + "CompleteFrame.png")), "Frame PNG is invalid.");
            foreach (Vector2 uv in new[] { new Vector2(.6f, .35f), new Vector2(.8f, .35f), new Vector2(.9f, .35f), new Vector2(.8f, .14f) })
            {
                var c = texture.GetPixelBilinear(uv.x, uv.y);
                Require(c.a > .99f && c.r > .85f && c.g > .65f, "Frame is not filled behind the separate controls.");
            }
        }
        finally { Object.DestroyImmediate(texture); }
        int balance = CoinWallet.Balance, remaining = card.controller.Remaining;
        string progress = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
        if (card.controller.adProvider == null) card.controller.Watch();
        Require(balance == CoinWallet.Balance && remaining == card.controller.Remaining &&
            progress == PlayerPrefs.GetString(LevelProgressStore.DefaultKey, ""), "Unavailable ad consumed a view or credited coins.");
    }

    static void VerifyDailyLimit()
    {
        string key = "Puzzle.Tests.RewardedAd." + Guid.NewGuid().ToString("N");
        try
        {
            var store = new LevelProgressStore(50, key);
            store.Save(new PuzzleProgress { coinsInitialized = true, coins = 100 });
            var date = new DateTime(2026, 1, 1, 12, 0, 0);
            Require(ShopRewardedCoins.Remaining(store, date) == 2, "Initial remaining must be two.");
            Require(ShopRewardedCoins.GrantCompleted(store, date, "a") && store.Load().coins == 105, "Completed ad must credit five coins.");
            Require(!ShopRewardedCoins.GrantCompleted(store, date, "a") && store.Load().coins == 105, "Duplicate completion credited twice.");
            Require(ShopRewardedCoins.GrantCompleted(store, date, "b") && store.Load().coins == 110, "Second reward failed.");
            Require(ShopRewardedCoins.Remaining(store, date) == 0 && !ShopRewardedCoins.GrantCompleted(store, date, "c"), "Daily cap failed.");
            Require(ShopRewardedCoins.Remaining(store, date.AddDays(1)) == 2, "New day did not reset quota.");
            Require(ShopRewardedCoins.GrantCompleted(store, date.AddDays(1), "c") && store.Load().coins == 115, "Next-day reward failed.");
        }
        finally { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
    }

    static void Render(Transform root, string name, int width, int height)
    {
        try { BoosterShopInstaller.Render(root, name, width, height); }
        finally { CleanPreviewObjects(); }
    }
    static void CleanPreviewObjects()
    {
        foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (go.name == "Booster shop preview camera" || go.name == "Booster shop preview canvas")
                Object.DestroyImmediate(go);
    }

    static void RenderCard(RectTransform source, string name)
    {
        GameObject cameraObject = null, canvasObject = null;
        RenderTexture target = null; Texture2D pixels = null;
        var previous = RenderTexture.active;
        try
        {
            cameraObject = new GameObject("Temporary rewarded card camera", typeof(Camera));
            canvasObject = new GameObject("Temporary rewarded card canvas", typeof(RectTransform), typeof(Canvas));
            cameraObject.hideFlags = canvasObject.hideFlags = HideFlags.HideAndDontSave;
            canvasObject.layer = 30;
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 287.5f;
            camera.transform.position = new Vector3(0, 0, -100);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.44f, .26f, .1f);
            camera.cullingMask = 1 << 30;
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = camera;
            var rect = (RectTransform)canvas.transform; rect.sizeDelta = new Vector2(1100, 575);
            var clone = Object.Instantiate(source.gameObject, rect, false);
            clone.SetActive(true);
            foreach (Transform t in clone.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
            var copyRect = (RectTransform)clone.transform;
            copyRect.anchorMin = Vector2.zero; copyRect.anchorMax = Vector2.one; copyRect.offsetMin = copyRect.offsetMax = Vector2.zero;
            Canvas.ForceUpdateCanvases();
            target = RenderTexture.GetTemporary(1100, 575, 24); camera.targetTexture = target;
            camera.Render(); RenderTexture.active = target;
            pixels = new Texture2D(1100, 575, TextureFormat.RGBA32, false);
            pixels.ReadPixels(new Rect(0, 0, 1100, 575), 0, 0); pixels.Apply();
            File.WriteAllBytes(Output + "/" + name + ".png", pixels.EncodeToPNG());
            camera.targetTexture = null;
        }
        finally
        {
            RenderTexture.active = previous;
            if (target != null) RenderTexture.ReleaseTemporary(target);
            if (pixels != null) Object.DestroyImmediate(pixels);
            if (canvasObject != null) Object.DestroyImmediate(canvasObject);
            if (cameraObject != null) Object.DestroyImmediate(cameraObject);
        }
    }
    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
