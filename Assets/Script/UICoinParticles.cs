using UnityEngine;
using UnityEngine.UI;

// Draw actual ParticleSystem particles through Canvas, including overlay canvases.
// A regular ParticleSystemRenderer would otherwise render behind overlay UI.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class UICoinParticles : MaskableGraphic
{
    private ParticleSystem source;
    private Texture atlas;
    private Rect uv;
    private readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[32];
    public override Texture mainTexture => atlas != null ? atlas : Texture2D.whiteTexture;

    public void Configure(ParticleSystem system, Texture texture, Rect crop)
    { source = system; atlas = texture; uv = crop; raycastTarget = false; SetAllDirty(); }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (source == null) return;
        int count = source.GetParticles(particles);
        for (int i = 0; i < count; i++)
        {
            var p = particles[i];
            if (p.remainingLifetime <= 0 || p.startColor.a == 0) continue;
            float radians = p.rotation * Mathf.Deg2Rad;
            float half = p.startSize * .5f;
            // The changing width gives the coin a small spinning motion.
            float sx = half * (.35f + .65f * Mathf.Abs(Mathf.Cos(radians)));
            Vector2 x = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * sx;
            Vector2 y = new Vector2(-Mathf.Sin(radians), Mathf.Cos(radians)) * half;
            Vector2 center = p.position;
            int start = vh.currentVertCount;
            vh.AddVert(center-x-y, p.startColor, new Vector2(uv.xMin,uv.yMin));
            vh.AddVert(center-x+y, p.startColor, new Vector2(uv.xMin,uv.yMax));
            vh.AddVert(center+x+y, p.startColor, new Vector2(uv.xMax,uv.yMax));
            vh.AddVert(center+x-y, p.startColor, new Vector2(uv.xMax,uv.yMin));
            vh.AddTriangle(start,start+1,start+2); vh.AddTriangle(start+2,start+3,start);
        }
    }
}
