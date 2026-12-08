using UnityEngine;
using UnityEngine.UI;

// Covers any screen ratio with a centered crop instead of stretching the background.
[ExecuteAlways]
public sealed class GoHomeCoverImage : MonoBehaviour
{
    [SerializeField] private RawImage image;
    public void Initialize(RawImage image) { this.image=image; Fit(); }
    private void OnRectTransformDimensionsChange() { Fit(); }
    private void Fit()
    {
        if(image==null || image.texture==null) return;
        Rect rect=image.rectTransform.rect;
        if(rect.width<=0 || rect.height<=0) return;
        float imageAspect=image.texture.width/(float)image.texture.height;
        float screenAspect=rect.width/rect.height;
        if(imageAspect>screenAspect)
        {
            float width=screenAspect/imageAspect;
            image.uvRect=new Rect((1-width)*.5f,0,width,1);
        }
        else
        {
            float height=imageAspect/screenAspect;
            image.uvRect=new Rect(0,(1-height)*.5f,1,height);
        }
    }
}

