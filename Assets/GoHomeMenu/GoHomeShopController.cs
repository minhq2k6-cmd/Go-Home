using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The shop is saved as editable scene UI. Pack buttons preview an offer;
// they never credit currency or initiate a payment.
public sealed class GoHomeShopController : MonoBehaviour
{
    public GameObject shopRoot;
    public RectTransform safeArea;
    public GameObject menuSafeArea;
    public SettingsController settings;
    public GoHomeMenuView menuView;
    public SFXManager clickAudio;
    public Image shopTab, mapTab, settingsTab;
    public Sprite shopSelected, shopIdle, settingsSelected, settingsIdle;
    public TMP_Text shopTabLabel, mapTabLabel, settingsTabLabel;
    public Color selectedTabText = Color.white, idleTabText;
    public Material selectedTabMaterial, idleTabMaterial;
    public Vector2 selectedTabY, idleTabY;
    public TMP_Text balanceLabel;
    public GameObject offerRoot;
    public TMP_Text offerTitle, offerPrice;

    public static readonly int[] PackAmounts = { 1000, 5000, 10000, 25000, 50000, 100000 };
    public static readonly string[] PackPrices = {
        "49.000 đ", "199.000 đ", "379.000 đ", "749.000 đ", "1.379.000 đ", "2.499.000 đ"
    };

    public bool IsShowing => shopRoot != null && shopRoot.activeSelf;
    private Rect lastSafeArea;
    private Vector2 lastScreen;
    private bool? selectedSettings;

    private void OnEnable()
    {
        CoinWallet.BalanceChanged += UpdateBalance;
        if (Application.isPlaying) EnsureCoinShopButton();
    }

    private void OnDisable() { CoinWallet.BalanceChanged -= UpdateBalance; }
    private void UpdateBalance(int balance) { if (balanceLabel != null) balanceLabel.text = balance.ToString(); }

    private void Awake()
    {
        var scrolling = GetComponent<GoHomeShopScrollLayout>();
        if (scrolling == null) scrolling = gameObject.AddComponent<GoHomeShopScrollLayout>();
        scrolling.Initialize(this);
        CloseShop();
    }

