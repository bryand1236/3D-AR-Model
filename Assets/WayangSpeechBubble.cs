using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// World-space floating speech bubble aligned to the Kelir Dalang Stage palette.
/// Avoids per-frame text/layout rebuilds and disables its Canvas when faded out.
/// </summary>
public class WayangSpeechBubble : MonoBehaviour
{
    private Canvas worldCanvas;
    private RectTransform bubbleRect;
    private TextMeshProUGUI bubbleText;
    private CanvasGroup canvasGroup;

    private string idText = "";
    private string enText = "";
    private string jvText = "";
    private int lastAppliedLang = -1;
    private string lastAppliedText = null;

    private float visibleTimer = 0f;
    private float targetAlpha = 0f;
    private Renderer[] puppetRenderers;
    private float smoothedLocalY = 2.35f;

    private void Awake()
    {
        CachePuppetRenderers();
        BuildBubbleUI();
    }

    private void OnEnable()
    {
        LanguageSwitcher.OnGlobalLanguageChanged += HandleLanguageChanged;
    }

    private void OnDisable()
    {
        LanguageSwitcher.OnGlobalLanguageChanged -= HandleLanguageChanged;
    }

    private void HandleLanguageChanged(int _)
    {
        if (worldCanvas != null && worldCanvas.enabled)
        {
            UpdateLocalizedText(force: true);
        }
        else
        {
            lastAppliedLang = -1;
        }
    }

    private void CachePuppetRenderers()
    {
        puppetRenderers = GetComponentsInChildren<Renderer>(true);
    }

    private float ComputeHeadTopLocalY()
    {
        if (puppetRenderers == null || puppetRenderers.Length == 0)
        {
            CachePuppetRenderers();
        }

        Vector3 up = transform.up;
        float maxAlongUp = float.MinValue;
        bool found = false;
        if (puppetRenderers != null)
        {
            for (int i = 0; i < puppetRenderers.Length; i++)
            {
                Renderer r = puppetRenderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                Vector3 delta = b.center - transform.position;
                float topAlongUp = Vector3.Dot(delta, up)
                    + Mathf.Abs(up.x) * b.extents.x
                    + Mathf.Abs(up.y) * b.extents.y
                    + Mathf.Abs(up.z) * b.extents.z;
                if (topAlongUp > maxAlongUp)
                {
                    maxAlongUp = topAlongUp;
                    found = true;
                }
            }
        }

        if (!found) return 2.35f;

        float scaleY = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
        float localTopY = maxAlongUp / scaleY;
        return Mathf.Clamp(localTopY + 0.36f, 1.8f, 3.2f);
    }

    private void BuildBubbleUI()
    {
        GameObject canvasGo = new GameObject("SpeechBubbleCanvas");
        canvasGo.transform.SetParent(transform, false);
        smoothedLocalY = ComputeHeadTopLocalY();
        canvasGo.transform.localPosition = new Vector3(0f, smoothedLocalY, 0f);
        float parentScaleY = Mathf.Abs(transform.localScale.y);
        canvasGo.transform.localScale = Vector3.one * (0.0016f / (parentScaleY > 0.001f ? parentScaleY : 1f));

        worldCanvas = canvasGo.AddComponent<Canvas>();
        worldCanvas.renderMode = RenderMode.WorldSpace;
        worldCanvas.sortingOrder = 50;
        worldCanvas.enabled = false;

        canvasGroup = canvasGo.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;

        GameObject bgGo = WayangKelirUI.CreateFramedPlate(
            "BubbleBg", canvasGo.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(340f, 85f),
            WayangKelirUI.DrawerTeak, WayangKelirUI.BrassHairline,
            out _, out _);
        bubbleRect = bgGo.GetComponent<RectTransform>();

        GameObject txtGo = new GameObject("BubbleText");
        txtGo.transform.SetParent(bgGo.transform, false);
        RectTransform txtRt = txtGo.AddComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(18f, 10f);
        txtRt.offsetMax = new Vector2(-18f, -10f);

        bubbleText = txtGo.AddComponent<TextMeshProUGUI>();
        bubbleText.text = "";
        bubbleText.fontSize = 24f;
        bubbleText.enableAutoSizing = true;
        bubbleText.fontSizeMin = 16f;
        bubbleText.fontSizeMax = 24f;
        bubbleText.fontStyle = FontStyles.Bold;
        bubbleText.color = WayangKelirUI.ParchmentIvory;
        bubbleText.alignment = TextAlignmentOptions.Center;
        bubbleText.textWrappingMode = TextWrappingModes.Normal;
        bubbleText.raycastTarget = false;
    }

