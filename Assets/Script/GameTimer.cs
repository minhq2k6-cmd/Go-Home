using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class GameTimer : MonoBehaviour
{
    public static GameTimer Instance;
    [Header("Thoi gian moi man (giay)")]
    [Min(1f)] public float durationSeconds = 120f;
    [Header("Saved UI in scene")]
    public Canvas timerCanvas;
    public RectTransform settingsButton;
    [Header("Level header")]
    [Min(1)] public int levelNumber = 1;
    [Header("Pieces label" )]
    public string piecesTitleText = "PIECES";
    public Vector2 piecesTitleOffset = Vector2.zero;
    private string displayedPiecesTitle;
    private Vector2 displayedPiecesTitleOffset;
    [SerializeField] private TMP_Text levelLabel;
    [SerializeField] private TMP_Text piecesLabel;
    [SerializeField] private RectTransform header;
    private float headerWidth = -1f;
    private float canvasHeight = -1f;
    [SerializeField] private Image headerArtwork;
    [Header("Cloud motion" )]
    public bool animateClouds = true;
    [Min(0)] public float cloudDriftPixels = 6f;
    [Min(0)] public float cloudBobPixels = 1.5f;
    [Min(0)] public float cloudMotionSpeed = 0.4f;
    private Material cloudMaterial;
    private static readonly int CloudOffsetId = Shader.PropertyToID("_CloudOffset");
    private int displayedPieces = -1;
    private int displayedLevel = -1;
    private CountdownState countdown;
    private double lastClockTime;
    private bool applicationPaused;
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text label;
    private readonly List<Button> boosterButtons = new List<Button>();
    private int displayedSeconds = -1;
    [SerializeField] private float authoredFullBarWidth;
    private float fullBarWidth;

    public string LossReason { get; private set; } = "Hết thời gian.";
    public bool HasWon => countdown != null && countdown.HasWon;
    public bool IsGameOver => countdown != null && countdown.IsOver;
    public bool IsTimeFrozen => countdown != null && countdown.IsFrozen;
    public double RemainingSeconds => countdown != null ? countdown.Remaining : durationSeconds;
    public bool CanInteract
    {
        get
        {
            RefreshClock();
            return countdown != null && !countdown.IsOver && !applicationPaused && Time.timeScale > 0f;
        }
    }

    void Awake()
    {
        Instance = this;
        LevelData savedLevel = LevelSession.GetActiveLevel(gameObject.scene.path);
        if (savedLevel != null) { durationSeconds = savedLevel.durationSeconds; levelNumber = savedLevel.levelNumber; }
        countdown = new CountdownState(System.Math.Max(1d, durationSeconds));
        lastClockTime = Time.timeAsDouble;
    }

    void Start()
    {
        InitializeSavedHeader();
        Canvas.ForceUpdateCanvases();
        LayoutHeader();
        InitializeProgressBar();
        foreach (Button button in FindObjectsByType<Button>(FindObjectsSortMode.None))
        {
            if (button.name == "Swap" || button.name == "Upgrade" || button.name == "Rotate" || button.name == "TimeBooster")
                boosterButtons.Add(button);
        }
        lastClockTime = Time.timeAsDouble;
        NotifyBoardChanged();
        RefreshUI();
    }

    void OnDestroy()
    {

        if (cloudMaterial != null) Destroy(cloudMaterial);


        if (Instance == this) Instance = null;
    }
    void Update() { RefreshClock(); RefreshUI(); AnimateClouds(); }

    private void AnimateClouds()
    {
        if (cloudMaterial == null || header == null) return;
        float phase = Time.unscaledTime * cloudMotionSpeed;
        Vector2 offset = animateClouds ? new Vector2(
            Mathf.Sin(phase) * cloudDriftPixels / Mathf.Max(1f, header.rect.width),
            Mathf.Sin(phase * .7f) * cloudBobPixels / Mathf.Max(1f, header.rect.height)) : Vector2.zero;
        cloudMaterial.SetVector(CloudOffsetId, new Vector4(offset.x, offset.y, 0, 0));
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) RefreshClock();
        applicationPaused = paused;
        lastClockTime = Time.timeAsDouble;
    }

    private void RefreshClock()
    {
        if (countdown == null) return;
        double now = Time.timeAsDouble;
        double elapsed = now - lastClockTime;
        lastClockTime = now;
        if (applicationPaused || countdown.IsOver) return;
        countdown.Advance(elapsed);
        if (countdown.IsOver) Finish();
    }

    // Called immediately after a committed placement/booster, before any delayed animation.
    public void NotifyBoardChanged()
    {
        if (!CanInteract || WinManager.Instance == null) return;
        if (WinManager.Instance.CheckWinCondition())
        {
            if (countdown.TryWin()) Finish();
            return;
        }
        if (WinManager.Instance.TryGetLoseReason(out string reason) && countdown.TryLose())
        {
            LossReason = reason;
            Finish();
        }
    }

    public bool TryFreezeTenSeconds()
    {
        if (!CanInteract || !countdown.TryFreezeTenSeconds()) return false;
        RefreshUI();
        return true;
    }
    private void Finish()
    {
        if (countdown.HasWon) LevelSession.CompleteCurrentLevel();
        if (SwapBooster.Instance != null) SwapBooster.Instance.CancelBooster();
        if (UpgradeBooster.Instance != null) UpgradeBooster.Instance.CancelBooster();
        if (RotateBooster.Instance != null) RotateBooster.Instance.CancelBooster();
        foreach (Button button in boosterButtons)
        {
            if (button != null) button.interactable = false;
        }
        RefreshUI();
        GameResultScreen result = GetComponent<GameResultScreen>();
        if (result != null) result.ShowResult(countdown.HasWon);
        Debug.Log(countdown.HasWon ? "Thang! Dong ho da dung." : "Thua: " + LossReason);
    }

    private void InitializeProgressBar()
    {
        if (fill == null) return;
        RectTransform rect = fill.rectTransform;
        fullBarWidth = authoredFullBarWidth > 0f ? authoredFullBarWidth : rect.rect.width;
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, fullBarWidth);
        Vector2 position = rect.anchoredPosition;
        position.x -= fullBarWidth * rect.pivot.x;
        rect.pivot = new Vector2(0f, rect.pivot.y);
        rect.anchoredPosition = position;
        fill.type = Image.Type.Sliced;
        fill.fillCenter = true;
        UpdateProgressBar(1f);
    }

    private void UpdateProgressBar(float fraction)
    {
        if (fill == null || fullBarWidth <= 0f) return;
        float width = fullBarWidth * Mathf.Clamp01(fraction);
        RectTransform rect = fill.rectTransform;
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        fill.enabled = width > .001f;
        if (fill.sprite != null && rect.rect.height > .001f)
        {
            float borderHeight = fill.sprite.border.y + fill.sprite.border.w;
            fill.pixelsPerUnitMultiplier = Mathf.Max(.01f, borderHeight / rect.rect.height);
        }
    }
    private void RefreshUI()
    {
        if (countdown == null) return;
        LayoutHeader();
        float fraction = (float)countdown.Fraction;
        if (fill != null)
        {
            UpdateProgressBar(fraction);
            fill.color = fraction <= 0.2f ? new Color(0.91f,0.22f,0.13f)
                : fraction <= 0.5f ? new Color(1f,0.61f,0.07f) : new Color(0.4f,0.72f,0.2f);
        }
        int seconds = (int)System.Math.Ceiling(countdown.Remaining);
        if (label != null && seconds != displayedSeconds)
        {
            displayedSeconds = seconds;
            label.text = (seconds/60).ToString("00") + ":" + (seconds%60).ToString("00");
            label.color = fraction <= 0.2f ? new Color(0.78f,0.12f,0.06f) : new Color(0.38f,0.13f,0.02f);
        }
        int level = Mathf.Max(1,levelNumber);
        if (levelLabel != null && displayedLevel != level) { displayedLevel=level; levelLabel.text="LEVEL " + level; }
        int remaining = GridManager.Instance != null ? GridManager.Instance.GetRemainingBlockCount() : 0;
        if (piecesLabel != null && displayedPieces != remaining) { displayedPieces=remaining; piecesLabel.text=remaining.ToString(); }
    }
    private void InitializeSavedHeader()
    {
        if (header == null || headerArtwork == null || fill == null || label == null || levelLabel == null || piecesLabel == null)
        {
            Debug.LogError("GameTimer: assign the saved LevelHeader UI in the scene.", this);
            return;
        }
        Shader cloudShader = Resources.Load<Shader>("HudArt/CloudDrift");
        if (cloudShader != null)
        {
            cloudMaterial = new Material(cloudShader);
            Texture2D cloudTexture = Resources.Load<Texture2D>("HudArt/CloudLayer");
            cloudMaterial.SetTexture("_CloudTex", cloudTexture);
            headerArtwork.material = cloudMaterial;
        }

    }

    private void LayoutHeader()
    {
        if(header == null || timerCanvas == null) return;
        RectTransform canvasRect = timerCanvas.GetComponent<RectTransform>();
        float width = Mathf.Min(520f,Mathf.Max(220f,canvasRect.rect.width-16));
        float height = headerArtwork.sprite != null ? width * headerArtwork.sprite.rect.height / headerArtwork.sprite.rect.width : width*.626f;
        if(Mathf.Abs(width-headerWidth)<.1f && Mathf.Abs(canvasRect.rect.height-canvasHeight)<.1f && displayedPiecesTitle == piecesTitleText && displayedPiecesTitleOffset == piecesTitleOffset) return;
        headerWidth = width; canvasHeight = canvasRect.rect.height; displayedPiecesTitle = piecesTitleText; displayedPiecesTitleOffset = piecesTitleOffset;
        header.sizeDelta = new Vector2(width,height);
        if (settingsButton != null)
        {
            settingsButton.anchorMin = settingsButton.anchorMax = new Vector2(.5f,1f);
            settingsButton.pivot = new Vector2(.5f,.5f);
            settingsButton.sizeDelta = new Vector2(width*.155f,height*.245f);
            settingsButton.anchoredPosition = new Vector2(width*.3375f,-height*.147f);
        }
        // Align the visible board edge with the screen top, ignoring artwork padding.
        header.anchoredPosition = new Vector2(0,height*.063f);
        SetRect(levelLabel.rectTransform,new Vector2(width*.066f,-height*.12f),new Vector2(width*.61f,height*.17f));
        levelLabel.fontSizeMin = width*.042f; levelLabel.fontSizeMax = width*.104f;
        RectTransform timePanel = header.Find("TimeFrame").GetComponent<RectTransform>();
        SetRect(timePanel,new Vector2(width*.075f,-height*.345f),new Vector2(width*.50f,height*.26f));
        TMP_Text title = timePanel.Find("TimeTitle").GetComponent<TMP_Text>();
        SetRect(title.rectTransform,Vector2.zero,new Vector2(width*.35f,height*.07f)); title.fontSize = width*.046f;
        SetRect(label.rectTransform,new Vector2(0,-height*.07f),new Vector2(width*.48f,height*.126f));
        label.fontSizeMin = width*.035f; label.fontSizeMax = width*.080f;
        RectTransform piecesPanel = header.Find("PiecesFrame").GetComponent<RectTransform>();
        SetRect(piecesPanel,new Vector2(width*.685f,-height*.39f),new Vector2(width*.26f,height*.30f));
        TMP_Text piecesTitle = piecesPanel.Find("PiecesTitle").GetComponent<TMP_Text>();
        SetRect(piecesTitle.rectTransform,piecesTitleOffset,new Vector2(width*.26f,height*.079f)); piecesTitle.fontSize = width*.047f; piecesTitle.text = piecesTitleText;
        SetRect(piecesLabel.rectTransform,new Vector2(0,-height*.081f),new Vector2(width*.26f,height*.20f));
        piecesLabel.fontSizeMin = width*.045f; piecesLabel.fontSizeMax = width*.132f;

    }

    private static void SetRect(RectTransform rect,Vector2 position,Vector2 size)
    {
        rect.anchorMin=rect.anchorMax=new Vector2(0,1); rect.pivot=new Vector2(0,1);
        rect.anchoredPosition=position; rect.sizeDelta=size;
    }

}

