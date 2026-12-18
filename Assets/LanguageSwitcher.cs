using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Toggles description and title between three languages (Indonesian, English, and Aksara Jawa) when clicked or tapped in 3D.
/// The 3D button label always reflects the currently active language.
/// </summary>
public class LanguageSwitcher : MonoBehaviour
{
    [System.Serializable]
    public struct LanguagePreset
    {
        public string languageName;       // e.g., "Indonesian", "English", "Aksara Jawa"
        public TMP_FontAsset fontAsset;   // Font to apply to title and description
        
        [TextArea(3, 8)]
        public string descriptionText;
        public string titleText;
        public string buttonText;
    }

    [Header("Target Text Components")]
    public TextMeshPro descriptionTextMesh;
    public TextMeshPro titleTextMesh;
    public TextMeshPro buttonText;

    [Header("Fonts")]
    public TMP_FontAsset language1Font; // Indonesian (Latin)
    public TMP_FontAsset language2Font; // Aksara Jawa (Noto Sans Javanese)
    public TMP_FontAsset language3Font; // English (Latin)

    [Header("Language 1 (Primary / Indonesian)")]
    [TextArea(3, 8)]
    public string language1Text;
    public string language1Title;

    [Header("Language 2 (Secondary / Aksara Jawa)")]
    [TextArea(3, 8)]
    public string language2Text;
    public string language2Title;

    [Header("Language 3 (Tertiary / English)")]
    [TextArea(3, 8)]
    public string language3Text;
    public string language3Title;

    [Header("Button Text")]
    public TextMeshPro buttonTextMesh;
    public string buttonTextLang1 = "English";
    public string buttonTextLang2 = "Aksara Jawa";
    public string buttonTextLang3 = "Bahasa Indonesia";

    [Header("State")]
    public int currentLanguageIndex = 0; // 0 = Indonesian, 1 = English, 2 = Aksara Jawa

    public static int GlobalLanguageIndex { get; private set; } = 0;
    public static event System.Action<int> OnGlobalLanguageChanged;

    public static void SetGlobalLanguage(int index)
    {
        GlobalLanguageIndex = (index % 3 + 3) % 3;
        OnGlobalLanguageChanged?.Invoke(GlobalLanguageIndex);

        var allSwitchers = Object.FindObjectsByType<LanguageSwitcher>(FindObjectsInactive.Include);
        for (int i = 0; i < allSwitchers.Length; i++)
        {
            if (allSwitchers[i] != null)
            {
                allSwitchers[i].ApplyLanguage(GlobalLanguageIndex);
            }
        }
    }

    public bool isLanguage2 => currentLanguageIndex == 2; // Aksara Jawa active

    private Camera cachedCamera;
    private Renderer[] cachedRenderers;
    private bool hasCachedRenderers = false;
    private static readonly RaycastHit[] s_RaycastHits = new RaycastHit[16];

