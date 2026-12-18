using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using GLTFast;

#if !UNITY_WEBGL
using Vuforia;
#endif
using Zappar;

/// <summary>
/// Attached to a Vuforia ImageTarget to dynamically stream and instantiate a GLB 3D model
/// from an external server (e.g. GitHub Pages) with offline local disk caching.
/// </summary>
public class RemoteModelLoader : MonoBehaviour
{
    [Header("Model Identification")]
    [Tooltip("Character identifier (e.g. 'Arjuna', 'Bima', 'Gatotkaca').")]
    public string characterName = "Arjuna";

    [Tooltip("GLB file name on the server (e.g. 'arjuna 3d.glb', 'bima 3d.glb').")]
    public string modelFileName = "arjuna 3d.glb";

    [Header("Mount & Transform")]
    [Tooltip("Transform under which the model will be instantiated. Defaults to this GameObject.")]
    public Transform mountPoint;

    [Tooltip("Local position offset relative to mountPoint.")]
    public Vector3 localPositionOffset = Vector3.zero;

    [Tooltip("Local scale of the instantiated model.")]
    public Vector3 localScale = new Vector3(0.1f, 0.1f, 0.1f);

    [Tooltip("Local rotation of the instantiated model.")]
    public Vector3 localRotation = Vector3.zero;

    [Header("Loading Behavior")]
    [Tooltip("If true, starts downloading as soon as the app starts. If false, only downloads when camera first scans this card.")]
    public bool preloadOnStart = false;

    [Tooltip("Optional local fallback prefab from Assets to use if offline and not in cache.")]
    public GameObject localFallbackPrefab;

    [Header("Audio Feedback")]
    [Tooltip("Play a character-specific sound effect when this Wayang model finishes loading.")]
    public bool playSoundOnLoad = true;

    [Tooltip("Optional override clip; if empty, loads Resources/Audio/Wayang/<characterName>.")]
    public AudioClip customLoadSound;

    // Runtime state
    private GameObject instantiatedModel;
    private GltfImport activeGltfImport;
    private bool isDownloading = false;
    private bool hasLoaded = false;
    private bool isUsingFallbackPrefab = false;
    private GameObject activeLoadingIndicator;
    private readonly List<Texture2D> ownedRuntimeTextures = new List<Texture2D>();
    private readonly List<Material> ownedRuntimeMaterials = new List<Material>();
#if !UNITY_WEBGL
    private ObserverBehaviour observerBehaviour;
#endif
    private ZapparImageTrackingTarget zapparTarget;
#if UNITY_WEBGL && !UNITY_EDITOR
    private const int WebGlMaxLoadedModels = 3;
    private static readonly List<RemoteModelLoader> s_WebGlLruLoaders = new List<RemoteModelLoader>();
#endif

    private static readonly ImportSettings s_ImportSettings = new ImportSettings
    {
        GenerateMipMaps = false,
        TexturesReadable = false,
        AnisotropicFilterLevel = 1
    };

    private static readonly InstantiationSettings s_InstantiationSettings = new InstantiationSettings
    {
        SkinUpdateWhenOffscreen = false
    };

    public GameObject LoadedModel => instantiatedModel;
    public bool IsLoaded => hasLoaded;

    public event Action<GameObject> OnModelLoaded;

    void Awake()
    {
        if (mountPoint == null)
        {
            mountPoint = transform;
        }

#if !UNITY_WEBGL
        observerBehaviour = GetComponent<ObserverBehaviour>();
        if (observerBehaviour != null)
        {
            observerBehaviour.OnTargetStatusChanged += OnTargetStatusChanged;
        }
#endif

        zapparTarget = GetComponent<ZapparImageTrackingTarget>();
        if (zapparTarget != null)
        {
            zapparTarget.OnSeenEvent.AddListener(OnZapparTargetSeen);
        }
    }

    void OnDestroy()
    {
#if !UNITY_WEBGL
        if (observerBehaviour != null)
        {
            observerBehaviour.OnTargetStatusChanged -= OnTargetStatusChanged;
        }
#endif

        if (zapparTarget != null)
        {
            zapparTarget.OnSeenEvent.RemoveListener(OnZapparTargetSeen);
        }

        CleanupOwnedModelResources();
    }

