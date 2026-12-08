using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Repairs existing graphics only; button actions, positions and saved progress are retained.
public static class UILayerAudit
{
    private const string Output = "Temp/UILayerAudit";
    [MenuItem("Tools/GO HOME/Repair and verify UI layers")]
    public static void Apply()
    {
        Directory.CreateDirectory(Output);
        Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play Mode before repairing saved UI.");
        var currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (currentScene.isDirty)
        {
            Directory.CreateDirectory("CodeBackups/UILayerAudit-20261022");
            Require(EditorSceneManager.SaveScene(currentScene, "CodeBackups/UILayerAudit-20261022/UnsavedScene.unity", true), "Could not back up unsaved scene changes.");
        }
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        string settingsArt = "Assets/Resources/SettingsArt/SettingsBackground.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(settingsArt);
        // The saved scene refers to the single sprite (21300000), but automatic
        // slicing had replaced it with two unrelated sprite IDs.
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.textureType = TextureImporterType.Sprite;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(settingsArt);
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(settingsArt);
        Require(sprite != null, "Settings full sprite is missing.");
        Shader settingsShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/SettingsArt/SettingsLayers.shader");
        Require(settingsShader != null && !ShaderUtil.ShaderHasError(settingsShader), "Settings shader failed.");
        var report = new StringBuilder();
        foreach (var root in scene.GetRootGameObjects())
        foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
        {
            if (graphic is Image image && image.gameObject.name == "SettingsPanel")
            {
                image.sprite = sprite;
                image.material = MaterialFor("SettingsBackground", settingsShader, 0, new Rect());
                EditorUtility.SetDirty(image);
            }
            if (graphic is RawImage raw && raw.texture == texture)
            {
                int layer = raw.name == "CloseButton" ? 2 : raw.name.Contains("Plus") || raw.name.Contains("Minus") ? 3 : 1;
                raw.material = MaterialFor(raw.name, settingsShader, layer, raw.uvRect);
                EditorUtility.SetDirty(raw);
            }
            if (graphic is Image track && (track.name == "MusicSlider" || track.name == "SoundSlider"))
            {
                Rect bounds = track.name == "MusicSlider" ? new Rect(.263f,.575f,.476f,.039f) : new Rect(.263f,.368f,.476f,.038f);
                track.sprite = sprite;
                track.color = Color.white;
                track.type = Image.Type.Simple;
                track.material = MaterialFor(track.name, settingsShader, 4, bounds);
                EditorUtility.SetDirty(track);
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "Could not save repaired graphics.");
        AssetDatabase.SaveAssets();
        foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Resources" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            Require(!ShaderUtil.ShaderHasError(shader), "Shader failed: " + path);
            report.AppendLine("Shader OK: " + path);
        }
        foreach (var root in scene.GetRootGameObjects())
        foreach (var button in root.GetComponentsInChildren<Button>(true))
        {
            string path = AnimationUtility.CalculateTransformPath(button.transform, null);
            Require(button.targetGraphic != null, "Missing button graphic: " + path);
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                Require(button.onClick.GetPersistentTarget(i) != null, "Missing click target: " + path);
            report.AppendLine("Button: " + path + " | " + button.targetGraphic.GetType().Name + " | events=" + button.onClick.GetPersistentEventCount());
        }
        foreach (string name in new[] { "Victory", "Failure" })
        {
            var source = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/ResultArt/" + name + ".png");
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/ResultArt/" + name + "Artwork.mat");
            Render(source, mat, name + "-background", 400, 434);
            var pixels = Render(source, mat, name + "-full", source.width, source.height);
            var wood = pixels.GetPixel((int)(source.width*.5f), (int)(source.height*.115f));
            Require(wood.a > .95f && wood.r > wood.b, "Result background has a button or hole: " + name);
            Object.DestroyImmediate(pixels);
        }
        Render(texture, AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/SettingsArt/SettingsBackground.mat"), "Settings-background", 324, 441);
        Render(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/ShopArt/ShopReference.png"),
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/ShopArt/ShopBackground.mat"), "Shop-background", 337, 748);
        File.WriteAllText(Output + "/checks.txt", report.ToString());
        Debug.Log("UI_LAYER_AUDIT_PASS");
    }

    private static Material MaterialFor(string name, Shader shader, int layer, Rect bounds)
    {
        string path = "Assets/Resources/SettingsArt/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = shader;
        mat.SetFloat("_Layer", layer);
        mat.SetVector("_ButtonRect", new Vector4(bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMax));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Texture2D Render(Texture2D source, Material material, string name, int width, int height)
    {
        var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(false, true, Color.clear);
        Graphics.Blit(source, rt, material);
        var output = new Texture2D(width, height, TextureFormat.RGBA32, false);
        RenderTexture.active = rt;
        output.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        output.Apply();
        File.WriteAllBytes(Output + "/" + name + ".png", output.EncodeToPNG());
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        return output;
    }
    private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
}
