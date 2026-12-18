using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Prompts the user on app startup to choose and pre-download 3D Wayang models.
/// Completely follows the active language picker (Indonesian, English, and Javanese).
/// Wawa is handled seamlessly as a background asset and is not shown in the UI.
/// Clean, minimal, flat single-tone styling with rounded corners, no neon, no drop shadows.
/// </summary>
[DisallowMultipleComponent]
public class StartupAssetDownloader : MonoBehaviour
{
    private static StartupAssetDownloader _instance;
    public static StartupAssetDownloader Instance => _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        if (_instance == null && FindAnyObjectByType<StartupAssetDownloader>() == null)
        {
            var go = new GameObject("StartupAssetDownloader");
            go.AddComponent<StartupAssetDownloader>();
            DontDestroyOnLoad(go);
        }
    }

    [System.Serializable]
    public class ModelEntry
    {
        public string characterName;
        public string modelFileName;
        public long fileSizeBytes;
        public string displayName;
        public bool isSelected; // User selection state

        [System.NonSerialized] public string safeFileName;
        [System.NonSerialized] public string formattedSize;
        [System.NonSerialized] public string checkedRowLabel;
        [System.NonSerialized] public string uncheckedRowLabel;
        [System.NonSerialized] public string downloadingRowLabel;

        public ModelEntry(string characterName, string modelFileName, long fileSizeBytes, string displayName)
        {
            this.characterName = characterName;
            this.modelFileName = modelFileName;
            this.fileSizeBytes = fileSizeBytes;
            this.displayName = displayName;
            this.isSelected = true; // Default selected
            this.safeFileName = $"{characterName}_{modelFileName}".Replace(" ", "_");
            this.formattedSize = FormatBytes(fileSizeBytes);
            this.checkedRowLabel = $"[✓]  {displayName} ({this.formattedSize})";
            this.uncheckedRowLabel = $"[  ]  {displayName} ({this.formattedSize})";
            this.downloadingRowLabel = $"  {displayName} ({this.formattedSize})";
        }
    }

    // Visible Wayang models shown to the user
    public static readonly ModelEntry[] AllModels = new ModelEntry[]
    {
        new ModelEntry("Arjuna", "arjuna 3d.glb", 1986760, "Arjuna"),
        new ModelEntry("Bima", "bima 3d.glb", 2216368, "Bima"),
        new ModelEntry("Gatotkaca", "gatotkaca 3d.glb", 2391888, "Gatotkaca"),
        new ModelEntry("Puntadewa", "puntadewa 3d.glb", 1687552, "Puntadewa"),
        new ModelEntry("Rahwana", "rahwana 3d.glb", 2318344, "Rahwana"),
        new ModelEntry("Semar", "semar 3d.glb", 1974752, "Semar")
    };

    // Internal background model (downloaded silently if missing, never shown in UI)
    public static readonly ModelEntry WawaBackgroundModel = new ModelEntry("Wawa", "wawa 3d.glb", 5522300, "Wawa");

    public enum DialogState
    {
        Closed,
        Prompt,
        Downloading,
        Completed,
        Failed
    }

    [Header("Settings")]
    public bool UseUGUI = true;
    public float OverallProgress => overallProgress;
    public float CurrentFileProgress => currentFileProgress;
    public int CurrentlyDownloadingIndex => currentlyDownloadingIndex;
    public long TotalBytesToDownload => totalBytesToDownload;
    public long TotalBytesDownloadedSoFar => totalBytesDownloadedSoFar;
    public string CurrentStatusMessage => currentStatusMessage;
    public string ErrorMessage => errorMessage;
    public Texture2D PanelBgTex => panelBgTex;
    public Texture2D BtnPrimaryTex => btnPrimaryTex;
    public Texture2D BtnSecondaryTex => btnSecondaryTex;
    public Texture2D BarBgTex => barBgTex;
    public Texture2D BarFillTex => barFillTex;
    public Texture2D ItemRowBgTex => itemRowBgTex;
    public Texture2D ItemRowActiveTex => itemRowActiveTex;
    public void EnsureTextures() { if (!UseUGUI && panelBgTex == null) CreateCleanTextures(); }
    public bool promptOnStartupIfMissing = true;
    public string overrideBaseUrl = "https://bryand1236.github.io/Wayang-Models/models/";

    [Header("State")]
    public DialogState currentState = DialogState.Closed;
    public static bool IsModalActive => _instance != null && _instance.currentState != DialogState.Closed;
    public static bool IsDownloadingAll => _instance != null && _instance.currentState == DialogState.Downloading;

    // Download tracking
    private Coroutine activeDownloadCoroutine;
    private UnityWebRequest activeWebRequest;
    private string activeTempPath;
    private int currentlyDownloadingIndex = -1;
    private float currentFileProgress = 0f;
    private long totalBytesToDownload = 0;
    private long totalBytesDownloadedSoFar = 0;
    private float overallProgress = 0f;
    private string currentStatusMessage = "";
    private string errorMessage = "";
    private float autoCloseTimer = 0f;

    // Single-tone textures
    private Texture2D backdropTex;
    private Texture2D panelBgTex;
    private Texture2D barBgTex;
    private Texture2D barFillTex;
    private Texture2D btnPrimaryTex;
    private Texture2D btnPrimaryHoverTex;
    private Texture2D btnSecondaryTex;
    private Texture2D btnSecondaryHoverTex;
    private Texture2D itemRowBgTex;
    private Texture2D itemRowActiveTex;
    private Texture2D dividerTex;

    // UI Styles
    private GUIStyle panelStyle;
    private GUIStyle titleStyle;
    private GUIStyle bodyStyle;
    private GUIStyle statusStyle;
    private GUIStyle btnPrimaryStyle;
    private GUIStyle btnSecondaryStyle;
    private GUIStyle itemLabelStyle;
    private GUIStyle itemStatusStyle;
    private GUIStyle itemRowStyle;
    private GUIStyle itemRowActiveStyle;
    private float lastStyledScale = -1f;

    // Cached filesystem status (avoids per-frame File.Exists / FileInfo calls in OnGUI)
    private static string s_CacheDir;
    private static readonly bool[] s_EntryCached = new bool[AllModels.Length];
    private static int s_CachedCount = 0;
    private static bool s_AllModelsCached = false;
    private static bool s_CacheInitialized = false;

    // Cached prompt/progress labels to avoid per-frame string allocations
    private int cachedPromptMask = -1;
    private int cachedPromptLang = -1;
    private int cachedMissingCount = 0;
    private long cachedMissingBytes = 0;
    private string cachedPrimaryBtnText = "";
    private int lastProgressPercent = -1;
    private int lastProgressIndex = -2;
    private string cachedProgressText = "";
    private string[] cachedPercentLabels;

    void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
            return;
        }

        InvalidateCacheStatus();
        if (!UseUGUI)
        {
            CreateCleanTextures();
        }
    }

    void Start()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return;