    private void CleanupOwnedModelResources()
    {
        for (int i = 0; i < ownedRuntimeMaterials.Count; i++)
        {
            if (ownedRuntimeMaterials[i] != null) Destroy(ownedRuntimeMaterials[i]);
        }
        ownedRuntimeMaterials.Clear();

        for (int i = 0; i < ownedRuntimeTextures.Count; i++)
        {
            if (ownedRuntimeTextures[i] != null) Destroy(ownedRuntimeTextures[i]);
        }
        ownedRuntimeTextures.Clear();

        if (instantiatedModel != null)
        {
            Destroy(instantiatedModel);
            instantiatedModel = null;
        }

        if (activeGltfImport != null)
        {
            activeGltfImport.Dispose();
            activeGltfImport = null;
        }
        isUsingFallbackPrefab = false;
#if UNITY_WEBGL && !UNITY_EDITOR
        s_WebGlLruLoaders.Remove(this);
#endif
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    private void TouchAndEvictWebGlLruCache()
    {
        s_WebGlLruLoaders.Remove(this);
        s_WebGlLruLoaders.Add(this);

        for (int i = 0; i < s_WebGlLruLoaders.Count && s_WebGlLruLoaders.Count > WebGlMaxLoadedModels; )
        {
            var candidate = s_WebGlLruLoaders[i];
            if (candidate == null)
            {
                s_WebGlLruLoaders.RemoveAt(i);
                continue;
            }
            if (candidate == this)
            {
                i++;
                continue;
            }
            var mindar = candidate.GetComponent<MindARImageTarget>();
            if (mindar != null && mindar.IsTracked)
            {
                i++;
                continue;
            }
            s_WebGlLruLoaders.RemoveAt(i);
            candidate.CleanupOwnedModelResources();
            candidate.hasLoaded = false;
            Debug.Log($"[RemoteModelLoader] Evicted cached WebGL model '{candidate.characterName}' to free memory.");
        }
    }
#endif

    void Start()
    {
        if (preloadOnStart)
        {
            _ = EnsureModelLoadedAsync();
        }
    }

    public void ResetAndReloadIfNeeded()
    {
        if (isDownloading) return;

        CleanupOwnedModelResources();
        hasLoaded = false;

        bool isVisibleNow = false;
#if !UNITY_WEBGL
        if (observerBehaviour != null)
        {
            var st = observerBehaviour.TargetStatus.Status;
            isVisibleNow = st == Status.TRACKED || st == Status.EXTENDED_TRACKED;
        }
#endif
        var zVis = GetComponent<ZapparTargetVisibilityHandler>();
        if (zVis != null && zVis.IsVisible)
        {
            isVisibleNow = true;
        }
        var mindar = GetComponent<MindARImageTarget>();
        if (mindar != null && mindar.IsTracked)
        {
            isVisibleNow = true;
        }

        if (preloadOnStart || isVisibleNow)
        {
            _ = EnsureModelLoadedAsync();
        }
    }

    private void TriggerLoadIfNeeded()
    {
        if (!hasLoaded && !isDownloading)
        {
            RunLoadWithLogging();
        }
    }

    private async void RunLoadWithLogging()
    {
        try
        {
            await EnsureModelLoadedAsync();
        }
        catch (Exception ex)
        {
            Debug.LogError($"[RemoteModelLoader] Unhandled model load error for '{characterName}': {ex}");
        }
    }

    private void OnZapparTargetSeen()
    {
        WayangCardGallery.UnlockCharacter(characterName);
        TriggerLoadIfNeeded();
    }

#if !UNITY_WEBGL
    private void OnTargetStatusChanged(ObserverBehaviour behaviour, TargetStatus status)
    {
        // When card is detected in view
        if (status.Status == Status.TRACKED || status.Status == Status.EXTENDED_TRACKED)
        {
            WayangCardGallery.UnlockCharacter(characterName);
            TriggerLoadIfNeeded();
        }
    }
#endif

    /// <summary>
    /// Loads the model asynchronously from local cache, remote URL, or local fallback.
    /// </summary>
    public async Task<GameObject> EnsureModelLoadedAsync()
    {
        if (hasLoaded && instantiatedModel != null)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            TouchAndEvictWebGlLruCache();
#endif
            return instantiatedModel;
        }

        if (isDownloading)
        {
            while (isDownloading)
            {
                await Task.Yield();
            }
            return instantiatedModel;
        }

        isDownloading = true;
        ShowLoadingIndicator(true);

        try
        {
            RemoteWayangConfig config = RemoteWayangConfig.Instance;
            bool useRemote = config != null ? config.useRemoteModels : true;
            bool useCache = config != null ? config.enableLocalDiskCache : true;
#if UNITY_WEBGL && !UNITY_EDITOR
            // WebGL cannot use DownloadHandlerFile / local filesystem paths; stream into memory & rely on browser HTTP cache.
            useCache = false;
#endif

            string cacheDirPath = Path.Combine(Application.persistentDataPath, "ModelCache");
            string safeFileName = $"{characterName}_{modelFileName}".Replace(" ", "_");
            string cachedFilePath = Path.Combine(cacheDirPath, safeFileName);

            // If StartupAssetDownloader is actively downloading this file, wait for it to complete
            string tempDownloadingPath = cachedFilePath + ".tmp";
            if (useCache && File.Exists(tempDownloadingPath))
            {
                Debug.Log($"[RemoteModelLoader] '{characterName}' is currently being downloaded by StartupAssetDownloader, waiting...");
                int waitCount = 0;
                while (File.Exists(tempDownloadingPath) && waitCount < 150) // Max 30 seconds wait
                {
                    await Task.Delay(200);
                    waitCount++;
                }
            }

            // Step 1: Check if already cached on local device disk
            if (useCache && File.Exists(cachedFilePath))
            {
                Debug.Log($"[RemoteModelLoader] Loading '{characterName}' from local disk cache: {cachedFilePath}");
                bool loadedFromCache = await LoadGlbFromPathOrUrlAsync(cachedFilePath);
                if (loadedFromCache)
                {
                    FinalizeModelSetup();
                    return instantiatedModel;
                }
            }

            // Step 2: Download from remote server if remote mode is enabled
            if (useRemote && config != null)
            {
                string fullUrl = config.GetFullModelUrl(characterName, modelFileName);
                if (!string.IsNullOrEmpty(fullUrl))
                {
                    Debug.Log($"[RemoteModelLoader] Fetching '{characterName}' from server: {fullUrl}");

                    if (useCache)
                    {
                        bool downloaded = await DownloadToFileAsync(fullUrl, cachedFilePath);
                        if (downloaded)
                        {
                            StartupAssetDownloader.InvalidateCacheStatus();
                            bool loadedFromFile = await LoadGlbFromPathOrUrlAsync(cachedFilePath);
                            if (loadedFromFile)
                            {
                                FinalizeModelSetup();
                                return instantiatedModel;
                            }
                        }
                    }
                    else
                    {
                            byte[] glbData = await DownloadBinaryAsync(fullUrl);
                            if (this == null) return null;
                            if (glbData != null && glbData.Length > 0)
                            {
                                var gltfImport = new GltfImport();
                                bool success = await gltfImport.LoadGltfBinary(glbData, new Uri(fullUrl), s_ImportSettings);
                                if (this == null)
                                {
                                    gltfImport.Dispose();
                                    return null;
                                }
                                if (success)
                                {
                                    activeGltfImport = gltfImport;
                                    GameObject root = new GameObject($"{characterName} 3D");
                                    root.transform.SetParent(mountPoint, false);
                                    instantiatedModel = root;
                                    try
                                    {
                                        var instantiator = new GameObjectInstantiator(gltfImport, root.transform, settings: s_InstantiationSettings);
                                        await gltfImport.InstantiateMainSceneAsync(instantiator);
                                    }
                                    catch
                                    {
                                        CleanupOwnedModelResources();
                                        throw;
                                    }
                                    if (this == null)
                                    {
                                        CleanupOwnedModelResources();
                                        return null;
                                    }

                                    FinalizeModelSetup();
                                    return instantiatedModel;
                                }
                                gltfImport.Dispose();
                            }
                    }
                }
            }

            // Step 3: Local Fallback
            if (localFallbackPrefab != null)
            {
                Debug.LogWarning($"[RemoteModelLoader] Using local fallback prefab for '{characterName}'");
                isUsingFallbackPrefab = true;
                instantiatedModel = Instantiate(localFallbackPrefab, mountPoint);
                instantiatedModel.name = $"{characterName} 3D";
                FinalizeModelSetup();
                return instantiatedModel;
            }

            Debug.LogError($"[RemoteModelLoader] Could not load model for '{characterName}'. Check URL and internet connection.");
            return null;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[RemoteModelLoader] Exception while loading '{characterName}': {ex}");
            return null;
        }
        finally
        {
            isDownloading = false;
            ShowLoadingIndicator(false);
        }
    }

