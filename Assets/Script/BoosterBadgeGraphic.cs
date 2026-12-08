using UnityEngine;
using UnityEngine.UI;

// Smooth circular overlay with a white rim and a shaded face, independent of the icon.
public sealed class BoosterBadgeGraphic : MaskableGraphic
{
    private const int Segments = 80;
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        Vector2 center = rect.center;
        float radius = Mathf.Min(rect.width, rect.height) * .5f;
        Disc(vh, center + Vector2.down * radius * .075f, radius, new Color(0, 0, 0, .32f), false);
        Disc(vh, center, radius, new Color(.94f, .97f, 1f, color.a), false);
        Disc(vh, center, radius * .86f, color, true);
    }

    private static void Disc(VertexHelper vh, Vector2 center, float radius, Color tint, bool shaded)
    {
        int first = vh.currentVertCount;
        vh.AddVert(center, tint, Vector2.zero);
        for (int i = 0; i <= Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            Vector2 unit = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Color face = tint;
            if (shaded)
            {
                face = unit.y > 0f ? Color.Lerp(tint, Color.white, unit.y * .33f)
                    : Color.Lerp(tint, Color.black, -unit.y * .2f);
                face.a = tint.a;
            }
            vh.AddVert(center + unit * radius, face, Vector2.zero);
            if (i > 0) vh.AddTriangle(first, first + i, first + i + 1);
        }
    }
}
