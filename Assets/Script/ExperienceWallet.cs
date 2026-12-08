using System;
using UnityEngine;

// Persistent experience shares the same save transaction as each win's coins.
public static class ExperienceWallet
{
    public const int WinReward = 5;
    public const int Goal = 3000;
    public static event Action<int> BalanceChanged;
    public static int Balance
    {
        get
        {
            var library = Resources.Load<LevelLibrary>("Levels/LevelLibrary");
            return new LevelProgressStore(library != null ? library.Capacity : int.MaxValue).Load().experience;
        }
    }
    internal static void NotifySaved(int balance) => BalanceChanged?.Invoke(balance);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { BalanceChanged = null; }
}
