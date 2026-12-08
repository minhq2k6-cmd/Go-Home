using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class CoinAdSizingVerifier
{
    const string Folder = "Temp/CoinAdSizing";
    static CoinAdSizingVerifier() { if (File.Exists(Folder + "/AfterCompile.pending")) { File.Delete(Folder + "/AfterCompile.pending"); File.WriteAllText(Folder + "/Verify.pending", "Import final frame"); } EditorApplication.update += Check; }
    static void Check()
    {
        if (!File.Exists(Folder + "/Verify.pending") || EditorApplication.isUpdating || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(Folder + "/Verify.pending");
        try
        {
            AssetDatabase.ImportAsset("Assets/Resources/ShopArt/RewardedAd/CompleteFrame.png", ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            GameplayReplayVerifier.ValidateGameplayReferences();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/SampleScene.unity") throw new InvalidOperationException("Open SampleScene.");
            var coin = Object.FindFirstObjectByType<GoHomeRewardedAdCard>(FindObjectsInactive.Include);
            var booster = Object.FindFirstObjectByType<GoHomeRewardedBoosterAdCard>(FindObjectsInactive.Include);
            if (coin == null || booster == null) throw new InvalidOperationException("Ad cards missing.");
            string remaining = EditorJsonUtility.ToJson(coin.remainingLabel);
            string boosterBefore = EditorJsonUtility.ToJson(booster.watchButton.GetComponent<Image>());
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/ShopArt/RewardedAd/WatchAdButton.png");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/ShopArt/RewardedAd/CompleteFrame.mat");
            if (sprite == null || material == null || ShaderUtil.ShaderHasError(material.shader)) throw new InvalidOperationException("Coin art or shader missing.");
            var image = coin.watchButton.GetComponent<Image>();
            var frame = coin.GetComponent<Image>();
            var buttonRect = (RectTransform)coin.watchButton.transform;
            Vector2 min = new Vector2(.4775f, .2275f), max = new Vector2(.9425f, .5175f);
            if (image.sprite != sprite || frame.material != material || buttonRect.anchorMin != min || buttonRect.anchorMax != max)
            {
                if (scene.isDirty) EditorSceneManager.SaveScene(scene, "CodeBackups/CoinAdSizing-20261023/UnsavedScene.unity", true);
                image.sprite = sprite; frame.material = material;
                buttonRect.anchorMin = min; buttonRect.anchorMax = max;
                buttonRect.offsetMin = buttonRect.offsetMax = Vector2.zero;
                EditorUtility.SetDirty(buttonRect);
                EditorUtility.SetDirty(image); EditorUtility.SetDirty(frame);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed.");
            }
            Canvas.ForceUpdateCanvases();
            var boosterRect = (RectTransform)booster.watchButton.transform;
            if (Mathf.Abs(buttonRect.rect.width - boosterRect.rect.width) > .1f || Mathf.Abs(buttonRect.rect.height - boosterRect.rect.height) > .1f || image.sprite != booster.watchButton.GetComponent<Image>().sprite) throw new InvalidOperationException("Coin and booster WATCH AD must match artwork and dimensions.");
            Directory.CreateDirectory("Temp/RewardedAdWork/Verification");
            typeof(RewardedAdInstaller).GetMethod("RenderCard", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { (RectTransform)coin.transform, "CoinAd-LargerRewardAndWatch" });
            File.Copy("Temp/RewardedAdWork/Verification/CoinAd-LargerRewardAndWatch.png", Folder + "/CoinAd-Preview.png", true);
            typeof(RewardedAdInstaller).GetMethod("RenderCard", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { (RectTransform)booster.transform, "BoosterAd-WatchComparison" });
            File.Copy("Temp/RewardedAdWork/Verification/BoosterAd-WatchComparison.png", Folder + "/BoosterAd-Preview.png", true);
            if (remaining != EditorJsonUtility.ToJson(coin.remainingLabel) || boosterBefore != EditorJsonUtility.ToJson(booster.watchButton.GetComponent<Image>()))
                throw new InvalidOperationException("Remaining or booster changed.");
            AssetDatabase.ImportAsset("Assets/Resources/ShopArt/RewardedAd/CompleteFrame.png", ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            GameplayReplayVerifier.ValidateGameplayReferences();
            File.WriteAllText(Folder + "/complete.txt", "PASS: Coin WATCH AD reduced to the identical sprite and rendered button dimensions as booster; native previews of both cards rendered. Existing +5 reward art, Remaining, booster button and gameplay references unchanged.");
            Debug.Log("COIN AD SIZING: PASS");
        }
        catch (Exception e) { File.WriteAllText(Folder + "/error.txt", e.ToString()); Debug.LogException(e); }
    }
}
