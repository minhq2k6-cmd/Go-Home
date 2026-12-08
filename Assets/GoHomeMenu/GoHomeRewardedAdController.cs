using System;
using System.Globalization;
using UnityEngine;

// Implement this on the project's ad SDK adapter. Completion must run on Unity's main thread.
public interface IShopRewardedAdProvider
{
    bool IsReady { get; }
    void ShowRewarded(Action<bool> completed);
}

public static class ShopRewardedCoins
{
    public const int DailyLimit = 2;
    public const int Reward = 5;
    public static string Day(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static LevelProgressStore Store()
    {
        var library = Resources.Load<LevelLibrary>("Levels/LevelLibrary");
        return new LevelProgressStore(library != null ? library.Capacity : int.MaxValue);
    }
    public static int Remaining(LevelProgressStore store, DateTime date)
    {
        var progress = store.Load();
        return progress.rewardedAdDay == Day(date) ? Mathf.Max(0, DailyLimit - progress.rewardedAdViews) : DailyLimit;
    }
    public static bool GrantCompleted(LevelProgressStore store, DateTime date, string requestToken)
    {
        if (string.IsNullOrEmpty(requestToken)) return false;
        var progress = store.Load();
        if (progress.lastRewardedAdToken == requestToken) return false;
        string day = Day(date);
        int used = progress.rewardedAdDay == day ? Mathf.Max(0, progress.rewardedAdViews) : 0;
        if (used >= DailyLimit || progress.coins > int.MaxValue - Reward) return false;
        progress.coins += Reward;
        progress.rewardedAdDay = day;
        progress.rewardedAdViews = used + 1;
        progress.lastRewardedAdToken = requestToken;
        // One saved progress record commits both the reward and the consumed daily view.
        store.Save(progress);
        return true;
    }
}

[DisallowMultipleComponent]
public sealed class GoHomeRewardedAdController : MonoBehaviour
{
    [Tooltip("An ad SDK adapter implementing IShopRewardedAdProvider.")]
    public MonoBehaviour adProvider;
    public event Action Changed;
    public bool Busy { get; private set; }
    public int Remaining => ShopRewardedCoins.Remaining(ShopRewardedCoins.Store(), DateTime.Now);
    public int RemainingBoosters => ShopRewardedBoosters.Remaining(ShopRewardedCoins.Store(), DateTime.Now);
    public string Status { get; private set; }
    private string lastDay;
    private float statusUntil;

    public void Watch() { WatchReward(false); }
    public void WatchBooster() { WatchReward(true); }
    private void WatchReward(bool booster)
    {
        if (Busy || (booster ? RemainingBoosters : Remaining) <= 0) return;
        var provider = adProvider as IShopRewardedAdProvider;
        if (provider == null || !provider.IsReady)
        {
            Status = "AD NOT READY";
            if (booster) GetComponent<GoHomeBoosterShop>()?.ShowFeedback(Status);
            statusUntil = Time.unscaledTime + 2;
            Changed?.Invoke();
            return;
        }
        Busy = true; Status = "";
        Changed?.Invoke();
        string token = Guid.NewGuid().ToString("N");
        bool settled = false;
        Action<bool> finish = completed =>
        {
            if (settled) return;
            settled = true;
            if (completed)
            {
                if (booster)
                {
                    bool granted = ShopRewardedBoosters.GrantCompleted(DateTime.Now, token, out var awarded);
                    if (this != null) GetComponent<GoHomeBoosterShop>()?.ShowFeedback(granted
                        ? "+1 " + awarded.ToString().ToUpperInvariant() : "REWARD UNAVAILABLE");
                }
                else ShopRewardedCoins.GrantCompleted(ShopRewardedCoins.Store(), DateTime.Now, token);
            }
            if (this != null) { Busy = false; Changed?.Invoke(); }
        };
        try { provider.ShowRewarded(finish); }
        catch (Exception error) { finish(false); Debug.LogException(error); }
    }

    private void Update()
    {
        string day = ShopRewardedCoins.Day(DateTime.Now);
        if (lastDay != day) { lastDay = day; Changed?.Invoke(); }
        if (!string.IsNullOrEmpty(Status) && Time.unscaledTime >= statusUntil)
        { Status = ""; Changed?.Invoke(); }
    }
}
