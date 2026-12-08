using UnityEngine;

public enum BoosterPurchaseResult { Success, NotEnoughCoins, InventoryFull, InvalidBooster, Busy }

// One PlayerPrefs flush commits both the coin deduction and the added booster.
public static class BoosterPurchaseService
{
    private static readonly int[] Prices = { 10, 20, 10, 15 };
    private static bool purchasing;
    public static int Price(BoosterType type) => (int)type >= 0 && (int)type < Prices.Length ? Prices[(int)type] : 0;

    public static BoosterPurchaseResult Buy(BoosterType type)
    {
        var library = Resources.Load<LevelLibrary>("Levels/LevelLibrary");
        return Buy(type, new LevelProgressStore(library != null ? library.Capacity : int.MaxValue), BoosterInventory.Key(type), true);
    }

    // The editor verifies the real purchase path with isolated test preference keys.
    public static BoosterPurchaseResult Buy(BoosterType type, LevelProgressStore store, string stockKey, bool notify)
    {
        int price = Price(type);
        if (price <= 0) return BoosterPurchaseResult.InvalidBooster;
        if (purchasing) return BoosterPurchaseResult.Busy;
        var progress = store.Load();
        int owned = Mathf.Max(0, PlayerPrefs.GetInt(stockKey, 0));
        if (owned == int.MaxValue) return BoosterPurchaseResult.InventoryFull;
        if (progress.coins < price) return BoosterPurchaseResult.NotEnoughCoins;
        purchasing = true;
        try
        {
            progress.coins -= price;
            PlayerPrefs.SetInt(stockKey, owned + 1);
            store.Save(progress);
            if (notify) BoosterInventory.NotifySaved(type);
            return BoosterPurchaseResult.Success;
        }
        finally { purchasing = false; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { purchasing = false; }
}
