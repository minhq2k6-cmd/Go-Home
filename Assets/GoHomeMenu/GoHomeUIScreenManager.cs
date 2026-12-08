using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// One main scene owns both UI canvases. Only the level under WorldRoot is recreated.
[ExecuteAlways, DefaultExecutionOrder(-1000)]
public sealed class GoHomeUIScreenManager : MonoBehaviour
{
    public enum ScreenPreview { Menu, Level }
    [Header("Screens")]
    public GameObject MainMenuCanvas;
    public GameObject InGameUICanvas;
    public GameObject SharedUICanvas;
    public GoHomeMenuController MenuController;
    [Header("Level in this scene")]
    public Transform WorldRoot;
    public GameObject GameplayTemplate;
    [Header("Edit without Play")]
    public ScreenPreview previewScreen = ScreenPreview.Menu;
    private LevelLibrary library;
    private SettingsController settings;
    private GameObject liveLevel;
    private bool rebuilding;
    private bool editorPreviewInitialized;
    private ScreenPreview lastEditorPreview;
    public bool UsesGameplayTemplate => GameplayTemplate != null;
    public bool HasSpawnedLevel => liveLevel != null;
    public GameObject CurrentGameCanvas => InGameUICanvas;

    public void ResolveReferences()
    {
        if (MenuController != null && MainMenuCanvas != null) return;
        if (!gameObject.scene.IsValid() || !gameObject.scene.isLoaded) return;
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            var controller = root.GetComponentInChildren<GoHomeMenuController>(true);
            if (controller == null) continue;
            MenuController = controller;
            var canvas = controller.GetComponentInChildren<Canvas>(true);
            if (canvas != null) MainMenuCanvas = canvas.gameObject;
            break;
        }
    }
    private void Awake()
    {
        ResolveReferences();
        if (!Application.isPlaying) return;
        if (UsesGameplayTemplate) GameplayTemplate.SetActive(false);
        else if (InGameUICanvas != null) InGameUICanvas.SetActive(true);
    }
    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        if (UsesGameplayTemplate) GameplayTemplate.SetActive(false);
        else if (InGameUICanvas != null) InGameUICanvas.SetActive(true);
    }
    public void InitializeGameplay(LevelLibrary catalog, SettingsController sharedSettings)
    {
        library = catalog; settings = sharedSettings;
        GameplayTemplate.SetActive(false);
        BindTimer(null);
    }
    public bool StartLevel(int number)
    {
        if (rebuilding || !UsesGameplayTemplate || library == null || library.GetLevel(number) == null) return false;
        BeginLoad(); StartCoroutine(CreateLevel(number)); return true;
    }
    public void StartAuthoredLevel()
    {
        if (rebuilding || !UsesGameplayTemplate) return;
        BeginLoad(); StartCoroutine(CreateLevel(0));
    }
    private void BeginLoad()
    {
        rebuilding = true; MenuController.BeginGameplayLoad();
        if (settings != null) settings.CloseSettings();
        Time.timeScale = 0f;
    }
    private IEnumerator CreateLevel(int number)
    {
        ReleaseGameplay();
        // Let all old components unsubscribe and finish destruction before the next attempt.
        yield return null;
        try
        {
            if (number > 0)
            {
                if (!LevelSession.PrepareLevel(number)) throw new System.InvalidOperationException("Level data is unavailable.");
            }
            else LevelSession.PrepareAuthoredLevel();
            liveLevel = Instantiate(GameplayTemplate, WorldRoot, false);
            liveLevel.name = number > 0 ? "Level " + number : "Level Preview";
            LevelSession.RuntimeRoot = liveLevel.transform;
            GameTimer timer = liveLevel.GetComponentInChildren<GameTimer>(true);
            if (timer == null) throw new System.InvalidOperationException("Level layout has no timer.");
            HideResults();
            InGameUICanvas.SetActive(true);
            foreach (Button button in InGameUICanvas.GetComponentsInChildren<Button>(true)) button.interactable = true;
            Time.timeScale = 1f;
            liveLevel.SetActive(true);
            BindTimer(timer);
            if (settings != null) settings.ResumeMusic();
            MenuController.EnterGameplay(timer);
        }
        catch (System.Exception error)
        {
            ReleaseGameplay(); MenuController.GameplayLoadFailed(); Debug.LogException(error);
        }
        rebuilding = false;
    }
    public void ReleaseGameplay()
    {
        BindTimer(null); HideResults(); LevelSession.RuntimeRoot = null;
        if (liveLevel == null) return;
        liveLevel.SetActive(false); Destroy(liveLevel); liveLevel = null;
    }
    public void RestartCurrentLevel()
    {
        if (rebuilding) return;
        if (LevelSession.ActiveLevel == null && HasSpawnedLevel) { StartAuthoredLevel(); return; }
        int number = MenuController != null && MenuController.IsShowing
            ? new GoHomeMenuProgress(library).ResolveResumeLevel()
            : LevelSession.ActiveLevel != null ? LevelSession.ActiveLevel.levelNumber : 0;
        if (number > 0) StartLevel(number);
    }
    private void HideResults()
    {
        if (InGameUICanvas == null) return;
        foreach (Transform child in InGameUICanvas.transform)
            if (child.name == "WinScreen" || child.name == "LoseScreen") child.gameObject.SetActive(false);
    }
    private void BindTimer(GameTimer timer)
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var filter in root.GetComponentsInChildren<FreezeMusicFilter>(true)) filter.timer = timer;
            foreach (var tick in root.GetComponentsInChildren<CountdownTickAudio>(true))
            {
                tick.timer = timer;
                if (timer == null && tick.tickSource != null) tick.tickSource.Stop();
            }
        }
    }
    private GameResultScreen Result => liveLevel != null ? liveLevel.GetComponentInChildren<GameResultScreen>(true) : null;
    // Saved UI buttons route to the current level, keeping the canvases editable and persistent.
    public void RestartResult() { if (Result != null) Result.RestartLevel(); }
    public void NextResult() { if (Result != null) Result.NextLevel(); }
    public void CloseResult() { if (Result != null) Result.CloseResult(); }
    public void ActivateSwap() { if (HasSpawnedLevel && SwapBooster.Instance != null) SwapBooster.Instance.ActivateBooster(); }
    public void ActivateUpgrade() { if (HasSpawnedLevel && UpgradeBooster.Instance != null) UpgradeBooster.Instance.ActivateBooster(); }
    public void ActivateRotate() { if (HasSpawnedLevel && RotateBooster.Instance != null) RotateBooster.Instance.ActivateBooster(); }
    public void ActivateTime() { if (liveLevel != null) liveLevel.GetComponentInChildren<TimeBooster>(true)?.ActivateBooster(); }
    private void LateUpdate()
    {
        if (!gameObject.scene.IsValid() || !gameObject.scene.isLoaded) return;
        ResolveReferences();
        if (Application.isPlaying) ApplyScreen(MenuController != null && MenuController.IsShowing);
        else if (!editorPreviewInitialized || lastEditorPreview != previewScreen)
        {
            editorPreviewInitialized = true; lastEditorPreview = previewScreen;
            ApplyScreen(previewScreen == ScreenPreview.Menu);
        }
    }
    private void ApplyScreen(bool home)
    {
        if (MainMenuCanvas != null && MainMenuCanvas.activeSelf != home) MainMenuCanvas.SetActive(home);
        if (InGameUICanvas != null && InGameUICanvas.activeSelf == home) InGameUICanvas.SetActive(!home);
        if (!Application.isPlaying && UsesGameplayTemplate && GameplayTemplate.activeSelf == home) GameplayTemplate.SetActive(!home);
    }
    [ContextMenu("Preview Menu")]
    public void PreviewMenu() { if (!Application.isPlaying) { previewScreen = ScreenPreview.Menu; ResolveReferences(); ApplyScreen(true); } }
    [ContextMenu("Preview Level")]
    public void PreviewLevel() { if (!Application.isPlaying) { previewScreen = ScreenPreview.Level; ResolveReferences(); ApplyScreen(false); } }
    public void ShowHomeScreen()
    {
        if (!Application.isPlaying) { PreviewMenu(); return; }
        if (MenuController != null) MenuController.BackToMenu();
    }
    public void ShowGameScreen()
    {
        if (!Application.isPlaying) { PreviewLevel(); return; }
        if (MainMenuCanvas == null) return;
        var play = MainMenuCanvas.transform.Find("SafeArea/PlayButton");
        if (play != null) play.GetComponent<Button>().onClick.Invoke();
    }
}
