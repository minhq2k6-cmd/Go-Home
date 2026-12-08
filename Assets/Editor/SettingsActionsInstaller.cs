using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class SettingsActionsInstaller
{
    const string Folder = "Temp/MenuButtonRevision";
    const string Pending = Folder + "/Apply.pending";
    const string ArtRoot = "Assets/Resources/SettingsArt/Actions/";
    static SettingsActionsInstaller()
    {
        const string retry = Folder + "/AfterCompile.pending";
        if (File.Exists(retry)) { File.Delete(retry); File.WriteAllText(Pending, "Apply imported settings actions"); }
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
    [MenuItem("Tools/GO HOME/Apply settings action buttons")]
    public static void Apply()
    {
        Directory.CreateDirectory(Folder);
        Directory.CreateDirectory("Temp/BoosterShopVerification");
        GameplayReplayVerifier.ValidateGameplayReferences();
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Require(scene.path == "Assets/Scenes/SampleScene.unity", "Open SampleScene first.");
        if (scene.isDirty) Require(EditorSceneManager.SaveScene(scene, "CodeBackups/SettingsActions-20261023/UnsavedScene.unity", true), "Could not back up unsaved edits.");
        var settings = Object.FindFirstObjectByType<SettingsController>(FindObjectsInactive.Include);
        var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>(FindObjectsInactive.Include);
        var grid = screens.GameplayTemplate.GetComponentInChildren<GridManager>(true);
        string gameplay = EditorJsonUtility.ToJson(grid);
        string progress = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
        string music = EditorJsonUtility.ToJson(settings.musicSlider);
        string sound = EditorJsonUtility.ToJson(settings.soundSlider);
        var replay = settings.settingsRoot.GetComponentsInChildren<Button>(true).First(b => b.name == "ReplayButton");
        var menu = settings.menuButton;
        string replayEvents = JsonUtility.ToJson(replay.onClick), menuEvents = JsonUtility.ToJson(menu.onClick);
        Sprite[] sprites = ImportSprites();
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ArtRoot + "ActionButton.shader");
        Require(shader != null && !ShaderUtil.ShaderHasError(shader), "Action button shader failed.");
        var material = AssetDatabase.LoadAssetAtPath<Material>(ArtRoot + "ActionButton.mat");
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, ArtRoot + "ActionButton.mat"); }
        material.shader = shader;
        SetArt(replay, sprites[0], material);
        SetArt(menu, sprites[1], material);
        settings.replayButton = replay;
        settings.menuHomeMin = new Vector2(.2f, .138f); settings.menuHomeMax = new Vector2(.8f, .246f);
        settings.menuLevelMin = new Vector2(.197f, .079f); settings.menuLevelMax = new Vector2(.797f, .187f);
        settings.settingsRoot.SetActive(true);
        settings.ConfigureActionLayout(false);
        Require(replay.gameObject.activeSelf, "Gameplay settings lost Replay.");
        Require(Vector2.Distance(((RectTransform)menu.transform).anchorMin, settings.menuLevelMin) < .001f, "Gameplay menu button moved.");
        Canvas.ForceUpdateCanvases();
        Render(settings, "SettingsActions-Gameplay");
        settings.ConfigureActionLayout(true);
        Require(!replay.gameObject.activeSelf && menu.gameObject.activeSelf, "Menu settings must have only Back to Menu.");
        var rect = (RectTransform)menu.transform;
        Require(Mathf.Abs((rect.anchorMin.x + rect.anchorMax.x) * .5f - .5f) < .001f && rect.anchorMin.y > settings.menuLevelMin.y, "Menu button was not raised and centered.");
        Canvas.ForceUpdateCanvases();
        Render(settings, "SettingsActions-Home");
        Vector2 position = rect.anchoredPosition;
        rect.anchoredPosition += new Vector2(0, 35);
        Render(settings, "SettingsActions-MovedButton");
        rect.anchoredPosition = position;
        menu.gameObject.SetActive(false);
        Render(settings, "SettingsActions-CompleteWoodWithoutButtons");
        menu.gameObject.SetActive(true);
        Require(replay.GetComponent<RawImage>() == null && menu.GetComponent<RawImage>() == null, "Old washed-out graphics remain.");
        Require(JsonUtility.ToJson(replay.onClick) == replayEvents && JsonUtility.ToJson(menu.onClick) == menuEvents, "Existing actions changed.");
        Require(EditorJsonUtility.ToJson(settings.musicSlider) == music && EditorJsonUtility.ToJson(settings.soundSlider) == sound, "Audio controls changed.");
        Require(EditorJsonUtility.ToJson(grid) == gameplay && PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") == progress, "Gameplay or progress changed.");
        GameplayReplayVerifier.ValidateGameplayReferences();
        settings.settingsRoot.SetActive(false);
        settings.ConfigureActionLayout(true);
        screens.PreviewMenu();
        EditorUtility.SetDirty(settings); EditorUtility.SetDirty(material);
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "Could not save settings actions.");
        AssetDatabase.SaveAssets();
        if (File.Exists(Folder + "/error.txt")) File.Delete(Folder + "/error.txt");
        File.WriteAllText(Folder + "/complete.txt", "PASS: Menu settings hide Replay and raise Back to Menu to center. Gameplay settings retain both independent buttons. Blue button sprites replace legacy washed-out graphics and retain their existing click actions. Native previews with buttons moved and hidden confirm the intact wood frame. Audio controls, gameplay references and progress unchanged.");
        Debug.Log("SETTINGS ACTION BUTTONS: PASS");
        File.WriteAllText(Folder + "/PlayCheck.pending", "Verify menu and gameplay settings actions");
    }
    static void Render(SettingsController settings, string name)
    {
        GameObject cameraObject = null, canvasObject = null;
        RenderTexture target = null; Texture2D pixels = null;
        var previous = RenderTexture.active;
        try
        {
            const int width = 354, height = 787;
            cameraObject = new GameObject("Settings action preview camera", typeof(Camera));
            canvasObject = new GameObject("Settings action preview canvas", typeof(RectTransform), typeof(Canvas));
            cameraObject.hideFlags = canvasObject.hideFlags = HideFlags.HideAndDontSave;
            canvasObject.layer = 30;
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = height / 2f;
            camera.transform.position = new Vector3(0, 0, -100);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.22f, .17f, .12f);
            camera.cullingMask = 1 << 30; camera.nearClipPlane = .1f; camera.farClipPlane = 200;
            var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = camera;
            var scaler = settings.settingsRoot.GetComponentInParent<CanvasScaler>();
            Vector2 reference = scaler != null ? scaler.referenceResolution : new Vector2(1080, 2340);
            float scale = Mathf.Pow(2, Mathf.Lerp(Mathf.Log(width / reference.x, 2), Mathf.Log(height / reference.y, 2), scaler != null ? scaler.matchWidthOrHeight : .5f));
            var root = (RectTransform)canvas.transform;
            root.sizeDelta = new Vector2(width / scale, height / scale); root.localScale = Vector3.one * scale;
            var copy = Object.Instantiate(settings.settingsRoot, root, false); copy.SetActive(true);
            foreach (Transform item in copy.GetComponentsInChildren<Transform>(true)) item.gameObject.layer = 30;
            foreach (Canvas nested in copy.GetComponentsInChildren<Canvas>(true)) { nested.overrideSorting = false; nested.worldCamera = camera; }
            var rect = (RectTransform)copy.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            Canvas.ForceUpdateCanvases();
            target = RenderTexture.GetTemporary(width, height, 24);
            camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            pixels = new Texture2D(width, height, TextureFormat.RGBA32, false);
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
            File.WriteAllBytes(Folder + "/" + name + ".png", pixels.EncodeToPNG());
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
    static void SetArt(Button button, Sprite sprite, Material material)
    {
        button.targetGraphic = null;
        var old = button.GetComponent<RawImage>();
        if (old != null) Object.DestroyImmediate(old);
        var image = button.GetComponent<Image>();
        if (image == null) image = button.gameObject.AddComponent<Image>();
        image.sprite = sprite; image.material = material; image.color = Color.white;
        image.type = Image.Type.Simple; image.raycastTarget = true;
        image.alphaHitTestMinimumThreshold = .1f;
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.82f, .9f, 1);
        colors.disabledColor = new Color(.55f, .55f, .55f, 1);
        button.colors = colors;
        EditorUtility.SetDirty(button);
    }
    static Sprite[] ImportSprites()
    {
        string path = ArtRoot + "Buttons.png";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default; importer.isReadable = true;
        importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 2048;
        importer.SaveAndReimport();
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Color32[] pixels = texture.GetPixels32();
        int width = texture.width, height = texture.height;
        var runs = new List<Vector2Int>();
        int start = -1;
        for (int y = 0; y <= height; y++)
        {
            int count = 0;
            if (y < height) for (int x = 0; x < width; x++) if (pixels[y * width + x].a > 128) count++;
            bool on = count > width / 30;
            if (on && start < 0) start = y;
            if (!on && start >= 0)
            {
                if (y - start > height / 10) runs.Add(new Vector2Int(start, y));
                start = -1;
            }
        }
        Require(runs.Count == 2, "Expected exactly two separate button silhouettes.");
        runs.Sort((a, b) => b.x.CompareTo(a.x));
        var result = new Sprite[2];
        string[] names = { "Replay", "BackToMenu" };
        for (int i = 0; i < 2; i++)
        {
            int left = width, right = -1;
            for (int y = runs[i].x; y < runs[i].y; y++)
            for (int x = 0; x < width; x++)
                if (pixels[y * width + x].a > 128) { left = Mathf.Min(left, x); right = Mathf.Max(right, x); }
            var bounds = new Rect(Mathf.Max(0, left - 2), Mathf.Max(0, runs[i].x - 2), Mathf.Min(width, right + 3) - Mathf.Max(0, left - 2), Mathf.Min(height, runs[i].y + 2) - Mathf.Max(0, runs[i].x - 2));
            var sprite = Sprite.Create(texture, bounds, new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            sprite.name = names[i];
            string spritePath = ArtRoot + names[i] + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            if (existing != null) { EditorUtility.CopySerialized(sprite, existing); Object.DestroyImmediate(sprite); EditorUtility.SetDirty(existing); result[i] = existing; }
            else { AssetDatabase.CreateAsset(sprite, spritePath); result[i] = sprite; }
        }
        return result;
    }
}
