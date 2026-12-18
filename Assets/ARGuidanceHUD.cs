using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Zappar;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if !UNITY_WEBGL
using Vuforia;
#endif

/// <summary>
/// Provides user-facing AR guidance, camera controls, and high-impact consumer features with Vuforia Engine:
/// 1. 2D Language Switcher: Positioned top-left, mirrors the exact 3D physical button plaque (royal red with gold frame & brown recess).
/// 2. Minimalist B&W Camera Shutter: Positioned bottom-right, solid non-transparent button with minimalist camera icon.
/// 3. Stylized Royal Guidance & Wayang Plaque: Floating royal Javanese plaque at bottom-center ("Arahkan Kamera ke Kartu Wayang" or clean Wayang name e.g. "Arjuna").
/// 4. Front / Back Camera Switch: One-tap toggle switching between front-facing and back-facing camera across mobile and desktop.
/// </summary>
[DisallowMultipleComponent]
public class ARGuidanceHUD : MonoBehaviour
{
    [Header("UGUI Migration")]
    [Tooltip("Render the HUD, previews, and confirmation dialogs using UGUI Canvas instead of OnGUI.")]
    public bool UseUGUI = true;

    public bool IsRecordingVideo => isRecordingVideo;
    public bool HideUIForCapture => hideUIForCapture;
    public bool IsSettingsOpen => isSettingsOpen;
    public bool HideExtraCardUI => hideExtraCardUI;
    public bool IsPairInteracting => isPairInteracting;
    public float PairInteractionHudDim => isPairInteracting ? 0.35f : 1.0f;
    public bool IsCacheConfirmOpen => isCacheConfirmOpen;
    public bool IsZapparScene => isZapparScene;
    public bool HasMindARBridge => cachedMindarBridge != null;
    public CaptureMode CurrentCaptureMode => currentCaptureMode;
    public float VideoRecordStartTime => videoRecordStartTime;
    public float VideoRecordedDuration => videoRecordedDuration;
    public float HintAlpha => hintAlpha;
    public float ReticleAlpha => reticleAlpha;
    public float FlashAlpha => flashAlpha;
    public bool IsCardTracked => (hasTrackedCard || lostGraceTimer < 0.6f) && !string.IsNullOrEmpty(currentTrackedName);
    public string CurrentTrackedName => currentTrackedName;
    public string ToastMessage => toastMessage;
    public float ToastTimer => toastTimer;
    public bool ShowLanguageButton => showLanguageButton;
    public bool ShowSnapshotButton => showSnapshotButton;
    public bool ShowCenterReticle => showCenterReticle;
    public bool ShowTrackingHint => showTrackingHint;
    public bool ShowCameraSwitchButton => showCameraSwitchButton;
    public Texture2D SimplePillTex => simplePillTex;
    public Texture2D PillBgTex => pillBgTex;
    public Texture2D ModePillBgTex => modePillBgTex;
    public Texture2D ModePillActiveTex => modePillActiveTex;
    public Texture2D CacheCancelPillTex => cacheCancelPillTex;
    public Texture2D CacheConfirmPillTex => cacheConfirmPillTex;
    public Texture2D DownloadIconTex => downloadIconTex;
    public Texture2D CameraSwitchIconTex => cameraSwitchIconTex;
    public Texture2D ReticleTex => reticleTex;
    public Texture2D CameraIconTex => cameraIconTex;
    public Texture2D VideoRecIconTex => videoRecIconTex;
    public Texture2D VideoStopIconTex => videoStopIconTex;
    public Texture2D PendingScreenshotTex => pendingScreenshotTex;
    public string PendingScreenshotFileName => pendingFileName;
    public int PendingScreenshotByteCount => pendingScreenshotBytes != null ? pendingScreenshotBytes.Length : 0;
    public bool IsVideoPreviewActive => isVideoPreviewActive;
    public Texture2D PendingVideoThumbTex => pendingVideoThumbTex;
    public string PendingVideoFileName => pendingVideoFileName;
    public string PendingVideoPath => pendingVideoPath;
    public System.Collections.Generic.IReadOnlyList<Texture2D> PendingVideoGifFrames => pendingVideoGifFrames;
    public void GetLanguagePillInfo(out Texture2D flag, out string code) => GetLanguagePillData(out flag, out code);
    public void TriggerLanguageButton() => OnLanguageButtonClicked();
    public void CloseCacheConfirm() { isCacheConfirmOpen = false; }
    public void ConfirmClearCache() { isCacheConfirmOpen = false; ClearModelCacheAndReload(); }

    private static ARGuidanceHUD instance;
    public static ARGuidanceHUD Instance => instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        if (instance == null && Object.FindAnyObjectByType<ARGuidanceHUD>() == null)
        {
            var go = new GameObject("ARGuidanceHUD");
            go.AddComponent<ARGuidanceHUD>();
            DontDestroyOnLoad(go);
        }
    }

    [Header("HUD Feature Toggles")]
    [Tooltip("Show the tracking guidance banner when looking for or detecting cards.")]
    public bool showTrackingHint = true;

    [Tooltip("English guidance text shown when searching for a Wayang card.")]
    public string trackingHintText = "✦  Point camera at Wayang card ✦";

#if UNITY_ANDROID || UNITY_IOS || UNITY_WEBGL
    [Tooltip("Show the top-right camera switch button (switches between Front and Back camera). Disabled on mobile and WebGL.")]
    public bool showCameraSwitchButton = false;
#else
    [Tooltip("Show the top-right camera switch button (switches between Front and Back camera).")]
    public bool showCameraSwitchButton = true;
#endif

    [Tooltip("Show the 2D Language Switcher button mirroring the 3D physical button.")]
    public bool showLanguageButton = true;

    [Tooltip("Show the bottom-right camera snapshot shutter button for taking clean AR photos.")]
    public bool showSnapshotButton = true;

    [Tooltip("Show a centered rectangular reticle on the camera view to guide card scanning.")]
    public bool showCenterReticle = true;

    [Tooltip("Smoothly fade out the center reticle while a Wayang card is actively tracked.")]
    public bool hideReticleWhenTracked = true;

    [Header("State")]
    private float hintAlpha = 1f;
    private float targetHintAlpha = 1f;
    private float hintVisibleTimer = 3.5f;
    private string lastHintStateKey = "";
    private float reticleAlpha = 0.9f;
    private float lostGraceTimer = 10f;
    private string currentTrackedName = "";
    private bool hasTrackedCard = false;
    private bool isFrontCamera = false;
    private bool isZapparScene = false;
    private MindARBridge cachedMindarBridge;
    private bool searchedMindarBridge = false;
    private readonly HashSet<string> activeMindarTargets = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
    private bool isDestroying = false;

    // Snapshot & Feedback state
    public enum CaptureMode { Photo = 0, Video = 1 }
    private CaptureMode currentCaptureMode = CaptureMode.Photo;
    private bool isSwipeTracking = false;
    private Vector2 swipeStartPos;
    private bool hideUIForCapture = false;
    private bool isCapturing = false;
    public static bool IsScreenshotPreviewActive { get; private set; }
    private Texture2D pendingScreenshotTex;
    private Texture2D pendingVideoThumbTex;
    private readonly System.Collections.Generic.List<Texture2D> pendingVideoGifFrames = new System.Collections.Generic.List<Texture2D>();
    private byte[] pendingScreenshotBytes;
    private string pendingCachedPath;
    private string pendingFileName;
    private GUIStyle previewActionBtnStyle;
    private float flashAlpha = 0f;
    private string toastMessage = "";
    private float toastTimer = 0f;

    // Video Recording state
    private bool isRecordingVideo = false;
    private bool isCacheConfirmOpen = false;
    private bool isSettingsOpen = false;
    private bool hideExtraCardUI = false;
    private bool isPairInteracting = false;
    private float videoRecordStartTime = 0f;
    private float videoRecordedDuration = 0f;
    private bool isVideoPreviewActive = false;
    private string pendingVideoPath;
    private string pendingVideoFileName;
    private Coroutine videoRecordCoroutine;
    private Texture2D videoRecIconTex;
    private Texture2D videoStopIconTex;
    private Texture2D modePillBgTex;
    private Texture2D modePillActiveTex;
    private GUIStyle modePillBgStyle;
    private GUIStyle modeBtnActiveStyle;
    private GUIStyle modeBtnInactiveStyle;
    private readonly List<Texture2D> ownedProceduralTextures = new List<Texture2D>();
    private RenderTexture activeVideoRt;
    private Texture2D activeVideoReadTex;
    private List<Texture2D> activeRecordedTextures;
    private byte[] androidReadbackBytes;
    private sbyte[] androidReadbackSbytes;

#if !UNITY_WEBGL
    private ImageTargetBehaviour[] imageTargets;
    private string[] cachedImageTargetNames;
    private ObserverBehaviour[] observers;
    private string[] cachedObserverNames;
#endif

    // Cached IMGUI state to avoid per-frame GC allocations and style/layout recalculations
    private float lastStyledScale = -1f;
    private bool isMobileDevice = false;
    private readonly GUIContent reusableCodeContent = new GUIContent();
    private readonly GUIContent reusableBannerContent = new GUIContent();
    private string lastCodeCalcText;
    private float lastCodeCalcScale = -1f;
    private Vector2 cachedCodeSize;
    private string lastBannerCalcText;
    private bool lastBannerTrackedState;
    private float lastBannerCalcScale = -1f;
    private Vector2 cachedBannerContentSize;

    // UI Styles & Textures
    private GUIStyle hintBoxStyle;
    private GUIStyle hintLabelStyle;
    private GUIStyle wayangNameStyle;
    private GUIStyle camSwitchBtnStyle;
    private GUIStyle langBtnStyle;
    private GUIStyle langPillBtnStyle;
    private GUIStyle langPillLabelStyle;
    private GUIStyle shutterBtnStyle;
    private GUIStyle toastBoxStyle;
    private GUIStyle toastLabelStyle;
    private GUIStyle downloadBadgeStyle;

    private Texture2D bannerPlaqueTex;
    private Texture2D pillBgTex;
    private Texture2D simplePillTex;
    private Texture2D simplePillPressedTex;
    private Texture2D downloadPillTex;
    private Texture2D downloadPillPressedTex;
    private Texture2D downloadIconTex;
    private Texture2D downloadIconPressedTex;
    private Texture2D flagIdTex;
    private Texture2D flagUkTex;
    private Texture2D flagJawaTex;
    private Texture2D toastBgTex;
    private Texture2D flashWhiteTex;
    private Texture2D cameraIconTex;
    private Texture2D cameraIconPressedTex;
    private Texture2D cameraSwitchIconTex;
    private Texture2D cameraSwitchPressedTex;
    private Texture2D tombolBgTex;
    private Texture2D tombolPressedTex;
    private Texture2D reticleTex;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        if (transform.parent == null)
        {
            DontDestroyOnLoad(gameObject);
        }

        isMobileDevice = Application.isMobilePlatform;
        RefreshSceneState();
#if UNITY_ANDROID || UNITY_IOS || UNITY_WEBGL
        showCameraSwitchButton = false;
#endif
#if UNITY_ANDROID || UNITY_IOS
        isMobileDevice = true;
