using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Full-screen 3D Gallery modal for previewing every Wayang card (front/back 3D card + 3D GLB puppet),
/// complete with 360-degree drag orbit, pinch/scroll zoom, localized descriptions (ID / EN / Aksara Jawa),
/// and character voice playback.
/// </summary>
public class WayangCardGallery : MonoBehaviour
{
    private static WayangCardGallery instance;
    public static WayangCardGallery Instance
    {
        get
        {
            if (instance == null) EnsureCreated();
            return instance;
        }
    }

    public static bool IsOpen => instance != null && instance.isOpen;

    private static readonly string[] CanonicalOrder =
    {
        "Arjuna", "Bima", "Gatotkaca", "Puntadewa", "Rahwana", "Semar"
    };

    private static readonly Color Ivory = new Color(0.96f, 0.93f, 0.88f, 1f);
    private static readonly Color Gold = new Color(1.0f, 0.72f, 0.20f, 1f);
    private static readonly Color SoftGold = new Color(1.0f, 0.91f, 0.64f, 1f);
    private static readonly Color DarkTeak = new Color(0.11f, 0.07f, 0.05f, 0.96f);
    private static readonly Color PanelTint = new Color(0.16f, 0.11f, 0.08f, 0.94f);
    private static readonly Color PillActiveColor = new Color(0.76f, 0.38f, 0.12f, 0.98f);
    private static readonly Color PillIdleColor = new Color(0.18f, 0.12f, 0.08f, 0.92f);

    private class CardEntry
    {
        public string key;
        public string characterName;
        public string modelFileName;
        public RemoteModelLoader loader;
        public LanguageSwitcher switcher;
        public Material frontMaterial;
        public Material backMaterial;
        public Vector3 cardScale = new Vector3(1.5f, 0.03f, 2.2f);
        public AudioClip audioClip;
        public GameObject cachedModelInstance;
        public GltfImport ownedGltfImport;
    }

    private readonly List<CardEntry> cards = new List<CardEntry>();
    private readonly List<Button> selectorButtons = new List<Button>();
    private readonly List<Image> selectorBgs = new List<Image>();
    private readonly List<TMP_Text> selectorLabels = new List<TMP_Text>();

    private bool isOpen;
    private int currentIndex;
    private bool cardOnlyMode;
    private int loadVersion;
    private bool isLoadingModel;

    // Isolated 3D stage
    private GameObject stageRoot;
    private Transform orbitPivot;
    private Transform cardAssemblyPivot;
    private Transform modelMount;
    private MeshRenderer cardFrontRenderer;
    private MeshRenderer cardBackRenderer;
    private MeshRenderer cardBodyRenderer;
    private Camera galleryCamera;
    private Light keyLight;
    private Light rimLight;
    private RenderTexture renderTexture;

    // Orbit & zoom state (camera pivots around the center of the card, starting 45 deg top-down)
    private float targetYaw = 0f;
    private float targetPitch = 45f;
    private float currentYaw = 0f;
    private float currentPitch = 45f;
    private float angularVelYaw;
    private float targetZoom = 1.0f;
    private float currentZoom = 1.0f;
    private float idleSpinDelayTimer;
    private bool isDraggingViewport;
    private float currentCardTiltX;

    // UI Elements
    private Canvas canvas;
    private GameObject rootPanel;
    private TMP_Text headerTitleText;
    private TMP_Text counterText;
    private TMP_Text langBtnText;
    private RawImage viewportImage;
    private RectTransform viewportRect;
    private GameObject loadingBadgeGo;
    private TMP_Text loadingBadgeText;
    private GameObject errorBadgeGo;
    private TMP_Text errorBadgeText;
    private TMP_Text retryBtnText;
    private TMP_Text modeToggleText;
    private Image soundBtnBg;
    private TMP_Text soundBtnText;
    private GameObject soundBtnGo;
    private AudioSource galleryAudioSource;
    private TMP_Text resetBtnText;
    private TMP_Text dragHintText;
    private bool hasInteractedInViewport;
    private float dragHintAlpha = 1f;
    private TMP_Text charTitleText;
    private TMP_Text charDescText;
    private ScrollRect descScrollRect;
    private ScrollRect selectorScrollRect;
    private TMP_FontAsset defaultFontAsset;

    private static Texture2D galleryIconTex;
    private Sprite roundedPanelSprite;
    private Sprite roundedPillSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreateOnSceneLoad()
    {
        EnsureCreated();
    }

    public static void EnsureCreated()
    {
        if (instance != null) return;
        WayangCardGallery existing = FindAnyObjectByType<WayangCardGallery>();
        if (existing != null)
        {
            instance = existing;
            return;
        }
        GameObject go = new GameObject("WayangCardGallery");
        instance = go.AddComponent<WayangCardGallery>();
        DontDestroyOnLoad(go);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        LanguageSwitcher.OnGlobalLanguageChanged += HandleGlobalLanguageChanged;
    }

    private void OnDisable()
    {
        LanguageSwitcher.OnGlobalLanguageChanged -= HandleGlobalLanguageChanged;
    }

