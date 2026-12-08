using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Unity 6, desktop, one gameplay camera on display 0.
// Runtime wrappers keep the saved Canvas objects and their child paths intact.
[DisallowMultipleComponent, DefaultExecutionOrder(32000)]
public sealed class GoHomeFixedViewport : MonoBehaviour
{
    public Vector2 referenceResolution = new Vector2(400f, 800f);
    public Camera gameCamera;
    public bool autoFindCanvases = true;
    [Tooltip("Root screen-space canvases only, if automatic discovery is disabled.")]
    public Canvas[] canvases;
    [Tooltip("Optional: InGameUICanvas. Otherwise resolved from GoHomeUIScreenManager.")]
    public Canvas gameplayCanvas;

    private sealed class CanvasState
    {
        public Canvas canvas, wrapper;
        public Transform parent;
        public int sibling;
        public Vector2 anchorMin, anchorMax, pivot, sizeDelta;
        public Vector3 position, scale;
        public Quaternion rotation;
        public RenderMode mode;
        public Camera camera;
        public float planeDistance, scaleFactor, referencePixelsPerUnit;
        public bool overrideSorting;
        public int sortingOrder, sortingLayer;
        public CanvasScaler scaler;
        public bool scalerEnabled;
    }

    private readonly List<CanvasState> states = new List<CanvasState>();
    private readonly HashSet<int> generated = new HashSet<int>();
    private readonly RectTransform[] bars = new RectTransform[4];
    private Canvas barsCanvas;
    private Camera capturedCamera;
    private Rect originalCameraRect;
    private float originalCameraAspect;
    private float nextScan;
    private static GoHomeFixedViewport active;

    private void OnEnable()
    {
        if (active != null && active != this)
        {
            Debug.LogWarning("Only one GoHomeFixedViewport should be enabled.", this);
            enabled = false;
            return;
        }
        active = this;
        BuildBars();
        Refresh(true);
    }

    private void Start() { Refresh(true); }
    private void LateUpdate() { Refresh(false); }

    private void Refresh(bool scanNow)
    {
        if (Screen.width < 1 || Screen.height < 1) return;
        if (gameCamera == null) gameCamera = Camera.main;
        if (gameCamera != capturedCamera)
        {
            RestoreCamera();
            if (gameCamera != null && gameCamera.targetTexture == null && gameCamera.targetDisplay == 0)
            {
                capturedCamera = gameCamera;
                originalCameraRect = gameCamera.rect;
                originalCameraAspect = gameCamera.aspect;
            }
        }
        if (scanNow || Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + .25f;
            ScanCanvases();
        }

        float rw = Mathf.Max(1f, referenceResolution.x);
        float rh = Mathf.Max(1f, referenceResolution.y);
        float scale = Mathf.Min(Screen.width / rw, Screen.height / rh);
        float vw = rw * scale, vh = rh * scale;
        float x = (Screen.width - vw) * .5f, y = (Screen.height - vh) * .5f;
        if (capturedCamera != null)
        {
            capturedCamera.rect = new Rect(x / Screen.width, y / Screen.height,
                vw / Screen.width, vh / Screen.height);
            capturedCamera.aspect = rw / rh;
        }

        bool changed = scanNow;
        foreach (CanvasState s in states)
        {
            if (s.canvas == null || s.wrapper == null) continue;
            float ppu;
            float uiScale = CanvasScale(s, vw, vh, rw, out ppu);
            // Gameplay has a confirmed 400x800 design. It must not follow window pixels.
            if (s.canvas == gameplayCanvas) uiScale = scale;
            if (s.scaler != null && s.scaler.enabled) s.scaler.enabled = false;
            if (!Mathf.Approximately(s.wrapper.scaleFactor, uiScale)) changed = true;
            s.wrapper.scaleFactor = uiScale;
            s.wrapper.referencePixelsPerUnit = ppu;
            RectTransform rect = (RectTransform)s.canvas.transform;
            Vector2 size = new Vector2(vw / uiScale, vh / uiScale);
            if ((rect.sizeDelta - size).sqrMagnitude > .0001f) changed = true;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition3D = Vector3.zero;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            rect.sizeDelta = size;
        }
        SetBar(0, 0, 0, x, Screen.height);
        SetBar(1, x + vw, 0, Screen.width - x - vw, Screen.height);
        SetBar(2, x, 0, vw, y);
        SetBar(3, x, y + vh, vw, Screen.height - y - vh);
        if (changed) Canvas.ForceUpdateCanvases();
    }

