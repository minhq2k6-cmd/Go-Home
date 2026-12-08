using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PuzzleProgress
{
    public int version = 1;
    public int highestUnlockedLevel = 1;
    public int resumeLevel = 1;
    public List<int> completedLevels = new List<int>();
    public int coins;
    public bool coinsInitialized;
    public int experience;
    public bool experienceInitialized;
    public string lastCompletedAttempt;
    public string rewardedAdDay;
    public int rewardedAdViews;
    public string lastRewardedAdToken;
    public string rewardedBoosterAdDay;
    public int rewardedBoosterAdViews;
    public string lastRewardedBoosterAdToken;
    public void Normalize(int capacity)
    {
        capacity = Mathf.Max(1, capacity);
        highestUnlockedLevel = Mathf.Clamp(highestUnlockedLevel, 1, capacity);
        resumeLevel = Mathf.Clamp(resumeLevel, 1, highestUnlockedLevel);
        var unique = new HashSet<int>();
        var normalized = new List<int>();
        foreach (int n in completedLevels ?? new List<int>())
            if (n >= 1 && n <= capacity && unique.Add(n)) normalized.Add(n);
        normalized.Sort(); completedLevels = normalized; version = 1;
        if (!coinsInitialized)
        {
            coins = (int)Math.Min(int.MaxValue, (long)completedLevels.Count * CoinWallet.FirstWinReward);
            coinsInitialized = true;
        }
        coins = Math.Max(0, coins);
        if (!experienceInitialized)
        {
            experience = (int)Math.Min(int.MaxValue, (long)completedLevels.Count * ExperienceWallet.WinReward);
            experienceInitialized = true;
        }
        experience = Math.Max(0, experience);
    }
}

public sealed class LevelProgressStore
{
    public const string DefaultKey = "Puzzle.LevelProgress.v1";
    private readonly string key;
    private readonly int capacity;
    public LevelProgressStore(int capacity, string key = DefaultKey) { this.capacity = Mathf.Max(1, capacity); this.key = key; }
    public PuzzleProgress Load()
    {
        PuzzleProgress progress = null;
        try { if (PlayerPrefs.HasKey(key)) progress = JsonUtility.FromJson<PuzzleProgress>(PlayerPrefs.GetString(key)); }
        catch (Exception) { Debug.LogWarning("Level progress could not be read; starting from Level 1."); }
        if (progress == null || progress.version != 1) progress = new PuzzleProgress();
        progress.Normalize(capacity); return progress;
    }
    public void Save(PuzzleProgress progress)
    {
        if (progress == null) throw new ArgumentNullException(nameof(progress));
        progress.Normalize(capacity);
        PlayerPrefs.SetString(key, JsonUtility.ToJson(progress)); PlayerPrefs.Save();
        if (key == DefaultKey)
        {
            CoinWallet.NotifySaved(progress.coins);
            ExperienceWallet.NotifySaved(progress.experience);
        }
    }
    public int LastExperienceReward { get; private set; }
    public int Complete(int number, bool nextAvailable, string attemptToken = null)
    {
        LastExperienceReward = 0;
        if (number < 1 || number > capacity) return 0;
        PuzzleProgress progress = Load();
        if (string.IsNullOrEmpty(attemptToken)) attemptToken = Guid.NewGuid().ToString("N");
        if (progress.lastCompletedAttempt == attemptToken) return 0;
        if (!progress.completedLevels.Contains(number)) progress.completedLevels.Add(number);
        int reward = (int)Math.Min(CoinWallet.WinReward, (long)int.MaxValue - progress.coins);
        int experienceReward = (int)Math.Min(ExperienceWallet.WinReward, (long)int.MaxValue - progress.experience);
        progress.coins += reward;
        progress.experience += experienceReward;
        progress.lastCompletedAttempt = attemptToken;
        int unlocked = Mathf.Min(capacity, number + 1);
        progress.highestUnlockedLevel = Mathf.Max(progress.highestUnlockedLevel, unlocked);
        progress.resumeLevel = nextAvailable ? unlocked : number;
        Save(progress);
        LastExperienceReward = experienceReward;
        return reward;
    }
}
