using UnityEngine;
using UnityEngine.SceneManagement;

// Reuses the editable scene menu; creates a fallback only for older gameplay scenes.
public static class GoHomeMenuBootstrap
{
    private static bool firstGameplayScene;
    private static bool authoringRequest;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        firstGameplayScene = true;
        authoringRequest = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Begin()
    {
        var library = Resources.Load<LevelLibrary>("Levels/LevelLibrary");
        if (library == null || library.FirstAvailableLevel() == 0) return;
        var progress = new GoHomeMenuProgress(library);
#if UNITY_EDITOR
        // Explicit level-authoring Play requests continue to open their requested level.
        authoringRequest = UnityEditor.SessionState.GetInt(LevelSession.EditorRequestedLevelKey, 0) > 0;
        if (UnityEditor.SessionState.GetBool(LevelSession.EditorLayoutPreviewKey, false)) authoringRequest = true;
        if (!authoringRequest)
        {
            progress.RestoreResumeLevel();
            UnityEditor.SessionState.SetInt(LevelSession.EditorRequestedLevelKey, progress.ResolveResumeLevel());
        }
#else
        progress.RestoreResumeLevel();
#endif
        if (!authoringRequest) Time.timeScale = 0f;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        GoHomeUIScreenManager screens = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            screens = root.GetComponentInChildren<GoHomeUIScreenManager>(true);
            if (screens != null) break;
        }
        if (screens != null && screens.UsesGameplayTemplate)
        {
            var savedLibrary = Resources.Load<LevelLibrary>("Levels/LevelLibrary");
            var sharedSettings = Object.FindFirstObjectByType<SettingsController>();
            screens.ResolveReferences();
            screens.InitializeGameplay(savedLibrary, sharedSettings);
            screens.MenuController.Initialize(null, sharedSettings, savedLibrary, true);
#if UNITY_EDITOR
            if (authoringRequest && firstGameplayScene)
            {
                int requested = UnityEditor.SessionState.GetInt(LevelSession.EditorRequestedLevelKey, 0);
                if (requested > 0) screens.StartLevel(requested);
                else screens.StartAuthoredLevel();
            }
#endif
            firstGameplayScene = false;
            return;
        }
        Debug.LogError("GO HOME: assign the existing UIManager and LevelLayout in the main scene.");
    }
}