    private void ScanCanvases()
    {
        if (gameplayCanvas == null)
        {
            var manager = Object.FindFirstObjectByType<GoHomeUIScreenManager>(FindObjectsInactive.Include);
            if (manager != null && manager.InGameUICanvas != null)
                gameplayCanvas = manager.InGameUICanvas.GetComponent<Canvas>();
        }
        Canvas[] found = autoFindCanvases
            ? Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            : canvases;
        if (found == null) return;
        foreach (Canvas c in found)
        {
            if (c == null || generated.Contains(c.GetInstanceID()) || !c.isRootCanvas ||
                c.targetDisplay != 0 || c.renderMode == RenderMode.WorldSpace ||
                c.gameObject.scene != gameObject.scene) continue;
            bool tracked = false;
            foreach (CanvasState state in states) if (state.canvas == c) { tracked = true; break; }
            if (tracked) continue;
            RectTransform rect = (RectTransform)c.transform;
            CanvasScaler scaler = c.GetComponent<CanvasScaler>();
            var s = new CanvasState
            {
                canvas = c,
                parent = rect.parent,
                sibling = rect.GetSiblingIndex(),
                anchorMin = rect.anchorMin,
                anchorMax = rect.anchorMax,
                pivot = rect.pivot,
                sizeDelta = rect.sizeDelta,
                position = rect.anchoredPosition3D,
                scale = rect.localScale,
                rotation = rect.localRotation,
                mode = c.renderMode,
                camera = c.worldCamera,
                planeDistance = c.planeDistance,
                scaleFactor = c.scaleFactor,
                referencePixelsPerUnit = c.referencePixelsPerUnit,
                overrideSorting = c.overrideSorting,
                sortingOrder = c.sortingOrder,
                sortingLayer = c.sortingLayerID,
                scaler = scaler,
                scalerEnabled = scaler != null && scaler.enabled
            };
            if (scaler != null) scaler.enabled = false;
            GameObject go = new GameObject("Viewport_" + c.name, typeof(RectTransform), typeof(Canvas));
            go.layer = c.gameObject.layer;
            go.transform.SetParent(s.parent, false);
            go.transform.SetSiblingIndex(s.sibling);
            s.wrapper = go.GetComponent<Canvas>();
            generated.Add(s.wrapper.GetInstanceID());
            s.wrapper.renderMode = RenderMode.ScreenSpaceOverlay;
            s.wrapper.sortingLayerID = s.sortingLayer;
            s.wrapper.sortingOrder = s.sortingOrder;
            c.transform.SetParent(go.transform, false);
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.overrideSorting = true;
            c.sortingLayerID = s.sortingLayer;
            c.sortingOrder = s.sortingOrder;
            states.Add(s);
        }
    }

