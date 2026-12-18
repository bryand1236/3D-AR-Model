using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Unified Kelir Dalang Stage overlay for 2-card Wayang interactions over the live AR camera:
/// 1. Bottom stage action strip ([Fight] / [Dance Together]) clearing the capture dock.
/// 2. Cinematic Perang Kembang letterbox curtains, matchup plaque, and sweeping clash callout.
/// 3. Restrained antique-brass and terracotta HP duel meters with damage trails and hit flashes.
/// 4. Sweeping KO result plaque integrated into the theatrical stage grammar.
/// </summary>
public class WayangDuelCutsceneOverlay : MonoBehaviour
{
    private static WayangDuelCutsceneOverlay instance;
    public static bool HasInstance => instance != null;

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
    private CanvasScaler scaler;
    private int lastScreenW = -1;
    private int lastScreenH = -1;
    private bool isLandscapeLayout = false;

    // Cutscene visuals (non-blocking)
    private CanvasGroup cutsceneGroup;
    private RectTransform topBarRt;
    private RectTransform bottomBarRt;
    private RectTransform matchupRt;
    private TMP_Text headerTitleText;
    private TMP_Text headerSubText;
    private RectTransform clashBadgeRt;
    private CanvasGroup clashBadgeGroup;
    private TMP_Text clashBadgeText;

    // Live Duel HP Bars (non-blocking)
    private GameObject duelHpGo;
    private RectTransform duelHpRt;
    private TMP_Text leftNameText;
    private TMP_Text rightNameText;
    private TMP_Text leftPctText;
    private TMP_Text rightPctText;
    private Image leftHpTrail;
    private Image rightHpTrail;
    private Image leftHpFill;
    private Image rightHpFill;
    private bool wasShowingHp = false;
    private float prevTargetLeftHp = 1f;
    private float prevTargetRightHp = 1f;
    private float smoothLeftHp = 1f;
    private float smoothRightHp = 1f;
    private float leftTrailHp = 1f;
    private float rightTrailHp = 1f;
    private float leftTrailHold = 0f;
    private float rightTrailHold = 0f;
    private float leftHitFlash = 0f;
    private float rightHitFlash = 0f;

    // Winner Banner (non-blocking)
    private GameObject resultBannerGo;
    private RectTransform resultBannerRt;
    private CanvasGroup resultBannerGroup;
    private TMP_Text resultTitleText;
    private TMP_Text resultSubText;
    private bool wasShowingResult = false;
    private float resultAnimTimer = 0f;

    // Interactive Pair Action Buttons ([Fight] / [Dance Together])
    private GameObject actionBarGo;
    private RectTransform actionBarRt;
    private CanvasGroup actionBarGroup;
    private Image fightBtnBg;
    private Image fightBtnBorder;
    private TMP_Text fightBtnText;
    private Image danceBtnBg;
    private Image danceBtnBorder;
    private TMP_Text danceBtnText;

    // Cached label states to avoid per-frame string allocations
    private string lastHpCharA = null;
    private string lastHpCharB = null;
    private int lastLeftPct = -1;
    private int lastRightPct = -1;
    private string lastCutAnt = null;
    private string lastCutHero = null;
    private int lastCutPhase = -1;
    private int lastCutLang = -1;
    private string lastResultWin = null;
    private string lastResultLose = null;
    private int lastResultLang = -1;
    private int lastActionLang = -1;
    private WayangPairInteraction.PairInteractionMode lastActionMode = (WayangPairInteraction.PairInteractionMode)(-1);

    private float letterboxAmount = 0f;
    private float targetLetterbox = 0f;
    private float clashPopTimer = 0f;
    private bool clashShownThisCutscene = false;