    private async Task<bool> LoadGlbFromPathOrUrlAsync(string pathOrUrl)
    {
        var gltfImport = new GltfImport();
        bool success = await gltfImport.Load(pathOrUrl, s_ImportSettings);
        if (this == null)
        {
            gltfImport.Dispose();
            return false;
        }
        if (success)
        {
            activeGltfImport = gltfImport;
            GameObject root = new GameObject($"{characterName} 3D");
            root.transform.SetParent(mountPoint, false);
            instantiatedModel = root;
            try
            {
                var instantiator = new GameObjectInstantiator(gltfImport, root.transform, settings: s_InstantiationSettings);
                await gltfImport.InstantiateMainSceneAsync(instantiator);
            }
            catch
            {
                CleanupOwnedModelResources();
                throw;
            }
            if (this == null)
            {
                CleanupOwnedModelResources();
                return false;
            }
            return true;
        }
        gltfImport.Dispose();
        return false;
    }

    private async Task<bool> DownloadToFileAsync(string url, string destinationPath)
    {
        string dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = destinationPath + ".tmp";
        if (File.Exists(tempPath))
        {
            try { File.Delete(tempPath); } catch { }
        }

        using (UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
        {
            req.downloadHandler = new DownloadHandlerFile(tempPath);
            req.timeout = 180;
            var op = req.SendWebRequest();
            while (!op.isDone)
            {
                if (this == null)
                {
                    req.Abort();
                    return false;
                }
                await Task.Yield();
            }

            if (req.result == UnityWebRequest.Result.Success && File.Exists(tempPath))
            {
                try
                {
                    if (File.Exists(destinationPath)) File.Delete(destinationPath);
                    File.Move(tempPath, destinationPath);
                    return true;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[RemoteModelLoader] Failed to finalize cache for {characterName}: {ex.Message}");
                }
            }
            else
            {
                Debug.LogError($"[RemoteModelLoader] Network error downloading {url}: {req.error}");
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { }
                }
            }
        }
        return false;
    }

