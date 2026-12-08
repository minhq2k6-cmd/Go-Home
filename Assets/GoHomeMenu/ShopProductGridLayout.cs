using UnityEngine;
using UnityEngine.UI;

// A full-width offer may precede the normal fixed-column product rows.
public sealed class ShopProductGridLayout : GridLayoutGroup
{
    public bool fullWidthFirstRow;

    private void FitCells()
    {
        float width = rectTransform.rect.width;
        if (width < 1) return;
        int columns = Mathf.Max(1, constraintCount);
        float scale = width / 801f;
        int pad = Mathf.RoundToInt(8 * scale);
        if (padding.left != pad || padding.right != pad || padding.top != pad || padding.bottom != pad)
            padding = new RectOffset(pad, pad, pad, pad);
        spacing = new Vector2(20 * scale, 20 * scale);
        cellSize = new Vector2((width - pad * 2 - (columns - 1) * spacing.x) / columns, 410 * scale);
    }

    public override void CalculateLayoutInputHorizontal()
    {
        FitCells();
        base.CalculateLayoutInputHorizontal();
    }
    public override void CalculateLayoutInputVertical()
    {
        if (!fullWidthFirstRow || rectChildren.Count == 0) { base.CalculateLayoutInputVertical(); return; }
        int rows = Mathf.CeilToInt(Mathf.Max(0, rectChildren.Count - 1) / (float)Mathf.Max(1, constraintCount));
        float height = padding.vertical + cellSize.y + rows * (cellSize.y + spacing.y);
        SetLayoutInputForAxis(height, height, -1, 1);
    }
    public override void SetLayoutHorizontal()
    {
        FitCells();
        if (!fullWidthFirstRow) { base.SetLayoutHorizontal(); return; }
        int columns = Mathf.Max(1, constraintCount);
        for (int i = 0; i < rectChildren.Count; i++)
        {
            float x = i == 0 ? padding.left : padding.left + (i - 1) % columns * (cellSize.x + spacing.x);
            float width = i == 0 ? rectTransform.rect.width - padding.horizontal : cellSize.x;
            SetChildAlongAxis(rectChildren[i], 0, x, width);
        }
    }
    public override void SetLayoutVertical()
    {
        if (!fullWidthFirstRow) { base.SetLayoutVertical(); return; }
        int columns = Mathf.Max(1, constraintCount);
        for (int i = 0; i < rectChildren.Count; i++)
        {
            int row = i == 0 ? 0 : 1 + (i - 1) / columns;
            SetChildAlongAxis(rectChildren[i], 1, padding.top + row * (cellSize.y + spacing.y), cellSize.y);
        }
    }
}
