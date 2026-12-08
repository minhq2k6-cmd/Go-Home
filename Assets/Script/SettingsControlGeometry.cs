using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public class SettingsControlGeometry : MonoBehaviour
{
    public Slider slider;
    public Image pillImage;
    public RectTransform switchKnob;
    public bool switchOn = true;

    void OnEnable() { Apply(); }
    void LateUpdate() { Apply(); }

    public void SetSwitchState(bool enabled)
    {
        switchOn = enabled;
        Apply();
    }

    public void Apply()
    {
        var rect = (RectTransform)transform;
        float height = rect.rect.height;
        if (height <= .01f) return;
        if (pillImage != null && pillImage.sprite != null)
        {
            pillImage.type = Image.Type.Sliced;
            // Match corner radius to the control height instead of stretching the ends.
            float multiplier = (pillImage.sprite.border.y + pillImage.sprite.border.w) / height;
            if (Mathf.Abs(pillImage.pixelsPerUnitMultiplier - multiplier) > .001f)
                pillImage.pixelsPerUnitMultiplier = Mathf.Max(.01f, multiplier);
        }
        if (slider != null && slider.handleRect != null)
        {
            float diameter = height * 1.65f;
            var area = (RectTransform)slider.handleRect.parent;
            area.anchorMin = new Vector2(0,.5f);
            area.anchorMax = new Vector2(1,.5f);
            area.anchoredPosition = Vector2.zero;
            // Keep the entire circle inside the track at both ends, clear of the +/- artwork.
            area.sizeDelta = new Vector2(-diameter,diameter);
            slider.handleRect.sizeDelta = new Vector2(diameter,0);
            var image = slider.handleRect.GetComponent<Image>();
            if (image != null) { image.type = Image.Type.Simple; image.preserveAspect = true; }
        }
        if (switchKnob != null)
        {
            float diameter = height * .84f;
            float offset = Mathf.Max(0,(rect.rect.width - diameter)*.5f-height*.08f);
            switchKnob.anchorMin = switchKnob.anchorMax = new Vector2(.5f,.5f);
            switchKnob.sizeDelta = new Vector2(diameter,diameter);
            switchKnob.anchoredPosition = new Vector2(switchOn ? offset : -offset,0);
            var image = switchKnob.GetComponent<Image>();
            if(image!=null) { image.type=Image.Type.Simple; image.preserveAspect=true; }
        }
    }
}