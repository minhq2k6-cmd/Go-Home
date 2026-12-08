using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class SettingsActionsPlayVerifier
{
    const string Folder = "Temp/MenuButtonRevision";
    const string Key = "GoHome.SettingsActions.CheckPhase";
    static int OldGrid;
    static SettingsActionsPlayVerifier()
    {
        const string retry = Folder + "/RetryPlayAfterCompile.pending";
        if (File.Exists(retry)) { File.Delete(retry); File.WriteAllText(Folder + "/PlayCheck.pending", "Verify normal menu startup"); }
        EditorApplication.update += Update;
    }
    static int Phase { get => SessionState.GetInt(Key, 0); set { SessionState.SetInt(Key, value); SessionState.SetFloat(Key + ".Clock", (float)EditorApplication.timeSinceStartup); } }
    static double Age => EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + ".Clock", 0);
    static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Click(Button button)
    {
        Require(button != null && button.IsActive() && button.IsInteractable(), "Action button not usable.");
        ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
    }
    static void Update()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        try
        {
            if (Phase == 0)
            {
                if (!File.Exists(Folder + "/PlayCheck.pending") || EditorApplication.isPlayingOrWillChangePlaymode) return;
                File.Delete(Folder + "/PlayCheck.pending");
                if (File.Exists(Folder + "/play-error.txt")) File.Delete(Folder + "/play-error.txt");
                if (File.Exists(Folder + "/play-complete.txt")) File.Delete(Folder + "/play-complete.txt");
                SessionState.SetBool(Key + ".HadProgress", PlayerPrefs.HasKey(LevelProgressStore.DefaultKey));
                SessionState.SetBool(Key + ".Restore", true);
                File.WriteAllText(Folder + "/ProgressBefore.txt", PlayerPrefs.GetString(LevelProgressStore.DefaultKey, ""));
                SessionState.SetBool(Key + ".HadLastPlayed", PlayerPrefs.HasKey(GoHomeMenuProgress.LastPlayedKey));
                SessionState.SetInt(Key + ".LastPlayed", PlayerPrefs.GetInt(GoHomeMenuProgress.LastPlayedKey, 1));
                SessionState.SetInt(Key + ".EditorRequested", SessionState.GetInt(LevelSession.EditorRequestedLevelKey, 0));
                SessionState.SetBool(Key + ".EditorPreview", SessionState.GetBool(LevelSession.EditorLayoutPreviewKey, false));
                SessionState.EraseInt(LevelSession.EditorRequestedLevelKey);
                SessionState.SetBool(LevelSession.EditorLayoutPreviewKey, false);
                var store = ShopRewardedCoins.Store();
                var progress = store.Load();
                var library = Resources.Load<LevelLibrary>("Levels/LevelLibrary");
                int target = library.GetLevel(2) != null ? 2 : library.FirstAvailableLevel();
                progress.highestUnlockedLevel = Mathf.Max(progress.highestUnlockedLevel, target);
                progress.resumeLevel = target;
                progress.completedLevels.Clear();
                PlayerPrefs.SetInt(GoHomeMenuProgress.LastPlayedKey, target);
                store.Save(progress);
                SessionState.SetInt(Key + ".Resume", target);
                Phase = 1;
                EditorApplication.EnterPlaymode();
                return;
            }
            if (Age > 90) throw new TimeoutException("Settings checks timed out at phase " + Phase);
            if (Phase == 90)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (SessionState.GetBool(Key + ".Restore", false))
                {
                    if (SessionState.GetBool(Key + ".HadProgress", false)) PlayerPrefs.SetString(LevelProgressStore.DefaultKey, File.ReadAllText(Folder + "/ProgressBefore.txt"));
                    else PlayerPrefs.DeleteKey(LevelProgressStore.DefaultKey);
                    if (SessionState.GetBool(Key + ".HadLastPlayed", false)) PlayerPrefs.SetInt(GoHomeMenuProgress.LastPlayedKey, SessionState.GetInt(Key + ".LastPlayed", 1));
                    else PlayerPrefs.DeleteKey(GoHomeMenuProgress.LastPlayedKey);
                    int requested = SessionState.GetInt(Key + ".EditorRequested", 0);
                    if (requested > 0) SessionState.SetInt(LevelSession.EditorRequestedLevelKey, requested);
                    else SessionState.EraseInt(LevelSession.EditorRequestedLevelKey);
                    SessionState.SetBool(LevelSession.EditorLayoutPreviewKey, SessionState.GetBool(Key + ".EditorPreview", false));
                    PlayerPrefs.Save(); SessionState.SetBool(Key + ".Restore", false);
                }
                if (!File.Exists(Folder + "/play-error.txt"))
                    File.WriteAllText(Folder + "/play-complete.txt", "PASS: Menu settings hide Replay, center Back to Menu and return without resetting the resume level. Gameplay settings show Replay, its actual button recreates a playable level, and Back to Menu returns home. Reopening menu settings restores its one-button layout. Original player progress restored.");
                Phase = 0;
                return;
            }
            if (!EditorApplication.isPlaying || Age < 1) return;
            var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
            var settings = Object.FindFirstObjectByType<SettingsController>();
            Require(screens != null && settings != null, "Screens/settings missing.");
            if (Phase == 1)
            {
                Require(screens.MenuController.IsShowing, "Main menu not showing.");
                settings.OpenSettings();
                CheckHome(settings);
                Click(settings.menuButton);
                Require(!settings.settingsRoot.activeSelf && screens.MenuController.IsShowing, "Back to Menu did not close settings.");
                Require(ShopRewardedCoins.Store().Load().resumeLevel == SessionState.GetInt(Key + ".Resume", 0), "Menu Back to Menu reset resume level.");
                Require(screens.StartLevel(1), "Level 1 could not start.");
                Phase = 2;
            }
            else if (Phase == 2)
            {
                Require(GridManager.Instance != null && GridManager.Instance.GetRemainingHandCount() == 3 && !GameTimer.Instance.IsGameOver, "Level failed to start.");
                OldGrid = GridManager.Instance.GetInstanceID();
                settings.OpenSettings();
                Require(settings.replayButton.gameObject.activeInHierarchy, "Replay missing in gameplay settings.");
                Require(Vector2.Distance(((RectTransform)settings.menuButton.transform).anchorMin, settings.menuLevelMin) < .001f, "Gameplay action positions are wrong.");
                Click(settings.replayButton);
                Phase = 3;
            }
            else if (Phase == 3)
            {
                Require(GridManager.Instance != null && GridManager.Instance.GetInstanceID() != OldGrid && GridManager.Instance.GetRemainingHandCount() == 3, "Settings Replay did not create a fresh hand.");
                Require(!settings.settingsRoot.activeSelf && GameTimer.Instance.CanInteract && !GameTimer.Instance.IsGameOver, "Settings Replay did not resume gameplay.");
                settings.OpenSettings();
                Click(settings.menuButton);
                Phase = 4;
            }
            else if (Phase == 4)
            {
                Require(screens.MenuController.IsShowing && !screens.HasSpawnedLevel && Time.timeScale == 0, "Gameplay Back to Menu did not return home.");
                settings.OpenSettings(); CheckHome(settings); Click(settings.menuButton);
                Debug.Log("SETTINGS ACTION PLAY CHECKS: PASS");
                Phase = 90; EditorApplication.ExitPlaymode();
            }
        }
        catch (Exception e)
        {
            File.WriteAllText(Folder + "/play-error.txt", e.ToString()); Debug.LogException(e);
            Phase = 90;
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }
    }
    static void CheckHome(SettingsController settings)
    {
        Require(settings.settingsRoot.activeInHierarchy && !settings.replayButton.gameObject.activeSelf, "Menu settings show Replay.");
        Require(Vector2.Distance(((RectTransform)settings.menuButton.transform).anchorMin, settings.menuHomeMin) < .001f, "Menu button is not centered.");
    }
}
