using UnityEngine;

public class SFXManager : MonoBehaviour
{
    [Header("Cài đặt Âm thanh")]
    public AudioSource sfxSource;
    public AudioClip placeSound;
    public AudioClip pickupSound;
    public AudioClip errorSound;

    [Header("Âm thanh Booster")]
    public AudioClip freezeSound;
    [Range(0f, 1f)] public float freezeSoundVolume = 1f;
    public AudioClip upgradeSound;
    [Range(0f, 1f)] public float upgradeSoundVolume = 1f;
    public AudioClip swapSound;
    [Range(0f, 1f)] public float swapSoundVolume = 1f;
    public AudioClip rotateSound;
    [Range(0f, 1f)] public float rotateSoundVolume = 1f;

    [Header("Âm thanh mở lớp che")]
    [SerializeField] private AudioClip twigBurstSound;
    [SerializeField, Range(0f, 1f)] private float twigBurstVolume = .65f;
    [SerializeField] private AudioClip leafBurstSound;
    [SerializeField, Range(0f, 1f)] private float leafBurstVolume = .65f;

    [Header("Âm thanh giao diện")]
    public AudioClip uiClickSound;
    [Range(0f, 1f)] public float uiClickVolume = .5f;

    void OnEnable()
    {
        TimeBooster.OnFreezeActivated += PlayFreezeSound;
        UpgradeBooster.OnUpgradeStarted += PlayUpgradeSound;
        SwapBooster.OnSwapStarted += PlaySwapSound;
        RotateBooster.OnRotateStarted += PlayRotateSound;
        SecretCard.OnTwigsReleased += PlayTwigBurstSound;
        SecretCard.OnLeavesReleased += PlayLeafBurstSound;

        DraggableBlock.OnBlockPlaced += PlayPlaceSound;
        DraggableBlock.OnBlockPickedUp += PlayPickupSound;
        DraggableBlock.OnBlockPlaceFailed += PlayErrorSound;
    }

    void OnDisable()
    {
        TimeBooster.OnFreezeActivated -= PlayFreezeSound;
        UpgradeBooster.OnUpgradeStarted -= PlayUpgradeSound;
        SwapBooster.OnSwapStarted -= PlaySwapSound;
        RotateBooster.OnRotateStarted -= PlayRotateSound;
        SecretCard.OnTwigsReleased -= PlayTwigBurstSound;
        SecretCard.OnLeavesReleased -= PlayLeafBurstSound;

        DraggableBlock.OnBlockPlaced -= PlayPlaceSound;
        DraggableBlock.OnBlockPickedUp -= PlayPickupSound;
        DraggableBlock.OnBlockPlaceFailed -= PlayErrorSound;
    }

    public void PlayUIClick()
    {
        if (sfxSource == null || uiClickSound == null) return;

        if (UIClickAudio.Instance != null)
        {
            UIClickAudio.Instance.Play(
                uiClickSound,
                sfxSource.volume * uiClickVolume,
                sfxSource.mute
            );
        }
        else
        {
            sfxSource.PlayOneShot(uiClickSound, uiClickVolume);
        }
    }

    // Được gán vào sự kiện On Click của nút booster trong scene.
    public void PlayBoosterClick()
    {
        if (GameTimer.Instance != null && !GameTimer.Instance.CanInteract) return;

        PlaySound(pickupSound);
    }

    private void PlayFreezeSound()
    {
        PlaySound(freezeSound, freezeSoundVolume);
    }

    private void PlayUpgradeSound(GameObject upgradedBlock)
    {
        PlaySound(upgradeSound, upgradeSoundVolume);
    }

    private void PlaySwapSound()
    {
        PlaySound(swapSound, swapSoundVolume);
    }

    private void PlayRotateSound()
    {
        PlaySound(rotateSound, rotateSoundVolume);
    }

    private void PlayTwigBurstSound()
    {
        PlaySound(twigBurstSound, twigBurstVolume);
    }

    private void PlayLeafBurstSound()
    {
        PlaySound(leafBurstSound, leafBurstVolume);
    }

    private void PlayPlaceSound(GameObject placedBlock)
    {
        PlaySound(placeSound);
    }

    private void PlayPickupSound(GameObject pickedBlock)
    {
        PlaySound(pickupSound);
    }

    private void PlayErrorSound(GameObject block)
    {
        PlaySound(errorSound);
    }

    private void PlaySound(AudioClip clip, float volumeScale = 1f)
    {
        if (sfxSource == null || clip == null) return;

        sfxSource.PlayOneShot(clip, volumeScale);
    }
}
