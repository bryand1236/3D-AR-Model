using UnityEngine;
#if !UNITY_WEBGL
using Vuforia;
#endif

/// <summary>
/// Sets up optimal mobile AR performance parameters on application launch:
/// - Locks target frame rate to 60 FPS for fluid AR tracking without thermal throttling.
/// - Disables screen sleep timeout so the AR experience does not dim or sleep while aiming at cards.
/// - Configures continuous autofocus for Vuforia camera tracking on mobile devices.
/// </summary>
[DefaultExecutionOrder(-50)]
public class ARAppOptimizer : MonoBehaviour
{
    [Header("Frame Rate & Power Settings")]
    [Tooltip("Target frame rate for mobile AR. 60 FPS provides smooth camera tracking.")]
    public int targetFrameRate = 60;

    [Tooltip("Prevent device from sleeping during AR tracking.")]
    public bool preventScreenSleep = true;

    [Tooltip("Enable continuous camera autofocus for robust AR tracking.")]
    public bool continuousAutofocus = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeOnLoad()
    {
        QualitySettings.vSyncCount = 0; // Required on mobile platforms for targetFrameRate to take effect
        Application.targetFrameRate = 60;
        Application.backgroundLoadingPriority = ThreadPriority.Low;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Debug.developerConsoleVisible = false; // Hide on-screen mobile developer console
    }

    void Awake()
    {
        ApplySettings();
        ConfigureGltfDeferAgent();
        CardSceneOptimizer.OptimizeScene();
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
        deferAgent.SetFrameBudget(0.25f); // Max ~4ms/frame at 60 FPS to prevent stutters during GLB parsing
        GLTFast.GltfImport.SetDefaultDeferAgent(deferAgent);
    }

#if !UNITY_WEBGL
    void OnEnable()
    {
        VuforiaApplication.Instance.OnVuforiaStarted += OnVuforiaStarted;
    }

    void OnDisable()
    {
        VuforiaApplication.Instance.OnVuforiaStarted -= OnVuforiaStarted;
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
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = targetFrameRate;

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