    private async Task<byte[]> DownloadBinaryAsync(string url)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(url))
        {
            req.timeout = 180;
            var op = req.SendWebRequest();
            while (!op.isDone)
            {
                if (this == null)
                {
                    req.Abort();
                    return null;
                }
                await Task.Yield();
            }

            if (req.result == UnityWebRequest.Result.Success)
            {
                return req.downloadHandler.data;
            }
            else
            {
                Debug.LogError($"[RemoteModelLoader] Network error downloading {url}: {req.error}");
                return null;
            }
        }
    }

    private void FinalizeModelSetup()
    {
        if (instantiatedModel == null) return;

        Vector3 targetPos = localPositionOffset;
        if (targetPos == Vector3.zero && mountPoint != null && !string.Equals(characterName, "Wawa", StringComparison.OrdinalIgnoreCase))
        {
            Transform card3D = mountPoint.Find("3D Card");
            if (card3D != null)
            {
                targetPos.y = card3D.localPosition.y + (card3D.localScale.y * 0.5f);
            }
        }

        instantiatedModel.transform.localPosition = targetPos;
        instantiatedModel.transform.localEulerAngles = localRotation;
        instantiatedModel.transform.localScale = localScale;

        AlignOrigin(instantiatedModel);

        Renderer[] renderers = instantiatedModel.GetComponentsInChildren<Renderer>(true);

        // Fit BoxCollider BEFORE SmoothCardReveal zeroes localScale on OnEnable()
        BoxCollider box = instantiatedModel.GetComponent<BoxCollider>();
        if (box == null)
        {
            box = instantiatedModel.AddComponent<BoxCollider>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    b.Encapsulate(renderers[i].bounds);
                }
                box.center = instantiatedModel.transform.InverseTransformPoint(b.center);
                Vector3 lossy = instantiatedModel.transform.lossyScale;
                Vector3 fittedSize = new Vector3(
                    lossy.x != 0f ? Mathf.Abs(b.size.x / lossy.x) : 1f,
                    lossy.y != 0f ? Mathf.Abs(b.size.y / lossy.y) : 1f,
                    lossy.z != 0f ? Mathf.Abs(b.size.z / lossy.z) : 1f);
                box.size = new Vector3(
                    Mathf.Max(fittedSize.x, 1.1f),
                    Mathf.Max(fittedSize.y, 2.0f),
                    Mathf.Max(fittedSize.z, 0.6f));
            }
            else
            {
                box.center = Vector3.zero;
                box.size = new Vector3(1.1f, 2.0f, 0.6f);
            }
        }

        // Auto-add RotateOnDrag for interactive rotation
        RotateOnDrag rod = instantiatedModel.GetComponent<RotateOnDrag>();
        if (rod == null)
        {
            rod = instantiatedModel.AddComponent<RotateOnDrag>();
            rod.autoRotate = true;
            rod.autoRotateSpeed = 20f;
            rod.enablePinchToScale = true;
        }

        // Auto-add SmoothCardReveal for juicy pop-in scale animation and gamelan chime
        SmoothCardReveal scr = instantiatedModel.GetComponent<SmoothCardReveal>();
        if (scr == null)
        {
            scr = instantiatedModel.AddComponent<SmoothCardReveal>();
        }

        // Auto-add WayangPuppetAnimator for rigged Wayang arm gestures
        WayangPuppetAnimator puppetAnim = instantiatedModel.GetComponent<WayangPuppetAnimator>();
        if (puppetAnim == null)
        {
            puppetAnim = instantiatedModel.AddComponent<WayangPuppetAnimator>();
        }
        puppetAnim.Initialize(characterName);

        // Validate and repair materials to prevent missing shader (pink/magenta model) on device
        ValidateAndRepairMaterials(renderers);

        // Disable shadow casting/receiving and downscale oversized 4K textures for mobile FPS & VRAM
        OptimizeLoadedModelRenderers(renderers);

        hasLoaded = true;
