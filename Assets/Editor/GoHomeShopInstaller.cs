using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Installs saved, editable UI and exports every button as its own PNG/Sprite.
[InitializeOnLoad]
public static class GoHomeShopInstaller
{
    private const string Art = "Assets/Resources/ShopArt/";
    private const string Output = "Temp/ShopUIWork/Verification";
    private static TMP_FontAsset font;

    static GoHomeShopInstaller()
    {
        if (File.Exists("Temp/ShopUIWork/Apply.pending")) EditorApplication.update += ApplyPending;
    }

    private static void ApplyPending()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorApplication.ExitPlaymode(); return; }
        EditorApplication.update -= ApplyPending;
        File.Delete("Temp/ShopUIWork/Apply.pending");
        Apply();
    }

    [MenuItem("Tools/GO HOME/Install Shop UI")]
    public static void Apply()
    {
        try
        {
            Directory.CreateDirectory(Output);
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/SampleScene.unity")
            {
                Require(!scene.isDirty, "Save the current scene first.");
                scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            }
            if (scene.isDirty)
            {
                Directory.CreateDirectory("CodeBackups/Before-Shop-20261021");
                Require(EditorSceneManager.SaveScene(scene, "CodeBackups/Before-Shop-20261021/UnsavedScene.unity", true),
                    "Could not preserve unsaved changes.");
            }
            ExportButtons();
            var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
            Require(screens != null && screens.MainMenuCanvas != null, "Menu canvas is missing.");
            screens.ResolveReferences();
            var menu = screens.MenuController;
            var controller = menu.GetComponent<GoHomeShopController>();
            if (controller == null) controller = menu.gameObject.AddComponent<GoHomeShopController>();
            Transform previous = screens.MainMenuCanvas.transform.Find("ShopRoot");
            if (previous != null) Object.DestroyImmediate(previous.gameObject);
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/GoHomeMenu/Generated/MenuFont.asset");
            if (font == null) font = AssetDatabase.FindAssets("t:TMP_FontAsset")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>)
                .FirstOrDefault(f => f.name.Contains("Lilita"));
            if (font == null) font = TMP_Settings.defaultFontAsset;
            controller.settings = Object.FindFirstObjectByType<SettingsController>();
            controller.menuView = menu.GetComponent<GoHomeMenuView>();
            controller.clickAudio = Object.FindFirstObjectByType<SFXManager>();
            controller.menuSafeArea = screens.MainMenuCanvas.transform.Find("SafeArea").gameObject;
            var root = Rect("ShopRoot", screens.MainMenuCanvas.transform);
            Stretch(root);
            var blocker = root.gameObject.AddComponent<Image>();
            blocker.color = new Color(.27f, .115f, .035f, 1f);
            controller.shopRoot = root.gameObject;
            var safe = Rect("SafeArea", root);
            Stretch(safe);
            controller.safeArea = safe;
            var frame = Rect("ShopArtwork", safe);
            Stretch(frame);
            var fit = frame.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 841f / 1870f;
            var background = frame.gameObject.AddComponent<RawImage>();
            background.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "ShopReference.png");
            background.material = Material("ShopBackground", 0);
            background.raycastTarget = false;

            string[] names = { "Price1000", "Price5000", "Price10000", "Price25000", "Price50000", "Price100000" };
            float[] xs = { 30, 303, 575 };
            for (int i = 0; i < 6; i++)
            {
                int pack = i;
                Button button = SpriteButton("Buy" + GoHomeShopController.PackAmounts[i], frame,
                    new Rect(xs[i % 3], i < 3 ? 687 : 1118, 238, 88), Sprite(names[i]), controller);
                UnityEventTools.AddIntPersistentListener(button.onClick, controller.PreviewPack, pack);
            }
            BuildNavigation(safe, controller);

            var plusRect = Rect("AddCoins", frame);
            Place(plusRect, new Rect(764, 86, 61, 70));
            var plusArt = plusRect.gameObject.AddComponent<RawImage>();
            plusArt.texture = background.texture;
            plusArt.uvRect = new Rect(764f / 841, (1870f - 156) / 1870, 61f / 841, 70f / 1870);
            plusArt.material = Material("ShopPlus", 1);
            var plus = plusRect.gameObject.AddComponent<Button>();
            Configure(plus, plusArt, controller);
            UnityEventTools.AddIntPersistentListener(plus.onClick, controller.PreviewPack, 0);
            controller.balanceLabel = Text("GoldBalance", frame, new Rect(675, 97, 87, 54), "0", 37);
            controller.balanceLabel.color = Color.white;
            controller.balanceLabel.enableAutoSizing = true;
            controller.balanceLabel.fontSizeMin = 15;
            controller.balanceLabel.fontSizeMax = 37;
            controller.balanceLabel.outlineColor = new Color(.25f, .09f, .02f);
            controller.balanceLabel.outlineWidth = .16f;
            BuildOffer(frame, controller);
            controller.offerRoot.transform.SetParent(safe, false);
            Stretch(controller.offerRoot.GetComponent<RectTransform>());

            var menuShop = controller.menuSafeArea.transform.Find("BottomNavigation/SHOP").GetComponent<Button>();
            menuShop.interactable = true;
            if (!Enumerable.Range(0, menuShop.onClick.GetPersistentEventCount()).Any(i =>
                menuShop.onClick.GetPersistentTarget(i) == controller && menuShop.onClick.GetPersistentMethodName(i) == "OpenShop"))
                UnityEventTools.AddPersistentListener(menuShop.onClick, controller.OpenShop);
            EditorUtility.SetDirty(menuShop);
            controller.CloseShop();
            screens.PreviewMenu();
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene), "Scene save failed.");
            AssetDatabase.SaveAssets();
            Verify(controller);
            File.WriteAllText(Output + "/complete.txt", "Shop installed and verified.");
            Debug.Log("SHOP_UI_APPLIED: separate price and navigation buttons, settings and menu connected.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/failure.txt", error.ToString());
            Debug.LogException(error);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else throw;
        }
    }

    private static void ExportButtons()
    {
        var atlasImporter = (TextureImporter)AssetImporter.GetAtPath(Art + "ShopButtons.png");
        Require(atlasImporter != null, "Shop button sheet is missing.");
        atlasImporter.isReadable = true;
        atlasImporter.textureCompression = TextureImporterCompression.Uncompressed;
        atlasImporter.mipmapEnabled = false;
        atlasImporter.npotScale = TextureImporterNPOTScale.None;
        atlasImporter.maxTextureSize = 2048;
        atlasImporter.alphaIsTransparency = true;
        atlasImporter.SaveAndReimport();
        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "ShopButtons.png");
        int[] columns = { 0, 667, 1202, 1881 };
        int[] rows = { 0, 184, 360, 611, 836 };
        string[] names = { "Price1000", "Price5000", "Price10000", "Price25000", "Price50000", "Price100000",
            "ShopSelected", "MenuSelected", "SettingsSelected", "ShopIdle", "MenuIdle", "SettingsIdle" };
        Directory.CreateDirectory(Art + "Buttons");
        for (int row = 0; row < 4; row++)
        for (int col = 0; col < 3; col++)
        {
            int x = columns[col], y = atlas.height - rows[row + 1];
            int w = columns[col + 1] - x, h = rows[row + 1] - rows[row];
            Color[] colors = atlas.GetPixels(x, y, w, h);
            int left = w, right = 0, bottom = h, top = 0;
            for (int cy = 0; cy < h; cy++)
            for (int cx = 0; cx < w; cx++)
                if (colors[cy * w + cx].a > .025f)
                { left = Math.Min(left, cx); right = Math.Max(right, cx); bottom = Math.Min(bottom, cy); top = Math.Max(top, cy); }
            Require(left <= right && bottom <= top, "Empty button cell " + names[row * 3 + col]);
            var image = new Texture2D(right - left + 1, top - bottom + 1, TextureFormat.RGBA32, false);
            image.SetPixels(atlas.GetPixels(x + left, y + bottom, image.width, image.height));
            image.Apply();
            string path = Art + "Buttons/" + names[row * 3 + col] + ".png";
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            var spriteSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(spriteSettings);
            spriteSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(spriteSettings);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }
        var referenceImporter = (TextureImporter)AssetImporter.GetAtPath(Art + "ShopReference.png");
        referenceImporter.mipmapEnabled = false;
        referenceImporter.textureCompression = TextureImporterCompression.Uncompressed;
        referenceImporter.npotScale = TextureImporterNPOTScale.None;
        referenceImporter.maxTextureSize = 2048;
        referenceImporter.SaveAndReimport();
    }

    private static void BuildNavigation(Transform parent, GoHomeShopController controller)
    {
        // Reuse the authored menu hierarchy, including the original frame,
        // SHOP / MAP / SETTINGS icons, labels, font, anchors and button sizes.
        Transform original = controller.menuSafeArea.transform.Find("BottomNavigation");
        var navigation = Object.Instantiate(original.gameObject, parent, false);
        navigation.name = "BottomNavigation";
        var shop = navigation.transform.Find("SHOP").GetComponent<Button>();
        var map = navigation.transform.Find("MAP").GetComponent<Button>();
        var settings = navigation.transform.Find("SETTINGS").GetComponent<Button>();
        controller.shopTab = shop.GetComponent<Image>();
        controller.mapTab = map.GetComponent<Image>();
        controller.settingsTab = settings.GetComponent<Image>();
        controller.shopTabLabel = shop.transform.Find("Label").GetComponent<TMP_Text>();
        controller.mapTabLabel = map.transform.Find("Label").GetComponent<TMP_Text>();
        controller.settingsTabLabel = settings.transform.Find("Label").GetComponent<TMP_Text>();
        var originalMap = original.Find("MAP").GetComponent<Image>();
        var originalIdle = original.Find("SHOP").GetComponent<Image>();
        controller.shopSelected = controller.settingsSelected = originalMap.sprite;
        controller.shopIdle = controller.settingsIdle = originalIdle.sprite;
        controller.selectedTabText = originalMap.transform.Find("Label").GetComponent<TMP_Text>().color;
        controller.idleTabText = originalIdle.transform.Find("Label").GetComponent<TMP_Text>().color;
        controller.selectedTabMaterial = originalMap.transform.Find("Label").GetComponent<TMP_Text>().fontSharedMaterial;
        controller.idleTabMaterial = originalIdle.transform.Find("Label").GetComponent<TMP_Text>().fontSharedMaterial;
        controller.selectedTabY = new Vector2(originalMap.rectTransform.anchorMin.y, originalMap.rectTransform.anchorMax.y);
        controller.idleTabY = new Vector2(originalIdle.rectTransform.anchorMin.y, originalIdle.rectTransform.anchorMax.y);
        foreach (Button button in new[] { shop, map, settings })
        {
            button.onClick = new Button.ButtonClickedEvent();
            button.interactable = true;
            if (controller.clickAudio != null)
                UnityEventTools.AddPersistentListener(button.onClick, controller.clickAudio.PlayUIClick);
        }
        UnityEventTools.AddPersistentListener(shop.onClick, controller.CloseOffer);
        UnityEventTools.AddPersistentListener(map.onClick, controller.OpenMenu);
        UnityEventTools.AddPersistentListener(settings.onClick, controller.OpenSettings);
    }

    private static void BuildOffer(Transform frame, GoHomeShopController controller)
    {
        var shade = Rect("OfferPreview", frame);
        Stretch(shade);
        shade.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .62f);
        var panel = Rect("Card", shade);
        Place(panel, new Rect(93, 635, 655, 535));
        var image = panel.gameObject.AddComponent<Image>();
        image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        image.type = Image.Type.Sliced;
        image.color = new Color(1, .88f, .56f);
        controller.offerRoot = shade.gameObject;
        controller.offerTitle = Text("Amount", panel, new Rect(35, 40, 585, 100), "1,000 GOLD", 70, false);
        controller.offerPrice = Text("Price", panel, new Rect(35, 145, 585, 70), "49.000 đ", 54, false);
        Text("DemoMessage", panel, new Rect(35, 235, 585, 105),
            "SHOP PREVIEW\nPayments are not connected yet.", 34, false);
        var okay = Rect("OK", panel);
        PlaceLocal(okay, new Rect(170, 375, 315, 103), 535);
        var okayArt = okay.gameObject.AddComponent<Image>();
        okayArt.sprite = image.sprite; okayArt.type = Image.Type.Sliced;
        okayArt.color = new Color(.03f, .62f, 1f);
        var okayButton = okay.gameObject.AddComponent<Button>();
        Configure(okayButton, okayArt, controller);
        UnityEventTools.AddPersistentListener(okayButton.onClick, controller.CloseOffer);
        var label = Text("Label", okay, new Rect(0, 0, 315, 103), "OK", 56, false);
        Stretch(label.rectTransform); label.color = Color.white;
        shade.gameObject.SetActive(false);
    }

    private static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + "Buttons/" + name + ".png");
    private static Material Material(string name, int layer)
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Art + "ShopBackdrop.shader");
        Require(shader != null && !ShaderUtil.ShaderHasError(shader), "Shop shader failed to compile.");
        string path = Art + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
        material.shader = shader; material.SetFloat("_Layer", layer); EditorUtility.SetDirty(material); return material;
    }
    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; go.transform.SetParent(parent, false); return go.GetComponent<RectTransform>();
    }
    private static void Stretch(RectTransform rect)
    { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
    private static void Place(RectTransform rect, Rect pixels)
    {
        rect.anchorMin = new Vector2(pixels.xMin / 841, 1 - pixels.yMax / 1870);
        rect.anchorMax = new Vector2(pixels.xMax / 841, 1 - pixels.yMin / 1870);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
    private static void PlaceLocal(RectTransform rect, Rect pixels, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = pixels.size;
        rect.anchoredPosition = new Vector2(pixels.center.x - 327.5f, -pixels.center.y);
    }
    private static Button SpriteButton(string name, Transform parent, Rect bounds, Sprite sprite, GoHomeShopController controller)
    {
        Require(sprite != null, "Missing sprite " + name);
        var rect = Rect(name, parent); Place(rect, bounds);
        var image = rect.gameObject.AddComponent<Image>(); image.sprite = sprite;
        var button = rect.gameObject.AddComponent<Button>(); Configure(button, image, controller); return button;
    }
    private static void Configure(Button button, Graphic image, GoHomeShopController controller)
    {
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = Color.white; colors.highlightedColor = new Color(1, 1, 1, 1);
        colors.pressedColor = new Color(.75f, .8f, .9f, 1);
        colors.selectedColor = Color.white; colors.fadeDuration = .08f; button.colors = colors;
        if (controller.clickAudio != null) UnityEventTools.AddPersistentListener(button.onClick, controller.clickAudio.PlayUIClick);
    }
    private static TMP_Text Text(string name, Transform parent, Rect bounds, string text, float size, bool normalized = true)
    {
        var rect = Rect(name, parent);
        if (normalized) Place(rect, bounds);
        else PlaceLocal(rect, bounds, 535);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font; label.text = text; label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(.27f, .1f, .025f); label.raycastTarget = false;
        return label;
    }

    private static void Verify(GoHomeShopController controller)
    {
        string saved = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
        float timeScale = Time.timeScale;
        controller.OpenShop();
        Require(controller.IsShowing && !controller.menuSafeArea.activeSelf, "SHOP does not replace the menu.");
        VerifyNavigation(controller);
        var frame = controller.shopRoot.transform.Find("SafeArea/ShopArtwork");
        for (int i = 0; i < 6; i++)
        {
            var button = frame.Find("Buy" + GoHomeShopController.PackAmounts[i]).GetComponent<Button>();
            Require(button.targetGraphic.GetComponent<Image>().sprite != null, "Purchase art is missing.");
            // Persistent events are configured RuntimeOnly, so invoke their
            // equivalent method here and verify the serialized targets below.
            Require(Enumerable.Range(0, button.onClick.GetPersistentEventCount()).Any(n =>
                button.onClick.GetPersistentMethodName(n) == "PreviewPack" && button.onClick.GetPersistentTarget(n) == controller),
                "Pack click disconnected.");
            controller.PreviewPack(i);
            Require(controller.offerRoot.activeSelf && controller.offerPrice.text == GoHomeShopController.PackPrices[i], "Wrong offer preview.");
            controller.Back(); Require(!controller.offerRoot.activeSelf && controller.IsShowing, "Offer back closes the shop.");
        }
        Require(PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") == saved, "Preview altered progress.");
        controller.OpenSettings();
        Require(controller.settings.settingsRoot.activeSelf, "SETTINGS is disconnected.");
        Require(controller.settingsTab.sprite == controller.settingsSelected && controller.shopTab.sprite == controller.shopIdle,
            "Settings selected state is incorrect.");
        controller.Back();
        Require(!controller.settings.settingsRoot.activeSelf && controller.IsShowing, "Back from settings loses the shop.");
        controller.OpenMenu();
        Require(!controller.IsShowing && controller.menuSafeArea.activeSelf, "MENU is disconnected.");
        controller.OpenShop();
        Canvas.ForceUpdateCanvases();
        Render(controller.shopRoot.transform, 354, 787, "Shop-354x787");
        Render(controller.shopRoot.transform, 1080, 2340, "Shop-1080x2340");
        Render(controller.shopRoot.transform, 787, 354, "Shop-landscape");
        controller.CloseShop();
        Time.timeScale = timeScale;
        File.WriteAllText(Output + "/checks.txt", "PASS: All 6 offers use separate PNG sprites and correct pack amounts/prices.\n"
            + "PASS: Shop navigation reuses the exact menu icons, labels, fonts, frame and layout.\n"
            + "PASS: SHOP opens from menu; MENU returns; SETTINGS and selected tabs work.\n"
            + "PASS: Back closes offer, then settings, then shop.\nPASS: No progress/currency mutation from previews.\n"
            + "PASS: Shader compiled; portrait, tall portrait and landscape previews rendered.\n");
    }

    private static void VerifyNavigation(GoHomeShopController controller)
    {
        Transform original = controller.menuSafeArea.transform.Find("BottomNavigation");
        Transform copy = controller.safeArea.Find("BottomNavigation");
        Require(copy != null, "Shop navigation is missing.");
        var a = original.GetComponent<RectTransform>();
        var b = copy.GetComponent<RectTransform>();
        Require(a.anchorMin == b.anchorMin && a.anchorMax == b.anchorMax && a.sizeDelta == b.sizeDelta
            && a.anchoredPosition == b.anchoredPosition, "Navigation position or size differs from menu.");
        foreach (var image in original.GetComponentsInChildren<Image>(true))
        {
            if (image.GetComponent<Button>() != null) continue;
            string path = AnimationUtility.CalculateTransformPath(image.transform, original);
            var equivalent = (path.Length == 0 ? copy : copy.Find(path)).GetComponent<Image>();
            Require(equivalent.sprite == image.sprite && equivalent.material == image.material,
                "Navigation icon/frame differs: " + path);
        }
        foreach (var text in original.GetComponentsInChildren<TMP_Text>(true))
        {
            string path = AnimationUtility.CalculateTransformPath(text.transform, original);
            var equivalent = copy.Find(path).GetComponent<TMP_Text>();
            Require(equivalent.text == text.text && equivalent.font == text.font && equivalent.fontSize == text.fontSize,
                "Navigation label differs: " + path);
        }
        Require(controller.mapTab.sprite == controller.shopIdle && controller.shopTab.sprite == controller.shopSelected,
            "Shop selected state is incorrect.");
    }

    private static void Render(Transform source, int width, int height, string name)
    {
        var cameraObject = new GameObject("Shop preview camera", typeof(Camera));
        var canvasObject = new GameObject("Shop preview canvas", typeof(RectTransform), typeof(Canvas));
        var camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = true; camera.orthographicSize = height / 2f;
        camera.transform.position = new Vector3(0, 0, -100);
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
        camera.cullingMask = 1 << 30; camera.nearClipPlane = .1f; camera.farClipPlane = 200;
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = camera;
        var scaler = source.GetComponentInParent<CanvasScaler>();
        Vector2 reference = scaler != null ? scaler.referenceResolution : new Vector2(1080, 2340);
        float match = scaler != null ? scaler.matchWidthOrHeight : .5f;
        float scale = Mathf.Pow(2, Mathf.Lerp(Mathf.Log(width / reference.x, 2), Mathf.Log(height / reference.y, 2), match));
        var root = canvasObject.GetComponent<RectTransform>();
        root.sizeDelta = new Vector2(width / scale, height / scale);
        root.localScale = Vector3.one * scale;
        var copy = Object.Instantiate(source.gameObject, root, false); copy.SetActive(true);
        foreach (Transform item in copy.GetComponentsInChildren<Transform>(true)) item.gameObject.layer = 30;
        canvasObject.layer = 30;
        var copyRect = copy.GetComponent<RectTransform>(); Stretch(copyRect);
        Stretch(copy.transform.Find("SafeArea").GetComponent<RectTransform>());
        Canvas.ForceUpdateCanvases();
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        var output = new Texture2D(width, height, TextureFormat.RGBA32, false);
        RenderTexture previous = RenderTexture.active;
        camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
        output.ReadPixels(new Rect(0, 0, width, height), 0, 0); output.Apply();
        File.WriteAllBytes(Output + "/" + name + ".png", output.EncodeToPNG());
        RenderTexture.active = previous; camera.targetTexture = null; target.Release();
        Object.DestroyImmediate(target); Object.DestroyImmediate(output);
        Object.DestroyImmediate(canvasObject); Object.DestroyImmediate(cameraObject);
    }

    [MenuItem("Tools/GO HOME/Preview Shop")]
    public static void Preview()
    {
        var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
        if (screens == null) return;
        screens.PreviewMenu();
        var controller = screens.MenuController.GetComponent<GoHomeShopController>();
        if (controller != null) { controller.OpenShop(); Selection.activeGameObject = controller.shopRoot; }
    }
    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
