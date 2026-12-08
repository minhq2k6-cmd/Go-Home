using UnityEngine;
using UnityEngine.UI;

public class TimeBooster : MonoBehaviour
{
    public static event System.Action OnFreezeActivated;
    [SerializeField] private Button boosterButton;
    public void ActivateBooster()
    {
        if (GameTimer.Instance == null || !GameTimer.Instance.CanInteract || GameTimer.Instance.IsTimeFrozen) return;
        if (!BoosterInventory.CanActivate(BoosterType.Freeze)) return;
        if (GameTimer.Instance != null && GameTimer.Instance.TryFreezeTenSeconds())
        {
            BoosterInventory.TryConsume(BoosterType.Freeze);
            RefreshButton();
            OnFreezeActivated?.Invoke();
            Debug.Log("Time booster: dong bang dong ho trong 10 giay.");
        }
    }
    void Update() { RefreshButton(); }
    private void RefreshButton()
    {
        var timer = GameTimer.Instance;
        if (boosterButton != null && timer != null)
            boosterButton.interactable = !timer.IsGameOver && !timer.IsTimeFrozen;
    }
}
