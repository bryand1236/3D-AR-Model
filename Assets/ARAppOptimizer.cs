using UnityEngine;
#if !UNITY_WEBGL
using Vuforia;
#endif

/// <summary>
/// Sets up mobile & WebGL AR performance parameters on launch and via Settings:
/// - Persists user-selected FPS cap (30 FPS default, 60 FPS, or 0 = Max/Native) in PlayerPrefs.
/// - Disables screen sleep timeout while aiming at cards.
/// - Configures continuous autofocus for Vuforia camera tracking on mobile devices.
/// </summary>
[DefaultExecutionOrder(-50)]
public class ARAppOptimizer : MonoBehaviour
{
    public const string PREF_FPS_CAP = "WayangAR_TargetFPS";

    [Header("Frame Rate & Power Settings")]
    [Tooltip("Target frame rate cap (30 default, 60, or 0 for Max/Native). Overridden by Settings preference if saved.")]
    public int targetFrameRate = 30;

    [Tooltip("Prevent device from sleeping during AR tracking.")]
    public bool preventScreenSleep = true;

    [Tooltip("Enable continuous camera autofocus for robust AR tracking.")]
    public bool continuousAutofocus = true;

    private static ARAppOptimizer s_Instance;

    public static int NormalizePreset(int raw)
    {
        if (raw == 30) return 30;
        if (raw == 0 || raw < 0) return 0; // 0 = Max / Native refresh rate
        return 60;
    }

    public static int GetSavedFpsCap()
    {
        return NormalizePreset(PlayerPrefs.GetInt(PREF_FPS_CAP, 30));
    }

    public static void SetFpsCap(int preset)
    {
        int normalized = NormalizePreset(preset);
        PlayerPrefs.SetInt(PREF_FPS_CAP, normalized);
        PlayerPrefs.Save();

        if (s_Instance != null)
        {
            s_Instance.targetFrameRate = normalized;
        }
        ApplyFpsCap(normalized);
    }

    public static int CycleFpsCap()
    {
        int cur = GetSavedFpsCap();
        int next = cur == 30 ? 60 : (cur == 60 ? 0 : 30);
        SetFpsCap(next);
        return next;
    }

    public static void ApplyFpsCap(int preset)
    {
        int normalized = NormalizePreset(preset);
        QualitySettings.vSyncCount = 0;

        if (normalized == 0)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.targetFrameRate = -1; // Browser requestAnimationFrame native refresh
#elif UNITY_ANDROID || UNITY_IOS
            int nativeHz = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            Application.targetFrameRate = Mathf.Max(60, nativeHz);
#else
            Application.targetFrameRate = -1; // Unlocked / native refresh rate on desktop
#endif
        }
        else
        {
            Application.targetFrameRate = normalized;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeOnLoad()
    {
        ApplyFpsCap(GetSavedFpsCap());
        Application.backgroundLoadingPriority = ThreadPriority.Low;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Debug.developerConsoleVisible = false;
    }

    void Awake()
    {
        s_Instance = this;
        ApplySettings();
        ConfigureGltfDeferAgent();
        CardSceneOptimizer.OptimizeScene();
    }

    void OnDestroy()
    {
        if (s_Instance == this) s_Instance = null;
    }

    private void ConfigureGltfDeferAgent()
    {
        var existing = Object.FindAnyObjectByType<GLTFast.TimeBudgetPerFrameDeferAgent>();
        if (existing != null)
        {
            existing.SetFrameBudget(0.25f);
            return;
        }

        var deferGo = new GameObject("glTF-StableFramerate");
        DontDestroyOnLoad(deferGo);
        var deferAgent = deferGo.AddComponent<GLTFast.TimeBudgetPerFrameDeferAgent>();
        deferAgent.SetFrameBudget(0.25f);
        GLTFast.GltfImport.SetDefaultDeferAgent(deferAgent);
    }

#if !UNITY_WEBGL
    void OnEnable()
    {
        if (VuforiaApplication.Instance != null)
        {
            VuforiaApplication.Instance.OnVuforiaStarted += OnVuforiaStarted;
        }
    }

    void OnDisable()
    {
        if (VuforiaApplication.Instance != null)
        {
            VuforiaApplication.Instance.OnVuforiaStarted -= OnVuforiaStarted;
        }
    }

    private void OnVuforiaStarted()
    {
        if (continuousAutofocus && VuforiaBehaviour.Instance != null && VuforiaBehaviour.Instance.CameraDevice != null)
        {
            try
            {
                VuforiaBehaviour.Instance.CameraDevice.SetFocusMode(FocusMode.FOCUS_MODE_CONTINUOUSAUTO);
            }
            catch {}
        }
    }
#endif

    public void ApplySettings()
    {
        int activePreset = PlayerPrefs.HasKey(PREF_FPS_CAP) ? GetSavedFpsCap() : NormalizePreset(targetFrameRate);
        targetFrameRate = activePreset;
        ApplyFpsCap(activePreset);

        if (preventScreenSleep)
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

#if !UNITY_WEBGL
        if (continuousAutofocus && VuforiaBehaviour.Instance != null && VuforiaBehaviour.Instance.CameraDevice != null)
        {
            try
            {
                if (VuforiaBehaviour.Instance.CameraDevice.IsActive)
                {
                    VuforiaBehaviour.Instance.CameraDevice.SetFocusMode(FocusMode.FOCUS_MODE_CONTINUOUSAUTO);
                }
            }
            catch {}
        }
#endif
    }
}