    private void OnDestroy()
    {
        foreach (CardEntry entry in cards)
        {
            if (entry.ownedGltfImport != null)
            {
                entry.ownedGltfImport.Dispose();
                entry.ownedGltfImport = null;
            }
        }
        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }
    }

    public void Open(string preferredCharacterName = null)
    {
        ARGuidanceHUD_UGUI.EnsureEventSystem();
        DiscoverCards();
        EnsureStageBuilt();
        EnsureCanvasBuilt();

        if (cards.Count == 0)
        {
            Debug.LogWarning("[WayangCardGallery] No Wayang cards found in scene.");
            return;
        }

        int targetIdx = 0;
        if (!string.IsNullOrEmpty(preferredCharacterName))
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (string.Equals(cards[i].characterName, preferredCharacterName, StringComparison.OrdinalIgnoreCase))
                {
                    targetIdx = i;
                    break;
                }
            }
        }

        isOpen = true;
        hasInteractedInViewport = false;
        dragHintAlpha = 1f;
        ResetCameraView(true);
        stageRoot.SetActive(true);
        galleryCamera.enabled = true;
        rootPanel.SetActive(true);

        RebuildSelectorStrip();
        SelectCard(targetIdx, playAudio: false);
    }

    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        loadVersion++;
        isDraggingViewport = false;
        if (galleryAudioSource != null && galleryAudioSource.isPlaying) galleryAudioSource.Stop();
        if (rootPanel != null) rootPanel.SetActive(false);
        if (galleryCamera != null) galleryCamera.enabled = false;
        if (stageRoot != null) stageRoot.SetActive(false);
    }

    public void Toggle(string preferredCharacterName = null)
    {
        if (isOpen) Close();
        else Open(preferredCharacterName);
    }

    /// <summary>
    /// Procedural antique-gold stacked cards icon for the HUD launch button.
    /// </summary>
    public static Texture2D GetGalleryIconTexture()
    {
        if (galleryIconTex != null) return galleryIconTex;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pix = new Color[size * size];

        Color gold = new Color(0.98f, 0.78f, 0.28f, 1f);
        Color backGold = new Color(0.75f, 0.54f, 0.16f, 0.92f);
        Color darkInner = new Color(0.18f, 0.11f, 0.07f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Color c = Color.clear;

                // Back-right tilted card silhouette (offset top-right)
                bool backOuter = x >= 24 && x <= 50 && y >= 18 && y <= 52;
                bool backBorder = backOuter && (x <= 26 || x >= 48 || y <= 20 || y >= 50);
                if (backOuter) c = backBorder ? backGold : darkInner;

                // Front card silhouette
                bool frontOuter = x >= 14 && x <= 42 && y >= 11 && y <= 46;
                if (frontOuter)
                {
                    bool frontBorder = x <= 17 || x >= 39 || y <= 14 || y >= 43;
                    if (frontBorder)
                    {
                        c = gold;
                    }
                    else
                    {
                        // Small diamond motif in center of front card
                        float dx = Mathf.Abs(x - 28f);
                        float dy = Mathf.Abs(y - 28.5f);
                        c = (dx + dy * 0.72f <= 6.2f) ? gold : darkInner;
                    }
                }

                pix[y * size + x] = c;
            }
        }

        tex.SetPixels(pix);
        tex.Apply();
        galleryIconTex = tex;
        return galleryIconTex;
    }

    private void DiscoverCards()
    {
        cards.Clear();
        RemoteModelLoader[] loaders = FindObjectsByType<RemoteModelLoader>(FindObjectsInactive.Include);
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (RemoteModelLoader loader in loaders)
        {
            if (loader == null || string.IsNullOrEmpty(loader.characterName)) continue;
            string key = loader.characterName.Trim();
            if (string.Equals(key, "Wawa", StringComparison.OrdinalIgnoreCase)) continue;
            if (!seenKeys.Add(key)) continue;

            Transform cardRoot = loader.transform.parent != null ? loader.transform.parent : loader.transform;
            var entry = new CardEntry
            {
                key = key,
                characterName = loader.characterName.Trim(),
                modelFileName = loader.modelFileName,
                loader = loader,
                switcher = cardRoot.GetComponentInChildren<LanguageSwitcher>(true),
                audioClip = loader.customLoadSound
            };

            if (entry.audioClip == null)
            {
                AudioSource src = cardRoot.GetComponentInChildren<AudioSource>(true);
                if (src != null) entry.audioClip = src.clip;
            }

            ExtractCardVisuals(cardRoot, entry);
            cards.Add(entry);
        }

        cards.Sort((a, b) =>
        {
            int ia = IndexInCanonicalOrder(a.characterName);
            int ib = IndexInCanonicalOrder(b.characterName);
            if (ia != ib) return ia.CompareTo(ib);
            return string.Compare(a.characterName, b.characterName, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static int IndexInCanonicalOrder(string name)
    {
        for (int i = 0; i < CanonicalOrder.Length; i++)
        {
            if (string.Equals(CanonicalOrder[i], name, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return CanonicalOrder.Length;
    }

    private static void ExtractCardVisuals(Transform cardRoot, CardEntry entry)
    {
        Transform cardObj = FindChildRecursive(cardRoot, "3D Card");
        if (cardObj != null)
        {
            entry.cardScale = cardObj.localScale;
            Transform quadFront = cardObj.Find("Quad");
            Transform quadBack = cardObj.Find("Quad (1)");
            if (quadFront != null)
            {
                MeshRenderer mr = quadFront.GetComponent<MeshRenderer>();
                if (mr != null) entry.frontMaterial = mr.sharedMaterial;
            }
            if (quadBack != null)
            {
                MeshRenderer mr = quadBack.GetComponent<MeshRenderer>();
                if (mr != null) entry.backMaterial = mr.sharedMaterial;
            }
        }

        if (entry.frontMaterial == null)
        {
            MeshRenderer[] mrs = cardRoot.GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer mr in mrs)
            {
                if (mr.gameObject.name.Contains("Quad") && mr.sharedMaterial != null &&
                    !mr.sharedMaterial.name.Equals("Back", StringComparison.OrdinalIgnoreCase))
                {
                    entry.frontMaterial = mr.sharedMaterial;
                    break;
                }
            }
        }
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null) return null;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName) return child;
            Transform nested = FindChildRecursive(child, targetName);
            if (nested != null) return nested;
        }
        return null;
    }

    private void EnsureStageBuilt()
    {
        if (stageRoot != null) return;

        stageRoot = new GameObject("GalleryStageRoot");
        stageRoot.transform.SetParent(transform, false);
        stageRoot.transform.position = new Vector3(0f, -1200f, 0f);

        Vector3 pivotLocalPos = new Vector3(0f, 0.65f, 0f);
        Vector3 pivotWorldPos = stageRoot.transform.position + pivotLocalPos;

        // Camera positioned to pivot around the middle of the card, starting 45 deg top-down
        GameObject camGo = new GameObject("GalleryCamera");
        camGo.transform.SetParent(stageRoot.transform, false);
        camGo.transform.position = pivotWorldPos + Quaternion.Euler(45f, 0f, 0f) * new Vector3(0f, 0f, -6.0f);
        camGo.transform.LookAt(pivotWorldPos);

        galleryCamera = camGo.AddComponent<Camera>();
        galleryCamera.clearFlags = CameraClearFlags.SolidColor;
        galleryCamera.backgroundColor = new Color(0.075f, 0.052f, 0.042f, 1f);
        galleryCamera.fieldOfView = 35f;
        galleryCamera.nearClipPlane = 0.05f;
        galleryCamera.farClipPlane = 25f;
        galleryCamera.depth = -50f;
        galleryCamera.allowHDR = false;

        // Studio Key + Warm Gold Rim lights (strictly disabled when gallery closes)
        GameObject keyGo = new GameObject("GalleryKeyLight");
        keyGo.transform.SetParent(stageRoot.transform, false);
        keyGo.transform.localPosition = new Vector3(1.8f, 3.6f, -3.2f);
        keyLight = keyGo.AddComponent<Light>();
        keyLight.type = LightType.Point;
        keyLight.range = 18f;
        keyLight.intensity = 18f;
        keyLight.color = new Color(1.0f, 0.96f, 0.90f, 1f);
        keyLight.shadows = LightShadows.None;

        GameObject rimGo = new GameObject("GalleryRimLight");
        rimGo.transform.SetParent(stageRoot.transform, false);
        rimGo.transform.localPosition = new Vector3(-2.0f, 2.8f, 3.0f);
        rimLight = rimGo.AddComponent<Light>();
        rimLight.type = LightType.Point;
        rimLight.range = 16f;
        rimLight.intensity = 15f;
        rimLight.color = new Color(1.0f, 0.78f, 0.36f, 1f);
        rimLight.shadows = LightShadows.None;

        GameObject pivotGo = new GameObject("OrbitPivot");
        pivotGo.transform.SetParent(stageRoot.transform, false);
        pivotGo.transform.localPosition = pivotLocalPos;
        orbitPivot = pivotGo.transform;

        // Card assembly (mirrors AR card structure; middle of card stays centered on OrbitPivot)
        GameObject cardAsmGo = new GameObject("CardAssemblyPivot");
        cardAsmGo.transform.SetParent(orbitPivot, false);
        cardAsmGo.transform.localPosition = Vector3.zero;
        cardAssemblyPivot = cardAsmGo.transform;

        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "GalleryCardSlab";
        slab.transform.SetParent(cardAssemblyPivot, false);
        slab.transform.localScale = new Vector3(1.5f, 0.03f, 2.2f);
        Destroy(slab.GetComponent<Collider>());
        cardBodyRenderer = slab.GetComponent<MeshRenderer>();
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material slabMat = new Material(litShader);
        slabMat.color = new Color(0.14f, 0.09f, 0.06f, 1f);
        cardBodyRenderer.sharedMaterial = slabMat;

        GameObject frontQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        frontQuad.name = "GalleryCardFront";
        frontQuad.transform.SetParent(slab.transform, false);
        frontQuad.transform.localPosition = new Vector3(0f, 0.65f, 0f);
        frontQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Destroy(frontQuad.GetComponent<Collider>());
        cardFrontRenderer = frontQuad.GetComponent<MeshRenderer>();

        GameObject backQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        backQuad.name = "GalleryCardBack";
        backQuad.transform.SetParent(slab.transform, false);
        backQuad.transform.localPosition = new Vector3(0f, -0.65f, 0f);
        backQuad.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        Destroy(backQuad.GetComponent<Collider>());
        cardBackRenderer = backQuad.GetComponent<MeshRenderer>();

        // 3D Wayang model mount above card top
        GameObject mountGo = new GameObject("ModelMount");
        mountGo.transform.SetParent(cardAssemblyPivot, false);
        mountGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        modelMount = mountGo.transform;

        stageRoot.SetActive(false);
        galleryCamera.enabled = false;
    }

    private void EnsureRenderTextureMatchesViewport()
    {
        if (galleryCamera == null || viewportImage == null) return;

        int targetW = 720;
        int targetH = 720;
        if (viewportRect != null && viewportRect.rect.width > 20f && viewportRect.rect.height > 20f)
        {
            float aspect = viewportRect.rect.width / viewportRect.rect.height;
            targetH = 720;
            targetW = Mathf.Clamp(Mathf.RoundToInt(targetH * aspect), 360, 1280);
        }

        if (renderTexture == null || renderTexture.width != targetW || renderTexture.height != targetH)
        {
            if (renderTexture != null)
            {
                galleryCamera.targetTexture = null;
                renderTexture.Release();
                Destroy(renderTexture);
            }
            renderTexture = new RenderTexture(targetW, targetH, 24, RenderTextureFormat.ARGB32);
            renderTexture.antiAliasing = 2;
            renderTexture.Create();
            galleryCamera.targetTexture = renderTexture;
            viewportImage.texture = renderTexture;
        }
    }

    private void Update()
    {
        if (!isOpen) return;

        EnsureRenderTextureMatchesViewport();
        HandleMobilePinchZoom();

        // Smooth view mode transition (flat Model+Card vs upright Card Only, always pivoted at card center)
        float desiredCardTilt = cardOnlyMode ? -90f : 0f;
        currentCardTiltX = Mathf.Lerp(currentCardTiltX, desiredCardTilt, Time.unscaledDeltaTime * 10f);
        if (cardAssemblyPivot != null)
        {
            cardAssemblyPivot.localRotation = Quaternion.Euler(currentCardTiltX, 0f, 0f);
            cardAssemblyPivot.localPosition = Vector3.zero;
        }

        // Inertia & gentle idle turntable after brief pause
        if (!isDraggingViewport)
        {
            if (Mathf.Abs(angularVelYaw) > 0.25f)
            {
                targetYaw += angularVelYaw * Time.unscaledDeltaTime;
                angularVelYaw = Mathf.Lerp(angularVelYaw, 0f, Time.unscaledDeltaTime * 5.5f);
            }
            else
            {
                angularVelYaw = 0f;
                idleSpinDelayTimer += Time.unscaledDeltaTime;
                if (idleSpinDelayTimer > 1.4f && !cardOnlyMode)
                {
                    targetYaw += 11f * Time.unscaledDeltaTime;
                }
            }
        }

        currentYaw = Mathf.Lerp(currentYaw, targetYaw, Time.unscaledDeltaTime * 14f);
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, Time.unscaledDeltaTime * 14f);
        currentZoom = Mathf.Lerp(currentZoom, targetZoom, Time.unscaledDeltaTime * 12f);

        if (orbitPivot != null)
        {
            orbitPivot.localRotation = Quaternion.identity;
        }

        if (galleryCamera != null)
        {
            Vector3 pivotPos = orbitPivot != null
                ? orbitPivot.position
                : stageRoot.transform.position + new Vector3(0f, 0.65f, 0f);
            float baseDist = cardOnlyMode ? 4.1f : 6.0f;
            float dist = baseDist / Mathf.Clamp(currentZoom, 0.55f, 2.2f);
            Vector3 camOffset = Quaternion.Euler(currentPitch, currentYaw, 0f) * new Vector3(0f, 0f, -dist);
            galleryCamera.transform.position = pivotPos + camOffset;
            galleryCamera.transform.LookAt(pivotPos);
        }

        // Fade drag hint after first viewport interaction
        if (dragHintText != null)
        {
            float targetHintA = hasInteractedInViewport ? 0f : 0.84f;
            dragHintAlpha = Mathf.MoveTowards(dragHintAlpha, targetHintA, Time.unscaledDeltaTime * 2.2f);
            Color c = dragHintText.color;
            c.a = dragHintAlpha;
            dragHintText.color = c;
        }

        // Reflect active voice playback on Sound button
        if (soundBtnBg != null && soundBtnText != null)
        {
            bool playing = galleryAudioSource != null && galleryAudioSource.isPlaying;
            soundBtnBg.color = playing ? PillActiveColor : PillIdleColor;
            int lang = LanguageSwitcher.GlobalLanguageIndex;
            if (playing)
                soundBtnText.text = lang == 1 ? "Stop" : (lang == 2 ? "Mandheg" : "Henti");
            else
                soundBtnText.text = lang == 1 ? "Sound" : (lang == 2 ? "Swara" : "Suara");
        }

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
        }
#endif
    }

    private float prevPinchDist;
    private void HandleMobilePinchZoom()
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null && Touchscreen.current.touches.Count >= 2)
        {
            var t0 = Touchscreen.current.touches[0];
            var t1 = Touchscreen.current.touches[1];
            if (t0.isInProgress && t1.isInProgress)
            {
                float dist = Vector2.Distance(t0.position.ReadValue(), t1.position.ReadValue());
                if (prevPinchDist > 0.01f)
                {
                    float delta = dist - prevPinchDist;
                    AdjustZoom(delta * 0.0032f);
                }
                prevPinchDist = dist;
                return;
            }
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.touchCount == 2)
        {
            float dist = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
            if (prevPinchDist > 0.01f)
            {
                float delta = dist - prevPinchDist;
                AdjustZoom(delta * 0.0032f);
            }
            prevPinchDist = dist;
            return;
        }
