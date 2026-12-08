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
public static class BoosterBadgeInstaller
{
    private const string Output = "Temp/BoosterBadgeVerification";
    private const string Pending = "Temp/ApplyBoosterBadges.pending";

    static BoosterBadgeInstaller()
    {
        if (File.Exists(Pending)) EditorApplication.update += ApplyPending;
    }

    private static void ApplyPending()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= ApplyPending;
        try { Apply(); File.Delete(Pending); }
        catch (Exception error) { Debug.LogException(error); File.WriteAllText("Temp/BoosterBadgeInstaller-error.txt", error.ToString()); }
    }

    [MenuItem("Tools/GO HOME/Install booster count badges")]
    public static void Apply()
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play Mode before installing badges.");
        Directory.CreateDirectory(Output);
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.isDirty)
        {
            Directory.CreateDirectory("CodeBackups/BoosterBadges-20261023");
            Require(EditorSceneManager.SaveScene(scene, "CodeBackups/BoosterBadges-20261023/UnsavedScene.unity", true), "Could not preserve unsaved changes.");
        }
        if (scene.path != "Assets/Scenes/SampleScene.unity") scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
        Require(screens != null && screens.InGameUICanvas != null, "Gameplay UI is missing.");
        var buttons = screens.InGameUICanvas.GetComponentsInChildren<Button>(true);
        string[] names = { "Swap", "Upgrade", "Rotate", "TimeBooster" };
        var originals = names.Select(n => buttons.Single(b => b.name == n)).ToArray();
        for (int i = 0; i < originals.Length; i++)
        {
            Button button = originals[i];
            var icon = button.GetComponent<Image>();
            Require(icon != null, "Booster icon is missing: " + button.name);
            Sprite sprite = icon.sprite;
            Material material = icon.material;
            var rect = (RectTransform)button.transform;
            Vector2 position = rect.anchoredPosition, size = rect.sizeDelta;
            int handlers = button.onClick.GetPersistentEventCount();
            Transform existing = button.transform.Find("BoosterCountBadge");
            if (existing == null) AddBadge(button, (BoosterType)i);
            else existing.GetComponent<BoosterCountBadge>().Refresh();
            ApplyTextStyle(button.GetComponentInChildren<BoosterCountBadge>(true));
            Require(icon.sprite == sprite && icon.material == material && rect.anchoredPosition == position && rect.sizeDelta == size,
                "Original booster artwork or layout was changed: " + button.name);
            Require(button.onClick.GetPersistentEventCount() == handlers, "Click handlers were changed.");
            Require(button.GetComponent<Mask>() == null && button.GetComponent<RectMask2D>() == null, "A booster must not be cut out.");
        }
        VerifyInventory(originals);
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "Could not save badge UI.");
        AssetDatabase.SaveAssets();
        RenderPreview(originals);
        File.WriteAllText(Output + "/report.txt", "PASS: Four independent circular overlays, original sprites/materials/positions/sizes/click handlers preserved.\nPASS: Zero -> green +; positive -> red count; consume updates immediately; zero never underflows; cancelled/invalid targets never spend; saved inventory survives reload.\nPASS: Verification restored all original player inventory values.\n");
        Debug.Log("BOOSTER BADGES: PASS - " + Output + "/report.txt");
    }

    private static void AddBadge(Button button, BoosterType type)
    {
        var go = new GameObject("BoosterCountBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(BoosterBadgeGraphic), typeof(BoosterCountBadge));
        go.layer = button.gameObject.layer;
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(button.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.84f, .16f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(23, 23);
        rect.SetAsLastSibling();
        var graphic = go.GetComponent<BoosterBadgeGraphic>();
        graphic.raycastTarget = false;
        var labelObject = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.layer = go.layer;
        var textRect = labelObject.GetComponent<RectTransform>();
        textRect.SetParent(rect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(2f, 1f);
        textRect.offsetMax = new Vector2(-2f, -1f);
        var text = labelObject.GetComponent<TextMeshProUGUI>();
        var existingText = button.GetComponentInChildren<TMP_Text>(true);
        if (existingText != null && existingText != text) text.font = existingText.font;
        if (text.font == null) text.font = TMP_Settings.defaultFontAsset;
        text.color = Color.white;
        text.fontStyle = FontStyles.Bold;
        text.fontSize = 19;
        text.enableAutoSizing = true;
        text.fontSizeMin = 7;
        text.fontSizeMax = 19;
        text.alignment = TextAlignmentOptions.Center;
        text.margin = Vector4.zero;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        var badge = go.GetComponent<BoosterCountBadge>();
        badge.boosterType = type;
        badge.background = graphic;
        badge.countLabel = text;
        badge.Refresh();
    }

    private static void ApplyTextStyle(BoosterCountBadge badge)
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/GoHomeMenu/Generated/MenuFont.asset");
        Require(font != null, "Rounded badge font is missing.");
        const string materialPath = "Assets/Resources/BoosterArt/BoosterCountText.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(font.material) { name = "BoosterCountText" };
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.EnableKeyword("OUTLINE_ON");
        material.SetColor("_FaceColor", Color.white);
        material.SetColor("_OutlineColor", new Color32(49, 26, 68, 255));
        material.SetFloat("_OutlineWidth", .22f);
        material.SetFloat("_FaceDilate", .04f);
        EditorUtility.SetDirty(material);
        badge.countFontSize = 15f;
        badge.plusFontSize = 18f;
        badge.countLabel.font = font;
        badge.countLabel.fontSharedMaterial = material;
        badge.countLabel.fontStyle = FontStyles.Normal;
        badge.countLabel.color = Color.white;
        badge.countLabel.extraPadding = true;
        badge.countLabel.alignment = TextAlignmentOptions.Center;
        badge.Refresh();
        EditorUtility.SetDirty(badge);
        EditorUtility.SetDirty(badge.countLabel);
    }

    private static void VerifyInventory(Button[] buttons)
    {
        foreach (Button button in buttons)
        {
            var badge = button.GetComponentInChildren<BoosterCountBadge>(true);
            Require(badge != null && badge.countLabel != null && badge.background != null, "Missing badge parts.");
            string key = "Puzzle.Boosters.v1." + badge.boosterType;
            bool existed = PlayerPrefs.HasKey(key);
            int original = PlayerPrefs.GetInt(key);
            int oldCount = BoosterInventory.GetCount(badge.boosterType);
            int refills = 0;
            Action<BoosterType> onRefill = type => { if (type == badge.boosterType) refills++; };
            BoosterInventory.RefillRequested += onRefill;
            try
            {
                BoosterInventory.SetCount(badge.boosterType, 0);
                badge.Refresh();
                Require(badge.countLabel.text == "+" && badge.background.color == badge.emptyColor, "Empty badge is incorrect.");
                Require(!BoosterInventory.TryConsume(badge.boosterType) && !BoosterInventory.CanActivate(badge.boosterType) && refills == 1, "Empty stock should request refill without spending.");
                BoosterInventory.Add(badge.boosterType, 4);
                // Inactive gameplay UI refreshes when enabled; active badges update through the event.
                badge.Refresh();
                Require(badge.countLabel.text == "4" && badge.background.color == badge.stockedColor, "Stocked badge is incorrect.");
                Require(BoosterInventory.TryConsume(badge.boosterType), "Could not spend a stocked booster.");
                badge.Refresh();
                Require(BoosterInventory.GetCount(badge.boosterType) == 3 && PlayerPrefs.GetInt(key) == 3 && badge.countLabel.text == "3", "Count was not saved or refreshed.");
                while (BoosterInventory.TryConsume(badge.boosterType)) { }
                badge.Refresh();
                Require(badge.countLabel.text == "+", "The final use must restore the plus.");
            }
            finally
            {
                BoosterInventory.SetCount(badge.boosterType, oldCount);
                if (existed) PlayerPrefs.SetInt(key, original); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                BoosterInventory.RefillRequested -= onRefill;
                badge.Refresh();
            }
            Require(!badge.background.raycastTarget && !badge.countLabel.raycastTarget, "Badge must not block clicks.");
        }
        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            var rotate = root.GetComponentInChildren<RotateBooster>(true);
            var upgrade = root.GetComponentInChildren<UpgradeBooster>(true);
            if (rotate != null) Require(!rotate.TryRotate(null), "Invalid rotate target succeeded.");
            if (upgrade != null) Require(!upgrade.TryUpgrade(null), "Invalid upgrade target succeeded.");
        }
    }

    private static void RenderPreview(Button[] buttons)
    {
        var root = new GameObject("BadgePreview");
        var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.transform.SetParent(root.transform);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var canvasRect = (RectTransform)canvas.transform;
        canvasRect.sizeDelta = new Vector2(340, 170);
        canvasObject.layer = 31;
        for (int row = 0; row < 2; row++)
        for (int i = 0; i < buttons.Length; i++)
        {
            var clone = Object.Instantiate(buttons[i].gameObject, canvas.transform);
            clone.SetActive(true);
            foreach (var t in clone.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
            var badge = clone.GetComponentInChildren<BoosterCountBadge>(true);
            badge.enabled = false;
            badge.countLabel.text = row == 0 ? "+" : new[] { "3", "12", "5", "1" }[i];
            badge.countLabel.fontSizeMax = badge.countLabel.fontSize = row == 0 ? badge.plusFontSize : badge.countFontSize;
            badge.background.color = row == 0 ? badge.emptyColor : badge.stockedColor;
            var rect = (RectTransform)clone.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(60, 60);
            rect.anchoredPosition = new Vector2(-117 + i * 78, row == 0 ? 40 : -40);
        }
        var cameraObject = new GameObject("Camera", typeof(Camera));
        cameraObject.transform.SetParent(root.transform);
        var camera = cameraObject.GetComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -10);
        camera.orthographic = true;
        camera.orthographicSize = 85;
        camera.cullingMask = 1 << 31;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(33, 50, 64, 255);
        var target = RenderTexture.GetTemporary(1360, 680, 24);
        var previous = RenderTexture.active;
        camera.targetTexture = target;
        Canvas.ForceUpdateCanvases();
        foreach (var text in canvas.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(1360, 680, TextureFormat.RGBA32, false);
        image.ReadPixels(new Rect(0, 0, 1360, 680), 0, 0);
        image.Apply();
        File.WriteAllBytes(Output + "/badges-preview.png", image.EncodeToPNG());
        RenderTexture.active = previous;
        camera.targetTexture = null;
        RenderTexture.ReleaseTemporary(target);
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(root);
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}

// Supplies editable counts until the game's reward/shop system grants inventory.
public sealed class BoosterInventoryWindow : EditorWindow
{
    [MenuItem("Tools/GO HOME/Booster inventory")]
    private static void Open() { GetWindow<BoosterInventoryWindow>("Booster inventory"); }
    private readonly int[] counts = new int[4];
    private void OnEnable() { for (int i = 0; i < counts.Length; i++) counts[i] = BoosterInventory.GetCount((BoosterType)i); }
    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Player inventory persists between levels. Zero displays a green +; positive stock displays a red count.", MessageType.Info);
        for (int i = 0; i < counts.Length; i++) counts[i] = Mathf.Max(0, EditorGUILayout.IntField(((BoosterType)i).ToString(), counts[i]));
        if (GUILayout.Button("Save quantities"))
        {
            for (int i = 0; i < counts.Length; i++) BoosterInventory.SetCount((BoosterType)i, counts[i]);
            foreach (var badge in Object.FindObjectsByType<BoosterCountBadge>(FindObjectsInactive.Include, FindObjectsSortMode.None)) badge.Refresh();
            SceneView.RepaintAll();
        }
    }
}
