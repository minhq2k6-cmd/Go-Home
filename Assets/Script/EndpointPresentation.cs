using UnityEngine;

// Artwork is saved in the endpoint prefabs; gameplay only updates its sorting.
[RequireComponent(typeof(PathBlock), typeof(SpriteRenderer))]
public class EndpointPresentation : MonoBehaviour
{
    [SerializeField] private SpriteRenderer artwork;
    [SerializeField] private SpriteRenderer shadow;
    private SpriteRenderer source;

    void Start()
    {
        source = GetComponent<SpriteRenderer>();
        var path = GetComponent<PathBlock>();
        if (!path.isStart && !path.isEnd) { enabled = false; return; }
        if (artwork != null) source.enabled = false;
        UpdateSorting();
    }

    void LateUpdate() { UpdateSorting(); }

    private void UpdateSorting()
    {
        if (source == null) source = GetComponent<SpriteRenderer>();
        if (artwork != null)
        {
            artwork.sortingLayerID = source.sortingLayerID;
            artwork.sortingOrder = source.sortingOrder + 3;
        }
        if (shadow != null)
        {
            shadow.sortingLayerID = source.sortingLayerID;
            shadow.sortingOrder = source.sortingOrder + 2;
        }
    }
}
