using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class SettingsController : MonoBehaviour
{
    [Header("Saved UI")]
    public GameObject settingsRoot;
    public Slider musicSlider, soundSlider;
    public Button menuButton;
    [Header("Settings action layout")]
    public Button replayButton;
    public Vector2 menuHomeMin = new Vector2(.2f, .138f), menuHomeMax = new Vector2(.8f, .246f);
    public Vector2 menuLevelMin = new Vector2(.197f, .079f), menuLevelMax = new Vector2(.797f, .187f);
    private bool? actionsFromMenu;
    public Image musicSwitch, soundSwitch;
    public RectTransform musicKnob, soundKnob;
    public TMP_Text musicLabel, soundLabel;
    [Header("Separate audio channels")]
    public AudioSource musicSource, soundSource;
    [Range(.05f, 3f)] public float musicFadeOutDuration = .8f;
    [Range(.05f, 3f)] public float musicFadeInDuration = 1.2f;
    private float musicFadeGain;
    private bool resultMusicPaused;
    private Coroutine musicFade;
    [Header("Menu scene (assign when ready)")]
    public string menuSceneName = "";
    private bool musicOn, soundOn, opened, loading;
    private float musicVolume, soundVolume, previousTimeScale = 1f;

    void Awake()
    {
        if (settingsRoot != null) settingsRoot.SetActive(false);
        musicOn = PlayerPrefs.GetInt("Puzzle.Audio.MusicOn", 1) != 0;
        soundOn = PlayerPrefs.GetInt("Puzzle.Audio.SoundOn", 1) != 0;
        musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("Puzzle.Audio.MusicVolume", musicSource != null ? musicSource.volume : .5f));
        soundVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("Puzzle.Audio.SoundVolume", soundSource != null ? soundSource.volume : .7f));
        ApplyAudio();
        RefreshControls();
    }

    void Start()
    {
        if (!resultMusicPaused) BeginMusicFade(1f, false);
    }

    public void ResumeMusic()
    {
        resultMusicPaused = false;
        if (musicSource != null && !musicSource.isPlaying) musicSource.Play();
        BeginMusicFade(1f, false);
    }

    public void PauseMusicForResult()
    {
        resultMusicPaused = true;
        BeginMusicFade(0f, true);
    }

    private void BeginMusicFade(float targetGain, bool pauseAtEnd)
    {
        if (musicSource == null) return;
        if (musicFade != null) StopCoroutine(musicFade);
        musicFade = StartCoroutine(FadeMusic(targetGain, pauseAtEnd));
    }

    private IEnumerator FadeMusic(float targetGain, bool pauseAtEnd)
    {
        float startGain = musicFadeGain;
        float elapsed = 0f;
        float duration = Mathf.Max(.05f, pauseAtEnd ? musicFadeOutDuration : musicFadeInDuration);
        while (elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            musicFadeGain = Mathf.Lerp(startGain, targetGain, Mathf.SmoothStep(0f, 1f, t));
            ApplyMusic();
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        musicFadeGain = targetGain;
        ApplyMusic();
        if (pauseAtEnd) musicSource.Pause();
        musicFade = null;
    }

    private void ApplyMusic()
    {
        if (musicSource == null) return;
        // Fade gain stays separate from the player's saved volume and mute setting.
        musicSource.volume = musicVolume * musicFadeGain;
        musicSource.mute = !musicOn;
    }

    public void OpenSettings()
    {
        if (opened || loading || settingsRoot == null) return;
        if (SwapBooster.Instance != null) SwapBooster.Instance.CancelBooster();
        if (UpgradeBooster.Instance != null) UpgradeBooster.Instance.CancelBooster();
        if (RotateBooster.Instance != null) RotateBooster.Instance.CancelBooster();
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        opened = true;
        RefreshControls();
        settingsRoot.SetActive(true);
        settingsRoot.transform.SetAsLastSibling();
    }

    public void CloseSettings()
    {
        if (loading) return;
        if (settingsRoot != null) settingsRoot.SetActive(false);
        if (opened) Time.timeScale = previousTimeScale;
        opened = false;
        PlayerPrefs.Save();
    }

    public void ToggleMusic()
    {
        musicOn = !musicOn;
        PlayerPrefs.SetInt("Puzzle.Audio.MusicOn", musicOn ? 1 : 0);
        ApplyAudio(); RefreshControls();
    }

    public void ToggleSound()
    {
        soundOn = !soundOn;
        PlayerPrefs.SetInt("Puzzle.Audio.SoundOn", soundOn ? 1 : 0);
        ApplyAudio(); RefreshControls();
    }

    public void SetMusicVolume(float value)
    {
        musicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat("Puzzle.Audio.MusicVolume", musicVolume);
        ApplyAudio(); RefreshControls();
    }

    public void SetSoundVolume(float value)
    {
        soundVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat("Puzzle.Audio.SoundVolume", soundVolume);
        ApplyAudio(); RefreshControls();
    }

    public void MusicMinus() { SetMusicVolume(musicVolume - .1f); }
    public void MusicPlus() { SetMusicVolume(musicVolume + .1f); }
    public void SoundMinus() { SetSoundVolume(soundVolume - .1f); }
    public void SoundPlus() { SetSoundVolume(soundVolume + .1f); }

    private void ApplyAudio()
    {
        ApplyMusic();
        if (soundSource != null) { soundSource.volume = soundVolume; soundSource.mute = !soundOn; }
    }

    private void RefreshControls()
    {
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(musicVolume);
        if (soundSlider != null) soundSlider.SetValueWithoutNotify(soundVolume);
        RefreshSwitch(musicSwitch, musicKnob, musicLabel, musicOn);
        RefreshSwitch(soundSwitch, soundKnob, soundLabel, soundOn);
        if (menuButton != null)
        {
            var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
            bool inSceneMenu = string.IsNullOrWhiteSpace(menuSceneName)
                && screens != null && screens.MenuController != null;
            bool separateMenuScene = !string.IsNullOrWhiteSpace(menuSceneName)
                && Application.CanStreamedLevelBeLoaded(menuSceneName);
            menuButton.interactable = !loading && (inSceneMenu || separateMenuScene);
        }
        var owner = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
        ConfigureActionLayout(owner != null && owner.MenuController != null && owner.MenuController.IsShowing);
    }

    public void ConfigureActionLayout(bool fromMenu)
    {
        if (replayButton != null)
        {
            replayButton.gameObject.SetActive(!fromMenu);
            replayButton.interactable = !loading;
        }
        if (menuButton != null && actionsFromMenu != fromMenu)
        {
            var rect = (RectTransform)menuButton.transform;
            rect.anchorMin = fromMenu ? menuHomeMin : menuLevelMin;
            rect.anchorMax = fromMenu ? menuHomeMax : menuLevelMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        actionsFromMenu = fromMenu;
    }

    private static void RefreshSwitch(Image image, RectTransform knob, TMP_Text label, bool enabled)
    {
        if (image != null) image.color = enabled ? new Color(.38f,.88f,.02f) : new Color(.62f,.29f,.13f);
        if (knob != null)
        {
            var geometry = knob.parent.GetComponent<SettingsControlGeometry>();
            if (geometry != null) geometry.SetSwitchState(enabled);
        }
        if (label != null)
        {
            label.text = enabled ? "ON" : "OFF";
            label.rectTransform.anchorMin = new Vector2(enabled ? .04f : .48f,.12f);
            label.rectTransform.anchorMax = new Vector2(enabled ? .52f : .96f,.88f);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        }
    }

    public void Replay()
    {
        var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
        if (screens != null && screens.UsesGameplayTemplate)
        { screens.RestartCurrentLevel(); return; }
        if (loading) return;
        loading = true;
        PlayerPrefs.Save();
        opened = false;
        Time.timeScale = 1f;
        Scene scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        if (scene.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadSceneAsync(scene.buildIndex, LoadSceneMode.Single);
    }

    public void BackToMenu()
    {
        if (loading || string.IsNullOrWhiteSpace(menuSceneName) || !Application.CanStreamedLevelBeLoaded(menuSceneName)) return;
        loading = true; opened = false;
        PlayerPrefs.Save();
        Time.timeScale = 1f;
        SceneManager.LoadSceneAsync(menuSceneName, LoadSceneMode.Single);
    }

    void OnApplicationPause(bool paused) { if (paused) PlayerPrefs.Save(); }
    void OnApplicationQuit() { PlayerPrefs.Save(); }
    void OnDestroy() { if (opened) Time.timeScale = previousTimeScale; }
}
