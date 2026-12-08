using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class GoHomeRewardedBoosterAdCard : MonoBehaviour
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
        if (controller != null) controller.Changed += Refresh;
        bound = controller != null;
        Refresh();
    }
    private void OnEnable() { if (controller != null) Bind(controller); }
    private void OnDestroy() { if (bound && controller != null) controller.Changed -= Refresh; }
    private void Watch()
    {
        if (controller == null) return;
        controller.GetComponent<GoHomeShopController>()?.clickAudio?.PlayUIClick();
        controller.WatchBooster();
    }
    public void Refresh()
    {
        if (controller == null) return;
        if (remainingLabel != null) remainingLabel.text = "Remaining: " + controller.RemainingBoosters;
        if (watchButton != null) watchButton.interactable = !controller.Busy && controller.RemainingBoosters > 0;
    }
}
