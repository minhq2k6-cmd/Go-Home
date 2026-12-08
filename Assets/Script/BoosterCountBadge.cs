using TMPro;
using UnityEngine;
using UnityEngine.Events;

// Separate child above the original image: no mask, cutout or replacement art.
[ExecuteAlways]
public sealed class BoosterCountBadge : MonoBehaviour
{
    public BoosterType boosterType;
    public BoosterBadgeGraphic background;
    public TMP_Text countLabel;
    [Min(7)] public float countFontSize = 15f;
    [Min(7)] public float plusFontSize = 18f;
    public Color emptyColor = new Color32(84, 207, 39, 255);
    public Color stockedColor = new Color32(238, 57, 61, 255);
    public UnityEvent onRefillRequested = new UnityEvent();

    private void OnEnable()
    {
        BoosterInventory.Changed += OnCountChanged;
        BoosterInventory.RefillRequested += OnRefillRequested;
        Refresh();
    }

    private void OnDisable()
    {
        BoosterInventory.Changed -= OnCountChanged;
        BoosterInventory.RefillRequested -= OnRefillRequested;
    }

    private void OnValidate() { Refresh(); }
    private void OnCountChanged(BoosterType type, int count) { if (type == boosterType) Refresh(); }
    private void OnRefillRequested(BoosterType type) { if (type == boosterType) onRefillRequested.Invoke(); }

    public void Refresh()
    {
        int count = BoosterInventory.GetCount(boosterType);
        if (background != null)
        {
            background.color = count > 0 ? stockedColor : emptyColor;
            background.raycastTarget = false;
        }
        if (countLabel != null)
        {
            countLabel.text = count > 0 ? count.ToString() : "+";
            float size = count > 0 ? countFontSize : plusFontSize;
            countLabel.fontSize = size;
            countLabel.fontSizeMax = size;
            countLabel.fontSizeMin = 7f;
            countLabel.enableAutoSizing = true;
            countLabel.raycastTarget = false;
        }
    }
}
