using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Preserves the authored layout and source pixels. Only the interactive
// Next Level artwork is separated; the decorative composition stays intact.
[InitializeOnLoad]
public static class FailureUIInstaller
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string ArtPath = "Assets/Resources/ResultArt/";
    private const string Output = "Temp/FailureVerification";
    private const string Pending = "Temp/ApplyFailureUI.pending";

    static FailureUIInstaller()
    {
        if (!File.Exists(Pending)) return;
        EditorApplication.update += ApplyPending;
    }

    private static void ApplyPending()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.ExitPlaymode();
            return;
        }
        EditorApplication.update -= ApplyPending;
        File.Delete(Pending);
        Apply();
    }

    public static void Apply()
    {
        try
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                Require(!scene.isDirty, "Save the current scene before applying failure UI.");
                scene = EditorSceneManager.OpenScene(ScenePath);
            }
            if (scene.isDirty)
            {
                Directory.CreateDirectory("CodeBackups/Failure-Separate-20261020");
                Require(EditorSceneManager.SaveScene(scene,
                    "CodeBackups/Failure-Separate-20261020/UnsavedScene.unity", true),
                    "Could not preserve the current editor changes.");
            }
            var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
            Require(screens != null && screens.InGameUICanvas != null, "Missing saved game UI.");
            Transform win = screens.InGameUICanvas.transform.Find("LoseScreen");
            Transform card = win.Find("ResultFrame/ResultCard");
            var artwork = card.GetComponent<Image>();
            var next = card.Find("RetryButton").GetComponent<Button>();
            var nextArt = next.GetComponent<RawImage>();
            Require(artwork != null && nextArt != null, "Missing existing result artwork.");
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ArtPath + "VictoryLayers.shader");
            Require(shader != null && !ShaderUtil.ShaderHasError(shader), "Failure layer shader did not compile.");
            artwork.material = MaterialFor("FailureArtwork", shader, 0);
            nextArt.material = MaterialFor("FailureRetry", shader, 1);
            // Preserve this Button, all its persistent click handlers, UVs,
            // anchors, dimensions, sounds and GameResultScreen references.
            next.targetGraphic = nextArt;
            Transform close = card.Find("CloseButton");
            if (close != null) Object.DestroyImmediate(close.gameObject);
            win.gameObject.SetActive(false);
            EditorUtility.SetDirty(artwork);
            EditorUtility.SetDirty(nextArt);
            EditorSceneManager.MarkSceneDirty(win.gameObject.scene);
            Require(EditorSceneManager.SaveScene(win.gameObject.scene), "Could not save scene.");
            AssetDatabase.SaveAssets();
            Verify();
            File.WriteAllText(Output + "/complete.txt", "Failure UI applied and verified.");
            Debug.Log("VICTORY_UI_APPLIED: original layout retained, X removed, Next Level independently rendered.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/failure.txt", error.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else throw;
        }
    }

    private static Material MaterialFor(string name, Shader shader, int layer)
    {
        string path = ArtPath + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetFloat("_Layer", layer);
        material.SetVector("_ButtonRect", new Vector4(.305f, .047f, .696f, .183f));
        material.SetVector("_CloseRect", new Vector4(.82f, .765f, .945f, .88f));
        EditorUtility.SetDirty(material);
        return material;
    }

    public static void Verify()
    {
        var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
        Transform win = screens.InGameUICanvas.transform.Find("LoseScreen");
        Transform card = win.Find("ResultFrame/ResultCard");
        var artwork = card.GetComponent<Image>();
        var next = card.Find("RetryButton").GetComponent<Button>();
        Require(card.Find("CloseButton") == null, "Win close button still exists.");
        Require(artwork.material != null && artwork.material.GetFloat("_Layer") == 0, "Background layer missing.");
        Require(next.targetGraphic.material.GetFloat("_Layer") == 1, "Button layer missing.");
        Require(next.onClick.GetPersistentEventCount() == 2, "Next click handlers changed.");
        Require(Enumerable.Range(0, next.onClick.GetPersistentEventCount()).Any(i =>
            next.onClick.GetPersistentMethodName(i) == "RestartResult" &&
            next.onClick.GetPersistentTarget(i) == screens), "RestartResult is disconnected.");
        Require(Enumerable.Range(0, next.onClick.GetPersistentEventCount()).Any(i =>
            next.onClick.GetPersistentMethodName(i) == "PlayUIClick"), "Click sound is disconnected.");
        Require(screens.InGameUICanvas.transform.Find("WinScreen/ResultFrame/ResultCard/CloseButton") == null, "Win close button returned.");
        var source = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath + "Failure.png");
        Require(artwork.sprite.texture == source && next.GetComponent<RawImage>().texture == source,
            "Original artwork was replaced.");
        Directory.CreateDirectory(Output);
        VerifyPixels(source, artwork.material, next.targetGraphic.material);
        RenderPreview(card, 354, 787, "portrait");
        RenderPreview(card, 787, 354, "landscape");
        File.WriteAllText(Output + "/checks.txt", "PASS: Original texture, layout and next-button click bindings retained.\n"
            + "PASS: Win X removed; loss screen retained.\nPASS: UI layer shader compiled.\n");
    }

    private static void VerifyPixels(Texture2D texture, Material background, Material button)
    {
        var reference = new Material(background);
        reference.SetVector("_ButtonRect", new Vector4(-2,-2,-1,-1));
        reference.SetVector("_CloseRect", new Vector4(-2,-2,-1,-1));
        var tint = new Material(button);
        tint.SetColor("_Color", new Color(.82f,.82f,.82f,1));
        Texture2D original = RenderLayers(texture, reference);
        Texture2D split = RenderLayers(texture, background, button);
        Texture2D empty = RenderLayers(texture, background);
        Texture2D pressed = RenderLayers(texture, background, tint);
        Color32[] a = original.GetPixels32(), b = split.GetPixels32(), p = pressed.GetPixels32();
        int differences = 0, pressedOutside = 0, pressedInside = 0;
        for (int y=0; y<texture.height; y++)
        for (int x=0; x<texture.width; x++)
        {
            float u=(x+.5f)/texture.width, v=(y+.5f)/texture.height;
            int i=y*texture.width+x;
            bool close = u>=.819f && u<=.946f && v>=.764f && v<=.881f;
            bool restoredWood = u>=.279f && u<=.731f && v<=.216f;
            if (!close && !restoredWood && (Math.Abs(a[i].r-b[i].r)>1 || Math.Abs(a[i].g-b[i].g)>1
                || Math.Abs(a[i].b-b[i].b)>1 || Math.Abs(a[i].a-b[i].a)>1)) differences++;
            if (!p[i].Equals(b[i]))
            {
                if (u>=.304f && u<=.703f && v>=.046f && v<=.184f) pressedInside++;
                else pressedOutside++;
            }
        }
        Require(differences==0,"Original pixels changed outside repaired areas: "+differences);
        Color wood = empty.GetPixel((int)(texture.width*.5f),(int)(texture.height*.115f));
        Require(wood.a>.95f && wood.r>wood.b,
            "The independent button must reveal solid wood, not blue text or a hole.");
        Require(pressedOutside==0 && pressedInside>100,"Button tint affects other artwork.");
        File.WriteAllText(Output+"/pixel-checks.txt", "PASS: 0 changed pixels outside repaired areas (tolerance 1/255).\n"
            +"PASS: Solid wood beneath the independent button.\n"
            +"PASS: Pressed tint affects only the independent button.\n");
        Object.DestroyImmediate(reference); Object.DestroyImmediate(tint);
        Object.DestroyImmediate(original); Object.DestroyImmediate(split);
        Object.DestroyImmediate(empty); Object.DestroyImmediate(pressed);
    }

    private static Texture2D RenderLayers(Texture2D source, params Material[] materials)
    {
        var target = new RenderTexture(source.width,source.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        target.Create();
        var previous = RenderTexture.active;
        RenderTexture.active=target;
        GL.Clear(false,true,Color.clear);
        foreach(var material in materials) Graphics.Blit(source,target,material);
        var output = new Texture2D(source.width,source.height,TextureFormat.RGBA32,false,true);
        RenderTexture.active=target;
        output.ReadPixels(new Rect(0,0,source.width,source.height),0,0); output.Apply();
        RenderTexture.active=previous; target.Release(); Object.DestroyImmediate(target);
        return output;
    }

    private static void RenderPreview(Transform source, int width, int height, string name)
    {
        // Render a disposable copy, without activating or saving the gameplay scene.
        var cameraObject = new GameObject("Failure preview camera", typeof(Camera));
        var canvasObject = new GameObject("Failure preview canvas", typeof(RectTransform), typeof(Canvas));
        var camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = height * .5f;
        camera.transform.position = new Vector3(0, 0, -100);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.18f, .32f, .34f);
        camera.cullingMask = 1 << 30;
        camera.nearClipPlane = .1f;
        camera.farClipPlane = 200;
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        var root = canvasObject.GetComponent<RectTransform>();
        root.sizeDelta = new Vector2(width, height);
        var copy = Object.Instantiate(source.gameObject, root, false);
        foreach (Transform item in copy.GetComponentsInChildren<Transform>(true)) item.gameObject.layer = 30;
        canvasObject.layer = 30;
        var fitter = copy.GetComponent<AspectRatioFitter>();
        float ratio = fitter.aspectRatio;
        Object.DestroyImmediate(fitter);
        var rect = copy.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        // Same expanded frame bounds as the saved result screen.
        float cardWidth = Mathf.Min(width * 1.14f, height * 1.04f * ratio);
        rect.sizeDelta = new Vector2(cardWidth, cardWidth / ratio);
        copy.SetActive(true);
        Canvas.ForceUpdateCanvases();
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        var output = new Texture2D(width, height, TextureFormat.RGBA32, false);
        RenderTexture previous = RenderTexture.active;
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        output.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        output.Apply();
        File.WriteAllBytes(Output + "/" + name + ".png", output.EncodeToPNG());
        RenderTexture.active = previous;
        camera.targetTexture = null;
        target.Release();
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(output);
        Object.DestroyImmediate(canvasObject);
        Object.DestroyImmediate(cameraObject);
    }

    [MenuItem("Tools/GO HOME/Preview Failure")]
    public static void PreviewFailure()
    {
        if (Application.isPlaying) return;
        var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
        if (screens == null) return;
        screens.PreviewLevel();
        screens.InGameUICanvas.transform.Find("LoseScreen").gameObject.SetActive(false);
        var win = screens.InGameUICanvas.transform.Find("LoseScreen");
        win.gameObject.SetActive(true);
        Selection.activeGameObject = win.gameObject;
    }

    [MenuItem("Tools/GO HOME/Hide Result Preview")]
    public static void HidePreview()
    {
        var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
        if (screens == null) return;
        screens.InGameUICanvas.transform.Find("LoseScreen").gameObject.SetActive(false);
        screens.InGameUICanvas.transform.Find("LoseScreen").gameObject.SetActive(false);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

