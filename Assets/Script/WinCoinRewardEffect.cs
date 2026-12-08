using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Credits are persisted before Play. This component only presents that reward.
public sealed class WinCoinRewardEffect : MonoBehaviour
{
    [Header("Coin reward animation")]
    [Min(0)] public float revealDelay = .35f;
    [Min(.2f)] public float flightSeconds = .95f;
    [Min(0)] public float emissionSpacing = .12f;
    [Range(.02f, .25f)] public float bounceAmount = .12f;
    public Vector2 burstOrigin = new Vector2(.5f, .225f);
    [Header("Âm thanh thưởng xu")]
    public AudioClip coinBurstSound;
    public AudioClip coinCollectSound;
    [Range(0f, 1f)] public float coinBurstVolume = .65f;
    [Range(0f, 1f)] public float coinCollectVolume = .5f;
    private SFXManager coinSfxManager;
    private bool burstSoundPlayed;

    private RectTransform card, coinBar;
    private Image background;
    private Material originalMaterial, backgroundMaterial, barMaterial, experienceMaterial;
    private TMP_Text balanceLabel, rewardLabel, experienceLabel, experienceRewardLabel;
    private int experienceStart, experienceTarget;
    private bool experiencePlaying;
    private ParticleSystem system;
    private UICoinParticles graphic;
    private readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[32];
    private readonly Vector2[] bursts = new Vector2[32];
    private readonly bool[] received = new bool[32];
    private int reward, count, displayedBalance, receivedValue;
    private float began, lastArrival = -100;
    private bool playing;
    private Vector3 baseScale = Vector3.one;

