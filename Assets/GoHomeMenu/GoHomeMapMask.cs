using UnityEngine;
using UnityEngine.UI;

// A stencil boundary follows the ribbon's actual lower alpha edge, rather than a flat rectangle.
[ExecuteAlways]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class GoHomeMapMask : MaskableGraphic, ICanvasRaycastFilter
{
    [SerializeField] private RectTransform logo;
    [SerializeField] private float[] lowerEdge = new float[0];
    [SerializeField, Range(0f, 8f)] private float overlap = 2f;
    private Matrix4x4 lastLogoMatrix;
    private Matrix4x4 lastViewportMatrix;
    private Rect lastLogoRect;
    private readonly Vector3[] corners = new Vector3[4];

    public void Configure(Image ribbon)
    {
        logo = ribbon.rectTransform;
        Texture2D texture = ribbon.sprite != null ? ribbon.sprite.texture : null;
        // The standalone ribbon is readable in the Editor so the outline can be baked into the scene.
        if (texture == null || !texture.isReadable) { lowerEdge = new float[0]; return; }
        Rect spriteRect = ribbon.sprite.rect;
        const int samples = 129;
        lowerEdge = new float[samples];
        Color32[] pixels = texture.GetPixels32();
        for (int n = 0; n < samples; n++)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt(spriteRect.x + n * (spriteRect.width - 1) / (samples - 1)), 0, texture.width - 1);
            int bottom = Mathf.RoundToInt(spriteRect.y);
            int top = Mathf.Min(texture.height, Mathf.CeilToInt(spriteRect.yMax));
            int y = bottom;
            while (y < top && pixels[y * texture.width + x].a < 96) y++;
            lowerEdge[n] = y < top ? (y - spriteRect.y) / spriteRect.height : 0f;
        }
        color = Color.white;
        SetVerticesDirty();
    }

    private void Update()
    {
        if (logo == null) return;
        if (lastLogoMatrix != logo.localToWorldMatrix || lastViewportMatrix != transform.worldToLocalMatrix
            || lastLogoRect != logo.rect)
        {
            lastLogoMatrix = logo.localToWorldMatrix;
            lastViewportMatrix = transform.worldToLocalMatrix;
            lastLogoRect = logo.rect;
            SetVerticesDirty();
        }
    }

    private float TopAt(float x)
    {
        Rect rect = rectTransform.rect;
        if (logo == null || lowerEdge.Length < 2) return rect.yMax;
        logo.GetWorldCorners(corners);
        Vector3 left = transform.InverseTransformPoint(corners[0]);
        Vector3 right = transform.InverseTransformPoint(corners[3]);
        Vector3 top = transform.InverseTransformPoint(corners[1]);
        float width = right.x - left.x;
        if (Mathf.Abs(width) < .001f) return rect.yMax;
        float normalized = (x - left.x) / width;
        float edge = 0f;
        if (normalized >= 0f && normalized <= 1f)
        {
            float index = normalized * (lowerEdge.Length - 1);
            int n = Mathf.Min(lowerEdge.Length - 2, Mathf.FloorToInt(index));
            edge = Mathf.Lerp(lowerEdge[n], lowerEdge[n + 1], index - n);
        }
        return Mathf.Clamp(left.y + edge * (top.y - left.y) + overlap, rect.yMin, rect.yMax);
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        Rect rect = rectTransform.rect;
        const int segments = 128;
        for (int n = 0; n <= segments; n++)
        {
            float x = Mathf.Lerp(rect.xMin, rect.xMax, n / (float)segments);
            helper.AddVert(new Vector3(x, rect.yMin), color, Vector2.zero);
            helper.AddVert(new Vector3(x, TopAt(x)), color, Vector2.one);
            if (n == 0) continue;
            int start = (n - 1) * 2;
            helper.AddTriangle(start, start + 1, start + 3);
            helper.AddTriangle(start, start + 3, start + 2);
        }
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 point)
            && point.y <= TopAt(point.x);
    }
}
