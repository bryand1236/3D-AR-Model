using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Central audio manager for the AR Wayang experience:
/// - Plays an authentic Javanese gamelan bronze chime when an AR card is recognized.
/// - Plays a tactile wooden percussion click when 3D buttons / language switches are tapped.
/// </summary>
[DisallowMultipleComponent]
public class ARAudioManager : MonoBehaviour
{
    private static ARAudioManager instance;
    public static ARAudioManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Object.FindAnyObjectByType<ARAudioManager>();
                if (instance == null)
                {
                    var go = new GameObject("ARAudioManager");
                    instance = go.AddComponent<ARAudioManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        if (instance == null && Object.FindAnyObjectByType<ARAudioManager>() == null)
        {
            var go = new GameObject("ARAudioManager");
            go.AddComponent<ARAudioManager>();
            DontDestroyOnLoad(go);
        }
    }

    [Header("Audio Clips")]
    [Tooltip("Gamelan chime played when a Wayang card is recognized.")]
    public AudioClip cardDiscoveryChime;

    [Tooltip("Wooden percussion click played on button tap / language switch.")]
    public AudioClip buttonClickSound;

    [Tooltip("Camera shutter sound played when taking an AR photo.")]
    public AudioClip cameraShutterSound;

    [Tooltip("Sound played when switching languages.")]
    public AudioClip languageSwitchSound;

    [Header("Volume Controls")]
    [Range(0f, 1f)] public float chimeVolume = 0.85f;
    [Range(0f, 1f)] public float clickVolume = 0.75f;
    [Range(0f, 1f)] public float shutterVolume = 0.85f;
    [Range(0f, 1f)] public float languageSwitchVolume = 0.85f;
    [Range(0f, 1f)] public float characterLoadVolume = 0.90f;
    [Range(0f, 1f)] public float combatLightHitVolume = 0.82f;
    [Range(0f, 1f)] public float combatHeavyHitVolume = 0.95f;
    [Range(0f, 1f)] public float combatWhooshVolume = 0.34f;

