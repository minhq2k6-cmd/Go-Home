using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Pooled level rows: the map grows with LevelLibrary, without creating one UI hierarchy per level.
public sealed class GoHomeMenuView : MonoBehaviour
{
    public const float LevelSpacing = 270f;
    public const float BottomNodeCenter = 160f;
    private const float CurrentToNextSpacing = 420f;
    [Serializable]
    private sealed class Row
    {
        public RectTransform rect;
        public Image frame, corgi;
        public GameObject padlock;
        public TMP_Text number;
        public Button button;
    }

    [SerializeField] private List<Row> rows = new List<Row>();
    [SerializeField] private List<Sprite> sprites = new List<Sprite>();
    private List<int> mapLevels = new List<int>();
    [SerializeField] private Button playButton;
    private LevelLibrary library;
    private PuzzleProgress progress;
    private HashSet<int> completed;
    private int current;
    [SerializeField] private RectTransform safeArea, viewport, content;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private Canvas canvas;
    [SerializeField] private RawImage backgroundImage;
    [SerializeField] private GoHomeCoverImage backgroundFit;
    [SerializeField] private TMP_Text playLevel, coins, completion;
    [SerializeField] private Image progressFill;
    private Action play;
    private Rect previousSafeArea;
    private Vector2 previousScreen;
    private float previousViewportHeight;
    private bool layingOut;
    private Image mapNavigationImage, settingsNavigationImage;
    private TMP_Text mapNavigationLabel, settingsNavigationLabel;
    private Sprite selectedNavigationSprite, idleNavigationSprite;
    private Color selectedNavigationText, idleNavigationText;
    private Vector2 selectedNavigationRange, idleNavigationRange;
    private bool? settingsSelected;

    public int DisplayedLevel => current;
    public TMP_Text CoinLabel => coins;
    private void OnEnable() { CoinWallet.BalanceChanged += RefreshCoins; RefreshCoins(CoinWallet.Balance); }
    private void OnDisable() { CoinWallet.BalanceChanged -= RefreshCoins; }
    private void RefreshCoins(int balance) { if (coins != null) coins.text = balance.ToString(); }
    public int Capacity => library != null ? library.Capacity : 0;
    public float MapOffset => content != null ? content.anchoredPosition.y : 0f;
    public int PooledRowCount => rows.Count;

    public void Build(LevelLibrary library, PuzzleProgress progress, int current,
        Action play, Action settings, bool settingsAvailable)
    {
        this.library = library;
        this.play = play;
        if (canvas == null || rows.Count == 0) throw new InvalidOperationException("Assign the existing menu Canvas and level rows in the scene.");
        BindSavedActions(settings, settingsAvailable);
        ApplySafeArea(); Refresh(progress, current); FocusCurrentLevel();
    }

    private void BindSavedActions(Action settings, bool settingsAvailable)
    {
        playButton.onClick.AddListener(() => play?.Invoke());
        scroll.onValueChanged.AddListener(_ => RefreshRows());
        foreach (Row row in rows) row.button.onClick.AddListener(() => play?.Invoke());
        Button map = safeArea.Find("BottomNavigation/MAP").GetComponent<Button>();
        map.onClick.AddListener(FocusCurrentLevel);
        Button settingsButton = safeArea.Find("BottomNavigation/SETTINGS").GetComponent<Button>();
        if (mapNavigationImage == null)
        {
            mapNavigationImage = map.GetComponent<Image>();
            settingsNavigationImage = settingsButton.GetComponent<Image>();
            mapNavigationLabel = map.transform.Find("Label").GetComponent<TMP_Text>();
            settingsNavigationLabel = settingsButton.transform.Find("Label").GetComponent<TMP_Text>();
            selectedNavigationSprite = mapNavigationImage.sprite;
            idleNavigationSprite = settingsNavigationImage.sprite;
            selectedNavigationText = mapNavigationLabel.color;
            idleNavigationText = settingsNavigationLabel.color;
            selectedNavigationRange = new Vector2(mapNavigationImage.rectTransform.anchorMin.y,
                mapNavigationImage.rectTransform.anchorMax.y);
            idleNavigationRange = new Vector2(settingsNavigationImage.rectTransform.anchorMin.y,
                settingsNavigationImage.rectTransform.anchorMax.y);
        }
        SetSettingsSelected(false);
        settingsButton.interactable = settingsAvailable;
        if (settings != null) settingsButton.onClick.AddListener(() => settings());
        if (backgroundFit != null) backgroundFit.Initialize(backgroundImage);
    }

    public void SetSettingsSelected(bool selected)
    {
        if (mapNavigationImage == null || settingsNavigationImage == null || settingsSelected == selected) return;
        settingsSelected = selected;
        SetNavigationAppearance(mapNavigationImage, mapNavigationLabel, !selected);
        SetNavigationAppearance(settingsNavigationImage, settingsNavigationLabel, selected);
    }

    private void SetNavigationAppearance(Image image, TMP_Text text, bool selected)
    {
        image.sprite = selected ? selectedNavigationSprite : idleNavigationSprite;
        text.color = selected ? selectedNavigationText : idleNavigationText;
        Vector2 range = selected ? selectedNavigationRange : idleNavigationRange;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(rect.anchorMin.x, range.x);
        rect.anchorMax = new Vector2(rect.anchorMax.x, range.y);
    }