    public void Play(RectTransform resultCard, int amount, int experienceAmount = 0)
    {
        if (resultCard == null) return;
        if (card == null) Build(resultCard);
        if (balanceLabel == null || system == null) return;
        StopVisuals();
        burstSoundPlayed = false;
        began = Time.unscaledTime;
        experienceTarget = ExperienceWallet.Balance;
        experienceStart = Mathf.Max(0, experienceTarget - Mathf.Max(0, experienceAmount));
        experiencePlaying = experienceAmount > 0;
        SetExperience(experienceStart);
        if (experienceRewardLabel != null) experienceRewardLabel.text = experienceAmount > 0 ? "+" + experienceAmount + " EXP" : "";
        reward = Mathf.Max(0, amount);
        displayedBalance = Mathf.Max(0, CoinWallet.Balance - reward);
        balanceLabel.text = displayedBalance.ToString();
        rewardLabel.text = reward > 0 ? "+" + reward : "";
        if (reward == 0) { balanceLabel.text = CoinWallet.Balance.ToString(); return; }
        Canvas.ForceUpdateCanvases();
        count = Mathf.Min(reward, 24);
        receivedValue = 0;
        began = Time.unscaledTime;
        lastArrival = -100;
        Vector2 origin = Point(burstOrigin);
        system.Play();
        for (int i = 0; i < count; i++)
        {
            received[i] = false;
            float angle = (95f + i * 137.508f) * Mathf.Deg2Rad;
            bursts[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * card.rect.width * (.09f + .018f * (i % 3));
            var emit = new ParticleSystem.EmitParams
            {
                position = origin,
                velocity = Vector3.zero,
                startLifetime = 10,
                startSize = card.rect.width * .068f,
                startColor = new Color32(255, 255, 255, 0),
                randomSeed = (uint)(i + 1)
            };
            system.Emit(emit, 1);
        }
        // We steer particle positions ourselves for exact UI arrivals. The paused
        // system retains its particles while Update uses the unscaled clock.
        system.Pause();
        playing = true;
        graphic.SetVerticesDirty();
    }

    private void Build(RectTransform resultCard)
    {
        card = resultCard;
        background = card.GetComponent<Image>();
        if (background == null || background.sprite == null) return;
        originalMaterial = background.material;
        backgroundMaterial = new Material(originalMaterial) { name = "Victory live wallet" };
        backgroundMaterial.SetFloat("_HideCoinBalance", 1);
        background.material = backgroundMaterial;
        coinBar = Rect("LiveCoinBar", card, new Vector2(.240f, .372f), new Vector2(.715f, .492f));
        baseScale = coinBar.localScale;
        var art = coinBar.gameObject.AddComponent<RawImage>();
        art.texture = background.sprite.texture;
        art.uvRect = new Rect(.240f, .372f, .475f, .120f);
        barMaterial = new Material(originalMaterial) { name = "Victory independent coin bar" };
        barMaterial.SetFloat("_Layer", 2);
        art.material = barMaterial; art.raycastTarget = false;
        var menu = Object.FindFirstObjectByType<GoHomeUIScreenManager>();
        TMP_Text sample = menu != null && menu.MenuController != null
            ? menu.MenuController.GetComponent<GoHomeMenuView>()?.CoinLabel : null;
        balanceLabel = Label("Balance", coinBar,
            new Vector2((.385f - .240f) / .475f, (.395f - .372f) / .120f),
            new Vector2((.630f - .240f) / .475f, (.454f - .372f) / .120f), sample);
        balanceLabel.color = Color.white;
        rewardLabel = Label("WinReward", card, new Vector2(.36f, .198f), new Vector2(.64f, .235f), sample);
        rewardLabel.color = new Color(1f, .78f, .10f);
        var experienceBar = Rect("LiveExperienceBar", card, new Vector2(.343f, .283f), new Vector2(.750f, .356f));
        var experienceArt = experienceBar.gameObject.AddComponent<RawImage>();
        experienceArt.texture = background.sprite.texture;
        experienceArt.uvRect = new Rect(.343f, .283f, .407f, .073f);
        experienceMaterial = new Material(originalMaterial) { name = "Victory live experience bar" };
        experienceMaterial.SetFloat("_Layer", 3);
        experienceArt.material = experienceMaterial; experienceArt.raycastTarget = false;
        experienceLabel = Label("Experience", card, new Vector2(.409f, .296f), new Vector2(.670f, .345f), sample);
        experienceLabel.color = Color.white;
        experienceRewardLabel = Label("ExperienceReward", card, new Vector2(.375f, .245f), new Vector2(.665f, .278f), sample);
        experienceRewardLabel.color = new Color(.35f, .65f, .08f);
        experienceRewardLabel.fontSizeMax = 32;
        var layer = Rect("RewardCoinParticles", card, Vector2.zero, Vector2.one);
        layer.pivot = new Vector2(.5f, .5f);
        graphic = layer.gameObject.AddComponent<UICoinParticles>();
        var particleObject = new GameObject("CoinParticleSystem", typeof(ParticleSystem));
        particleObject.transform.SetParent(layer, false);
        system = particleObject.GetComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false; main.loop = false; main.maxParticles = 32;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.useUnscaledTime = true; main.startSpeed = 0;
        var emission = system.emission; emission.enabled = false;
        var shape = system.shape; shape.enabled = false;
        system.GetComponent<ParticleSystemRenderer>().enabled = false;
        // The isolated dollar coin in the existing menu atlas; no new art dependency.
        graphic.Configure(system, Resources.Load<Texture2D>("GoHomeMenu/MenuAtlas"),
            new Rect(365f / 1086f, (1448f - 1067f) / 1448f, 344f / 1086f, 344f / 1448f));
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.layer = parent.gameObject.layer;
        var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
    private static TMP_Text Label(string name, Transform parent, Vector2 min, Vector2 max, TMP_Text sample)
    {
        var text = Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        if (sample != null) { text.font = sample.font; text.fontSharedMaterial = sample.fontSharedMaterial; }
        else text.font = TMP_Settings.defaultFontAsset;
        text.enableAutoSizing = true; text.fontSizeMin = 8; text.fontSizeMax = 42;
        text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
        return text;
    }
    private void SetExperience(int value)
    {
        if (experienceLabel != null) experienceLabel.text = value + "/" + ExperienceWallet.Goal;
        if (experienceMaterial != null) experienceMaterial.SetFloat("_ExperienceFraction",
            Mathf.Clamp01(value / (float)ExperienceWallet.Goal));
    }
    private void UpdateExperience(float now)
    {
        if (!experiencePlaying) return;
        float t = Mathf.Clamp01((now - began - revealDelay) / Mathf.Max(.2f, flightSeconds));
        float eased = 1f - (1f - t) * (1f - t);
        SetExperience((int)System.Math.Round(experienceStart + (double)(experienceTarget - experienceStart) * eased));
        if (t >= 1)
        {
            experiencePlaying = false;
            SetExperience(experienceTarget);
            if (experienceRewardLabel != null) experienceRewardLabel.text = "";
        }
    }
    private Vector2 Point(Vector2 normalized) => new Vector2(
        card.rect.xMin + normalized.x * card.rect.width, card.rect.yMin + normalized.y * card.rect.height);

    private void Update()
    {
        if (card == null || coinBar == null) return;
        float now = Time.unscaledTime;
        UpdateExperience(now);
        float pulse = now - lastArrival;
        coinBar.localScale = baseScale * (pulse < .45f ? 1f + bounceAmount * Mathf.Exp(-pulse * 9f) * Mathf.Sin(pulse * 32f) : 1f);
        if (!playing) return;
        // One burst sound when the first coin becomes visible.
        if (!burstSoundPlayed && now >= began + revealDelay)
        {
            burstSoundPlayed = true;
            PlayCoinSound(ref coinBurstSound, "Sound/CoinBurst", coinBurstVolume);
        }
        int live = system.GetParticles(particles);
        int arrived = 0;
        Vector2 origin = Point(burstOrigin);
        // The coin icon's centre follows the bouncing bar.
        Vector3 icon = coinBar.TransformPoint(new Vector3(coinBar.rect.xMin + coinBar.rect.width * (.302f - .240f) / .475f,
            coinBar.rect.yMin + coinBar.rect.height * (.427f - .372f) / .120f, 0));
        Vector2 target = card.InverseTransformPoint(icon);
        for (int i = 0; i < live; i++)
        {
            int id = (int)particles[i].randomSeed - 1;
            if (id < 0 || id >= count) continue;
            float elapsed = now - began - revealDelay - id * emissionSpacing;
            if (received[id]) { particles[i].remainingLifetime = 0; continue; }
            if (elapsed < 0) { particles[i].startColor = new Color32(255, 255, 255, 0); continue; }
            float t = Mathf.Clamp01(elapsed / Mathf.Max(.2f, flightSeconds));
            particles[i].startColor = Color.white;
            particles[i].rotation = elapsed * 300f + id * 47f;
            Vector2 burst = origin + bursts[id];
            if (t < .25f)
                particles[i].position = Vector2.Lerp(origin, burst, 1f - Mathf.Pow(1f - t / .25f, 2));
            else
            {
                float travel = (t - .25f) / .75f; travel *= travel;
                Vector2 control = burst + Vector2.up * card.rect.height * .15f;
                particles[i].position = (1 - travel) * (1 - travel) * burst + 2 * (1 - travel) * travel * control + travel * travel * target;
            }
            if (t >= 1)
            {
                received[id] = true; particles[i].remainingLifetime = 0;
                int credit = reward / count + (id < reward % count ? 1 : 0);
                displayedBalance += credit; receivedValue += credit; arrived++;
            }
        }
        system.SetParticles(particles, live);
        if (arrived > 0)
        {
            balanceLabel.text = displayedBalance.ToString();
            lastArrival = now;
            // Follow actual arrivals, not a separate looping sound.
            // Arrivals in the same frame share one sound to avoid a loud stack.
            PlayCoinSound(ref coinCollectSound, "Sound/CoinCollect", coinCollectVolume);
        }
        graphic.SetVerticesDirty();
        if (receivedValue >= reward)
        {
            playing = false; balanceLabel.text = CoinWallet.Balance.ToString(); rewardLabel.text = "";
            system.Clear(); graphic.SetVerticesDirty();
        }
    }

    private void PlayCoinSound(ref AudioClip clip, string resourcePath, float volume)
    {
        if (clip == null)
            clip = Resources.Load<AudioClip>(resourcePath);
        if (clip == null) return;

        if (coinSfxManager == null)
            coinSfxManager = Object.FindFirstObjectByType<SFXManager>();
        if (coinSfxManager == null || coinSfxManager.sfxSource == null) return;

        // Keep the game's existing SFX volume and mute settings.
        coinSfxManager.sfxSource.PlayOneShot(clip, volume);
    }

    private void StopVisuals()
    {
        playing = false;
        experiencePlaying = false;
        SetExperience(ExperienceWallet.Balance);
        if (experienceRewardLabel != null) experienceRewardLabel.text = "";
        if (system != null) system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (coinBar != null) coinBar.localScale = baseScale;
        if (balanceLabel != null) balanceLabel.text = CoinWallet.Balance.ToString();
        if (rewardLabel != null) rewardLabel.text = "";
        if (graphic != null) graphic.SetVerticesDirty();
    }
    private void OnDisable() { StopVisuals(); }
    private static void ReleaseMaterial(Material material)
    {
        if (material == null) return;
        if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
    }
    private void OnDestroy()
    {
        if (background != null && background.material == backgroundMaterial) background.material = originalMaterial;
        ReleaseMaterial(backgroundMaterial);
        ReleaseMaterial(barMaterial);
        ReleaseMaterial(experienceMaterial);
    }
}