#endif
        CreateTextures();
        if (UseUGUI && GetComponent<ARGuidanceHUD_UGUI>() == null)
        {
            gameObject.AddComponent<ARGuidanceHUD_UGUI>();
        }
    }

    void OnEnable()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        hideUIForCapture = false;
        isCapturing = false;
        isRecordingVideo = false;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshSceneState();
    }

    private void RefreshSceneState()
    {
        isZapparScene = SceneManager.GetActiveScene().name.IndexOf("Zappar", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || FindAnyObjectByType<ZapparBaseCamera>() != null;
        cachedMindarBridge = FindAnyObjectByType<MindARBridge>();
        searchedMindarBridge = true;
        activeMindarTargets.Clear();
        hasTrackedCard = false;
        currentTrackedName = "";
        RefreshObservers();
    }

    private Texture2D TrackOwnedTex(Texture2D tex)
    {
        if (tex != null && !ownedProceduralTextures.Contains(tex))
        {
            ownedProceduralTextures.Add(tex);
        }
        return tex;
    }

    private void CreateTextures()
    {
        flashWhiteTex = MakeTex(1, 1, Color.white);

        // Load Download Icon texture
        downloadIconTex = LoadTexture("DownloadIcon", "Assets/Resources/DownloadIcon.png");

        // Load Country Flag textures
        flagIdTex = LoadTexture("Flag_ID", "Assets/Resources/Flag_ID.png");
        flagUkTex = LoadTexture("Flag_UK", "Assets/Resources/Flag_UK.png");
        flagJawaTex = LoadTexture("Flag_Jawa", "Assets/Resources/Flag_Jawa.png");

        if (flagIdTex == null)
        {
            flagIdTex = TrackOwnedTex(new Texture2D(36, 24, TextureFormat.RGBA32, false));
            for (int y = 0; y < 24; y++)
            {
                for (int x = 0; x < 36; x++)
                {
                    Color c = (y >= 12) ? new Color(0.85f, 0.10f, 0.10f, 1f) : Color.white;
                    flagIdTex.SetPixel(x, y, c);
                }
            }
            flagIdTex.Apply();
        }

        if (flagUkTex == null)
        {
            flagUkTex = TrackOwnedTex(new Texture2D(36, 24, TextureFormat.RGBA32, false));
            for (int y = 0; y < 24; y++)
            {
                for (int x = 0; x < 36; x++)
                {
                    Color c = new Color(0.05f, 0.15f, 0.55f, 1f);
                    if ((y >= 10 && y <= 13) || (x >= 16 && x <= 19)) c = new Color(0.85f, 0.10f, 0.10f, 1f);
                    else if ((y >= 9 && y <= 14) || (x >= 15 && x <= 20)) c = Color.white;
                    flagUkTex.SetPixel(x, y, c);
                }
            }
            flagUkTex.Apply();
        }

        if (flagJawaTex == null)
        {
            flagJawaTex = TrackOwnedTex(new Texture2D(36, 24, TextureFormat.RGBA32, false));
            for (int y = 0; y < 24; y++)
            {
                int stripe = (y * 9) / 24;
                Color c = (stripe % 2 == 0) ? new Color(0.85f, 0.10f, 0.10f, 1f) : Color.white;
                for (int x = 0; x < 36; x++) flagJawaTex.SetPixel(x, y, c);
            }
            flagJawaTex.Apply();
        }

        if (showCameraSwitchButton)
        {
            cameraSwitchIconTex = LoadTexture("CameraSwitchIcon", "Assets/Resources/CameraSwitchIcon.png");
            if (cameraSwitchIconTex == null) cameraSwitchIconTex = MakeTex(1, 1, WayangKelirUI.BrassAccent);
        }

        reticleTex = MakeReticleTex(240, 320);
        videoStopIconTex = MakeVideoShutterTex(96, isRecordingIcon: true);

        if (UseUGUI)
        {
            if (downloadIconTex == null) downloadIconTex = MakeTex(1, 1, WayangKelirUI.DrawerTeak);
            return;
        }

        // Legacy OnGUI() fallback textures (skipped when UseUGUI is active)
        pillBgTex = MakePillTex(64, 32, 14, WayangKelirUI.DrawerTeak, WayangKelirUI.BrassHairline, 2);
        toastBgTex = MakeTex(1, 1, WayangKelirUI.OuterTeak);

        Color pillFill = WayangKelirUI.DrawerTeak;
        Color pillFillPressed = WayangKelirUI.BlencongGlow;
        Color pillBorder = WayangKelirUI.BrassHairline;
        Color pillBorderPressed = WayangKelirUI.BrassAccent;

        simplePillTex = MakePillTex(64, 40, 20, pillFill, pillBorder, 2);
        simplePillPressedTex = MakePillTex(64, 40, 20, pillFillPressed, pillBorderPressed, 2);

        downloadPillTex = MakePillTex(96, 96, 46, WayangKelirUI.ControlSurface, WayangKelirUI.BrassHairline, 3);
        downloadPillPressedTex = MakePillTex(96, 96, 46, WayangKelirUI.BlencongGlow, WayangKelirUI.BrassAccent, 3);

        downloadIconPressedTex = LoadTexture("DownloadIcon_Pressed", "Assets/Resources/DownloadIcon_Pressed.png");
        if (downloadIconTex == null) downloadIconTex = downloadPillTex;
        if (downloadIconPressedTex == null) downloadIconPressedTex = downloadPillPressedTex;

        cameraIconTex = LoadTexture("CameraIcon", "Assets/Resources/CameraIcon.png");
        cameraIconPressedTex = LoadTexture("CameraIcon_Pressed", "Assets/Resources/CameraIcon_Pressed.png");
        if (showCameraSwitchButton)
        {
            cameraSwitchPressedTex = LoadTexture("CameraSwitchIcon_Pressed", "Assets/Resources/CameraSwitchIcon_Pressed.png");
        }

        if (cameraIconTex == null) cameraIconTex = MakeTex(1, 1, Color.white);
        if (cameraIconPressedTex == null) cameraIconPressedTex = MakeTex(1, 1, new Color(0.85f, 0.85f, 0.85f, 1f));
        if (cameraSwitchPressedTex == null) cameraSwitchPressedTex = MakeTex(1, 1, new Color(0.84f, 0.59f, 0.08f, 1f));
        if (tombolBgTex == null) tombolBgTex = MakeTex(1, 1, new Color(0.48f, 0.08f, 0.10f, 1f));
        if (tombolPressedTex == null) tombolPressedTex = MakeTex(1, 1, new Color(0.35f, 0.05f, 0.08f, 1f));
        if (bannerPlaqueTex == null) bannerPlaqueTex = tombolBgTex;

        videoRecIconTex = MakeVideoShutterTex(96, isRecordingIcon: false);
        modePillBgTex = MakePillTex(96, 36, 17, WayangKelirUI.DrawerTeak, WayangKelirUI.BrassHairline, 2);
        modePillActiveTex = MakePillTex(96, 28, 13, WayangKelirUI.BrassAccent, WayangKelirUI.BrassAccent, 2);
        cacheCancelPillTex = MakePillTex(96, 40, 20, WayangKelirUI.ControlSurface, WayangKelirUI.BrassHairline, 2);
        cacheConfirmPillTex = MakePillTex(96, 40, 20, WayangKelirUI.CloseHover, WayangKelirUI.BrassHairline, 2);
        trashIconTex = MakeTrashIconTex(24);
    }

    private Texture2D trashIconTex;
    private Texture2D cacheCancelPillTex;
    private Texture2D cacheConfirmPillTex;
    private GUIStyle cacheCancelBtnStyle;
    private GUIStyle cacheConfirmBtnStyle;

    private Texture2D MakeTrashIconTex(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pix = new Color[size * size];
        Color coral = new Color(0.96f, 0.45f, 0.38f, 1f);
        float c = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool handle = (x >= c - 2.5f && x <= c + 2.5f && y >= size * 0.78f && y <= size * 0.88f);
                bool lid = (x >= size * 0.20f && x <= size * 0.80f && y >= size * 0.68f && y <= size * 0.77f);
                bool body = (x >= size * 0.27f && x <= size * 0.73f && y >= size * 0.16f && y <= size * 0.64f);
                bool slit1 = Mathf.Abs(x - (c - 2.5f)) < 0.8f && y >= size * 0.25f && y <= size * 0.56f;
                bool slit2 = Mathf.Abs(x - (c + 2.5f)) < 0.8f && y >= size * 0.25f && y <= size * 0.56f;
                bool draw = handle || lid || (body && !slit1 && !slit2);
                pix[y * size + x] = draw ? coral : Color.clear;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        return TrackOwnedTex(tex);
    }

    private Texture2D MakeVideoShutterTex(int size, bool isRecordingIcon)
    {
        var tex = TrackOwnedTex(new Texture2D(size, size, TextureFormat.RGBA32, false));
        tex.filterMode = FilterMode.Bilinear;
        var pix = new Color[size * size];
        float c = (size - 1) * 0.5f;
        float outerR = size * 0.47f;
        float ringInnerR = size * 0.40f;
        float dotR = size * 0.32f;
        float stopHalf = size * 0.19f;

        Color white = Color.white;
        Color red = new Color(0.90f, 0.16f, 0.16f, 1f);
        Color darkBg = new Color(0.08f, 0.05f, 0.04f, 0.55f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                if (dist > outerR)
                {
                    pix[y * size + x] = Color.clear;
                }
                else if (dist >= ringInnerR)
                {
                    pix[y * size + x] = white;
                }
                else if (isRecordingIcon)
                {
                    bool inSquare = Mathf.Abs(dx) <= stopHalf && Mathf.Abs(dy) <= stopHalf;
                    pix[y * size + x] = inSquare ? red : darkBg;
                }
                else
                {
                    pix[y * size + x] = dist <= dotR ? red : darkBg;
                }
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        return tex;
    }

    private Texture2D MakeReticleTex(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        var pix = new Color[width * height];
        Color gold = new Color(0.95f, 0.78f, 0.32f, 0.58f);
        Color diamondGold = new Color(0.95f, 0.78f, 0.32f, 0.48f);

        float pad = 4f;
        float minX = pad;
        float maxX = width - 1f - pad;
        float minY = pad;
        float maxY = height - 1f - pad;
        float bracketLen = Mathf.Min(width, height) * 0.16f;
        float halfThick = 1.6f;

        float cx = (width - 1f) * 0.5f;
        float cy = (height - 1f) * 0.5f;
        float diamondR = 8f;
        float diamondHalfThick = 1.1f;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float alpha = 0f;
                Color col = gold;

                // Distance to 4 corner L-brackets (capsule-like AA segments)
                float dSeg = 999f;
                // Top-left (in texture y-up: maxY)
                dSeg = Mathf.Min(dSeg, DistToSegment(x, y, minX, maxY, minX + bracketLen, maxY));
                dSeg = Mathf.Min(dSeg, DistToSegment(x, y, minX, maxY, minX, maxY - bracketLen));
                // Top-right
                dSeg = Mathf.Min(dSeg, DistToSegment(x, y, maxX, maxY, maxX - bracketLen, maxY));
                dSeg = Mathf.Min(dSeg, DistToSegment(x, y, maxX, maxY, maxX, maxY - bracketLen));
                // Bottom-left
                dSeg = Mathf.Min(dSeg, DistToSegment(x, y, minX, minY, minX + bracketLen, minY));
                dSeg = Mathf.Min(dSeg, DistToSegment(x, y, minX, minY, minX, minY + bracketLen));
                // Bottom-right
                dSeg = Mathf.Min(dSeg, DistToSegment(x, y, maxX, minY, maxX - bracketLen, minY));
                dSeg = Mathf.Min(dSeg, DistToSegment(x, y, maxX, minY, maxX, minY + bracketLen));

                alpha = Mathf.Clamp01(halfThick - dSeg + 0.65f);

                // Center hollow diamond
                float md = Mathf.Abs(x - cx) + Mathf.Abs(y - cy);
                float dDiamond = Mathf.Abs(md - diamondR) * 0.7071f;
                float diamondAlpha = Mathf.Clamp01(diamondHalfThick - dDiamond + 0.65f);
                if (diamondAlpha > alpha)
                {
                    alpha = diamondAlpha;
                    col = diamondGold;
                }

                pix[y * width + x] = alpha > 0f ? new Color(col.r, col.g, col.b, col.a * alpha) : Color.clear;
            }
        }

        tex.SetPixels(pix);
        tex.Apply(false, true);
        return TrackOwnedTex(tex);
    }

    private static float DistToSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float vx = bx - ax, vy = by - ay;
        float wx = px - ax, wy = py - ay;
        float lenSq = vx * vx + vy * vy;
        float t = lenSq > 0.0001f ? Mathf.Clamp01((wx * vx + wy * vy) / lenSq) : 0f;
        float dx = px - (ax + t * vx);
        float dy = py - (ay + t * vy);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private Texture2D MakePillTex(int width, int height, int radius, Color fill, Color border, int borderWidth)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pix = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float cx = Mathf.Clamp(x, radius - 0.5f, width - radius - 0.5f);
                float cy = Mathf.Clamp(y, radius - 0.5f, height - radius - 0.5f);
                float dist = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));

                float outerAlpha = Mathf.Clamp01(radius - dist + 0.65f);
                if (outerAlpha <= 0f)
                {
                    pix[y * width + x] = Color.clear;
                    continue;
                }

                float borderBlend = borderWidth > 0
                    ? Mathf.Clamp01(dist - (radius - borderWidth) + 0.5f)
                    : 0f;
                Color col = Color.Lerp(fill, border, borderBlend);
                col.a *= outerAlpha;
                pix[y * width + x] = col;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        return TrackOwnedTex(tex);
    }

    private Texture2D LoadTexture(string resourceName, string assetPath)
    {
        var tex = Resources.Load<Texture2D>(resourceName);
        if (tex != null) return tex;

#if UNITY_EDITOR
        tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        if (tex != null) return tex;
#endif

        string fullPath = Path.Combine(Application.dataPath, assetPath.Replace("Assets/", ""));
        if (File.Exists(fullPath))
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                var loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (loaded.LoadImage(bytes))
                {
                    return TrackOwnedTex(loaded);
                }
                Destroy(loaded);
            }
            catch {}
        }
        return null;
    }

    private Texture2D MakeTex(int width, int height, Color col)
    {
        var pix = new Color[width * height];
        for (int i = 0; i < pix.Length; i++) pix[i] = col;
        var result = TrackOwnedTex(new Texture2D(width, height));
        result.SetPixels(pix);
        result.Apply();
        return result;
    }

    private static readonly string[] IgnoredTargetKeywords = {
        "device", "observer", "camera", "arcamera", "pose", "anchor", "plane", "tracker", "ground", "world", "midair"
    };

    private static readonly string[] KnownCharacters = {
        "Arjuna", "Bagong", "Bima", "Gareng", "Gatotkaca",
        "Hanoman", "Karna", "Kresna", "Nakula", "Sadewa",
        "Puntadewa", "Rahwana", "Semar"
    };

    private static readonly System.Text.RegularExpressions.Regex CleanTargetRegex =
        new System.Text.RegularExpressions.Regex("(wayang_|_scaled|_target|\\.jpg|\\.png| 3D)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// Checks if a given target name belongs to an internal Vuforia system observer
    /// (e.g. DevicePoseBehaviour / DeviceObserver) rather than an actual Wayang card.
    /// </summary>
    public static bool IsIgnoredTarget(string name)
    {
        if (string.IsNullOrEmpty(name)) return true;
        for (int i = 0; i < IgnoredTargetKeywords.Length; i++)
        {
            if (name.IndexOf(IgnoredTargetKeywords[i], System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    /// <summary>
    /// Cleans and formats raw tracking target names (e.g. "wayang_arjuna_scaled")
    /// into clean, user-friendly character names (e.g. "Arjuna").
    /// Strictly filters out internal Vuforia devices, camera trackers, or non-card targets.
    /// </summary>
    public static string FormatWayangName(string rawName)
    {
        if (string.IsNullOrEmpty(rawName)) return "";
        if (IsIgnoredTarget(rawName)) return "";

        for (int i = 0; i < KnownCharacters.Length; i++)
        {
            if (rawName.IndexOf(KnownCharacters[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return KnownCharacters[i];
            }
        }

        // Fallback cleanup: strip prefixes, suffixes, file extensions
        string clean = CleanTargetRegex.Replace(rawName, "");
        clean = clean.Replace('_', ' ').Trim();
        if (clean.Length > 0 && !IsIgnoredTarget(clean))
        {
            return char.ToUpperInvariant(clean[0]) + (clean.Length > 1 ? clean.Substring(1) : "");
        }
        return "";
    }

    void Start()
    {
        RefreshObservers();
    }

    public void RefreshObservers()
    {
#if !UNITY_WEBGL
        if (isZapparScene || cachedMindarBridge != null)
        {
            imageTargets = System.Array.Empty<ImageTargetBehaviour>();
            cachedImageTargetNames = System.Array.Empty<string>();
            observers = System.Array.Empty<ObserverBehaviour>();
            cachedObserverNames = System.Array.Empty<string>();
            return;
        }

        var rawTargets = Object.FindObjectsByType<ImageTargetBehaviour>(FindObjectsInactive.Exclude);
        var activeTargets = new List<ImageTargetBehaviour>(rawTargets.Length);
        var targetNames = new List<string>(rawTargets.Length);
        for (int i = 0; i < rawTargets.Length; i++)
        {
            var it = rawTargets[i];
            if (it == null || !it.isActiveAndEnabled) continue;
            string formatted = FormatWayangName(it.TargetName);
            if (string.IsNullOrEmpty(formatted) && it.gameObject != null)
            {
                formatted = FormatWayangName(it.gameObject.name);
            }
            activeTargets.Add(it);
            targetNames.Add(formatted);
        }
        imageTargets = activeTargets.ToArray();
        cachedImageTargetNames = targetNames.ToArray();

        if (imageTargets.Length == 0)
        {
            var rawObservers = Object.FindObjectsByType<ObserverBehaviour>(FindObjectsInactive.Exclude);
            var activeObservers = new List<ObserverBehaviour>(rawObservers.Length);
            var observerNames = new List<string>(rawObservers.Length);
            for (int i = 0; i < rawObservers.Length; i++)
            {
                var obs = rawObservers[i];
                if (obs == null || !obs.isActiveAndEnabled || obs is DevicePoseBehaviour) continue;
                string formatted = FormatWayangName(obs.TargetName);
                if (string.IsNullOrEmpty(formatted) && obs.gameObject != null)
                {
                    formatted = FormatWayangName(obs.gameObject.name);
                }
                activeObservers.Add(obs);
                observerNames.Add(formatted);
            }
            observers = activeObservers.ToArray();
            cachedObserverNames = observerNames.ToArray();
        }
        else
        {
            observers = System.Array.Empty<ObserverBehaviour>();
            cachedObserverNames = System.Array.Empty<string>();
        }
#endif
    }

    public void NotifyTargetSeen(string targetName)
    {
        string formatted = FormatWayangName(targetName);
        if (!string.IsNullOrEmpty(formatted))
        {
            activeMindarTargets.Add(formatted);
            currentTrackedName = formatted;
            hasTrackedCard = true;
            lostGraceTimer = 0f;
        }
    }

    public void NotifyTargetLost(string targetName)
    {
        string formatted = FormatWayangName(targetName);
        if (!string.IsNullOrEmpty(formatted))
        {
            activeMindarTargets.Remove(formatted);
        }

        if (activeMindarTargets.Count > 0)
        {
            if (currentTrackedName == formatted || currentTrackedName == targetName || !activeMindarTargets.Contains(currentTrackedName))
            {
                foreach (var remaining in activeMindarTargets)
                {
                    currentTrackedName = remaining;
                    break;
                }
            }
            hasTrackedCard = true;
            lostGraceTimer = 0f;
        }
        else if (currentTrackedName == formatted || currentTrackedName == targetName)
        {
            hasTrackedCard = false;
        }
    }

    void Update()
    {
        if (!searchedMindarBridge)
        {
            searchedMindarBridge = true;
            cachedMindarBridge = FindAnyObjectByType<MindARBridge>();
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        if (cachedMindarBridge != null)
        {
            bool shouldPause = WayangCardGallery.IsOpen || isSettingsOpen || isCacheConfirmOpen || StartupAssetDownloader.IsModalActive;
            cachedMindarBridge.SetPaused(shouldPause);
        }
#endif
#if !UNITY_WEBGL
        if (!isZapparScene && cachedMindarBridge == null)
        {
            if (imageTargets == null && observers == null)
            {
                RefreshObservers();
            }

            // Check if any Vuforia card is currently tracked using pre-resolved target names (zero GC)
            bool hasVuforiaTargets = (imageTargets != null && imageTargets.Length > 0);
            if (!hasVuforiaTargets && observers != null)
            {
                for (int i = 0; i < observers.Length; i++)
                {
                    if (observers[i] != null && !(observers[i] is DevicePoseBehaviour))
                    {
                        hasVuforiaTargets = true;
                        break;
                    }
                }
            }

            if (hasVuforiaTargets)
            {
                bool anyTracked = false;
                string detectedCard = "";

                if (imageTargets != null && imageTargets.Length > 0)
                {
                    for (int i = 0; i < imageTargets.Length; i++)
                    {
                        var it = imageTargets[i];
                        if (it != null && it.isActiveAndEnabled && (it.TargetStatus.Status == Status.TRACKED || it.TargetStatus.Status == Status.EXTENDED_TRACKED))
                        {
                            string formatted = cachedImageTargetNames[i];
                            if (!string.IsNullOrEmpty(formatted))
                            {
                                anyTracked = true;
                                detectedCard = formatted;
                                break;
                            }
                        }
                    }
                }
                else if (observers != null)
                {
                    for (int i = 0; i < observers.Length; i++)
                    {
                        var obs = observers[i];
                        if (obs == null || !obs.isActiveAndEnabled || obs is DevicePoseBehaviour) continue;

                        if (obs.TargetStatus.Status == Status.TRACKED || obs.TargetStatus.Status == Status.EXTENDED_TRACKED)
                        {
                            string formatted = cachedObserverNames[i];
                            if (!string.IsNullOrEmpty(formatted))
                            {
                                anyTracked = true;
                                detectedCard = formatted;
                                break;
                            }
                        }
                    }
                }

                if (anyTracked && !string.IsNullOrEmpty(detectedCard))
                {
                    currentTrackedName = detectedCard;
                    hasTrackedCard = true;
                    lostGraceTimer = 0f;
                }
                else
                {
                    hasTrackedCard = false;
                    lostGraceTimer += Time.deltaTime;
                    if (lostGraceTimer > 0.8f)
                    {
                        currentTrackedName = "";
                    }
                }
            }
            else if (!hasTrackedCard && !string.IsNullOrEmpty(currentTrackedName))
            {
                lostGraceTimer += Time.deltaTime;
                if (lostGraceTimer > 0.8f)
                {
                    currentTrackedName = "";
                }
            }
        }
        else if (!hasTrackedCard && !string.IsNullOrEmpty(currentTrackedName))
        {
            lostGraceTimer += Time.deltaTime;
            if (lostGraceTimer > 0.8f)
            {
                currentTrackedName = "";
            }
        }
#else
        if (!hasTrackedCard && !string.IsNullOrEmpty(currentTrackedName))
        {
            lostGraceTimer += Time.deltaTime;
            if (lostGraceTimer > 0.8f)
            {
                currentTrackedName = "";
            }
        }
#endif

        string hintKey = (hasTrackedCard ? "__TRACKED__" : "__HINT__") + "_" + LanguageSwitcher.GlobalLanguageIndex;
        if (!string.Equals(hintKey, lastHintStateKey))
        {
            lastHintStateKey = hintKey;
            hintVisibleTimer = hasTrackedCard ? 0f : 3.5f;
        }
        if (hintVisibleTimer > 0f)
        {
            hintVisibleTimer -= Time.deltaTime;
        }

        targetHintAlpha = (!hasTrackedCard && hintVisibleTimer > 0f && !isRecordingVideo) ? 1f : 0f;
        hintAlpha = Mathf.MoveTowards(hintAlpha, targetHintAlpha, Time.deltaTime * 3.5f);

        float targetReticleAlpha = (!showCenterReticle || (hideReticleWhenTracked && hasTrackedCard)) ? 0f : 0.9f;
        reticleAlpha = Mathf.MoveTowards(reticleAlpha, targetReticleAlpha, Time.deltaTime * 4.0f);

        // Flash fade out
        if (flashAlpha > 0.01f)
        {
            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.deltaTime * 4.0f);
        }

        // Toast timer
        if (toastTimer > 0f)
        {
            toastTimer -= Time.deltaTime;
        }

        // Swipe gesture to switch between Photo & Video modes in the bottom HUD region
        HandleCaptureModeSwipe();
    }

    private void HandleCaptureModeSwipe()
    {
        if (!showSnapshotButton || isRecordingVideo || isCapturing || IsScreenshotPreviewActive || isVideoPreviewActive || StartupAssetDownloader.IsModalActive || isSettingsOpen || isCacheConfirmOpen || WayangCardGallery.IsOpen || isPairInteracting)
        {
            isSwipeTracking = false;
            return;
        }

        bool pressed = false;
        bool released = false;
        Vector2 pos = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
        if (Pointer.current != null)
        {
            pressed = Pointer.current.press.wasPressedThisFrame;
            released = Pointer.current.press.wasReleasedThisFrame;
            pos = Pointer.current.position.ReadValue();
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.touchCount > 0)
        {
            Touch t = Input.GetTouch(0);
            pressed = t.phase == TouchPhase.Began;
            released = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
            pos = t.position;
        }
        else
        {
            pressed = Input.GetMouseButtonDown(0);
            released = Input.GetMouseButtonUp(0);
            pos = Input.mousePosition;
        }
#endif

        if (pressed && pos.y <= Screen.height * 0.42f)
        {
            isSwipeTracking = true;
            swipeStartPos = pos;
        }
        else if (isSwipeTracking && released)
        {
            isSwipeTracking = false;
            float dx = pos.x - swipeStartPos.x;
            float dy = Mathf.Abs(pos.y - swipeStartPos.y);
            float minSwipe = Mathf.Max(45f, Screen.width * 0.08f);

            if (Mathf.Abs(dx) >= minSwipe && Mathf.Abs(dx) > dy * 1.2f)
            {
                if (dx < 0f && currentCaptureMode != CaptureMode.Video)
                {
                    SetCaptureMode(CaptureMode.Video);
                }
                else if (dx > 0f && currentCaptureMode != CaptureMode.Photo)
                {
                    SetCaptureMode(CaptureMode.Photo);
                }
            }
        }
    }

    public void SetCaptureMode(CaptureMode mode)
    {
        if (currentCaptureMode == mode || isRecordingVideo) return;
        currentCaptureMode = mode;

        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayButtonClick();
        }
#if UNITY_ANDROID || UNITY_IOS
        try { Handheld.Vibrate(); } catch {}
#endif
    }

    void OnGUI()
    {
        if (UseUGUI)
        {
            if (GetComponent<ARGuidanceHUD_UGUI>() == null)
            {
                gameObject.AddComponent<ARGuidanceHUD_UGUI>();
            }
            return;
        }

        // When capturing a screenshot or when the startup asset download modal is active, hide HUD
        if (hideUIForCapture || StartupAssetDownloader.IsModalActive)
        {
            return;
        }

        if (reticleTex == null || pillBgTex == null) CreateTextures();

        // Responsive scaling: combine DPI scale with resolution scale so UI is never microscopic on high-res displays/PC Game View
        float dpiScale = Screen.dpi > 0 ? (Screen.dpi / 160f) : 1f;
        float resScale = Mathf.Min(Screen.width, Screen.height) / 540f; // 540p baseline
        float mobileBoost = isMobileDevice ? 1.25f : 1.1f;
        float scale = Mathf.Clamp(Mathf.Max(dpiScale, resScale) * mobileBoost, 1.2f, 3.2f);

        InitStyles(scale);

        if (IsScreenshotPreviewActive && pendingScreenshotTex != null)
        {
            DrawScreenshotPreviewOverlay(scale);

            if (flashAlpha > 0.01f && flashWhiteTex != null)
            {
                Color oldC = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, flashAlpha);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), flashWhiteTex);
                GUI.color = oldC;
            }
            return;
        }

        if (isVideoPreviewActive && !string.IsNullOrEmpty(pendingVideoPath))
        {
            DrawVideoPreviewOverlay(scale);
            return;
        }

        if (isCacheConfirmOpen)
        {
            DrawCacheConfirmOverlay(scale);
            return;
        }

        // Mobile-first Safe Area Insets (guards against notches, dynamic islands, punch holes, home bars)
        Rect safeArea = Screen.safeArea;
        float safeTop = Screen.height - (safeArea.y + safeArea.height);
        float safeBottom = safeArea.y;
        float safeLeft = safeArea.x;
        float safeRight = Screen.width - (safeArea.x + safeArea.width);

        float topMargin = Mathf.Max(safeTop, 10f * scale);
        float bottomMargin = Mathf.Max(safeBottom, 12f * scale);
        float leftMargin = Mathf.Max(safeLeft, 10f * scale);
        float rightMargin = Mathf.Max(safeRight, 10f * scale);

        float topBarY = topMargin;
        float topBarHeight = Mathf.Max(38f * scale, 42f);

        // 1. Top-Left: Simple Mobile Language Pill showing Current Country's Flag
        float langPillWidth = 0f;
        if (showLanguageButton)
        {
            GetLanguagePillData(out Texture2D curFlag, out string curCode);

            if (!string.Equals(curCode, lastCodeCalcText) || !Mathf.Approximately(scale, lastCodeCalcScale))
            {
                lastCodeCalcText = curCode;
                lastCodeCalcScale = scale;
                reusableCodeContent.text = curCode;
                cachedCodeSize = langPillLabelStyle.CalcSize(reusableCodeContent);
            }
            Vector2 codeSize = cachedCodeSize;
            float flagH = topBarHeight * 0.52f;
            float flagW = Mathf.Round(flagH * 1.5f); // 3:2 flag aspect ratio
            float padX = 10f * scale;
            float spacing = 6f * scale;

            langPillWidth = padX + flagW + spacing + codeSize.x + padX;
            Rect langPillRect = new Rect(leftMargin, topBarY, langPillWidth, topBarHeight);

            // Interactive pill button
            if (GUI.Button(langPillRect, GUIContent.none, langPillBtnStyle))
            {
                OnLanguageButtonClicked();
            }

            // Flag icon centered vertically on left
            float flagX = langPillRect.x + padX;
            float flagY = langPillRect.y + (topBarHeight - flagH) * 0.5f;
            Rect flagRect = new Rect(flagX, flagY, flagW, flagH);
            if (curFlag != null)
            {
                GUI.DrawTexture(flagRect, curFlag, ScaleMode.ScaleToFit);
            }

            // Country code label on right of flag
            float labelX = flagX + flagW + spacing;
            float labelW = langPillRect.xMax - labelX - padX + 2f;
            Rect labelRect = new Rect(labelX, langPillRect.y, labelW, topBarHeight);
            GUI.Label(labelRect, curCode, langPillLabelStyle);
        }

        // 2. Top-Right: Front/Back Camera Switch Button (hidden on WebGL)
#if !UNITY_WEBGL
        float camBtnSize = topBarHeight;
        if (showCameraSwitchButton)
        {
            Rect camSwitchRect = new Rect(Screen.width - rightMargin - camBtnSize, topBarY, camBtnSize, camBtnSize);

            if (GUI.Button(camSwitchRect, GUIContent.none, camSwitchBtnStyle))
            {
                SwitchCameraFacing();
            }
        }
#endif

        // 3. Top-Middle: Download 3D Models Icon Button (Just a clean download icon)
        if (!isRecordingVideo && downloadBadgeStyle != null)
        {
            float dlBtnSize = topBarHeight;
            float dlBtnX = Screen.width - rightMargin - dlBtnSize;
#if !UNITY_WEBGL
            if (showCameraSwitchButton)
            {
                dlBtnX -= (camBtnSize + 10f * scale);
            }
#endif
            float dlBtnY = topBarY;
            Rect dlRect = new Rect(dlBtnX, dlBtnY, dlBtnSize, dlBtnSize);

            if (GUI.Button(dlRect, GUIContent.none, downloadBadgeStyle))
            {
                if (StartupAssetDownloader.Instance != null)
                {
                    StartupAssetDownloader.Instance.OpenPrompt();
                }
            }
        }

        // 4. Bottom Controls: Title / Guidance Banner Centered at Bottom
        float bottomMarginSafe = Mathf.Max(bottomMargin, 12f * scale);
        bool isCardTracked = (hasTrackedCard || lostGraceTimer < 0.6f) && !string.IsNullOrEmpty(currentTrackedName);
        string defaultHint;
        switch (LanguageSwitcher.GlobalLanguageIndex)
        {
            case 1:
                defaultHint = "✦  Point camera at Wayang card  ✦";
                break;
            case 2:
                defaultHint = "✦  Arahna kamera marang kertu Wayang  ✦";
                break;
            default:
                defaultHint = "✦  Arahkan kamera ke kartu Wayang  ✦";
                break;
        }
        string message = isCardTracked ? currentTrackedName : defaultHint;
        GUIStyle labelStyle = isCardTracked ? wayangNameStyle : hintLabelStyle;

        float maxBannerWidth = Screen.width - (leftMargin + rightMargin) - (20f * scale);
        if (!string.Equals(message, lastBannerCalcText) || isCardTracked != lastBannerTrackedState || !Mathf.Approximately(scale, lastBannerCalcScale))
        {
            lastBannerCalcText = message;
            lastBannerTrackedState = isCardTracked;
            lastBannerCalcScale = scale;
            reusableBannerContent.text = message;
            cachedBannerContentSize = labelStyle.CalcSize(reusableBannerContent);
        }
        Vector2 contentSize = cachedBannerContentSize;
        float bannerWidth = Mathf.Clamp(contentSize.x + (isCardTracked ? 48f * scale : 36f * scale), 130f * scale, maxBannerWidth);
        float bannerHeight = (isCardTracked ? 38f : 40f) * scale;
        float bannerX = (Screen.width - bannerWidth) * 0.5f;

        // 5. Capture Mode Switcher ([ Photo | Video ]) & Shutter Button anchored at the bottom-center
        float modeBarHeight = showSnapshotButton ? Mathf.Max(26f * scale, 28f) : 0f;
        float modeBarGap = showSnapshotButton ? (4f * scale) : 0f;
        float shutterSize = Mathf.Max(58f * scale, 60f);
        float shutterX = (Screen.width - shutterSize) * 0.5f;
        float modeBarY = Screen.height - modeBarHeight - bottomMarginSafe;
        float shutterY = showSnapshotButton ? (modeBarY - shutterSize - modeBarGap) : (Screen.height - bottomMarginSafe);
        Rect shutterRect = new Rect(shutterX, shutterY, shutterSize, shutterSize);

        // Guidance Banner floats above the shutter button (clamped for landscape safety)
        float bannerY = Mathf.Max(topBarY + topBarHeight + (6f * scale), shutterY - bannerHeight - (8f * scale));

        // 5b. Centered Rectangular AR Reticle matching Wayang card aspect ratio (3:4 portrait)
        if (showCenterReticle && reticleAlpha > 0.01f && reticleTex != null && Event.current.type == EventType.Repaint)
        {
            const float cardAspect = 1.34f; // Wayang card height / width
            float halfCenterY = Screen.height * 0.5f;
            float topClearance = (halfCenterY - (topBarY + topBarHeight) - (10f * scale)) * 2f;
            float bottomClearance = (shutterY - halfCenterY - (10f * scale)) * 2f;
            float maxClearHeight = Mathf.Min(topClearance, bottomClearance);
            float maxClearWidth = Mathf.Max(60f, Screen.width - leftMargin - rightMargin - (24f * scale));

            if (maxClearHeight >= 60f)
            {
                float desiredWidth = Mathf.Min(Screen.width, Screen.height) * 0.46f;
                float reticleWidth = Mathf.Clamp(desiredWidth, 50f, Mathf.Min(maxClearWidth, maxClearHeight / cardAspect));
                float reticleHeight = reticleWidth * cardAspect;

                Rect reticleRect = new Rect(
                    (Screen.width - reticleWidth) * 0.5f,
                    halfCenterY - (reticleHeight * 0.5f),
                    reticleWidth,
                    reticleHeight
                );

                Color prevColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, reticleAlpha);
                GUI.DrawTexture(reticleRect, reticleTex, ScaleMode.StretchToFill);
                GUI.color = prevColor;
            }
        }

        if (showSnapshotButton)
        {
            if (currentCaptureMode == CaptureMode.Photo)
            {
                if (GUI.Button(shutterRect, GUIContent.none, shutterBtnStyle))
                {
                    CapturePhoto();
                }
            }
            else
            {
                Texture2D vidTex = isRecordingVideo ? videoStopIconTex : videoRecIconTex;
                if (GUI.Button(shutterRect, GUIContent.none, GUIStyle.none))
                {
                    ToggleVideoRecording();
                }
                if (vidTex != null && Event.current.type == EventType.Repaint)
                {
                    GUI.DrawTexture(shutterRect, vidTex, ScaleMode.ScaleToFit);
                }
            }

            // Swipeable / Tappable [ Photo | Video ] Mode Pill
            if (!isRecordingVideo)
            {
                float pillW = 132f * scale;
                float pillX = (Screen.width - pillW) * 0.5f;
                Rect modePillRect = new Rect(pillX, modeBarY, pillW, modeBarHeight);
                GUI.Box(modePillRect, GUIContent.none, modePillBgStyle);

                string photoLabel = LanguageSwitcher.GlobalLanguageIndex == 1 ? "Photo" : "Foto";
                string videoLabel = "Video";
                float pad = 3f * scale;
                float halfW = (pillW - pad * 2f) * 0.5f;

                Rect photoRect = new Rect(pillX + pad, modeBarY + pad, halfW, modeBarHeight - pad * 2f);
                Rect videoRect = new Rect(pillX + pad + halfW, modeBarY + pad, halfW, modeBarHeight - pad * 2f);

                if (GUI.Button(photoRect, photoLabel, currentCaptureMode == CaptureMode.Photo ? modeBtnActiveStyle : modeBtnInactiveStyle))
                {
                    SetCaptureMode(CaptureMode.Photo);
                }
                if (GUI.Button(videoRect, videoLabel, currentCaptureMode == CaptureMode.Video ? modeBtnActiveStyle : modeBtnInactiveStyle))
                {
                    SetCaptureMode(CaptureMode.Video);
                }
            }
        }

        // 6. Floating Guidance Pill (Only shown when no card is tracked; hidden during scan)
        if (showTrackingHint && !isCardTracked && hintAlpha > 0.01f)
        {
            Color oldColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, hintAlpha);

            Rect bannerRect = new Rect(bannerX, bannerY, bannerWidth, bannerHeight);
            GUI.Box(bannerRect, GUIContent.none, hintBoxStyle);

            // Subtle depth shadow under the text for crisp readability against any AR camera background
            GUI.color = new Color(0.04f, 0.02f, 0.01f, hintAlpha * 0.85f);
            Rect shadowRect = new Rect(bannerX + 1.2f * scale, bannerY + 1.2f * scale, bannerWidth, bannerHeight);
            GUI.Label(shadowRect, message, labelStyle);

            // Radiant warm orange/amber text
            GUI.color = new Color(1f, 1f, 1f, hintAlpha);
            GUI.Label(bannerRect, message, labelStyle);

            GUI.color = oldColor;
        }

        // 6. Toast Notification Banner (Appears below top bar)
        if (toastTimer > 0f && !string.IsNullOrEmpty(toastMessage))
        {
            float toastWidth = Mathf.Min(Screen.width - (leftMargin + rightMargin), 320f * scale);
            float toastHeight = 36f * scale;
            float toastX = (Screen.width - toastWidth) * 0.5f;
            float toastY = topBarY + topBarHeight + (10f * scale);

            Rect toastRect = new Rect(toastX, toastY, toastWidth, toastHeight);
            GUI.Box(toastRect, GUIContent.none, toastBoxStyle);
            GUI.Label(toastRect, toastMessage, toastLabelStyle);
        }

        // 7. Camera Screen Flash Animation
        if (flashAlpha > 0.01f && flashWhiteTex != null)
        {
            Color oldC = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, flashAlpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), flashWhiteTex);
            GUI.color = oldC;
        }
    }

    /// <summary>
    /// Retrieves current country flag texture and code for the mobile pill button.
    /// Index 0: Indonesian (🇮🇩 Flag_ID, "ID ▾")
    /// Index 1: English (🇬🇧 Flag_UK, "EN ▾")
    /// Index 2: Aksara Jawa (🚩 Flag_Jawa, "JV ▾")
    /// </summary>
    private void GetLanguagePillData(out Texture2D flagTex, out string codeLabel)
    {
        int index = LanguageSwitcher.GlobalLanguageIndex;
        switch (index)
        {
            case 0:
                flagTex = flagIdTex;
                codeLabel = "ID";
                break;
            case 1:
                flagTex = flagUkTex;
                codeLabel = "EN";
                break;
            case 2:
                flagTex = flagJawaTex;
                codeLabel = "JV";
                break;
            default:
                flagTex = flagIdTex;
                codeLabel = "ID";
                break;
        }
    }

    /// <summary>
    /// Mirrors the exact text shown on the physical 3D button (next language target).
    /// </summary>
    private string GetLanguageButtonLabel()
    {
        int index = LanguageSwitcher.GlobalLanguageIndex;
        switch (index)
        {
            case 0: return "English";
            case 1: return "Aksara Jawa";
            case 2: return "Bahasa Indonesia";
            default: return "English";
        }
    }

    private void DrawCacheConfirmOverlay(float scale)
    {
        if (flashWhiteTex != null)
        {
            Color oldC = GUI.color;
            GUI.color = new Color(0.03f, 0.02f, 0.02f, 0.72f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), flashWhiteTex);
            GUI.color = oldC;
        }

        float cardW = Mathf.Min(Screen.width - 32f * scale, 310f * scale);
        float cardH = 156f * scale;
        float cardX = (Screen.width - cardW) * 0.5f;
        float cardY = (Screen.height - cardH) * 0.5f;
        GUI.Box(new Rect(cardX, cardY, cardW, cardH), GUIContent.none, pillBgTex != null ? hintBoxStyle : GUI.skin.box);

        int lang = LanguageSwitcher.GlobalLanguageIndex;
        string title = lang == 1 ? "Clear Model Cache?" : (lang == 2 ? "Busak Cache Model?" : "Hapus Cache Model?");
        string body = lang == 1
            ? "3D models will be re-downloaded."
            : (lang == 2 ? "Model 3D bakal diundhuh maneh." : "Model 3D akan diunduh ulang.");
        string cancelLbl = lang == 1 ? "Cancel" : "Batal";
        string confirmLbl = lang == 1 ? "Clear" : (lang == 2 ? "Busak" : "Hapus");

        float pad = 16f * scale;
        GUI.Label(new Rect(cardX + pad, cardY + pad, cardW - pad * 2f, 28f * scale), title, wayangNameStyle);
        GUI.Label(new Rect(cardX + pad, cardY + pad + 32f * scale, cardW - pad * 2f, 32f * scale), body, toastLabelStyle);

        float gap = 10f * scale;
        float btnW = (cardW - pad * 2f - gap) * 0.5f;
        float btnH = 38f * scale;
        float btnY = cardY + cardH - pad - btnH;

        if (cacheCancelBtnStyle == null || cacheCancelBtnStyle.normal.background == null)
        {
            cacheCancelBtnStyle = new GUIStyle(GUI.skin.button);
            cacheCancelBtnStyle.normal.background = cacheCancelPillTex;
            cacheCancelBtnStyle.hover.background = cacheCancelPillTex;
            cacheCancelBtnStyle.active.background = cacheCancelPillTex;
            cacheCancelBtnStyle.normal.textColor = Color.white;
            cacheCancelBtnStyle.hover.textColor = Color.white;
            cacheCancelBtnStyle.active.textColor = Color.white;
            cacheCancelBtnStyle.alignment = TextAnchor.MiddleCenter;
            cacheCancelBtnStyle.fontStyle = FontStyle.Bold;
            cacheCancelBtnStyle.border = new RectOffset(20, 20, 20, 20);
        }
        cacheCancelBtnStyle.fontSize = Mathf.RoundToInt(14f * scale);

        if (cacheConfirmBtnStyle == null || cacheConfirmBtnStyle.normal.background == null)
        {
            cacheConfirmBtnStyle = new GUIStyle(GUI.skin.button);
            cacheConfirmBtnStyle.normal.background = cacheConfirmPillTex;
            cacheConfirmBtnStyle.hover.background = cacheConfirmPillTex;
            cacheConfirmBtnStyle.active.background = cacheConfirmPillTex;
            cacheConfirmBtnStyle.normal.textColor = Color.white;
            cacheConfirmBtnStyle.hover.textColor = Color.white;
            cacheConfirmBtnStyle.active.textColor = Color.white;
            cacheConfirmBtnStyle.alignment = TextAnchor.MiddleCenter;
            cacheConfirmBtnStyle.fontStyle = FontStyle.Bold;
            cacheConfirmBtnStyle.border = new RectOffset(20, 20, 20, 20);
        }
        cacheConfirmBtnStyle.fontSize = Mathf.RoundToInt(14f * scale);

        if (GUI.Button(new Rect(cardX + pad, btnY, btnW, btnH), cancelLbl, cacheCancelBtnStyle))
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            isCacheConfirmOpen = false;
        }
        if (GUI.Button(new Rect(cardX + pad + btnW + gap, btnY, btnW, btnH), confirmLbl, cacheConfirmBtnStyle))
        {
            isCacheConfirmOpen = false;
            ClearModelCacheAndReload();
        }
    }

    public void OpenCacheConfirm()
    {
        isCacheConfirmOpen = true;
    }

    public void OpenSettings()
    {
        isSettingsOpen = true;
    }

    public void CloseSettings()
    {
        isSettingsOpen = false;
    }

    public void ToggleHideExtraCardUI()
    {
        SetHideExtraCardUI(!hideExtraCardUI);
    }

    public void SetHideExtraCardUI(bool hide)
    {
        if (hideExtraCardUI == hide) return;
        hideExtraCardUI = hide;
        ApplyHideExtraCardUI();
    }

    public void SetPairInteracting(bool interacting)
    {
        isPairInteracting = interacting;
    }

    public void ApplyHideExtraCardUI()
    {
        var loaders = FindObjectsByType<RemoteModelLoader>(FindObjectsInactive.Include);
        for (int i = 0; i < loaders.Length; i++)
        {
            var loader = loaders[i];
            if (loader == null) continue;
            Transform cardTf = loader.transform;
            for (int c = 0; c < cardTf.childCount; c++)
            {
                Transform child = cardTf.GetChild(c);
                if (child == null) continue;
                if (loader.LoadedModel != null && child.gameObject == loader.LoadedModel) continue;

                string n = child.name;
                if (n == "Description" || n == "Frame Description" || n == "NamePlate" || n == "tombol")
                {
                    if (!hideExtraCardUI)
                    {
                        var mindar = loader.GetComponent<MindARImageTarget>();
                        if (mindar != null && !mindar.IsTracked) continue;

                        // Revealing: activate and trigger smooth pop-in reveal
                        if (!child.gameObject.activeSelf)
                        {
                            child.gameObject.SetActive(true);
                            var reveal = child.GetComponent<SmoothCardReveal>();
                            if (reveal == null) reveal = child.gameObject.AddComponent<SmoothCardReveal>();
                            reveal.playChimeOnReveal = false; // Don't spam audio on UI toggle
                            reveal.TriggerReveal();
                        }
                    }
                    else
                    {
                        // Hiding: deactivate
                        child.gameObject.SetActive(false);
                    }
                }
            }
        }
    }

    public void ClearModelCacheAndReload()
    {
        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayButtonClick();
        }
