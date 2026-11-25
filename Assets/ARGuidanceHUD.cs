using System.Collections;
using System.IO;
using UnityEngine;
using Vuforia;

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

#if UNITY_ANDROID || UNITY_IOS
    [Tooltip("Show the top-right camera switch button (switches between Front and Back camera). Disabled on mobile as Vuforia requires the rear camera for AR tracking.")]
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
    private float reticleAlpha = 0.9f;
    private float lostGraceTimer = 10f;
    private string currentTrackedName = "";
    private bool hasTrackedCard = false;
    private bool isFrontCamera = false;

    // Snapshot & Feedback state
    private bool hideUIForCapture = false;
    private bool isCapturing = false;
    private float flashAlpha = 0f;
    private string toastMessage = "";
    private float toastTimer = 0f;

    private ImageTargetBehaviour[] imageTargets;
    private string[] cachedImageTargetNames;
    private ObserverBehaviour[] observers;
    private string[] cachedObserverNames;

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
        instance = this;
        isMobileDevice = Application.isMobilePlatform;
#if UNITY_ANDROID || UNITY_IOS
        // Modern Vuforia Engine on mobile exclusively uses the rear-facing camera for AR image tracking.
        showCameraSwitchButton = false;
        isMobileDevice = true;
#endif
        CreateTextures();
    }

    private void CreateTextures()
    {
        pillBgTex = MakePillTex(64, 32, 14, new Color(0.08f, 0.08f, 0.12f, 0.88f), new Color(1.0f, 0.65f, 0.15f, 0.85f), 1);
        toastBgTex = MakeTex(1, 1, new Color(0.05f, 0.05f, 0.08f, 0.92f));
        flashWhiteTex = MakeTex(1, 1, Color.white);

        // Simple Mobile-first pill texture (frosted dark teakwood with warm antique gold border)
        Color pillFill = new Color(0.12f, 0.08f, 0.06f, 0.88f);
        Color pillFillPressed = new Color(0.24f, 0.16f, 0.10f, 0.96f);
        Color pillBorder = new Color(0.85f, 0.68f, 0.35f, 0.65f);
        Color pillBorderPressed = new Color(1.0f, 0.82f, 0.45f, 0.90f);

        simplePillTex = MakePillTex(64, 40, 20, pillFill, pillBorder, 1);
        simplePillPressedTex = MakePillTex(64, 40, 20, pillFillPressed, pillBorderPressed, 1);

        // Download 3D Models Pill Texture (rich dark cocoa with warm antique gold border)
        Color dlFill = new Color(0.16f, 0.10f, 0.06f, 0.92f);
        Color dlFillPressed = new Color(0.28f, 0.17f, 0.10f, 0.98f);
        Color dlBorder = new Color(0.88f, 0.70f, 0.35f, 0.75f);
        Color dlBorderPressed = new Color(1.0f, 0.85f, 0.45f, 0.95f);

        downloadPillTex = MakePillTex(64, 40, 20, dlFill, dlBorder, 1);
        downloadPillPressedTex = MakePillTex(64, 40, 20, dlFillPressed, dlBorderPressed, 1);

        // Load Download Icon textures
        downloadIconTex = LoadTexture("DownloadIcon", "Assets/Resources/DownloadIcon.png");
        downloadIconPressedTex = LoadTexture("DownloadIcon_Pressed", "Assets/Resources/DownloadIcon_Pressed.png");
        if (downloadIconTex == null) downloadIconTex = downloadPillTex;
        if (downloadIconPressedTex == null) downloadIconPressedTex = downloadPillPressedTex;

        // Load Country Flag textures
        flagIdTex = LoadTexture("Flag_ID", "Assets/Resources/Flag_ID.png");
        flagUkTex = LoadTexture("Flag_UK", "Assets/Resources/Flag_UK.png");
        flagJawaTex = LoadTexture("Flag_Jawa", "Assets/Resources/Flag_Jawa.png");

        if (flagIdTex == null)
        {
            flagIdTex = new Texture2D(36, 24, TextureFormat.RGBA32, false);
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
            flagUkTex = new Texture2D(36, 24, TextureFormat.RGBA32, false);
            for (int y = 0; y < 24; y++)
            {
                for (int x = 0; x < 36; x++)
                {
                    Color c = new Color(0.05f, 0.15f, 0.55f, 1f); // navy blue
                    if ((y >= 10 && y <= 13) || (x >= 16 && x <= 19)) c = new Color(0.85f, 0.10f, 0.10f, 1f); // red cross
                    else if ((y >= 9 && y <= 14) || (x >= 15 && x <= 20)) c = Color.white;
                    flagUkTex.SetPixel(x, y, c);
                }
            }
            flagUkTex.Apply();
        }

        if (flagJawaTex == null)
        {
            flagJawaTex = new Texture2D(36, 24, TextureFormat.RGBA32, false);
            for (int y = 0; y < 24; y++)
            {
                int stripe = (y * 9) / 24;
                Color c = (stripe % 2 == 0) ? new Color(0.85f, 0.10f, 0.10f, 1f) : Color.white;
                for (int x = 0; x < 36; x++) flagJawaTex.SetPixel(x, y, c);
            }
            flagJawaTex.Apply();
        }

        // Load Camera Shutter Icon (non-transparent minimalist B&W)
        cameraIconTex = LoadTexture("CameraIcon", "Assets/Resources/CameraIcon.png");
        cameraIconPressedTex = LoadTexture("CameraIcon_Pressed", "Assets/Resources/CameraIcon_Pressed.png");

        // Load Front/Back Camera Switch Icon only if button is shown
        if (showCameraSwitchButton)
        {
            cameraSwitchIconTex = LoadTexture("CameraSwitchIcon", "Assets/Resources/CameraSwitchIcon.png");
            cameraSwitchPressedTex = LoadTexture("CameraSwitchIcon_Pressed", "Assets/Resources/CameraSwitchIcon_Pressed.png");
        }

        // Failsafe procedural fallbacks
        if (cameraIconTex == null) cameraIconTex = MakeTex(1, 1, Color.white);
        if (cameraIconPressedTex == null) cameraIconPressedTex = MakeTex(1, 1, new Color(0.85f, 0.85f, 0.85f, 1f));
        if (cameraSwitchIconTex == null) cameraSwitchIconTex = MakeTex(1, 1, new Color(0.96f, 0.73f, 0.15f, 1f));
        if (cameraSwitchPressedTex == null) cameraSwitchPressedTex = MakeTex(1, 1, new Color(0.84f, 0.59f, 0.08f, 1f));
        if (tombolBgTex == null) tombolBgTex = MakeTex(1, 1, new Color(0.48f, 0.08f, 0.10f, 1f));
        if (tombolPressedTex == null) tombolPressedTex = MakeTex(1, 1, new Color(0.35f, 0.05f, 0.08f, 1f));
        if (bannerPlaqueTex == null) bannerPlaqueTex = tombolBgTex;

        reticleTex = MakeReticleTex(120, 160);
    }

    private Texture2D MakeReticleTex(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        var pix = new Color[width * height];
        Color gold = new Color(1.0f, 0.78f, 0.28f, 1.0f);
        Color subtleLine = new Color(1.0f, 0.85f, 0.45f, 0.28f);
        Color shadow = new Color(0.05f, 0.03f, 0.01f, 0.55f);

        int pad = 2;
        int minX = pad;
        int maxX = width - 1 - pad;
        int minY = pad;
        int maxY = height - 1 - pad;
        int bracketLen = Mathf.RoundToInt(Mathf.Min(width, height) * 0.22f);
        int thickness = 3;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool inBox = x >= minX && x <= maxX && y >= minY && y <= maxY;
                if (!inBox)
                {
                    pix[y * width + x] = Color.clear;
                    continue;
                }

                int dLeft = x - minX;
                int dRight = maxX - x;
                int dBottom = y - minY;
                int dTop = maxY - y;
                int dEdge = Mathf.Min(Mathf.Min(dLeft, dRight), Mathf.Min(dBottom, dTop));

                bool inCornerX = dLeft < bracketLen || dRight < bracketLen;
                bool inCornerY = dBottom < bracketLen || dTop < bracketLen;
                bool isCornerBracket = (dEdge < thickness) && (inCornerX && inCornerY);

                if (isCornerBracket)
                {
                    pix[y * width + x] = gold;
                }
                else if (dEdge == thickness && inCornerX && inCornerY)
                {
                    pix[y * width + x] = shadow;
                }
                else if (dEdge == 0)
                {
                    pix[y * width + x] = subtleLine;
                }
                else
                {
                    pix[y * width + x] = Color.clear;
                }
            }
        }

        tex.SetPixels(pix);
        tex.Apply(false, true);
        return tex;
    }

    private Texture2D MakePillTex(int width, int height, int radius, Color fill, Color border, int borderWidth)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pix = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int cx = x < radius ? radius : (x >= width - radius ? width - radius - 1 : x);
                int cy = y < radius ? radius : (y >= height - radius ? height - radius - 1 : y);
                float dist = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));

                if (dist > radius)
                {
                    pix[y * width + x] = Color.clear;
                }
                else if (dist > radius - borderWidth)
                {
                    pix[y * width + x] = border;
                }
                else
                {
                    pix[y * width + x] = fill;
                }
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        return tex;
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
                    return loaded;
                }
            }
            catch {}
        }
        return null;
    }

    private Texture2D MakeTex(int width, int height, Color col)
    {
        var pix = new Color[width * height];
        for (int i = 0; i < pix.Length; i++) pix[i] = col;
        var result = new Texture2D(width, height);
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
        imageTargets = Object.FindObjectsByType<ImageTargetBehaviour>(FindObjectsInactive.Include);
        cachedImageTargetNames = new string[imageTargets.Length];
        for (int i = 0; i < imageTargets.Length; i++)
        {
            var it = imageTargets[i];
            if (it == null) continue;
            string formatted = FormatWayangName(it.TargetName);
            if (string.IsNullOrEmpty(formatted) && it.gameObject != null)
            {
                formatted = FormatWayangName(it.gameObject.name);
            }
            cachedImageTargetNames[i] = formatted;
        }

        if (imageTargets.Length == 0)
        {
            observers = Object.FindObjectsByType<ObserverBehaviour>(FindObjectsInactive.Include);
            cachedObserverNames = new string[observers.Length];
            for (int i = 0; i < observers.Length; i++)
            {
                var obs = observers[i];
                if (obs == null || obs is DevicePoseBehaviour) continue;
                string formatted = FormatWayangName(obs.TargetName);
                if (string.IsNullOrEmpty(formatted) && obs.gameObject != null)
                {
                    formatted = FormatWayangName(obs.gameObject.name);
                }
                cachedObserverNames[i] = formatted;
            }
        }
    }

    public void NotifyTargetSeen(string targetName)
    {
        string formatted = FormatWayangName(targetName);
        if (!string.IsNullOrEmpty(formatted))
        {
            currentTrackedName = formatted;
            hasTrackedCard = true;
            lostGraceTimer = 0f;
        }
    }

    public void NotifyTargetLost(string targetName)
    {
        string formatted = FormatWayangName(targetName);
        if (currentTrackedName == formatted || currentTrackedName == targetName)
        {
            hasTrackedCard = false;
        }
    }

    void Update()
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
                    if (it != null && (it.TargetStatus.Status == Status.TRACKED || it.TargetStatus.Status == Status.EXTENDED_TRACKED))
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
                    if (obs == null || obs is DevicePoseBehaviour) continue;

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

        targetHintAlpha = 1f;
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
    }

    void OnGUI()
    {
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

        // 2. Top-Right: Front/Back Camera Switch Button
        float camBtnSize = topBarHeight;
        if (showCameraSwitchButton)
        {
            Rect camSwitchRect = new Rect(Screen.width - rightMargin - camBtnSize, topBarY, camBtnSize, camBtnSize);

            if (GUI.Button(camSwitchRect, GUIContent.none, camSwitchBtnStyle))
            {
                SwitchCameraFacing();
            }
        }

        // 3. Top-Middle: Download 3D Models Icon Button (Just a clean download icon)
        if (!StartupAssetDownloader.AreAllModelsCached())
        {
            float dlBtnSize = topBarHeight;
            float dlBtnX = (Screen.width - dlBtnSize) * 0.5f;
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
        float bannerY = Screen.height - bannerHeight - bottomMarginSafe;

        // 5. Minimalist B&W Camera Shutter Button: Positioned Directly Above the Title (Centered, Not Overlapping)
        float shutterSize = Mathf.Max(58f * scale, 60f);
        float shutterX = (Screen.width - shutterSize) * 0.5f;
        float shutterY = bannerY - shutterSize - (10f * scale);
        Rect shutterRect = new Rect(shutterX, shutterY, shutterSize, shutterSize);

        // 5b. Centered Rectangular AR Reticle matching Wayang card aspect ratio (3:4 portrait)
        if (showCenterReticle && reticleAlpha > 0.01f && reticleTex != null && Event.current.type == EventType.Repaint)
        {
            const float cardAspect = 1.34f; // Wayang card height / width
            float halfCenterY = Screen.height * 0.5f;
            float topClearance = (halfCenterY - (topBarY + topBarHeight) - (12f * scale)) * 2f;
            float bottomClearance = (shutterY - halfCenterY - (12f * scale)) * 2f;
            float maxClearHeight = Mathf.Max(120f, Mathf.Min(topClearance, bottomClearance));
            float maxClearWidth = Mathf.Max(90f, Screen.width - leftMargin - rightMargin - (24f * scale));

            float desiredWidth = Mathf.Min(Screen.width, Screen.height) * 0.46f;
            float reticleWidth = Mathf.Clamp(desiredWidth, 90f, Mathf.Min(maxClearWidth, maxClearHeight / cardAspect));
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

        if (showSnapshotButton)
        {
            if (GUI.Button(shutterRect, GUIContent.none, shutterBtnStyle))
            {
                CapturePhoto();
            }
        }

        // 6. Floating Name Plate & Guidance Pill (Rendered below the shutter button)
        if (showTrackingHint && hintAlpha > 0.01f)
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
                codeLabel = "ID ▾";
                break;
            case 1:
                flagTex = flagUkTex;
                codeLabel = "EN ▾";
                break;
            case 2:
                flagTex = flagJawaTex;
                codeLabel = "JV ▾";
                break;
            default:
                flagTex = flagIdTex;
                codeLabel = "ID ▾";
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

    private void OnLanguageButtonClicked()
    {
        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayLanguageSwitchChime();
        }

#if UNITY_ANDROID || UNITY_IOS
        try { Handheld.Vibrate(); } catch {}
#endif

        int nextIndex = (LanguageSwitcher.GlobalLanguageIndex + 1) % 3;
        LanguageSwitcher.SetGlobalLanguage(nextIndex);

        string toastLang = nextIndex == 0 ? "🇮🇩 Bahasa Indonesia" : (nextIndex == 1 ? "🇬🇧 English" : "🚩 Basa Jawa (Aksara Jawa)");
        ShowToast(toastLang, 1.6f);
    }

    /// <summary>
    /// Switches between Front and Back camera across mobile devices and desktop webcams.
    /// Note: Modern Vuforia Engine on mobile exclusively requires the rear camera for image target tracking.
    /// </summary>
    public void SwitchCameraFacing()
    {
        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayButtonClick();
        }

#if UNITY_ANDROID || UNITY_IOS
        try { Handheld.Vibrate(); } catch {}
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

    /// <summary>
    /// Snaps a clean AR photo without any UI buttons, saves to Gallery/Pictures, and triggers visual feedback.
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
            ARAudioManager.Instance.PlayButtonClick();
        }

#if UNITY_ANDROID || UNITY_IOS
        try { Handheld.Vibrate(); } catch {}
#endif

        // Hide UI for a pristine, clean photo
        hideUIForCapture = true;
        yield return null;
        yield return new WaitForEndOfFrame();

        // Capture screen texture directly from backbuffer
        RenderTexture.active = null;
        Texture2D screenTex = ScreenCapture.CaptureScreenshotAsTexture();
        byte[] pngBytes = screenTex != null ? screenTex.EncodeToPNG() : null;
        if (screenTex != null)
        {
            Destroy(screenTex);
        }

        hideUIForCapture = false;
        isCapturing = false;

        string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string fileDisplayName = $"WayangAR_{timestamp}.png";
        string savedLocation = "";

#if UNITY_ANDROID && !UNITY_EDITOR
        savedLocation = SaveToAndroidCameraFolder(pngBytes, fileDisplayName);
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            string myPics = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures);
            string saveDir = !string.IsNullOrEmpty(myPics) ? Path.Combine(myPics, "WayangAR") : Path.Combine(Application.persistentDataPath, "Screenshots");
            if (!Directory.Exists(saveDir)) Directory.CreateDirectory(saveDir);
            savedLocation = Path.Combine(saveDir, fileDisplayName);
            if (pngBytes != null) File.WriteAllBytes(savedLocation, pngBytes);
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[ARGuidanceHUD] Standalone save error: " + ex.Message);
        }