    public void ShowDialogue(string id, string en, string jv, float duration = 4.0f)
    {
        idText = id ?? "";
        enText = en ?? "";
        jvText = jv ?? "";
        visibleTimer = duration;
        targetAlpha = 1f;
        if (worldCanvas != null && !worldCanvas.enabled) worldCanvas.enabled = true;
        UpdateLocalizedText(force: true);
    }

    public void HideDialogue()
    {
        visibleTimer = 0f;
        targetAlpha = 0f;
    }

    private void UpdateLocalizedText(bool force = false)
    {
        if (bubbleText == null) return;
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        string text = lang == 1 ? enText : (lang == 2 ? jvText : idText);
        if (!force && lang == lastAppliedLang && text == lastAppliedText) return;

        lastAppliedLang = lang;
        lastAppliedText = text;
        bubbleText.text = text;

        Vector2 unwrapped = bubbleText.GetPreferredValues(text, Mathf.Infinity, 0f);
        float preferredWidth = Mathf.Clamp(unwrapped.x + 44f, 180f, 430f);
        float innerWidth = Mathf.Max(40f, preferredWidth - 36f);
        Vector2 wrapped = bubbleText.GetPreferredValues(text, innerWidth, 0f);
        float preferredHeight = Mathf.Clamp(wrapped.y + 26f, 70f, 128f);
        bubbleRect.sizeDelta = new Vector2(preferredWidth, preferredHeight);
        bubbleText.ForceMeshUpdate();
    }

    private void LateUpdate()
    {
        if (worldCanvas == null || canvasGroup == null) return;

        if (targetAlpha <= 0f && canvasGroup.alpha <= 0.001f)
        {
            if (worldCanvas.enabled) worldCanvas.enabled = false;
            return;
        }

        if (!worldCanvas.enabled) worldCanvas.enabled = true;

        float targetLocalY = ComputeHeadTopLocalY();
        float nextLocalY = Mathf.Lerp(smoothedLocalY, targetLocalY, Time.deltaTime * 8f);
        if (Mathf.Abs(nextLocalY - smoothedLocalY) > 0.004f)
        {
            smoothedLocalY = nextLocalY;
            worldCanvas.transform.localPosition = new Vector3(0f, smoothedLocalY, 0f);
        }

        float parentScaleY = Mathf.Abs(transform.localScale.y);
        if (parentScaleY > 0.001f)
        {
            worldCanvas.transform.localScale = Vector3.one * (0.0016f / parentScaleY);
        }

        Transform cam = FaceCamera.MainCameraTransform;
        if (cam == null && Camera.main != null) cam = Camera.main.transform;
        if (cam != null)
        {
            worldCanvas.transform.rotation = cam.rotation;
        }

        if (visibleTimer > 0f)
        {
            visibleTimer -= Time.deltaTime;
            if (visibleTimer <= 0f)
            {
                targetAlpha = 0f;
            }
        }

        canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, Time.deltaTime * 5f);
        if (targetAlpha <= 0f && canvasGroup.alpha <= 0.001f)
        {
            canvasGroup.alpha = 0f;
            worldCanvas.enabled = false;
        }
    }
}