    private bool IsVisible()
    {
        if (!hasCachedRenderers)
        {
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            if (cachedRenderers != null && cachedRenderers.Length > 0)
            {
                hasCachedRenderers = true;
            }
        }
        if (cachedRenderers == null || cachedRenderers.Length == 0) return true;

        bool anyAlive = false;
        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            Renderer r = cachedRenderers[i];
            if (r == null) continue;
            anyAlive = true;
            if (r.enabled && r.gameObject.activeInHierarchy) return true;
        }
        if (!anyAlive)
        {
            hasCachedRenderers = false;
            return true;
        }
        return false;
    }
    private TMP_FontAsset originalTitleFont;
    private TMP_FontAsset originalDescFont;
    private TMP_FontAsset originalButtonFont;

    void Awake()
    {
        if (titleTextMesh != null) originalTitleFont = titleTextMesh.font;
        if (descriptionTextMesh != null) originalDescFont = descriptionTextMesh.font;
        TextMeshPro activeBtn = buttonTextMesh != null ? buttonTextMesh : buttonText;
        if (activeBtn != null) originalButtonFont = activeBtn.font;

        if (language1Font == null)
        {
            language1Font = originalDescFont != null ? originalDescFont : originalTitleFont;
        }

        // Auto-capture initial text from target components if not pre-assigned
        if (descriptionTextMesh != null && string.IsNullOrEmpty(language1Text))
        {
            language1Text = descriptionTextMesh.text;
        }
        if (titleTextMesh != null && string.IsNullOrEmpty(language1Title))
        {
            language1Title = titleTextMesh.text;
        }
    }

    void Start()
    {
        // Also wire UI Button click if present
        var btn = GetComponent<UnityEngine.UI.Button>();
        if (btn != null)
        {
            btn.onClick.AddListener(ToggleLanguage);
        }

        UpdateCamera();
        ApplyLanguage(GlobalLanguageIndex);
    }

    void OnEnable()
    {
        OnGlobalLanguageChanged -= HandleGlobalLanguageChanged;
        OnGlobalLanguageChanged += HandleGlobalLanguageChanged;
        ApplyLanguage(GlobalLanguageIndex);
    }

    void OnDestroy()
    {
        OnGlobalLanguageChanged -= HandleGlobalLanguageChanged;
        var btn = GetComponent<UnityEngine.UI.Button>();
        if (btn != null)
        {
            btn.onClick.RemoveListener(ToggleLanguage);
        }
    }

    private void HandleGlobalLanguageChanged(int newIndex)
    {
        ApplyLanguage(newIndex);
    }

    private void UpdateCamera()
    {
        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
        {
            cachedCamera = Camera.main;
            if (cachedCamera == null)
            {
                cachedCamera = Object.FindAnyObjectByType<Camera>();
            }
        }
    }

    void Update()
    {
        if (StartupAssetDownloader.IsModalActive || ARGuidanceHUD.IsScreenshotPreviewActive || !IsVisible()) return;

#if ENABLE_INPUT_SYSTEM
        bool pressed = false;
        Vector2 tapPosition = Vector2.zero;

        if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
        {
            pressed = true;
            tapPosition = Pointer.current.position.ReadValue();
        }
        else if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            pressed = true;
            tapPosition = Touchscreen.current.primaryTouch.position.ReadValue();
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            pressed = true;
            tapPosition = Mouse.current.position.ReadValue();
        }

        if (pressed)
        {
            CheckRaycastHit(tapPosition);
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0))
        {
            CheckRaycastHit(Input.mousePosition);
        }
#endif
    }

    private static bool IsPointerOverUI()
    {
        if (EventSystem.current == null) return false;
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
        {
            int touchId = Touchscreen.current.primaryTouch.touchId.ReadValue();
            if (EventSystem.current.IsPointerOverGameObject(touchId)) return true;
        }
        if (Pointer.current != null && EventSystem.current.IsPointerOverGameObject(Pointer.current.deviceId))
        {
            return true;
        }
        return EventSystem.current.IsPointerOverGameObject();
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.touchCount > 0)
        {
            return EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
        }
        return EventSystem.current.IsPointerOverGameObject(-1);
#else
        return EventSystem.current.IsPointerOverGameObject();
