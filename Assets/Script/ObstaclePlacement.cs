using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public class ObstaclePlacement : MonoBehaviour
{
    [Tooltip("Toa do goc tren trai: X sang phai, Y xuong duoi. Chi chinh khi xep level.")]
    public Vector2Int gridPosition;
    private GridManager previewGrid;
    private bool initialized;
    private Vector3 lastWorldPosition;
    private Vector2Int lastGridPosition;

    void OnEnable() { initialized = false; }
    void OnValidate() { initialized = false; }

    void Update()
    {
        if (Application.isPlaying) return;
        if (previewGrid == null) previewGrid = FindFirstObjectByType<GridManager>();
        if (previewGrid == null || previewGrid.width <= 0 || previewGrid.height <= 0) return;
        if (initialized && gridPosition == lastGridPosition && transform.position != lastWorldPosition)
            gridPosition = previewGrid.GetDocumentPositionFromWorld(transform.position);
        gridPosition = new Vector2Int(Mathf.Clamp(gridPosition.x, 0, previewGrid.width - 1),
            Mathf.Clamp(gridPosition.y, 0, previewGrid.height - 1));
        transform.position = previewGrid.GetCellWorldPositionFromDocument(gridPosition);
        float cellSize = previewGrid.frameSize / Mathf.Max(previewGrid.width, previewGrid.height);
        transform.localScale = new Vector3(cellSize - 0.03f, cellSize - 0.03f, 1f);
        lastWorldPosition = transform.position;
        lastGridPosition = gridPosition;
        initialized = true;
    }

    void OnDrawGizmos()
    {
        if (Application.isPlaying) return;
        Gizmos.color = new Color(0.2f, 0.24f, 0.3f, 0.85f);
        Vector3 size = new Vector3(transform.lossyScale.x * 0.88f, transform.lossyScale.y * 0.88f, 0.05f);
        Gizmos.DrawWireCube(transform.position, size);

    }
}