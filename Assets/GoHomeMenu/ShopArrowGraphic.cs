using UnityEngine;
using UnityEngine.UI;

// Independent white chevron with a warm outline; never cuts into the backdrop.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ShopArrowGraphic : MaskableGraphic
{
    public bool pointsLeft = true;
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        float direction = pointsLeft ? 1f : -1f;
        Vector2 center = r.center;
        float width = r.width * .27f, height = r.height * .30f;
        Vector2 a = center + new Vector2(direction * width * .55f, height);
        Vector2 b = center + new Vector2(-direction * width * .65f, 0);
        Vector2 c = center + new Vector2(direction * width * .55f, -height);
        float radius = Mathf.Min(r.width, r.height) * .14f;
        Stroke(vh, a + Vector2.down, b + Vector2.down, radius * 1.4f, new Color32(104, 42, 13, 255));
        Stroke(vh, b + Vector2.down, c + Vector2.down, radius * 1.4f, new Color32(104, 42, 13, 255));
        Stroke(vh, a, b, radius, color);
        Stroke(vh, b, c, radius, color);
    }
    private static void Stroke(VertexHelper vh, Vector2 a, Vector2 b, float radius, Color tint)
    {
        Vector2 normal = new Vector2(-(b - a).y, (b - a).x).normalized * radius;
        int start = vh.currentVertCount;
        vh.AddVert(a - normal, tint, Vector2.zero); vh.AddVert(a + normal, tint, Vector2.zero);
        vh.AddVert(b + normal, tint, Vector2.zero); vh.AddVert(b - normal, tint, Vector2.zero);
        vh.AddTriangle(start, start + 1, start + 2); vh.AddTriangle(start, start + 2, start + 3);
        Circle(vh, a, radius, tint); Circle(vh, b, radius, tint);
    }
    private static void Circle(VertexHelper vh, Vector2 p, float radius, Color tint)
    {
        int start = vh.currentVertCount;
        vh.AddVert(p, tint, Vector2.zero);
        for (int i = 0; i <= 40; i++)
        {
            float angle = i * Mathf.PI * 2f / 40;
            vh.AddVert(p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, tint, Vector2.zero);
            if (i > 0) vh.AddTriangle(start, start + i, start + i + 1);
        }
    }
}