    // Kelir Dalang Stage tokens (shared via WayangKelirUI)
    private static readonly Color OuterTeak = WayangKelirUI.OuterTeak;
    private static readonly Color DrawerTeak = WayangKelirUI.DrawerTeak;
    private static readonly Color ControlSurface = WayangKelirUI.ControlSurface;
    private static readonly Color BlencongGlow = WayangKelirUI.BlencongGlow;
    private static readonly Color BrassAccent = WayangKelirUI.BrassAccent;
    private static readonly Color BrassHairline = WayangKelirUI.BrassHairline;
    private static readonly Color DividerRule = WayangKelirUI.DividerRule;
    private static readonly Color QuietRule = WayangKelirUI.QuietRule;
    private static readonly Color ParchmentIvory = WayangKelirUI.ParchmentIvory;
    private static readonly Color BodyParchment = WayangKelirUI.BodyParchment;
    private static readonly Color MutedParchment = WayangKelirUI.MutedParchment;
    private static readonly Color CrimsonEmber = WayangKelirUI.CrimsonEmber;
    private static readonly Color TrackTrough = WayangKelirUI.TrackTrough;
    private static readonly Color TrailIvory = new Color(0.969f, 0.937f, 0.886f, 0.72f);

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        WayangKelirUI.EnsureEventSystem();
        BuildUI();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void BuildUI()
    {
        var canvasGo = new GameObject("DuelCutsceneCanvas");
        canvasGo.transform.SetParent(transform, false);

        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;

        scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.25f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // 1. Cinematic Perang Kembang Cutscene Layer (non-blocking)
        var cutGo = CreateRect("CutsceneLayer", canvasGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        cutsceneGroup = cutGo.AddComponent<CanvasGroup>();
        cutsceneGroup.alpha = 0f;
        cutsceneGroup.blocksRaycasts = false;
        cutsceneGroup.interactable = false;

        topBarRt = CreateCurtainBar("TopLetterbox", cutGo.transform, true);
        bottomBarRt = CreateCurtainBar("BottomLetterbox", cutGo.transform, false);

        Transform cutSafeArea = SafeAreaFitter.CreateSafeAreaContainer(cutGo.transform, "CutsceneSafeArea");

        // Matchup plaque anchored inside upper theater frame (no kicker above heading)
        var matchupGo = CreateFramedPlate("MatchupBanner", cutSafeArea,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -20f), new Vector2(660f, 110f), DrawerTeak, BrassHairline, out _, out _);
        matchupRt = matchupGo.GetComponent<RectTransform>();
        headerTitleText = CreateText("Title", matchupGo.transform, "", 32f, ParchmentIvory, new Vector2(0.04f, 0.45f), new Vector2(0.96f, 0.93f));
        CreateHorizontalRule("MatchupRule", matchupGo.transform, new Vector2(0.12f, 0.43f), new Vector2(0.88f, 0.43f), 1.5f, DividerRule);
        headerSubText = CreateText("Subtitle", matchupGo.transform, "", 21f, BrassAccent, new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.41f));