    public void Refresh(PuzzleProgress progress,int level)
    {
        this.progress = progress;
        completed = new HashSet<int>(progress.completedLevels);
        current = level > 0 && level <= Capacity && !completed.Contains(level) ? level : 0;
        mapLevels = GoHomeMenuProgress.BuildMapLevels(progress, current, Capacity);
        playLevel.text = current > 0 ? "LEVEL " + current : "MORE LEVELS SOON";
        playButton.interactable = current > 0;
        RefreshCoins(CoinWallet.Balance);
        completion.text = completed.Count + "/" + Capacity;
        progressFill.fillAmount = Capacity > 0 ? completed.Count/(float)Capacity : 0;
        LayoutMap(false);
        RefreshRows();
    }

    public void SetVisible(bool visible) => canvas.gameObject.SetActive(visible);

    public void SetPlayMessage(string message)
    {
        playLevel.text = message;
        playButton.interactable = false;
    }

    public void FocusCurrentLevel()
    {
        Canvas.ForceUpdateCanvases();
        if(backgroundFit != null && backgroundImage != null) backgroundFit.Initialize(backgroundImage);
        LayoutMap(false);
        scroll.StopMovement();
        content.anchoredPosition = Vector2.zero;
        RefreshRows();
    }

    private void LayoutMap(bool force)
    {
        if (viewport == null || layingOut) return;
        float height = Mathf.Max(1,viewport.rect.height);
        if (!force && Mathf.Abs(height-previousViewportHeight)<.5f &&
            Mathf.Approximately(content.sizeDelta.y,PathContentHeight(height))) return;
        layingOut = true;
        previousViewportHeight = height;
        content.sizeDelta = new Vector2(0,PathContentHeight(height));
        RectTransform path = (RectTransform)content.GetChild(0);
        path.sizeDelta = new Vector2(125,BottomNodeCenter+RowDistance(Mathf.Max(0,mapLevels.Count-1)));
        int wanted = Mathf.CeilToInt(height/LevelSpacing)+4;
        while(rows.Count<wanted) rows.Add(CreateRow());
        layingOut = false;
        RefreshRows();
    }

    private static float RowDistance(int index) =>
        index <= 0 ? 0f : CurrentToNextSpacing + (index-1)*LevelSpacing;

    private float PathContentHeight(float viewportHeight) =>
        RowDistance(Mathf.Max(0,mapLevels.Count-1))+viewportHeight;

    private Row CreateRow()
    {
        RectTransform rect = Instantiate(rows[0].rect, content, false);
        var row = new Row {
            rect = rect, frame = rect.GetComponent<Image>(), button = rect.GetComponent<Button>(),
            number = rect.Find("LevelNumber").GetComponent<TMP_Text>(),
            padlock = rect.Find("Lock").gameObject, corgi = rect.Find("Corgi").GetComponent<Image>()
        };
        row.button.onClick.RemoveAllListeners();
        row.button.onClick.AddListener(() => play?.Invoke());
        return row;
    }

    private void RefreshRows()
    {
        if (content == null || library == null || progress == null || layingOut) return;
        int first = Mathf.Max(0,Mathf.FloorToInt((-content.anchoredPosition.y-
            (CurrentToNextSpacing-LevelSpacing))/LevelSpacing)-1);
        for(int i=0;i<rows.Count;i++)
        {
            int index=first+i;
            Row row=rows[i];
            bool visible=index<mapLevels.Count;
            row.rect.gameObject.SetActive(visible);
            if(!visible) continue;
            int number=mapLevels[index];
            row.rect.name="Level "+number;
            row.rect.anchoredPosition=new Vector2(0,BottomNodeCenter+RowDistance(index));
            bool active=number==current;
            bool locked=!active;
            row.rect.sizeDelta=active ? new Vector2(330,295) : new Vector2(235,235);
            row.number.fontSizeMin=active ? 100f : 70f;
            row.number.fontSizeMax=active ? 152f : 106f;
            row.number.fontSize=active ? 152f : 106f;
            row.frame.sprite=sprites[active?1:0];
            row.frame.color=Color.white;
            row.number.text=number.ToString();
            row.number.outlineColor=active ? new Color(.025f,.23f,.88f) : new Color(.55f,.25f,.06f);
            row.number.outlineWidth=active ? .18f : .13f;
            row.button.interactable=active;
            row.corgi.gameObject.SetActive(active);
            row.padlock.SetActive(locked && !active);
        }
    }

    private void LateUpdate()
    {
        if (canvas == null || library == null) return;
        bool changed=previousSafeArea!=Screen.safeArea || previousScreen!=new Vector2(Screen.width,Screen.height);
        if(changed)
        {
            ApplySafeArea();
            Canvas.ForceUpdateCanvases();
            LayoutMap(true);
            FocusCurrentLevel();
        }
        else LayoutMap(false);
    }

    private void ApplySafeArea()
    {
        previousSafeArea=Screen.safeArea;
        previousScreen=new Vector2(Screen.width,Screen.height);
        if(Screen.width<=0 || Screen.height<=0) return;
        safeArea.anchorMin=new Vector2(previousSafeArea.xMin/Screen.width,previousSafeArea.yMin/Screen.height);
        safeArea.anchorMax=new Vector2(previousSafeArea.xMax/Screen.width,previousSafeArea.yMax/Screen.height);
        safeArea.offsetMin=safeArea.offsetMax=Vector2.zero;
    }

}
