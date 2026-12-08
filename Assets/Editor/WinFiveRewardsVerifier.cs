using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class WinFiveRewardsVerifier
{
    const string Folder = "Temp/WinFiveRewards";
    static WinFiveRewardsVerifier()
    {
        if (File.Exists(Folder + "/AfterCompile.pending")) { File.Delete(Folder + "/AfterCompile.pending"); File.WriteAllText(Folder + "/Verify.pending", "Verify five EXP and coins"); }
        EditorApplication.update += Check;
    }
    static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Check()
    {
        if (!File.Exists(Folder + "/Verify.pending") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(Folder + "/Verify.pending");
        try
        {
            GameplayReplayVerifier.ValidateGameplayReferences();
            string progress = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
            int[] inventory = Enumerable.Range(0,4).Select(i => BoosterInventory.GetCount((BoosterType)i)).ToArray();
            int checks = WinRewardRulesTests.Run();
            AssetDatabase.ImportAsset("Assets/Resources/ResultArt/VictoryLayers.shader", ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/ResultArt/VictoryLayers.shader");
            Need(shader != null && !ShaderUtil.ShaderHasError(shader), "Victory shader failed.");
            RenderVictory();
            Need(progress == PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") && Enumerable.Range(0,4).All(i => BoosterInventory.GetCount((BoosterType)i) == inventory[i]), "Verification changed real player data.");
            GameplayReplayVerifier.ValidateGameplayReferences();
            if (File.Exists(Folder + "/error.txt")) File.Delete(Folder + "/error.txt");
            File.WriteAllText(Folder + "/complete.txt", "PASS: " + checks + " native reward, save/reload, legacy migration, duplicate, replay, attempt/session and overflow checks. Victory shader compiled; real XP counter and fill, +5 EXP and +5 coin captions verified on a transient clone, with no wallet writes. Native victory preview rendered. Real progress, booster stock and gameplay hand-slot references unchanged.");
            Debug.Log("WIN FIVE REWARDS: PASS");
        }
        catch(Exception e) { File.WriteAllText(Folder + "/error.txt", e.ToString()); Debug.LogException(e); }
    }
    static void RenderVictory()
    {
        GameObject cameraObject = null, canvasObject = null;
        RenderTexture target = null; Texture2D pixels = null;
        RenderTexture previous = RenderTexture.active;
        try
        {
            var result = Object.FindFirstObjectByType<GameResultScreen>(FindObjectsInactive.Include);
            Need(result != null, "Result screen template missing.");
            var source = (GameObject)typeof(GameResultScreen).GetField("winScreen",BindingFlags.Instance | BindingFlags.NonPublic).GetValue(result);
            Need(source != null, "Victory UI missing.");
            const int width = 354, height = 787;
            cameraObject = new GameObject("Victory XP preview camera",typeof(Camera));
            canvasObject = new GameObject("Victory XP preview canvas",typeof(RectTransform),typeof(Canvas));
            cameraObject.hideFlags = canvasObject.hideFlags = HideFlags.HideAndDontSave;
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = height / 2f; camera.transform.position = new Vector3(0,0,-100);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.22f,.17f,.12f); camera.cullingMask = 1 << 30; camera.farClipPlane = 200;
            canvasObject.layer = 30;
            var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = camera;
            var scaler = source.GetComponentInParent<CanvasScaler>();
            Vector2 reference = scaler != null ? scaler.referenceResolution : new Vector2(1080,2340);
            float scale = Mathf.Pow(2,Mathf.Lerp(Mathf.Log(width/reference.x,2),Mathf.Log(height/reference.y,2),scaler != null ? scaler.matchWidthOrHeight : .5f));
            var root = (RectTransform)canvas.transform; root.sizeDelta = new Vector2(width/scale,height/scale); root.localScale = Vector3.one * scale;
            var copy = Object.Instantiate(source,root,false); copy.SetActive(true);
            var rect = (RectTransform)copy.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            var card = copy.transform.Find("ResultFrame/ResultCard") as RectTransform;
            Need(card != null,"Victory result card missing.");
            var effect = copy.GetComponent<WinCoinRewardEffect>() ?? copy.AddComponent<WinCoinRewardEffect>();
            effect.Play(card,5,5);
            var labels = copy.GetComponentsInChildren<TMP_Text>(true);
            Need(labels.Any(t => t.name == "WinReward" && t.text == "+5") && labels.Any(t => t.name == "ExperienceReward" && t.text == "+5 EXP"), "Victory captions incorrect.");
            effect.Play(card,0,0);
            Need(labels.Any(t => t.name == "Experience" && t.text == ExperienceWallet.Balance + "/" + ExperienceWallet.Goal), "Victory XP label is not synchronized.");
            var track = copy.GetComponentsInChildren<RawImage>(true).First(i => i.name == "LiveExperienceBar");
            Need(Mathf.Approximately(track.material.GetFloat("_ExperienceFraction"),Mathf.Clamp01(ExperienceWallet.Balance/(float)ExperienceWallet.Goal)), "XP bar fill differs from the saved balance.");
            foreach (Transform item in copy.GetComponentsInChildren<Transform>(true)) item.gameObject.layer = 30;
            foreach (Canvas nested in copy.GetComponentsInChildren<Canvas>(true)) { nested.overrideSorting = false; nested.worldCamera = camera; }
            Canvas.ForceUpdateCanvases();
            target = RenderTexture.GetTemporary(width,height,24); camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            pixels = new Texture2D(width,height,TextureFormat.RGBA32,false); pixels.ReadPixels(new Rect(0,0,width,height),0,0); pixels.Apply();
            File.WriteAllBytes(Folder + "/Victory-LiveXP.png",pixels.EncodeToPNG()); camera.targetTexture = null;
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
}
