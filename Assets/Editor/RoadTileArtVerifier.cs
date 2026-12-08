using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Checks the imported road art without modifying gameplay or the open scene.</summary>
[InitializeOnLoad]
public static class RoadTileArtVerifier
{
    const string Pending = "Temp/VerifyRoadTiles.pending";
    const string Output = "Temp/RoadTileUpdate";
    static readonly string[] Names = { "StraightVertical", "StraightHorizontal", "CornerUpRight", "CornerUpLeft", "CornerDownRight", "CornerDownLeft", "JunctionUp", "JunctionDown", "JunctionLeft", "JunctionRight", "Crossroads" };
    static readonly string[] Prefabs = { "Thang", "ngang", "phai len", "trai len", "phai xuong", "trai xuong ", "nga 3 len", "nga 3 xuong", "nga 3 trai", "nga 3 phai", "nga 4" };
    static readonly int[] Masks = { 3, 12, 9, 5, 10, 6, 13, 14, 7, 11, 15 };
    static RoadTileArtVerifier()
    {
        EditorApplication.update += CheckPending;
        EditorApplication.projectChanged += CheckPending;
    }
    static void CheckPending()
    {
        if (!File.Exists(Pending) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= CheckPending;
        File.Delete(Pending);
        try { Verify(); }
        catch (Exception e) { Directory.CreateDirectory(Output); File.WriteAllText(Output + "/unity-error.txt", e.ToString()); Debug.LogException(e); }
    }

    [MenuItem("Tools/GO HOME/Verify approved road tile art")]
    public static void Verify()
    {
        Directory.CreateDirectory(Output);
        var checks = new List<string>();
        var sprites = new List<Sprite>();
        for (int i = 0; i < Names.Length; i++)
        {
            string path = "Assets/Resources/RoadTileArt/" + Names[i] + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single();
            Require(Mathf.Abs(sprite.bounds.size.x - 1f) < .001f && Mathf.Abs(sprite.bounds.size.y - 1f) < .001f, Names[i] + " size is not 1x1.");
            Require(Vector2.Distance(sprite.pivot, new Vector2(256, 256)) < .01f, Names[i] + " pivot is not centered.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/" + Prefabs[i] + ".prefab");
            Require(prefab != null && prefab.GetComponent<SpriteRenderer>().sprite == sprite, Names[i] + " prefab sprite does not match.");
            var block = prefab.GetComponent<PathBlock>();
            int mask = (block.connectUp ? 1 : 0) | (block.connectDown ? 2 : 0) | (block.connectLeft ? 4 : 0) | (block.connectRight ? 8 : 0);
            Require(mask == Masks[i] && !block.isStart && !block.isEnd, Names[i] + " connection mask changed.");
            Require(prefab.GetComponent<BoxCollider2D>() != null && prefab.GetComponent<DraggableBlock>() != null && prefab.GetComponent<SecretCard>() != null, Names[i] + " gameplay components missing.");
            var pixels = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Require(pixels.LoadImage(File.ReadAllBytes(path)), "PNG decode failed.");
                foreach (var corner in new[] { new Vector2Int(0, 0), new Vector2Int(511, 0), new Vector2Int(0, 511), new Vector2Int(511, 511) })
                    Require(pixels.GetPixel(corner.x, corner.y).a < .01f, Names[i] + " has an opaque corner.");
                var ends = new[] { new Vector2Int(256, 496), new Vector2Int(256, 15), new Vector2Int(15, 256), new Vector2Int(496, 256) };
                for (int port = 0; port < 4; port++)
                {
                    Color c = pixels.GetPixel(ends[port].x, ends[port].y);
                    bool road = c.g > .80f && c.g > c.r * .80f && c.b > .25f;
                    Require(road == ((mask & (1 << port)) != 0), Names[i] + " painted opening does not match port " + port);
                }
            }
            finally { Object.DestroyImmediate(pixels); }
            sprites.Add(sprite);
            checks.Add("PASS " + Names[i] + ": assigned sprite, 1x1 size, centered pivot, four alpha corners, correct painted openings and unchanged gameplay components.");
        }
        Render(sprites);
        File.WriteAllLines(Output + "/unity-checks.txt", checks);
        File.WriteAllText(Output + "/complete.txt", "PASS: All 11 approved road tile sprites imported and assigned; 1x1 bounds and centered pivots; transparent rounded corners; painted openings match all connection masks; gameplay components unchanged; native preview rendered.");
        Debug.Log("APPROVED ROAD TILES: PASS");
    }

    static void Render(List<Sprite> sprites)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        RenderTexture rt = null;
        Texture2D image = null;
        Material material = null;
        var previous = RenderTexture.active;
        try
        {
            var cameraObject = new GameObject("Approved tile verification camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.orthographic = true; camera.orthographicSize = 1.8f;
            camera.transform.position = new Vector3(0, 0, -10);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.49f, .68f, .51f, 1);
            camera.cullingMask = 1 << 30;
            material = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default"));
            for (int i = 0; i < sprites.Count; i++)
            {
                var item = new GameObject(Names[i], typeof(SpriteRenderer));
                SceneManager.MoveGameObjectToScene(item, scene); item.layer = 30;
                item.transform.position = new Vector3((i % 4 - 1.5f) * 1.12f, (1 - i / 4) * 1.12f, 0);
                var renderer = item.GetComponent<SpriteRenderer>(); renderer.sprite = sprites[i]; renderer.sharedMaterial = material;
            }
            rt = RenderTexture.GetTemporary(1200, 900, 24);
            camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
            image = new Texture2D(1200, 900, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0); image.Apply();
            File.WriteAllBytes(Output + "/UnityTilePreview.png", image.EncodeToPNG());
            camera.targetTexture = null;
        }
        finally
        {
            RenderTexture.active = previous;
            if (rt != null) RenderTexture.ReleaseTemporary(rt);
            if (image != null) Object.DestroyImmediate(image);
            if (material != null) Object.DestroyImmediate(material);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