#if UNITY_ANDROID || UNITY_IOS
        try { Handheld.Vibrate(); } catch {}
#endif

        RemoteWayangConfig.RefreshCacheBustToken();

#if !UNITY_WEBGL || UNITY_EDITOR
        try
        {
            string cacheDir = StartupAssetDownloader.GetCacheDirectory();
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, true);
            }
            StartupAssetDownloader.InvalidateCacheStatus();
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[ARGuidanceHUD] Clear cache warning: " + ex.Message);
        }
#endif

        var loaders = Object.FindObjectsByType<RemoteModelLoader>(FindObjectsInactive.Include);
        for (int i = 0; i < loaders.Length; i++)
        {
            if (loaders[i] != null)
            {
                loaders[i].ResetAndReloadIfNeeded();
            }
        }
        if (WayangCardGallery.Instance != null)
        {
            WayangCardGallery.Instance.ClearCachedModels();
        }

        string msg;
        switch (LanguageSwitcher.GlobalLanguageIndex)
        {
            case 1: msg = "Cache cleared. Models will reload."; break;
            case 2: msg = "Cache diresiki. Modhel bakal dimuat maneh."; break;
            default: msg = "Cache dibersihkan. Model akan dimuat ulang."; break;
        }
        ShowToast(msg, 2.5f);
    }

    private void OnLanguageButtonClicked()
    {
        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayButtonClick();
        }