#else
        try
        {
            string saveDir = Path.Combine(Application.persistentDataPath, "Screenshots");
            if (!Directory.Exists(saveDir)) Directory.CreateDirectory(saveDir);
            savedLocation = Path.Combine(saveDir, fileDisplayName);
            if (pngBytes != null) File.WriteAllBytes(savedLocation, pngBytes);
        }
        catch {}
#endif

        // Visual flash & confirmation toast
        flashAlpha = 0.85f;
        string photoToast;
        switch (LanguageSwitcher.GlobalLanguageIndex)
        {
            case 1:
                photoToast = "📸 Photo Saved to Camera Roll!";
                break;
            case 2:
                photoToast = "📸 Foto Kasimpen ing Galeri!";
                break;
            default:
                photoToast = "📸 Foto Berhasil Disimpan di Galeri!";
                break;
        }
        ShowToast(photoToast, 2.8f);
        Debug.Log("[ARGuidanceHUD] Foto tersimpan di: " + savedLocation);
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
                    {
                        values.Call("put", "display_name", fileName);
                        values.Call("put", "mime_type", "image/png");
                        values.Call("put", "relative_path", "DCIM/Camera");
                        values.Call("put", "is_pending", 1);

                        AndroidJavaObject itemUri = contentResolver.Call<AndroidJavaObject>("insert", externalUri, values);
                        if (itemUri != null)
                        {
                            string tempFile = Path.Combine(Application.temporaryCachePath, "temp_shot.png");
                            File.WriteAllBytes(tempFile, imageBytes);

                            using (var outputStream = contentResolver.Call<AndroidJavaObject>("openOutputStream", itemUri))
                            using (var fileInputStream = new AndroidJavaObject("java.io.FileInputStream", tempFile))
                            using (var fileUtils = new AndroidJavaClass("android.os.FileUtils"))
                            {
                                fileUtils.CallStatic<long>("copy", fileInputStream, outputStream);
                                outputStream.Call("flush");
                            }

                            try { File.Delete(tempFile); } catch {}

                            values.Call("clear");
                            values.Call("put", "is_pending", 0);
                            contentResolver.Call<int>("update", itemUri, values, null, null);

                            resultPath = itemUri.Call<string>("toString");
                            Debug.Log($"[ARGuidanceHUD] Saved screenshot to DCIM/Camera via MediaStore URI: {resultPath}");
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
    }
}
