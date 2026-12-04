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
    public static ARAudioManager ExistingInstance => instance;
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
                    if (Application.isPlaying) DontDestroyOnLoad(go);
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
            if (Application.isPlaying) DontDestroyOnLoad(go);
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
    [Range(0f, 1f)] public float duelCueVolume = 0.85f;

    [Header("Voiceline & Pair Interaction Mix")]
    [Range(0.75f, 1.0f)] public float voicelineMinPitch = 0.89f;
    [Range(1.0f, 1.30f)] public float voicelineMaxPitch = 1.13f;
    [Range(0f, 1f)] public float pairBgmVolume = 0.36f;
    public float pairBgmFadeInSeconds = 0.45f;
    public float pairBgmFadeOutSeconds = 0.55f;

    private struct QueuedVoice
    {
        public string key;
        public AudioClip clip;
        public float volume;
    }

    private AudioSource audioSource;
    private AudioSource voiceSource;
    private string activeVoiceKey = "";
    private float lastVoicePitch = 1.0f;
    private float voiceQueueGapTimer = 0f;
    private const float VOICE_TURN_GAP = 0.22f;
    private readonly List<QueuedVoice> pendingVoiceQueue = new List<QueuedVoice>();
    private readonly HashSet<string> activeAppearedVoiceKeys = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AudioClip> characterClipCache = new Dictionary<string, AudioClip>(System.StringComparer.OrdinalIgnoreCase);

    private AudioSource pairBgmSourceA;
    private AudioSource pairBgmSourceB;
    private readonly Dictionary<string, AudioClip> pairBgmClipCache = new Dictionary<string, AudioClip>(System.StringComparer.OrdinalIgnoreCase);
    private string activePairCharA = "";
    private string activePairCharB = "";
    private bool pairBgmTargetActive = false;
    private float pairBgmFade01 = 0f;
    private float pairBgmMixClock = 0f;
    private bool needsPairClipsSwap = false;
    private AudioClip[] lightHitClips;
    private AudioClip[] heavyHitClips;
    private AudioClip[] whooshClips;
    private AudioClip duelChallengeClip;
    private AudioClip duelAcceptClip;
    private AudioClip duelStartClip;
    private AudioClip duelVictoryClip;
    private float lastChimeTime = -10f;
    private float lastLanguageChimeTime = -10f;
    private float lastCombatHitTime = -10f;
    private float lastCombatWhooshTime = -10f;
    private float lastDuelCueTime = -10f;
    private const float CHIME_COOLDOWN = 1.2f;
    private const float LANGUAGE_CHIME_COOLDOWN = 0.8f;
    private const float COMBAT_HIT_COOLDOWN = 0.055f;
    private const float COMBAT_WHOOSH_COOLDOWN = 0.09f;
    private const float DUEL_CUE_COOLDOWN = 0.25f;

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

    void OnDestroy()
    {
        DestroyClipArray(ref lightHitClips);
        DestroyClipArray(ref heavyHitClips);
        DestroyClipArray(ref whooshClips);
        DestroySingleClip(ref duelChallengeClip);
        DestroySingleClip(ref duelAcceptClip);
        DestroySingleClip(ref duelStartClip);
        DestroySingleClip(ref duelVictoryClip);
        pendingVoiceQueue.Clear();
        activeAppearedVoiceKeys.Clear();
        characterClipCache.Clear();
        pairBgmClipCache.Clear();
        if (instance == this) instance = null;
    }

    private static void DestroyClipArray(ref AudioClip[] clips)
    {
        if (clips == null) return;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null) Destroy(clips[i]);
        }
        clips = null;
    }

    private static void DestroySingleClip(ref AudioClip clip)
    {
        if (clip != null)
        {
            Destroy(clip);
            clip = null;
        }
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

    public static string NormalizeCharacterKey(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        string s = raw.Trim();
        if (s.EndsWith("(Clone)", System.StringComparison.OrdinalIgnoreCase))
            s = s.Substring(0, s.Length - 7).Trim();
        if (s.EndsWith(" 3D", System.StringComparison.OrdinalIgnoreCase) || s.EndsWith("_3D", System.StringComparison.OrdinalIgnoreCase))
            s = s.Substring(0, s.Length - 3).Trim();

        string lower = s.ToLowerInvariant();
        if (lower.Contains("arjuna") || lower == "arju" || lower == "arj") return "Arjuna";
        if (lower.Contains("bima") || lower == "bim") return "Bima";
        if (lower.Contains("gatot") || lower == "tot") return "Gatotkaca";
        if (lower.Contains("punta") || lower == "pun") return "Puntadewa";
        if (lower.Contains("rahwa") || lower == "rah") return "Rahwana";
        if (lower.Contains("semar") || lower == "sem") return "Semar";
        return s;
    }

    public AudioClip LoadCharacterVoiceline(string characterName)
    {
        string key = NormalizeCharacterKey(characterName);
        if (string.IsNullOrEmpty(key)) return null;

        if (!characterClipCache.TryGetValue(key, out AudioClip clip))
        {
            clip = Resources.Load<AudioClip>($"Audio/Wayang/{key}");
            characterClipCache[key] = clip;
        }
        return clip;
    }

    public AudioClip LoadCharacterInteractionClip(string characterName)
    {
        string key = NormalizeCharacterKey(characterName);
        if (string.IsNullOrEmpty(key)) return null;

        if (!pairBgmClipCache.TryGetValue(key, out AudioClip clip))
        {
            clip = Resources.Load<AudioClip>($"Audio/Wayang/{key}_in");
            pairBgmClipCache[key] = clip;
        }
        return clip;
    }

    public float NextVariedVoicePitch()
    {
        float lo = Mathf.Min(voicelineMinPitch, voicelineMaxPitch);
        float hi = Mathf.Max(voicelineMinPitch, voicelineMaxPitch);
        if (Mathf.Approximately(lo, hi)) return lo;

        float chosen = Random.Range(lo, hi);
        if (Mathf.Abs(chosen - lastVoicePitch) < 0.035f)
        {
            chosen = lastVoicePitch >= 1.0f
                ? Random.Range(lo, Mathf.Max(lo, 0.985f))
                : Random.Range(Mathf.Min(hi, 1.015f), hi);
        }
        lastVoicePitch = chosen;
        return chosen;
    }

    private void EnsureVoiceSource()
    {
        EnsureAudioSource();
        if (voiceSource != null) return;

        voiceSource = gameObject.AddComponent<AudioSource>();
        voiceSource.playOnAwake = false;
        voiceSource.loop = false;
        voiceSource.spatialBlend = 0f;
        voiceSource.mute = false;
        voiceSource.volume = characterLoadVolume;
        voiceSource.pitch = 1f;
        voiceSource.enabled = true;
    }

    private void StartVoicePlaybackNow(string key, AudioClip clip, float volume)
    {
        if (clip == null) return;
        EnsureVoiceSource();

        if (AudioListener.pause) AudioListener.pause = false;
        if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();

        voiceSource.Stop();
        voiceSource.clip = clip;
        voiceSource.volume = Mathf.Clamp01(volume);
        voiceSource.pitch = NextVariedVoicePitch();
        activeVoiceKey = key ?? "";
        voiceSource.Play();
    }

    private void EnqueueOrPlayVoice(string key, AudioClip clip, float volume)
    {
        if (clip == null) return;
        EnsureVoiceSource();

        bool busy = voiceSource.isPlaying || voiceQueueGapTimer > 0f;
        if (!busy)
        {
            StartVoicePlaybackNow(key, clip, volume);
            return;
        }

        if (!string.IsNullOrEmpty(key) && string.Equals(activeVoiceKey, key, System.StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        for (int i = 0; i < pendingVoiceQueue.Count; i++)
        {
            if (string.Equals(pendingVoiceQueue[i].key, key, System.StringComparison.OrdinalIgnoreCase))
                return;
        }

        pendingVoiceQueue.Add(new QueuedVoice
        {
            key = key ?? "",
            clip = clip,
            volume = volume
        });
    }

    /// <summary>
    /// Plays a character-specific voiceline once per card appearance.
    /// If another Wayang is already speaking, queues cleanly so they take turns instead of talking over each other.
    /// </summary>
    public void PlayCharacterLoadSound(string characterName)
    {
        string key = NormalizeCharacterKey(characterName);
        if (string.IsNullOrEmpty(key)) return;
        if (!activeAppearedVoiceKeys.Add(key)) return;

        AudioClip clip = LoadCharacterVoiceline(key);
        if (clip != null)
        {
            EnqueueOrPlayVoice(key, clip, characterLoadVolume);
        }
    }

    /// <summary>
    /// Plays a character-specific voiceline with varying pitch &amp; playback speed without overlapping active voices.
    /// </summary>
    public void PlayCharacterVoiceline(string characterName, bool bypassCooldown = true, float volumeScale = 1f)
    {
        string key = NormalizeCharacterKey(characterName);
        if (string.IsNullOrEmpty(key)) return;
        if (!bypassCooldown && !activeAppearedVoiceKeys.Add(key)) return;

        AudioClip clip = LoadCharacterVoiceline(key);
        if (clip != null)
        {
            EnqueueOrPlayVoice(key, clip, characterLoadVolume * Mathf.Clamp01(volumeScale));
        }
    }

    /// <summary>
    /// Plays an explicitly assigned per-card load AudioClip once per card appearance.
    /// </summary>
    public void PlayCharacterClip(AudioClip clip, string characterName = "")
    {
        if (clip == null) return;
        string key = NormalizeCharacterKey(characterName);
        if (!string.IsNullOrEmpty(key) && !activeAppearedVoiceKeys.Add(key)) return;

        EnqueueOrPlayVoice(key, clip, characterLoadVolume);
    }

    /// <summary>
    /// Cuts off any playing or queued voiceline for the specified Wayang when its card disappears,
    /// and resets its per-appearance gate for the next time it is scanned.
    /// </summary>
    public void StopCharacterVoiceline(string characterName)
    {
        string key = NormalizeCharacterKey(characterName);
        if (string.IsNullOrEmpty(key)) return;

        activeAppearedVoiceKeys.Remove(key);

        for (int i = pendingVoiceQueue.Count - 1; i >= 0; i--)
        {
            if (string.Equals(pendingVoiceQueue[i].key, key, System.StringComparison.OrdinalIgnoreCase))
            {
                pendingVoiceQueue.RemoveAt(i);
            }
        }

        if (voiceSource != null && string.Equals(activeVoiceKey, key, System.StringComparison.OrdinalIgnoreCase))
        {
            voiceSource.Stop();
            voiceSource.clip = null;
            activeVoiceKey = "";
            if (pendingVoiceQueue.Count > 0)
            {
                voiceQueueGapTimer = VOICE_TURN_GAP;
            }
        }
    }

    public void StopAllVoicelines()
    {
        pendingVoiceQueue.Clear();
        activeAppearedVoiceKeys.Clear();
        activeVoiceKey = "";
        voiceQueueGapTimer = 0f;
        if (voiceSource != null)
        {
            voiceSource.Stop();
            voiceSource.clip = null;
        }
    }

    public bool IsCharacterVoicelineActiveOrQueued(string characterName)
    {
        string key = NormalizeCharacterKey(characterName);
        if (string.IsNullOrEmpty(key)) return false;

        if (voiceSource != null && voiceSource.isPlaying && string.Equals(activeVoiceKey, key, System.StringComparison.OrdinalIgnoreCase))
            return true;

        for (int i = 0; i < pendingVoiceQueue.Count; i++)
        {
            if (string.Equals(pendingVoiceQueue[i].key, key, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void UpdateVoiceQueue(float dt)
    {
        if (voiceSource != null && !voiceSource.isPlaying && !string.IsNullOrEmpty(activeVoiceKey))
        {
            activeVoiceKey = "";
            if (pendingVoiceQueue.Count > 0)
            {
                voiceQueueGapTimer = VOICE_TURN_GAP;
            }
        }

        if (voiceQueueGapTimer > 0f)
        {
            voiceQueueGapTimer = Mathf.Max(0f, voiceQueueGapTimer - dt);
        }

        if (voiceQueueGapTimer <= 0f && pendingVoiceQueue.Count > 0 && (voiceSource == null || !voiceSource.isPlaying))
        {
            QueuedVoice next = pendingVoiceQueue[0];
            pendingVoiceQueue.RemoveAt(0);
            StartVoicePlaybackNow(next.key, next.clip, next.volume);
        }
    }

    private void EnsurePairBgmSources()
    {
        EnsureAudioSource();
        if (pairBgmSourceA == null)
        {
            pairBgmSourceA = gameObject.AddComponent<AudioSource>();
            pairBgmSourceA.playOnAwake = false;
            pairBgmSourceA.loop = true;
            pairBgmSourceA.spatialBlend = 0f;
            pairBgmSourceA.mute = false;
            pairBgmSourceA.volume = 0f;
        }
        if (pairBgmSourceB == null)
        {
            pairBgmSourceB = gameObject.AddComponent<AudioSource>();
            pairBgmSourceB.playOnAwake = false;
            pairBgmSourceB.loop = true;
            pairBgmSourceB.spatialBlend = 0f;
            pairBgmSourceB.mute = false;
            pairBgmSourceB.volume = 0f;
        }
    }

    /// <summary>
    /// Blends and loops both interacting characters' "_in" background audio clips during Fighting or Dancing.
    /// Smoothly fades out and stops both tracks when interaction ends.
    /// </summary>
    public void UpdatePairBackgroundMix(string charA, string charB, bool active)
    {
        string normA = NormalizeCharacterKey(charA);
        string normB = NormalizeCharacterKey(charB);

        if (!active || string.IsNullOrEmpty(normA) || string.IsNullOrEmpty(normB))
        {
            pairBgmTargetActive = false;
            return;
        }

        if (!string.Equals(activePairCharA, normA, System.StringComparison.OrdinalIgnoreCase)
            || !string.Equals(activePairCharB, normB, System.StringComparison.OrdinalIgnoreCase))
        {
            activePairCharA = normA;
            activePairCharB = normB;
            needsPairClipsSwap = true;
        }

        pairBgmTargetActive = true;
    }

    public void StopPairBackgroundMix()
    {
        pairBgmTargetActive = false;
    }

    public bool IsPairBackgroundMixPlaying =>
        (pairBgmSourceA != null && pairBgmSourceA.isPlaying)
        || (pairBgmSourceB != null && pairBgmSourceB.isPlaying);

    public string ActivePairBgmKeyA => activePairCharA;
    public string ActivePairBgmKeyB => activePairCharB;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if ((voiceSource != null && !voiceSource.isPlaying && !string.IsNullOrEmpty(activeVoiceKey))
            || voiceQueueGapTimer > 0f
            || pendingVoiceQueue.Count > 0)
        {
            UpdateVoiceQueue(dt);
        }

        if (!pairBgmTargetActive && pairBgmFade01 <= 0.0001f) return;

        EnsurePairBgmSources();

        if (pairBgmTargetActive)
        {
            if (needsPairClipsSwap || !pairBgmSourceA.isPlaying || !pairBgmSourceB.isPlaying)
            {
                AudioClip clipA = LoadCharacterInteractionClip(activePairCharA);
                AudioClip clipB = LoadCharacterInteractionClip(activePairCharB);

                if (AudioListener.pause) AudioListener.pause = false;
                StartPairLayerIfNeeded(pairBgmSourceA, clipA, 0f);
                StartPairLayerIfNeeded(pairBgmSourceB, clipB, 0.35f);
                needsPairClipsSwap = false;
            }

            float fadeInRate = pairBgmFadeInSeconds > 0.01f ? (dt / pairBgmFadeInSeconds) : 10f;
            pairBgmFade01 = Mathf.MoveTowards(pairBgmFade01, 1f, fadeInRate);
        }
        else
        {
            float fadeOutRate = pairBgmFadeOutSeconds > 0.01f ? (dt / pairBgmFadeOutSeconds) : 10f;
            pairBgmFade01 = Mathf.MoveTowards(pairBgmFade01, 0f, fadeOutRate);

            if (pairBgmFade01 <= 0.0001f)
            {
                pairBgmFade01 = 0f;
                if (pairBgmSourceA != null) { pairBgmSourceA.Stop(); pairBgmSourceA.clip = null; }
                if (pairBgmSourceB != null) { pairBgmSourceB.Stop(); pairBgmSourceB.clip = null; }
                activePairCharA = "";
                activePairCharB = "";
                needsPairClipsSwap = false;
                return;
            }
        }

        // Gentle alternating cross-swell and subtle stereo separation so both "_in" tracks blend cleanly
        pairBgmMixClock += dt;
        float sway = Mathf.Sin(pairBgmMixClock * 0.65f);
        float blend01 = 0.5f + 0.24f * sway; // Keeps both tracks audible [0.26..0.74]
        float panSpread = 0.22f + 0.10f * Mathf.Sin(pairBgmMixClock * 0.35f);

        bool hasA = pairBgmSourceA != null && pairBgmSourceA.clip != null && pairBgmSourceA.isPlaying;
        bool hasB = pairBgmSourceB != null && pairBgmSourceB.clip != null && pairBgmSourceB.isPlaying;

        float headroom = (hasA && hasB) ? 0.78f : 1.0f;
        float baseVol = pairBgmVolume * pairBgmFade01 * headroom;

        if (pairBgmSourceA != null)
        {
            pairBgmSourceA.volume = hasA ? baseVol * (hasB ? Mathf.Sqrt(blend01) : 1f) : 0f;
            pairBgmSourceA.panStereo = hasB ? -panSpread : 0f;
        }
        if (pairBgmSourceB != null)
        {
            pairBgmSourceB.volume = hasB ? baseVol * (hasA ? Mathf.Sqrt(1f - blend01) : 1f) : 0f;
            pairBgmSourceB.panStereo = hasA ? panSpread : 0f;
        }
    }

    private static void StartPairLayerIfNeeded(AudioSource src, AudioClip clip, float staggerNormalized)
    {
        if (src == null) return;
        if (clip == null)
        {
            src.Stop();
            src.clip = null;
            return;
        }

        if (src.clip == clip && src.isPlaying) return;

        if (clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }

        src.Stop();
        src.clip = clip;
        src.pitch = 1f;
        src.volume = 0f;

        if (staggerNormalized > 0f && clip.length > 0.5f && clip.loadState == AudioDataLoadState.Loaded)
        {
            src.time = Mathf.Clamp(clip.length * staggerNormalized, 0f, clip.length - 0.1f);
        }
        else
        {
            src.time = 0f;
        }

        src.Play();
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

    /// <summary>
    /// Plays a deep Javanese gong/kempul swell when the antagonist challenges the hero.
    /// </summary>
    public void PlayDuelChallengeCue()
    {
        if (Time.unscaledTime - lastDuelCueTime < DUEL_CUE_COOLDOWN) return;
        lastDuelCueTime = Time.unscaledTime;

        if (duelChallengeClip == null)
        {
            duelChallengeClip = Resources.Load<AudioClip>("Audio/Wayang_Duel_Challenge")
                ?? SynthesizeGongClip("WayangDuelChallenge", 0.70f, 98f, 147f);
        }
        PlayClip(duelChallengeClip, duelCueVolume);
    }

    /// <summary>
    /// Plays a crisp ascending two-tone bronze kenong cue when the hero accepts the challenge.
    /// </summary>
    public void PlayDuelAcceptCue()
    {
        if (Time.unscaledTime - lastDuelCueTime < DUEL_CUE_COOLDOWN) return;
        lastDuelCueTime = Time.unscaledTime;

        if (duelAcceptClip == null)
        {
            duelAcceptClip = Resources.Load<AudioClip>("Audio/Wayang_Duel_Accept")
                ?? SynthesizeAcceptClip("WayangDuelAccept", 0.42f);
        }
        PlayClip(duelAcceptClip, duelCueVolume);
    }

    /// <summary>
    /// Plays a sharp wooden kecrek clash + bronze strike right as combat starts.
    /// </summary>
    public void PlayDuelStartCue()
    {
        if (Time.unscaledTime - lastDuelCueTime < DUEL_CUE_COOLDOWN) return;
        lastDuelCueTime = Time.unscaledTime;

        if (duelStartClip == null)
        {
            duelStartClip = Resources.Load<AudioClip>("Audio/Wayang_Duel_Start")
                ?? SynthesizeHitClip("WayangDuelStart", 0.30f, 1.12f, true, 909);
        }
        PlayClip(duelStartClip, duelCueVolume);
    }

    /// <summary>
    /// Plays a triumphant ascending gamelan fanfare when a Wayang wins the duel.
    /// </summary>
    public void PlayDuelVictoryCue()
    {
        if (Time.unscaledTime - lastDuelCueTime < DUEL_CUE_COOLDOWN) return;
        lastDuelCueTime = Time.unscaledTime;

        if (duelVictoryClip == null)
        {
            duelVictoryClip = Resources.Load<AudioClip>("Audio/Wayang_Duel_Victory")
                ?? SynthesizeVictoryClip("WayangDuelVictory", 0.78f);
        }
        PlayClip(duelVictoryClip, duelCueVolume);
    }

    private static AudioClip SynthesizeVictoryClip(string clipName, float duration)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
        float[] samples = new float[sampleCount];
        float fadeSamples = 0.008f * sampleRate;

        float[] notes = { 392f, 493.88f, 587.33f, 783.99f };
        int noteStep = Mathf.RoundToInt(0.11f * sampleRate);
        float[] phases = new float[4];

        for (int i = 0; i < sampleCount; i++)
        {
            float sum = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                int startSample = n * noteStep;
                if (i < startSample) continue;
                float t = (i - startSample) / (float)sampleRate;
                phases[n] += 2f * Mathf.PI * notes[n] / sampleRate;
                float env = Mathf.Exp(-t * (n == notes.Length - 1 ? 4.5f : 11f));
                sum += (Mathf.Sin(phases[n]) * 0.55f + Mathf.Sin(phases[n] * 2f) * 0.14f) * env;
            }

            float edge = 1f;
            if (i < fadeSamples) edge = i / fadeSamples;
            else if (i > sampleCount - fadeSamples) edge = (sampleCount - i) / fadeSamples;

            samples[i] = Mathf.Clamp(sum * 0.55f * edge, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip SynthesizeGongClip(string clipName, float duration, float rootHz, float fifthHz)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
        float[] samples = new float[sampleCount];
        float fadeSamples = 0.008f * sampleRate;

        float phase1 = 0f;
        float phase2 = 0f;
        float phase3 = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            phase1 += 2f * Mathf.PI * rootHz / sampleRate;
            phase2 += 2f * Mathf.PI * fifthHz / sampleRate;
            phase3 += 2f * Mathf.PI * (rootHz * 2.02f) / sampleRate;

            float env = Mathf.Exp(-t * 4.2f) * (1f - Mathf.Exp(-t * 45f));
            float val = (Mathf.Sin(phase1) * 0.60f + Mathf.Sin(phase2) * 0.28f + Mathf.Sin(phase3) * 0.14f) * env;

            float edge = 1f;
            if (i < fadeSamples) edge = i / fadeSamples;
            else if (i > sampleCount - fadeSamples) edge = (sampleCount - i) / fadeSamples;

            samples[i] = Mathf.Clamp(val * edge, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip SynthesizeAcceptClip(string clipName, float duration)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
        float[] samples = new float[sampleCount];
        float fadeSamples = 0.006f * sampleRate;

        float p1 = 0f;
        float p2 = 0f;
        int split = Mathf.RoundToInt(0.14f * sampleRate);

        for (int i = 0; i < sampleCount; i++)
        {
            float t1 = i / (float)sampleRate;
            p1 += 2f * Mathf.PI * 392f / sampleRate;
            float note1 = Mathf.Sin(p1) * Mathf.Exp(-t1 * 14f) * 0.45f;

            float note2 = 0f;
            if (i >= split)
            {
                float t2 = (i - split) / (float)sampleRate;
                p2 += 2f * Mathf.PI * 523.25f / sampleRate;
                note2 = (Mathf.Sin(p2) * 0.65f + Mathf.Sin(p2 * 2.01f) * 0.18f) * Mathf.Exp(-t2 * 9f) * 0.65f;
            }

            float edge = 1f;
            if (i < fadeSamples) edge = i / fadeSamples;
            else if (i > sampleCount - fadeSamples) edge = (sampleCount - i) / fadeSamples;

            samples[i] = Mathf.Clamp((note1 + note2) * edge, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
