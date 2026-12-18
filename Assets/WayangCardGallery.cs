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

    // Kelir Dalang Stage palette (3 cores + 1 deliberate gilded-brass accent)
    private static readonly Color OuterTeak = new Color(0.071f, 0.051f, 0.035f, 1f);          // #120D09
    private static readonly Color DrawerTeak = new Color(0.078f, 0.059f, 0.043f, 1f);         // #140F0B
    private static readonly Color BlencongGlow = new Color(0.169f, 0.122f, 0.086f, 1f);       // #2B1F16
    private static readonly Color ControlSurface = new Color(0.094f, 0.071f, 0.047f, 0.90f);  // #18120CE6
    private static readonly Color ControlSurfacePressed = new Color(0.169f, 0.122f, 0.086f, 0.98f);
    private static readonly Color Ivory = new Color(0.969f, 0.937f, 0.886f, 1f);              // #F7EFE2
    private static readonly Color BodyParchment = new Color(0.898f, 0.867f, 0.816f, 1f);      // #E5DDD0
    private static readonly Color MutedParchment = new Color(0.780f, 0.722f, 0.639f, 1f);     // #C7B8A3
    private static readonly Color Brass = new Color(0.898f, 0.663f, 0.231f, 1f);              // #E5A93B
    private static readonly Color BrassHairline = new Color(0.620f, 0.471f, 0.220f, 1f);      // #9E7838
    private static readonly Color QuietRule = new Color(0.196f, 0.153f, 0.106f, 1f);          // #32271B
    private static readonly Color CloseHoverTint = new Color(0.478f, 0.141f, 0.118f, 1f);     // #7A241E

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
        public bool isLoadingModel;
        public readonly List<(Renderer renderer, Material[] materials)> originalModelMaterials = new List<(Renderer, Material[])>();
    }

    private readonly List<CardEntry> cards = new List<CardEntry>();
    private readonly List<Button> selectorButtons = new List<Button>();
    private readonly List<Image> selectorUnderlines = new List<Image>();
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
    private MeshRenderer kelirBackdropRenderer;
    private Material kelirBackdropMaterial;
    private Material lockedSilhouetteMaterial;
    private Camera galleryCamera;
    private Light keyLight;
    private Light rimLight;
    private RenderTexture renderTexture;

    // Orbit & zoom state (camera pivots around the center of the card, starting straight ahead 45 deg top-down)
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
    private CanvasScaler canvasScaler;
    private GameObject rootPanel;
    private RectTransform stageAreaRt;
    private RectTransform drawerAreaRt;
    private Image drawerBgImg;
    private RectTransform drawerTopRuleRt;
    private RectTransform drawerLeftRuleRt;
    private GameObject emptyStateGo;
    private TMP_Text emptyStateText;
    private TMP_Text emptyCloseBtnText;
    private TMP_Text headerTitleText;
    private TMP_Text counterText;
    private TMP_Text langBtnText;
    private RawImage viewportImage;
    private RectTransform viewportRect;
    private GameObject loadingBadgeGo;
    private TMP_Text loadingBadgeText;
    private GameObject errorBadgeGo;
    private TMP_Text errorBadgeText;
    private TMP_Text errorSubText;
    private TMP_Text retryBtnText;
    private GameObject lockedBadgeGo;
    private TMP_Text lockedBadgeText;
    private TMP_Text lockedSubText;
    private const string UnlockPrefPrefix = "WayangGalleryUnlocked_";

    private static string NormalizeUnlockKey(string characterName)
    {
        return string.IsNullOrWhiteSpace(characterName) ? "" : characterName.Trim().ToLowerInvariant();
    }

    public static bool IsCharacterUnlocked(string characterName)
    {
        string key = NormalizeUnlockKey(characterName);
        if (string.IsNullOrEmpty(key)) return false;
        return PlayerPrefs.GetInt(UnlockPrefPrefix + key, 0) == 1;
    }

    public static void UnlockCharacter(string characterName)
    {
        string key = NormalizeUnlockKey(characterName);
        if (string.IsNullOrEmpty(key)) return;
        string prefKey = UnlockPrefPrefix + key;
        if (PlayerPrefs.GetInt(prefKey, 0) == 1) return;
        PlayerPrefs.SetInt(prefKey, 1);
        PlayerPrefs.Save();
        if (instance != null && instance.isOpen && instance.currentIndex >= 0 && instance.currentIndex < instance.cards.Count)
        {
            if (NormalizeUnlockKey(instance.cards[instance.currentIndex].characterName) == key)
            {
                instance.SelectCard(instance.currentIndex, playAudio: false);
            }
            else
            {
                instance.RefreshSelectorHighlights();
            }
        }
    }
    private Image modeToggleBg;
    private RawImage modeIconImg;
    private TMP_Text modeToggleText;
    private Button soundBtn;
    private Image soundBtnBg;
    private RawImage soundIconImg;
    private TMP_Text soundBtnText;
    private GameObject soundBtnGo;
    private AudioSource galleryAudioSource;
    private TMP_Text resetBtnText;
    private GameObject dragHintScrimGo;
    private CanvasGroup dragHintGroup;
    private TMP_Text dragHintText;
    private bool hasInteractedInViewport;
    private float dragHintAlpha = 1f;
    private RectTransform charTitleRt;
    private RectTransform descScrollRt;
    private RectTransform titlePillRt;
    private RectTransform topRightClusterRt;
    private RectTransform langBtnRt;
    private RectTransform closeBtnRt;
    private RectTransform modeBtnRt;
    private RectTransform modeIconRt;
    private RectTransform modeTextRt;
    private RectTransform soundBtnRt;
    private RectTransform soundIconRt;
    private RectTransform soundTextRt;
    private RectTransform resetBtnRt;
    private RectTransform resetIconRt;
    private RectTransform resetTextRt;
    private RectTransform dragHintRt;
    private RectTransform loadingBadgeRt;
    private RectTransform errorBadgeRt;
    private RectTransform lockedBadgeRt;
    private RectTransform charBarRt;
    private RectTransform prevTabBtnRt;
    private RectTransform nextTabBtnRt;
    private RectTransform stripRt;
    private RectTransform railRuleRt;
    private readonly List<LayoutElement> selectorLayoutElements = new List<LayoutElement>();
    private readonly List<RectTransform> selectorRects = new List<RectTransform>();
    private TMP_Text charTitleText;
    private TMP_Text charDescText;
    private ScrollRect descScrollRect;
    private ScrollRect selectorScrollRect;
    private TMP_FontAsset defaultFontAsset;

    private Material cardSlabMaterial;
    private static Texture2D galleryIconTex;
    private Sprite stagePillSprite;
    private Sprite stageOutlineSprite;
    private Sprite solidSquareSprite;
    private readonly List<Texture2D> ownedTextures = new List<Texture2D>();
    private readonly List<Sprite> ownedSprites = new List<Sprite>();
    private int lastLayoutWidth = -1;
    private int lastLayoutHeight = -1;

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

    public void ClearCachedModels()
    {
        if (galleryAudioSource != null && galleryAudioSource.isPlaying)
        {
            galleryAudioSource.Stop();
        }
        for (int i = 0; i < cards.Count; i++)
        {
            CardEntry entry = cards[i];
            if (entry.cachedModelInstance != null)
            {
                Destroy(entry.cachedModelInstance);
                entry.cachedModelInstance = null;
            }
            if (entry.ownedGltfImport != null)
            {
                entry.ownedGltfImport.Dispose();
                entry.ownedGltfImport = null;
            }
        }
    }

    private void OnDestroy()
    {
        LanguageSwitcher.OnGlobalLanguageChanged -= HandleGlobalLanguageChanged;
        ClearCachedModels();
        cards.Clear();

        if (kelirBackdropMaterial != null)
        {
            Destroy(kelirBackdropMaterial);
            kelirBackdropMaterial = null;
        }
        if (cardSlabMaterial != null)
        {
            Destroy(cardSlabMaterial);
            cardSlabMaterial = null;
        }
        if (lockedSilhouetteMaterial != null)
        {
            Destroy(lockedSilhouetteMaterial);
            lockedSilhouetteMaterial = null;
        }
        for (int i = 0; i < ownedSprites.Count; i++)
        {
            if (ownedSprites[i] != null)
            {
                Texture2D backingTex = ownedSprites[i].texture;
                Destroy(ownedSprites[i]);
                if (backingTex != null) Destroy(backingTex);
            }
        }
        ownedSprites.Clear();
        stagePillSprite = null;
        stageOutlineSprite = null;
        solidSquareSprite = null;

        for (int i = 0; i < ownedTextures.Count; i++)
        {
            if (ownedTextures[i] != null) Destroy(ownedTextures[i]);
        }
        ownedTextures.Clear();

        if (renderTexture != null)
        {
            if (galleryCamera != null) galleryCamera.targetTexture = null;
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }
        if (instance == this)
        {
            if (galleryIconTex != null)
            {
                Destroy(galleryIconTex);
                galleryIconTex = null;
            }
            instance = null;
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
            isOpen = true;
            stageRoot.SetActive(false);
            galleryCamera.enabled = false;
            rootPanel.SetActive(true);
            if (stageAreaRt != null) stageAreaRt.gameObject.SetActive(false);
            if (drawerAreaRt != null) drawerAreaRt.gameObject.SetActive(false);
            if (emptyStateGo != null) emptyStateGo.SetActive(true);
            ApplyResponsiveLayout(true);
            RefreshLocalizedText();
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
        if (emptyStateGo != null) emptyStateGo.SetActive(false);
        if (stageAreaRt != null) stageAreaRt.gameObject.SetActive(true);
        if (drawerAreaRt != null) drawerAreaRt.gameObject.SetActive(true);
        ResetCameraView(true);
        stageRoot.SetActive(true);
        galleryCamera.enabled = true;
        rootPanel.SetActive(true);
        ApplyResponsiveLayout(true);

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
        if (renderTexture != null)
        {
            if (galleryCamera != null) galleryCamera.targetTexture = null;
            if (viewportImage != null) viewportImage.texture = null;
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }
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
        ClearCachedModels();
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
            if (entry.audioClip == null && ARAudioManager.Instance != null)
            {
                entry.audioClip = ARAudioManager.Instance.LoadCharacterVoiceline(entry.characterName);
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

        // Camera positioned to pivot around the middle of the card, starting straight ahead 45 deg top-down
        GameObject camGo = new GameObject("GalleryCamera");
        camGo.transform.SetParent(stageRoot.transform, false);
        camGo.transform.position = pivotWorldPos + Quaternion.Euler(45f, 0f, 0f) * new Vector3(0f, 0f, -6.0f);
        camGo.transform.LookAt(pivotWorldPos);

        galleryCamera = camGo.AddComponent<Camera>();
        galleryCamera.clearFlags = CameraClearFlags.SolidColor;
        galleryCamera.backgroundColor = OuterTeak;
        galleryCamera.fieldOfView = 35f;
        galleryCamera.nearClipPlane = 0.05f;
        galleryCamera.farClipPlane = 30f;
        galleryCamera.depth = -50f;
        galleryCamera.allowHDR = false;

        // Backlit blencong kelir screen backdrop sitting smoothly behind orbitPivot
        GameObject kelirGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        kelirGo.name = "KelirBlencongBackdrop";
        kelirGo.transform.SetParent(stageRoot.transform, false);
        kelirGo.transform.localScale = new Vector3(18f, 18f, 1f);
        Destroy(kelirGo.GetComponent<Collider>());
        kelirBackdropRenderer = kelirGo.GetComponent<MeshRenderer>();
        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
        if (unlitShader != null)
        {
            kelirBackdropMaterial = new Material(unlitShader);
            Texture2D kelirTex = MakeKelirBackdropTexture(256);
            ownedTextures.Add(kelirTex);
            kelirBackdropMaterial.mainTexture = kelirTex;
            kelirBackdropMaterial.color = Color.white;
            kelirBackdropRenderer.sharedMaterial = kelirBackdropMaterial;
        }
        kelirBackdropRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        kelirBackdropRenderer.receiveShadows = false;

        // Studio Key + Warm Gold Rim lights calibrated to preserve gold/leather detail without glare
        GameObject keyGo = new GameObject("GalleryKeyLight");
        keyGo.transform.SetParent(stageRoot.transform, false);
        keyGo.transform.localPosition = new Vector3(1.8f, 3.6f, -3.2f);
        keyLight = keyGo.AddComponent<Light>();
        keyLight.type = LightType.Point;
        keyLight.range = 18f;
        keyLight.intensity = 6.5f;
        keyLight.color = new Color(1.0f, 0.96f, 0.90f, 1f);
        keyLight.shadows = LightShadows.None;

        GameObject rimGo = new GameObject("GalleryRimLight");
        rimGo.transform.SetParent(stageRoot.transform, false);
        rimGo.transform.localPosition = new Vector3(-2.0f, 2.8f, 3.0f);
        rimLight = rimGo.AddComponent<Light>();
        rimLight.type = LightType.Point;
        rimLight.range = 16f;
        rimLight.intensity = 5.5f;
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
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? unlitShader;
        if (litShader != null)
        {
            cardSlabMaterial = new Material(litShader);
            cardSlabMaterial.color = new Color(0.14f, 0.09f, 0.06f, 1f);
            cardBodyRenderer.sharedMaterial = cardSlabMaterial;
        }

        Shader silShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default") ?? litShader;
        if (silShader != null)
        {
            lockedSilhouetteMaterial = new Material(silShader);
            lockedSilhouetteMaterial.color = new Color(0.095f, 0.068f, 0.048f, 1f);
        }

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

        bool isLandscape = Screen.width > Screen.height * 1.05f;
        float stageFracH = isLandscape ? 1.0f : 0.62f;
        int stagePixelH = Mathf.Clamp(Mathf.RoundToInt(Screen.height * stageFracH), 480, 1080);

        if (viewportRect != null && (viewportRect.rect.width <= 20f || viewportRect.rect.height <= 20f))
        {
            Canvas.ForceUpdateCanvases();
        }

        int targetH = stagePixelH;
        int targetW = targetH;
        if (viewportRect != null && viewportRect.rect.width > 20f && viewportRect.rect.height > 20f)
        {
            float aspect = viewportRect.rect.width / viewportRect.rect.height;
            targetW = Mathf.Clamp(Mathf.RoundToInt(targetH * aspect), 360, 1440);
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
            renderTexture.antiAliasing = (Application.platform == RuntimePlatform.WebGLPlayer || Application.isMobilePlatform) ? 1 : 2;
            renderTexture.Create();
            galleryCamera.targetTexture = renderTexture;
            viewportImage.texture = renderTexture;
        }
    }

    private void Update()
    {
        if (!isOpen) return;

        ApplyResponsiveLayout(false);

        if (cards.Count > 0)
        {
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

                if (kelirBackdropRenderer != null)
                {
                    Vector3 camDir = (pivotPos - galleryCamera.transform.position).normalized;
                    kelirBackdropRenderer.transform.position = pivotPos + camDir * 7.5f;
                    kelirBackdropRenderer.transform.rotation = galleryCamera.transform.rotation;
                    if (kelirBackdropMaterial != null)
                    {
                        kelirBackdropMaterial.color = cardOnlyMode
                            ? new Color(0.84f, 0.80f, 0.76f, 1f)
                            : Color.white;
                    }
                }
            }

            // Fade drag hint after first viewport interaction (only for unlocked characters)
            if (dragHintGroup != null)
            {
                bool currentUnlocked = currentIndex >= 0 && currentIndex < cards.Count
                    && IsCharacterUnlocked(cards[currentIndex].characterName);
                float targetHintA = hasInteractedInViewport ? 0f : 1f;
                dragHintAlpha = Mathf.MoveTowards(dragHintAlpha, targetHintA, Time.unscaledDeltaTime * 2.2f);
                dragHintGroup.alpha = dragHintAlpha;
                if (dragHintScrimGo != null && (!currentUnlocked || (dragHintAlpha <= 0.01f && hasInteractedInViewport)))
                {
                    dragHintScrimGo.SetActive(false);
                }
                else if (dragHintScrimGo != null && currentUnlocked && !hasInteractedInViewport && !dragHintScrimGo.activeSelf)
                {
                    dragHintScrimGo.SetActive(true);
                }
            }

            // Reflect active voice playback on Sound button (brass accent reserved for active state)
            if (soundBtnBg != null && soundBtnText != null)
            {
                bool playing = galleryAudioSource != null && galleryAudioSource.isPlaying;
                bool hasAudio = currentIndex >= 0 && currentIndex < cards.Count &&
                    (cards[currentIndex].audioClip != null || ARAudioManager.Instance != null);
                if (soundBtn != null) soundBtn.interactable = hasAudio;
                soundBtnBg.color = playing ? Brass : ControlSurface;
                Color inkColor = playing ? DrawerTeak : (hasAudio ? Ivory : MutedParchment);
                soundBtnText.color = inkColor;
                if (soundIconImg != null) soundIconImg.color = playing ? DrawerTeak : (hasAudio ? Brass : MutedParchment);

                int lang = LanguageSwitcher.GlobalLanguageIndex;
                if (playing)
                    soundBtnText.text = lang == 1 ? "Stop" : (lang == 2 ? "Mandheg" : "Henti");
                else
                    soundBtnText.text = lang == 1 ? "Sound" : (lang == 2 ? "Swara" : "Suara");
            }
        }

        HandleKeyboardShortcuts();
    }

    private void HandleKeyboardShortcuts()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb.escapeKey.wasPressedThisFrame) Close();
        else if (cards.Count > 0)
        {
            bool unlocked = currentIndex >= 0 && currentIndex < cards.Count
                && IsCharacterUnlocked(cards[currentIndex].characterName);
            if (kb.leftArrowKey.wasPressedThisFrame) SelectCard(currentIndex - 1, playAudio: true);
            else if (kb.rightArrowKey.wasPressedThisFrame) SelectCard(currentIndex + 1, playAudio: true);
            else if (kb.rKey.wasPressedThisFrame) ResetCameraView();
            else if (unlocked && kb.mKey.wasPressedThisFrame) ToggleViewMode();
            else if (unlocked && kb.spaceKey.wasPressedThisFrame) PlayCurrentCharacterSound();
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
        else if (cards.Count > 0)
        {
            bool unlocked = currentIndex >= 0 && currentIndex < cards.Count
                && IsCharacterUnlocked(cards[currentIndex].characterName);
            if (Input.GetKeyDown(KeyCode.LeftArrow)) SelectCard(currentIndex - 1, playAudio: true);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) SelectCard(currentIndex + 1, playAudio: true);
            else if (Input.GetKeyDown(KeyCode.R)) ResetCameraView();
            else if (unlocked && Input.GetKeyDown(KeyCode.M)) ToggleViewMode();
            else if (unlocked && Input.GetKeyDown(KeyCode.Space)) PlayCurrentCharacterSound();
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

        bool unlocked = IsCharacterUnlocked(entry.characterName);
        if (!unlocked && cardOnlyMode)
        {
            cardOnlyMode = false;
        }

        // Update 3D card slab proportions & materials (silhouette when locked)
        if (cardBodyRenderer != null)
        {
            cardBodyRenderer.gameObject.SetActive(true);
            cardBodyRenderer.transform.localScale = entry.cardScale;
            cardBodyRenderer.sharedMaterial = unlocked ? cardSlabMaterial : lockedSilhouetteMaterial;
        }
        if (cardFrontRenderer != null)
        {
            cardFrontRenderer.sharedMaterial = unlocked ? entry.frontMaterial : lockedSilhouetteMaterial;
        }
        if (cardBackRenderer != null)
        {
            cardBackRenderer.sharedMaterial = unlocked ? entry.backMaterial : lockedSilhouetteMaterial;
        }

        // Hide all cached models cleanly except target, and gate modelMount on cardOnlyMode
        if (modelMount != null)
        {
            modelMount.gameObject.SetActive(!cardOnlyMode);
        }
        foreach (CardEntry other in cards)
        {
            if (other.cachedModelInstance != null)
            {
                bool show = other == entry && !cardOnlyMode;
                other.cachedModelInstance.SetActive(show);
                if (show) ApplySilhouetteState(other, !unlocked);
            }
        }

        ResetCameraView();
        RefreshLocalizedText();
        RefreshSelectorHighlights();

        SetLoadingBadge(false);
        SetErrorBadge(false);
        if (lockedBadgeGo != null) lockedBadgeGo.SetActive(isOpen && !unlocked);
        if (galleryAudioSource != null && galleryAudioSource.isPlaying) galleryAudioSource.Stop();

        int version = ++loadVersion;
        if (!cardOnlyMode)
        {
            _ = LoadOrShowEntryModelAsync(entry, version);
        }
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

        if (entry.isLoadingModel)
        {
            while (entry.isLoadingModel)
            {
                await Task.Yield();
                if (this == null || !isOpen || version != loadVersion || !cards.Contains(entry)) return;
            }
            if (entry.cachedModelInstance != null)
            {
                if (version == loadVersion)
                {
                    SetLoadingBadge(false);
                    SetErrorBadge(false);
                }
                entry.cachedModelInstance.SetActive(isOpen && version == loadVersion && !cardOnlyMode);
                return;
            }
        }

        entry.isLoadingModel = true;
        SetErrorBadge(false);
        SetLoadingBadge(true);

        GameObject loadedRoot = null;
        GltfImport gltf = null;

        try
        {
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
                gltf = new GltfImport();
                bool gltfOk = false;

                if (allowLocalCache && File.Exists(cachedFilePath))
                {
                    gltfOk = await gltf.Load("file://" + cachedFilePath);
                    if (this == null || !isOpen || version != loadVersion || !cards.Contains(entry))
                    {
                        gltf.Dispose();
                        gltf = null;
                        return;
                    }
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
                                if (this == null || !isOpen || version != loadVersion || !cards.Contains(entry))
                                {
                                    gltf.Dispose();
                                    gltf = null;
                                    return;
                                }
                            }
                            if (req.result == UnityWebRequest.Result.Success && req.downloadHandler.data != null)
                            {
                                gltfOk = await gltf.LoadGltfBinary(req.downloadHandler.data, new Uri(fullUrl));
                            }
                        }
                    }
                }

                if (this == null || !isOpen || version != loadVersion || !cards.Contains(entry))
                {
                    gltf.Dispose();
                    gltf = null;
                    return;
                }

                if (gltfOk)
                {
                    loadedRoot = new GameObject($"Gallery_{entry.characterName}_3D");
                    loadedRoot.transform.SetParent(modelMount, false);
                    var instantiator = new GameObjectInstantiator(gltf, loadedRoot.transform);
                    await gltf.InstantiateMainSceneAsync(instantiator);
                    if (this == null || !isOpen || version != loadVersion || !cards.Contains(entry))
                    {
                        Destroy(loadedRoot);
                        gltf.Dispose();
                        gltf = null;
                        return;
                    }
                    if (entry.ownedGltfImport != null)
                    {
                        gltf.Dispose();
                        Destroy(loadedRoot);
                        loadedRoot = entry.cachedModelInstance;
                    }
                    else
                    {
                        entry.ownedGltfImport = gltf;
                    }
                    gltf = null;
                }
                else
                {
                    gltf.Dispose();
                    gltf = null;
                    // Fallback: ask RemoteModelLoader directly and clone result if available
                    if (entry.loader != null)
                    {
                        GameObject sceneModel = await entry.loader.EnsureModelLoadedAsync();
                        if (this == null || !isOpen || version != loadVersion || !cards.Contains(entry)) return;
                        if (sceneModel != null && entry.cachedModelInstance == null)
                        {
                            loadedRoot = Instantiate(sceneModel, modelMount, false);
                            loadedRoot.name = $"Gallery_{entry.characterName}_3D";
                        }
                    }
                }
            }

            if (loadedRoot != null && entry.cachedModelInstance != loadedRoot)
            {
                if (entry.cachedModelInstance != null)
                {
                    Destroy(loadedRoot);
                    loadedRoot = entry.cachedModelInstance;
                }
                else
                {
                    PrepareGalleryModelInstance(loadedRoot, entry.characterName);
                    CacheEntryOriginalMaterials(entry, loadedRoot);
                    entry.cachedModelInstance = loadedRoot;
                }
                ApplySilhouetteState(entry, !IsCharacterUnlocked(entry.characterName));
                loadedRoot.SetActive(isOpen && version == loadVersion && !cardOnlyMode);
            }
            else if (entry.cachedModelInstance != null)
            {
                ApplySilhouetteState(entry, !IsCharacterUnlocked(entry.characterName));
                entry.cachedModelInstance.SetActive(isOpen && version == loadVersion && !cardOnlyMode);
            }

            if (version == loadVersion)
            {
                SetLoadingBadge(false);
                SetErrorBadge(entry.cachedModelInstance == null);
            }
        }
        finally
        {
            if (gltf != null)
            {
                gltf.Dispose();
                gltf = null;
            }
            entry.isLoadingModel = false;
        }
    }

    private static void CacheEntryOriginalMaterials(CardEntry entry, GameObject root)
    {
        entry.originalModelMaterials.Clear();
        if (root == null) return;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r != null) entry.originalModelMaterials.Add((r, r.sharedMaterials));
        }
    }

    private void ApplySilhouetteState(CardEntry entry, bool silhouette)
    {
        if (entry == null || lockedSilhouetteMaterial == null) return;
        for (int i = 0; i < entry.originalModelMaterials.Count; i++)
        {
            var item = entry.originalModelMaterials[i];
            if (item.renderer == null) continue;
            if (!silhouette)
            {
                item.renderer.sharedMaterials = item.materials;
            }
            else
            {
                int count = item.materials != null ? item.materials.Length : 1;
                Material[] silMats = new Material[Mathf.Max(1, count)];
                for (int m = 0; m < silMats.Length; m++) silMats[m] = lockedSilhouetteMaterial;
                item.renderer.sharedMaterials = silMats;
            }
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
        if (modelMount != null)
        {
            modelMount.gameObject.SetActive(!cardOnlyMode);
        }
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
            galleryAudioSource.pitch = ARAudioManager.Instance != null
                ? ARAudioManager.Instance.NextVariedVoicePitch()
                : UnityEngine.Random.Range(0.89f, 1.13f);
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
                modeToggleText.text = lang == 1 ? "3D + Card" : (lang == 2 ? "3D + Kertu" : "3D + Kartu");
            else
                modeToggleText.text = lang == 1 ? "Card Only" : (lang == 2 ? "Kertu Wae" : "Kartu Saja");
        }
        if (modeToggleBg != null)
        {
            modeToggleBg.color = cardOnlyMode ? Brass : ControlSurface;
            if (modeToggleText != null) modeToggleText.color = cardOnlyMode ? DrawerTeak : Ivory;
            if (modeIconImg != null) modeIconImg.color = cardOnlyMode ? DrawerTeak : Brass;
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
        if (errorSubText != null)
        {
            errorSubText.text = lang == 1
                ? "Check connection and reload this Wayang."
                : (lang == 2 ? "Priksa sambungan lan coba maneh." : "Periksa koneksi lalu coba muat ulang.");
        }
        if (retryBtnText != null)
        {
            retryBtnText.text = lang == 1 ? "Retry" : (lang == 2 ? "Coba Maneh" : "Coba Lagi");
        }
        if (dragHintText != null)
        {
            bool desktopHint = Screen.width > Screen.height * 1.05f;
            if (desktopHint)
            {
                dragHintText.text = lang == 1
                    ? "Drag to spin 360° • Scroll to zoom • Keys: <-/-> Switch, M Mode, R Reset, Space Sound, Esc Close"
                    : (lang == 2
                        ? "Geser muter 360° • Gulir zoom • Tombol: <-/-> Ganti, M Mode, R Reset, Spasi Swara, Esc Tutup"
                        : "Geser putar 360° • Gulir zoom • Tombol: <-/-> Ganti, M Mode, R Reset, Spasi Suara, Esc Tutup");
            }
            else
            {
                dragHintText.text = lang == 1
                    ? "Drag to spin 360° • Scroll/Pinch to zoom"
                    : (lang == 2 ? "Geser kanggo muter 360° • Cubit kanggo zoom" : "Geser untuk putar 360° • Cubit/Gulir zoom");
            }
        }
        if (emptyStateText != null)
        {
            emptyStateText.text = lang == 1
                ? "No Wayang cards found in this scene yet."
                : (lang == 2 ? "Durung ana kertu Wayang ing scene iki." : "Belum ada kartu Wayang yang siap ditampilkan.");
        }
        if (emptyCloseBtnText != null)
        {
            emptyCloseBtnText.text = lang == 1 ? "Close Gallery" : "Tutup Galeri";
        }

        if (currentIndex < 0 || currentIndex >= cards.Count) return;
        CardEntry entry = cards[currentIndex];
        bool unlocked = IsCharacterUnlocked(entry.characterName);
        if (!unlocked && cardOnlyMode)
        {
            cardOnlyMode = false;
        }

        if (modeBtnRt != null) modeBtnRt.gameObject.SetActive(unlocked);
        if (resetBtnRt != null) resetBtnRt.gameObject.SetActive(true);
        if (dragHintScrimGo != null) dragHintScrimGo.SetActive(unlocked && !hasInteractedInViewport);

        if (soundBtnGo != null)
        {
            bool hasAudio = unlocked && (entry.audioClip != null || ARAudioManager.Instance != null);
            soundBtnGo.SetActive(unlocked);
            if (soundBtn != null) soundBtn.interactable = hasAudio;
        }

        if (lockedBadgeText != null)
        {
            lockedBadgeText.text = lang == 1 ? "Card Locked" : (lang == 2 ? "Kertu Dikunci" : "Kartu Terkunci");
        }
        if (lockedSubText != null)
        {
            lockedSubText.text = lang == 1
                ? $"Scan the {entry.characterName} card with the AR camera to unlock."
                : (lang == 2
                    ? $"Pindai kertu {entry.characterName} nganggo kamera AR kanggo mbukak."
                    : $"Pindai kartu {entry.characterName} dengan kamera AR untuk membukanya.");
        }

        if (!unlocked)
        {
            if (charTitleText != null)
            {
                string lockWord = lang == 1 ? "Locked" : (lang == 2 ? "Dikunci" : "Terkunci");
                charTitleText.font = defaultFontAsset;
                charTitleText.text = $"{entry.characterName} ({lockWord})";
            }
            if (charDescText != null)
            {
                charDescText.font = defaultFontAsset;
                charDescText.lineSpacing = 8f;
                charDescText.text = lang == 1
                    ? $"Point your AR camera at the {entry.characterName} Wayang card to unlock its 3D model, voice, and story here."
                    : (lang == 2
                        ? $"Arahake kamera AR menyang kertu Wayang {entry.characterName} kanggo mbukak model 3D, swara, lan critane."
                        : $"Arahkan kamera AR ke kartu Wayang {entry.characterName} untuk membuka model 3D, suara, dan kisahnya di sini.");
            }
            if (descScrollRect != null) descScrollRect.verticalNormalizedPosition = 1f;
            return;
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
            charDescText.lineSpacing = lang == 2 ? 14f : 8f;
            charDescText.text = string.IsNullOrEmpty(desc)
                ? $"{entry.characterName}: Kartu Wayang 3D Interaktif."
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
        selectorUnderlines.Clear();
        selectorLabels.Clear();
        selectorLayoutElements.Clear();
        selectorRects.Clear();

        if (selectorStripContent == null) return;

        bool compactLayout = Mathf.Min(Screen.width, Screen.height) < 900 || Application.isMobilePlatform || Screen.width <= Screen.height * 1.05f;
        float tabH = compactLayout ? 68f : 64f;

        for (int i = 0; i < cards.Count; i++)
        {
            int idx = i;
            GameObject tabGo = CreateRect($"CardTab_{cards[i].characterName}", selectorStripContent,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(150f, tabH));

            Image hitBg = tabGo.AddComponent<Image>();
            hitBg.color = new Color(1f, 1f, 1f, 0.001f);
            Button tabBtn = tabGo.AddComponent<Button>();
            tabBtn.targetGraphic = hitBg;
            ApplyButtonFeedback(tabBtn, new Color(1f, 1f, 1f, 0.001f), new Color(1f, 0.90f, 0.70f, 0.08f), new Color(0.898f, 0.663f, 0.231f, 0.16f));
            tabBtn.onClick.AddListener(() => SelectCard(idx, playAudio: true));

            LayoutElement le = tabGo.AddComponent<LayoutElement>();
            le.minWidth = compactLayout ? 76f : 68f;
            le.preferredWidth = Mathf.Clamp(cards[i].characterName.Length * 14f + 24f, 76f, 168f);
            le.minHeight = tabH;

            TMP_Text lbl = CreateTMP("Label", tabGo.transform, cards[i].characterName, 24f, FontStyles.Normal, MutedParchment);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            lbl.overflowMode = TextOverflowModes.Ellipsis;
            RectTransform lblRt = lbl.GetComponent<RectTransform>();
            lblRt.offsetMin = new Vector2(6f, 6f);
            lblRt.offsetMax = new Vector2(-6f, 0f);

            GameObject ulGo = CreateRect("Underline", tabGo.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(-12f, 4f));
            Image ulImg = ulGo.AddComponent<Image>();
            ulImg.color = Brass;
            ulImg.raycastTarget = false;
            ulImg.enabled = false;

            selectorButtons.Add(tabBtn);
            selectorUnderlines.Add(ulImg);
            selectorLabels.Add(lbl);
            selectorLayoutElements.Add(le);
            selectorRects.Add(tabGo.GetComponent<RectTransform>());
        }
    }

    private void RefreshSelectorHighlights()
    {
        for (int i = 0; i < selectorLabels.Count; i++)
        {
            bool active = i == currentIndex;
            bool unlocked = i < cards.Count && IsCharacterUnlocked(cards[i].characterName);
            if (selectorUnderlines[i] != null) selectorUnderlines[i].enabled = active;
            if (selectorLabels[i] != null)
            {
                selectorLabels[i].color = active
                    ? Ivory
                    : (unlocked ? MutedParchment : new Color(0.50f, 0.45f, 0.39f, 0.65f));
                selectorLabels[i].fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
            }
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
        stagePillSprite = MakeRoundedSprite(48, 16, Color.white, Color.white, 0);
        stageOutlineSprite = MakeRoundedOutlineSprite(48, 16, 2);
        solidSquareSprite = MakeSolidSprite();
        ownedSprites.Add(stagePillSprite);
        ownedSprites.Add(stageOutlineSprite);
        ownedSprites.Add(solidSquareSprite);

        GameObject canvasGo = new GameObject("WayangGalleryCanvas");
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 260;

        canvasScaler = canvasGo.AddComponent<CanvasScaler>();
        canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        canvasScaler.referenceResolution = new Vector2(1080f, 1920f);
        canvasScaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // Full-bleed dark teak ground covering even behind rounded screen cutouts
        rootPanel = CreateRect("GalleryRoot", canvasGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image rootBg = rootPanel.AddComponent<Image>();
        rootBg.color = OuterTeak;
        rootBg.raycastTarget = true;

        Transform safeArea = SafeAreaFitter.CreateSafeAreaContainer(rootPanel.transform);

        // Empty State panel (R-27: clear cause & close trigger when no cards discovered)
        emptyStateGo = CreateRect("EmptyStatePanel", safeArea, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        emptyStateText = CreateTMP("EmptyStateText", emptyStateGo.transform,
            "Belum ada kartu Wayang yang siap ditampilkan.", 30f, FontStyles.Normal, Ivory);
        RectTransform estRt = emptyStateText.GetComponent<RectTransform>();
        estRt.anchorMin = new Vector2(0.12f, 0.45f);
        estRt.anchorMax = new Vector2(0.88f, 0.65f);
        GameObject emptyCloseGo = CreateStageControl("EmptyCloseBtn", emptyStateGo.transform,
            new Vector2(0.5f, 0.36f), new Vector2(0.5f, 0.36f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(260f, 72f), Brass, Brass, Close, out _, out _);
        emptyCloseBtnText = CreateTMP("EmptyCloseTxt", emptyCloseGo.transform, "Tutup Galeri", 26f, FontStyles.Bold, DrawerTeak);
        emptyStateGo.SetActive(false);

        // 1. Kelir Stage Region (upper ~61% portrait, left ~58% landscape)
        GameObject stageAreaGo = CreateRect("KelirStageArea", safeArea,
            new Vector2(0f, 0.39f), Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        stageAreaRt = stageAreaGo.GetComponent<RectTransform>();

        GameObject vpRawGo = CreateRect("Viewport3D", stageAreaRt, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        viewportRect = vpRawGo.GetComponent<RectTransform>();
        viewportImage = vpRawGo.AddComponent<RawImage>();
        viewportImage.color = Color.white;
        GalleryViewportInput vpInput = vpRawGo.AddComponent<GalleryViewportInput>();
        vpInput.owner = this;

        // Top-left Title Pill ("Galeri Kartu 3D")
        GameObject titlePill = CreateStageControl("TitlePill", stageAreaRt,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(28f, -24f), new Vector2(320f, 64f), ControlSurface, BrassHairline, null, out _, out _);
        titlePillRt = titlePill.GetComponent<RectTransform>();
        headerTitleText = CreateTMP("HeaderTitle", titlePill.transform, "Galeri Kartu 3D", 28f, FontStyles.Bold, Ivory);
        RectTransform htRt = headerTitleText.GetComponent<RectTransform>();
        htRt.offsetMin = new Vector2(20f, 4f);
        htRt.offsetMax = new Vector2(-20f, -4f);

        // Top-right Unified Utility Capsule ("1 / 6" | Language | Close)
        GameObject rightCluster = CreateStageControl("TopRightCluster", stageAreaRt,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-28f, -24f), new Vector2(284f, 64f), ControlSurface, BrassHairline, null, out _, out _);
        topRightClusterRt = rightCluster.GetComponent<RectTransform>();

        counterText = CreateTMP("Counter", rightCluster.transform, "1 / 6", 24f, FontStyles.Bold, MutedParchment);
        counterText.alignment = TextAlignmentOptions.Center;
        RectTransform ctRt = counterText.GetComponent<RectTransform>();
        ctRt.anchorMin = new Vector2(0f, 0f);
        ctRt.anchorMax = new Vector2(1f, 1f);
        ctRt.offsetMin = new Vector2(10f, 2f);
        ctRt.offsetMax = new Vector2(-162f, -2f);

        GameObject langBtnGo = CreateStageControl("LangBtn", rightCluster.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-84f, 0f), new Vector2(78f, 48f), BlencongGlow, BrassHairline, () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                LanguageSwitcher.SetGlobalLanguage((LanguageSwitcher.GlobalLanguageIndex + 1) % 3);
            }, out _, out _);
        langBtnRt = langBtnGo.GetComponent<RectTransform>();
        langBtnText = CreateTMP("LangTxt", langBtnGo.transform, "ID", 22f, FontStyles.Bold, Ivory);

        GameObject closeBtnGo = CreateStageControl("CloseBtn", rightCluster.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-6f, 0f), new Vector2(68f, 48f), Color.white, Color.clear, () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                Close();
            }, out Image closeBg, out Button closeBtn);
        closeBtnRt = closeBtnGo.GetComponent<RectTransform>();
        ApplyButtonFeedback(closeBtn, new Color(0.14f, 0.10f, 0.07f, 0.01f), CloseHoverTint, CloseHoverTint);
        GameObject closeIconGo = CreateRect("CloseIcon", closeBtnGo.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(24f, 24f));
        RawImage closeIcon = closeIconGo.AddComponent<RawImage>();
        Texture2D closeIconTex = MakeCloseIconTexture(48);
        ownedTextures.Add(closeIconTex);
        closeIcon.texture = closeIconTex;
        closeIcon.color = Ivory;
        closeIcon.raycastTarget = false;

        // Stage bottom row compact actions (Mode Toggle + Sound on left, Reset on right)
        GameObject modeGo = CreateStageControl("ModeToggle", stageAreaRt,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(24f, 24f), new Vector2(214f, 56f), ControlSurface, BrassHairline, ToggleViewMode,
            out modeToggleBg, out Button modeBtn);
        modeBtnRt = modeGo.GetComponent<RectTransform>();
        ApplyButtonFeedback(modeBtn, ControlSurface, ControlSurfacePressed, ControlSurfacePressed);

        GameObject modeIconGo = CreateRect("ModeIcon", modeGo.transform,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(16f, 0f), new Vector2(26f, 26f));
        modeIconRt = modeIconGo.GetComponent<RectTransform>();
        modeIconImg = modeIconGo.AddComponent<RawImage>();
        Texture2D cardIconTex = MakeCardIconTexture(48);
        ownedTextures.Add(cardIconTex);
        modeIconImg.texture = cardIconTex;
        modeIconImg.color = Brass;
        modeIconImg.raycastTarget = false;

        modeToggleText = CreateTMP("ModeTxt", modeGo.transform, "Kartu Saja", 21f, FontStyles.Bold, Ivory);
        modeToggleText.alignment = TextAlignmentOptions.MidlineLeft;
        modeTextRt = modeToggleText.GetComponent<RectTransform>();
        modeTextRt.offsetMin = new Vector2(52f, 4f);
        modeTextRt.offsetMax = new Vector2(-12f, -4f);

        soundBtnGo = CreateStageControl("SoundBtn", stageAreaRt,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(250f, 24f), new Vector2(166f, 56f), ControlSurface, BrassHairline, PlayCurrentCharacterSound,
            out soundBtnBg, out soundBtn);
        soundBtnRt = soundBtnGo.GetComponent<RectTransform>();
        ApplyButtonFeedback(soundBtn, ControlSurface, ControlSurfacePressed, ControlSurfacePressed);

        GameObject soundIconGo = CreateRect("SoundIcon", soundBtnGo.transform,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(16f, 0f), new Vector2(26f, 26f));
        soundIconRt = soundIconGo.GetComponent<RectTransform>();
        soundIconImg = soundIconGo.AddComponent<RawImage>();
        Texture2D speakerIconTex = MakeSpeakerIconTexture(48);
        ownedTextures.Add(speakerIconTex);
        soundIconImg.texture = speakerIconTex;
        soundIconImg.color = Brass;
        soundIconImg.raycastTarget = false;

        soundBtnText = CreateTMP("SoundTxt", soundBtnGo.transform, "Suara", 21f, FontStyles.Bold, Ivory);
        soundBtnText.alignment = TextAlignmentOptions.MidlineLeft;
        soundTextRt = soundBtnText.GetComponent<RectTransform>();
        soundTextRt.offsetMin = new Vector2(52f, 4f);
        soundTextRt.offsetMax = new Vector2(-12f, -4f);

        // Stage bottom-right camera reset trigger
        GameObject resetGo = CreateStageControl("ResetBtn", stageAreaRt,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-24f, 24f), new Vector2(156f, 56f), ControlSurface, BrassHairline, () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                ResetCameraView();
            }, out _, out Button resetBtn);
        resetBtnRt = resetGo.GetComponent<RectTransform>();
        ApplyButtonFeedback(resetBtn, ControlSurface, ControlSurfacePressed, ControlSurfacePressed);

        resetBtnText = CreateTMP("ResetTxt", resetGo.transform, "Reset", 21f, FontStyles.Bold, Ivory);
        resetBtnText.alignment = TextAlignmentOptions.MidlineLeft;
        resetTextRt = resetBtnText.GetComponent<RectTransform>();
        resetTextRt.offsetMin = new Vector2(18f, 4f);
        resetTextRt.offsetMax = new Vector2(-46f, -4f);

        GameObject resetIconGo = CreateRect("ResetIcon", resetGo.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-16f, 0f), new Vector2(24f, 24f));
        resetIconRt = resetIconGo.GetComponent<RectTransform>();
        RawImage resetIconImg = resetIconGo.AddComponent<RawImage>();
        Texture2D resetIconTex = MakeResetIconTexture(48);
        ownedTextures.Add(resetIconTex);
        resetIconImg.texture = resetIconTex;
        resetIconImg.color = Brass;
        resetIconImg.raycastTarget = false;

        // First-interaction drag hint over dark scrim cleanly above bottom controls
        dragHintScrimGo = CreateStageControl("DragHintScrim", stageAreaRt,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 96f), new Vector2(456f, 42f), new Color(0.071f, 0.051f, 0.035f, 0.88f), Color.clear,
            null, out Image dhBg, out _);
        dragHintRt = dragHintScrimGo.GetComponent<RectTransform>();
        dhBg.raycastTarget = false;
        dragHintGroup = dragHintScrimGo.AddComponent<CanvasGroup>();
        dragHintText = CreateTMP("DragHint", dragHintScrimGo.transform,
            "Geser untuk putar 360° • Cubit/Gulir zoom", 19f, FontStyles.Normal, Ivory);
        RectTransform dhRt = dragHintText.GetComponent<RectTransform>();
        dhRt.offsetMin = new Vector2(16f, 4f);
        dhRt.offsetMax = new Vector2(-16f, -4f);

        // Loading indicator inside viewport (lower-mid so it never collides with LockedBadge above)
        loadingBadgeGo = CreateStageControl("LoadingBadge", stageAreaRt,
            new Vector2(0.5f, 0.40f), new Vector2(0.5f, 0.40f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(340f, 68f), new Color(0.078f, 0.059f, 0.043f, 0.94f), Brass,
            null, out Image loadBg, out _);
        loadingBadgeRt = loadingBadgeGo.GetComponent<RectTransform>();
        loadBg.raycastTarget = false;
        loadingBadgeText = CreateTMP("LoadTxt", loadingBadgeGo.transform, "Memuat Model 3D...", 24f, FontStyles.Bold, Brass);
        loadingBadgeGo.SetActive(false);

        // Offline / Failed load state with explicit cause + Retry CTA inside viewport
        errorBadgeGo = CreateStageControl("ErrorBadge", stageAreaRt,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(460f, 224f), new Color(0.078f, 0.059f, 0.043f, 0.97f), Brass,
            null, out Image errBg, out _);
        errorBadgeRt = errorBadgeGo.GetComponent<RectTransform>();
        errBg.raycastTarget = true;
        errorBadgeText = CreateTMP("ErrTxt", errorBadgeGo.transform, "Model 3D gagal dimuat", 26f, FontStyles.Bold, Ivory);
        RectTransform errTxtRt = errorBadgeText.GetComponent<RectTransform>();
        errTxtRt.anchorMin = new Vector2(0f, 0.62f);
        errTxtRt.anchorMax = new Vector2(1f, 0.92f);
        errTxtRt.offsetMin = new Vector2(24f, 0f);
        errTxtRt.offsetMax = new Vector2(-24f, 0f);

        errorSubText = CreateTMP("ErrSubTxt", errorBadgeGo.transform, "Periksa koneksi lalu coba muat ulang.", 20f, FontStyles.Normal, MutedParchment);
        RectTransform errSubRt = errorSubText.GetComponent<RectTransform>();
        errSubRt.anchorMin = new Vector2(0f, 0.42f);
        errSubRt.anchorMax = new Vector2(1f, 0.64f);
        errSubRt.offsetMin = new Vector2(24f, 0f);
        errSubRt.offsetMax = new Vector2(-24f, 0f);

        GameObject retryGo = CreateStageControl("RetryBtn", errorBadgeGo.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 20f), new Vector2(220f, 62f), Brass, Brass, () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                SelectCard(currentIndex, playAudio: false);
            }, out _, out Button retryBtn);
        ApplyButtonFeedback(retryBtn, Brass, new Color(0.95f, 0.74f, 0.34f, 1f), new Color(0.76f, 0.54f, 0.16f, 1f));
        retryBtnText = CreateTMP("RetryTxt", retryGo.transform, "Coba Lagi", 24f, FontStyles.Bold, DrawerTeak);
        errorBadgeGo.SetActive(false);

        // Locked card state plaque in upper-center so loading badge, actions & drag hint stay unobstructed
        lockedBadgeGo = CreateStageControl("LockedBadge", stageAreaRt,
            new Vector2(0.5f, 0.70f), new Vector2(0.5f, 0.70f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(380f, 110f), new Color(0.078f, 0.059f, 0.043f, 0.94f), BrassHairline,
            null, out Image lockBg, out _);
        lockedBadgeRt = lockedBadgeGo.GetComponent<RectTransform>();
        lockBg.raycastTarget = false;
        lockedBadgeText = CreateTMP("LockTitleTxt", lockedBadgeGo.transform, "Kartu Terkunci", 24f, FontStyles.Bold, Ivory);
        RectTransform ltRt = lockedBadgeText.GetComponent<RectTransform>();
        ltRt.anchorMin = new Vector2(0f, 0.52f);
        ltRt.anchorMax = new Vector2(1f, 0.90f);
        ltRt.offsetMin = new Vector2(16f, 0f);
        ltRt.offsetMax = new Vector2(-16f, 0f);

        lockedSubText = CreateTMP("LockSubTxt", lockedBadgeGo.transform, "Pindai kartu dengan kamera AR untuk membukanya.", 18f, FontStyles.Normal, BodyParchment);
        RectTransform lsRt = lockedSubText.GetComponent<RectTransform>();
        lsRt.anchorMin = new Vector2(0f, 0.10f);
        lsRt.anchorMax = new Vector2(1f, 0.52f);
        lsRt.offsetMin = new Vector2(16f, 0f);
        lsRt.offsetMax = new Vector2(-16f, 0f);
        lockedBadgeGo.SetActive(false);

        // 2. Brass-Capped Dark Teak Drawer (bottom ~34% portrait, right ~42% landscape)
        GameObject drawerGo = CreateRect("LoreDrawer", safeArea,
            new Vector2(0f, 0f), new Vector2(1f, 0.34f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        drawerAreaRt = drawerGo.GetComponent<RectTransform>();
        drawerBgImg = drawerGo.AddComponent<Image>();
        drawerBgImg.sprite = solidSquareSprite;
        drawerBgImg.type = Image.Type.Simple;
        drawerBgImg.color = DrawerTeak;
        drawerBgImg.raycastTarget = true;

        // Crisp 2px gilded brass top rule in portrait (zero 9-slice corner artifacts)
        GameObject topRuleGo = CreateRect("DrawerTopBrassRule", drawerAreaRt,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, 2f));
        drawerTopRuleRt = topRuleGo.GetComponent<RectTransform>();
        Image topRuleImg = topRuleGo.AddComponent<Image>();
        topRuleImg.color = Brass;
        topRuleImg.raycastTarget = false;

        // Vertical brass left seam used only in wide landscape/desktop split
        GameObject leftRuleGo = CreateRect("DrawerLeftBrassRule", drawerAreaRt,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(2f, 0f));
        drawerLeftRuleRt = leftRuleGo.GetComponent<RectTransform>();
        Image leftRuleImg = leftRuleGo.AddComponent<Image>();
        leftRuleImg.color = Brass;
        leftRuleImg.raycastTarget = false;
        leftRuleGo.SetActive(false);

        // Unboxed Horizontal Character Tab Rail inside top of Drawer
        GameObject charBar = CreateRect("CharacterTabBar", drawerAreaRt,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -10f), new Vector2(0f, 66f));
        charBarRt = charBar.GetComponent<RectTransform>();

        GameObject prevGo = CreateRect("PrevTabBtn", charBar.transform,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(6f, 0f), new Vector2(44f, 62f));
        prevTabBtnRt = prevGo.GetComponent<RectTransform>();
        Image prevHit = prevGo.AddComponent<Image>();
        prevHit.color = new Color(1f, 1f, 1f, 0.001f);
        Button prevBtn = prevGo.AddComponent<Button>();
        ApplyButtonFeedback(prevBtn, new Color(1f, 1f, 1f, 0.001f), new Color(1f, 0.90f, 0.70f, 0.10f), new Color(0.898f, 0.663f, 0.231f, 0.18f));
        prevBtn.onClick.AddListener(() => SelectCard(currentIndex - 1, playAudio: true));
        CreateTMP("PrevTxt", prevGo.transform, "\u2039", 34f, FontStyles.Bold, MutedParchment);

        GameObject nextGo = CreateRect("NextTabBtn", charBar.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-6f, 0f), new Vector2(44f, 62f));
        nextTabBtnRt = nextGo.GetComponent<RectTransform>();
        Image nextHit = nextGo.AddComponent<Image>();
        nextHit.color = new Color(1f, 1f, 1f, 0.001f);
        Button nextBtn = nextGo.AddComponent<Button>();
        ApplyButtonFeedback(nextBtn, new Color(1f, 1f, 1f, 0.001f), new Color(1f, 0.90f, 0.70f, 0.10f), new Color(0.898f, 0.663f, 0.231f, 0.18f));
        nextBtn.onClick.AddListener(() => SelectCard(currentIndex + 1, playAudio: true));
        CreateTMP("NextTxt", nextGo.transform, "\u203A", 34f, FontStyles.Bold, MutedParchment);

        GameObject stripGo = CreateRect("SelectorStrip", charBar.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        stripRt = stripGo.GetComponent<RectTransform>();
        stripRt.offsetMin = new Vector2(50f, 0f);
        stripRt.offsetMax = new Vector2(-50f, 0f);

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
        hlg.spacing = 4f;
        hlg.padding = new RectOffset(4, 4, 0, 0);
        hlg.childControlWidth = true;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        ContentSizeFitter csf = stripContent.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        selectorScrollRect.content = stripContent.GetComponent<RectTransform>();
        selectorStripContent = stripContent.transform;

        // Quiet horizontal rule directly beneath the character tab rail
        GameObject railRuleGo = CreateRect("TabRailRule", drawerAreaRt,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -83f), new Vector2(-56f, 2f));
        railRuleRt = railRuleGo.GetComponent<RectTransform>();
        Image railRuleImg = railRuleGo.AddComponent<Image>();
        railRuleImg.color = QuietRule;
        railRuleImg.raycastTarget = false;

        // Editorial Character Heading (more space above heading than below it)
        charTitleText = CreateTMP("CharTitle", drawerAreaRt, "Arjuna", 46f, FontStyles.Bold, Ivory);
        charTitleText.alignment = TextAlignmentOptions.MidlineLeft;
        charTitleRt = charTitleText.GetComponent<RectTransform>();
        charTitleRt.anchorMin = new Vector2(0f, 1f);
        charTitleRt.anchorMax = new Vector2(1f, 1f);
        charTitleRt.pivot = new Vector2(0.5f, 1f);
        charTitleRt.anchoredPosition = new Vector2(0f, -106f);
        charTitleRt.sizeDelta = new Vector2(-64f, 60f);

        // Scrollable Character Lore Copy
        GameObject descScrollGo = CreateRect("DescScroll", drawerAreaRt, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        descScrollRt = descScrollGo.GetComponent<RectTransform>();
        descScrollRt.offsetMin = new Vector2(32f, 20f);
        descScrollRt.offsetMax = new Vector2(-24f, -176f);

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
            new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(5f, 0f));
        Image descSbTrack = descSbGo.AddComponent<Image>();
        descSbTrack.color = QuietRule;
        Scrollbar descSb = descSbGo.AddComponent<Scrollbar>();
        descSb.direction = Scrollbar.Direction.BottomToTop;
        GameObject descSlide = CreateRect("SlidingArea", descSbGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        GameObject descHandle = CreateRect("Handle", descSlide.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image descHandleImg = descHandle.AddComponent<Image>();
        descHandleImg.color = Brass;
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

        charDescText = CreateTMP("DescText", descContent.transform, "", 27f, FontStyles.Normal, BodyParchment);
        charDescText.alignment = TextAlignmentOptions.TopLeft;
        charDescText.textWrappingMode = TextWrappingModes.Normal;

        ApplyResponsiveLayout(true);
        rootPanel.SetActive(false);
    }

    private void ApplyResponsiveLayout(bool force)
    {
        if (!force && lastLayoutWidth == Screen.width && lastLayoutHeight == Screen.height) return;
        lastLayoutWidth = Screen.width;
        lastLayoutHeight = Screen.height;

        bool isLandscape = Screen.width > Screen.height * 1.05f;
        bool isMobileLandscape = isLandscape && (Application.isMobilePlatform || Screen.height < 900);

        if (canvasScaler != null)
        {
            if (!isLandscape)
            {
                // Mobile portrait size step (~520px reference) for comfortable >=44px tap targets & readable copy
                canvasScaler.referenceResolution = new Vector2(520f, 924f);
                canvasScaler.matchWidthOrHeight = 0.20f;
            }
            else if (isMobileLandscape)
            {
                canvasScaler.referenceResolution = new Vector2(1080f, 608f);
                canvasScaler.matchWidthOrHeight = 0.5f;
            }
            else
            {
                canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
                canvasScaler.matchWidthOrHeight = 0.5f;
            }
        }

        float portraitStageFloor = 0.40f;
        float landscapeSplitX = isMobileLandscape ? 0.56f : 0.58f;

        if (stageAreaRt != null)
        {
            stageAreaRt.anchorMin = isLandscape ? new Vector2(0f, 0f) : new Vector2(0f, portraitStageFloor);
            stageAreaRt.anchorMax = isLandscape ? new Vector2(landscapeSplitX, 1f) : new Vector2(1f, 1f);
            stageAreaRt.offsetMin = Vector2.zero;
            stageAreaRt.offsetMax = Vector2.zero;
        }

        if (drawerAreaRt != null)
        {
            drawerAreaRt.anchorMin = isLandscape ? new Vector2(landscapeSplitX, 0f) : new Vector2(0f, 0f);
            drawerAreaRt.anchorMax = isLandscape ? new Vector2(1f, 1f) : new Vector2(1f, portraitStageFloor);
            drawerAreaRt.offsetMin = Vector2.zero;
            drawerAreaRt.offsetMax = Vector2.zero;
        }

        bool compactStage = !isLandscape || isMobileLandscape;
        float barH = !isLandscape ? 68f : (isMobileLandscape ? 72f : 64f);
        float sidePad = !isLandscape ? 14f : (isMobileLandscape ? 16f : 28f);
        float topPad = !isLandscape ? 12f : (isMobileLandscape ? 12f : 24f);
        float bottomPad = !isLandscape ? 14f : (isMobileLandscape ? 14f : 24f);
        float btnH = !isLandscape ? 64f : (isMobileLandscape ? 68f : 56f);

        Canvas.ForceUpdateCanvases();
        float stageW = stageAreaRt != null && stageAreaRt.rect.width > 50f
            ? stageAreaRt.rect.width
            : (!isLandscape ? 500f : (isMobileLandscape ? 524f : 1113f));
        float maxCombinedHeaderW = Mathf.Max(240f, stageW - sidePad * 2f - 12f);
        float desiredTitleW = !isLandscape ? 204f : (isMobileLandscape ? 228f : 320f);
        float desiredClusterW = !isLandscape ? 252f : (isMobileLandscape ? 264f : 284f);
        if (desiredTitleW + desiredClusterW > maxCombinedHeaderW)
        {
            float ratio = maxCombinedHeaderW / (desiredTitleW + desiredClusterW);
            desiredTitleW = Mathf.Floor(desiredTitleW * ratio);
            desiredClusterW = Mathf.Floor(desiredClusterW * ratio);
        }

        if (titlePillRt != null)
        {
            titlePillRt.anchoredPosition = new Vector2(sidePad, -topPad);
            titlePillRt.sizeDelta = new Vector2(desiredTitleW, barH);
        }
        if (headerTitleText != null)
        {
            headerTitleText.fontSizeMax = !isLandscape ? 22f : (isMobileLandscape ? 23f : 28f);
        }

        float langW = !isLandscape ? 70f : (isMobileLandscape ? 74f : 78f);
        float closeW = !isLandscape ? 58f : (isMobileLandscape ? 64f : 68f);
        float clusterBtnH = !isLandscape ? 56f : (isMobileLandscape ? 60f : 48f);
        float clusterPad = !isLandscape ? 6f : 6f;
        float clusterGap = !isLandscape ? 10f : 10f;
        if (topRightClusterRt != null)
        {
            topRightClusterRt.anchoredPosition = new Vector2(-sidePad, -topPad);
            topRightClusterRt.sizeDelta = new Vector2(desiredClusterW, barH);
        }
        if (counterText != null)
        {
            counterText.fontSizeMax = compactStage ? 21f : 24f;
            RectTransform ctRt = counterText.GetComponent<RectTransform>();
            ctRt.offsetMin = new Vector2(8f, 2f);
            ctRt.offsetMax = new Vector2(-(clusterPad + closeW + clusterGap + langW + 6f), -2f);
        }
        if (langBtnRt != null)
        {
            langBtnRt.anchoredPosition = new Vector2(-(clusterPad + closeW + clusterGap), 0f);
            langBtnRt.sizeDelta = new Vector2(langW, clusterBtnH);
        }
        if (langBtnText != null) langBtnText.fontSizeMax = compactStage ? 20f : 22f;
        if (closeBtnRt != null)
        {
            closeBtnRt.anchoredPosition = new Vector2(-clusterPad, 0f);
            closeBtnRt.sizeDelta = new Vector2(closeW, clusterBtnH);
        }

        float modeW = !isLandscape ? 166f : (isMobileLandscape ? 176f : 214f);
        float soundW = !isLandscape ? 136f : (isMobileLandscape ? 142f : 166f);
        float resetW = !isLandscape ? 128f : (isMobileLandscape ? 132f : 156f);
        float actionGap = 10f;

        if (modeBtnRt != null)
        {
            modeBtnRt.anchoredPosition = new Vector2(sidePad, bottomPad);
            modeBtnRt.sizeDelta = new Vector2(modeW, btnH);
        }
        if (soundBtnRt != null)
        {
            soundBtnRt.anchoredPosition = new Vector2(sidePad + modeW + actionGap, bottomPad);
            soundBtnRt.sizeDelta = new Vector2(soundW, btnH);
        }
        if (resetBtnRt != null)
        {
            resetBtnRt.anchoredPosition = new Vector2(-sidePad, bottomPad);
            resetBtnRt.sizeDelta = new Vector2(resetW, btnH);
        }

        float actionFontMax = compactStage ? 21f : 21f;
        if (modeToggleText != null) modeToggleText.fontSizeMax = actionFontMax;
        if (soundBtnText != null) soundBtnText.fontSizeMax = actionFontMax;
        if (resetBtnText != null) resetBtnText.fontSizeMax = actionFontMax;

        if (dragHintRt != null)
        {
            dragHintRt.anchoredPosition = new Vector2(0f, bottomPad + btnH + 14f);
            dragHintRt.sizeDelta = new Vector2(!isLandscape ? 430f : (isMobileLandscape ? 420f : 456f), compactStage ? 44f : 42f);
        }
        if (dragHintText != null) dragHintText.fontSizeMax = compactStage ? 19f : 19f;
        if (loadingBadgeRt != null) loadingBadgeRt.sizeDelta = new Vector2(compactStage ? 320f : 340f, 68f);
        if (errorBadgeRt != null) errorBadgeRt.sizeDelta = new Vector2(compactStage ? 430f : 460f, 224f);
        if (lockedBadgeRt != null) lockedBadgeRt.sizeDelta = new Vector2(!isLandscape ? 360f : (isMobileLandscape ? 370f : 380f), compactStage ? 108f : 110f);

        // Drawer responsive rhythm so mobile portrait tabs + biography copy stay roomy & crisp
        float drawerSidePad = !isLandscape ? 22f : (isMobileLandscape ? 24f : 32f);
        if (charBarRt != null)
        {
            charBarRt.anchoredPosition = new Vector2(0f, compactStage ? -8f : -10f);
            charBarRt.sizeDelta = new Vector2(0f, compactStage ? 70f : 66f);
        }
        float arrowW = !isLandscape ? 64f : (isMobileLandscape ? 68f : 44f);
        float arrowH = !isLandscape ? 64f : (isMobileLandscape ? 68f : 62f);
        if (prevTabBtnRt != null) prevTabBtnRt.sizeDelta = new Vector2(arrowW, arrowH);
        if (nextTabBtnRt != null) nextTabBtnRt.sizeDelta = new Vector2(arrowW, arrowH);
        if (stripRt != null)
        {
            float arrowClear = compactStage ? arrowW + 6f : 50f;
            stripRt.offsetMin = new Vector2(arrowClear, 0f);
            stripRt.offsetMax = new Vector2(-arrowClear, 0f);
        }
        if (railRuleRt != null)
        {
            railRuleRt.anchoredPosition = new Vector2(0f, compactStage ? -78f : -83f);
            railRuleRt.sizeDelta = new Vector2(-drawerSidePad * 2f, 2f);
        }
        if (charTitleRt != null)
        {
            charTitleRt.anchoredPosition = new Vector2(0f, compactStage ? -94f : -106f);
            charTitleRt.sizeDelta = new Vector2(-drawerSidePad * 2f, compactStage ? 54f : 60f);
        }
        if (charTitleText != null)
        {
            charTitleText.fontSizeMax = !isLandscape ? 38f : (isMobileLandscape ? 38f : 46f);
        }
        if (descScrollRt != null)
        {
            descScrollRt.offsetMin = new Vector2(drawerSidePad, compactStage ? 16f : 20f);
            descScrollRt.offsetMax = new Vector2(-(drawerSidePad - 8f), compactStage ? -156f : -176f);
        }
        if (charDescText != null)
        {
            charDescText.fontSize = !isLandscape ? 25f : (isMobileLandscape ? 24f : 27f);
            charDescText.fontSizeMax = charDescText.fontSize;
            charDescText.fontSizeMin = 17f;
        }

        if (drawerBgImg != null)
        {
            drawerBgImg.sprite = solidSquareSprite;
            drawerBgImg.type = Image.Type.Simple;
            drawerBgImg.color = DrawerTeak;
        }

        if (drawerTopRuleRt != null)
        {
            drawerTopRuleRt.gameObject.SetActive(!isLandscape);
        }

        if (drawerLeftRuleRt != null)
        {
            drawerLeftRuleRt.gameObject.SetActive(isLandscape);
        }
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

    private GameObject CreateStageControl(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 pos, Vector2 size, Color fillColor, Color borderColor,
        UnityEngine.Events.UnityAction onClick, out Image bgImg, out Button btn)
    {
        GameObject go = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
        bgImg = go.AddComponent<Image>();
        bgImg.sprite = stagePillSprite;
        bgImg.type = Image.Type.Sliced;
        bgImg.color = fillColor;
        bgImg.raycastTarget = onClick != null;

        if (borderColor.a > 0.01f)
        {
            GameObject outlineGo = CreateRect("Border", go.transform, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Image outlineImg = outlineGo.AddComponent<Image>();
            outlineImg.sprite = stageOutlineSprite;
            outlineImg.type = Image.Type.Sliced;
            outlineImg.color = borderColor;
            outlineImg.raycastTarget = false;
        }

        btn = null;
        if (onClick != null)
        {
            btn = go.AddComponent<Button>();
            btn.targetGraphic = bgImg;
            btn.onClick.AddListener(onClick);
        }
        return go;
    }

    private static void ApplyButtonFeedback(Button btn, Color normalTint, Color hoverTint, Color pressedTint)
    {
        if (btn == null) return;
        ColorBlock cb = btn.colors;
        cb.normalColor = normalTint == Color.white || normalTint.a < 0.05f ? normalTint : Color.white;
        cb.highlightedColor = hoverTint == CloseHoverTint || hoverTint.a < 0.25f ? hoverTint : new Color(1.12f, 1.08f, 1.04f, 1f);
        cb.pressedColor = pressedTint == CloseHoverTint || pressedTint.a < 0.25f ? pressedTint : new Color(0.84f, 0.78f, 0.72f, 1f);
        cb.selectedColor = cb.highlightedColor;
        cb.disabledColor = new Color(0.60f, 0.58f, 0.55f, 0.55f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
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

    private static Sprite MakeSolidSprite()
    {
        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color[] pix = new Color[16];
        for (int i = 0; i < pix.Length; i++) pix[i] = Color.white;
        tex.SetPixels(pix);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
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
                bool isBorder = borderThickness > 0 && dist > r - borderThickness &&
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

    private static Sprite MakeRoundedOutlineSprite(int size, int radius, int thickness)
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
                float outerAlpha = Mathf.Clamp01(r - dist + 0.5f);
                bool onEdge = x < thickness || x >= size - thickness || y < thickness || y >= size - thickness || (dx > 0f && dy > 0f && dist > r - thickness);
                pix[y * size + x] = (outerAlpha > 0f && onEdge) ? new Color(1f, 1f, 1f, outerAlpha) : Color.clear;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        Vector4 slice = new Vector4(radius, radius, radius, radius);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, slice);
    }

    private static Sprite MakeTopRoundedDrawerSprite(int size, int radius, Color fill, Color topBrassRule, int ruleThickness)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Color[] pix = new Color[size * size];
        float r = radius;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Round only top corners; bottom remains flush rectangular edge
                float dx = x < r ? (r - x) : (x > size - 1 - r ? x - (size - 1 - r) : 0f);
                float dy = y > size - 1 - r ? y - (size - 1 - r) : 0f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float outerAlpha = dy > 0f ? Mathf.Clamp01(r - dist + 0.65f) : 1f;
                if (outerAlpha <= 0f)
                {
                    pix[y * size + x] = Color.clear;
                    continue;
                }

                bool isTopRule = y >= size - ruleThickness || (dy > 0f && dist > r - ruleThickness);
                Color c = isTopRule ? topBrassRule : fill;
                c.a *= outerAlpha;
                pix[y * size + x] = c;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        Vector4 slice = new Vector4(radius, 2, radius, radius + 2);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, slice);
    }

    private static Texture2D MakeKelirBackdropTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] pix = new Color[size * size];

        Color centerAmber = new Color(0.365f, 0.243f, 0.129f, 1f); // #5D3E21 warm blencong center
        Color midKelir = BlencongGlow;                              // #2B1F16
        Color edgeTeak = OuterTeak;                                 // #120D09

        for (int y = 0; y < size; y++)
        {
            float ny = (float)y / (size - 1);
            // Subtle woven cotton screen grain along horizontal warp threads
            float weave = Mathf.Sin(ny * size * 0.85f) * 0.008f;
            for (int x = 0; x < size; x++)
            {
                float nx = (float)x / (size - 1);
                float dx = (nx - 0.5f) * 1.15f;
                float dy = (ny - 0.54f) * 0.92f;
                float radial = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 0.55f);

                Color c = radial < 0.48f
                    ? Color.Lerp(centerAmber, midKelir, radial / 0.48f)
                    : Color.Lerp(midKelir, edgeTeak, Mathf.SmoothStep(0f, 1f, (radial - 0.48f) / 0.52f));

                c.r = Mathf.Clamp01(c.r + weave);
                c.g = Mathf.Clamp01(c.g + weave * 0.8f);
                c.b = Mathf.Clamp01(c.b + weave * 0.5f);
                pix[y * size + x] = c;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeCardIconTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Color[] pix = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool back = (x >= 20 && x <= 40 && y >= 14 && y <= 40) && (x <= 22 || x >= 38 || y <= 16 || y >= 38) && (x > 29 || y > 34);
                bool front = (x >= 8 && x <= 30 && y >= 8 && y <= 34) && (x <= 10 || x >= 28 || y <= 10 || y >= 32);
                pix[y * size + x] = (front || back) ? Color.white : Color.clear;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeSpeakerIconTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Color[] pix = new Color[size * size];
        float cy = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dy = Mathf.Abs(y - cy);
                bool body = x >= 8 && x <= 15 && dy <= 5f;
                bool cone = x > 15 && x <= 25 && dy <= 5f + (x - 15) * 0.9f;
                float dist = Mathf.Sqrt((x - 24f) * (x - 24f) + (y - cy) * (y - cy));
                bool wave1 = x >= 27 && Mathf.Abs(dist - 8.5f) <= 1.3f && dy <= 7f;
                bool wave2 = x >= 30 && Mathf.Abs(dist - 14.5f) <= 1.3f && dy <= 12f;
                pix[y * size + x] = (body || cone || wave1 || wave2) ? Color.white : Color.clear;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeResetIconTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Color[] pix = new Color[size * size];
        float cx = size * 0.5f;
        float cy = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                bool arc = Mathf.Abs(dist - 13f) <= 1.6f && (angle > 40f || angle < -10f);
                bool head = x >= 28 && x <= 37 && y >= 29 && y <= 38 && (Mathf.Abs(x - 33f) + Mathf.Abs(y - 34f) <= 5f);
                pix[y * size + x] = (arc || head) ? Color.white : Color.clear;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeCloseIconTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Color[] pix = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (x < 10 || x > size - 11 || y < 10 || y > size - 11)
                {
                    pix[y * size + x] = Color.clear;
                    continue;
                }
                float d1 = Mathf.Abs(x - y) * 0.7071f;
                float d2 = Mathf.Abs(x + y - (size - 1)) * 0.7071f;
                float d = Mathf.Min(d1, d2);
                float a = Mathf.Clamp01(2.2f - d);
                pix[y * size + x] = a > 0f ? new Color(1f, 1f, 1f, a) : Color.clear;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        return tex;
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
