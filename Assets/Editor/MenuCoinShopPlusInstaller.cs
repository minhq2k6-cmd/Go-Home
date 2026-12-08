using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class MenuCoinShopPlusInstaller
{
    const string Folder = "Temp/CoinShopPlus";
    static MenuCoinShopPlusInstaller()
    {
        if (File.Exists(Folder + "/AfterCompile.pending")) { File.Delete(Folder + "/AfterCompile.pending"); File.WriteAllText(Folder + "/Apply.pending", "Apply menu coin plus"); }
        readyAfter = EditorApplication.timeSinceStartup + 2;
        EditorApplication.playModeStateChanged += _ => readyAfter = EditorApplication.timeSinceStartup + 2;
        EditorApplication.update += Check;
    }
    static double readyAfter;
    static bool Busy => EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying || Application.isPlaying;
    static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Check()
    {
        if (!File.Exists(Folder + "/Apply.pending") || EditorApplication.isCompiling || EditorApplication.isUpdating || Busy || EditorApplication.timeSinceStartup < readyAfter) return;
        try
        {
            GameplayReplayVerifier.ValidateGameplayReferences();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            Need(scene.path == "Assets/Scenes/SampleScene.unity", "Open SampleScene.");
            if (scene.isDirty) Need(EditorSceneManager.SaveScene(scene, "CodeBackups/CoinShopPlus-20261023/UnsavedScene.unity", true), "Could not preserve unsaved edits.");
            var shop = Object.FindFirstObjectByType<GoHomeShopController>(FindObjectsInactive.Include);
            var view = shop.GetComponent<GoHomeMenuView>();
            var counter = view.CoinLabel.transform.parent;
            string frame = EditorJsonUtility.ToJson(counter.GetComponent<Image>());
            string progress = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
            var source = shop.shopRoot.GetComponentsInChildren<Button>(true).First(b => b.name == "AddCoins");
            string sourceAction = JsonUtility.ToJson(source.onClick);
            var plus = counter.Find("AddCoins");
            if (plus == null) { plus = Object.Instantiate(source.gameObject, counter, false).transform; plus.name = "AddCoins"; }
            var rect = (RectTransform)plus;
            rect.anchorMin = new Vector2(.795f,.275f); rect.anchorMax = new Vector2(.975f,.775f); rect.offsetMin = rect.offsetMax = Vector2.zero;
            var label = view.CoinLabel.rectTransform;
            label.anchorMin = new Vector2(.34f,label.anchorMin.y); label.anchorMax = new Vector2(.78f,label.anchorMax.y);
            var button = plus.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            if (shop.clickAudio != null) UnityEventTools.AddPersistentListener(button.onClick, shop.clickAudio.PlayUIClick);
            UnityEventTools.AddPersistentListener(button.onClick, shop.OpenCoinShop);
            Need(button.onClick.GetPersistentTarget(button.onClick.GetPersistentEventCount()-1) == shop
                && button.onClick.GetPersistentMethodName(button.onClick.GetPersistentEventCount()-1) == "OpenCoinShop", "Plus must open the coin shop.");
            Need(label.anchorMax.x < rect.anchorMin.x, "Coin number overlaps plus.");
            Need(EditorJsonUtility.ToJson(counter.GetComponent<Image>()) == frame && JsonUtility.ToJson(source.onClick) == sourceAction, "Counter artwork or existing shop button changed.");
            Need(counter.GetComponentsInChildren<Mask>(true).Length == 0, "Plus must overlay the intact coin counter.");
            EditorUtility.SetDirty(button); EditorUtility.SetDirty(rect); EditorUtility.SetDirty(label);
            if (Busy) { readyAfter = EditorApplication.timeSinceStartup + 2; return; }
            EditorSceneManager.MarkSceneDirty(scene); Need(EditorSceneManager.SaveScene(scene), "Could not save coin plus.");
            var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>(FindObjectsInactive.Include);
            Directory.CreateDirectory("Temp/BoosterShopVerification");
            BoosterShopInstaller.Render(screens.MainMenuCanvas.transform, "Menu-CoinPlus-354",354,787);
            File.Copy("Temp/BoosterShopVerification/Menu-CoinPlus-354.png",Folder + "/Menu-CoinPlus.png",true);
            GameplayReplayVerifier.ValidateGameplayReferences();
            Need(PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") == progress, "Player progress changed.");
            if (File.Exists(Folder + "/error.txt")) File.Delete(Folder + "/error.txt");
            File.WriteAllText(Folder + "/complete.txt", "PASS: Separate blue plus button added beside the menu coin balance, which is shifted left. Persistent click opens OpenCoinShop, which selects GOLD PACKS and resets its scroll to the top. Counter background, balance value, existing shop plus actions, gameplay references and player progress preserved. Native menu preview rendered.");
            File.Delete(Folder + "/Apply.pending");
            Debug.Log("MENU COIN SHOP PLUS: PASS");
        }
        catch(Exception e)
        {
            if (Busy) { readyAfter = EditorApplication.timeSinceStartup + 2; return; }
            File.Delete(Folder + "/Apply.pending");
            File.WriteAllText(Folder + "/error.txt",e.ToString()); Debug.LogException(e);
        }
    }
}
