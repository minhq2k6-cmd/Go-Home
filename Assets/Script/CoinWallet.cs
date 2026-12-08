using System;
using UnityEngine;

// One persisted balance shared by Victory, Menu and Shop. Animation never grants money.
public static class CoinWallet
{
    public const int WinReward = 5;
    public const int FirstWinReward = WinReward;
    public static event Action<int> BalanceChanged;

    public static int Balance
    {
        get
        {
            var library = Resources.Load<LevelLibrary>("Levels/LevelLibrary");
            return new LevelProgressStore(library != null ? library.Capacity : int.MaxValue).Load().coins;
        }
    }

    internal static void NotifySaved(int balance) => BalanceChanged?.Invoke(balance);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { BalanceChanged = null; }
}
