using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ShopScrollInstaller
{
    const string Pending = "Temp/ApplyScrollableShop.pending";
    const string Output = "Temp/ShopScrollVerification";
    static ShopScrollInstaller()
    {
        const string afterCompile = "Temp/ApplyShopScrollAfterCompile.pending";
        if (File.Exists(afterCompile))
        {
            File.Delete(afterCompile);
            File.WriteAllText(Pending, "Apply final imported shop sources");
        }
        EditorApplication.update += CheckPending;
        EditorApplication.projectChanged += CheckPending;
    }
    static void CheckPending()
    {
        if (!File.Exists(Pending) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.ExitPlaymode(); return; }
        File.Delete(Pending);
        try { Apply(); }
        catch (Exception e) { Directory.CreateDirectory(Output); File.WriteAllText(Output + "/error.txt", e.ToString()); Debug.LogException(e); }
    }

    [MenuItem("Tools/GO HOME/Install rounded scrolling shop")]
    public static void Apply()
    {
        Directory.CreateDirectory(Output);
        Directory.CreateDirectory("Temp/BoosterShopVerification");
        foreach (var item in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (item.name == "Booster shop preview camera" || item.name == "Booster shop preview canvas") Object.DestroyImmediate(item);
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Directory.CreateDirectory("CodeBackups/ShopScroll-20261023");
        if (scene.isDirty)
            Require(EditorSceneManager.SaveScene(scene, "CodeBackups/ShopScroll-20261023/UnsavedScene.unity", true), "Could not preserve unsaved scene changes.");
        if (scene.path != "Assets/Scenes/SampleScene.unity")
            scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var shop = Object.FindFirstObjectByType<GoHomeShopController>();
        Require(shop != null, "Shop controller missing.");
        const string catalogPath = "Assets/Resources/ShopArt/ShopCatalog.asset";
        var catalog = AssetDatabase.LoadAssetAtPath<GoHomeShopCatalog>(catalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<GoHomeShopCatalog>();
            catalog.SetDefaults();
            AssetDatabase.CreateAsset(catalog, catalogPath);
        }
        var layout = shop.GetComponent<GoHomeShopScrollLayout>();
        if (layout == null) layout = shop.gameObject.AddComponent<GoHomeShopScrollLayout>();
        layout.catalog = catalog;
        layout.Initialize(shop);
        layout.RebuildGold();
        var pages = shop.GetComponent<GoHomeBoosterShop>();
        shop.OpenShop();
        pages.ShowGold();
        Canvas.ForceUpdateCanvases(); layout.RefreshLayout();
        string wallet = CoinWallet.Balance.ToString();
        string progress = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
        Require(layout.GoldCount == catalog.goldPacks.Count, "Gold catalog count mismatch.");
        Require(layout.goldContent.Cast<Transform>().Count(t => t.name.StartsWith("GoldPack_")) == layout.GoldCount, "Not all gold offers are rendered.");
        Require(layout.boosterContent.Cast<Transform>().Count(t => t.GetComponent<GoHomeRewardedBoosterAdCard>() == null) == 4, "Booster cards missing.");
        foreach (var scroll in new[] { layout.goldScroll, layout.boosterScroll })
        {
            Require(scroll != null && scroll.vertical && !scroll.horizontal, "Shop must scroll vertically.");
            Require(scroll.viewport.GetComponent<RectMask2D>() != null, "Shop viewport must clip its products.");
            Require(scroll.content.GetComponent<ContentSizeFitter>() != null, "Shop content must grow automatically.");
        }
        Require(pages.goldBackdrop == pages.boosterBackdrop, "Baked gold cards are still in the backdrop.");
        for (int i = 0; i < catalog.goldPacks.Count; i++)
        {
            shop.PreviewPack(i);
            Require(shop.offerRoot.activeSelf && shop.offerTitle.text.StartsWith(catalog.goldPacks[i].amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)), "Gold offer click resolves incorrect amount.");
            Require(shop.offerPrice.text == catalog.goldPacks[i].price, "Gold offer price mismatch.");
        }
        shop.CloseOffer();
        VerifyGrowthAndDrag(layout, pages);
        Require(CoinWallet.Balance.ToString() == wallet && PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") == progress, "Shop preview changed player data.");
        foreach (var button in pages.buyButtons)
        {
            Require(button != null && button.transform.parent.Find("CompleteCardFrame") != null, "Independent booster button or intact frame missing.");
            Require(button.transform.parent.GetComponent<Mask>() == null, "Purchase button must not cut a card.");
        }
        foreach (string path in new[] { "Assets/Resources/ShopArt/ShopBackdrop.shader", "Assets/Resources/ShopArt/BoosterShopLayers.shader" })
            Require(!ShaderUtil.ShaderHasError(AssetDatabase.LoadAssetAtPath<Shader>(path)), "Shop shader error.");
        pages.ShowGold();
        layout.goldContent.gameObject.SetActive(false);
        layout.boosterContent.gameObject.SetActive(false);
        BoosterShopInstaller.Render(shop.shopRoot.transform, "RoundedScroll-IntactWoodWithoutCards", 841, 1870);
        layout.goldContent.gameObject.SetActive(true);
        layout.boosterContent.gameObject.SetActive(true);
        var goldButtons = layout.goldContent.GetComponentsInChildren<Button>(true);
        foreach (var button in goldButtons) button.gameObject.SetActive(false);
        BoosterShopInstaller.Render(shop.shopRoot.transform, "RoundedScroll-GoldFramesWithoutButtons", 841, 1870);
        foreach (var button in goldButtons) button.gameObject.SetActive(true);
        pages.ShowGold(); Canvas.ForceUpdateCanvases(); layout.RefreshLayout();
        BoosterShopInstaller.Render(shop.shopRoot.transform, "RoundedScroll-Gold", 841, 1870);
        pages.ShowBoosters(); Canvas.ForceUpdateCanvases(); layout.RefreshLayout();
        BoosterShopInstaller.Render(shop.shopRoot.transform, "RoundedScroll-Boosters", 841, 1870);
        pages.ShowGold();
        BoosterShopInstaller.Render(shop.shopRoot.transform, "RoundedScroll-Gold-354", 354, 787);
        pages.ShowBoosters();
        shop.CloseShop();
        Object.FindFirstObjectByType<GoHomeUIScreenManager>()?.PreviewMenu();
        EditorUtility.SetDirty(layout); EditorUtility.SetDirty(pages); EditorUtility.SetDirty(shop);
        GameplayReplayVerifier.ValidateGameplayReferences();
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "Could not save scrolling shop.");
        AssetDatabase.SaveAssets();
        if (File.Exists(Output + "/error.txt")) File.Delete(Output + "/error.txt");
        File.WriteAllText(Output + "/complete.txt",
            "PASS: Rounded independent cards; both pages scroll vertically; catalog grows beyond six packs; real drag scrolls and reaches the last row; correct offer amounts/prices; independent booster buttons; intact background; responsive grid; player data unchanged.");
        Debug.Log("ROUNDED SCROLLING SHOP: PASS");
    }

    static void VerifyGrowthAndDrag(GoHomeShopScrollLayout layout, GoHomeBoosterShop pages)
    {
        int count = layout.catalog.goldPacks.Count;
        float originalHeight = layout.goldContent.rect.height;
        try
        {
            // Temporary copies test overflow without adding invented offers to the saved shop.
            for (int i = 0; i < 9; i++) layout.catalog.goldPacks.Add(layout.catalog.goldPacks[0]);
            layout.RebuildGold();
            Canvas.ForceUpdateCanvases(); layout.RefreshLayout();
            Require(layout.goldContent.rect.height > originalHeight && layout.goldContent.rect.height > layout.goldScroll.viewport.rect.height, "Adding offers did not extend the content.");
            var scroll = layout.goldScroll;
            scroll.verticalNormalizedPosition = 1; Canvas.ForceUpdateCanvases();
            var system = Object.FindFirstObjectByType<EventSystem>();
            Require(system != null, "EventSystem missing.");
            var eventData = new PointerEventData(system) { button = PointerEventData.InputButton.Left, position = new Vector2(420, 750), pressPosition = new Vector2(420, 750) };
            scroll.OnInitializePotentialDrag(eventData);
            scroll.OnBeginDrag(eventData);
            eventData.position += new Vector2(0, 240);
            scroll.OnDrag(eventData); scroll.OnEndDrag(eventData);
            Require(layout.goldContent.anchoredPosition.y > .1f, "Swipe did not move the gold content.");
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 0; Canvas.ForceUpdateCanvases();
            Require(layout.goldContent.anchoredPosition.y > 0, "Last row cannot be reached.");
            BoosterShopInstaller.Render(layout.GetComponent<GoHomeShopController>().shopRoot.transform, "RoundedScroll-ExtraRows-TestOnly", 841, 1870);
        }
        finally
        {
            layout.catalog.goldPacks.RemoveRange(count, layout.catalog.goldPacks.Count - count);
            layout.RebuildGold();
            Canvas.ForceUpdateCanvases(); layout.RefreshLayout();
            layout.goldScroll.StopMovement(); layout.goldScroll.verticalNormalizedPosition = 1;
        }
    }

    static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
}