#else
        int cachedCount = GetCachedModelCount();
        if (cachedCount < AllModels.Length && promptOnStartupIfMissing)
        {
            StartCoroutine(ShowPromptDelayed(0.5f));
        }
#endif
    }

    private IEnumerator ShowPromptDelayed(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (!AreAllModelsCached())
        {
            OpenPrompt();
        }
    }

    public static string GetCacheDirectory()
    {
        if (string.IsNullOrEmpty(s_CacheDir))
        {
            s_CacheDir = Path.Combine(Application.persistentDataPath, "ModelCache");
        }
        return s_CacheDir;
    }

    public static string GetCachedFilePath(string characterName, string fileName)
    {
        string safeName = $"{characterName}_{fileName}".Replace(" ", "_");
        return Path.Combine(GetCacheDirectory(), safeName);
    }

    private static string GetCachedFilePath(ModelEntry entry)
    {
        if (string.IsNullOrEmpty(entry.safeFileName))
        {
            entry.safeFileName = $"{entry.characterName}_{entry.modelFileName}".Replace(" ", "_");
        }
        return Path.Combine(GetCacheDirectory(), entry.safeFileName);
    }

    private static bool CheckDiskCached(ModelEntry entry)
    {
        string path = GetCachedFilePath(entry);
        if (File.Exists(path))
        {
            var info = new FileInfo(path);
            return info.Length > 1024;
        }
        return false;
    }

    /// <summary>
    /// Refreshes the in-memory cache status from disk. Call after writing or deleting cached GLBs.
    /// </summary>
    public static void InvalidateCacheStatus()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        for (int i = 0; i < AllModels.Length; i++) s_EntryCached[i] = true;
        s_CachedCount = AllModels.Length;
        s_AllModelsCached = true;
        s_CacheInitialized = true;
#else
        int count = 0;
        for (int i = 0; i < AllModels.Length; i++)
        {
            bool cached = CheckDiskCached(AllModels[i]);
            s_EntryCached[i] = cached;
            if (cached) count++;
        }
        s_CachedCount = count;
        s_AllModelsCached = count >= AllModels.Length;
        s_CacheInitialized = true;
#endif

        if (_instance != null)
        {
            _instance.cachedPromptMask = -1;
        }
    }

    private static void EnsureCacheStatusInitialized()
    {
        if (!s_CacheInitialized)
        {
            InvalidateCacheStatus();
        }
    }

    public static bool IsModelCached(ModelEntry entry)
    {
        EnsureCacheStatusInitialized();
        for (int i = 0; i < AllModels.Length; i++)
        {
            if (ReferenceEquals(AllModels[i], entry))
            {
                return s_EntryCached[i];
            }
        }
        return CheckDiskCached(entry);
    }

    public static int GetCachedModelCount()
    {
        EnsureCacheStatusInitialized();
        return s_CachedCount;
    }

    public static bool AreAllModelsCached()
    {
        EnsureCacheStatusInitialized();
        return s_AllModelsCached;
    }

    public static long GetMissingBytesTotal()
    {
        long bytes = 0;
        for (int i = 0; i < AllModels.Length; i++)
        {
            if (!IsModelCached(AllModels[i]))
            {
                bytes += AllModels[i].fileSizeBytes;
            }
        }
        return bytes;
    }

    public static int GetSelectedMissingCount()
    {
        int count = 0;
        for (int i = 0; i < AllModels.Length; i++)
        {
            if (AllModels[i].isSelected && !IsModelCached(AllModels[i]))
            {
                count++;
            }
        }
        return count;
    }

    public static long GetSelectedMissingBytes()
    {
        long bytes = 0;
        for (int i = 0; i < AllModels.Length; i++)
        {
            if (AllModels[i].isSelected && !IsModelCached(AllModels[i]))
            {
                bytes += AllModels[i].fileSizeBytes;
            }
        }
        return bytes;
    }

    public static void SelectAll()
    {
        for (int i = 0; i < AllModels.Length; i++)
        {
            AllModels[i].isSelected = true;
        }
    }

    public static void DeselectAll()
    {
        for (int i = 0; i < AllModels.Length; i++)
        {
            AllModels[i].isSelected = false;
        }
    }

    public void OpenPrompt()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        currentState = DialogState.Closed;
        return;
#else
        InvalidateCacheStatus();
        currentState = DialogState.Prompt;
#endif
    }

    public void CloseDialog()
    {
        if (currentState == DialogState.Downloading)
        {
            CancelDownloads();
        }
        currentState = DialogState.Closed;
    }

    public void StartDownloadSelected()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        currentState = DialogState.Closed;
        return;