#if UNITY_ANDROID || UNITY_IOS
        try { Handheld.Vibrate(); } catch {}
#endif

        int nextIndex = (LanguageSwitcher.GlobalLanguageIndex + 1) % 3;
        LanguageSwitcher.SetGlobalLanguage(nextIndex);

        string toastLang = nextIndex == 0 ? "ID Bahasa Indonesia" : (nextIndex == 1 ? "EN English" : "JV Basa Jawa");
        ShowToast(toastLang, 1.6f);
    }

    /// <summary>
    /// Switches between Front and Back camera. Supports ZapparARScene and MindAR WebGL
    /// across WebGL/mobile/Editor and desktop webcams for Vuforia.
    /// </summary>
    public void SwitchCameraFacing()
    {
        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayButtonClick();
        }

        ZapparBaseCamera zapparCam = FindAnyObjectByType<ZapparBaseCamera>();
        if (zapparCam != null)
        {
            bool nextFront = !zapparCam.FrontFacingCamera;
#if UNITY_EDITOR
            int camCount = Z.CameraCount();
            if (camCount > 1)
            {
                string currentId = zapparCam.EditorCameraId;
                string chosenName = null;
                for (int i = 0; i < camCount; i++)
                {
                    if (Z.CameraUserFacing(i) == nextFront)
                    {
                        chosenName = Z.CameraName(i);
                        break;
                    }
                }
                if (string.IsNullOrEmpty(chosenName))
                {
                    for (int i = 0; i < camCount; i++)
                    {
                        string candidate = Z.CameraName(i);
                        if (!string.Equals(candidate, currentId, System.StringComparison.Ordinal))
                        {
                            chosenName = candidate;
                            break;
                        }
                    }
                }
                if (!string.IsNullOrEmpty(chosenName))
                {
                    zapparCam.EditorCameraId = chosenName;
                }
            }
#endif
            bool switched = nextFront
                ? zapparCam.SwitchToFrontCameraMode(true)
                : zapparCam.SwitchToRearCameraMode(false);
            if (!switched)
            {
                ShowToast(LanguageSwitcher.GlobalLanguageIndex == 1
                    ? "Camera is initializing..."
                    : (LanguageSwitcher.GlobalLanguageIndex == 2 ? "Kamera lagi disiapake..." : "Kamera sedang disiapkan..."), 1.8f);
                return;
            }

            isFrontCamera = zapparCam.FrontFacingCamera;
            Debug.Log($"[ARGuidanceHUD] Zappar camera switched to: {(isFrontCamera ? "Front" : "Back")}");
            return;
        }

        MindARBridge mindarBridge = FindAnyObjectByType<MindARBridge>();
        if (mindarBridge != null)
        {
            isFrontCamera = !isFrontCamera;
            mindarBridge.SwitchCamera();
            Debug.Log($"[ARGuidanceHUD] MindAR camera switched to: {(isFrontCamera ? "Front" : "Back")}");
            return;
        }

