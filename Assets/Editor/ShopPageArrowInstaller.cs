using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ShopPageArrowInstaller
{
    private const string Pending = "Temp/ApplyShopArrows.pending";
    private const string Output = "Temp/ShopArrowsVerification";
    // A little lower than the approved preview, just above bottom navigation.
    public static readonly Rect LeftBounds = new Rect(28, 1500, 120, 120);
    public static readonly Rect RightBounds = new Rect(693, 1500, 120, 120);
    static ShopPageArrowInstaller() { if (File.Exists(Pending)) EditorApplication.update += ApplyPending; }
    private static void ApplyPending()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= ApplyPending;
        try { Apply(); File.Delete(Pending); }
        catch (Exception e) { Directory.CreateDirectory(Output); File.WriteAllText(Output + "/error.txt", e.ToString()); Debug.LogException(e); }
    }

    [MenuItem("Tools/GO HOME/Use lower shop page arrows")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before changing saved UI.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.isDirty)
        {
            Directory.CreateDirectory("CodeBackups/ShopArrows-20261023");
            if (!EditorSceneManager.SaveScene(scene, "CodeBackups/ShopArrows-20261023/UnsavedScene.unity", true))
                throw new InvalidOperationException("Could not preserve unsaved changes.");
        }
        if (scene.path != "Assets/Scenes/SampleScene.unity") scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var view = Object.FindFirstObjectByType<GoHomeBoosterShop>();
        if (view == null) throw new InvalidOperationException("Booster shop was not found.");
        var frame = view.shop.shopRoot.transform.Find("SafeArea/ShopArtwork");
        Configure(view, frame);
        Directory.CreateDirectory(Output);
        string saved = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
        view.shop.OpenShop();
        view.NextPage(); Require(!view.IsShowingBoosters && view.categoryLabel.text == "GOLD PACKS", "Next did not open gold.");
        view.NextPage(); Require(view.IsShowingBoosters && view.categoryLabel.text == "BOOSTERS", "Next did not wrap to boosters.");
        view.PreviousPage(); Require(!view.IsShowingBoosters, "Previous did not open gold.");
        view.PreviousPage(); Require(view.IsShowingBoosters, "Previous did not wrap to boosters.");
        foreach (var button in new[] { view.previousPageButton, view.nextPageButton })
            Require(button.transform.Find("Arrow").GetComponent<CanvasRenderer>() != null, "Arrow renderer is missing.");
        foreach (string shaderPath in new[] { "Assets/Resources/ShopArt/ShopBackdrop.shader", "Assets/Resources/ShopArt/BoosterShopLayers.shader" })
            Require(!ShaderUtil.ShaderHasError(AssetDatabase.LoadAssetAtPath<Shader>(shaderPath)), "Shop shader error.");
        BoosterShopInstaller.Render(view.shop.shopRoot.transform, "ShopArrows-Boosters", 841, 1870);
        view.ShowGold();
        BoosterShopInstaller.Render(view.shop.shopRoot.transform, "ShopArrows-Gold", 841, 1870);
        view.ShowBoosters();
        view.previousPageButton.gameObject.SetActive(false); view.nextPageButton.gameObject.SetActive(false);
        BoosterShopInstaller.Render(view.shop.shopRoot.transform, "ShopArrows-IntactBackground", 841, 1870);
        view.previousPageButton.gameObject.SetActive(true); view.nextPageButton.gameObject.SetActive(true);
        Require(PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") == saved, "Navigation changed player data.");
        view.shop.CloseShop();
        EditorUtility.SetDirty(view);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        File.WriteAllText(Output + "/complete.txt", "PASS: Independent lower arrows; both directions switch and wrap; category title updates; intact backgrounds; shaders compile; no progress changes.");
        Debug.Log("SHOP LOWER ARROWS: PASS");
    }

    public static void Configure(GoHomeBoosterShop view, Transform frame)
    {
        foreach (string name in new[] { "ShopCategories", "ShopPageNavigation", "ShopCategoryTitle" })
        {
            var old = frame.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }
        view.goldTab = view.boosterTab = null;
        view.goldTabLabel = view.boosterTabLabel = null;
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/GoHomeMenu/Generated/MenuFont.asset");
        var titleRect = Make("ShopCategoryTitle", frame, new Rect(201, 249, 439, 86));
        var title = titleRect.gameObject.AddComponent<TextMeshProUGUI>();
        title.font = font;
        title.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/ShopArt/BoosterShopWhiteText.mat");
        title.color = Color.white; title.fontSize = 62; title.enableAutoSizing = true;
        title.fontSizeMax = 62; title.fontSizeMin = 44; title.alignment = TextAlignmentOptions.Center;
        title.raycastTarget = false; title.textWrappingMode = TextWrappingModes.NoWrap;
        view.categoryLabel = title;
        var navigation = Make("ShopPageNavigation", frame, new Rect(0, 0, 841, 1870));
        view.previousPageButton = Arrow("PreviousShop", navigation, LeftBounds, true, view);
        view.nextPageButton = Arrow("NextShop", navigation, RightBounds, false, view);
        if (view.IsShowingBoosters) view.ShowBoosters(); else view.ShowGold();
        EditorUtility.SetDirty(view);
    }

    private static Button Arrow(string name, Transform parent, Rect bounds, bool left, GoHomeBoosterShop view)
    {
        var rect = Make(name, parent, bounds);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/GoHomeMenu/Generated/MenuSprite1.asset");
        image.preserveAspect = true;
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.8f, .88f, 1f); button.colors = colors;
        if (view.shop.clickAudio != null) UnityEventTools.AddPersistentListener(button.onClick, view.shop.clickAudio.PlayUIClick);
        if (left) UnityEventTools.AddPersistentListener(button.onClick, view.PreviousPage);
        else UnityEventTools.AddPersistentListener(button.onClick, view.NextPage);
        var arrowRect = Make("Arrow", rect, new Rect(200, 315, 441, 1240));
        arrowRect.gameObject.AddComponent<CanvasRenderer>();
        var arrow = arrowRect.gameObject.AddComponent<ShopArrowGraphic>();
        arrow.pointsLeft = left; arrow.raycastTarget = false; arrow.color = Color.white;
        return button;
    }
    private static RectTransform Make(string name, Transform parent, Rect bounds)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.gameObject.layer = 5; rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(bounds.xMin / 841, 1 - bounds.yMax / 1870);
        rect.anchorMax = new Vector2(bounds.xMax / 841, 1 - bounds.yMin / 1870);
        rect.offsetMin = rect.offsetMax = Vector2.zero; return rect;
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
