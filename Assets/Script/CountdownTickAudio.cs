using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class CountdownTickAudio : MonoBehaviour
{
    public GameTimer timer;
    public AudioSource tickSource;
    public AudioSource soundSettingsSource;
    private bool applicationPaused;

    public static bool ShouldPlay(double remaining, bool gameOver, bool paused)
    {
        return !gameOver && !paused && remaining > 0d && remaining <= 10d;
    }

    void Update()
    {
        UpdatePlayback();
    }

    private void UpdatePlayback()
    {
        if (tickSource == null) return;
        if (soundSettingsSource != null)
        {
            tickSource.volume = soundSettingsSource.volume;
            tickSource.mute = soundSettingsSource.mute;
        }
        bool shouldPlay = timer != null && tickSource.clip != null &&
            ShouldPlay(timer.RemainingSeconds, timer.IsGameOver, applicationPaused || Time.timeScale <= 0f || timer.IsTimeFrozen);
        if (shouldPlay)
        {
            if (!tickSource.isPlaying) tickSource.Play();
        }
        else if (tickSource.isPlaying) tickSource.Stop();
    }

    void OnApplicationPause(bool paused)
    {
        applicationPaused = paused;
        if (paused && tickSource != null) tickSource.Stop();
    }

    void OnDisable()
    {
        if (tickSource != null) tickSource.Stop();
    }
}