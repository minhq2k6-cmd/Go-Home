using System;
using System.Collections.Generic;
using UnityEngine;

public static class ShopRewardedBoosters
{
    public const int DailyLimit = 2;
    public static int Remaining(LevelProgressStore store, DateTime date)
    {
        var state = store.Load();
        return state.rewardedBoosterAdDay == ShopRewardedCoins.Day(date)
            ? Mathf.Max(0, DailyLimit - state.rewardedBoosterAdViews) : DailyLimit;
    }

    public static bool GrantCompleted(DateTime date, string token, out BoosterType awarded) =>
        GrantCompleted(ShopRewardedCoins.Store(), date, token,
            count => UnityEngine.Random.Range(0, count), BoosterInventory.Key, true, out awarded);

    // Injected keys and selection let editor checks exercise real persistence without changing player data.
    public static bool GrantCompleted(LevelProgressStore store, DateTime date, string token,
        Func<int, int> pickIndex, Func<BoosterType, string> stockKey, bool notify, out BoosterType awarded)
    {
        awarded = default;
        if (string.IsNullOrEmpty(token) || pickIndex == null || stockKey == null) return false;
        var state = store.Load();
        if (state.lastRewardedBoosterAdToken == token) return false;
        string day = ShopRewardedCoins.Day(date);
        int used = state.rewardedBoosterAdDay == day ? Mathf.Max(0, state.rewardedBoosterAdViews) : 0;
        if (used >= DailyLimit) return false;
        var eligible = new List<BoosterType>(4);
        for (int i = 0; i < 4; i++)
        {
            var type = (BoosterType)i;
            if (PlayerPrefs.GetInt(stockKey(type), 0) < int.MaxValue) eligible.Add(type);
        }
        if (eligible.Count == 0) return false;
        int index = pickIndex(eligible.Count);
        if (index < 0 || index >= eligible.Count) return false;
        awarded = eligible[index];
        int owned = Mathf.Max(0, PlayerPrefs.GetInt(stockKey(awarded), 0));
        PlayerPrefs.SetInt(stockKey(awarded), owned + 1);
        state.rewardedBoosterAdDay = day;
        state.rewardedBoosterAdViews = used + 1;
        state.lastRewardedBoosterAdToken = token;
        // Save flushes both stock and quota, matching the existing booster purchase path.
        store.Save(state);
        if (notify) BoosterInventory.NotifySaved(awarded);
        return true;
    }
}