#if UNITY_WEBGL && !UNITY_EDITOR
        TouchAndEvictWebGlLruCache();
#endif
        if (playSoundOnLoad && ARAudioManager.Instance != null && IsTargetCurrentlyVisibleForAudio())
        {
            if (customLoadSound != null)
            {
                ARAudioManager.Instance.PlayCharacterClip(customLoadSound, characterName);
            }
            else
            {
                ARAudioManager.Instance.PlayCharacterLoadSound(characterName);
            }
        }
        OnModelLoaded?.Invoke(instantiatedModel);
        Debug.Log($"[RemoteModelLoader] Successfully loaded and configured '{characterName} 3D'!");
    }

    private bool IsTargetCurrentlyVisibleForAudio()
    {
        var mindar = GetComponent<MindARImageTarget>();
        if (mindar != null) return mindar.IsTracked;

        var zvh = GetComponent<ZapparTargetVisibilityHandler>();
        if (zvh != null) return zvh.IsVisible;

#if !UNITY_WEBGL
        if (observerBehaviour != null)
        {
            var st = observerBehaviour.TargetStatus.Status;
            return st == Status.TRACKED || st == Status.EXTENDED_TRACKED || st == Status.LIMITED;
        }
#endif
        return true;
    }

    /// <summary>
    /// Aligns all Wayang model origins to start at the feet (lowest point of geometry at Y = 0 in model root space).
    /// Shifts all immediate children by -lowestLocalY so the model stands cleanly on the 3D card surface.
    /// </summary>
    private void AlignOrigin(GameObject rootModel)
    {
        if (rootModel == null) return;

        // Skip non-wayang models (e.g. Wawa cat)
        if (string.Equals(characterName, "Wawa", StringComparison.OrdinalIgnoreCase)) return;

        Renderer[] renderers = rootModel.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0) return;

        // Find the vertical renderer bounds in rootModel's local space.
        float lowestLocalY = float.MaxValue;
        float highestLocalY = float.MinValue;
        bool foundVertex = false;

        for (int r = 0; r < renderers.Length; r++)
        {
            Renderer rend = renderers[r];
            if (rend == null) continue;

            Bounds bounds = rend.localBounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 rendererLocalPoint = new Vector3(
                    (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                Vector3 rootLocalPoint = rootModel.transform.InverseTransformPoint(
                    rend.transform.TransformPoint(rendererLocalPoint));

                if (rootLocalPoint.y < lowestLocalY)
                {
                    lowestLocalY = rootLocalPoint.y;
                }
                if (rootLocalPoint.y > highestLocalY)
                {
                    highestLocalY = rootLocalPoint.y;
                }
                foundVertex = true;
            }
        }

        if (!foundVertex) return;

        // Shift root children so feet rest at local Y = 0
        float yShift = -lowestLocalY;
        if (Mathf.Abs(yShift) > 0.001f)
        {
            int childCount = rootModel.transform.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = rootModel.transform.GetChild(i);
                child.localPosition += new Vector3(0f, yShift, 0f);
            }
            Debug.Log($"[RemoteModelLoader] Aligned feet origin for '{characterName}': shifted children by Y {yShift:F4}");
        }
    }

    /// <summary>
    /// Scans renderers for missing or unsupported shaders (e.g. Hidden/InternalErrorShader)
    /// and auto-repairs them using glTF or URP Lit shaders without cloning healthy materials.
    /// </summary>
    private void ValidateAndRepairMaterials(Renderer[] renderers)
    {
        if (instantiatedModel == null || renderers == null || renderers.Length == 0) return;

        Shader gltfShader = null;
        Shader urpLitShader = null;
        Shader urpSimpleLitShader = null;
        bool shadersResolved = false;

        foreach (var r in renderers)
        {
            if (r == null) continue;
            Material[] sharedMats = r.sharedMaterials;
            bool needsRepair = false;

            for (int i = 0; i < sharedMats.Length; i++)
            {
                Material m = sharedMats[i];
                if (m != null && (m.shader == null || m.shader.name == "Hidden/InternalErrorShader" || string.IsNullOrEmpty(m.shader.name) || !m.shader.isSupported))
                {
                    needsRepair = true;
                    break;
                }
            }

            if (!needsRepair) continue;

            if (!shadersResolved)
            {
                gltfShader = Shader.Find("Shader Graphs/glTF-pbrMetallicRoughness");
                urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
                urpSimpleLitShader = Shader.Find("Universal Render Pipeline/Simple Lit");
                Material resGltfMat = Resources.Load<Material>("glTF-Materials/Shader_Graphs_glTF-pbrMetallicRoughness");
                if (gltfShader == null && resGltfMat != null)
                {
                    gltfShader = resGltfMat.shader;
                }
                shadersResolved = true;
            }

            Material[] mats = r.materials;
            bool modified = false;

            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null) continue;

                bool isBroken = m.shader == null ||
                                m.shader.name == "Hidden/InternalErrorShader" ||
                                string.IsNullOrEmpty(m.shader.name) ||
                                !m.shader.isSupported;

                if (isBroken)
                {
                    Debug.LogWarning($"[RemoteModelLoader] Broken shader detected on '{m.name}' ({characterName}). Attempting auto-repair...");

                    Texture baseMap = null;
                    if (m.HasProperty("baseColorTexture")) baseMap = m.GetTexture("baseColorTexture");
                    if (baseMap == null && m.HasProperty("_BaseMap")) baseMap = m.GetTexture("_BaseMap");
                    if (baseMap == null && m.HasProperty("_MainTex")) baseMap = m.GetTexture("_MainTex");

                    Color baseColor = Color.white;
                    if (m.HasProperty("baseColorFactor")) baseColor = m.GetColor("baseColorFactor");
                    else if (m.HasProperty("_BaseColor")) baseColor = m.GetColor("_BaseColor");
                    else if (m.HasProperty("_Color")) baseColor = m.GetColor("_Color");

                    Shader targetShader = null;
                    if (gltfShader != null && gltfShader.isSupported)
                    {
                        targetShader = gltfShader;
                    }
                    else if (urpLitShader != null && urpLitShader.isSupported)
                    {
                        targetShader = urpLitShader;
                    }
                    else if (urpSimpleLitShader != null && urpSimpleLitShader.isSupported)
                    {
                        targetShader = urpSimpleLitShader;
                    }

                    if (targetShader != null)
                    {
                        m.shader = targetShader;
                        if (targetShader.name.Contains("glTF"))
                        {
                            if (baseMap != null && m.HasProperty("baseColorTexture")) m.SetTexture("baseColorTexture", baseMap);
                            if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", baseColor);
                        }
                        else
                        {
                            if (baseMap != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", baseMap);
                            if (baseMap != null && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", baseMap);
                            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
                            if (m.HasProperty("_Color")) m.SetColor("_Color", baseColor);
                        }
                        modified = true;
                        Debug.Log($"[RemoteModelLoader] Repaired material '{m.name}' with '{targetShader.name}'.");
                    }
                }
            }

            if (modified)
            {
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && !ownedRuntimeMaterials.Contains(mats[i]))
                    {
                        ownedRuntimeMaterials.Add(mats[i]);
                    }
                }
                r.materials = mats;
            }
        }
    }

    private void OptimizeLoadedModelRenderers(Renderer[] renderers)
    {
        if (renderers == null || renderers.Length == 0) return;

        int maxTexDim = 1024;
#if !UNITY_ANDROID && !UNITY_IOS
        if (!Application.isMobilePlatform) maxTexDim = 2048;
#endif

        var processedMaterials = new HashSet<Material>();
        var downscaledTextures = new Dictionary<Texture2D, Texture2D>();

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Simple;

            if (isUsingFallbackPrefab) continue;

            Material[] mats = r.sharedMaterials;
            for (int mIdx = 0; mIdx < mats.Length; mIdx++)
            {
                Material mat = mats[mIdx];
                if (mat == null || !processedMaterials.Add(mat)) continue;

                int[] propIds = mat.GetTexturePropertyNameIDs();
                for (int p = 0; p < propIds.Length; p++)
                {
                    Texture2D src = mat.GetTexture(propIds[p]) as Texture2D;
                    if (src == null) continue;

                    if (downscaledTextures.TryGetValue(src, out Texture2D cachedResized))
                    {
                        mat.SetTexture(propIds[p], cachedResized);
                        continue;
                    }

                    if (src.width > maxTexDim || src.height > maxTexDim)
                    {
                        Texture2D resized = DownscaleTextureWithMipmaps(src, maxTexDim);
                        if (resized != null)
                        {
                            downscaledTextures[src] = resized;
                            if (!ownedRuntimeTextures.Contains(resized))
                            {
                                ownedRuntimeTextures.Add(resized);
                            }
                            mat.SetTexture(propIds[p], resized);
                        }
                    }
                }
            }
        }

        if (!isUsingFallbackPrefab)
        {
            foreach (var kvp in downscaledTextures)
            {
                if (kvp.Key != null && kvp.Key != kvp.Value)
                {
                    Destroy(kvp.Key);
                }
            }
        }
    }

    private static Texture2D DownscaleTextureWithMipmaps(Texture2D source, int maxDimension)
    {
        if (source == null) return null;

        float scale = Mathf.Min((float)maxDimension / source.width, (float)maxDimension / source.height);
        int targetW = Mathf.Max(4, Mathf.RoundToInt(source.width * scale));
        int targetH = Mathf.Max(4, Mathf.RoundToInt(source.height * scale));

        RenderTextureReadWrite rw = source.isDataSRGB ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear;
        RenderTexture rt = RenderTexture.GetTemporary(targetW, targetH, 0, RenderTextureFormat.ARGB32, rw);
        RenderTexture prev = RenderTexture.active;

        Texture2D result = null;
        try
        {
            rt.filterMode = FilterMode.Bilinear;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;

            result = new Texture2D(targetW, targetH, TextureFormat.RGBA32, true, !source.isDataSRGB);
            result.name = source.name;
            result.filterMode = FilterMode.Bilinear;
            result.anisoLevel = 1;
            result.wrapMode = source.wrapMode;
            result.ReadPixels(new Rect(0, 0, targetW, targetH), 0, 0);
            result.Apply(true, true);
        }
        finally
        {
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
        }

        return result;
    }

    private void ShowLoadingIndicator(bool show)
    {
        RemoteWayangConfig config = RemoteWayangConfig.Instance;
        if (config == null || config.loadingIndicatorPrefab == null) return;

        if (show && activeLoadingIndicator == null)
        {
            activeLoadingIndicator = Instantiate(config.loadingIndicatorPrefab, mountPoint);
            activeLoadingIndicator.transform.localPosition = localPositionOffset;
        }
        else if (!show && activeLoadingIndicator != null)
        {
            Destroy(activeLoadingIndicator);
            activeLoadingIndicator = null;
        }
    }
}