#else
        if (activeDownloadCoroutine != null)
        {
            StopCoroutine(activeDownloadCoroutine);
        }
        activeDownloadCoroutine = StartCoroutine(DownloadSelectedRoutine());
#endif
    }

    public void CancelDownloads()
    {
        if (activeWebRequest != null)
        {
            if (!activeWebRequest.isDone)
            {
                activeWebRequest.Abort();
            }
            activeWebRequest.Dispose();
            activeWebRequest = null;
        }

        if (activeDownloadCoroutine != null)
        {
            StopCoroutine(activeDownloadCoroutine);
            activeDownloadCoroutine = null;
        }

        if (!string.IsNullOrEmpty(activeTempPath))
        {
            try
            {
                if (File.Exists(activeTempPath)) File.Delete(activeTempPath);
            }
            catch { }
            activeTempPath = null;
        }

        currentlyDownloadingIndex = -1;
        currentFileProgress = 0f;
        overallProgress = 0f;
        totalBytesToDownload = 0;
        totalBytesDownloadedSoFar = 0;
        currentStatusMessage = "";
        currentState = DialogState.Closed;
    }

    private string GetModelUrl(ModelEntry entry)
    {
        string baseUri = overrideBaseUrl;
        RemoteWayangConfig config = RemoteWayangConfig.Instance;
        if (config != null && !string.IsNullOrEmpty(config.baseUrl))
        {
            baseUri = config.baseUrl;
        }

        if (!baseUri.EndsWith("/"))
        {
            baseUri += "/";
        }

        return baseUri + $"{entry.characterName}/{entry.modelFileName}".Replace(" ", "%20");
    }

    private IEnumerator DownloadSelectedRoutine()
    {
        currentState = DialogState.Downloading;
        errorMessage = "";
        autoCloseTimer = 0f;

        try
        {
            string cacheDir = GetCacheDirectory();
            if (!Directory.Exists(cacheDir))
            {
                Directory.CreateDirectory(cacheDir);
            }

            // Silently ensure background Wawa asset is cached if missing (never shown in UI)
            if (!CheckDiskCached(WawaBackgroundModel))
            {
                string wawaPath = GetCachedFilePath(WawaBackgroundModel);
                string wawaTemp = wawaPath + ".tmp";
                activeTempPath = wawaTemp;
                string wawaUrl = GetModelUrl(WawaBackgroundModel);
                if (File.Exists(wawaTemp))
                {
                    try { File.Delete(wawaTemp); } catch { }
                }
                using (activeWebRequest = new UnityWebRequest(wawaUrl, UnityWebRequest.kHttpVerbGET))
                {
                    activeWebRequest.downloadHandler = new DownloadHandlerFile(wawaTemp);
                    activeWebRequest.timeout = 180;
                    var op = activeWebRequest.SendWebRequest();
                    while (!op.isDone) yield return null;
                    if (activeWebRequest.result == UnityWebRequest.Result.Success && File.Exists(wawaTemp))
                    {
                        try
                        {
                            if (File.Exists(wawaPath)) File.Delete(wawaPath);
                            File.Move(wawaTemp, wawaPath);
                        }
                        catch
                        {
                            try { if (File.Exists(wawaTemp)) File.Delete(wawaTemp); } catch { }
                        }
                    }
                    else
                    {
                        try { if (File.Exists(wawaTemp)) File.Delete(wawaTemp); } catch { }
                    }
                }
                activeWebRequest = null;
                activeTempPath = null;
            }

            totalBytesToDownload = GetSelectedMissingBytes();
            totalBytesDownloadedSoFar = 0;
            overallProgress = 0f;

            int lang = LanguageSwitcher.GlobalLanguageIndex;

            for (int i = 0; i < AllModels.Length; i++)
            {
                ModelEntry entry = AllModels[i];
                if (!entry.isSelected)
                {
                    continue;
                }

                string finalPath = GetCachedFilePath(entry.characterName, entry.modelFileName);
                if (IsModelCached(entry))
                {
                    continue;
                }

                currentlyDownloadingIndex = i;
                string url = GetModelUrl(entry);
                string tempPath = finalPath + ".tmp";
                activeTempPath = tempPath;

                currentStatusMessage = L(lang,
                    $"Mengunduh {entry.displayName} ({FormatBytes(entry.fileSizeBytes)})...",
                    $"Downloading {entry.displayName} ({FormatBytes(entry.fileSizeBytes)})...",
                    $"Ngundhuh {entry.displayName} ({FormatBytes(entry.fileSizeBytes)})..."
                );

                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { }
                }

                using (activeWebRequest = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
                {
                    activeWebRequest.downloadHandler = new DownloadHandlerFile(tempPath);
                    activeWebRequest.timeout = 180;

                    var asyncOp = activeWebRequest.SendWebRequest();

                    while (!asyncOp.isDone)
                    {
                        currentFileProgress = activeWebRequest.downloadProgress;
                        long fileDownloadedBytes = (long)(currentFileProgress * entry.fileSizeBytes);
                        long totalNow = totalBytesDownloadedSoFar + fileDownloadedBytes;
                        overallProgress = totalBytesToDownload > 0 ? (float)totalNow / totalBytesToDownload : 0f;
                        yield return null;
                    }

                    if (activeWebRequest.result == UnityWebRequest.Result.Success)
                    {
                        bool moveFailed = false;
                        try
                        {
                            if (File.Exists(finalPath))
                            {
                                File.Delete(finalPath);
                            }
                            File.Move(tempPath, finalPath);
                            totalBytesDownloadedSoFar += entry.fileSizeBytes;
                            InvalidateCacheStatus();
                            Debug.Log($"[StartupAssetDownloader] Successfully cached {entry.displayName} to {finalPath}");
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"[StartupAssetDownloader] Error finalizing {entry.displayName}: {ex.Message}");
                            if (File.Exists(tempPath))
                            {
                                try { File.Delete(tempPath); } catch { }
                            }
                            errorMessage = L(lang,
                                $"Gagal menyimpan {entry.displayName}.",
                                $"Failed to save {entry.displayName}.",
                                $"Gagal nyimpen {entry.displayName}."
                            );
                            currentState = DialogState.Failed;
                            moveFailed = true;
                        }
                        if (moveFailed)
                        {
                            yield break;
                        }
                    }
                    else
                    {
                        Debug.LogError($"[StartupAssetDownloader] Failed to download {entry.displayName} from {url}: {activeWebRequest.error}");
                        if (File.Exists(tempPath))
                        {
                            try { File.Delete(tempPath); } catch { }
                        }

                        errorMessage = L(lang,
                            $"Gagal mengunduh {entry.displayName}. Periksa koneksi internet.",
                            $"Failed to download {entry.displayName}. Please check internet connection.",
                            $"Gagal ngundhuh {entry.displayName}. Priksa sambungan internet."
                        );
                        currentState = DialogState.Failed;
                        yield break;
                    }
                }

                activeWebRequest = null;
                activeTempPath = null;
            }

            currentlyDownloadingIndex = -1;
            overallProgress = 1f;
            currentState = DialogState.Completed;
            autoCloseTimer = 3.0f;
        }
        finally
        {
            activeWebRequest = null;
            activeTempPath = null;
            activeDownloadCoroutine = null;
        }
    }

    void Update()
    {
        if (currentState == DialogState.Completed && autoCloseTimer > 0f)
        {
            autoCloseTimer -= Time.deltaTime;
            if (autoCloseTimer <= 0f)
            {
                currentState = DialogState.Closed;
            }
        }
    }

    #region Procedural Clean Rounded Textures

    private Texture2D CreateRoundedGradientTexture(int width, int height, float radius, Color topColor, Color bottomColor, Color borderColor, float borderWidth)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[width * height];

        float hx = (width * 0.5f) - radius;
        float hy = (height * 0.5f) - radius;
        float cx = width * 0.5f;
        float cy = height * 0.5f;

        for (int y = 0; y < height; y++)
        {
            float t = (float)y / Mathf.Max(1, height - 1);
            Color gradColor = Color.Lerp(bottomColor, topColor, t);

            for (int x = 0; x < width; x++)
            {
                float qx = Mathf.Max(0f, Mathf.Abs(x - cx + 0.5f) - hx);
                float qy = Mathf.Max(0f, Mathf.Abs(y - cy + 0.5f) - hy);
                float dist = Mathf.Sqrt(qx * qx + qy * qy) - radius;

                if (dist > 0.5f)
                {
                    pixels[y * width + x] = Color.clear;
                }
                else if (dist >= -0.5f)
                {
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    Color edgeColor = (borderWidth > 0f) ? borderColor : gradColor;
                    pixels[y * width + x] = new Color(edgeColor.r, edgeColor.g, edgeColor.b, edgeColor.a * alpha);
                }
                else
                {
                    if (borderWidth > 0f && dist >= -borderWidth - 0.5f)
                    {
                        float borderBlend = Mathf.Clamp01((-borderWidth + 0.5f - dist));
                        pixels[y * width + x] = Color.Lerp(borderColor, gradColor, borderBlend);
                    }
                    else
                    {
                        pixels[y * width + x] = gradColor;
                    }
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private void CreateCleanTextures()
    {
        // 1. Fullscreen Dim Backdrop
        backdropTex = new Texture2D(1, 1);
        backdropTex.SetPixel(0, 0, new Color(0.04f, 0.02f, 0.01f, 0.85f));
        backdropTex.Apply();

        // 2. Rounded Modal Card
        Color solidPanel = new Color(0.18f, 0.10f, 0.06f, 0.98f);
        panelBgTex = CreateRoundedGradientTexture(
            48, 48, 16,
            solidPanel,
            solidPanel,
            new Color(0.32f, 0.18f, 0.11f, 0.90f),
            2.2f
        );

        // 3. Primary Button (full pill)
        Color primarySolid = new Color(0.72f, 0.34f, 0.12f, 1.0f);
        Color primaryHover = new Color(0.80f, 0.40f, 0.16f, 1.0f);
        btnPrimaryTex = CreateRoundedGradientTexture(96, 44, 21, primarySolid, primarySolid, primarySolid, 0f);
        btnPrimaryHoverTex = CreateRoundedGradientTexture(96, 44, 21, primaryHover, primaryHover, primaryHover, 0f);

        // 4. Secondary Button (full pill)
        Color secSolid = new Color(0.14f, 0.08f, 0.05f, 0.95f);
        Color secHover = new Color(0.22f, 0.12f, 0.07f, 1.0f);
        btnSecondaryTex = CreateRoundedGradientTexture(96, 44, 21, secSolid, secSolid, new Color(0.30f, 0.16f, 0.10f, 0.85f), 2.0f);
        btnSecondaryHoverTex = CreateRoundedGradientTexture(96, 44, 21, secHover, secHover, new Color(0.40f, 0.22f, 0.14f, 0.90f), 2.0f);

        // 5. Progress Bar Trough (full pill)
        Color barBg = new Color(0.10f, 0.05f, 0.03f, 0.98f);
        barBgTex = CreateRoundedGradientTexture(96, 24, 11, barBg, barBg, barBg, 0f);

        // 6. Progress Bar Fill (full pill)
        Color barFill = new Color(0.78f, 0.38f, 0.12f, 1.0f);
        barFillTex = CreateRoundedGradientTexture(96, 24, 11, barFill, barFill, barFill, 0f);

        // 7. Checklist Item Rows
        Color rowBg = new Color(0.14f, 0.08f, 0.05f, 0.80f);
        itemRowBgTex = CreateRoundedGradientTexture(32, 20, 8, rowBg, rowBg, rowBg, 0f);

        Color rowActive = new Color(0.24f, 0.13f, 0.08f, 0.92f);
        itemRowActiveTex = CreateRoundedGradientTexture(32, 20, 8, rowActive, rowActive, rowActive, 0f);

        // 8. Divider
        dividerTex = new Texture2D(32, 1);
        for (int x = 0; x < 32; x++)
        {
            float alpha = Mathf.Sin((x / 31f) * Mathf.PI) * 0.45f;
            dividerTex.SetPixel(x, 0, new Color(0.60f, 0.38f, 0.24f, alpha));
        }
        dividerTex.Apply();
    }

    #endregion

    private void InitStyles(float scale)
    {
        bool created = false;
        if (panelStyle == null || panelStyle.normal.background == null)
        {
            created = true;
            panelStyle = new GUIStyle();
            panelStyle.normal.background = panelBgTex;
            panelStyle.border = new RectOffset(16, 16, 16, 16);

            titleStyle = new GUIStyle();
            bodyStyle = new GUIStyle();
            statusStyle = new GUIStyle();
            btnPrimaryStyle = new GUIStyle();
            btnSecondaryStyle = new GUIStyle();
            itemLabelStyle = new GUIStyle();
            itemStatusStyle = new GUIStyle();
            itemRowStyle = new GUIStyle();
            itemRowActiveStyle = new GUIStyle();

            // Static style properties set once on creation
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.alignment = TextAnchor.MiddleCenter;
            titleStyle.normal.textColor = new Color(0.96f, 0.82f, 0.55f);

            bodyStyle.alignment = TextAnchor.UpperCenter;
            bodyStyle.wordWrap = true;
            bodyStyle.normal.textColor = new Color(0.92f, 0.88f, 0.84f);

            statusStyle.alignment = TextAnchor.MiddleCenter;
            statusStyle.normal.textColor = new Color(0.90f, 0.78f, 0.55f);

            btnPrimaryStyle.fontStyle = FontStyle.Bold;
            btnPrimaryStyle.alignment = TextAnchor.MiddleCenter;
            btnPrimaryStyle.normal.textColor = Color.white;
            btnPrimaryStyle.hover.textColor = Color.white;
            btnPrimaryStyle.normal.background = btnPrimaryTex;
            btnPrimaryStyle.hover.background = btnPrimaryHoverTex;
            btnPrimaryStyle.active.background = btnPrimaryHoverTex;
            btnPrimaryStyle.border = new RectOffset(21, 21, 21, 21);

            btnSecondaryStyle.fontStyle = FontStyle.Normal;
            btnSecondaryStyle.alignment = TextAnchor.MiddleCenter;
            btnSecondaryStyle.normal.textColor = new Color(0.90f, 0.84f, 0.76f);
            btnSecondaryStyle.hover.textColor = Color.white;
            btnSecondaryStyle.normal.background = btnSecondaryTex;
            btnSecondaryStyle.hover.background = btnSecondaryHoverTex;
            btnSecondaryStyle.active.background = btnSecondaryHoverTex;
            btnSecondaryStyle.border = new RectOffset(21, 21, 21, 21);

            itemRowStyle.normal.background = itemRowBgTex;
            itemRowStyle.border = new RectOffset(8, 8, 8, 8);

            itemRowActiveStyle.normal.background = itemRowActiveTex;
            itemRowActiveStyle.border = new RectOffset(8, 8, 8, 8);

            itemLabelStyle.alignment = TextAnchor.MiddleLeft;
            itemLabelStyle.normal.textColor = new Color(0.92f, 0.88f, 0.84f);

            itemStatusStyle.fontStyle = FontStyle.Bold;
            itemStatusStyle.alignment = TextAnchor.MiddleRight;
            itemStatusStyle.normal.textColor = new Color(0.90f, 0.72f, 0.40f);
        }

        if (!created && Mathf.Approximately(scale, lastStyledScale))
        {
            return;
        }
        lastStyledScale = scale;

        titleStyle.fontSize = Mathf.RoundToInt(15f * scale);
        bodyStyle.fontSize = Mathf.RoundToInt(11f * scale);
        statusStyle.fontSize = Mathf.RoundToInt(11f * scale);
        btnPrimaryStyle.fontSize = Mathf.RoundToInt(14f * scale);
        btnSecondaryStyle.fontSize = Mathf.RoundToInt(13f * scale);
        itemLabelStyle.fontSize = Mathf.RoundToInt(13.5f * scale);
        itemStatusStyle.fontSize = Mathf.RoundToInt(13.5f * scale);
    }

    /// <summary>
    /// Helper for resolving trilingual strings: 0 = Indonesian, 1 = English, 2 = Javanese.
    /// </summary>
    private static string L(int lang, string idText, string enText, string jvText)
    {
        switch (lang)
        {
            case 1: return enText;
            case 2: return jvText;
            default: return idText;
        }
    }

    void OnGUI()
    {
        if (UseUGUI)
        {
            if (GetComponent<StartupAssetDownloader_UGUI>() == null)
            {
                gameObject.AddComponent<StartupAssetDownloader_UGUI>();
            }
            return;
        }

        if (currentState == DialogState.Closed)
        {
            return;
        }

        if (backdropTex == null || panelBgTex == null)
        {
            CreateCleanTextures();
        }

        GUI.depth = -100;

        float dpiScale = Screen.dpi > 0 ? (Screen.dpi / 160f) : 1f;
        float resScale = Mathf.Min(Screen.width, Screen.height) / 540f;
        float scale = Mathf.Clamp(Mathf.Max(dpiScale, resScale), 1.0f, 2.2f);

        InitStyles(scale);

        // 1. Fullscreen Dim Backdrop
        Rect screenRect = new Rect(0, 0, Screen.width, Screen.height);
        GUI.DrawTexture(screenRect, backdropTex);

        // 2. Centered Modal Box (fits 6 Wayang characters neatly)
        float modalWidth = Mathf.Min(Screen.width * 0.92f, 440f * scale);
        float modalHeight;
        switch (currentState)
        {
            case DialogState.Prompt:
                modalHeight = Mathf.Min(Screen.height * 0.94f, 615f * scale);
                break;
            case DialogState.Downloading:
                modalHeight = Mathf.Min(Screen.height * 0.94f, 505f * scale);
                break;
            default:
                modalHeight = Mathf.Min(Screen.height * 0.85f, 305f * scale);
                break;
        }

        float modalX = (Screen.width - modalWidth) * 0.5f;
        float modalY = (Screen.height - modalHeight) * 0.5f;
        Rect modalRect = new Rect(modalX, modalY, modalWidth, modalHeight);

        // Draw Clean Rounded Modal Panel
        GUI.Box(modalRect, GUIContent.none, panelStyle);

        // 3. Render Modal Content
        float pad = 12f * scale;
        Rect contentRect = new Rect(modalX + pad, modalY + pad, modalWidth - (pad * 2f), modalHeight - (pad * 2f));

        switch (currentState)
        {
            case DialogState.Prompt:
                DrawPromptContent(contentRect, scale);
                break;
            case DialogState.Downloading:
                DrawDownloadingContent(contentRect, scale);
                break;
            case DialogState.Completed:
                DrawCompletedContent(contentRect, scale);
                break;
            case DialogState.Failed:
                DrawFailedContent(contentRect, scale);
                break;
        }
    }

    private void DrawPromptContent(Rect area, float scale)
    {
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        float y = area.y;

        // Title
        string title = L(lang, "Pilih Model 3D untuk Diunduh", "Choose 3D Models to Download", "Pilih Modhèl 3D sing Diundhuh");
        GUI.Label(new Rect(area.x, y, area.width, 22f * scale), title, titleStyle);
        y += 24f * scale;

        // Subtitle instructions
        string subtitle = L(lang,
            "Pilih model yang ingin diunduh untuk tampilan instan.",
            "Select models to pre-download for instant AR display.",
            "Pilih modhèl sing arep diundhuh supaya AR langsung katon."
        );
        GUI.Label(new Rect(area.x, y, area.width, 16f * scale), subtitle, bodyStyle);
        y += 18f * scale;

        // Slim Divider Line
        float divWidth = area.width * 0.80f;
        float divX = area.x + (area.width - divWidth) * 0.5f;
        GUI.DrawTexture(new Rect(divX, y, divWidth, 1f * scale), dividerTex);
        y += 8f * scale;

        // Quick selection action buttons: [ Select All ] and [ Clear Selection ]
        float selectBtnHeight = 36f * scale;
        float gap = 8f * scale;
        float selectBtnWidth = (area.width - gap) * 0.5f;

        string selectAllText = L(lang, "Pilih Semua", "Select All", "Pilih Kabeh");
        if (GUI.Button(new Rect(area.x, y, selectBtnWidth, selectBtnHeight), selectAllText, btnSecondaryStyle))
        {
            SelectAll();
        }

        string clearText = L(lang, "Kosongkan Pilihan", "Clear Selection", "Busek Pilihan");
        if (GUI.Button(new Rect(area.x + selectBtnWidth + gap, y, selectBtnWidth, selectBtnHeight), clearText, btnSecondaryStyle))
        {
            DeselectAll();
        }
        y += selectBtnHeight + (8f * scale);

        // Checklist of 6 Wayang Models (No Wawa)
        float itemRowHeight = 35f * scale;
        for (int i = 0; i < AllModels.Length; i++)
        {
            ModelEntry entry = AllModels[i];
            bool isCached = IsModelCached(entry);

            Rect rowRect = new Rect(area.x, y, area.width, itemRowHeight);
            bool isActive = entry.isSelected;
            GUI.Box(rowRect, GUIContent.none, isActive ? itemRowActiveStyle : itemRowStyle);

            // Click entire row to toggle
            if (GUI.Button(rowRect, GUIContent.none, GUIStyle.none))
            {
                entry.isSelected = !entry.isSelected;
            }

            // Checkbox visual tag (precomputed string, zero GC)
            string nameStr = entry.isSelected ? entry.checkedRowLabel : entry.uncheckedRowLabel;
            GUI.Label(new Rect(area.x + (6f * scale), y, area.width * 0.65f, itemRowHeight), nameStr, itemLabelStyle);

            // Right status badge
            string statusStr;
            Color statusColor;

            if (isCached)
            {
                statusStr = L(lang, "✓ Tersedia", "✓ Ready", "✓ Cumepak");
                statusColor = new Color(0.48f, 0.88f, 0.42f);
            }
            else if (entry.isSelected)
            {
                statusStr = L(lang, "Dipilih", "Selected", "Dipilih");
                statusColor = new Color(0.92f, 0.84f, 0.65f);
            }
            else
            {
                statusStr = L(lang, "Lewati", "Skip", "Liwati");
                statusColor = new Color(0.55f, 0.50f, 0.46f);
            }

            Color oldCol = itemStatusStyle.normal.textColor;
            itemStatusStyle.normal.textColor = statusColor;
            GUI.Label(new Rect(area.x + (area.width * 0.65f), y, (area.width * 0.35f) - (8f * scale), itemRowHeight), statusStr, itemStatusStyle);
            itemStatusStyle.normal.textColor = oldCol;

            y += itemRowHeight + (4f * scale);
        }

        y += 6f * scale;

        // Action Buttons (recompute string only when selection mask, cache state, or language changes)
        int selectionMask = 0;
        for (int i = 0; i < AllModels.Length; i++)
        {
            if (AllModels[i].isSelected) selectionMask |= (1 << i);
        }
        if (selectionMask != cachedPromptMask || lang != cachedPromptLang)
        {
            cachedPromptMask = selectionMask;
            cachedPromptLang = lang;
            cachedMissingCount = GetSelectedMissingCount();
            cachedMissingBytes = GetSelectedMissingBytes();

            if (cachedMissingCount > 0)
            {
                cachedPrimaryBtnText = L(lang,
                    $"Unduh Pilihan ({cachedMissingCount})  •  ~{FormatBytes(cachedMissingBytes)}",
                    $"Download Selected ({cachedMissingCount})  •  ~{FormatBytes(cachedMissingBytes)}",
                    $"Undhuh Pilihan ({cachedMissingCount})  •  ~{FormatBytes(cachedMissingBytes)}"
                );
            }
            else
            {
                cachedPrimaryBtnText = L(lang,
                    "Semua Pilihan Tersedia ✓ (Mulai AR)",
                    "All Selected Are Ready ✓ (Start AR)",
                    "Kabeh Pilihan Cumepak ✓ (Miwiti AR)"
                );
            }
        }

        int missingCount = cachedMissingCount;
        float btnHeight = 46f * scale;
        string primaryText = cachedPrimaryBtnText;

        Rect primaryBtnRect = new Rect(area.x, y, area.width, btnHeight);
        if (GUI.Button(primaryBtnRect, primaryText, btnPrimaryStyle))
        {
            if (missingCount > 0)
            {
                StartDownloadSelected();
            }
            else
            {
                CloseDialog();
            }
        }
        y += btnHeight + (6f * scale);

        string btnLaterText = L(lang,
            "Nanti Saja (Unduh Saat Pindai)",
            "Later (Download on Scan)",
            "Mengko Wae (Undhuh Pas Dipindai)"
        );

        Rect secondaryBtnRect = new Rect(area.x, y, area.width, btnHeight);
        if (GUI.Button(secondaryBtnRect, btnLaterText, btnSecondaryStyle))
        {
            CloseDialog();
        }

        y += btnHeight + (8f * scale);
        string clearCacheText = L(lang, "Hapus Cache", "Clear Cache", "Busak Cache");
        Rect clearCacheRect = new Rect(area.x, y, area.width, 38f * scale);
        if (GUI.Button(clearCacheRect, clearCacheText, btnSecondaryStyle))
        {
            CloseDialog();
            if (ARGuidanceHUD.Instance != null)
            {
                ARGuidanceHUD.Instance.OpenCacheConfirm();
            }
        }
    }

    private void DrawDownloadingContent(Rect area, float scale)
    {
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        float y = area.y;

        // Title
        string title = L(lang, "Mengunduh Model 3D...", "Downloading 3D Models...", "Ngemot / Ngundhuh Modhèl 3D...");
        GUI.Label(new Rect(area.x, y, area.width, 22f * scale), title, titleStyle);
        y += 24f * scale;

        // Current status label
        GUI.Label(new Rect(area.x, y, area.width, 18f * scale), currentStatusMessage, statusStyle);
        y += 20f * scale;

        // Rounded Progress Bar
        float barHeight = 16f * scale;
        Rect barBgRect = new Rect(area.x, y, area.width, barHeight);
        GUI.DrawTexture(barBgRect, barBgTex);

        float fillRatio = Mathf.Clamp01(overallProgress);
        if (fillRatio > 0.01f)
        {
            float fillWidth = fillRatio * area.width;
            GUI.BeginGroup(new Rect(area.x, y, fillWidth, barHeight));
            GUI.DrawTexture(new Rect(0, 0, area.width, barHeight), barFillTex);
            GUI.EndGroup();
        }

        int overallPct = Mathf.RoundToInt(overallProgress * 100f);
        if (overallPct != lastProgressPercent || currentlyDownloadingIndex != lastProgressIndex)
        {
            lastProgressPercent = overallPct;
            lastProgressIndex = currentlyDownloadingIndex;
            long downloadedEstimate = totalBytesDownloadedSoFar + (long)(currentFileProgress * (currentlyDownloadingIndex >= 0 ? AllModels[currentlyDownloadingIndex].fileSizeBytes : 0));
            cachedProgressText = $"{overallPct}%  ({FormatBytes(downloadedEstimate)} / {FormatBytes(totalBytesToDownload)})";
        }
        GUI.Label(new Rect(area.x, y, area.width, barHeight), cachedProgressText, statusStyle);
        y += barHeight + (10f * scale);

        // Items Checklist (6 Wayang Models)
        float itemRowHeight = 32f * scale;
        for (int i = 0; i < AllModels.Length; i++)
        {
            ModelEntry entry = AllModels[i];
            bool isCached = IsModelCached(entry);
            bool isCurrent = (i == currentlyDownloadingIndex);

            Rect rowRect = new Rect(area.x, y, area.width, itemRowHeight);
            GUI.Box(rowRect, GUIContent.none, isCurrent ? itemRowActiveStyle : itemRowStyle);

            GUI.Label(new Rect(area.x + (6f * scale), y, area.width * 0.65f, itemRowHeight), entry.downloadingRowLabel, itemLabelStyle);

            string statusStr;
            Color statusColor;

            if (!entry.isSelected)
            {
                statusStr = L(lang, "- Dilewati", "- Skipped", "- Diliwati");
                statusColor = new Color(0.50f, 0.46f, 0.42f);
            }
            else if (isCached)
            {
                statusStr = L(lang, "✓ Tersedia", "✓ Ready", "✓ Cumepak");
                statusColor = new Color(0.48f, 0.88f, 0.42f);
            }
            else if (isCurrent)
            {
                int filePct = Mathf.Clamp(Mathf.RoundToInt(currentFileProgress * 100f), 0, 100);
                if (cachedPercentLabels == null)
                {
                    cachedPercentLabels = new string[101];
                    for (int p = 0; p <= 100; p++) cachedPercentLabels[p] = $"{p}%";
                }
                statusStr = cachedPercentLabels[filePct];
                statusColor = new Color(0.95f, 0.78f, 0.35f);
            }
            else
            {
                statusStr = L(lang, "Antrean", "Queued", "Antri");
                statusColor = new Color(0.68f, 0.64f, 0.60f);
            }

            Color oldCol = itemStatusStyle.normal.textColor;
            itemStatusStyle.normal.textColor = statusColor;
            GUI.Label(new Rect(area.x + (area.width * 0.65f), y, (area.width * 0.35f) - (8f * scale), itemRowHeight), statusStr, itemStatusStyle);
            itemStatusStyle.normal.textColor = oldCol;

            y += itemRowHeight + (4f * scale);
        }

        y += 8f * scale;

        // Cancel Button
        float btnHeight = 44f * scale;
        string cancelText = L(lang, "Batal / Lanjutkan Nanti", "Cancel / Continue Later", "Batal / Banjurake Mengko");
        Rect cancelBtnRect = new Rect(area.x, y, area.width, btnHeight);
        if (GUI.Button(cancelBtnRect, cancelText, btnSecondaryStyle))
        {
            CancelDownloads();
        }
    }

    private void DrawCompletedContent(Rect area, float scale)
    {
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        float y = area.y + (16f * scale);

        string title = L(lang, "Unduhan Berhasil!", "Download Complete!", "Pangundhuhan Kasil!");
        GUI.Label(new Rect(area.x, y, area.width, 26f * scale), $"✓  {title}", titleStyle);
        y += 32f * scale;

        string body = L(lang,
            "Model 3D pilihan telah tersimpan di perangkat.\nKartu AR kini dapat ditampilkan secara instan!",
            "Selected 3D models are cached on your device.\nAR cards will now display instantly!",
            "Modhèl 3D pilihan wis kasimpen ing piranti.\nKertu AR saiki bisa langsung katon!"
        );

        GUI.Label(new Rect(area.x, y, area.width, 60f * scale), body, bodyStyle);
        y += 66f * scale;

        float btnHeight = 48f * scale;
        string btnText = L(lang, "Mulai Jelajah AR", "Start AR Experience", "Miwiti Jelajah AR");
        Rect okBtnRect = new Rect(area.x, y, area.width, btnHeight);
        if (GUI.Button(okBtnRect, btnText, btnPrimaryStyle))
        {
            currentState = DialogState.Closed;
        }
    }

    private void DrawFailedContent(Rect area, float scale)
    {
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        float y = area.y + (16f * scale);

        string title = L(lang, "Unduhan Terputus", "Download Interrupted", "Pangundhuhan Pedhot");
        GUI.Label(new Rect(area.x, y, area.width, 26f * scale), $"⚠  {title}", titleStyle);
        y += 32f * scale;

        string body = string.IsNullOrEmpty(errorMessage)
            ? L(lang, "Periksa koneksi internet Anda.", "Please check your internet connection.", "Mangga priksa sambungan internet panjenengan.")
            : errorMessage;

        GUI.Label(new Rect(area.x, y, area.width, 50f * scale), body, bodyStyle);
        y += 56f * scale;

        float btnHeight = 46f * scale;
        string retryText = L(lang, "Coba Lagi", "Retry Download", "Cobi Malih");
        Rect retryBtnRect = new Rect(area.x, y, area.width, btnHeight);
        if (GUI.Button(retryBtnRect, retryText, btnPrimaryStyle))
        {
            StartDownloadSelected();
        }
        y += btnHeight + (8f * scale);

        string closeText = L(lang, "Tutup (Lanjutkan)", "Continue Anyway", "Tutup (Banjurake)");
        Rect closeBtnRect = new Rect(area.x, y, area.width, btnHeight);
        if (GUI.Button(closeBtnRect, closeText, btnSecondaryStyle))
        {
            currentState = DialogState.Closed;
        }
    }

    void OnDestroy()
    {
        if (activeWebRequest != null)
        {
            activeWebRequest.Abort();
            activeWebRequest.Dispose();
            activeWebRequest = null;
        }
        DestroyTextureSafe(ref backdropTex);
        DestroyTextureSafe(ref panelBgTex);
        DestroyTextureSafe(ref btnPrimaryTex);
        DestroyTextureSafe(ref btnPrimaryHoverTex);
        DestroyTextureSafe(ref btnSecondaryTex);
        DestroyTextureSafe(ref btnSecondaryHoverTex);
        DestroyTextureSafe(ref barBgTex);
        DestroyTextureSafe(ref barFillTex);
        DestroyTextureSafe(ref itemRowBgTex);
        DestroyTextureSafe(ref itemRowActiveTex);
        DestroyTextureSafe(ref dividerTex);
        if (_instance == this) _instance = null;
    }

    private static void DestroyTextureSafe(ref Texture2D tex)
    {
        if (tex != null)
        {
            Destroy(tex);
            tex = null;
        }
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024f:F1} KB";
        return $"{bytes / (1024f * 1024f):F1} MB";
    }
}
