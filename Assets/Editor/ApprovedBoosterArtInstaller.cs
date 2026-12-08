using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ApprovedBoosterArtInstaller
{
    const string Folder = "Temp/ApprovedBoosterArt";
    const string Pending = Folder + "/Apply.pending";
    const string Art = "Assets/Resources/ShopArt/RewardedBooster/CompleteFrame.png";
    static ApprovedBoosterArtInstaller()
    {
        const string retry = Folder + "/AfterCompile.pending";
        if (File.Exists(retry)) { File.Delete(retry); File.WriteAllText(Pending, "Apply final imported artwork and opaque frame"); }
        EditorApplication.update += Check;
    }
    static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Check()
    {
        if (!File.Exists(Pending) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(Pending);
        try { Apply(); }
        catch (Exception e) { File.WriteAllText(Folder + "/error.txt", e.ToString()); Debug.LogException(e); }
    }
    [MenuItem("Tools/GO HOME/Apply approved booster ad artwork")]
    public static void Apply()
    {
        Directory.CreateDirectory(Folder);
        Directory.CreateDirectory("Temp/BoosterShopVerification");
        GameplayReplayVerifier.ValidateGameplayReferences();
        AssetDatabase.ImportAsset(Art, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(Art);
        Require(importer != null, "Approved art missing.");
        importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 2048; importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Require(scene.path == "Assets/Scenes/SampleScene.unity", "Open SampleScene.");
        if (scene.isDirty) Require(EditorSceneManager.SaveScene(scene, "CodeBackups/ApprovedBoosterArt-20261023/UnsavedScene.unity", true), "Could not preserve unsaved edits.");
        var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>(FindObjectsInactive.Include);
        var grid = screens.GameplayTemplate.GetComponentInChildren<GridManager>(true);
        string gameplayBefore = EditorJsonUtility.ToJson(grid);
        string progress = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
        int[] stocks = Enumerable.Range(0, 4).Select(i => BoosterInventory.GetCount((BoosterType)i)).ToArray();
        var layout = Object.FindFirstObjectByType<GoHomeShopScrollLayout>(FindObjectsInactive.Include);
        var coin = layout.goldContent.GetComponentInChildren<GoHomeRewardedAdCard>(true);
        string coinText = EditorJsonUtility.ToJson(coin.remainingLabel);
        string coinRect = EditorJsonUtility.ToJson(coin.remainingLabel.rectTransform);
        layout.Initialize(layout.GetComponent<GoHomeShopController>());
        layout.EnsureRewardedBoosterCard();
        var card = layout.boosterContent.GetComponentInChildren<GoHomeRewardedBoosterAdCard>(true);
        Require(card != null && card.watchButton != null && card.remainingLabel != null, "Saved booster card controls missing.");
        var frame = card.GetComponent<RawImage>();
        frame.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art);
        const string shaderPath = "Assets/Resources/ShopArt/RewardedBooster/CompleteCard.shader";
        AssetDatabase.ImportAsset(shaderPath, ImportAssetOptions.ForceSynchronousImport);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
        Require(shader != null && !ShaderUtil.ShaderHasError(shader), "Complete card shader failed.");
        const string materialPath = "Assets/Resources/ShopArt/RewardedBooster/CompleteFrame.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, materialPath); }
        material.shader = shader; EditorUtility.SetDirty(material);
        frame.material = material; frame.color = Color.white; frame.raycastTarget = false;
        // Remove only the superseded illustration objects owned by this one ad card.
        foreach (string name in new[] { "SwapButton", "UpgradeButton", "RotateButton", "FreezeButton", "RewardAmount", "RewardTitle" })
        {
            var child = card.transform.Find(name);
            if (child != null) Object.DestroyImmediate(child.gameObject);
        }
        Place((RectTransform)card.watchButton.transform, new Vector2(.505f, .19f), new Vector2(.97f, .48f));
        Place(card.remainingLabel.rectTransform, new Vector2(.505f, .075f), new Vector2(.97f, .175f));
        card.remainingLabel.enableAutoSizing = false;
        card.Bind(card.controller);
        var shop = layout.GetComponent<GoHomeShopController>();
        var pages = layout.GetComponent<GoHomeBoosterShop>();
        shop.OpenShop(); pages.ShowBoosters();
        Canvas.ForceUpdateCanvases(); layout.RefreshLayout();
        layout.boosterScroll.verticalNormalizedPosition = 1;
        Require(card.watchButton.transform.parent == card.transform && card.remainingLabel.transform.parent == card.transform, "Controls must be independent children.");
        Require(card.GetComponentsInChildren<Mask>(true).Length == 0, "Card must not cut its background.");
        Require(layout.boosterContent.childCount == 5 && pages.buyButtons.All(b => b != null), "Existing booster offers changed.");
        VerifyPixels();
        BoosterShopInstaller.Render(shop.shopRoot.transform, "ApprovedBoosterAd-Shop-354", 354, 787);
        BoosterShopInstaller.Render(shop.shopRoot.transform, "ApprovedBoosterAd-Shop", 841, 1870);
        var rect = (RectTransform)card.watchButton.transform;
        Vector2 position = rect.anchoredPosition;
        rect.anchoredPosition += new Vector2(0, 45);
        BoosterShopInstaller.Render(shop.shopRoot.transform, "ApprovedBoosterAd-MovedButton", 841, 1870);
        rect.anchoredPosition = position;
        card.watchButton.gameObject.SetActive(false);
        card.remainingLabel.gameObject.SetActive(false);
        BoosterShopInstaller.Render(shop.shopRoot.transform, "ApprovedBoosterAd-CompleteFrameWithoutControls", 841, 1870);
        card.watchButton.gameObject.SetActive(true);
        card.remainingLabel.gameObject.SetActive(true);
        Require(EditorJsonUtility.ToJson(coin.remainingLabel) == coinText && EditorJsonUtility.ToJson(coin.remainingLabel.rectTransform) == coinRect, "Coin Remaining styling changed.");
        Require(EditorJsonUtility.ToJson(grid) == gameplayBefore, "Gameplay references changed.");
        Require(PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") == progress && Enumerable.Range(0, 4).All(i => BoosterInventory.GetCount((BoosterType)i) == stocks[i]), "Player data changed.");
        GameplayReplayVerifier.ValidateGameplayReferences();
        shop.CloseShop(); screens.PreviewMenu();
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "Could not save approved art.");
        AssetDatabase.SaveAssets();
        if (File.Exists(Folder + "/error.txt")) File.Delete(Folder + "/error.txt");
        File.WriteAllText(Folder + "/complete.txt", "PASS: Approved small-booster clapperboard artwork installed. Complete opaque background under separate movable WATCH AD button and editable Remaining caption; native previews with controls moved and hidden rendered. Old booster illustration/title removed only from this ad card. Coin styling, four booster offers, reward logic, player data and gameplay references preserved.");
        Debug.Log("APPROVED BOOSTER AD ART: PASS");
    }
    static void Place(RectTransform rect, Vector2 min, Vector2 max)
    {
        Undo.RecordObject(rect, "Apply approved booster ad layout");
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
    static void VerifyPixels()
    {
        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Require(image.LoadImage(File.ReadAllBytes(Art)), "Frame PNG decode failed.");
            foreach (var uv in new[] { new Vector2(.55f, .25f), new Vector2(.74f, .25f), new Vector2(.92f, .25f), new Vector2(.74f, .125f) })
            {
                Color color = image.GetPixel((int)(uv.x * (image.width - 1)), (int)(uv.y * (image.height - 1)));
                Require(color.a > .9f && color.r > .8f && color.g > .65f && color.b > .3f, "Missing cream background under a control.");
            }
        }
        finally { Object.DestroyImmediate(image); }
    }
}