#if UNITY_ANDROID || UNITY_IOS || UNITY_WEBGL
#if UNITY_ANDROID || UNITY_IOS
        try { Handheld.Vibrate(); } catch {}
#endif
        string rearOnlyMsg;
        switch (LanguageSwitcher.GlobalLanguageIndex)
        {
            case 1: rearOnlyMsg = "📷 AR tracking requires the rear camera"; break;
            case 2: rearOnlyMsg = "📷 Pelacakan AR mung nganggo kamera mburi"; break;
            default: rearOnlyMsg = "📷 Pelacakan AR hanya mendukung kamera belakang"; break;
        }
        ShowToast(rearOnlyMsg, 2.5f);
        return;
#else
        isFrontCamera = !isFrontCamera;

        // Query available video devices
        WebCamDevice[] devices = WebCamTexture.devices;
        string selectedDevice = null;

        if (devices != null && devices.Length > 0)
        {
            // Search for device matching desired facing direction
            for (int i = 0; i < devices.Length; i++)
            {
                if (devices[i].isFrontFacing == isFrontCamera)
                {
                    selectedDevice = devices[i].name;
                    break;
                }
            }

            // Fallback if isFrontFacing not flagged explicitly
            if (string.IsNullOrEmpty(selectedDevice))
            {
                if (devices.Length > 1)
                {
                    int currentIdx = 0;
#if UNITY_EDITOR
                    string curName = VuforiaConfiguration.Instance.WebCam.DeviceNameSetInEditor;
                    for (int i = 0; i < devices.Length; i++)
                    {
                        if (devices[i].name == curName) { currentIdx = i; break; }
                    }
#endif
                    int nextIdx = (currentIdx + 1) % devices.Length;
                    selectedDevice = devices[nextIdx].name;
                }
                else
                {
                    selectedDevice = devices[0].name;
                }
            }
        }

#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(selectedDevice))
        {
            VuforiaConfiguration.Instance.WebCam.DeviceNameSetInEditor = selectedDevice;
        }
#endif

        // Restart Vuforia camera feed to switch active hardware sensor
        if (VuforiaBehaviour.Instance != null && VuforiaBehaviour.Instance.enabled)
        {
            VuforiaBehaviour.Instance.enabled = false;
            VuforiaBehaviour.Instance.enabled = true;
        }

        // On single webcam PC setups or Editor, synchronize flip corrector so front camera displays in natural selfie perspective
        var flipCorrector = Object.FindAnyObjectByType<WebcamFlipCorrector>();
        if (flipCorrector != null)
        {
            flipCorrector.flipHorizontal = isFrontCamera;
        }

        string facingToast;
        switch (LanguageSwitcher.GlobalLanguageIndex)
        {
            case 1:
                facingToast = isFrontCamera ? "📷 Front Camera" : "📷 Back Camera";
                break;
            case 2:
                facingToast = isFrontCamera ? "📷 Kamera Ngarep" : "📷 Kamera Mburi";
                break;
            default:
                facingToast = isFrontCamera ? "📷 Kamera Depan" : "📷 Kamera Belakang";
                break;
        }
        ShowToast(facingToast, 1.8f);
        Debug.Log($"[ARGuidanceHUD] Kamera beralih ke: {(isFrontCamera ? "Front" : "Back")} (Device: {selectedDevice ?? "Default"})");
#endif
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void WayangSavePngToBrowser(byte[] data, int length, string fileName, int langIdx);

    [DllImport("__Internal")]
    private static extern int WayangStartVideoRecording(int langIdx);

    [DllImport("__Internal")]
    private static extern int WayangStopVideoRecording();
#endif

    /// <summary>
    /// Snaps a clean AR photo without any UI buttons, caches it locally, shows a preview, and lets the user save it.
    /// </summary>
    public void CapturePhoto()
    {
        if (isCapturing) return;
        StartCoroutine(CapturePhotoRoutine());
    }

    private IEnumerator CapturePhotoRoutine()
    {
        isCapturing = true;

        // Feedback sound & haptic
        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayCameraShutter();
        }

#if UNITY_ANDROID || UNITY_IOS
        try { Handheld.Vibrate(); } catch {}