        // Center Perang Kembang Clash plaque (sweeps out into combat)
        var clashGo = CreateFramedPlate("ClashCallout", cutSafeArea,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(540f, 132f), DrawerTeak, BrassAccent, out _, out _);
        clashBadgeRt = clashGo.GetComponent<RectTransform>();
        clashBadgeGroup = clashGo.AddComponent<CanvasGroup>();
        clashBadgeGroup.alpha = 0f;
        clashBadgeGroup.blocksRaycasts = false;
        CreateHorizontalRule("ClashEmberTop", clashGo.transform, new Vector2(0.08f, 0.87f), new Vector2(0.92f, 0.87f), 3f, CrimsonEmber);
        CreateHorizontalRule("ClashEmberBot", clashGo.transform, new Vector2(0.08f, 0.13f), new Vector2(0.92f, 0.13f), 3f, CrimsonEmber);
        clashBadgeText = CreateText("ClashText", clashGo.transform, "", 52f, ParchmentIvory, new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.84f));

        Transform hudSafeArea = SafeAreaFitter.CreateSafeAreaContainer(canvasGo.transform, "DuelHudSafeArea");

        // 2. Duel HP Meter Strip (below top AR HUD icons)
        duelHpGo = CreateFramedPlate("DuelHpHud", hudSafeArea,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -252f), new Vector2(920f, 118f), DrawerTeak, BrassHairline, out _, out _);
        duelHpRt = duelHpGo.GetComponent<RectTransform>();

        leftNameText = CreateText("LeftName", duelHpGo.transform, "", 24f, ParchmentIvory, new Vector2(0.03f, 0.54f), new Vector2(0.35f, 0.92f));
        leftNameText.alignment = TextAlignmentOptions.Left;
        leftPctText = CreateText("LeftPct", duelHpGo.transform, "100%", 20f, MutedParchment, new Vector2(0.35f, 0.54f), new Vector2(0.435f, 0.90f));
        leftPctText.alignment = TextAlignmentOptions.Right;

        rightPctText = CreateText("RightPct", duelHpGo.transform, "100%", 20f, MutedParchment, new Vector2(0.565f, 0.54f), new Vector2(0.65f, 0.90f));
        rightPctText.alignment = TextAlignmentOptions.Left;
        rightNameText = CreateText("RightName", duelHpGo.transform, "", 24f, ParchmentIvory, new Vector2(0.65f, 0.54f), new Vector2(0.97f, 0.92f));
        rightNameText.alignment = TextAlignmentOptions.Right;

        var vsBadgeGo = CreateFramedPlate("VsCrest", duelHpGo.transform,
            new Vector2(0.45f, 0.18f), new Vector2(0.55f, 0.88f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, BlencongGlow, BrassHairline, out _, out _);
        var vsTxt = CreateText("VsLabel", vsBadgeGo.transform, "VS", 23f, BrassAccent, Vector2.zero, Vector2.one);
        vsTxt.margin = Vector4.zero;

        CreateHpMeter("LeftHpBar", duelHpGo.transform, new Vector2(0.03f, 0.18f), new Vector2(0.435f, 0.48f),
            Image.OriginHorizontal.Right, BrassAccent, out leftHpTrail, out leftHpFill);
        CreateHpMeter("RightHpBar", duelHpGo.transform, new Vector2(0.565f, 0.18f), new Vector2(0.97f, 0.48f),
            Image.OriginHorizontal.Left, CrimsonEmber, out rightHpTrail, out rightHpFill);
        duelHpGo.SetActive(false);

        // 3. Sweeping KO / Result Banner
        resultBannerGo = CreateFramedPlate("ResultBanner", hudSafeArea,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 240f), new Vector2(720f, 154f), DrawerTeak, BrassAccent, out _, out _);
        resultBannerRt = resultBannerGo.GetComponent<RectTransform>();
        resultBannerGroup = resultBannerGo.AddComponent<CanvasGroup>();
        resultBannerGroup.blocksRaycasts = false;
        resultTitleText = CreateText("ResultTitle", resultBannerGo.transform, "", 38f, BrassAccent, new Vector2(0.05f, 0.47f), new Vector2(0.95f, 0.92f));
        CreateHorizontalRule("ResultRule", resultBannerGo.transform, new Vector2(0.14f, 0.45f), new Vector2(0.86f, 0.45f), 1.5f, DividerRule);
        resultSubText = CreateText("ResultSub", resultBannerGo.transform, "", 23f, BodyParchment, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.43f));
        resultSubText.fontStyle = FontStyles.Normal;
        resultBannerGo.SetActive(false);

        // 4. Interactive Pair Action Strip ([Fight] & [Dance Together]) clearing bottom capture dock
        actionBarGo = CreateRect("PairActionBar", hudSafeArea, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 656f), new Vector2(700f, 78f));
        actionBarRt = actionBarGo.GetComponent<RectTransform>();
        actionBarGroup = actionBarGo.AddComponent<CanvasGroup>();
        actionBarGroup.alpha = 1f;
        actionBarGroup.blocksRaycasts = true;
        actionBarGroup.interactable = true;

        var hlg = actionBarGo.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 18f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        var fightBtnGo = CreateActionButton("FightButton", actionBarGo.transform, BrassAccent, BrassAccent, DrawerTeak,
            OnFightClicked, out fightBtnBg, out fightBtnBorder, out fightBtnText);
        var danceBtnGo = CreateActionButton("DanceButton", actionBarGo.transform, ControlSurface, BrassHairline, ParchmentIvory,
            OnDanceClicked, out danceBtnBg, out danceBtnBorder, out danceBtnText);
        fightBtnGo.SetActive(true);
        danceBtnGo.SetActive(true);

        actionBarGo.SetActive(false);
        ApplyOrientationLayout(true);
        canvasGo.SetActive(false);
    }

    private void ApplyOrientationLayout(bool force = false)
    {
        if (scaler == null) return;
        int w = Screen.width;
        int h = Screen.height;
        if (!force && w == lastScreenW && h == lastScreenH) return;
        lastScreenW = w;
        lastScreenH = h;

        bool landscape = w > h * 1.05f;
        isLandscapeLayout = landscape;

        scaler.referenceResolution = landscape ? new Vector2(1920f, 1080f) : new Vector2(560f, 996f);
        scaler.matchWidthOrHeight = landscape ? 0.5f : 0.20f;

        if (matchupRt != null)
        {
            matchupRt.anchoredPosition = new Vector2(0f, landscape ? -18f : -32f);
            matchupRt.sizeDelta = landscape ? new Vector2(680f, 98f) : new Vector2(480f, 92f);
        }
        if (clashBadgeRt != null)
        {
            clashBadgeRt.sizeDelta = landscape ? new Vector2(580f, 120f) : new Vector2(440f, 108f);
        }
        if (duelHpRt != null)
        {
            duelHpRt.anchoredPosition = new Vector2(0f, landscape ? -136f : -180f);
            duelHpRt.sizeDelta = landscape ? new Vector2(860f, 104f) : new Vector2(510f, 96f);
        }
        if (resultBannerRt != null)
        {
            resultBannerRt.sizeDelta = landscape ? new Vector2(720f, 154f) : new Vector2(500f, 136f);
        }
        if (actionBarRt != null)
        {
            actionBarRt.anchoredPosition = new Vector2(0f, landscape ? 330f : 380f);
            actionBarRt.sizeDelta = landscape ? new Vector2(640f, 70f) : new Vector2(490f, 68f);
        }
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
    /// Updates cutscene letterbox framing, matchup plaque, clash callout, HP meters, result banner, and action buttons.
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
        ApplyOrientationLayout();

        bool modalBlocking = StartupAssetDownloader.IsModalActive || ARGuidanceHUD.IsScreenshotPreviewActive || WayangCardGallery.IsOpen;
        bool inCutscene = pairVisible && mode == WayangPairInteraction.PairInteractionMode.Cutscene && !modalBlocking;
        bool showHp = pairVisible && (mode == WayangPairInteraction.PairInteractionMode.Fighting || mode == WayangPairInteraction.PairInteractionMode.Finished) && !modalBlocking;
        bool showResult = pairVisible && mode == WayangPairInteraction.PairInteractionMode.Finished && !modalBlocking;
        bool showButtons = pairVisible && !inCutscene && !modalBlocking;

        if (!pairVisible || modalBlocking)
        {
            targetLetterbox = 0f;
            clashShownThisCutscene = false;
            wasShowingHp = false;
            wasShowingResult = false;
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
                if (matchupRt != null) matchupRt.gameObject.SetActive(cutscenePhase < 2);
                UpdateCutsceneLabels(cutscenePhase, charAName, charBName);
                if (cutscenePhase == 2 && !clashShownThisCutscene)
                {
                    clashShownThisCutscene = true;
                    clashPopTimer = 0.56f;
                }
            }
            else
            {
                targetLetterbox = 0f;
                letterboxAmount = 0f;
                clashPopTimer = 0f;
                clashShownThisCutscene = false;
                if (matchupRt != null) matchupRt.gameObject.SetActive(false);
            }
        }

        float dt = Time.deltaTime;
        letterboxAmount = Mathf.MoveTowards(letterboxAmount, targetLetterbox, dt * 4.5f);
        float letterboxEased = letterboxAmount * letterboxAmount * (3f - 2f * letterboxAmount);
        float topBarH = (isLandscapeLayout ? 136f : 244f) * letterboxEased;
        float botBarH = (isLandscapeLayout ? 104f : 154f) * letterboxEased;
        topBarRt.sizeDelta = new Vector2(0f, topBarH);
        bottomBarRt.sizeDelta = new Vector2(0f, botBarH);

        if (clashPopTimer > 0f)
        {
            clashPopTimer = Mathf.Max(0f, clashPopTimer - dt);
            float t = 1f - (clashPopTimer / 0.56f);
            float scale = t < 0.25f
                ? Mathf.Lerp(0.84f, 1.06f, Mathf.Sin((t / 0.25f) * Mathf.PI * 0.5f))
                : Mathf.Lerp(1.06f, 1.0f, (t - 0.25f) / 0.75f);
            float sweepY = t > 0.65f ? Mathf.Lerp(0f, 38f, (t - 0.65f) / 0.35f) : 0f;
            clashBadgeRt.anchoredPosition = new Vector2(0f, sweepY);
            clashBadgeRt.localScale = Vector3.one * scale;
            clashBadgeGroup.alpha = t > 0.65f ? Mathf.Lerp(1f, 0f, (t - 0.65f) / 0.35f) : Mathf.Clamp01(t / 0.14f);
        }
        else
        {
            clashBadgeRt.anchoredPosition = Vector2.zero;
            clashBadgeGroup.alpha = 0f;
        }

        cutsceneGroup.alpha = Mathf.Max(letterboxEased, clashBadgeGroup.alpha);

        // Duel HP Bars with lingering damage trails and subtle hit flashes
        duelHpGo.SetActive(showHp);
        if (showHp)
        {
            float targetLeft = Mathf.Clamp01(charAHp01);
            float targetRight = Mathf.Clamp01(charBHp01);

            if (!wasShowingHp)
            {
                smoothLeftHp = leftTrailHp = prevTargetLeftHp = targetLeft;
                smoothRightHp = rightTrailHp = prevTargetRightHp = targetRight;
                leftTrailHold = rightTrailHold = 0f;
                leftHitFlash = rightHitFlash = 0f;
            }
            else
            {
                if (targetLeft < prevTargetLeftHp - 0.002f)
                {
                    leftTrailHold = 0.28f;
                    leftHitFlash = 1f;
                }
                if (targetRight < prevTargetRightHp - 0.002f)
                {
                    rightTrailHold = 0.28f;
                    rightHitFlash = 1f;
                }
                prevTargetLeftHp = targetLeft;
                prevTargetRightHp = targetRight;
            }

            smoothLeftHp = Mathf.MoveTowards(smoothLeftHp, targetLeft, dt * 4.2f);
            smoothRightHp = Mathf.MoveTowards(smoothRightHp, targetRight, dt * 4.2f);

            if (leftTrailHold > 0f) leftTrailHold -= dt;
            else leftTrailHp = Mathf.MoveTowards(leftTrailHp, smoothLeftHp, dt * 0.90f);
            leftTrailHp = Mathf.Max(leftTrailHp, smoothLeftHp);

            if (rightTrailHold > 0f) rightTrailHold -= dt;
            else rightTrailHp = Mathf.MoveTowards(rightTrailHp, smoothRightHp, dt * 0.90f);
            rightTrailHp = Mathf.Max(rightTrailHp, smoothRightHp);

            leftHitFlash = Mathf.Max(0f, leftHitFlash - dt * 5.5f);
            rightHitFlash = Mathf.Max(0f, rightHitFlash - dt * 5.5f);

            string cA = charAName ?? "";
            string cB = charBName ?? "";
            if (lastHpCharA != cA) { lastHpCharA = cA; leftNameText.text = cA.ToUpperInvariant(); }
            if (lastHpCharB != cB) { lastHpCharB = cB; rightNameText.text = cB.ToUpperInvariant(); }
            int lPct = Mathf.RoundToInt(targetLeft * 100f);
            int rPct = Mathf.RoundToInt(targetRight * 100f);
            if (lastLeftPct != lPct) { lastLeftPct = lPct; leftPctText.text = $"{lPct}%"; }
            if (lastRightPct != rPct) { lastRightPct = rPct; rightPctText.text = $"{rPct}%"; }

            leftHpFill.fillAmount = smoothLeftHp;
            rightHpFill.fillAmount = smoothRightHp;
            leftHpTrail.fillAmount = leftTrailHp;
            rightHpTrail.fillAmount = rightTrailHp;

            leftHpFill.color = Color.Lerp(BrassAccent, ParchmentIvory, leftHitFlash * 0.85f);
            rightHpFill.color = Color.Lerp(CrimsonEmber, ParchmentIvory, rightHitFlash * 0.85f);
        }
        else
        {
            smoothLeftHp = leftTrailHp = 1f;
            smoothRightHp = rightTrailHp = 1f;
            leftTrailHold = rightTrailHold = 0f;
            leftHitFlash = rightHitFlash = 0f;
        }
        wasShowingHp = showHp;

        // Sweeping KO Result Banner
        resultBannerGo.SetActive(showResult);
        if (showResult)
        {
            if (!wasShowingResult) resultAnimTimer = 0f;
            resultAnimTimer += dt;
            float rt = Mathf.Clamp01(resultAnimTimer / 0.28f);
            float ease = 1f - Mathf.Pow(1f - rt, 3f);
            float baseResultY = isLandscapeLayout ? 110f : 200f;
            resultBannerRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(baseResultY - 26f, baseResultY, ease));
            resultBannerRt.localScale = Vector3.one * Mathf.Lerp(0.90f, 1.0f, ease);
            resultBannerGroup.alpha = ease;

            int lang = LanguageSwitcher.GlobalLanguageIndex;
            string winRaw = winnerName ?? "";
            string loseRaw = loserName ?? "";
            if (lang != lastResultLang || winRaw != lastResultWin || loseRaw != lastResultLose)
            {
                lastResultLang = lang;
                lastResultWin = winRaw;
                lastResultLose = loseRaw;
                string winUpper = winRaw.ToUpperInvariant();
                string loseUpper = loseRaw.ToUpperInvariant();
                resultTitleText.text = lang == 1 ? $"{winUpper} WINS!" : $"{winUpper} MENANG!";
                resultSubText.text = lang == 1 ? $"{loseUpper} DEFEATED" : $"{loseUpper} KALAH";
            }
        }
        wasShowingResult = showResult;

        // Action Buttons (One Brass Voice Rule)
        actionBarGo.SetActive(showButtons);
        if (showButtons)
        {
            UpdateActionStripState(mode);
        }
    }

    public void HideImmediate()
    {
        letterboxAmount = 0f;
        targetLetterbox = 0f;
        clashPopTimer = 0f;
        clashShownThisCutscene = false;
        wasShowingHp = false;
        wasShowingResult = false;
        if (cutsceneGroup != null) cutsceneGroup.alpha = 0f;
        if (clashBadgeGroup != null) clashBadgeGroup.alpha = 0f;
        if (duelHpGo != null) duelHpGo.SetActive(false);
        if (resultBannerGo != null) resultBannerGo.SetActive(false);
        if (actionBarGo != null) actionBarGo.SetActive(false);
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    private void UpdateActionStripState(WayangPairInteraction.PairInteractionMode mode)
    {
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        if (mode == lastActionMode && lang == lastActionLang) return;
        lastActionMode = mode;
        lastActionLang = lang;

        bool isFighting = mode == WayangPairInteraction.PairInteractionMode.Fighting;
        bool isFinished = mode == WayangPairInteraction.PairInteractionMode.Finished;
        bool isDancing = mode == WayangPairInteraction.PairInteractionMode.Dancing;

        if (isFinished)
            fightBtnText.text = lang == 1 ? "Rematch" : (lang == 2 ? "Tandhing Maneh" : "Tanding Lagi");
        else if (isFighting)
            fightBtnText.text = lang == 1 ? "Restart Fight" : (lang == 2 ? "Baleni Perang" : "Ulangi Duel");
        else
            fightBtnText.text = lang == 1 ? "Fight!" : (lang == 2 ? "Perang!" : "Bertarung!");

        if (isDancing)
            danceBtnText.text = lang == 1 ? "Dancing..." : (lang == 2 ? "Lagi Joged..." : "Sedang Menari...");
        else
            danceBtnText.text = lang == 1 ? "Dance Together" : (lang == 2 ? "Joged Bareng" : "Menari Bersama");

        // One Brass Voice: BrassAccent highlights the primary CTA at rest/KO or the active Dance mode;
        // during live combat the HP meters own the brass highlight so action controls remain matte teak.
        bool fightIsBrass = !isDancing && !isFighting;
        ApplyButtonVisualStyle(fightBtnBg, fightBtnBorder, fightBtnText, fightIsBrass, isFighting ? BodyParchment : ParchmentIvory);
        ApplyButtonVisualStyle(danceBtnBg, danceBtnBorder, danceBtnText, isDancing, ParchmentIvory);

        actionBarGroup.alpha = isFighting ? 0.90f : 1.0f;
    }

    private static void ApplyButtonVisualStyle(Image bg, Image border, TMP_Text label, bool brassVoice, Color secondaryInk)
    {
        bg.color = brassVoice ? BrassAccent : ControlSurface;
        border.color = brassVoice ? BrassAccent : BrassHairline;
        label.color = brassVoice ? DrawerTeak : secondaryInk;
    }

    private void UpdateCutsceneLabels(int phaseIndex, string antagonistName, string heroName)
    {
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        string rawAnt = antagonistName ?? "";
        string rawHero = heroName ?? "";
        if (phaseIndex == lastCutPhase && lang == lastCutLang && rawAnt == lastCutAnt && rawHero == lastCutHero) return;
        lastCutPhase = phaseIndex;
        lastCutLang = lang;
        lastCutAnt = rawAnt;
        lastCutHero = rawHero;

        string ant = rawAnt.ToUpperInvariant();
        string hero = rawHero.ToUpperInvariant();
        headerTitleText.text = $"{ant}  <color=#E5A93B>VS</color>  {hero}";

        if (phaseIndex == 0)
            headerSubText.text = lang == 1 ? "CHALLENGE ISSUED" : (lang == 2 ? "NANTANG TANDHING" : "TANTANGAN DUEL");
        else if (phaseIndex == 1)
            headerSubText.text = lang == 1 ? "CHALLENGE ACCEPTED" : (lang == 2 ? "TANTANGAN DITAMPI" : "TANTANGAN DITERIMA");
        else
            headerSubText.text = "PERANG KEMBANG";

        clashBadgeText.text = lang == 1 ? "FIGHT!" : (lang == 2 ? "PERANG!" : "BERTARUNG!");
    }

    private static GameObject CreateActionButton(
        string name, Transform parent, Color fill, Color borderCol, Color textCol,
        UnityEngine.Events.UnityAction onClick, out Image bgImg, out Image borderImg, out TMP_Text label)
    {
        var go = CreateFramedPlate(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, fill, borderCol, out bgImg, out borderImg);
        bgImg.raycastTarget = true;

        var btn = go.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(onClick);
        WayangKelirUI.AttachTapFeedback(go);

        label = CreateText("Label", go.transform, "", 25f, textCol, Vector2.zero, Vector2.one);
        label.fontStyle = FontStyles.Bold;
        return go;
    }

    private static void CreateHpMeter(
        string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Image.OriginHorizontal origin, Color fillCol, out Image trailImg, out Image fillImg)
    {
        var trackGo = new GameObject(name + "_Track");
        trackGo.transform.SetParent(parent, false);
        var trackRt = trackGo.AddComponent<RectTransform>();
        trackRt.anchorMin = anchorMin;
        trackRt.anchorMax = anchorMax;
        trackRt.offsetMin = Vector2.zero;
        trackRt.offsetMax = Vector2.zero;

        var trackImg = trackGo.AddComponent<Image>();
        trackImg.sprite = GetBarShapeSprite();
        trackImg.type = Image.Type.Sliced;
        trackImg.color = TrackTrough;
        trackImg.raycastTarget = false;

        var frameGo = new GameObject(name + "_Frame");
        frameGo.transform.SetParent(trackGo.transform, false);
        var frameRt = frameGo.AddComponent<RectTransform>();
        frameRt.anchorMin = Vector2.zero;
        frameRt.anchorMax = Vector2.one;
        frameRt.offsetMin = Vector2.zero;
        frameRt.offsetMax = Vector2.zero;
        var frameImg = frameGo.AddComponent<Image>();
        frameImg.sprite = GetPlateBorderSprite();
        frameImg.type = Image.Type.Sliced;
        frameImg.color = QuietRule;
        frameImg.raycastTarget = false;

        trailImg = CreateFilledSegment(name + "_Trail", trackGo.transform, origin, TrailIvory);
        fillImg = CreateFilledSegment(name + "_Fill", trackGo.transform, origin, fillCol);

        // Subtle 25 / 50 / 75% measurement ticks across the trough
        for (int i = 1; i <= 3; i++)
        {
            float x = i * 0.25f;
            var tickGo = CreateRect($"Tick_{i}", trackGo.transform, new Vector2(x, 0.14f), new Vector2(x, 0.86f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1.5f, 0f));
            var tickImg = tickGo.AddComponent<Image>();
            tickImg.color = new Color(0.07f, 0.05f, 0.03f, 0.45f);
            tickImg.raycastTarget = false;
        }
    }

    private static Image CreateFilledSegment(string name, Transform parent, Image.OriginHorizontal origin, Color col)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.01f, 0.12f);
        rt.anchorMax = new Vector2(0.99f, 0.88f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var img = go.AddComponent<Image>();
        img.sprite = GetBarShapeSprite();
        img.color = col;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)origin;
        img.fillAmount = 1f;
        img.raycastTarget = false;
        return img;
    }

    private static GameObject CreateFramedPlate(
        string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot,
        Vector2 pos, Vector2 size, Color fill, Color border, out Image fillImg, out Image borderImg)
    {
        var go = CreateRect(name, parent, aMin, aMax, pivot, pos, size);
        fillImg = go.AddComponent<Image>();
        fillImg.sprite = GetPlateFillSprite();
        fillImg.type = Image.Type.Sliced;
        fillImg.color = fill;
        fillImg.raycastTarget = false;

        var borderGo = CreateRect(name + "_Border", go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        borderImg = borderGo.AddComponent<Image>();
        borderImg.sprite = GetPlateBorderSprite();
        borderImg.type = Image.Type.Sliced;
        borderImg.color = border;
        borderImg.raycastTarget = false;
        return go;
    }

    private static RectTransform CreateCurtainBar(string name, Transform parent, bool isTop)
    {
        Vector2 aMin = isTop ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
        Vector2 aMax = isTop ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
        Vector2 pivot = isTop ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);

        var go = CreateRect(name, parent, aMin, aMax, pivot, Vector2.zero, Vector2.zero);
        var img = go.AddComponent<Image>();
        img.color = OuterTeak;
        img.raycastTarget = false;

        // 2px brass trim edging the inner theater curtain boundary
        float trimY = isTop ? 0f : 1f;
        var trimGo = CreateRect(name + "_Trim", go.transform, new Vector2(0f, trimY), new Vector2(1f, trimY),
            new Vector2(0.5f, isTop ? 0f : 1f), Vector2.zero, new Vector2(0f, 2f));
        var trimImg = trimGo.AddComponent<Image>();
        trimImg.color = BrassHairline;
        trimImg.raycastTarget = false;

        return go.GetComponent<RectTransform>();
    }

    private static void CreateHorizontalRule(string name, Transform parent, Vector2 aMin, Vector2 aMax, float thickness, Color col)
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

    private static TMP_Text CreateText(string name, Transform parent, string text, float fontSize, Color color, Vector2 aMin, Vector2 aMax)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = new Vector2(10f, 2f);
        rt.offsetMax = new Vector2(-10f, -2f);

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Sprite GetPlateFillSprite() => WayangKelirUI.GetPlateFillSprite();
    private static Sprite GetPlateBorderSprite() => WayangKelirUI.GetPlateBorderSprite();
    private static Sprite GetBarShapeSprite() => WayangKelirUI.GetBarFillSprite();
}
