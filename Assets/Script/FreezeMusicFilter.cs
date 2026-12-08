using UnityEngine;

[DefaultExecutionOrder(200)]
public class FreezeMusicFilter : MonoBehaviour
{
    public GameTimer timer;
    public AudioLowPassFilter musicFilter;
    [Range(500f, 12000f)] public float frozenCutoff = 3500f;
    [Min(.05f)] public float transitionSeconds = .4f;
    private float normalCutoff, startCutoff, elapsed;
    private bool normalEnabled, wasFrozen, initialized;
    void Awake()
    {
        if (musicFilter == null) return;
        normalEnabled = musicFilter.enabled;
        normalCutoff = normalEnabled ? musicFilter.cutoffFrequency : 22000f;
        startCutoff = normalCutoff;
        elapsed = transitionSeconds;
        initialized = true;
    }
    void LateUpdate()
    {
        if (!initialized || musicFilter == null) return;
        bool frozen = timer != null && timer.IsTimeFrozen && !timer.IsGameOver;
        if (frozen != wasFrozen)
        {
            startCutoff = musicFilter.enabled ? musicFilter.cutoffFrequency : normalCutoff;
            elapsed = 0f;
            wasFrozen = frozen;
        }
        elapsed += Time.unscaledDeltaTime;
        musicFilter.cutoffFrequency = EvaluateCutoff(startCutoff, frozen ? frozenCutoff : normalCutoff, elapsed, transitionSeconds);
        musicFilter.enabled = frozen || elapsed < transitionSeconds || normalEnabled;
    }
    public static float EvaluateCutoff(float start, float target, float elapsed, float duration)
    {
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(.05f, duration)));
        return Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(10f,start)), Mathf.Log(Mathf.Max(10f,target)), t));
    }
    void OnDisable()
    {
        if (!initialized || musicFilter == null) return;
        musicFilter.cutoffFrequency = normalCutoff;
        musicFilter.enabled = normalEnabled;
    }
}