    private AudioSource audioSource;
    private readonly Dictionary<string, AudioClip> characterClipCache = new Dictionary<string, AudioClip>(System.StringComparer.OrdinalIgnoreCase);
    private AudioClip[] lightHitClips;
    private AudioClip[] heavyHitClips;
    private AudioClip[] whooshClips;
    private float lastChimeTime = -10f;
    private float lastLanguageChimeTime = -10f;
    private float lastCombatHitTime = -10f;
    private float lastCombatWhooshTime = -10f;
    private const float CHIME_COOLDOWN = 1.2f;
    private const float LANGUAGE_CHIME_COOLDOWN = 0.8f;
    private const float COMBAT_HIT_COOLDOWN = 0.055f;
    private const float COMBAT_WHOOSH_COOLDOWN = 0.09f;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        EnsureAudioSource();
        LoadClipsIfNeeded();
    }

    private void EnsureAudioSource()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // 2D clean audio
        audioSource.mute = false;
        audioSource.volume = 1f;
        audioSource.enabled = true;
    }

    private void LoadClipsIfNeeded()
    {
        if (cardDiscoveryChime == null)
        {
            cardDiscoveryChime = Resources.Load<AudioClip>("Audio/Gamelan_Chime");
        }

        if (buttonClickSound == null)
        {
            buttonClickSound = Resources.Load<AudioClip>("Audio/Wood_Click");
        }

        if (cameraShutterSound == null)
        {
            cameraShutterSound = Resources.Load<AudioClip>("Audio/Camera_Shutter");
        }

        if (languageSwitchSound == null)
        {
            languageSwitchSound = Resources.Load<AudioClip>("Audio/Language_Switch");
        }
    }

    private void PlayClip(AudioClip clip, float volume)
    {
        EnsureAudioSource();
        if (clip == null || audioSource == null) return;

        if (AudioListener.pause)
        {
            AudioListener.pause = false;
        }

        if (clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }

        audioSource.PlayOneShot(clip, volume);
    }

    /// <summary>
    /// Plays the authentic Javanese gamelan chime on card discovery.
    /// Includes cooldown to prevent audio spam when tracking rapidly updates.
    /// </summary>
    public void PlayCardDiscoveryChime()
    {
        if (Time.time - lastChimeTime < CHIME_COOLDOWN) return;
        lastChimeTime = Time.time;

        LoadClipsIfNeeded();
        PlayClip(cardDiscoveryChime, chimeVolume);
    }

    /// <summary>
    /// Plays the chime once when the user switches languages.
    /// Cooldown prevents double-fire when both the 3D button and 2D pill fire simultaneously.
    /// </summary>
    public void PlayLanguageSwitchChime()
    {
        if (Time.time - lastLanguageChimeTime < LANGUAGE_CHIME_COOLDOWN) return;
        lastLanguageChimeTime = Time.time;

        LoadClipsIfNeeded();
        if (languageSwitchSound != null)
        {
            PlayClip(languageSwitchSound, languageSwitchVolume);
        }
        else
        {
            PlayClip(cardDiscoveryChime, chimeVolume);
        }
    }

    /// <summary>
    /// Plays the tactile wooden percussion click when a 3D button is pressed.
    /// </summary>
    public void PlayButtonClick()
    {
        LoadClipsIfNeeded();
        PlayClip(buttonClickSound, clickVolume);
    }

    /// <summary>
    /// Plays the camera shutter sound when taking an AR photo.
    /// </summary>
    public void PlayCameraShutter()
    {
        LoadClipsIfNeeded();
        if (cameraShutterSound != null)
        {
            PlayClip(cameraShutterSound, shutterVolume);
        }
        else
        {
            PlayClip(buttonClickSound, clickVolume);
        }
    }

    /// <summary>
    /// Plays a character-specific sound effect when a Wayang 3D model finishes loading.
    /// Looks up Assets/Resources/Audio/Wayang/<characterName> (returns quietly if not yet added).
    /// </summary>
    public void PlayCharacterLoadSound(string characterName)
    {
        if (string.IsNullOrEmpty(characterName)) return;
        string key = characterName.Trim();

        if (!characterClipCache.TryGetValue(key, out AudioClip clip))
        {
            clip = Resources.Load<AudioClip>($"Audio/Wayang/{key}");
            characterClipCache[key] = clip;
        }

        if (clip != null)
        {
            PlayClip(clip, characterLoadVolume);
        }
    }

    /// <summary>
    /// Plays an explicitly assigned per-card load AudioClip.
    /// </summary>
    public void PlayCharacterClip(AudioClip clip)
    {
        if (clip != null)
        {
            PlayClip(clip, characterLoadVolume);
        }
    }

    /// <summary>
    /// Plays a layered Wayang Kulit combat impact sound when a punch lands on an opponent.
    /// Uses Resources/Audio/Wayang_Hit_Light or Wayang_Hit_Heavy if present, otherwise synthesizes
    /// pitched leather/wood puppet strike + punch thump variants (with heavy bronze ring on finishers).
    /// </summary>
    public void PlayPunchHit(bool isHeavy)
    {
        if (Time.unscaledTime - lastCombatHitTime < COMBAT_HIT_COOLDOWN) return;
        lastCombatHitTime = Time.unscaledTime;

        EnsureCombatClips();
        AudioClip[] bank = isHeavy ? heavyHitClips : lightHitClips;
        if (bank == null || bank.Length == 0) return;

        AudioClip chosen = bank[Random.Range(0, bank.Length)];
        PlayClip(chosen, isHeavy ? combatHeavyHitVolume : combatLightHitVolume);
    }

    /// <summary>
    /// Plays a subtle air-whoosh when a punch misses or is dodged by the opponent.
    /// </summary>
    public void PlayPunchWhoosh()
    {
        if (Time.unscaledTime - lastCombatWhooshTime < COMBAT_WHOOSH_COOLDOWN) return;
        lastCombatWhooshTime = Time.unscaledTime;

        EnsureCombatClips();
        if (whooshClips == null || whooshClips.Length == 0) return;

        AudioClip chosen = whooshClips[Random.Range(0, whooshClips.Length)];
        PlayClip(chosen, combatWhooshVolume);
    }

    private void EnsureCombatClips()
    {
        if (lightHitClips == null)
        {
            AudioClip customLight = Resources.Load<AudioClip>("Audio/Wayang_Hit_Light");
            lightHitClips = customLight != null
                ? new[] { customLight }
                : new[]
                {
                    SynthesizeHitClip("WayangHitLight_0", 0.14f, 0.94f, false, 101),
                    SynthesizeHitClip("WayangHitLight_1", 0.14f, 1.00f, false, 202),
                    SynthesizeHitClip("WayangHitLight_2", 0.14f, 1.07f, false, 303)
                };
        }

        if (heavyHitClips == null)
        {
            AudioClip customHeavy = Resources.Load<AudioClip>("Audio/Wayang_Hit_Heavy");
            heavyHitClips = customHeavy != null
                ? new[] { customHeavy }
                : new[]
                {
                    SynthesizeHitClip("WayangHitHeavy_0", 0.24f, 0.95f, true, 404),
                    SynthesizeHitClip("WayangHitHeavy_1", 0.24f, 1.02f, true, 505)
                };
        }

        if (whooshClips == null)
        {
            AudioClip customWhoosh = Resources.Load<AudioClip>("Audio/Wayang_Whoosh");
            whooshClips = customWhoosh != null
                ? new[] { customWhoosh }
                : new[]
                {
                    SynthesizeWhooshClip("WayangWhoosh_0", 0.10f, 0.95f, 606),
                    SynthesizeWhooshClip("WayangWhoosh_1", 0.10f, 1.08f, 707)
                };
        }
    }

    private static AudioClip SynthesizeHitClip(string clipName, float duration, float pitchMult, bool isHeavy, int seed)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
        float[] samples = new float[sampleCount];

        var rng = new System.Random(seed);
        float phaseBody = 0f;
        float phaseRing = 0f;
        float lpNoise = 0f;
        float hpPrevIn = 0f;
        float hpPrevOut = 0f;

        float startFreq = (isHeavy ? 145f : 175f) * pitchMult;
        float endFreq = (isHeavy ? 38f : 54f) * pitchMult;
        float ringFreq = 340f * pitchMult;
        float fadeSamples = 0.005f * sampleRate; // 5ms edge envelope to avoid clicks

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float norm = i / (float)sampleCount;

            // Pitch-swept low punch thump
            float bodyFreq = Mathf.Lerp(startFreq, endFreq, Mathf.Sqrt(norm));
            phaseBody += 2f * Mathf.PI * bodyFreq / sampleRate;
            float bodyEnv = Mathf.Exp(-t * (isHeavy ? 16f : 26f));
            float body = Mathf.Sin(phaseBody) * bodyEnv * (isHeavy ? 0.85f : 0.72f);

            // Crisp leather/wooden puppet slap (band-shaped transient noise)
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            hpPrevOut = 0.82f * (hpPrevOut + white - hpPrevIn);
            hpPrevIn = white;
            lpNoise = Mathf.Lerp(lpNoise, hpPrevOut, 0.35f);
            float slapEnv = Mathf.Exp(-t * (isHeavy ? 38f : 58f));
            float slap = lpNoise * slapEnv * (isHeavy ? 0.65f : 0.55f);

            // Subtle Javanese metallic bronze accent on heavy impacts
            float ring = 0f;
            if (isHeavy)
            {
                phaseRing += 2f * Mathf.PI * ringFreq / sampleRate;
                float ringEnv = Mathf.Exp(-t * 14f);
                ring = (Mathf.Sin(phaseRing) + 0.45f * Mathf.Sin(phaseRing * 1.5f)) * ringEnv * 0.16f;
            }

            float mixed = (float)System.Math.Tanh((body + slap + ring) * 1.25f);

            // 5ms fade-in/out
            float edge = 1f;
            if (i < fadeSamples) edge = i / fadeSamples;
            else if (i > sampleCount - fadeSamples) edge = (sampleCount - i) / fadeSamples;

            samples[i] = Mathf.Clamp(mixed * edge, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip SynthesizeWhooshClip(string clipName, float duration, float pitchMult, int seed)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
        float[] samples = new float[sampleCount];

        var rng = new System.Random(seed);
        float lp = 0f;
        float fadeSamples = 0.005f * sampleRate;

        for (int i = 0; i < sampleCount; i++)
        {
            float norm = i / (float)sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Swept lowpass filter cutoff for fast air whoosh
            float cutoffAlpha = Mathf.Lerp(0.28f * pitchMult, 0.06f * pitchMult, norm);
            lp = Mathf.Lerp(lp, white, Mathf.Clamp(cutoffAlpha, 0.02f, 0.5f));

            float arch = Mathf.Sin(norm * Mathf.PI);
            float edge = 1f;
            if (i < fadeSamples) edge = i / fadeSamples;
            else if (i > sampleCount - fadeSamples) edge = (sampleCount - i) / fadeSamples;

            samples[i] = Mathf.Clamp(lp * arch * 0.65f * edge, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
