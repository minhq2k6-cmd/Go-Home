using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class GoHomeBoosterShop : MonoBehaviour
{
    public GoHomeShopController shop;
    public GameObject goldPage, boosterPage;
    public RawImage backdrop;
    public Material goldBackdrop, boosterBackdrop;
    public Image goldTab, boosterTab;
    public Sprite selectedTab, idleTab;
    public TMP_Text goldTabLabel, boosterTabLabel, feedback;
    public TMP_Text categoryLabel;
    public Button previousPageButton, nextPageButton;
    public Material selectedText, idleText;
    public TMP_Text[] ownedLabels = new TMP_Text[4];
    public Button[] buyButtons = new Button[4];
    private float feedbackUntil;

    private void OnEnable()
    {
        CoinWallet.BalanceChanged += OnBalanceChanged;
        BoosterInventory.Changed += OnInventoryChanged;
        Refresh();
    }
    private void OnDisable()
    {
        CoinWallet.BalanceChanged -= OnBalanceChanged;
        BoosterInventory.Changed -= OnInventoryChanged;
    }
    private void OnBalanceChanged(int balance) { Refresh(); }
    private void OnInventoryChanged(BoosterType type, int count) { Refresh(); }

    public void ShowGold() { SetPage(false); }
    public void ShowBoosters() { SetPage(true); }
    public bool IsShowingBoosters => boosterPage != null && boosterPage.activeSelf;
    public void PreviousPage() { SetPage(!IsShowingBoosters); }
    public void NextPage() { SetPage(!IsShowingBoosters); }
    private void SetPage(bool boosters)
    {
        GetComponent<GoHomeShopScrollLayout>()?.RefreshLayout();
        if (shop != null) shop.CloseOffer();
        if (goldPage != null) goldPage.SetActive(!boosters);
        if (boosterPage != null) boosterPage.SetActive(boosters);
        if (backdrop != null) backdrop.material = boosters ? boosterBackdrop : goldBackdrop;
        if (categoryLabel != null) categoryLabel.text = boosters ? "BOOSTERS" : "GOLD PACKS";
        if (feedback != null) feedback.text = "";
        Refresh();
    }
    private void SetTab(Image image, TMP_Text label, bool selected)
    {
        if (image != null) image.sprite = selected ? selectedTab : idleTab;
        if (label != null)
        {
            label.fontSharedMaterial = selected ? selectedText : idleText;
            label.color = selected ? Color.white : new Color32(101, 46, 12, 255);
        }
    }

    public void BuyBooster(int index)
    {
        if (shop == null || !shop.IsShowing || boosterPage == null || !boosterPage.activeSelf || index < 0 || index > 3) return;
        var result = BoosterPurchaseService.Buy((BoosterType)index);
        if (feedback != null)
        {
            feedback.text = result == BoosterPurchaseResult.Success ? "+1 " + ((BoosterType)index).ToString().ToUpperInvariant()
                : result == BoosterPurchaseResult.NotEnoughCoins ? "NOT ENOUGH GOLD"
                : result == BoosterPurchaseResult.InventoryFull ? "INVENTORY FULL" : "PLEASE TRY AGAIN";
            feedbackUntil = Time.unscaledTime + 1.5f;
        }
        Refresh();
    }

    public void ShowFeedback(string message)
    {
        if (feedback == null) return;
        feedback.text = message;
        feedbackUntil = Time.unscaledTime + 2f;
    }

    public void Refresh()
    {
        int balance = CoinWallet.Balance;
        for (int i = 0; i < 4; i++)
        {
            int count = BoosterInventory.GetCount((BoosterType)i);
            if (ownedLabels != null && i < ownedLabels.Length && ownedLabels[i] != null)
                ownedLabels[i].text = "Owned: <color=#EA3838>" + count + "</color>";
            if (buyButtons != null && i < buyButtons.Length && buyButtons[i] != null)
                buyButtons[i].interactable = balance >= BoosterPurchaseService.Price((BoosterType)i) && count < int.MaxValue;
        }
    }
    private void Update()
    {
        if (feedback != null && feedback.text.Length > 0 && Time.unscaledTime >= feedbackUntil) feedback.text = "";
    }
}