    private void BuildBars()
    {
        GameObject go = new GameObject("FixedViewport_BlackBars", typeof(RectTransform),
            typeof(Canvas), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        barsCanvas = go.GetComponent<Canvas>();
        generated.Add(barsCanvas.GetInstanceID());
        barsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        int highest = int.MinValue;
        foreach (SortingLayer layer in SortingLayer.layers)
            if (layer.value > highest) { highest = layer.value; barsCanvas.sortingLayerID = layer.id; }
        barsCanvas.sortingOrder = 32767;
        for (int i = 0; i < bars.Length; i++)
        {
            GameObject bar = new GameObject(new[] { "Left", "Right", "Bottom", "Top" }[i],
                typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(go.transform, false);
            var image = bar.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = true;
            bars[i] = bar.GetComponent<RectTransform>();
            bars[i].anchorMin = bars[i].anchorMax = Vector2.zero;
            bars[i].pivot = Vector2.zero;
        }
    }

    private void SetBar(int index, float x, float y, float w, float h)
    {
        if (bars[index] == null) return;
        bars[index].gameObject.SetActive(w > .01f && h > .01f);
        bars[index].anchoredPosition = new Vector2(x, y);
        bars[index].sizeDelta = new Vector2(Mathf.Max(0, w), Mathf.Max(0, h));
    }

    private void RestoreCamera()
    {
        if (capturedCamera == null) return;
        capturedCamera.rect = originalCameraRect;
        capturedCamera.aspect = originalCameraAspect;
        capturedCamera = null;
    }

    private void OnDisable()
    {
        if (active != this) return;
        active = null;
        foreach (CanvasState s in states)
        {
            if (s.canvas != null)
            {
                Canvas c = s.canvas;
                RectTransform rect = (RectTransform)c.transform;
                rect.SetParent(s.parent, false);
                rect.SetSiblingIndex(s.sibling);
                rect.anchorMin = s.anchorMin; rect.anchorMax = s.anchorMax; rect.pivot = s.pivot;
                rect.sizeDelta = s.sizeDelta; rect.anchoredPosition3D = s.position;
                rect.localScale = s.scale; rect.localRotation = s.rotation;
                c.renderMode = s.mode; c.worldCamera = s.camera; c.planeDistance = s.planeDistance;
                c.overrideSorting = s.overrideSorting;
                c.sortingLayerID = s.sortingLayer; c.sortingOrder = s.sortingOrder;
                c.scaleFactor = s.scaleFactor; c.referencePixelsPerUnit = s.referencePixelsPerUnit;
                if (s.scaler != null) s.scaler.enabled = s.scalerEnabled;
            }
            if (s.wrapper != null)
            {
                s.wrapper.gameObject.SetActive(false);
                Destroy(s.wrapper.gameObject);
            }
        }
        states.Clear();
        RestoreCamera();
        if (barsCanvas != null)
        {
            barsCanvas.gameObject.SetActive(false);
            Destroy(barsCanvas.gameObject);
        }
        barsCanvas = null;
    }
    private static float CanvasScale(CanvasState state, float pixelWidth, float pixelHeight,
        float referenceWidth, out float pixelsPerUnit)
    {
        CanvasScaler scaler = state.scaler;
        pixelsPerUnit = state.referencePixelsPerUnit;
        if (scaler == null || !state.scalerEnabled)
            return Mathf.Max(.0001f, state.scaleFactor * pixelWidth / referenceWidth);

        pixelsPerUnit = scaler.referencePixelsPerUnit;
        switch (scaler.uiScaleMode)
        {
            case CanvasScaler.ScaleMode.ScaleWithScreenSize:
                {
                    Vector2 design = scaler.referenceResolution;
                    float sx = pixelWidth / Mathf.Max(1f, design.x);
                    float sy = pixelHeight / Mathf.Max(1f, design.y);
                    switch (scaler.screenMatchMode)
                    {
                        case CanvasScaler.ScreenMatchMode.Expand:
                            return Mathf.Max(.0001f, Mathf.Min(sx, sy));
                        case CanvasScaler.ScreenMatchMode.Shrink:
                            return Mathf.Max(.0001f, Mathf.Max(sx, sy));
                        default:
                            return Mathf.Max(.0001f, Mathf.Pow(2f, Mathf.Lerp(
                                Mathf.Log(sx, 2f), Mathf.Log(sy, 2f), scaler.matchWidthOrHeight)));
                    }
                }
            case CanvasScaler.ScaleMode.ConstantPhysicalSize:
                {
                    float dpi = Screen.dpi > 0f ? Screen.dpi : scaler.fallbackScreenDPI;
                    float units = 1f;
                    switch (scaler.physicalUnit)
                    {
                        case CanvasScaler.Unit.Centimeters: units = 2.54f; break;
                        case CanvasScaler.Unit.Millimeters: units = 25.4f; break;
                        case CanvasScaler.Unit.Points: units = 72f; break;
                        case CanvasScaler.Unit.Picas: units = 6f; break;
                    }
                    pixelsPerUnit = scaler.referencePixelsPerUnit * units /
                        Mathf.Max(1f, scaler.defaultSpriteDPI);
                    return Mathf.Max(.0001f, dpi / units);
                }
            default:
                return Mathf.Max(.0001f, scaler.scaleFactor * pixelWidth / referenceWidth);
        }
    }

}