#endif

        Texture2D screenTex = null;
        byte[] pngBytes = null;

        try
        {
            // Hide UI for a pristine, clean photo
            hideUIForCapture = true;
            yield return null;
            yield return new WaitForEndOfFrame();

            int w = Mathf.Max(1, Screen.width);
            int h = Mathf.Max(1, Screen.height);

            // Primary capture: ReadPixels from active backbuffer (reliable on URP Android & WebGL)
            try
            {
                RenderTexture.active = null;
                screenTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                screenTex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                screenTex.Apply(false, false);
                pngBytes = ImageConversion.EncodeToPNG(screenTex);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[ARGuidanceHUD] ReadPixels capture failed, trying ScreenCapture fallback: " + ex.Message);
                if (screenTex != null)
                {
                    Destroy(screenTex);
                    screenTex = null;
                }
                pngBytes = null;
            }

            // Fallback capture: ScreenCapture.CaptureScreenshotAsTexture
            if (screenTex == null || pngBytes == null || pngBytes.Length == 0)
            {
                try
                {
                    Texture2D fallbackTex = ScreenCapture.CaptureScreenshotAsTexture();
                    if (fallbackTex != null)
                    {
                        byte[] fallbackBytes = ImageConversion.EncodeToPNG(fallbackTex);
                        if (fallbackBytes != null && fallbackBytes.Length > 0)
                        {
                            screenTex = fallbackTex;
                            pngBytes = fallbackBytes;
                        }
                        else
                        {
                            Destroy(fallbackTex);
                        }
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogError("[ARGuidanceHUD] ScreenCapture fallback failed: " + ex.Message);
                }
            }
        }
        finally
        {
            hideUIForCapture = false;
            isCapturing = false;
        }

        if (screenTex == null || pngBytes == null || pngBytes.Length == 0)
        {
            if (screenTex != null) Destroy(screenTex);
            string failToast;
            switch (LanguageSwitcher.GlobalLanguageIndex)
            {
                case 1: failToast = "⚠ Failed to capture photo"; break;
                case 2: failToast = "⚠ Gagal njupuk foto"; break;
                default: failToast = "⚠ Gagal mengambil foto"; break;
            }
            ShowToast(failToast, 2.2f);
            yield break;
        }

        // Save immediately to the app's own cache directory (native/editor only)
        string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string fileDisplayName = $"WayangAR_{timestamp}.png";
        string cachedPath = "";
#if !UNITY_WEBGL || UNITY_EDITOR
        try
        {
            string cacheDir = Path.Combine(Application.persistentDataPath, "Screenshots");
            if (!Directory.Exists(cacheDir)) Directory.CreateDirectory(cacheDir);
            cachedPath = Path.Combine(cacheDir, fileDisplayName);
            File.WriteAllBytes(cachedPath, pngBytes);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[ARGuidanceHUD] Cache write warning: " + ex.Message);
        }
#endif

        DiscardPendingScreenshot(deleteCachedFile: true);
        flashAlpha = 0.85f;
#if UNITY_WEBGL && !UNITY_EDITOR
        if (FindAnyObjectByType<MindARBridge>() != null)
        {
            Destroy(screenTex);
            try
            {
                WayangSavePngToBrowser(pngBytes, pngBytes.Length, fileDisplayName, LanguageSwitcher.GlobalLanguageIndex);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[ARGuidanceHUD] WebGL save error: " + ex.Message);
            }
            yield break;
        }
#endif
        pendingScreenshotTex = screenTex;
        pendingScreenshotBytes = pngBytes;
        pendingCachedPath = cachedPath;
        pendingFileName = fileDisplayName;
        IsScreenshotPreviewActive = true;
    }

    private void DrawScreenshotPreviewOverlay(float scale)
    {
        if (previewActionBtnStyle == null)
        {
            previewActionBtnStyle = new GUIStyle(GUI.skin.button);
            previewActionBtnStyle.normal.background = simplePillTex;
            previewActionBtnStyle.hover.background = simplePillPressedTex;
            previewActionBtnStyle.active.background = simplePillPressedTex;
            previewActionBtnStyle.normal.textColor = new Color(0.98f, 0.94f, 0.86f, 1f);
            previewActionBtnStyle.hover.textColor = Color.white;
            previewActionBtnStyle.active.textColor = Color.white;
            previewActionBtnStyle.alignment = TextAnchor.MiddleCenter;
            previewActionBtnStyle.fontStyle = FontStyle.Bold;
            previewActionBtnStyle.border = new RectOffset(20, 20, 14, 14);
        }
        previewActionBtnStyle.fontSize = Mathf.RoundToInt(14f * scale);

        // Dimmed backdrop
        Color prevColor = GUI.color;
        if (flashWhiteTex != null)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), flashWhiteTex);
            GUI.color = prevColor;
        }

        float cardW = Mathf.Min(Screen.width * 0.86f, 340f * scale);
        float cardH = Mathf.Min(Screen.height * 0.74f, 470f * scale);
        float cardX = (Screen.width - cardW) * 0.5f;
        float cardY = (Screen.height - cardH) * 0.5f;
        GUI.Box(new Rect(cardX, cardY, cardW, cardH), GUIContent.none, pillBgTex != null ? hintBoxStyle : GUI.skin.box);

        float pad = 14f * scale;
        float btnH = 40f * scale;
        float promptH = 28f * scale;
        float imgAreaH = Mathf.Max(80f, cardH - (pad * 4f + promptH + btnH));

        Rect imgRect = new Rect(cardX + pad, cardY + pad, cardW - pad * 2f, imgAreaH);
        GUI.DrawTexture(imgRect, pendingScreenshotTex, ScaleMode.ScaleToFit);

        string promptMsg;
        string saveLabel;
        string discardLabel;
        switch (LanguageSwitcher.GlobalLanguageIndex)
        {
            case 1:
                promptMsg = "Save this photo to Gallery?";
                saveLabel = "Save";
                discardLabel = "Discard";
                break;
            case 2:
                promptMsg = "Simpen foto iki menyang Galeri?";
                saveLabel = "Simpen";
                discardLabel = "Batal";
                break;
            default:
                promptMsg = "Simpan foto ini ke Galeri?";
                saveLabel = "Simpan";
                discardLabel = "Batal";
                break;
        }

        Rect promptRect = new Rect(cardX + pad, imgRect.yMax + pad * 0.6f, cardW - pad * 2f, promptH);
        GUI.Label(promptRect, promptMsg, toastLabelStyle != null ? toastLabelStyle : GUI.skin.label);

        float gap = 10f * scale;
        float btnW = (cardW - pad * 2f - gap) * 0.5f;
        float btnY = cardY + cardH - pad - btnH;

        if (GUI.Button(new Rect(cardX + pad, btnY, btnW, btnH), discardLabel, previewActionBtnStyle))
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            DiscardPendingScreenshot();
        }

        if (GUI.Button(new Rect(cardX + pad + btnW + gap, btnY, btnW, btnH), saveLabel, previewActionBtnStyle))
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            ConfirmSavePendingScreenshot();
        }
    }

    public void DiscardPendingScreenshot(bool deleteCachedFile = true)
    {
        if (pendingScreenshotTex != null)
        {
            Destroy(pendingScreenshotTex);
            pendingScreenshotTex = null;
        }
        if (deleteCachedFile && !string.IsNullOrEmpty(pendingCachedPath))
        {
            try
            {
                if (File.Exists(pendingCachedPath)) File.Delete(pendingCachedPath);
            }
            catch {}
        }
        pendingScreenshotBytes = null;
        pendingCachedPath = null;
        pendingFileName = null;
        if (!isVideoPreviewActive)
        {
            IsScreenshotPreviewActive = false;
        }
    }

    public void ConfirmSavePendingScreenshot()
    {
        byte[] pngBytes = pendingScreenshotBytes;
        string fileDisplayName = !string.IsNullOrEmpty(pendingFileName)
            ? pendingFileName
            : $"WayangAR_{System.DateTime.Now:yyyyMMdd_HHmmss}.png";
        string cachedPath = pendingCachedPath;

        // Keep the cached file in app cache; only clear preview state
        DiscardPendingScreenshot(deleteCachedFile: false);
        if (pngBytes == null || pngBytes.Length == 0) return;

#if UNITY_WEBGL && !UNITY_EDITOR
        try
        {
            WayangSavePngToBrowser(pngBytes, pngBytes.Length, fileDisplayName, LanguageSwitcher.GlobalLanguageIndex);
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[ARGuidanceHUD] WebGL save error: " + ex.Message);
        }
        Debug.Log("[ARGuidanceHUD] WebGL screenshot save modal opened: " + fileDisplayName);
#elif UNITY_ANDROID && !UNITY_EDITOR
        string requiredPerm = GetAndroidMediaPermission();
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(requiredPerm))
        {
            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ => SaveAndroidAndToast(pngBytes, fileDisplayName, cachedPath);
            callbacks.PermissionDenied += _ => SaveAndroidAndToast(pngBytes, fileDisplayName, cachedPath);
            UnityEngine.Android.Permission.RequestUserPermission(requiredPerm, callbacks);
            return;
        }
        SaveAndroidAndToast(pngBytes, fileDisplayName, cachedPath);
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        string savedLocation = cachedPath;
        try
        {
            string myPics = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures);
            string saveDir = !string.IsNullOrEmpty(myPics) ? Path.Combine(myPics, "WayangAR") : Path.Combine(Application.persistentDataPath, "Screenshots");
            if (!Directory.Exists(saveDir)) Directory.CreateDirectory(saveDir);
            savedLocation = Path.Combine(saveDir, fileDisplayName);
            File.WriteAllBytes(savedLocation, pngBytes);
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[ARGuidanceHUD] Standalone save error: " + ex.Message);
        }
        ShowPhotoSavedToast();
        Debug.Log("[ARGuidanceHUD] Foto tersimpan di: " + savedLocation);
#else
        ShowPhotoSavedToast();
        Debug.Log("[ARGuidanceHUD] Foto tersimpan di cache: " + cachedPath);
#endif
    }

    private void ShowPhotoSavedToast()
    {
        string photoToast;
        switch (LanguageSwitcher.GlobalLanguageIndex)
        {
            case 1:
                photoToast = "📸 Photo Saved to Gallery!";
                break;
            case 2:
                photoToast = "📸 Foto Kasimpen ing Galeri!";
                break;
            default:
                photoToast = "📸 Foto Berhasil Disimpan di Galeri!";
                break;
        }
        ShowToast(photoToast, 2.8f);
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static string GetAndroidMediaPermission()
    {
        try
        {
            using (var versionClass = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                int sdkInt = versionClass.GetStatic<int>("SDK_INT");
                if (sdkInt >= 33)
                {
                    return "android.permission.READ_MEDIA_IMAGES";
                }
            }
        }
        catch {}
        return UnityEngine.Android.Permission.ExternalStorageWrite;
    }

    private void SaveAndroidAndToast(byte[] pngBytes, string fileDisplayName, string cachedPath)
    {
        string savedLocation = SaveToAndroidCameraFolder(pngBytes, fileDisplayName);
        if (string.IsNullOrEmpty(savedLocation))
        {
            savedLocation = cachedPath;
        }
        ShowPhotoSavedToast();
        Debug.Log("[ARGuidanceHUD] Foto tersimpan di: " + savedLocation);
    }
#endif

    public void ToggleVideoRecording()
    {
        if (isRecordingVideo)
        {
            StopVideoRecording();
        }
        else
        {
            StartVideoRecording();
        }
    }

    public void StartVideoRecording()
    {
        if (isRecordingVideo || isCapturing) return;

        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayButtonClick();
        }
#if UNITY_ANDROID || UNITY_IOS
        try { Handheld.Vibrate(); } catch {}
#endif

#if UNITY_WEBGL && !UNITY_EDITOR
        int started = WayangStartVideoRecording(LanguageSwitcher.GlobalLanguageIndex);
        if (started == 1)
        {
            isRecordingVideo = true;
            videoRecordStartTime = Time.realtimeSinceStartup;
        }
        else
        {
            string msg = LanguageSwitcher.GlobalLanguageIndex == 1
                ? "⚠ Video recording not supported on this browser"
                : "⚠ Perekaman video tidak didukung di browser ini";
            ShowToast(msg, 2.5f);
        }
#else
        if (videoRecordCoroutine != null)
        {
            StopCoroutine(videoRecordCoroutine);
        }
        videoRecordCoroutine = StartCoroutine(RecordVideoRoutine());
#endif
    }

    public void StopVideoRecording()
    {
        if (!isRecordingVideo) return;

        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayButtonClick();
        }
#if UNITY_ANDROID || UNITY_IOS
        try { Handheld.Vibrate(); } catch {}
#endif

        videoRecordedDuration = Mathf.Max(0.1f, Time.realtimeSinceStartup - videoRecordStartTime);
        isRecordingVideo = false;

#if UNITY_WEBGL && !UNITY_EDITOR
        WayangStopVideoRecording();
#else
        if (!isDestroying && gameObject.activeInHierarchy)
        {
            StartCoroutine(CaptureVideoThumbRoutine());
        }
#endif
    }