    // Also upgrade an already-loaded menu: a scene refresh can be deferred while playing.
    // Existing saved positions remain editable in the Inspector.
    public Button EnsureCoinShopButton()
    {
        var view = menuView != null ? menuView : GetComponent<GoHomeMenuView>();
        if (view == null || view.CoinLabel == null || shopRoot == null) return null;
        var counter = view.CoinLabel.transform.parent;
        var plus = counter.Find("AddCoins");
        bool created = plus == null;
        if (created)
        {
            Button source = null;
            foreach (var candidate in shopRoot.GetComponentsInChildren<Button>(true))
                if (candidate.name == "AddCoins") { source = candidate; break; }
            if (source == null) return null;
            plus = Instantiate(source.gameObject, counter, false).transform;
            plus.name = "AddCoins";
            var rect = (RectTransform)plus;
            rect.anchorMin = new Vector2(.795f, .275f);
            rect.anchorMax = new Vector2(.975f, .775f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var label = view.CoinLabel.rectTransform;
            label.anchorMin = new Vector2(.34f, label.anchorMin.y);
            label.anchorMax = new Vector2(.78f, label.anchorMax.y);
        }
        var button = plus.GetComponent<Button>();
        if (button == null) return null;
        bool bound = false;
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            if (button.onClick.GetPersistentTarget(i) == this &&
                button.onClick.GetPersistentMethodName(i) == nameof(OpenCoinShop)) bound = true;
        if (created || !bound)
        {
            button.onClick = new Button.ButtonClickedEvent();
            if (clickAudio != null) button.onClick.AddListener(clickAudio.PlayUIClick);
            button.onClick.AddListener(OpenCoinShop);
        }
        return button;
    }

    public void OpenShop()
    {
        if (shopRoot != null && Application.isPlaying && clickAudio != null)
            clickAudio.PlayUIClick();

        ShowShop();
    }

    private void ShowShop()
    {
        if (shopRoot == null) return;
        if (settings != null) settings.CloseSettings();
        if (menuSafeArea != null) menuSafeArea.SetActive(false);
        if (offerRoot != null) offerRoot.SetActive(false);
        shopRoot.SetActive(true);
        var boosters = GetComponent<GoHomeBoosterShop>();
        if (boosters != null) boosters.ShowBoosters();
        shopRoot.transform.SetAsLastSibling();
        ApplySafeArea();
        RefreshBalance();
        selectedSettings = null;
        RefreshTabs();
    }

    public void OpenCoinShop()
    {
        ShowShop();
        if (!IsShowing) return;
        GetComponent<GoHomeBoosterShop>()?.ShowGold();
        var goldScroll = GetComponent<GoHomeShopScrollLayout>()?.goldScroll;
        if (goldScroll != null)
        {
            goldScroll.StopMovement();
            goldScroll.verticalNormalizedPosition = 1f;
        }
    }

    public void CloseShop()
    {
        if (offerRoot != null) offerRoot.SetActive(false);
        if (shopRoot != null) shopRoot.SetActive(false);
        if (menuSafeArea != null) menuSafeArea.SetActive(true);
    }

    public void OpenMenu()
    {
        if (settings != null) settings.CloseSettings();
        CloseShop();
        if (menuView != null) menuView.FocusCurrentLevel();
    }

    public void OpenSettings()
    {
        if (Application.isPlaying && settings != null && clickAudio != null)
            clickAudio.PlayUIClick();

        if (offerRoot != null) offerRoot.SetActive(false);
        if (settings != null) settings.OpenSettings();
        RefreshTabs();
    }

    public void PreviewPack(int index)
    {
        var catalog = GetComponent<GoHomeShopScrollLayout>()?.catalog;
        if (catalog != null && catalog.goldPacks != null)
        {
            if (!IsShowing || index < 0 || index >= catalog.goldPacks.Count || catalog.goldPacks[index] == null) return;
            var offer = catalog.goldPacks[index];
            offerTitle.text = offer.amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " GOLD";
            offerPrice.text = offer.price;
            offerRoot.SetActive(true); offerRoot.transform.SetAsLastSibling(); return;
        }
        if (!IsShowing || index < 0 || index >= PackAmounts.Length) return;
        offerTitle.text = PackAmounts[index].ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " GOLD";
        offerPrice.text = PackPrices[index];
        offerRoot.SetActive(true);
        offerRoot.transform.SetAsLastSibling();
    }

    public void CloseOffer()
    {
        if (offerRoot != null) offerRoot.SetActive(false);
    }

    public void Back()
    {
        if (offerRoot != null && offerRoot.activeSelf) CloseOffer();
        else if (settings != null && settings.settingsRoot != null && settings.settingsRoot.activeSelf)
            settings.CloseSettings();
        else OpenMenu();
    }

    public void RefreshBalance()
    {
        UpdateBalance(CoinWallet.Balance);
    }

    private void LateUpdate()
    {
        if (!IsShowing) return;
        if (lastSafeArea != Screen.safeArea || lastScreen != new Vector2(Screen.width, Screen.height)) ApplySafeArea();
        RefreshTabs();
    }

    private void RefreshTabs()
    {
        bool selected = settings != null && settings.settingsRoot != null && settings.settingsRoot.activeInHierarchy;
        if (selectedSettings == selected) return;
        selectedSettings = selected;
        SetTab(shopTab, shopTabLabel, !selected);
        SetTab(mapTab, mapTabLabel, false);
        SetTab(settingsTab, settingsTabLabel, selected);
    }

    private void SetTab(Image image, TMP_Text label, bool selected)
    {
        if (image == null) return;
        image.sprite = selected ? shopSelected : shopIdle;
        if (label != null)
        {
            label.fontSharedMaterial = selected ? selectedTabMaterial : idleTabMaterial;
            label.color = selected ? selectedTabText : idleTabText;
        }
        Vector2 range = selected ? selectedTabY : idleTabY;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(rect.anchorMin.x, range.x);
        rect.anchorMax = new Vector2(rect.anchorMax.x, range.y);
    }

    private void ApplySafeArea()
    {
        lastSafeArea = Screen.safeArea;
        lastScreen = new Vector2(Screen.width, Screen.height);
        if (safeArea == null || Screen.width <= 0 || Screen.height <= 0) return;
        safeArea.anchorMin = new Vector2(lastSafeArea.xMin / Screen.width, lastSafeArea.yMin / Screen.height);
        safeArea.anchorMax = new Vector2(lastSafeArea.xMax / Screen.width, lastSafeArea.yMax / Screen.height);
        safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
    }
}