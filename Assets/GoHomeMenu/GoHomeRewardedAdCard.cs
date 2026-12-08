using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class GoHomeRewardedAdCard : MonoBehaviour
{
    public GoHomeRewardedAdController controller;
    public Button watchButton;
    public TMP_Text remainingLabel;
    private bool bound;

    public void Bind(GoHomeRewardedAdController owner)
    {
        if (bound && controller != null) controller.Changed -= Refresh;
        controller = owner;
        if (watchButton != null)
        {
            watchButton.onClick.RemoveListener(Watch);
            watchButton.onClick.AddListener(Watch);
        }
        controller.Changed += Refresh;
        bound = true;
        Refresh();
    }
    private void OnEnable() { if (controller != null) Bind(controller); }
    private void OnDestroy() { if (controller != null) controller.Changed -= Refresh; }
    private void Watch()
    {
        var shop = controller.GetComponent<GoHomeShopController>();
        if (shop != null && shop.clickAudio != null) shop.clickAudio.PlayUIClick();
        controller.Watch();
    }
    public void Refresh()
    {
        if (controller == null) return;
        if (remainingLabel != null) remainingLabel.text = "Remaining: " + controller.Remaining;
        if (watchButton != null) watchButton.interactable = !controller.Busy && controller.Remaining > 0;
    }
}
