using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// World-space floating speech bubble that displays authentic relationship dialogue
/// above interacting Wayang characters (respecting active Indonesian, English, and Javanese languages).
/// </summary>
public class WayangSpeechBubble : MonoBehaviour
{
    private Canvas worldCanvas;
    private RectTransform bubbleRect;
    private Image bubbleBg;
    private TextMeshProUGUI bubbleText;
    private CanvasGroup canvasGroup;

    private string idText = "";
    private string enText = "";
    private string jvText = "";

    private float visibleTimer = 0f;
    private float targetAlpha = 0f;
    private Transform characterTf;
    private Renderer[] puppetRenderers;
    private float smoothedLocalY = 2.35f;
    private static Sprite s_BubbleSprite;

    private void Awake()
    {
        characterTf = transform;
        CachePuppetRenderers();
        BuildBubbleUI();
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

        float maxWorldY = float.MinValue;
        bool found = false;
        if (puppetRenderers != null)
        {
            for (int i = 0; i < puppetRenderers.Length; i++)
            {
                Renderer r = puppetRenderers[i];
                if (r == null || !r.enabled) continue;
                if (r.bounds.max.y > maxWorldY)
                {
                    maxWorldY = r.bounds.max.y;
                    found = true;
                }
            }
        }

        if (!found) return 2.35f;

        Vector3 topWorld = new Vector3(transform.position.x, maxWorldY, transform.position.z);
        float localTopY = transform.InverseTransformPoint(topWorld).y;
        return Mathf.Clamp(localTopY + 0.36f, 1.8f, 3.2f);
    }

    private void BuildBubbleUI()
    {
        GameObject canvasGo = new GameObject("SpeechBubbleCanvas");
        canvasGo.transform.SetParent(transform, false);
        smoothedLocalY = ComputeHeadTopLocalY();
        canvasGo.transform.localPosition = new Vector3(0f, smoothedLocalY, 0f); // Float cleanly above Wayang crown
        canvasGo.transform.localScale = Vector3.one * 0.0016f; // Scale down for world space

        worldCanvas = canvasGo.AddComponent<Canvas>();
        worldCanvas.renderMode = RenderMode.WorldSpace;
        worldCanvas.sortingOrder = 50;

        canvasGroup = canvasGo.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;

        // Bubble Background Image
        GameObject bgGo = new GameObject("BubbleBg");
        bgGo.transform.SetParent(canvasGo.transform, false);
        bubbleRect = bgGo.AddComponent<RectTransform>();
        bubbleRect.sizeDelta = new Vector2(340f, 85f);

        bubbleBg = bgGo.AddComponent<Image>();
        bubbleBg.type = Image.Type.Sliced;
        bubbleBg.color = new Color(0.08f, 0.06f, 0.04f, 0.90f);
        bubbleBg.sprite = GetBubbleSprite();

        // Dialogue Text
        GameObject txtGo = new GameObject("BubbleText");
        txtGo.transform.SetParent(bgGo.transform, false);
        RectTransform txtRt = txtGo.AddComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(16f, 10f);
        txtRt.offsetMax = new Vector2(-16f, -10f);

        bubbleText = txtGo.AddComponent<TextMeshProUGUI>();
        bubbleText.text = "";
        bubbleText.fontSize = 24f;
        bubbleText.fontStyle = FontStyles.Bold;
        bubbleText.color = new Color(0.96f, 0.88f, 0.65f, 1f); // Antique Gold
        bubbleText.alignment = TextAlignmentOptions.Center;
        bubbleText.textWrappingMode = TextWrappingModes.Normal;
    }

    public void ShowDialogue(string id, string en, string jv, float duration = 4.0f)
    {
        idText = id;
        enText = en;
        jvText = jv;
        visibleTimer = duration;
        targetAlpha = 1f;
        UpdateLocalizedText();
    }

    public void HideDialogue()
    {
        visibleTimer = 0f;
        targetAlpha = 0f;
    }

    private void UpdateLocalizedText()
    {
        if (bubbleText == null) return;
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        string text = lang == 1 ? enText : (lang == 2 ? jvText : idText);
        bubbleText.text = text;

        // Auto size width to content
        float preferredWidth = Mathf.Clamp(bubbleText.preferredWidth + 40f, 180f, 420f);
        float preferredHeight = Mathf.Clamp(bubbleText.preferredHeight + 24f, 70f, 120f);
        bubbleRect.sizeDelta = new Vector2(preferredWidth, preferredHeight);
    }

    private void LateUpdate()
    {
        if (worldCanvas == null || canvasGroup == null) return;

        // Keep bubble floating cleanly above the puppet's crown
        float targetLocalY = ComputeHeadTopLocalY();
        smoothedLocalY = Mathf.Lerp(smoothedLocalY, targetLocalY, Time.deltaTime * 8f);
        worldCanvas.transform.localPosition = new Vector3(0f, smoothedLocalY, 0f);

        // Always face Main Camera billboard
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
        UpdateLocalizedText();
    }

    private static Sprite GetBubbleSprite()
    {
        if (s_BubbleSprite != null) return s_BubbleSprite;
        int w = 64, h = 64, r = 16, b = 2;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color borderCol = new Color(0.85f, 0.68f, 0.35f, 0.95f);
        Color fillCol = new Color(0.12f, 0.08f, 0.05f, 0.92f);
        Color[] pix = new Color[w * h];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float cx = Mathf.Clamp(x, r, w - r - 1);
                float cy = Mathf.Clamp(y, r, h - r - 1);
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                if (d > r) pix[y * w + x] = Color.clear;
                else if (d > r - b) pix[y * w + x] = borderCol;
                else pix[y * w + x] = fillCol;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        s_BubbleSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        return s_BubbleSprite;
    }
}