// Pure clock state, independent of Unity frame order and graphics.
public sealed class CountdownState
{
    public double Duration { get; }
    public double Remaining { get; private set; }
    public double FreezeRemaining { get; private set; }
    public bool IsFrozen => !IsOver && FreezeRemaining > 0d;
    public bool HasWon { get; private set; }
    public bool HasLost { get; private set; }
    public bool IsOver => HasWon || HasLost || Remaining <= 0d;
    public double Fraction => System.Math.Max(0d, System.Math.Min(1d, Remaining / Duration));

    public CountdownState(double seconds)
    {
        Duration = System.Math.Max(1d, seconds);
        Remaining = Duration;
    }

    public void Advance(double elapsed)
    {
        if (IsOver) return;
        elapsed = System.Math.Max(0d, elapsed);
        double frozenElapsed = System.Math.Min(FreezeRemaining, elapsed);
        FreezeRemaining -= frozenElapsed;
        // A frame crossing the freeze boundary only charges its unfrozen portion.
        Remaining = System.Math.Max(0d, Remaining - (elapsed - frozenElapsed));
    }

    public bool TryFreezeTenSeconds()
    {
        if (IsOver || IsFrozen) return false;
        FreezeRemaining = 10d;
        return true;
    }
    public bool TryLose()
    {
        if (IsOver) return false;
        FreezeRemaining = 0d;
        HasLost = true;
        return true;
    }
    public bool TryWin()
    {
        if (IsOver) return false;
        FreezeRemaining = 0d;
        HasWon = true;
        return true;
    }
}