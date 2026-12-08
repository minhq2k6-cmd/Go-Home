using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

public static class WinRewardRulesTests
{
    static int checks;
    static void Need(bool value, string message) { checks++; if (!value) throw new InvalidOperationException(message); }
    public static int Run()
    {
        checks = 0;
        string prefix = "Puzzle.WinFiveTests." + Guid.NewGuid().ToString("N");
        string normal = prefix + ".Normal", legacy = prefix + ".Legacy", cap = prefix + ".Cap", sessionKey = prefix + ".Session";
        var fields = typeof(LevelSession).GetFields(BindingFlags.Static | BindingFlags.NonPublic).Where(f => !f.IsLiteral && !f.IsInitOnly).ToArray();
        var session = fields.ToDictionary(f => f, f => f.GetValue(null));
#if UNITY_EDITOR
        int requested = UnityEditor.SessionState.GetInt(LevelSession.EditorRequestedLevelKey, 0);
#endif
        try
        {
            var store = new LevelProgressStore(50, normal);
            store.Save(new PuzzleProgress { coins = 40, coinsInitialized = true, experience = 100, experienceInitialized = true });
            Need(store.Complete(1, true, "first") == 5 && store.LastExperienceReward == 5, "Win must grant five coins and five EXP.");
            var saved = store.Load();
            Need(saved.coins == 45 && saved.experience == 105 && saved.resumeLevel == 2 && saved.highestUnlockedLevel == 2, "Win balances or unlocks incorrect.");
            string once = PlayerPrefs.GetString(normal);
            Need(store.Complete(1, true, "first") == 0 && store.LastExperienceReward == 0 && PlayerPrefs.GetString(normal) == once, "Duplicate completion granted rewards.");
            Need(new LevelProgressStore(50, normal).Load().experience == 105, "Experience did not survive reloading the store.");
            Need(store.Complete(1, true, "replay") == 5 && store.LastExperienceReward == 5, "A new winning attempt must earn rewards on a replay.");
            Need(store.Load().experience == 110 && store.Load().coins == 50 && store.Load().completedLevels.Count == 1, "Replay changed completed level count or balances incorrectly.");
            string valid = PlayerPrefs.GetString(normal);
            Need(store.Complete(0, false, "invalid") == 0 && store.Complete(51, false, "invalid2") == 0 && PlayerPrefs.GetString(normal) == valid, "Invalid levels changed progress.");
            saved = store.Load(); saved.coins -= 10; saved.rewardedAdDay = "2030-01-01"; saved.rewardedAdViews = 1; store.Save(saved);
            Need(store.Load().coins == 40 && store.Load().experience == 110 && store.Load().rewardedAdViews == 1, "Other progress writes lost experience or ad counters.");
            PlayerPrefs.SetString(legacy, "{\"version\":1,\"highestUnlockedLevel\":3,\"resumeLevel\":3,\"completedLevels\":[1,2],\"coins\":8,\"coinsInitialized\":true}");
            var legacyStore = new LevelProgressStore(50, legacy);
            var old = legacyStore.Load();
            Need(old.coins == 8 && old.experience == 10 && old.experienceInitialized, "Legacy save migration must preserve coins and derive EXP from prior completed levels.");
            legacyStore.Save(old); legacyStore.Save(legacyStore.Load());
            Need(legacyStore.Load().coins == 8 && legacyStore.Load().experience == 10, "Experience migration ran more than once.");
            legacyStore.Complete(3, true, "new");
            Need(legacyStore.Load().coins == 13 && legacyStore.Load().experience == 15, "Migrated save did not receive the next reward correctly.");
            var capStore = new LevelProgressStore(50, cap);
            capStore.Save(new PuzzleProgress { coins = int.MaxValue - 1, coinsInitialized = true, experience = int.MaxValue - 2, experienceInitialized = true });
            Need(capStore.Complete(1, true, "cap") == 1 && capStore.LastExperienceReward == 2, "Reward overflow was not capped correctly.");
            Need(capStore.Load().coins == int.MaxValue && capStore.Load().experience == int.MaxValue, "Balances overflowed.");
            Need(capStore.Complete(2, true, "full") == 0 && capStore.LastExperienceReward == 0, "Full balances overflowed.");
            Need(LevelSession.PrepareLevel(1), "Test level 1 unavailable.");
            var sessionStore = new LevelProgressStore(50, sessionKey);
            sessionStore.Save(new PuzzleProgress { coinsInitialized = true, experienceInitialized = true });
            typeof(LevelSession).GetField("progress", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, sessionStore);
            LevelSession.CompleteCurrentLevel();
            Need(LevelSession.LastCompletionReward == 5 && LevelSession.LastCompletionExperienceReward == 5, "Victory presentation received incorrect rewards.");
            LevelSession.CompleteCurrentLevel();
            Need(sessionStore.Load().coins == 5 && sessionStore.Load().experience == 5 && LevelSession.LastCompletionReward == 5, "Repeated result callbacks granted rewards or erased the presented reward.");
            Need(LevelSession.PrepareLevel(1), "Replay preparation failed.");
            string prepared = PlayerPrefs.GetString(sessionKey);
            Need(LevelSession.LastCompletionReward == 0 && LevelSession.LastCompletionExperienceReward == 0 && PlayerPrefs.GetString(sessionKey) == prepared, "Starting a game granted rewards.");
            LevelSession.CompleteCurrentLevel();
            Need(sessionStore.Load().coins == 10 && sessionStore.Load().experience == 10, "New replay win did not receive rewards.");
            Need(LevelSession.TryAdvance(), "Advancing to unlocked level 2 failed.");
            LevelSession.CompleteCurrentLevel();
            Need(sessionStore.Load().coins == 15 && sessionStore.Load().experience == 15 && sessionStore.Load().completedLevels.Count == 2, "Advancing did not start a fresh reward attempt.");
            LevelSession.PrepareAuthoredLevel(); LevelSession.CompleteCurrentLevel();
            Need(sessionStore.Load().coins == 15 && sessionStore.Load().experience == 15, "Editor-only authored gameplay changed the saved wallet.");
            return checks;
        }
        finally
        {
            foreach (var entry in session) entry.Key.SetValue(null, entry.Value);
#if UNITY_EDITOR
            UnityEditor.SessionState.SetInt(LevelSession.EditorRequestedLevelKey, requested);
#endif
            foreach (string key in new[] { normal, legacy, cap, sessionKey }) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }
}
