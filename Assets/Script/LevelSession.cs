using UnityEngine;

public static class LevelSession
{
    public const string EditorLevelScenePath = "Assets/Scenes/SampleScene.unity";
    public const string EditorRequestedLevelKey = "Puzzle.Levels.PlayRequested";
    public const string EditorLayoutPreviewKey = "Puzzle.Levels.EditLayoutPreview";
    public static Transform RuntimeRoot { get; set; }
    public static void OwnRuntimeObject(GameObject item)
    { if (RuntimeRoot != null && item != null) item.transform.SetParent(RuntimeRoot, true); }
    public static void PrepareAuthoredLevel()
    {
        library = null; progress = null; active = null; initialized = true; savedMode = false; BeginAttempt();
    }
    private static LevelLibrary library;
    private static LevelProgressStore progress;
    private static LevelData active;
    private static bool initialized;
    private static bool savedMode;
    private static bool completionRecorded;
    private static string attemptToken;
    public static LevelData ActiveLevel => active;
    public static int LastCompletionReward { get; private set; }
    public static int LastCompletionExperienceReward { get; private set; }
    private static void BeginAttempt()
    {
        attemptToken = System.Guid.NewGuid().ToString("N");
        completionRecorded = false;
        LastCompletionReward = LastCompletionExperienceReward = 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    { library = null; progress = null; active = null; initialized = false; savedMode = false; RuntimeRoot = null; BeginAttempt(); }

    public static LevelData GetActiveLevel(string scenePath)
    {
        if (!initialized)
        {
            initialized = true;
            library = Resources.Load<LevelLibrary>("Levels/LevelLibrary");
            if (library == null) return null;
            progress = new LevelProgressStore(library.Capacity);
            int number;
#if UNITY_EDITOR
            // Ordinary editor Play retains the scene being authored. The level window can request a saved level.
            number = UnityEditor.SessionState.GetInt(EditorRequestedLevelKey, 0);
            UnityEditor.SessionState.EraseInt(EditorRequestedLevelKey);
            if (number == 0) return null;
#else
            number = progress.Load().resumeLevel;
#endif
            active = library.GetLevel(number);
            if (active == null) active = library.GetLevel(library.FirstAvailableLevel());
            savedMode = active != null;
            BeginAttempt();
        }
        return savedMode && active != null && (active.scenePath == scenePath || scenePath == EditorLevelScenePath
            ) ? active : null;
    }
    // Select existing level data before the menu creates a fresh gameplay instance.
    public static bool PrepareLevel(int number)
    {
        var catalog = library != null ? library : Resources.Load<LevelLibrary>("Levels/LevelLibrary");
        LevelData selected = catalog != null ? catalog.GetLevel(number) : null;
        if (selected == null) return false;
        library = catalog;
        if (progress == null) progress = new LevelProgressStore(library.Capacity);
        active = selected;
        initialized = savedMode = true;
        BeginAttempt();
#if UNITY_EDITOR
        UnityEditor.SessionState.EraseInt(EditorRequestedLevelKey);
#endif
        return true;
    }

    public static void CompleteCurrentLevel()
    {
        if (completionRecorded) return;
        LastCompletionReward = LastCompletionExperienceReward = 0;
        if (!savedMode || active == null || progress == null) return;
        if (string.IsNullOrEmpty(attemptToken)) BeginAttempt();
        LastCompletionReward = progress.Complete(active.levelNumber, library.GetLevel(active.levelNumber + 1) != null, attemptToken);
        LastCompletionExperienceReward = progress.LastExperienceReward;
        completionRecorded = true;
    }
    public static bool TryAdvance()
    {
        if (!savedMode || active == null) return false;
        LevelData next = library.GetLevel(active.levelNumber + 1);
        if (next == null) return false;
        PuzzleProgress state = progress.Load();
        if (next.levelNumber > state.highestUnlockedLevel) return false;
        active = next; state.resumeLevel = next.levelNumber; progress.Save(state); BeginAttempt(); return true;
    }
}
