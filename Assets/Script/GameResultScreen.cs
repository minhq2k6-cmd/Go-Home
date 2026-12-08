using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using TMPro;

public class GameResultScreen : MonoBehaviour
{
    public GameTimer gameTimer;
    [Header("Next level scene")]
    public bool replayUntilLevelsReady = true;
    public string nextSceneName = "";
    public int nextSceneBuildIndex = -1;
    [Header("Scene UI references")]
    [SerializeField] private GameObject winScreen;
    [SerializeField] private GameObject loseScreen;
    [SerializeField] private Button winReplay;
    [SerializeField] private Button loseReplay;
    [SerializeField] private TMP_Text nextLevelMessage;
    [Header("Result sound")]
    public AudioSource resultSoundSource;
    public AudioSource musicSource;
    public SettingsController audioSettings;
    public AudioClip loseSound;
    public AudioClip winSound;
    private bool hasShownResult;
    private bool restarting;

    void Awake()
    {
        if (gameTimer == null) gameTimer = GetComponent<GameTimer>();
        if (winScreen != null) winScreen.SetActive(false);
        if (loseScreen != null) loseScreen.SetActive(false);
    }

    void Start()
    {
        if (winScreen == null || loseScreen == null)
            Debug.LogError("GameResultScreen: assign the saved WinScreen and LoseScreen in the scene.", this);
        if (gameTimer != null && gameTimer.IsGameOver) ShowResult(gameTimer.HasWon);
    }

    private void ResolveAudioSettings()
    {
        if (audioSettings != null && audioSettings.isActiveAndEnabled && audioSettings.musicSource == musicSource) return;
        foreach (var candidate in FindObjectsByType<SettingsController>(FindObjectsSortMode.None))
        {
            if (!candidate.isActiveAndEnabled || candidate.musicSource != musicSource) continue;
            audioSettings = candidate;
            return;
        }
        audioSettings = null;
    }

    public void ShowResult(bool won)
    {
        if (gameTimer == null) gameTimer = GetComponent<GameTimer>();
        if (hasShownResult || gameTimer == null || !gameTimer.IsGameOver) return;
        if (winScreen == null || loseScreen == null) return;
        won = gameTimer.HasWon;
        hasShownResult = true;
        winScreen.SetActive(won);
        loseScreen.SetActive(!won);
        // Keep music paused for the result screen. The next loaded game starts it again.
        ResolveAudioSettings();
        if (audioSettings != null) audioSettings.PauseMusicForResult();
        else if (musicSource != null && musicSource != resultSoundSource) musicSource.Pause();
        AudioClip resultClip = won ? winSound : loseSound;
        if (resultSoundSource != null && resultClip != null)
            resultSoundSource.PlayOneShot(resultClip);
        GameObject activeScreen = won ? winScreen : loseScreen;
        activeScreen.transform.SetAsLastSibling();
        if (won)
        {
            var coins = winScreen.GetComponent<WinCoinRewardEffect>();
            if (coins == null) coins = winScreen.AddComponent<WinCoinRewardEffect>();
            coins.Play(winScreen.transform.Find("ResultFrame/ResultCard") as RectTransform,
                LevelSession.LastCompletionReward, LevelSession.LastCompletionExperienceReward);
        }
        Button actionButton = won ? winReplay : loseReplay;
        if (EventSystem.current != null && actionButton != null)
            EventSystem.current.SetSelectedGameObject(actionButton.gameObject);
    }

    public void CloseResult()
    {
        if (restarting) return;
        if (winScreen != null) winScreen.SetActive(false);
        if (loseScreen != null) loseScreen.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void NextLevel()
    {
        if (!hasShownResult || restarting || gameTimer == null || !gameTimer.HasWon) return;
        if (LevelSession.ActiveLevel != null)
        {
            if (LevelSession.TryAdvance()) RestartLevel();
            else if (nextLevelMessage != null) nextLevelMessage.text = "All available levels completed!";
            return;
        }
        if (replayUntilLevelsReady) { RestartLevel(); return; }
        if (!string.IsNullOrWhiteSpace(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            BeginLoading();
            SceneManager.LoadSceneAsync(nextSceneName, LoadSceneMode.Single);
            return;
        }
        int index = nextSceneBuildIndex;
        if (index < 0) index = SceneManager.GetActiveScene().buildIndex + 1;
        if (string.IsNullOrWhiteSpace(nextSceneName) && index >= 0 && index < SceneManager.sceneCountInBuildSettings)
        {
            BeginLoading();
            SceneManager.LoadSceneAsync(index, LoadSceneMode.Single);
            return;
        }
        if (nextLevelMessage != null) nextLevelMessage.text = "Next level is not available yet.";
        Debug.LogWarning("GameResultScreen: set Next Scene Name or add the next gameplay scene to the build scene list.");
    }

    private void BeginLoading()
    {
        restarting = true;
        if (winReplay != null) winReplay.interactable = false;
        if (loseReplay != null) loseReplay.interactable = false;
        Time.timeScale = 1f;
    }

    public void RestartLevel()
    {
        if (!hasShownResult || restarting) return;
        var screens = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
        if (screens != null && screens.UsesGameplayTemplate)
        { screens.RestartCurrentLevel(); return; }
        BeginLoading();
        Scene scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        if (scene.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,
                new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadSceneAsync(scene.buildIndex, LoadSceneMode.Single);
    }

}
