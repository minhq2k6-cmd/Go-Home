using System;
using UnityEngine;

public enum BoosterType { Swap, Upgrade, Rotate, Freeze }

// Counts belong to the player, so restarting a level never refills boosters.
public static class BoosterInventory
{
    public static event Action<BoosterType, int> Changed;
    public static event Action<BoosterType> RefillRequested;
    internal static string Key(BoosterType type) => "Puzzle.Boosters.v1." + type;
    internal static void NotifySaved(BoosterType type) => Changed?.Invoke(type, GetCount(type));
    public static int GetCount(BoosterType type) => Math.Max(0, PlayerPrefs.GetInt(Key(type), 0));

    public static void SetCount(BoosterType type, int count)
    {
        count = Math.Max(0, count);
        if (GetCount(type) == count) return;
        PlayerPrefs.SetInt(Key(type), count);
        PlayerPrefs.Save();
        Changed?.Invoke(type, count);
    }

    public static void Add(BoosterType type, int amount)
    {
        if (amount <= 0) return;
        SetCount(type, (int)Math.Min(int.MaxValue, (long)GetCount(type) + amount));
    }

    public static bool TryConsume(BoosterType type)
    {
        int count = GetCount(type);
        if (count <= 0) return false;
        SetCount(type, count - 1);
        return true;
    }

    public static bool CanActivate(BoosterType type)
    {
        if (GetCount(type) > 0) return true;
        RefillRequested?.Invoke(type);
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents() { Changed = null; RefillRequested = null; }
}
