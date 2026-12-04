using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Shared Kelir Dalang Stage visual tokens, cached anti-aliased SDF sprites,
/// and lightweight UI helpers used across Wayang AR UGUI overlays.
/// </summary>
public static class WayangKelirUI
{
    // DESIGN.md palette tokens
    public static readonly Color OuterTeak = new Color(0.071f, 0.051f, 0.035f, 0.96f);       // #120d09
    public static readonly Color DrawerTeak = new Color(0.078f, 0.059f, 0.043f, 0.96f);      // #140f0b
    public static readonly Color ControlSurface = new Color(0.094f, 0.071f, 0.047f, 0.94f);  // #18120c
    public static readonly Color BlencongGlow = new Color(0.169f, 0.122f, 0.086f, 0.96f);    // #2b1f16
    public static readonly Color BrassAccent = new Color(0.898f, 0.663f, 0.231f, 1.0f);      // #e5a93b
    public static readonly Color BrassHairline = new Color(0.620f, 0.471f, 0.220f, 0.92f);   // #9e7838
    public static readonly Color DividerRule = new Color(0.620f, 0.471f, 0.220f, 0.45f);
    public static readonly Color QuietRule = new Color(0.196f, 0.153f, 0.106f, 0.95f);       // #32271b
    public static readonly Color ParchmentIvory = new Color(0.969f, 0.937f, 0.886f, 1.0f);   // #f7efe2
    public static readonly Color BodyParchment = new Color(0.898f, 0.867f, 0.816f, 1.0f);    // #e5ddd0
    public static readonly Color MutedParchment = new Color(0.780f, 0.722f, 0.639f, 1.0f);   // #c7b8a3
    public static readonly Color CloseHover = new Color(0.478f, 0.141f, 0.118f, 0.96f);      // #7a241e
    public static readonly Color CrimsonEmber = new Color(0.710f, 0.220f, 0.165f, 1.0f);     // #b5382a
    public static readonly Color TrackTrough = new Color(0.047f, 0.031f, 0.024f, 0.98f);     // #0c0806
    public static readonly Color ReadySage = new Color(0.55f, 0.84f, 0.56f, 1.0f);
    public static readonly Color ScrimBackdrop = new Color(0.031f, 0.022f, 0.016f, 0.80f);

    private static Sprite s_PlateFill;
    private static Sprite s_PlateBorder;
    private static Sprite s_PillFill;
    private static Sprite s_PillBorder;
    private static Sprite s_BarFill;

    public static Sprite GetPlateFillSprite()
    {
        if (s_PlateFill == null)
            s_PlateFill = CreateRoundedPlateSprite(64, 12f, 1.5f, false);
        return s_PlateFill;
    }

    public static Sprite GetPlateBorderSprite()
    {
        if (s_PlateBorder == null)
            s_PlateBorder = CreateRoundedPlateSprite(64, 12f, 1.5f, true);
        return s_PlateBorder;
    }

    public static Sprite GetPillFillSprite()
    {
        if (s_PillFill == null)
            s_PillFill = CreateRoundedPlateSprite(64, 28f, 1.5f, false);
        return s_PillFill;
    }

    public static Sprite GetPillBorderSprite()
    {
        if (s_PillBorder == null)
            s_PillBorder = CreateRoundedPlateSprite(64, 28f, 1.5f, true);
        return s_PillBorder;
    }

    public static Sprite GetBarFillSprite()
    {
        if (s_BarFill == null)
            s_BarFill = CreateRoundedPlateSprite(32, 6f, 1f, false);
        return s_BarFill;
    }

    public static void EnsureEventSystem()
    {
        if (EventSystem.current != null || Object.FindAnyObjectByType<EventSystem>() != null) return;
        var esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        esGo.AddComponent<InputSystemUIInputModule>();
#else
        esGo.AddComponent<StandaloneInputModule>();
#endif
    }

    public static bool WasEscapePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) return true;
#endif
        return false;
    }

    public static GameObject CreateRect(
        string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    public static GameObject CreateFramedPlate(
        string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot,
        Vector2 pos, Vector2 size, Color fill, Color border,
        out Image fillImg, out Image borderImg, bool pillRadius = false)
    {
        var go = CreateRect(name, parent, aMin, aMax, pivot, pos, size);
        fillImg = go.AddComponent<Image>();
        fillImg.sprite = pillRadius ? GetPillFillSprite() : GetPlateFillSprite();
        fillImg.type = Image.Type.Sliced;
        fillImg.color = fill;
        fillImg.raycastTarget = false;

        var borderGo = CreateRect(name + "_Border", go.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        borderImg = borderGo.AddComponent<Image>();
        borderImg.sprite = pillRadius ? GetPillBorderSprite() : GetPlateBorderSprite();
        borderImg.type = Image.Type.Sliced;
        borderImg.color = border;
        borderImg.raycastTarget = false;
        var borderLe = borderGo.AddComponent<LayoutElement>();
        borderLe.ignoreLayout = true;
        return go;
    }

    public static Image CreateHorizontalRule(string name, Transform parent, Vector2 aMin, Vector2 aMax, float thickness, Color col)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, thickness);
        var img = go.AddComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
        return img;
    }

    public static void AttachTapFeedback(GameObject go)
    {
        if (go != null && go.GetComponent<TapPressFeedback>() == null)
            go.AddComponent<TapPressFeedback>();
    }

    private static float SdRoundedBox(float x, float y, float halfW, float halfH, float radius)
    {
        float qx = Mathf.Abs(x) - halfW + radius;
        float qy = Mathf.Abs(y) - halfH + radius;
        return Mathf.Min(Mathf.Max(qx, qy), 0f) +
               Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) - radius;
    }

    public static Sprite CreateRoundedPlateSprite(int size, float radius, float borderWidth, bool borderOnly)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pix = new Color[size * size];
        float c = (size - 1) * 0.5f;
        float half = size * 0.5f - 1f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = SdRoundedBox(x - c, y - c, half, half, radius);
                float alpha;
                if (borderOnly)
                {
                    float outerA = Mathf.Clamp01(0.65f - d);
                    float innerA = Mathf.Clamp01(0.65f - (d + borderWidth));
                    alpha = Mathf.Clamp01(outerA - innerA);
                }
                else
                {
                    alpha = Mathf.Clamp01(0.65f - d);
                }
                pix[y * size + x] = alpha > 0f ? new Color(1f, 1f, 1f, alpha) : Color.clear;
            }
        }
        tex.SetPixels(pix);
        tex.Apply(false, true);
        int slice = Mathf.Min(Mathf.CeilToInt(radius + 2f), size / 2 - 1);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(slice, slice, slice, slice));
    }

    private sealed class TapPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private bool isPressed = false;
        private float currentScale = 1f;

        private void OnDisable()
        {
            isPressed = false;
            currentScale = 1f;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            float target = isPressed ? 0.94f : 1f;
            if (Mathf.Abs(currentScale - target) > 0.001f)
            {
                currentScale = Mathf.Lerp(currentScale, target, Mathf.Clamp01(Time.unscaledDeltaTime * 18f));
                transform.localScale = Vector3.one * currentScale;
            }
        }

        public void OnPointerDown(PointerEventData eventData) => isPressed = true;
        public void OnPointerUp(PointerEventData eventData) => isPressed = false;
        public void OnPointerExit(PointerEventData eventData) => isPressed = false;
    }
}
