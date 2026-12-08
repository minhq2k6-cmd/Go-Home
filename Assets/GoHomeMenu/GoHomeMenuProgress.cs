using System.Collections.Generic;
using UnityEngine;

// Completed levels are never offered again. Keep an unfinished level as the menu anchor.
public sealed class GoHomeMenuProgress
{
    public const string LastPlayedKey = "GoHome.Menu.LastPlayedLevel.v1";
    private readonly LevelLibrary library;
    private readonly LevelProgressStore progress;
    private readonly string lastPlayedKey;

    public GoHomeMenuProgress(LevelLibrary library, string progressKey = LevelProgressStore.DefaultKey,
        string lastPlayedKey = LastPlayedKey)
    {
        this.library = library;
        this.lastPlayedKey = lastPlayedKey;
        progress = new LevelProgressStore(Mathf.Max(1, library.Capacity), progressKey);
    }

    public PuzzleProgress Load()
    {
        PuzzleProgress state = progress.Load();
        var completed = new HashSet<int>(state.completedLevels);
        int next = 1;
        while (next <= library.Capacity && completed.Contains(next)) next++;
        // A level added after the former final level becomes available without clearing the save.
        if (next <= library.Capacity && library.GetLevel(next) != null)
            state.highestUnlockedLevel = Mathf.Max(state.highestUnlockedLevel, next);
        return state;
    }

    public int ResolveResumeLevel() => ResolveResumeLevel(Load());

    private int ResolveResumeLevel(PuzzleProgress state)
    {
        int last = PlayerPrefs.GetInt(lastPlayedKey, state.resumeLevel);
        if (CanResume(last, state)) return last;
        if (CanResume(state.resumeLevel, state)) return state.resumeLevel;
        for (int n = 1; n <= Mathf.Min(state.highestUnlockedLevel, library.Capacity); n++)
            if (CanResume(n, state)) return n;
        return 0; // No unfinished, available level: wait for new content instead of replaying.
    }

    public void RestoreResumeLevel()
    {
        PuzzleProgress state = Load();
        int resume = ResolveResumeLevel(state);
        if (resume > 0)
        {
            state.resumeLevel = resume;
            progress.Save(state);
        }
    }

    public bool RecordPlayedLevel(int number)
    {
        PuzzleProgress state = Load();
        if (!CanResume(number, state)) return false;
        PlayerPrefs.SetInt(lastPlayedKey, number);
        state.resumeLevel = number;
        progress.Save(state);
        return true;
    }

    private bool CanResume(int number, PuzzleProgress state) => number >= 1
        && number <= state.highestUnlockedLevel && library.GetLevel(number) != null
        && !state.completedLevels.Contains(number);

    public static List<int> BuildMapLevels(PuzzleProgress state, int current, int capacity)
    {
        var levels = new List<int>();
        if (current <= 0 || current > capacity) return levels;
        var completed = new HashSet<int>(state.completedLevels);
        for (int number = current; number <= capacity; number++)
            if (!completed.Contains(number)) levels.Add(number);
        return levels;
    }
}