#endif
        prevPinchDist = 0f;
    }

    internal void OnViewportPointerDown()
    {
        isDraggingViewport = true;
        angularVelYaw = 0f;
        idleSpinDelayTimer = 0f;
    }

    internal void OnViewportDrag(Vector2 delta)
    {
        hasInteractedInViewport = true;
        float yawDelta = delta.x * 0.42f;
        float pitchDelta = -delta.y * 0.30f;
        targetYaw += yawDelta;
        targetPitch = Mathf.Clamp(targetPitch + pitchDelta, -35f, 82f);
        if (Time.unscaledDeltaTime > 0f)
        {
            angularVelYaw = Mathf.Clamp(yawDelta / Mathf.Max(Time.unscaledDeltaTime, 0.008f), -260f, 260f);
        }
        idleSpinDelayTimer = 0f;
    }

    internal void OnViewportPointerUp()
    {
        isDraggingViewport = false;
    }

    internal void AdjustZoom(float delta)
    {
        hasInteractedInViewport = true;
        targetZoom = Mathf.Clamp(targetZoom + delta, 0.65f, 2.0f);
        idleSpinDelayTimer = 0f;
    }

    public void ResetCameraView()
    {
        ResetCameraView(false);
    }

    private void ResetCameraView(bool snapImmediate)
    {
        targetYaw = 0f;
        targetPitch = cardOnlyMode ? 0f : 45f;
        targetZoom = 1.0f;
        angularVelYaw = 0f;
        idleSpinDelayTimer = 0f;
        if (snapImmediate)
        {
            currentYaw = targetYaw;
            currentPitch = targetPitch;
            currentZoom = targetZoom;
        }
    }

    private void SelectCard(int index, bool playAudio)
    {
        if (cards.Count == 0) return;
        currentIndex = ((index % cards.Count) + cards.Count) % cards.Count;
        CardEntry entry = cards[currentIndex];

        if (playAudio && ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayButtonClick();
        }

        // Update 3D card slab proportions & materials
        if (cardBodyRenderer != null)
        {
            cardBodyRenderer.transform.localScale = entry.cardScale;
        }
        if (cardFrontRenderer != null && entry.frontMaterial != null)
        {
            cardFrontRenderer.sharedMaterial = entry.frontMaterial;
        }
        if (cardBackRenderer != null && entry.backMaterial != null)
        {
            cardBackRenderer.sharedMaterial = entry.backMaterial;
        }

        // Hide all cached models cleanly except target if ready
        foreach (CardEntry other in cards)
        {
            if (other.cachedModelInstance != null)
            {
                other.cachedModelInstance.SetActive(other == entry && !cardOnlyMode);
            }
        }

        ResetCameraView();
        RefreshLocalizedText();
        RefreshSelectorHighlights();

        SetLoadingBadge(false);
        SetErrorBadge(false);
        if (galleryAudioSource != null && galleryAudioSource.isPlaying) galleryAudioSource.Stop();

        int version = ++loadVersion;
        _ = LoadOrShowEntryModelAsync(entry, version);
    }

    private async Task LoadOrShowEntryModelAsync(CardEntry entry, int version)
    {
        if (entry.cachedModelInstance != null)
        {
            SetLoadingBadge(false);
            SetErrorBadge(false);
            entry.cachedModelInstance.SetActive(!cardOnlyMode && cards[currentIndex] == entry);
            return;
        }

        SetErrorBadge(false);
        SetLoadingBadge(true);

        GameObject loadedRoot = null;

        // Fast path 1: Clone from live scene loader if already downloaded/instantiated
        if (entry.loader != null && entry.loader.LoadedModel != null)
        {
            loadedRoot = Instantiate(entry.loader.LoadedModel, modelMount, false);
            loadedRoot.name = $"Gallery_{entry.characterName}_3D";
        }
        else
        {
            // Path 2: Load via local cache or download binary cleanly without interfering with AR target visibility
            RemoteWayangConfig config = RemoteWayangConfig.Instance;
            string cacheDirPath = Path.Combine(Application.persistentDataPath, "ModelCache");
            string safeFileName = $"{entry.characterName}_{entry.modelFileName}".Replace(" ", "_");
            string cachedFilePath = Path.Combine(cacheDirPath, safeFileName);
            bool allowLocalCache = config == null || config.enableLocalDiskCache;
#if UNITY_WEBGL && !UNITY_EDITOR
            allowLocalCache = false;
#endif
            var gltf = new GltfImport();
            bool gltfOk = false;

            if (allowLocalCache && File.Exists(cachedFilePath))
            {
                gltfOk = await gltf.Load("file://" + cachedFilePath);
            }
            else if (config != null && !string.IsNullOrEmpty(entry.modelFileName))
            {
                string fullUrl = config.GetFullModelUrl(entry.characterName, entry.modelFileName);
                if (!string.IsNullOrEmpty(fullUrl))
                {
                    using (UnityWebRequest req = UnityWebRequest.Get(fullUrl))
                    {
                        var op = req.SendWebRequest();
                        while (!op.isDone)
                        {
                            await Task.Yield();
                        }
                        if (req.result == UnityWebRequest.Result.Success && req.downloadHandler.data != null)
                        {
                            gltfOk = await gltf.LoadGltfBinary(req.downloadHandler.data, new Uri(fullUrl));
                        }
                    }
                }
            }

            if (gltfOk)
            {
                loadedRoot = new GameObject($"Gallery_{entry.characterName}_3D");
                loadedRoot.transform.SetParent(modelMount, false);
                var instantiator = new GameObjectInstantiator(gltf, loadedRoot.transform);
                await gltf.InstantiateMainSceneAsync(instantiator);
                entry.ownedGltfImport = gltf;
            }
            else
            {
                gltf.Dispose();
                // Fallback: ask RemoteModelLoader directly and clone result if available
                if (entry.loader != null)
                {
                    GameObject sceneModel = await entry.loader.EnsureModelLoadedAsync();
                    if (sceneModel != null)
                    {
                        loadedRoot = Instantiate(sceneModel, modelMount, false);
                        loadedRoot.name = $"Gallery_{entry.characterName}_3D";
                    }
                }
            }
        }

        if (loadedRoot != null)
        {
            PrepareGalleryModelInstance(loadedRoot, entry.characterName);
            entry.cachedModelInstance = loadedRoot;
            loadedRoot.SetActive(isOpen && version == loadVersion && !cardOnlyMode);
        }

        if (version == loadVersion)
        {
            SetLoadingBadge(false);
            SetErrorBadge(loadedRoot == null);
        }
    }

    private static void PrepareGalleryModelInstance(GameObject root, string characterName)
    {
        if (root == null) return;
        root.SetActive(true);

        // Remove AR-specific interaction scripts & colliders so they never fight gallery drag/zoom
        foreach (SmoothCardReveal reveal in root.GetComponentsInChildren<SmoothCardReveal>(true))
            Destroy(reveal);
        foreach (RotateOnDrag rot in root.GetComponentsInChildren<RotateOnDrag>(true))
            Destroy(rot);
        foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
            Destroy(col);
        foreach (Canvas c in root.GetComponentsInChildren<Canvas>(true))
            Destroy(c.gameObject);

        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = true;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // Normalize transform & place hero bottom cleanly at y = 0 on top of card
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        Bounds combined;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            float maxExtent = Mathf.Max(combined.size.y, Mathf.Max(combined.size.x, combined.size.z));
            if (maxExtent > 0.001f)
            {
                float targetHeight = 1.75f;
                float scaleFactor = targetHeight / Mathf.Max(combined.size.y, maxExtent * 0.72f);
                root.transform.localScale = Vector3.one * scaleFactor;

                // Recompute bounds after scaling so feet rest flush on the card surface
                combined = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    combined.Encapsulate(renderers[i].bounds);

                Vector3 worldDelta = new Vector3(
                    root.transform.position.x - combined.center.x,
                    root.transform.position.y - combined.min.y,
                    root.transform.position.z - combined.center.z);
                root.transform.position += worldDelta;
            }
        }

        // Reset or attach puppet animator for gentle breathing/idle motion
        WayangPuppetAnimator anim = root.GetComponent<WayangPuppetAnimator>();
        if (anim == null) anim = root.AddComponent<WayangPuppetAnimator>();
        anim.Initialize(characterName);
        anim.SetInteraction(WayangPuppetAnimator.InteractionState.NormalInertia, null);
    }

    private void ToggleViewMode()
    {
        if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
        cardOnlyMode = !cardOnlyMode;
        if (currentIndex >= 0 && currentIndex < cards.Count)
        {
            CardEntry entry = cards[currentIndex];
            if (entry.cachedModelInstance != null)
            {
                entry.cachedModelInstance.SetActive(!cardOnlyMode);
            }
            else if (!cardOnlyMode)
            {
                int version = ++loadVersion;
                _ = LoadOrShowEntryModelAsync(entry, version);
            }
        }
        SetErrorBadge(!cardOnlyMode && currentIndex >= 0 && currentIndex < cards.Count && cards[currentIndex].cachedModelInstance == null && !isLoadingModel);
        ResetCameraView();
        RefreshLocalizedText();
    }

    private void PlayCurrentCharacterSound()
    {
        if (currentIndex < 0 || currentIndex >= cards.Count) return;
        CardEntry entry = cards[currentIndex];

        if (entry.audioClip != null)
        {
            if (galleryAudioSource == null)
            {
                galleryAudioSource = gameObject.AddComponent<AudioSource>();
                galleryAudioSource.playOnAwake = false;
                galleryAudioSource.spatialBlend = 0f;
            }
            if (galleryAudioSource.isPlaying)
            {
                galleryAudioSource.Stop();
                return;
            }
            galleryAudioSource.clip = entry.audioClip;
            galleryAudioSource.volume = ARAudioManager.Instance != null ? ARAudioManager.Instance.characterLoadVolume : 1f;
            galleryAudioSource.Play();
            return;
        }

        if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayCharacterLoadSound(entry.characterName);
    }

    private void HandleGlobalLanguageChanged(int newLangIndex)
    {
        if (isOpen) RefreshLocalizedText();
    }

    private void RefreshLocalizedText()
    {
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        if (headerTitleText != null)
        {
            headerTitleText.text = lang == 1 ? "3D Card Gallery" : (lang == 2 ? "Galeri Kertu 3D" : "Galeri Kartu 3D");
        }
        if (counterText != null && cards.Count > 0)
        {
            counterText.text = $"{currentIndex + 1} / {cards.Count}";
        }
        if (langBtnText != null)
        {
            langBtnText.text = lang == 1 ? "EN" : (lang == 2 ? "JV" : "ID");
        }
        if (modeToggleText != null)
        {
            if (cardOnlyMode)
                modeToggleText.text = lang == 1 ? "Show 3D + Card" : (lang == 2 ? "Tampil 3D + Kertu" : "Tampil 3D + Kartu");
            else
                modeToggleText.text = lang == 1 ? "Card Only" : (lang == 2 ? "Kertu Wae" : "Kartu Saja");
        }
        if (soundBtnText != null)
        {
            soundBtnText.text = lang == 1 ? "Sound" : (lang == 2 ? "Swara" : "Suara");
        }
        if (resetBtnText != null)
        {
            resetBtnText.text = lang == 1 ? "Reset" : "Reset";
        }
        if (loadingBadgeText != null)
        {
            loadingBadgeText.text = lang == 1 ? "Loading 3D Model..." : (lang == 2 ? "Ngunggah Model 3D..." : "Memuat Model 3D...");
        }
        if (errorBadgeText != null)
        {
            errorBadgeText.text = lang == 1 ? "Unable to load 3D model" : (lang == 2 ? "Modhèl 3D ora bisa dimuat" : "Model 3D gagal dimuat");
        }
        if (retryBtnText != null)
        {
            retryBtnText.text = lang == 1 ? "Retry" : (lang == 2 ? "Coba Maneh" : "Coba Lagi");
        }
        if (dragHintText != null)
        {
            dragHintText.text = lang == 1
                ? "Drag to spin 360° • Scroll/Pinch to zoom"
                : (lang == 2 ? "Geser kanggo muter 360° • Cubit kanggo zoom" : "Geser untuk putar 360° • Cubit/Gulir untuk zoom");
        }

        if (currentIndex < 0 || currentIndex >= cards.Count) return;
        CardEntry entry = cards[currentIndex];

        if (soundBtnGo != null)
        {
            soundBtnGo.SetActive(ARAudioManager.Instance != null);
        }

        ResolveLocalizedCardCopy(entry, lang, out string title, out string desc, out TMP_FontAsset targetFont);
        if (charTitleText != null)
        {
            if (targetFont != null) charTitleText.font = targetFont;
            else if (defaultFontAsset != null) charTitleText.font = defaultFontAsset;
            charTitleText.extraPadding = lang == 2;
            charTitleText.text = string.IsNullOrEmpty(title) ? entry.characterName : title;
        }
        if (charDescText != null)
        {
            if (targetFont != null) charDescText.font = targetFont;
            else if (defaultFontAsset != null) charDescText.font = defaultFontAsset;
            charDescText.extraPadding = lang == 2;
            charDescText.lineSpacing = lang == 2 ? 14f : 4f;
            charDescText.text = string.IsNullOrEmpty(desc)
                ? $"{entry.characterName} — Kartu Wayang 3D Interaktif."
                : desc;
        }
        if (descScrollRect != null)
        {
            descScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private static void ResolveLocalizedCardCopy(CardEntry entry, int lang, out string title, out string desc, out TMP_FontAsset font)
    {
        title = entry.characterName;
        desc = "";
        font = null;

        LanguageSwitcher sw = entry.switcher;
        if (sw == null) return;

        switch (lang)
        {
            case 1: // English -> language3*
                title = !string.IsNullOrEmpty(sw.language3Title) ? sw.language3Title : sw.language1Title;
                desc = !string.IsNullOrEmpty(sw.language3Text) ? sw.language3Text : sw.language1Text;
                font = sw.language3Font != null ? sw.language3Font : sw.language1Font;
                break;
            case 2: // Aksara Jawa -> language2*
                title = !string.IsNullOrEmpty(sw.language2Title) ? sw.language2Title : sw.language1Title;
                desc = !string.IsNullOrEmpty(sw.language2Text) ? sw.language2Text : sw.language1Text;
                font = sw.language2Font != null ? sw.language2Font : sw.language1Font;
                break;
            default: // Indonesian -> language1*
                title = sw.language1Title;
                desc = sw.language1Text;
                font = sw.language1Font;
                break;
        }
    }

    private void SetLoadingBadge(bool show)
    {
        isLoadingModel = show;
        if (loadingBadgeGo != null) loadingBadgeGo.SetActive(isOpen && show && !cardOnlyMode);
    }

    private void SetErrorBadge(bool show)
    {
        if (errorBadgeGo != null) errorBadgeGo.SetActive(isOpen && show && !cardOnlyMode);
    }

    private void RebuildSelectorStrip()
    {
        for (int i = 0; i < selectorButtons.Count; i++)
        {
            if (selectorButtons[i] != null) Destroy(selectorButtons[i].gameObject);
        }
        selectorButtons.Clear();
        selectorBgs.Clear();
        selectorLabels.Clear();

        if (selectorStripContent == null) return;

        for (int i = 0; i < cards.Count; i++)
        {
            int idx = i;
            GameObject pill = CreateRoundedPill($"CardChip_{cards[i].characterName}", selectorStripContent,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(168f, 64f), () => SelectCard(idx, playAudio: true), out Image bg);

            LayoutElement le = pill.AddComponent<LayoutElement>();
            le.minWidth = 152f;
            le.preferredWidth = Mathf.Clamp(cards[i].characterName.Length * 18f + 54f, 138f, 220f);
            le.minHeight = 62f;

            TMP_Text lbl = CreateTMP("Label", pill.transform, cards[i].characterName, 25f, FontStyles.Bold, Ivory);
            selectorButtons.Add(pill.GetComponent<Button>());
            selectorBgs.Add(bg);
            selectorLabels.Add(lbl);
        }
    }

    private void RefreshSelectorHighlights()
    {
        for (int i = 0; i < selectorBgs.Count; i++)
        {
            bool active = i == currentIndex;
            if (selectorBgs[i] != null) selectorBgs[i].color = active ? PillActiveColor : PillIdleColor;
            if (selectorLabels[i] != null) selectorLabels[i].color = active ? Color.white : Ivory;
        }

        if (selectorScrollRect != null && cards.Count > 1)
        {
            Canvas.ForceUpdateCanvases();
            selectorScrollRect.horizontalNormalizedPosition = Mathf.Clamp01((float)currentIndex / (cards.Count - 1));
        }
    }

    private Transform selectorStripContent;

    private void EnsureCanvasBuilt()
    {
        if (canvas != null) return;

        defaultFontAsset = TMP_Settings.defaultFontAsset;
        roundedPanelSprite = MakeRoundedSprite(64, 22, new Color(1f, 1f, 1f, 1f), Gold, 2);
        roundedPillSprite = MakeRoundedSprite(48, 22, new Color(1f, 1f, 1f, 1f), new Color(0.92f, 0.74f, 0.34f, 0.85f), 2);

        GameObject canvasGo = new GameObject("WayangGalleryCanvas");
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 260;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        rootPanel = CreateRect("GalleryRoot", canvasGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        GameObject scrimGo = CreateRect("GalleryScrim", rootPanel.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image scrim = scrimGo.AddComponent<Image>();
        scrim.color = new Color(0.03f, 0.02f, 0.018f, 0.88f);
        Button scrimBtn = scrimGo.AddComponent<Button>();
        scrimBtn.transition = Selectable.Transition.None;
        scrimBtn.onClick.AddListener(Close);

        // Main Modal Card (constrained to Screen.safeArea while scrim stays edge-to-edge)
        Transform safeArea = SafeAreaFitter.CreateSafeAreaContainer(rootPanel.transform);
        GameObject modal = CreateRoundedPill("GalleryModal", safeArea,
            new Vector2(0.045f, 0.045f), new Vector2(0.955f, 0.955f),
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, null, out Image modalBg);
        modalBg.sprite = roundedPanelSprite;
        modalBg.type = Image.Type.Sliced;
        modalBg.color = DarkTeak;
        modalBg.raycastTarget = true;

        // Top Header (96px tall)
        GameObject header = CreateRect("Header", modal.transform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -16f), new Vector2(-48f, 92f));

        headerTitleText = CreateTMP("HeaderTitle", header.transform, "Galeri Kartu 3D", 36f, FontStyles.Bold, Gold);
        headerTitleText.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform htRt = headerTitleText.GetComponent<RectTransform>();
        htRt.anchorMin = new Vector2(0f, 0f);
        htRt.anchorMax = new Vector2(0.50f, 1f);
        htRt.offsetMin = new Vector2(12f, 0f);
        htRt.offsetMax = Vector2.zero;

        counterText = CreateTMP("Counter", header.transform, "1 / 7", 26f, FontStyles.Bold, SoftGold);
        counterText.alignment = TextAlignmentOptions.MidlineRight;
        RectTransform ctRt = counterText.GetComponent<RectTransform>();
        ctRt.anchorMin = new Vector2(0.51f, 0f);
        ctRt.anchorMax = new Vector2(0.70f, 1f);
        ctRt.offsetMin = Vector2.zero;
        ctRt.offsetMax = new Vector2(-12f, 0f);

        GameObject langBtn = CreateRoundedPill("LangBtn", header.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-108f, 0f), new Vector2(108f, 84f), () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                LanguageSwitcher.SetGlobalLanguage((LanguageSwitcher.GlobalLanguageIndex + 1) % 3);
            }, out Image langBg);
        langBg.color = PillIdleColor;
        langBtnText = CreateTMP("LangTxt", langBtn.transform, "ID", 28f, FontStyles.Bold, SoftGold);

        GameObject closeBtn = CreateRoundedPill("CloseBtn", header.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            Vector2.zero, new Vector2(96f, 84f), () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                Close();
            }, out Image closeBg);
        closeBg.color = new Color(0.55f, 0.14f, 0.12f, 0.96f);
        CreateTMP("CloseTxt", closeBtn.transform, "\u00D7", 42f, FontStyles.Bold, Color.white);

        // 3D Viewport Area (Top 118px down to 42% from bottom)
        GameObject vpFrame = CreateRoundedPill("ViewportFrame", modal.transform,
            new Vector2(0f, 0.42f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, null, out Image vpFrameBg);
        vpFrameBg.sprite = roundedPanelSprite;
        vpFrameBg.type = Image.Type.Sliced;
        vpFrameBg.color = new Color(0.08f, 0.055f, 0.045f, 1f);
        RectTransform vpFrameRt = vpFrame.GetComponent<RectTransform>();
        vpFrameRt.offsetMin = new Vector2(26f, 10f);
        vpFrameRt.offsetMax = new Vector2(-26f, -118f);

        GameObject vpRawGo = CreateRect("Viewport3D", vpFrame.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        viewportRect = vpRawGo.GetComponent<RectTransform>();
        viewportRect.offsetMin = new Vector2(6f, 6f);
        viewportRect.offsetMax = new Vector2(-6f, -6f);
        viewportImage = vpRawGo.AddComponent<RawImage>();
        viewportImage.color = Color.white;
        GalleryViewportInput vpInput = vpRawGo.AddComponent<GalleryViewportInput>();
        vpInput.owner = this;

        // Viewport top-left Mode Toggle button
        GameObject modeGo = CreateRoundedPill("ModeToggle", vpFrame.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(16f, -16f), new Vector2(252f, 76f), ToggleViewMode, out Image modeBg);
        modeBg.color = new Color(0.14f, 0.09f, 0.07f, 0.88f);
        modeToggleText = CreateTMP("ModeTxt", modeGo.transform, "Kartu Saja", 24f, FontStyles.Bold, SoftGold);

        // Viewport top-right Sound + Reset buttons
        soundBtnGo = CreateRoundedPill("SoundBtn", vpFrame.transform,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-158f, -16f), new Vector2(148f, 76f), PlayCurrentCharacterSound, out soundBtnBg);
        soundBtnBg.color = PillIdleColor;
        soundBtnText = CreateTMP("SoundTxt", soundBtnGo.transform, "Suara", 24f, FontStyles.Bold, Color.white);

        GameObject resetGo = CreateRoundedPill("ResetBtn", vpFrame.transform,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-16f, -16f), new Vector2(128f, 76f), () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                ResetCameraView();
            }, out Image rstBg);
        rstBg.color = PillIdleColor;
        resetBtnText = CreateTMP("ResetTxt", resetGo.transform, "Reset", 24f, FontStyles.Bold, Ivory);

        // Loading indicator inside viewport
        loadingBadgeGo = CreateRoundedPill("LoadingBadge", vpFrame.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(360f, 76f), null, out Image loadBg);
        loadBg.color = new Color(0.09f, 0.06f, 0.04f, 0.92f);
        loadBg.raycastTarget = false;
        loadingBadgeText = CreateTMP("LoadTxt", loadingBadgeGo.transform, "Memuat Model 3D...", 26f, FontStyles.Bold, Gold);
        loadingBadgeGo.SetActive(false);

        // Offline / Failed load state with Retry button inside viewport
        errorBadgeGo = CreateRoundedPill("ErrorBadge", vpFrame.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(440f, 180f), null, out Image errBg);
        errBg.color = new Color(0.11f, 0.07f, 0.05f, 0.96f);
        errBg.raycastTarget = true;
        errorBadgeText = CreateTMP("ErrTxt", errorBadgeGo.transform, "Model 3D gagal dimuat", 26f, FontStyles.Bold, Ivory);
        RectTransform errTxtRt = errorBadgeText.GetComponent<RectTransform>();
        errTxtRt.anchorMin = new Vector2(0f, 0.48f);
        errTxtRt.anchorMax = new Vector2(1f, 0.94f);
        errTxtRt.offsetMin = new Vector2(20f, 0f);
        errTxtRt.offsetMax = new Vector2(-20f, 0f);

        GameObject retryGo = CreateRoundedPill("RetryBtn", errorBadgeGo.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 18f), new Vector2(220f, 72f), () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                SelectCard(currentIndex, playAudio: false);
            }, out Image retryBg);
        retryBg.color = PillActiveColor;
        retryBtnText = CreateTMP("RetryTxt", retryGo.transform, "Coba Lagi", 25f, FontStyles.Bold, Color.white);
        errorBadgeGo.SetActive(false);

        // Drag hint at bottom inside viewport
        dragHintText = CreateTMP("DragHint", vpFrame.transform, "Geser untuk putar 360° • Cubit/Gulir untuk zoom", 22f, FontStyles.Normal, new Color(0.95f, 0.89f, 0.72f, 0.84f));
        dragHintText.raycastTarget = false;
        RectTransform dhRt = dragHintText.GetComponent<RectTransform>();
        dhRt.anchorMin = new Vector2(0f, 0f);
        dhRt.anchorMax = new Vector2(1f, 0f);
        dhRt.pivot = new Vector2(0.5f, 0f);
        dhRt.anchoredPosition = new Vector2(0f, 12f);
        dhRt.sizeDelta = new Vector2(-24f, 40f);

        // Unified Character Bar: [<] [Horizontal Chip Strip] [>]
        GameObject charBar = CreateRect("CharacterBar", modal.transform,
            new Vector2(0f, 0.33f), new Vector2(1f, 0.41f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        RectTransform cbRt = charBar.GetComponent<RectTransform>();
        cbRt.offsetMin = new Vector2(26f, 0f);
        cbRt.offsetMax = new Vector2(-26f, 0f);

        GameObject prevBtn = CreateRoundedPill("PrevBtn", charBar.transform,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(88f, 76f), () => SelectCard(currentIndex - 1, playAudio: true), out Image prevBg);
        prevBg.color = PillIdleColor;
        CreateTMP("PrevTxt", prevBtn.transform, "<", 36f, FontStyles.Bold, Gold);

        GameObject nextBtn = CreateRoundedPill("NextBtn", charBar.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            Vector2.zero, new Vector2(88f, 76f), () => SelectCard(currentIndex + 1, playAudio: true), out Image nextBg);
        nextBg.color = PillIdleColor;
        CreateTMP("NextTxt", nextBtn.transform, ">", 36f, FontStyles.Bold, Gold);

        GameObject stripGo = CreateRect("SelectorStrip", charBar.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        RectTransform stripRt = stripGo.GetComponent<RectTransform>();
        stripRt.offsetMin = new Vector2(98f, 4f);
        stripRt.offsetMax = new Vector2(-98f, -4f);

        selectorScrollRect = stripGo.AddComponent<ScrollRect>();
        selectorScrollRect.horizontal = true;
        selectorScrollRect.vertical = false;
        selectorScrollRect.movementType = ScrollRect.MovementType.Elastic;

        GameObject stripViewport = CreateRect("StripViewport", stripGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        stripViewport.AddComponent<RectMask2D>();
        selectorScrollRect.viewport = stripViewport.GetComponent<RectTransform>();

        GameObject stripContent = CreateRect("StripContent", stripViewport.transform,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        HorizontalLayoutGroup hlg = stripContent.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.padding = new RectOffset(4, 4, 4, 4);
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        ContentSizeFitter csf = stripContent.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        selectorScrollRect.content = stripContent.GetComponent<RectTransform>();
        selectorStripContent = stripContent.transform;

        // Expanded Scrollable Localized Description Panel (Title pinned at top + slim scrollbar)
        GameObject descBox = CreateRoundedPill("DescriptionBox", modal.transform,
            new Vector2(0f, 0.02f), new Vector2(1f, 0.32f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, null, out Image descBg);
        descBg.color = PanelTint;
        RectTransform dbRt = descBox.GetComponent<RectTransform>();
        dbRt.offsetMin = new Vector2(26f, 22f);
        dbRt.offsetMax = new Vector2(-26f, -6f);

        charTitleText = CreateTMP("CharTitle", descBox.transform, "Arjuna", 34f, FontStyles.Bold, Gold);
        charTitleText.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform charTitleRt = charTitleText.GetComponent<RectTransform>();
        charTitleRt.anchorMin = new Vector2(0f, 1f);
        charTitleRt.anchorMax = new Vector2(1f, 1f);
        charTitleRt.pivot = new Vector2(0.5f, 1f);
        charTitleRt.anchoredPosition = new Vector2(0f, -12f);
        charTitleRt.sizeDelta = new Vector2(-44f, 48f);

        GameObject descScrollGo = CreateRect("DescScroll", descBox.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        RectTransform dsRt = descScrollGo.GetComponent<RectTransform>();
        dsRt.offsetMin = new Vector2(22f, 16f);
        dsRt.offsetMax = new Vector2(-18f, -64f);

        descScrollRect = descScrollGo.AddComponent<ScrollRect>();
        descScrollRect.horizontal = false;
        descScrollRect.vertical = true;
        descScrollRect.movementType = ScrollRect.MovementType.Clamped;

        GameObject descVp = CreateRect("DescViewport", descScrollGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        RectTransform dvRt = descVp.GetComponent<RectTransform>();
        dvRt.offsetMin = Vector2.zero;
        dvRt.offsetMax = new Vector2(-14f, 0f);
        descVp.AddComponent<RectMask2D>();
        descScrollRect.viewport = dvRt;

        GameObject descSbGo = CreateRect("DescScrollbar", descScrollGo.transform,
            new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(6f, 0f));
        Image descSbTrack = descSbGo.AddComponent<Image>();
        descSbTrack.color = new Color(0.14f, 0.08f, 0.05f, 0.80f);
        Scrollbar descSb = descSbGo.AddComponent<Scrollbar>();
        descSb.direction = Scrollbar.Direction.BottomToTop;
        GameObject descSlide = CreateRect("SlidingArea", descSbGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        GameObject descHandle = CreateRect("Handle", descSlide.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image descHandleImg = descHandle.AddComponent<Image>();
        descHandleImg.color = Gold;
        descSb.handleRect = descHandle.GetComponent<RectTransform>();
        descSb.targetGraphic = descHandleImg;
        descScrollRect.verticalScrollbar = descSb;
        descScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

        GameObject descContent = CreateRect("DescContent", descVp.transform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
        ContentSizeFitter descCsf = descContent.AddComponent<ContentSizeFitter>();
        descCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        VerticalLayoutGroup descVlg = descContent.AddComponent<VerticalLayoutGroup>();
        descVlg.childControlWidth = true;
        descVlg.childControlHeight = true;
        descVlg.childForceExpandHeight = false;
        descScrollRect.content = descContent.GetComponent<RectTransform>();

        charDescText = CreateTMP("DescText", descContent.transform, "", 28f, FontStyles.Normal, Ivory);
        charDescText.alignment = TextAlignmentOptions.TopLeft;
        charDescText.textWrappingMode = TextWrappingModes.Normal;

        rootPanel.SetActive(false);
    }

    private GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    private GameObject CreateRoundedPill(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, out Image img)
    {
        GameObject go = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
        img = go.AddComponent<Image>();
        img.sprite = roundedPillSprite;
        img.type = Image.Type.Sliced;
        img.raycastTarget = onClick != null;
        if (onClick != null)
        {
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
        }
        return go;
    }

    private TMP_Text CreateTMP(string name, Transform parent, string text, float size, FontStyles style, Color color)
    {
        GameObject go = CreateRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (defaultFontAsset != null) tmp.font = defaultFontAsset;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = Mathf.Min(16f, size * 0.6f);
        tmp.fontSizeMax = size;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Sprite MakeRoundedSprite(int size, int radius, Color fill, Color border, int borderThickness)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Color[] pix = new Color[size * size];
        float r = radius;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x < r ? (r - x) : (x > size - 1 - r ? x - (size - 1 - r) : 0f);
                float dy = y < r ? (r - y) : (y > size - 1 - r ? y - (size - 1 - r) : 0f);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float outerAlpha = Mathf.Clamp01(r - dist + 0.65f);
                if (outerAlpha <= 0f)
                {
                    pix[y * size + x] = Color.clear;
                    continue;
                }
                bool isBorder = dist > r - borderThickness &&
                                (x < borderThickness || x >= size - borderThickness ||
                                 y < borderThickness || y >= size - borderThickness ||
                                 (dx > 0f && dy > 0f));
                Color c = isBorder ? border : fill;
                c.a *= outerAlpha;
                pix[y * size + x] = c;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        Vector4 slice = new Vector4(radius, radius, radius, radius);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, slice);
    }

    /// <summary>
    /// Pointer handler attached to the 3D gallery RawImage viewport for smooth drag & wheel zoom.
    /// </summary>
    private class GalleryViewportInput : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IScrollHandler
    {
        public WayangCardGallery owner;
        private float lastTapTime;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (owner == null) return;
            float now = Time.unscaledTime;
            if (now - lastTapTime < 0.30f)
            {
                owner.ResetCameraView();
                lastTapTime = 0f;
            }
            else
            {
                lastTapTime = now;
            }
            owner.OnViewportPointerDown();
        }

        public void OnDrag(PointerEventData eventData)
        {
            owner?.OnViewportDrag(eventData.delta);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            owner?.OnViewportPointerUp();
        }

        public void OnScroll(PointerEventData eventData)
        {
            owner?.AdjustZoom(eventData.scrollDelta.y * 0.08f);
        }
    }
}
