using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Unified overlay for 2-card Wayang interactions over the live AR camera:
/// 1. Interactive [Fight] and [Dance] action buttons when 2 cards are scanned.
/// 2. Real-camera pre-fight challenge & acceptance cutscene (letterbox bars, VS banner, clash callout).
/// 3. Live dual HP bars during combat and Winner/Loser result banner upon KO.
/// </summary>
public class WayangDuelCutsceneOverlay : MonoBehaviour
{
    private static WayangDuelCutsceneOverlay instance;

    public static WayangDuelCutsceneOverlay Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Object.FindAnyObjectByType<WayangDuelCutsceneOverlay>();
                if (instance == null)
                {
                    var go = new GameObject("WayangDuelCutsceneOverlay");
                    instance = go.AddComponent<WayangDuelCutsceneOverlay>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    private Canvas canvas;

    // Cutscene visuals (non-blocking)
    private CanvasGroup cutsceneGroup;
    private RectTransform topBarRt;
    private RectTransform bottomBarRt;
    private TMP_Text headerTitleText;
    private TMP_Text headerSubText;
    private RectTransform clashBadgeRt;
    private CanvasGroup clashBadgeGroup;
    private TMP_Text clashBadgeText;

    // Live Duel HP Bars (non-blocking)
    private GameObject duelHpGo;
    private TMP_Text leftNameText;
    private TMP_Text rightNameText;
    private Image leftHpFill;
    private Image rightHpFill;
    private float smoothLeftHp = 1f;
    private float smoothRightHp = 1f;

    // Winner Banner (non-blocking)
    private GameObject resultBannerGo;
    private TMP_Text resultTitleText;
    private TMP_Text resultSubText;

    // Interactive Pair Action Buttons ([Fight] / [Dance])
    private GameObject actionBarGo;
    private CanvasGroup actionBarGroup;
    private Image fightBtnBg;
    private TMP_Text fightBtnText;
    private Image danceBtnBg;
    private TMP_Text danceBtnText;

    private static Sprite s_PillSprite;
    private static Sprite s_BarFillSprite;
    private float letterboxAmount = 0f;
    private float targetLetterbox = 0f;
    private float clashPopTimer = 0f;
    private bool clashShownThisCutscene = false;

    private static readonly Color TeakFill = new Color(0.10f, 0.06f, 0.04f, 0.92f);
    private static readonly Color FightFill = new Color(0.45f, 0.10f, 0.07f, 0.94f);
    private static readonly Color DanceFill = new Color(0.16f, 0.24f, 0.12f, 0.94f);
    private static readonly Color DanceActiveFill = new Color(0.24f, 0.38f, 0.15f, 0.98f);
    private static readonly Color GoldAccent = new Color(1.00f, 0.80f, 0.28f, 1.0f);
    private static readonly Color CrimsonAccent = new Color(0.88f, 0.22f, 0.14f, 1.0f);
    private static readonly Color HpCrimson = new Color(0.90f, 0.20f, 0.16f, 1f);
    private static readonly Color HpGold = new Color(0.98f, 0.75f, 0.22f, 1f);
    private static readonly Color IvoryText = new Color(0.98f, 0.94f, 0.86f, 1.0f);

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        EnsureEventSystem();
        BuildUI();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        esGo.AddComponent<InputSystemUIInputModule>();
#else
        esGo.AddComponent<StandaloneInputModule>();
#endif
    }