#if !UNITY_WEBGL || UNITY_EDITOR
    private IEnumerator RecordVideoRoutine()
    {
        string videoDir = Path.Combine(Application.persistentDataPath, "Videos");
        if (!Directory.Exists(videoDir)) Directory.CreateDirectory(videoDir);

        string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
#if UNITY_ANDROID && !UNITY_EDITOR
        string fileName = $"WayangAR_{timestamp}.mp4";
#else
        string fileName = $"WayangAR_{timestamp}.avi";
#endif
        string outputPath = Path.Combine(videoDir, fileName);

        int maxDim = 720;
        float scaleFactor = Mathf.Min(1f, (float)maxDim / Mathf.Max(Screen.width, Screen.height));
        int recW = Mathf.Max(16, (Mathf.RoundToInt(Screen.width * scaleFactor)) & ~1);
        int recH = Mathf.Max(16, (Mathf.RoundToInt(Screen.height * scaleFactor)) & ~1);
        const int targetFps = 20;
        float frameInterval = 1f / targetFps;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject androidRecorder = null;
        try
        {
            androidRecorder = new AndroidJavaObject("com.wayangreal.ar.WayangVideoRecorder");
            if (!androidRecorder.Call<bool>("start", outputPath, recW, recH, targetFps, 3000000))
            {
                androidRecorder.Dispose();
                androidRecorder = null;
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[ARGuidanceHUD] Android video start error: " + ex.Message);
            androidRecorder = null;
        }

        if (androidRecorder == null)
        {
            ShowToast(LanguageSwitcher.GlobalLanguageIndex == 1 ? "⚠ Failed to start video recording" : "⚠ Gagal memulai rekam video", 2.4f);
            videoRecordCoroutine = null;
            yield break;
        }
#else
        var recordedTextures = new List<Texture2D>();
        Texture2D readTex = new Texture2D(recW, recH, TextureFormat.RGB24, false);
        activeRecordedTextures = recordedTextures;
        activeVideoReadTex = readTex;
#endif

        RenderTexture rt = RenderTexture.GetTemporary(recW, recH, 24, RenderTextureFormat.ARGB32);
        activeVideoRt = rt;
        for (int i = 0; i < pendingVideoGifFrames.Count; i++)
        {
            if (pendingVideoGifFrames[i] != null) Destroy(pendingVideoGifFrames[i]);
        }
        pendingVideoGifFrames.Clear();

        isRecordingVideo = true;
        videoRecordStartTime = Time.realtimeSinceStartup;
        float nextCaptureTime = Time.realtimeSinceStartup;
        int capturedCount = 0;

        while (isRecordingVideo)
        {
            yield return new WaitForEndOfFrame();
            if (!isRecordingVideo) break;

            float now = Time.realtimeSinceStartup;
            if (now < nextCaptureTime) continue;
            nextCaptureTime = now + frameInterval;

            try
            {
                Camera[] cams = Camera.allCameras;
                if (cams != null && cams.Length > 0)
                {
                    System.Array.Sort(cams, (a, b) => a.depth.CompareTo(b.depth));
                    for (int c = 0; c < cams.Length; c++)
                    {
                        Camera cam = cams[c];
                        if (cam == null || !cam.enabled) continue;
                        RenderTexture prevCamRt = cam.targetTexture;
                        cam.targetTexture = rt;
                        cam.Render();
                        cam.targetTexture = prevCamRt;
                    }
                }
                else
                {
                    ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);
                }
#if UNITY_ANDROID && !UNITY_EDITOR
                var req = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32);
                req.WaitForCompletion();
                if (!req.hasError && androidRecorder != null)
                {
                    var nativeData = req.GetData<byte>();
                    int len = nativeData.Length;
                    if (androidReadbackBytes == null || androidReadbackBytes.Length != len)
                    {
                        androidReadbackBytes = new byte[len];
                        androidReadbackSbytes = new sbyte[len];
                    }
                    nativeData.CopyTo(androidReadbackBytes);
                    System.Buffer.BlockCopy(androidReadbackBytes, 0, androidReadbackSbytes, 0, len);
                    long ptsUs = (long)((now - videoRecordStartTime) * 1000000.0);
                    androidRecorder.Call("encodeFrame", androidReadbackSbytes, ptsUs);
                }
#else
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                readTex.ReadPixels(new Rect(0, 0, recW, recH), 0, 0, false);
                readTex.Apply(false, false);
                RenderTexture.active = prev;

                var frameCopy = new Texture2D(recW, recH, TextureFormat.RGB24, false);
                frameCopy.SetPixels32(readTex.GetPixels32());
                frameCopy.Apply(false, false);
                recordedTextures.Add(frameCopy);

                if (capturedCount % 3 == 0 && pendingVideoGifFrames.Count < 20)
                {
                    pendingVideoGifFrames.Add(frameCopy);
                }
                capturedCount++;
#endif
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[ARGuidanceHUD] Frame capture warning: " + ex.Message);
            }
        }

        if (activeVideoRt != null)
        {
            RenderTexture.ReleaseTemporary(activeVideoRt);
            activeVideoRt = null;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            androidRecorder.Call("stop");
            androidRecorder.Dispose();
        }
        catch {}
#else
        if (activeVideoReadTex != null)
        {
            Destroy(activeVideoReadTex);
            activeVideoReadTex = null;
        }
        if (recordedTextures.Count > 0)
        {
            var aviFrames = new List<byte[]>(recordedTextures.Count);
            for (int i = 0; i < recordedTextures.Count; i++)
            {
                byte[] jpg = ImageConversion.EncodeToJPG(recordedTextures[i], 75);
                if (jpg != null && jpg.Length > 0) aviFrames.Add(jpg);
                if (!pendingVideoGifFrames.Contains(recordedTextures[i]))
                {
                    Destroy(recordedTextures[i]);
                }
            }
            if (aviFrames.Count > 0)
            {
                WriteMjpegAvi(outputPath, recW, recH, targetFps, aviFrames);
            }
        }
        recordedTextures.Clear();
        activeRecordedTextures = null;
#endif

        videoRecordCoroutine = null;

        if (File.Exists(outputPath) && new FileInfo(outputPath).Length > 0)
        {
            if (!string.IsNullOrEmpty(pendingVideoPath) && File.Exists(pendingVideoPath))
            {
                try { File.Delete(pendingVideoPath); } catch {}
            }
            pendingVideoPath = outputPath;
            pendingVideoFileName = fileName;
            isVideoPreviewActive = true;
            IsScreenshotPreviewActive = true;
        }
        else
        {
            ShowToast(LanguageSwitcher.GlobalLanguageIndex == 1 ? "⚠ Failed to save video" : "⚠ Gagal menyimpan video", 2.2f);
        }
    }

#if !UNITY_ANDROID || UNITY_EDITOR
    private static void WriteMjpegAvi(string path, int width, int height, int fps, List<byte[]> jpegFrames)
    {
        try
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                int frameCount = jpegFrames.Count;
                int usPerFrame = 1000000 / Mathf.Max(1, fps);

                long moviDataSize = 4; // "movi"
                for (int i = 0; i < frameCount; i++)
                {
                    int len = jpegFrames[i].Length;
                    moviDataSize += 8 + len + (len & 1);
                }

                long hdrlSize = 4 + (8 + 56) + (8 + 4 + 8 + 56 + 8 + 40);
                long riffSize = 4 + (8 + hdrlSize) + (8 + moviDataSize);

                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write((int)riffSize);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("AVI "));

                bw.Write(System.Text.Encoding.ASCII.GetBytes("LIST"));
                bw.Write((int)hdrlSize);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("hdrl"));

                bw.Write(System.Text.Encoding.ASCII.GetBytes("avih"));
                bw.Write(56);
                bw.Write(usPerFrame);
                bw.Write(width * height * 3);
                bw.Write(0);
                bw.Write(0x10);
                bw.Write(frameCount);
                bw.Write(0);
                bw.Write(1);
                bw.Write(width * height * 3);
                bw.Write(width);
                bw.Write(height);
                bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);

                bw.Write(System.Text.Encoding.ASCII.GetBytes("LIST"));
                bw.Write(4 + 8 + 56 + 8 + 40);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("strl"));

                bw.Write(System.Text.Encoding.ASCII.GetBytes("strh"));
                bw.Write(56);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("vids"));
                bw.Write(System.Text.Encoding.ASCII.GetBytes("MJPG"));
                bw.Write(0);
                bw.Write((short)0); bw.Write((short)0);
                bw.Write(0);
                bw.Write(1);
                bw.Write(fps);
                bw.Write(0);
                bw.Write(frameCount);
                bw.Write(width * height * 3);
                bw.Write(0);
                bw.Write(0);
                bw.Write((short)0); bw.Write((short)0); bw.Write((short)width); bw.Write((short)height);

                bw.Write(System.Text.Encoding.ASCII.GetBytes("strf"));
                bw.Write(40);
                bw.Write(40);
                bw.Write(width);
                bw.Write(height);
                bw.Write((short)1);
                bw.Write((short)24);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("MJPG"));
                bw.Write(width * height * 3);
                bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);

                bw.Write(System.Text.Encoding.ASCII.GetBytes("LIST"));
                bw.Write((int)moviDataSize);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("movi"));

                byte[] chunkId = System.Text.Encoding.ASCII.GetBytes("00dc");
                for (int i = 0; i < frameCount; i++)
                {
                    byte[] frame = jpegFrames[i];
                    bw.Write(chunkId);
                    bw.Write(frame.Length);
                    bw.Write(frame);
                    if ((frame.Length & 1) == 1) bw.Write((byte)0);
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[ARGuidanceHUD] AVI write error: " + ex.Message);
        }
    }
#endif
#endif

    private void DrawVideoPreviewOverlay(float scale)
    {
        if (previewActionBtnStyle == null)
        {
            previewActionBtnStyle = new GUIStyle(GUI.skin.button);
            previewActionBtnStyle.normal.background = simplePillTex;
            previewActionBtnStyle.hover.background = simplePillPressedTex;
            previewActionBtnStyle.active.background = simplePillPressedTex;
            previewActionBtnStyle.normal.textColor = new Color(0.98f, 0.94f, 0.86f, 1f);
            previewActionBtnStyle.hover.textColor = Color.white;
            previewActionBtnStyle.active.textColor = Color.white;
            previewActionBtnStyle.alignment = TextAnchor.MiddleCenter;
            previewActionBtnStyle.fontStyle = FontStyle.Bold;
            previewActionBtnStyle.border = new RectOffset(20, 20, 14, 14);
        }
        previewActionBtnStyle.fontSize = Mathf.RoundToInt(14f * scale);

        Color prevColor = GUI.color;
        if (flashWhiteTex != null)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), flashWhiteTex);
            GUI.color = prevColor;
        }

        float cardW = Mathf.Min(Screen.width * 0.86f, 330f * scale);
        float cardH = 190f * scale;
        float cardX = (Screen.width - cardW) * 0.5f;
        float cardY = (Screen.height - cardH) * 0.5f;
        GUI.Box(new Rect(cardX, cardY, cardW, cardH), GUIContent.none, pillBgTex != null ? hintBoxStyle : GUI.skin.box);

        float pad = 16f * scale;
        float btnH = 42f * scale;

        string title = LanguageSwitcher.GlobalLanguageIndex == 1
            ? "Video Recorded"
            : (LanguageSwitcher.GlobalLanguageIndex == 2 ? "Video Kasimpen" : "Video Direkam");
        GUI.Label(new Rect(cardX + pad, cardY + pad, cardW - pad * 2f, 28f * scale), $"🎬  {title}", wayangNameStyle);

        long sizeBytes = File.Exists(pendingVideoPath) ? new FileInfo(pendingVideoPath).Length : 0;
        string sizeStr = sizeBytes >= 1024 * 1024 ? $"{sizeBytes / (1024f * 1024f):F1} MB" : $"{Mathf.Max(1, Mathf.RoundToInt(sizeBytes / 1024f))} KB";
        string infoMsg = $"{videoRecordedDuration:F1}s  •  {sizeStr}";
        GUI.Label(new Rect(cardX + pad, cardY + pad + 34f * scale, cardW - pad * 2f, 24f * scale), infoMsg, toastLabelStyle != null ? toastLabelStyle : GUI.skin.label);

        string promptMsg = LanguageSwitcher.GlobalLanguageIndex == 1
            ? "Save this video to Gallery?"
            : (LanguageSwitcher.GlobalLanguageIndex == 2 ? "Simpen video iki menyang Galeri?" : "Simpan video ini ke Galeri?");
        GUI.Label(new Rect(cardX + pad, cardY + pad + 64f * scale, cardW - pad * 2f, 26f * scale), promptMsg, hintLabelStyle != null ? hintLabelStyle : GUI.skin.label);

        string saveLabel = LanguageSwitcher.GlobalLanguageIndex == 1 ? "Save" : (LanguageSwitcher.GlobalLanguageIndex == 2 ? "Simpen" : "Simpan");
        string discardLabel = LanguageSwitcher.GlobalLanguageIndex == 1 ? "Discard" : "Batal";

        float gap = 10f * scale;
        float btnW = (cardW - pad * 2f - gap) * 0.5f;
        float btnY = cardY + cardH - pad - btnH;

        if (GUI.Button(new Rect(cardX + pad, btnY, btnW, btnH), discardLabel, previewActionBtnStyle))
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            DiscardPendingVideo(deleteCachedFile: true);
        }

        if (GUI.Button(new Rect(cardX + pad + btnW + gap, btnY, btnW, btnH), saveLabel, previewActionBtnStyle))
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            ConfirmSavePendingVideo();
        }
    }

    private IEnumerator CaptureVideoThumbRoutine()
    {
        hideUIForCapture = true;
        yield return new WaitForEndOfFrame();
        if (pendingVideoThumbTex != null) Destroy(pendingVideoThumbTex);
        try { pendingVideoThumbTex = ScreenCapture.CaptureScreenshotAsTexture(); } catch { pendingVideoThumbTex = null; }
        hideUIForCapture = false;
    }

    public void DiscardPendingVideo(bool deleteCachedFile = true)
    {
        if (pendingVideoThumbTex != null)
        {
            Destroy(pendingVideoThumbTex);
            pendingVideoThumbTex = null;
        }
        for (int i = 0; i < pendingVideoGifFrames.Count; i++)
        {
            if (pendingVideoGifFrames[i] != null) Destroy(pendingVideoGifFrames[i]);
        }
        pendingVideoGifFrames.Clear();
        if (deleteCachedFile && !string.IsNullOrEmpty(pendingVideoPath))
        {
            try
            {
                if (File.Exists(pendingVideoPath)) File.Delete(pendingVideoPath);
            }
            catch {}
        }
        pendingVideoPath = null;
        pendingVideoFileName = null;
        isVideoPreviewActive = false;
        if (pendingScreenshotTex == null)
        {
            IsScreenshotPreviewActive = false;
        }
    }

    public void ConfirmSavePendingVideo()
    {
        string cachedPath = pendingVideoPath;
        string fileName = !string.IsNullOrEmpty(pendingVideoFileName) ? pendingVideoFileName : $"WayangAR_{System.DateTime.Now:yyyyMMdd_HHmmss}.mp4";
        DiscardPendingVideo(deleteCachedFile: false);

        if (string.IsNullOrEmpty(cachedPath) || !File.Exists(cachedPath)) return;

#if UNITY_ANDROID && !UNITY_EDITOR
        string requiredPerm = GetAndroidVideoPermission();
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(requiredPerm))
        {
            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ => SaveAndroidVideoAndToast(cachedPath, fileName);
            callbacks.PermissionDenied += _ => SaveAndroidVideoAndToast(cachedPath, fileName);
            UnityEngine.Android.Permission.RequestUserPermission(requiredPerm, callbacks);
            return;
        }
        SaveAndroidVideoAndToast(cachedPath, fileName);
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            string myVideos = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyVideos);
            string saveDir = !string.IsNullOrEmpty(myVideos) ? Path.Combine(myVideos, "WayangAR") : Path.Combine(Application.persistentDataPath, "Videos");
            if (!Directory.Exists(saveDir)) Directory.CreateDirectory(saveDir);
            string dest = Path.Combine(saveDir, fileName);
            File.Copy(cachedPath, dest, true);
            Debug.Log("[ARGuidanceHUD] Video saved to: " + dest);
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[ARGuidanceHUD] Standalone video save error: " + ex.Message);
        }
        ShowVideoSavedToast();
