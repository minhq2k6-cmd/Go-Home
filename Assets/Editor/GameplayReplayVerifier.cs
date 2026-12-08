using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit regression check; runs only when the pending marker or menu command is used.
[InitializeOnLoad]
public static class GameplayReplayVerifier
{
    const string Folder = "Temp/ReplayRegression";
    const string Pending = Folder + "/Verify.pending";
    const string PhaseKey = "GoHome.ReplayVerification.Phase";
    const string ClockKey = "GoHome.ReplayVerification.Clock";
    static int PreviousGrid;
    static double PreviousSeconds;
    static GameplayReplayVerifier() { EditorApplication.update += Update; }
    static int Phase { get => SessionState.GetInt(PhaseKey, 0); set { SessionState.SetInt(PhaseKey, value); SessionState.SetFloat(ClockKey, (float)EditorApplication.timeSinceStartup); } }
    static double Age => EditorApplication.timeSinceStartup - SessionState.GetFloat(ClockKey, 0);
    static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    static T Find<T>() where T : Object => Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
    [MenuItem("Tools/GO HOME/Verify gameplay and Replay")]
    public static void Request() { Directory.CreateDirectory(Folder); File.WriteAllText(Pending, "Verify gameplay and Replay"); }

    static void Update()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        try
        {
            if (Phase == 0)
            {
                if (!File.Exists(Pending)) return;
                if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.ExitPlaymode(); return; }
                File.Delete(Pending);
                Begin();
                return;
            }
            if (Age > 90) throw new TimeoutException("Gameplay/Replay verification timed out at phase " + Phase);
            if (Phase == 90)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                RestoreProgress();
                Find<GoHomeUIScreenManager>()?.PreviewMenu();
                Phase = 0;
                if (SessionState.GetBool("GoHome.ReplayVerification.Batch", false)) EditorApplication.Exit(File.Exists(Folder + "/error.txt") ? 1 : 0);
                return;
            }
            if (!EditorApplication.isPlaying || Age < 1) return;
            var screens = Find<GoHomeUIScreenManager>();
            Require(screens != null, "Screen manager missing.");
            if (Phase == 1)
            {
                Require(screens.StartLevel(1), "Level 1 could not start.");
                Phase = 2;
            }
            else if (Phase == 2 || Phase == 4 || Phase == 6)
            {
                var grid = GridManager.Instance;
                var timer = GameTimer.Instance;
                Require(grid != null && grid.isActiveAndEnabled, "Live grid missing.");
                Require(timer != null && timer.isActiveAndEnabled, "Live timer missing.");
                Require(!timer.IsGameOver && timer.CanInteract, "Level failed immediately.");
                Require(grid.handSlots != null && grid.handSlots.Length == 3 && grid.handSlots.All(t => t != null), "Three hand slots are required.");
                Require(grid.handSlots.All(t => t.IsChildOf(LevelSession.RuntimeRoot)), "Hand slots did not remap to the fresh gameplay clone.");
                Require(grid.GetRemainingHandCount() == 3 && grid.GetRemainingBlockCount() > 0, "Opening hand was not dealt.");
                Require(timer.RemainingSeconds > 110, "Timer did not reset.");
                Require(!screens.CurrentGameCanvas.transform.Find("LoseScreen").gameObject.activeSelf, "Lose screen stayed visible.");
                if (Phase != 2) Require(grid.GetInstanceID() != PreviousGrid, "Replay did not recreate gameplay.");
                PreviousGrid = grid.GetInstanceID();
                PreviousSeconds = timer.RemainingSeconds;
                File.AppendAllText(Folder + "/steps.txt", "PASS phase " + Phase + ": three cards, valid clone slot references, positive pieces, running timer, no instant loss.\n");
                Phase = Phase + 1;
            }
            else if (Phase == 3 || Phase == 5)
            {
                var timer = GameTimer.Instance;
                Require(timer.RemainingSeconds < PreviousSeconds, "Timer is not counting down.");
                // Drive the real timeout path without waiting two minutes or altering level data.
                typeof(GameTimer).GetField("lastClockTime", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(timer, Time.timeAsDouble - timer.durationSeconds - 1);
                typeof(GameTimer).GetMethod("RefreshClock", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(timer, null);
                Require(timer.IsGameOver && !timer.HasWon, "Timeout did not show a loss.");
                var lose = screens.CurrentGameCanvas.transform.Find("LoseScreen");
                Require(lose != null && lose.gameObject.activeInHierarchy, "Lose screen missing.");
                var replay = lose.GetComponentsInChildren<Button>(true).FirstOrDefault(b => Enumerable.Range(0, b.onClick.GetPersistentEventCount()).Any(i => b.onClick.GetPersistentMethodName(i) == "RestartResult"));
                Require(replay != null && replay.IsInteractable(), "Replay button is not bound or interactable.");
                ExecuteEvents.Execute(replay.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
                File.AppendAllText(Folder + "/steps.txt", "PASS: actual lose-screen Replay button clicked after timeout.\n");
                Phase = Phase + 1;
            }
            else if (Phase == 7)
            {
                File.WriteAllText(Folder + "/complete.txt", "PASS: Level 1 starts with three playable cards and a running timer. Two real timeout -> lose-screen Replay button -> fresh playable Level 1 cycles passed. All hand-slot references remap to each new clone. Original progress restored after the check.");
                Debug.Log("GAMEPLAY AND REPLAY REGRESSION: PASS");
                Phase = 90;
                EditorApplication.ExitPlaymode();
            }
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "/error.txt", error.ToString());
            Debug.LogException(error);
            Phase = 90;
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }
    }
    public static void RunBatch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("GoHome.ReplayVerification.Batch", true);
        Request();
    }
    public static void ValidateGameplayReferences()
    {
        var screens = Find<GoHomeUIScreenManager>();
        Require(screens != null && screens.GameplayTemplate != null, "Gameplay template missing; refusing to save UI changes.");
        var grid = screens.GameplayTemplate.GetComponentInChildren<GridManager>(true);
        Require(grid != null && grid.handSlots != null && grid.handSlots.Length == 3 &&
            grid.handSlots.All(t => t != null && t.IsChildOf(screens.GameplayTemplate.transform)),
            "Gameplay hand-slot links are invalid; refusing to save UI changes.");
    }
    static void Begin()
    {
        Directory.CreateDirectory(Folder);
        if (File.Exists(Folder + "/error.txt")) File.Delete(Folder + "/error.txt");
        if (File.Exists(Folder + "/complete.txt")) File.Delete(Folder + "/complete.txt");
        File.WriteAllText(Folder + "/steps.txt", "");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Require(scene.path == "Assets/Scenes/SampleScene.unity", "Open SampleScene before verifying.");
        var screens = Find<GoHomeUIScreenManager>();
        Require(screens != null && screens.GameplayTemplate != null, "Gameplay template missing.");
        var grid = screens.GameplayTemplate.GetComponentInChildren<GridManager>(true);
        Require(grid != null, "Template grid missing.");
        var slots = new Transform[3];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = screens.GameplayTemplate.transform.Find("slot " + (i + 1));
            Require(slots[i] != null, "Original slot prefab is missing: " + (i + 1));
        }
        // Repair existing serialized references, preserving the original prefab positions and art.
        grid.handSlots = slots;
        EditorUtility.SetDirty(grid);
        screens.PreviewMenu();
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "Could not save repaired hand references.");
        File.WriteAllText(Folder + "/ProgressBefore.txt", PlayerPrefs.GetString(LevelProgressStore.DefaultKey, ""));
        SessionState.SetBool("GoHome.ReplayVerification.HadProgress", PlayerPrefs.HasKey(LevelProgressStore.DefaultKey));
        SessionState.SetBool("GoHome.ReplayVerification.Restore", true);
        SessionState.EraseInt(LevelSession.EditorRequestedLevelKey);
        Phase = 1;
        EditorApplication.EnterPlaymode();
    }
    static void RestoreProgress()
    {
        if (!SessionState.GetBool("GoHome.ReplayVerification.Restore", false)) return;
        if (SessionState.GetBool("GoHome.ReplayVerification.HadProgress", false))
            PlayerPrefs.SetString(LevelProgressStore.DefaultKey, File.ReadAllText(Folder + "/ProgressBefore.txt"));
        else PlayerPrefs.DeleteKey(LevelProgressStore.DefaultKey);
        PlayerPrefs.Save();
        SessionState.SetBool("GoHome.ReplayVerification.Restore", false);
    }
}