    private void BuildUI()
    {
        var canvasGo = new GameObject("DuelCutsceneCanvas");
        canvasGo.transform.SetParent(transform, false);

        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // 1. Cutscene visuals container (non-blocking)
        var cutGo = CreateRect("CutsceneLayer", canvasGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        cutsceneGroup = cutGo.AddComponent<CanvasGroup>();
        cutsceneGroup.alpha = 0f;
        cutsceneGroup.blocksRaycasts = false;
        cutsceneGroup.interactable = false;

        topBarRt = CreateBar("TopLetterbox", cutGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
        bottomBarRt = CreateBar("BottomLetterbox", cutGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));

        Transform cutSafeArea = SafeAreaFitter.CreateSafeAreaContainer(cutGo.transform, "CutsceneSafeArea");
        var pillGo = CreateSlicedBox("MatchupBanner", cutSafeArea, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(560f, 96f), Color.white, out _);
        headerTitleText = CreateText("Title", pillGo.transform, "", 30f, GoldAccent, new Vector2(0f, 0.42f), new Vector2(1f, 0.94f));
        headerSubText = CreateText("Subtitle", pillGo.transform, "", 20f, IvoryText, new Vector2(0f, 0.06f), new Vector2(1f, 0.45f));

        var clashGo = CreateSlicedBox("ClashCallout", cutSafeArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 116f), CrimsonAccent, out _);
        clashBadgeRt = clashGo.GetComponent<RectTransform>();
        clashBadgeGroup = clashGo.AddComponent<CanvasGroup>();
        clashBadgeGroup.alpha = 0f;
        clashBadgeGroup.blocksRaycasts = false;
        clashBadgeText = CreateText("ClashText", clashGo.transform, "", 46f, GoldAccent, Vector2.zero, Vector2.one);

        Transform hudSafeArea = SafeAreaFitter.CreateSafeAreaContainer(canvasGo.transform, "DuelHudSafeArea");

        // 2. Duel HP Bars (top center, below top HUD icons)
        duelHpGo = CreateRect("DuelHpHud", hudSafeArea, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -195f), new Vector2(920f, 110f));
        var hpBg = duelHpGo.AddComponent<Image>();
        hpBg.sprite = GetPillSprite();
        hpBg.type = Image.Type.Sliced;
        hpBg.color = Color.white;
        hpBg.raycastTarget = false;

        leftNameText = CreateText("LeftName", duelHpGo.transform, "ARJUNA", 26f, GoldAccent, new Vector2(0.03f, 0.52f), new Vector2(0.43f, 0.92f));
        leftNameText.alignment = TextAlignmentOptions.Left;
        rightNameText = CreateText("RightName", duelHpGo.transform, "RAHWANA", 26f, GoldAccent, new Vector2(0.57f, 0.52f), new Vector2(0.97f, 0.92f));
        rightNameText.alignment = TextAlignmentOptions.Right;
        var vsTxt = CreateText("VsLabel", duelHpGo.transform, "VS", 26f, CrimsonAccent, new Vector2(0.44f, 0.12f), new Vector2(0.56f, 0.90f));
        vsTxt.fontStyle = FontStyles.Bold;

        leftHpFill = CreateHpBar("LeftHpBar", duelHpGo.transform, new Vector2(0.03f, 0.16f), new Vector2(0.43f, 0.46f), Image.OriginHorizontal.Right, HpGold);
        rightHpFill = CreateHpBar("RightHpBar", duelHpGo.transform, new Vector2(0.57f, 0.16f), new Vector2(0.97f, 0.46f), Image.OriginHorizontal.Left, HpCrimson);
        duelHpGo.SetActive(false);

        // 3. Winner / Result Banner
        resultBannerGo = CreateSlicedBox("ResultBanner", hudSafeArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(680f, 148f), Color.white, out _);
        resultTitleText = CreateText("ResultTitle", resultBannerGo.transform, "", 38f, GoldAccent, new Vector2(0f, 0.44f), new Vector2(1f, 0.92f));
        resultSubText = CreateText("ResultSub", resultBannerGo.transform, "", 24f, IvoryText, new Vector2(0f, 0.08f), new Vector2(1f, 0.46f));
        resultBannerGo.SetActive(false);