#else
        ShowVideoSavedToast();
#endif
    }

    private void ShowVideoSavedToast()
    {
        string msg;
        switch (LanguageSwitcher.GlobalLanguageIndex)
        {
            case 1: msg = "🎬 Video Saved to Gallery!"; break;
            case 2: msg = "🎬 Video Kasimpen ing Galeri!"; break;
            default: msg = "🎬 Video Berhasil Disimpan di Galeri!"; break;
        }
        ShowToast(msg, 2.8f);
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static string GetAndroidVideoPermission()
    {
        try
        {
            using (var versionClass = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                if (versionClass.GetStatic<int>("SDK_INT") >= 33)
                {
                    return "android.permission.READ_MEDIA_VIDEO";
                }
            }
        }
        catch {}
        return UnityEngine.Android.Permission.ExternalStorageWrite;
    }

    private void SaveAndroidVideoAndToast(string cachedPath, string fileName)
    {
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var contentResolver = activity.Call<AndroidJavaObject>("getContentResolver"))
            using (var values = new AndroidJavaObject("android.content.ContentValues"))
            using (var mediaClass = new AndroidJavaClass("android.provider.MediaStore$Video$Media"))
            using (var externalUri = mediaClass.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
            using (var intOne = new AndroidJavaObject("java.lang.Integer", 1))
            using (var intZero = new AndroidJavaObject("java.lang.Integer", 0))
            {
                values.Call("put", "display_name", fileName);
                values.Call("put", "mime_type", "video/mp4");
                values.Call("put", "relative_path", "Movies/WayangAR");
                values.Call("put", "is_pending", intOne);

                AndroidJavaObject itemUri = contentResolver.Call<AndroidJavaObject>("insert", externalUri, values);
                if (itemUri != null)
                {
                    byte[] bytes = File.ReadAllBytes(cachedPath);
                    sbyte[] sbytes = new sbyte[bytes.Length];
                    System.Buffer.BlockCopy(bytes, 0, sbytes, 0, bytes.Length);

                    using (var outputStream = contentResolver.Call<AndroidJavaObject>("openOutputStream", itemUri))
                    {
                        outputStream.Call("write", sbytes);
                        outputStream.Call("flush");
                    }

                    values.Call("clear");
                    values.Call("put", "is_pending", intZero);
                    contentResolver.Call<int>("update", itemUri, values, null, null);
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[ARGuidanceHUD] Android video MediaStore error: " + ex.Message);
        }
        ShowVideoSavedToast();
    }
#endif

    private void CleanupActiveVideoCaptureResources()
    {
        if (activeVideoRt != null)
        {
            RenderTexture.ReleaseTemporary(activeVideoRt);
            activeVideoRt = null;
        }
        if (activeVideoReadTex != null)
        {
            Destroy(activeVideoReadTex);
            activeVideoReadTex = null;
        }
        if (activeRecordedTextures != null)
        {
            for (int i = 0; i < activeRecordedTextures.Count; i++)
            {
                Texture2D t = activeRecordedTextures[i];
                if (t != null && !pendingVideoGifFrames.Contains(t))
                {
                    Destroy(t);
                }
            }
            activeRecordedTextures.Clear();
            activeRecordedTextures = null;
        }
    }

    void OnDestroy()
    {
        isDestroying = true;
        if (isRecordingVideo) StopVideoRecording();
        CleanupActiveVideoCaptureResources();
        DiscardPendingScreenshot();
        DiscardPendingVideo();

        for (int i = 0; i < ownedProceduralTextures.Count; i++)
        {
            if (ownedProceduralTextures[i] != null)
            {
                Destroy(ownedProceduralTextures[i]);
            }
        }
        ownedProceduralTextures.Clear();

        if (instance == this) instance = null;
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>
    /// Saves screenshot directly to Android's DCIM/Camera gallery folder using MediaStore ContentResolver API.
    /// Compliant with Android 10+ (API 29+) Scoped Storage and backwards-compatible with Android 9 and below.
    /// </summary>
    private string SaveToAndroidCameraFolder(byte[] imageBytes, string fileName)
    {
        if (imageBytes == null || imageBytes.Length == 0)
        {
            Debug.LogError("[ARGuidanceHUD] Screenshot byte array is empty!");
            return "";
        }

        string resultPath = "";

        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var contentResolver = activity.Call<AndroidJavaObject>("getContentResolver"))
            {
                var versionClass = new AndroidJavaClass("android.os.Build$VERSION");
                int sdkInt = versionClass.GetStatic<int>("SDK_INT");

                // Android 10+ (API 29+): Scoped Storage via MediaStore
                if (sdkInt >= 29)
                {
                    using (var values = new AndroidJavaObject("android.content.ContentValues"))
                    using (var mediaClass = new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
                    using (var externalUri = mediaClass.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
                    using (var intOne = new AndroidJavaObject("java.lang.Integer", 1))
                    using (var intZero = new AndroidJavaObject("java.lang.Integer", 0))
                    {
                        values.Call("put", "display_name", fileName);
                        values.Call("put", "mime_type", "image/png");
                        values.Call("put", "relative_path", "Pictures/WayangAR");
                        values.Call("put", "is_pending", intOne);

                        AndroidJavaObject itemUri = contentResolver.Call<AndroidJavaObject>("insert", externalUri, values);
                        if (itemUri != null)
                        {
                            sbyte[] sbytes = new sbyte[imageBytes.Length];
                            System.Buffer.BlockCopy(imageBytes, 0, sbytes, 0, imageBytes.Length);

                            using (var outputStream = contentResolver.Call<AndroidJavaObject>("openOutputStream", itemUri))
                            {
                                outputStream.Call("write", sbytes);
                                outputStream.Call("flush");
                            }

                            values.Call("clear");
                            values.Call("put", "is_pending", intZero);
                            contentResolver.Call<int>("update", itemUri, values, null, null);

                            resultPath = itemUri.Call<string>("toString");
                            Debug.Log($"[ARGuidanceHUD] Saved screenshot to Pictures/WayangAR via MediaStore URI: {resultPath}");
                            return resultPath;
                        }
                    }
                }

                // Fallback for Android 9 and older: MediaStore.insertImage
                using (var bitmapFactory = new AndroidJavaClass("android.graphics.BitmapFactory"))
                {
                    string tempFile = Path.Combine(Application.temporaryCachePath, "temp_shot.png");
                    File.WriteAllBytes(tempFile, imageBytes);

                    using (var bitmap = bitmapFactory.CallStatic<AndroidJavaObject>("decodeFile", tempFile))
                    using (var mediaClass = new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
                    {
                        resultPath = mediaClass.CallStatic<string>("insertImage", contentResolver, bitmap, fileName, "Wayang AR Capture");
                        try { File.Delete(tempFile); } catch {}

                        if (!string.IsNullOrEmpty(resultPath))
                        {
                            Debug.Log($"[ARGuidanceHUD] Saved screenshot to Gallery via insertImage: {resultPath}");
                            return resultPath;
                        }
                    }
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[ARGuidanceHUD] Error saving to Android MediaStore: {ex.Message}\n{ex.StackTrace}");
        }

        // Final local fallback in persistentDataPath if all MediaStore calls failed
        try
        {
            string fallbackDir = Path.Combine(Application.persistentDataPath, "Screenshots");
            if (!Directory.Exists(fallbackDir)) Directory.CreateDirectory(fallbackDir);
            resultPath = Path.Combine(fallbackDir, fileName);
            File.WriteAllBytes(resultPath, imageBytes);
            Debug.LogWarning($"[ARGuidanceHUD] Saved to local fallback path: {resultPath}");
            ScanMediaFile(resultPath);
            return resultPath;
        }
        catch {}

        return resultPath;
    }
#endif

    private void ScanMediaFile(string filePath)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                var mediaScanner = new AndroidJavaClass("android.media.MediaScannerConnection");
                mediaScanner.CallStatic("scanFile", currentActivity, new string[] { filePath }, null, null);
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[ARGuidanceHUD] MediaScanner exception: " + ex.Message);
        }
#endif
    }

    public void ShowToast(string message, float duration = 2.0f)
    {
        toastMessage = message;
        toastTimer = duration;
    }

    private void InitStyles(float scale)
    {
        bool created = false;
        if (hintBoxStyle == null)
        {
            created = true;
            hintBoxStyle = new GUIStyle(GUI.skin.box);
            hintBoxStyle.border = new RectOffset(14, 14, 14, 14);
            hintBoxStyle.normal.background = pillBgTex;

            hintLabelStyle = new GUIStyle(GUI.skin.label);
            hintLabelStyle.alignment = TextAnchor.MiddleCenter;
            hintLabelStyle.fontStyle = FontStyle.Normal;
            hintLabelStyle.normal.textColor = new Color(0.96f, 0.92f, 0.85f, 0.95f);

            wayangNameStyle = new GUIStyle(GUI.skin.label);
            wayangNameStyle.alignment = TextAnchor.MiddleCenter;
            wayangNameStyle.fontStyle = FontStyle.Bold;
            wayangNameStyle.normal.textColor = new Color(1.0f, 0.70f, 0.18f, 1f);

            camSwitchBtnStyle = new GUIStyle();
            camSwitchBtnStyle.normal.background = cameraSwitchIconTex;
            camSwitchBtnStyle.active.background = cameraSwitchPressedTex;
            camSwitchBtnStyle.alignment = TextAnchor.MiddleCenter;

            langPillBtnStyle = new GUIStyle();
            langPillBtnStyle.normal.background = simplePillTex;
            langPillBtnStyle.active.background = simplePillPressedTex;
            langPillBtnStyle.border = new RectOffset(18, 18, 18, 18);
            langPillBtnStyle.alignment = TextAnchor.MiddleCenter;

            langPillLabelStyle = new GUIStyle(GUI.skin.label);
            langPillLabelStyle.alignment = TextAnchor.MiddleLeft;
            langPillLabelStyle.fontStyle = FontStyle.Bold;
            langPillLabelStyle.normal.textColor = new Color(0.96f, 0.93f, 0.88f, 1f);

            langBtnStyle = new GUIStyle();
            langBtnStyle.normal.background = tombolBgTex;
            langBtnStyle.active.background = tombolPressedTex;
            langBtnStyle.alignment = TextAnchor.MiddleCenter;
            langBtnStyle.fontStyle = FontStyle.Bold;
            langBtnStyle.normal.textColor = new Color(1f, 0.95f, 0.84f, 1f);
            langBtnStyle.active.textColor = new Color(0.85f, 0.78f, 0.65f, 1f);
            langBtnStyle.clipping = TextClipping.Clip;

            shutterBtnStyle = new GUIStyle();
            shutterBtnStyle.normal.background = cameraIconTex;
            shutterBtnStyle.active.background = cameraIconPressedTex;
            shutterBtnStyle.alignment = TextAnchor.MiddleCenter;

            toastBoxStyle = new GUIStyle(GUI.skin.box);
            toastBoxStyle.normal.background = toastBgTex;
            toastBoxStyle.border = new RectOffset(4, 4, 4, 4);

            toastLabelStyle = new GUIStyle(GUI.skin.label);
            toastLabelStyle.alignment = TextAnchor.MiddleCenter;
            toastLabelStyle.fontStyle = FontStyle.Bold;
            toastLabelStyle.normal.textColor = new Color(1f, 0.92f, 0.65f, 1f);

            downloadBadgeStyle = new GUIStyle();
            downloadBadgeStyle.alignment = TextAnchor.MiddleCenter;
            downloadBadgeStyle.normal.background = downloadIconTex;
            downloadBadgeStyle.active.background = downloadIconPressedTex;

            modePillBgStyle = new GUIStyle();
            modePillBgStyle.normal.background = modePillBgTex;
            modePillBgStyle.border = new RectOffset(18, 18, 17, 17);

            modeBtnActiveStyle = new GUIStyle();
            modeBtnActiveStyle.normal.background = modePillActiveTex;
            modeBtnActiveStyle.hover.background = modePillActiveTex;
            modeBtnActiveStyle.active.background = modePillActiveTex;
            modeBtnActiveStyle.normal.textColor = Color.white;
            modeBtnActiveStyle.hover.textColor = Color.white;
            modeBtnActiveStyle.active.textColor = Color.white;
            modeBtnActiveStyle.alignment = TextAnchor.MiddleCenter;
            modeBtnActiveStyle.fontStyle = FontStyle.Bold;
            modeBtnActiveStyle.border = new RectOffset(14, 14, 13, 13);

            modeBtnInactiveStyle = new GUIStyle();
            modeBtnInactiveStyle.normal.textColor = new Color(0.88f, 0.84f, 0.78f, 0.85f);
            modeBtnInactiveStyle.hover.textColor = Color.white;
            modeBtnInactiveStyle.alignment = TextAnchor.MiddleCenter;
            modeBtnInactiveStyle.fontStyle = FontStyle.Bold;
        }

        if (!created && Mathf.Approximately(scale, lastStyledScale))
        {
            return;
        }
        lastStyledScale = scale;

        int pillFontSize = Mathf.RoundToInt(13.5f * scale);
        hintLabelStyle.fontSize = pillFontSize;
        wayangNameStyle.fontSize = Mathf.RoundToInt(17f * scale);
        langPillLabelStyle.fontSize = pillFontSize;
        langBtnStyle.fontSize = pillFontSize;
        toastLabelStyle.fontSize = Mathf.RoundToInt(13f * scale);
        modeBtnActiveStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
        modeBtnInactiveStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
    }
}
