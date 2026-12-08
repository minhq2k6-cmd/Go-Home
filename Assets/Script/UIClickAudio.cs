using UnityEngine;

// The saved UI source survives scene changes so restart clicks are not cut off.
[RequireComponent(typeof(AudioSource))]
public class UIClickAudio : MonoBehaviour
{
    public static UIClickAudio Instance { get; private set; }
    private AudioSource source;
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        source = GetComponent<AudioSource>();
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);
    }
    public void Play(AudioClip clip, float volume, bool muted)
    {
        if (clip == null || source == null) return;
        source.volume = volume;
        source.mute = muted;
        source.PlayOneShot(clip);
    }
    void OnDestroy() { if (Instance == this) Instance = null; }
}