using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(GoHomeMenuView))]
public sealed class GoHomeMenuController : MonoBehaviour
{
    private GameTimer timer;
    private SettingsController settings;
    private LevelLibrary library;
    private GoHomeMenuProgress progress;
    private GoHomeMenuView view;
    private Button bridgedMenuButton;
    private GoHomeUIScreenManager screens;
    private bool showing, loading;
    private float gameplayTimeScale = 1f;

    public void Initialize(GameTimer timer, SettingsController settings, LevelLibrary library, bool show)
    {
        screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
        this.timer = timer;
        this.settings = settings;
        this.library = library;
        progress = new GoHomeMenuProgress(library);
        view = GetComponent<GoHomeMenuView>();
        if (view == null) throw new System.InvalidOperationException("Assign the existing menu view component.");
        view.Build(library, progress.Load(), progress.ResolveResumeLevel(), Play, OpenSettings, settings != null);
        view.SetVisible(false);
        if (settings != null && settings.menuButton != null && string.IsNullOrWhiteSpace(settings.menuSceneName))
        {
            bridgedMenuButton = settings.menuButton;
            bridgedMenuButton.onClick.AddListener(BackToMenu);
            bridgedMenuButton.interactable = true;
        }
        if (show) ShowMenu(false);
        else progress.RecordPlayedLevel(CurrentLevel);
    }

    public int CurrentLevel => timer != null ? Mathf.Max(1, timer.levelNumber) : 1;
    public bool IsShowing => showing;

    public void BackToMenu()
    {
        if (loading || view == null) return;
        if (settings != null) settings.CloseSettings();
        var shop = GetComponent<GoHomeShopController>();
        if (shop != null) shop.CloseShop();
        // Closing settings while already home must preserve the chosen resume level.
        if (showing) { ShowMenu(false); return; }
        if (SwapBooster.Instance != null) SwapBooster.Instance.CancelBooster();
        if (UpgradeBooster.Instance != null) UpgradeBooster.Instance.CancelBooster();
        if (RotateBooster.Instance != null) RotateBooster.Instance.CancelBooster();
        ShowMenu(true);
        if (screens != null && screens.UsesGameplayTemplate)
        { screens.ReleaseGameplay(); this.timer = null; }
    }

    private void ShowMenu(bool record)
    {
        if (record) progress.RecordPlayedLevel(CurrentLevel);
        if (!showing && Time.timeScale > 0f) gameplayTimeScale = Time.timeScale;
        showing = true;
        Time.timeScale = 0f;
        view.Refresh(progress.Load(), progress.ResolveResumeLevel());
        view.SetVisible(true);
        view.FocusCurrentLevel();
    }

    private void Play()
    {
        if (loading || !showing) return;
        int target = progress.ResolveResumeLevel();
        view.Refresh(progress.Load(), target);
        if (target == 0) return;
        if (screens != null && screens.UsesGameplayTemplate)
        {
            loading = true;
            if (!screens.StartLevel(target)) GameplayLoadFailed();
            return;
        }

        GameplayLoadFailed();
    }

    public void BeginGameplayLoad() { loading = true; }

    public void EnterGameplay(GameTimer newTimer)
    {
        timer = newTimer;
        loading = false;
        showing = false;
        progress.RecordPlayedLevel(CurrentLevel);
        view.SetVisible(false);
        Time.timeScale = 1f;
    }

    public void GameplayLoadFailed()
    {
        loading = false;
        ShowMenu(false);
        view.SetPlayMessage("LEVEL NOT AVAILABLE");
    }

    private void OpenSettings()
    {
        if (settings == null || loading) return;

        var shop = GetComponent<GoHomeShopController>();
        if (shop != null && shop.clickAudio != null)
            shop.clickAudio.PlayUIClick();

        settings.OpenSettings();
        RefreshNavigationSelection();
    }

    private void RefreshNavigationSelection()
    {
        if (view != null)
            view.SetSettingsSelected(settings != null && settings.settingsRoot != null
                && settings.settingsRoot.activeInHierarchy);
    }

    private void LateUpdate()
    {
        if (bridgedMenuButton != null && !loading) bridgedMenuButton.interactable = true;
#if ENABLE_INPUT_SYSTEM
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !loading)
        {
            var shop = GetComponent<GoHomeShopController>();
            if (shop != null && shop.IsShowing) shop.Back();
            else if (settings != null && settings.settingsRoot != null && settings.settingsRoot.activeSelf)
                settings.CloseSettings();
            else if (!showing) BackToMenu();
            else view.FocusCurrentLevel();
        }
#endif
        // Closing Settings via X, Escape or the menu action restores the map tab.
        RefreshNavigationSelection();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && progress != null && !showing) progress.RecordPlayedLevel(CurrentLevel);
    }

    private void OnApplicationQuit()
    {
        if (progress != null && !showing) progress.RecordPlayedLevel(CurrentLevel);
    }

    private void OnDestroy()
    {
        if (bridgedMenuButton != null) bridgedMenuButton.onClick.RemoveListener(BackToMenu);
        if (showing) Time.timeScale = Mathf.Max(.01f, gameplayTimeScale);
    }
}

