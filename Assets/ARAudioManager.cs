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

    private AudioSource audioSource;
    private readonly Dictionary<string, AudioClip> characterClipCache = new Dictionary<string, AudioClip>(System.StringComparer.OrdinalIgnoreCase);
    private float lastChimeTime = -10f;
    private float lastLanguageChimeTime = -10f;
    private const float CHIME_COOLDOWN = 1.2f;
    private const float LANGUAGE_CHIME_COOLDOWN = 0.8f;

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
}