        // 4. Interactive Pair Action Buttons ([Fight] & [Dance]) positioned above the bottom dock
        actionBarGo = CreateRect("PairActionBar", hudSafeArea, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 685f), new Vector2(720f, 96f));
        actionBarGroup = actionBarGo.AddComponent<CanvasGroup>();
        actionBarGroup.alpha = 1f;
        actionBarGroup.blocksRaycasts = true;
        actionBarGroup.interactable = true;

        var hlg = actionBarGo.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        var fightBtnGo = CreateActionButton("FightButton", actionBarGo.transform, FightFill, OnFightClicked, out fightBtnBg, out fightBtnText);
        var danceBtnGo = CreateActionButton("DanceButton", actionBarGo.transform, DanceFill, OnDanceClicked, out danceBtnBg, out danceBtnText);
        fightBtnGo.SetActive(true);
        danceBtnGo.SetActive(true);

        actionBarGo.SetActive(false);
        canvasGo.SetActive(false);
    }

    private static void OnFightClicked()
    {
        if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
        if (WayangPairInteraction.Instance != null) WayangPairInteraction.Instance.RequestFightMode();
    }

    private static void OnDanceClicked()
    {
        if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
        if (WayangPairInteraction.Instance != null) WayangPairInteraction.Instance.RequestDanceMode();
    }

    /// <summary>
    /// Updates cutscene overlay, dual HP bars, winner banner, and [Fight]/[Dance] buttons each frame.
    /// </summary>
    public void UpdatePairUI(
        bool pairVisible,
        WayangPairInteraction.PairInteractionMode mode,
        int cutscenePhase,
        string charAName, float charAHp01,
        string charBName, float charBHp01,
        string winnerName, string loserName)
    {
        if (canvas == null) return;

        bool modalBlocking = StartupAssetDownloader.IsModalActive || ARGuidanceHUD.IsScreenshotPreviewActive || WayangCardGallery.IsOpen;
        bool inCutscene = pairVisible && mode == WayangPairInteraction.PairInteractionMode.Cutscene && !modalBlocking;
        bool showHp = pairVisible && (mode == WayangPairInteraction.PairInteractionMode.Fighting || mode == WayangPairInteraction.PairInteractionMode.Finished) && !modalBlocking;
        bool showResult = pairVisible && mode == WayangPairInteraction.PairInteractionMode.Finished && !modalBlocking;
        bool showButtons = pairVisible && !inCutscene && !modalBlocking;

        if (!pairVisible || modalBlocking)
        {
            targetLetterbox = 0f;
            clashShownThisCutscene = false;
            duelHpGo.SetActive(false);
            resultBannerGo.SetActive(false);
            actionBarGo.SetActive(false);
            if (letterboxAmount <= 0.01f && clashPopTimer <= 0f)
            {
                if (canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
                return;
            }
        }
        else
        {
            if (!canvas.gameObject.activeSelf)
            {
                canvas.gameObject.SetActive(true);
                clashShownThisCutscene = false;
                clashPopTimer = 0f;
            }

            if (inCutscene)
            {
                targetLetterbox = (cutscenePhase >= 2) ? 0f : 1f;
                UpdateCutsceneLabels(cutscenePhase, charAName, charBName);
                if (cutscenePhase == 2 && !clashShownThisCutscene)
                {
                    clashShownThisCutscene = true;
                    clashPopTimer = 0.72f;
                }
            }
            else
            {
                targetLetterbox = 0f;
                clashShownThisCutscene = false;
            }
        }

        float dt = Time.deltaTime;
        letterboxAmount = Mathf.MoveTowards(letterboxAmount, targetLetterbox, dt * 4.5f);
        float barHeight = 145f * letterboxAmount;
        topBarRt.sizeDelta = new Vector2(0f, barHeight);
        bottomBarRt.sizeDelta = new Vector2(0f, barHeight);

        if (clashPopTimer > 0f)
        {
            clashPopTimer = Mathf.Max(0f, clashPopTimer - dt);
            float t = 1f - (clashPopTimer / 0.72f);
            float scale = t < 0.28f
                ? Mathf.Lerp(0.6f, 1.12f, t / 0.28f)
                : Mathf.Lerp(1.12f, 1.0f, (t - 0.28f) / 0.72f);
            clashBadgeRt.localScale = Vector3.one * scale;
            clashBadgeGroup.alpha = t > 0.70f ? Mathf.Lerp(1f, 0f, (t - 0.70f) / 0.30f) : 1f;
        }
        else
        {
            clashBadgeGroup.alpha = 0f;
        }

        cutsceneGroup.alpha = Mathf.Max(letterboxAmount, clashBadgeGroup.alpha);

        // Duel HP Bars
        duelHpGo.SetActive(showHp);
        if (showHp)
        {
            leftNameText.text = (charAName ?? "").ToUpperInvariant();
            rightNameText.text = (charBName ?? "").ToUpperInvariant();
            smoothLeftHp = Mathf.MoveTowards(smoothLeftHp, Mathf.Clamp01(charAHp01), dt * 3.5f);
            smoothRightHp = Mathf.MoveTowards(smoothRightHp, Mathf.Clamp01(charBHp01), dt * 3.5f);
            leftHpFill.fillAmount = smoothLeftHp;
            rightHpFill.fillAmount = smoothRightHp;
        }
        else
        {
            smoothLeftHp = 1f;
            smoothRightHp = 1f;
        }

        // Result Banner
        resultBannerGo.SetActive(showResult);
        if (showResult)
        {
            int lang = LanguageSwitcher.GlobalLanguageIndex;
            string winUpper = (winnerName ?? "").ToUpperInvariant();
            string loseUpper = (loserName ?? "").ToUpperInvariant();
            resultTitleText.text = lang == 1
                ? $"{winUpper} WINS!"
                : (lang == 2 ? $"{winUpper} MENANG!" : $"{winUpper} MENANG!");
            resultSubText.text = lang == 1
                ? $"{loseUpper} DEFEATED"
                : (lang == 2 ? $"{loseUpper} KALAH" : $"{loseUpper} KALAH");
        }

        // Action Buttons
        actionBarGo.SetActive(showButtons);
        if (showButtons)
        {
            UpdateButtonLabels(mode);
        }
    }

    public void HideImmediate()
    {
        letterboxAmount = 0f;
        targetLetterbox = 0f;
        clashPopTimer = 0f;
        clashShownThisCutscene = false;
        if (cutsceneGroup != null) cutsceneGroup.alpha = 0f;
        if (clashBadgeGroup != null) clashBadgeGroup.alpha = 0f;
        if (duelHpGo != null) duelHpGo.SetActive(false);
        if (resultBannerGo != null) resultBannerGo.SetActive(false);
        if (actionBarGo != null) actionBarGo.SetActive(false);
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    private void UpdateButtonLabels(WayangPairInteraction.PairInteractionMode mode)
    {
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        bool isFighting = mode == WayangPairInteraction.PairInteractionMode.Fighting;
        bool isFinished = mode == WayangPairInteraction.PairInteractionMode.Finished;
        bool isDancing = mode == WayangPairInteraction.PairInteractionMode.Dancing;

        if (isFinished)
        {
            fightBtnText.text = lang == 1 ? "Rematch" : (lang == 2 ? "Tandhing Manèh" : "Tanding Lagi");
        }
        else if (isFighting)
        {
            fightBtnText.text = lang == 1 ? "Restart Fight" : (lang == 2 ? "Balèni Perang" : "Ulangi Duel");
        }
        else
        {
            fightBtnText.text = lang == 1 ? "Fight!" : (lang == 2 ? "Perang!" : "Bertarung!");
        }

        if (isDancing)
        {
            danceBtnText.text = lang == 1 ? "Dancing..." : (lang == 2 ? "Lagi Jogèd..." : "Sedang Menari...");
            danceBtnBg.color = DanceActiveFill;
        }
        else
        {
            danceBtnText.text = lang == 1 ? "Dance Together" : (lang == 2 ? "Jogèd Bareng" : "Menari Bersama");
            danceBtnBg.color = DanceFill;
        }

        fightBtnBg.color = isFighting ? new Color(0.60f, 0.14f, 0.09f, 0.98f) : FightFill;
    }

    private void UpdateCutsceneLabels(int phaseIndex, string antagonistName, string heroName)
    {
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        string ant = (antagonistName ?? "").ToUpperInvariant();
        string hero = (heroName ?? "").ToUpperInvariant();
        headerTitleText.text = $"{ant}  VS  {hero}";

        if (phaseIndex == 0)
        {
            headerSubText.text = lang == 1 ? "CHALLENGE ISSUED" : (lang == 2 ? "NANTANG TANDHING" : "TANTANGAN DUEL");
        }
        else if (phaseIndex == 1)
        {
            headerSubText.text = lang == 1 ? "CHALLENGE ACCEPTED" : (lang == 2 ? "TANTANGAN DITAMPI" : "TANTANGAN DITERIMA");
        }
        else
        {
            headerSubText.text = "PERANG KEMBANG!";
        }

        clashBadgeText.text = lang == 1 ? "FIGHT!" : (lang == 2 ? "PERANG!" : "BERTARUNG!");
    }

    private static GameObject CreateActionButton(string name, Transform parent, Color fill, UnityEngine.Events.UnityAction onClick, out Image bgImg, out TMP_Text label)
    {
        var go = CreateSlicedBox(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, fill, out bgImg);
        bgImg.raycastTarget = true;

        var btn = go.AddComponent<Button>();
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.08f, 1.05f, 0.95f, 1f);
        colors.pressedColor = new Color(0.82f, 0.78f, 0.70f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);

        label = CreateText("Label", go.transform, "", 28f, GoldAccent, Vector2.zero, Vector2.one);
        label.fontStyle = FontStyles.Bold;
        return go;
    }

    private static Image CreateHpBar(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Image.OriginHorizontal origin, Color fillCol)
    {
        var trackGo = new GameObject(name + "_Track");
        trackGo.transform.SetParent(parent, false);
        var trackRt = trackGo.AddComponent<RectTransform>();
        trackRt.anchorMin = anchorMin;
        trackRt.anchorMax = anchorMax;
        trackRt.offsetMin = Vector2.zero;
        trackRt.offsetMax = Vector2.zero;

        var trackImg = trackGo.AddComponent<Image>();
        trackImg.sprite = GetBarFillSprite();
        trackImg.color = new Color(0.05f, 0.03f, 0.02f, 0.95f);
        trackImg.raycastTarget = false;

        var fillGo = new GameObject(name + "_Fill");
        fillGo.transform.SetParent(trackGo.transform, false);
        var fillRt = fillGo.AddComponent<RectTransform>();
        fillRt.anchorMin = new Vector2(0.01f, 0.12f);
        fillRt.anchorMax = new Vector2(0.99f, 0.88f);
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;

        var fillImg = fillGo.AddComponent<Image>();
        fillImg.sprite = GetBarFillSprite();
        fillImg.color = fillCol;
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillOrigin = (int)origin;
        fillImg.fillAmount = 1f;
        fillImg.raycastTarget = false;
        return fillImg;
    }

    private static GameObject CreateRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    private static GameObject CreateSlicedBox(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color tint, out Image img)
    {
        var go = CreateRect(name, parent, aMin, aMax, pivot, pos, size);
        img = go.AddComponent<Image>();
        img.sprite = GetPillSprite();
        img.type = Image.Type.Sliced;
        img.color = tint;
        img.raycastTarget = false;
        return go;
    }

    private static TMP_Text CreateText(string name, Transform parent, string text, float fontSize, Color color, Vector2 aMin, Vector2 aMax)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = new Vector2(14f, 4f);
        rt.offsetMax = new Vector2(-14f, -4f);

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static RectTransform CreateBar(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
    {
        var go = CreateRect(name, parent, anchorMin, anchorMax, pivot, Vector2.zero, Vector2.zero);
        var img = go.AddComponent<Image>();
        img.color = new Color(0.03f, 0.02f, 0.02f, 0.90f);
        img.raycastTarget = false;
        return go.GetComponent<RectTransform>();
    }

    private static Sprite GetPillSprite()
    {
        if (s_PillSprite != null) return s_PillSprite;
        int w = 64, h = 64, r = 20, b = 3;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color borderCol = new Color(0.95f, 0.76f, 0.32f, 0.95f);
        var pix = new Color[w * h];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float cx = Mathf.Clamp(x, r, w - r - 1);
                float cy = Mathf.Clamp(y, r, h - r - 1);
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                if (d > r) pix[y * w + x] = Color.clear;
                else if (d > r - b) pix[y * w + x] = borderCol;
                else pix[y * w + x] = TeakFill;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        s_PillSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        return s_PillSprite;
    }

    private static Sprite GetBarFillSprite()
    {
        if (s_BarFillSprite != null) return s_BarFillSprite;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var pix = new Color[16];
        for (int i = 0; i < 16; i++) pix[i] = Color.white;
        tex.SetPixels(pix);
        tex.Apply();
        s_BarFillSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
        return s_BarFillSprite;
    }
}