#endif
    }

    private void CheckRaycastHit(Vector2 screenPoint)
    {
        if (!IsVisible() || IsPointerOverUI()) return;

        UpdateCamera();
        if (cachedCamera == null) return;

        Ray ray = cachedCamera.ScreenPointToRay(screenPoint);
        int hitCount = Physics.RaycastNonAlloc(ray, s_RaycastHits, 50f);
        if (hitCount <= 0) return;

        // In-place insertion sort by distance to avoid GC allocation
        for (int i = 1; i < hitCount; i++)
        {
            RaycastHit key = s_RaycastHits[i];
            int j = i - 1;
            while (j >= 0 && s_RaycastHits[j].distance > key.distance)
            {
                s_RaycastHits[j + 1] = s_RaycastHits[j];
                j--;
            }
            s_RaycastHits[j + 1] = key;
        }

        for (int i = 0; i < hitCount; i++)
        {
            if (s_RaycastHits[i].transform == transform || s_RaycastHits[i].transform.IsChildOf(transform))
            {
                ToggleLanguage();
                break;
            }
        }
    }

    public void ToggleLanguage()
    {
        TriggerButtonFeedback();
        SetGlobalLanguage((GlobalLanguageIndex + 1) % 3);
    }

    private Coroutine pressCoroutine;
    private Vector3 initialButtonScale;
    private bool hasInitialButtonScale = false;

    private void EnsureInitialScale()
    {
        if (!hasInitialButtonScale)
        {
            initialButtonScale = transform.localScale;
            hasInitialButtonScale = true;
        }
    }

    void OnDisable()
    {
        OnGlobalLanguageChanged -= HandleGlobalLanguageChanged;
        if (hasInitialButtonScale)
        {
            transform.localScale = initialButtonScale;
        }
        pressCoroutine = null;
    }

    private void TriggerButtonFeedback()
    {
        EnsureInitialScale();

        // 1. Audio feedback — play the wood knock click on language switch
        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayButtonClick();
        }

        // 2. Mobile haptic feedback
#if UNITY_ANDROID || UNITY_IOS
        try
        {
            Handheld.Vibrate();
        }
        catch {}
#endif

        // 3. Tactile 3D spring depression animation
        if (gameObject.activeInHierarchy)
        {
            if (pressCoroutine != null)
            {
                StopCoroutine(pressCoroutine);
            }
            pressCoroutine = StartCoroutine(AnimateButtonPress());
        }
    }

    private System.Collections.IEnumerator AnimateButtonPress()
    {
        EnsureInitialScale();
        float elapsed = 0f;
        float duration = 0.14f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float squash = 1f - 0.12f * Mathf.Sin(t * Mathf.PI);
            transform.localScale = initialButtonScale * squash;
            yield return null;
        }

        transform.localScale = initialButtonScale;
        pressCoroutine = null;
    }

    public void ApplyLanguage(int index)
    {
        currentLanguageIndex = index;
        TMP_FontAsset targetFont = null;
        string targetTitle = "";
        string targetDesc = "";
        string targetBtn = "";

        switch (currentLanguageIndex)
        {
            case 0: // Indonesian (Latin)
                targetFont = language1Font != null ? language1Font : originalDescFont;
                targetTitle = language1Title;
                targetDesc = language1Text;
                targetBtn = "Bahasa Indonesia";
                break;

            case 1: // English (Latin)
                targetFont = language3Font != null ? language3Font : (language1Font != null ? language1Font : originalDescFont);
                targetTitle = language3Title;
                targetDesc = language3Text;
                targetBtn = "English";
                break;

            case 2: // Aksara Jawa (Noto Sans Javanese)
                targetFont = language2Font != null ? language2Font : originalDescFont;
                targetTitle = language2Title;
                targetDesc = language2Text;
                targetBtn = "Aksara Jawa";
                break;
        }

        if (descriptionTextMesh != null)
        {
            if (targetFont != null && descriptionTextMesh.font != targetFont)
            {
                descriptionTextMesh.font = targetFont;
            }
            if (descriptionTextMesh.text != targetDesc)
            {
                descriptionTextMesh.text = targetDesc;
            }
        }

        if (titleTextMesh != null)
        {
            if (targetFont != null && titleTextMesh.font != targetFont)
            {
                titleTextMesh.font = targetFont;
            }
            if (titleTextMesh.text != targetTitle)
            {
                titleTextMesh.text = targetTitle;
            }
        }

        TextMeshPro activeBtnText = buttonTextMesh != null ? buttonTextMesh : buttonText;
        if (activeBtnText != null)
        {
            // Keep button in legible Latin font
            TMP_FontAsset btnFont = originalButtonFont != null ? originalButtonFont : language1Font;
            if (btnFont != null && activeBtnText.font != btnFont)
            {
                activeBtnText.font = btnFont;
            }

            if (!string.IsNullOrEmpty(targetBtn) && activeBtnText.text != targetBtn)
            {
                activeBtnText.text = targetBtn;
            }
        }
    }
}
