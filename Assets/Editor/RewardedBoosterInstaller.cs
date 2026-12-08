using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class RewardedBoosterInstaller
{
    const string Folder = "Temp/RewardedBoosterWork";
    const string Pending = Folder + "/Apply.pending";
    static RewardedBoosterInstaller() { EditorApplication.update += Check; }
    static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Check()
    {
        if (!File.Exists(Pending) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(Pending);
        try { Apply(); }
        catch (Exception e) { File.WriteAllText(Folder + "/error.txt", e.ToString()); Debug.LogException(e); }
    }
    [MenuItem("Tools/GO HOME/Install rewarded random booster")]
    public static void Apply()
    {
        Directory.CreateDirectory(Folder);
        Directory.CreateDirectory("Temp/BoosterShopVerification");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Require(scene.path == "Assets/Scenes/SampleScene.unity", "Open SampleScene first.");
        GameplayReplayVerifier.ValidateGameplayReferences();
        if (scene.isDirty) Require(EditorSceneManager.SaveScene(scene, "CodeBackups/RewardedBooster-20261023/UnsavedScene.unity", true), "Could not back up unsaved changes.");
        var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>(FindObjectsInactive.Include);
        var grid = screens.GameplayTemplate.GetComponentInChildren<GridManager>(true);
        string gameplay = EditorJsonUtility.ToJson(grid);
        string progress = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
        var stocks = Enumerable.Range(0, 4).Select(i => BoosterInventory.GetCount((BoosterType)i)).ToArray();
        var layout = Object.FindFirstObjectByType<GoHomeShopScrollLayout>(FindObjectsInactive.Include);
        var shop = layout.GetComponent<GoHomeShopController>();
        var pages = layout.GetComponent<GoHomeBoosterShop>();
        layout.Initialize(shop);
        layout.EnsureRewardedBoosterCard();
        shop.OpenShop(); pages.ShowBoosters();
        Canvas.ForceUpdateCanvases(); layout.RefreshLayout();
        layout.boosterScroll.verticalNormalizedPosition = 1;
        var card = layout.boosterContent.GetChild(0).GetComponent<GoHomeRewardedBoosterAdCard>();
        Require(card != null && layout.boosterContent.childCount == 5, "Header plus four booster products are required.");
        var rect = (RectTransform)card.transform;
        var regular = (RectTransform)layout.boosterContent.GetChild(1);
        Require(Mathf.Abs(rect.rect.height - regular.rect.height) < .5f, "Ad card height differs from normal products.");
        Require(rect.rect.width > regular.rect.width * 1.9f, "Ad card must span both columns.");
        Require(layout.boosterContent.rect.height > layout.boosterScroll.viewport.rect.height && layout.boosterScroll.vertical, "Booster shop is not scrollable.");
        Require(card.GetComponent<RawImage>().texture != null && card.watchButton.transform.parent == card.transform, "Intact frame and independent button required.");
        Require(card.GetComponentsInChildren<Mask>(true).Length == 0 && !card.remainingLabel.enableAutoSizing, "Card must not cut frame or lock text size.");
        Require(card.remainingLabel.text == "Remaining: " + card.controller.RemainingBoosters, "Incorrect booster daily counter.");
        var identity = card.GetInstanceID();
        var text = card.remainingLabel;
        float size = text.fontSize;
        layout.EnsureRewardedBoosterCard();
        Require(card.GetInstanceID() == identity && card.remainingLabel == text && text.fontSize == size, "Rebinding overwrote Inspector edits.");
        Require(pages.buyButtons.Length == 4 && pages.buyButtons.All(b => b != null), "Existing purchase buttons changed.");
        VerifyRewards();
        if (card.controller.adProvider == null)
        {
            int remaining = card.controller.RemainingBoosters;
            card.controller.WatchBooster();
            Require(!card.controller.Busy && card.controller.RemainingBoosters == remaining, "Unavailable ad consumed a view.");
            pages.ShowFeedback("");
        }
        BoosterShopInstaller.Render(shop.shopRoot.transform, "RewardedBooster-Shop-354", 354, 787);
        BoosterShopInstaller.Render(shop.shopRoot.transform, "RewardedBooster-Shop", 841, 1870);
        layout.boosterScroll.verticalNormalizedPosition = 0;
        Canvas.ForceUpdateCanvases();
        BoosterShopInstaller.Render(shop.shopRoot.transform, "RewardedBooster-Shop-Scrolled", 354, 787);
        layout.boosterScroll.verticalNormalizedPosition = 1;
        card.watchButton.gameObject.SetActive(false);
        BoosterShopInstaller.Render(shop.shopRoot.transform, "RewardedBooster-FrameWithoutButton", 841, 1870);
        card.watchButton.gameObject.SetActive(true);
        Require(PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "") == progress &&
            Enumerable.Range(0, 4).All(i => BoosterInventory.GetCount((BoosterType)i) == stocks[i]), "Verification changed real player data.");
        Require(EditorJsonUtility.ToJson(grid) == gameplay, "Shop installation changed gameplay.");
        GameplayReplayVerifier.ValidateGameplayReferences();
        shop.CloseShop(); screens.PreviewMenu();
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "Could not save random booster offer.");
        AssetDatabase.SaveAssets();
        if (File.Exists(Folder + "/error.txt")) File.Delete(Folder + "/error.txt");
        File.WriteAllText(Folder + "/complete.txt",
            "PASS: Full-width independent random-booster ad card above four existing booster offers; same product-row height; vertical scrolling; manual Remaining font editing retained; intact frame under separate WATCH AD button. All four reward selections, +1 stock only, duplicate rejection, separate two-per-day quota, next-day reset, inventory overflow and invalid selection checked with isolated keys. Missing ad adapter consumes no view and gives no reward. Coin offer, gameplay references and actual player data unchanged. Ad SDK adapter is not assigned.");
        Debug.Log("REWARDED RANDOM BOOSTER: PASS");
    }
    static void VerifyRewards()
    {
        string prefix = "Puzzle.Tests.RandomBooster." + Guid.NewGuid().ToString("N");
        string progressKey = prefix + ".Progress";
        Func<BoosterType, string> key = t => prefix + "." + t;
        var date = new DateTime(2026, 1, 1, 12, 0, 0);
        var store = new LevelProgressStore(50, progressKey);
        Action reset = () =>
        {
            store.Save(new PuzzleProgress { coinsInitialized = true, coins = 100,
                rewardedAdDay = ShopRewardedCoins.Day(date), rewardedAdViews = 1, lastRewardedAdToken = "coin-token" });
            for (int i = 0; i < 4; i++) PlayerPrefs.SetInt(key((BoosterType)i), 3);
            PlayerPrefs.Save();
        };
        try
        {
            for (int selected = 0; selected < 4; selected++)
            {
                reset();
                int choice = selected;
                Require(ShopRewardedBoosters.Remaining(store, date) == 2, "Initial booster quota wrong.");
                Require(ShopRewardedBoosters.GrantCompleted(store, date, "first", count => { Require(count == 4, "Not all four booster types are eligible."); return choice; }, key, false, out var awarded), "Completed ad did not grant.");
                Require((int)awarded == selected, "Wrong selected booster.");
                for (int i = 0; i < 4; i++) Require(PlayerPrefs.GetInt(key((BoosterType)i)) == (i == selected ? 4 : 3), "Reward added an incorrect quantity/type.");
                Require(!ShopRewardedBoosters.GrantCompleted(store, date, "first", n => 0, key, false, out _), "Duplicate callback rewarded twice.");
                Require(ShopRewardedBoosters.Remaining(store, date) == 1, "First completion did not consume one view.");
                Require(store.Load().coins == 100 && ShopRewardedCoins.Remaining(store, date) == 1 && store.Load().lastRewardedAdToken == "coin-token", "Booster reward changed coin reward data.");
            }
            Require(ShopRewardedBoosters.GrantCompleted(store, date, "second", n => 0, key, false, out _), "Second daily reward failed.");
            Require(ShopRewardedBoosters.Remaining(store, date) == 0 &&
                !ShopRewardedBoosters.GrantCompleted(store, date, "third", n => 0, key, false, out _), "Daily limit failed.");
            Require(ShopRewardedBoosters.Remaining(store, date.AddDays(1)) == 2 &&
                ShopRewardedBoosters.GrantCompleted(store, date.AddDays(1), "next-day", n => 0, key, false, out _), "Next-day reset failed.");
            reset();
            Require(!ShopRewardedBoosters.GrantCompleted(store, date, "invalid", n => n, key, false, out _) &&
                ShopRewardedBoosters.Remaining(store, date) == 2, "Invalid selection consumed a view.");
            for (int i = 0; i < 4; i++) PlayerPrefs.SetInt(key((BoosterType)i), int.MaxValue);
            Require(!ShopRewardedBoosters.GrantCompleted(store, date, "full", n => 0, key, false, out _) &&
                ShopRewardedBoosters.Remaining(store, date) == 2, "Full inventory consumed a reward.");
        }
        finally
        {
            PlayerPrefs.DeleteKey(progressKey);
            for (int i = 0; i < 4; i++) PlayerPrefs.DeleteKey(key((BoosterType)i));
            PlayerPrefs.Save();
        }
    }
}
