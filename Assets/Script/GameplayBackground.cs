using UnityEngine;

// Uses a saved SpriteRenderer; never creates or destroys scene artwork.
[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public sealed class GameplayBackground : MonoBehaviour
{
    public SpriteRenderer backgroundRenderer;
    public bool fitToScreen = true;
    private Camera targetCamera;
    private float previousAspect = -1f;
    private float previousSize = -1f;
    private Sprite previousSprite;

    void OnEnable()
    {
        targetCamera = GetComponent<Camera>();
        previousAspect = previousSize = -1f;
        FitToScreen();
    }

    void OnValidate()
    {
        targetCamera = GetComponent<Camera>();
        previousAspect = previousSize = -1f;
        FitToScreen();
    }

    void LateUpdate() { if (fitToScreen) FitToScreen(); }

    private void FitToScreen()
    {
        if (!fitToScreen || backgroundRenderer == null || backgroundRenderer.sprite == null ||
            targetCamera == null || !targetCamera.orthographic) return;
        float aspect = targetCamera.aspect;
        float size = targetCamera.orthographicSize;
        Sprite sprite = backgroundRenderer.sprite;
        if (Mathf.Approximately(previousAspect, aspect) && Mathf.Approximately(previousSize, size) && previousSprite == sprite) return;
        previousAspect = aspect; previousSize = size; previousSprite = sprite;
        Vector2 dimensions = sprite.bounds.size;
        if (dimensions.x <= 0 || dimensions.y <= 0) return;
        float scale = Mathf.Max(size * 2f * aspect / dimensions.x, size * 2f / dimensions.y);
        backgroundRenderer.transform.localScale = new Vector3(scale,scale,1f);
    }
}