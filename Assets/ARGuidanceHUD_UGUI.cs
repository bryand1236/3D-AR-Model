using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UGUI Canvas implementation matching the OnGUI() Wayang AR HUD layout,
/// reusing the exact procedural textures (pillBgTex, modePillBgTex,
/// modePillActiveTex, reticleTex, language flags, and shutter icons).
/// </summary>
[DisallowMultipleComponent]
public class ARGuidanceHUD_UGUI : MonoBehaviour
{
    private ARGuidanceHUD hud;
    private Canvas canvas;
    private CanvasGroup hudGroup;

    // Top bar
    private RawImage langBgImg;
    private RawImage langFlagImg;
    private TMP_Text langLabel;
    private GameObject dlBtnGo;
    private RawImage dlBgImg;
    private GameObject cacheBtnGo;
    private RawImage cacheBgImg;
    private RawImage cacheIconImg;

    // Center reticle
    private RawImage reticleImg;

    // Bottom dock
    private CanvasGroup bannerGroup;
    private RawImage bannerBgImg;
    private TMP_Text bannerText;
    private RawImage shutterImg;
    private GameObject recDurationGo;
    private RawImage recDurBgImg;
    private TMP_Text recDurationText;
    private GameObject modePillGo;
    private RawImage modePillBgImg;
    private RawImage fotoTabBgImg;
    private RawImage videoTabBgImg;
    private TMP_Text fotoTabText;
    private TMP_Text videoTabText;

    // Preview overlay
    private GameObject previewOverlayGo;
    private RawImage previewImg;
    private TMP_Text previewTitleText;

    private static readonly Color Ivory = new Color(0.98f, 0.94f, 0.86f, 1f);
    private static readonly Color Gold = new Color(0.95f, 0.78f, 0.32f, 1f);

    private void Start()
    {
        hud = GetComponent<ARGuidanceHUD>();
        if (hud == null || !hud.UseUGUI)
        {
            enabled = false;
            return;
        }
        BuildCanvas();
    }

    private void Update()
    {
        if (hud == null || canvas == null) return;

        bool showPreview = ARGuidanceHUD.IsScreenshotPreviewActive || hud.IsVideoPreviewActive;
        bool hideHud = StartupAssetDownloader.IsModalActive || showPreview;
        hudGroup.alpha = hideHud ? 0f : 1f;
        hudGroup.blocksRaycasts = !hideHud;

        if (previewOverlayGo != null)
        {
            previewOverlayGo.SetActive(showPreview);
            if (showPreview)
            {
                bool isPhotoPrev = ARGuidanceHUD.IsScreenshotPreviewActive;
                if (previewTitleText != null)
                    previewTitleText.text = isPhotoPrev ? "Pratinjau Foto" : "Pratinjau Video";
                if (previewImg != null)
                {
                    previewImg.gameObject.SetActive(isPhotoPrev && hud.PendingScreenshotTex != null);
                    if (isPhotoPrev && hud.PendingScreenshotTex != null)
                        previewImg.texture = hud.PendingScreenshotTex;
                }
            }
        }

        if (hideHud) return;

        // Assign shared OnGUI textures once available
        if (hud.PillBgTex != null)
        {
            if (langBgImg != null && langBgImg.texture == null) langBgImg.texture = hud.PillBgTex;
            if (dlBgImg != null && dlBgImg.texture == null) dlBgImg.texture = hud.PillBgTex;
            if (cacheBgImg != null && cacheBgImg.texture == null) cacheBgImg.texture = hud.PillBgTex;
            if (bannerBgImg != null && bannerBgImg.texture == null) bannerBgImg.texture = hud.PillBgTex;
            if (recDurBgImg != null && recDurBgImg.texture == null) recDurBgImg.texture = hud.PillBgTex;
        }
        if (modePillBgImg != null && modePillBgImg.texture == null && hud.ModePillBgTex != null)
            modePillBgImg.texture = hud.ModePillBgTex;

        // Language pill with flag
        hud.GetLanguagePillInfo(out Texture2D curFlag, out string curCode);
        if (langFlagImg != null && curFlag != null) langFlagImg.texture = curFlag;
        if (langLabel != null) langLabel.text = curCode;

        // Download badge visibility
        if (dlBtnGo != null)
            dlBtnGo.SetActive(!StartupAssetDownloader.AreAllModelsCached() && !hud.IsRecordingVideo);

        // Cache button
        if (cacheBtnGo != null) cacheBtnGo.SetActive(!hud.IsRecordingVideo);
        if (cacheIconImg != null && hud.RefreshIconTex != null && cacheIconImg.texture == null)
            cacheIconImg.texture = hud.RefreshIconTex;

        // Center AR Reticle
        if (reticleImg != null)
        {
            if (reticleImg.texture == null && hud.ReticleTex != null)
                reticleImg.texture = hud.ReticleTex;
            reticleImg.color = new Color(1f, 1f, 1f, hud.ReticleAlpha);
            reticleImg.gameObject.SetActive(hud.ReticleAlpha > 0.01f && !hud.IsRecordingVideo);
        }

        // Guidance banner
        if (bannerGroup != null) bannerGroup.alpha = hud.HintAlpha;
        if (bannerText != null)
        {
            if (hud.IsCardTracked)
            {
                bannerText.text = hud.CurrentTrackedName;
            }
            else
            {
                int langIdx = Mathf.Clamp(LanguageSwitcher.GlobalLanguageIndex, 0, 2);
                bannerText.text = langIdx == 1
                    ? "Point camera at Wayang card"
                    : (langIdx == 2 ? "Arahna kamera marang kertu Wayang" : "Arahkan kamera ke kartu Wayang");
            }
        }

        // Shutter icon
        if (shutterImg != null)
        {
            shutterImg.texture = hud.CurrentCaptureMode == ARGuidanceHUD.CaptureMode.Photo
                ? hud.CameraIconTex
                : (hud.IsRecordingVideo ? hud.VideoStopIconTex : hud.VideoRecIconTex);
        }

        // Recording duration pill (only duration MM:SS)
        if (recDurationGo != null)
        {
            recDurationGo.SetActive(hud.IsRecordingVideo);
            if (hud.IsRecordingVideo && recDurationText != null)
            {
                float elapsed = Mathf.Max(0f, Time.realtimeSinceStartup - hud.VideoRecordStartTime);
                int mins = Mathf.FloorToInt(elapsed / 60f);
                int secs = Mathf.FloorToInt(elapsed % 60f);
                recDurationText.text = $"{mins:00}:{secs:00}";
            }
        }

        // Mode pill [ Foto | Video ]
        if (modePillGo != null) modePillGo.SetActive(!hud.IsRecordingVideo);
        bool isPhoto = hud.CurrentCaptureMode == ARGuidanceHUD.CaptureMode.Photo;
        if (fotoTabBgImg != null)
        {
            fotoTabBgImg.texture = isPhoto ? hud.ModePillActiveTex : null;
            fotoTabBgImg.color = isPhoto ? Color.white : Color.clear;
        }
        if (videoTabBgImg != null)
        {
            videoTabBgImg.texture = !isPhoto ? hud.ModePillActiveTex : null;
            videoTabBgImg.color = !isPhoto ? Color.white : Color.clear;
        }
        int lIdx = Mathf.Clamp(LanguageSwitcher.GlobalLanguageIndex, 0, 2);
        if (fotoTabText != null)
        {
            fotoTabText.text = lIdx == 1 ? "Photo" : "Foto";
            fotoTabText.color = isPhoto ? Color.white : new Color(0.78f, 0.74f, 0.68f, 1f);
        }
        if (videoTabText != null)
            videoTabText.color = !isPhoto ? Color.white : new Color(0.78f, 0.74f, 0.68f, 1f);
    }

    private void BuildCanvas()
    {
        GameObject canvasGo = new GameObject("WayangAR_HUD_Canvas");
        canvasGo.transform.SetParent(transform, false);

        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();
        hudGroup = canvasGo.AddComponent<CanvasGroup>();

        BuildReticle(canvasGo.transform);
        BuildTopBar(canvasGo.transform);
        BuildBottomDock(canvasGo.transform);
        BuildPreviewOverlay(canvasGo.transform);
    }

    private void BuildReticle(Transform parent)
    {
        GameObject retGo = CreateRect("ARReticle", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 670f));
        reticleImg = retGo.AddComponent<RawImage>();
        reticleImg.raycastTarget = false;
    }

    private void BuildTopBar(Transform parent)
    {
        GameObject topBar = CreateRect("TopBar", parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -44f), new Vector2(-48f, 96f));

        // Left: Language Pill (Flag + Code)
        GameObject langGo = CreateRawPill("LanguagePill", topBar.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), Vector2.zero, new Vector2(180f, 84f), () => hud.TriggerLanguageButton(), out langBgImg);

        GameObject flagGo = CreateRect("FlagIcon", langGo.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(64f, 42f));
        langFlagImg = flagGo.AddComponent<RawImage>();
        langFlagImg.raycastTarget = false;

        langLabel = CreateLabel("LangLabel", langGo.transform, "ID", 32f, FontStyles.Bold, Ivory);
        RectTransform langLblRt = langLabel.GetComponent<RectTransform>();
        langLblRt.offsetMin = new Vector2(78f, 0f);

        // Center: Download Badge
        dlBtnGo = CreateRawPill("DownloadButton", topBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f), () =>
            {
                if (StartupAssetDownloader.Instance != null)
                    StartupAssetDownloader.Instance.OpenPrompt();
            }, out dlBgImg);
        CreateLabel("DlLbl", dlBtnGo.transform, "DL", 26f, FontStyles.Bold, Gold);

        // Right: Cache Button (no emoji)
        cacheBtnGo = CreateRawPill("CacheButton", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), Vector2.zero, new Vector2(190f, 84f), () => hud.ClearModelCacheAndReload(), out cacheBgImg);

        GameObject iconGo = CreateRect("RefreshIcon", cacheBtnGo.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(34f, 34f));
        cacheIconImg = iconGo.AddComponent<RawImage>();
        cacheIconImg.raycastTarget = false;

        TMP_Text cacheLbl = CreateLabel("CacheLabel", cacheBtnGo.transform, "Cache", 28f, FontStyles.Bold, Ivory);
        RectTransform cacheLblRt = cacheLbl.GetComponent<RectTransform>();
        cacheLblRt.offsetMin = new Vector2(44f, 0f);
    }

    private void BuildBottomDock(Transform parent)
    {
        GameObject dock = CreateRect("BottomDock", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(820f, 380f));

        // Guidance Banner
        GameObject bannerGo = CreateRawPill("GuidanceBanner", dock.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(640f, 76f), null, out bannerBgImg);
        bannerGroup = bannerGo.AddComponent<CanvasGroup>();
        bannerText = CreateLabel("BannerText", bannerGo.transform, "Arahkan kamera ke kartu Wayang", 26f, FontStyles.Normal, Ivory);

        // Shutter Button (matches 58f * scale on 540p)
        GameObject shutterGo = CreateRect("ShutterButton", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(138f, 138f));
        shutterImg = shutterGo.AddComponent<RawImage>();
        Button shutterBtn = shutterGo.AddComponent<Button>();
        shutterBtn.onClick.AddListener(() =>
        {
            if (hud.CurrentCaptureMode == ARGuidanceHUD.CaptureMode.Photo)
                hud.CapturePhoto();
            else
                hud.ToggleVideoRecording();
        });

        // Recording Duration Pill (above shutter, duration only)
        recDurationGo = CreateRawPill("RecordingDuration", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 246f), new Vector2(150f, 58f), null, out recDurBgImg);
        recDurationText = CreateLabel("DurationText", recDurationGo.transform, "00:00", 28f, FontStyles.Bold, Color.white);
        recDurationGo.SetActive(false);

        // Mode Pill [ Foto | Video ]
        modePillGo = CreateRawPill("ModePill", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(290f, 68f), null, out modePillBgImg);
        HorizontalLayoutGroup hlg = modePillGo.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(6, 6, 6, 6);
        hlg.spacing = 4f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        GameObject fotoGo = CreateRawPill("FotoTab", modePillGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, () => hud.SetCaptureMode(ARGuidanceHUD.CaptureMode.Photo), out fotoTabBgImg);
        fotoTabText = CreateLabel("FotoText", fotoGo.transform, "Foto", 26f, FontStyles.Bold, Color.white);

        GameObject videoGo = CreateRawPill("VideoTab", modePillGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, () => hud.SetCaptureMode(ARGuidanceHUD.CaptureMode.Video), out videoTabBgImg);
        videoTabText = CreateLabel("VideoText", videoGo.transform, "Video", 26f, FontStyles.Bold, new Color(0.78f, 0.74f, 0.68f, 1f));
    }

    private void BuildPreviewOverlay(Transform parent)
    {
        previewOverlayGo = CreateRect("PreviewOverlay", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image bg = previewOverlayGo.AddComponent<Image>();
        bg.color = new Color(0.05f, 0.04f, 0.03f, 0.94f);

        previewTitleText = CreateLabel("PreviewTitle", previewOverlayGo.transform, "Pratinjau Foto", 36f, FontStyles.Bold, Gold);
        RectTransform titleRt = previewTitleText.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(0f, -80f);
        titleRt.sizeDelta = new Vector2(0f, 80f);

        GameObject imgGo = CreateRect("PreviewImage", previewOverlayGo.transform, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(880f, 1180f));
        previewImg = imgGo.AddComponent<RawImage>();

        GameObject saveGo = CreateRawPill("SavePreviewBtn", previewOverlayGo.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(180f, 110f), new Vector2(300f, 96f), () =>
            {
                if (ARGuidanceHUD.IsScreenshotPreviewActive) hud.ConfirmSavePendingScreenshot();
                else hud.ConfirmSavePendingVideo();
            }, out RawImage saveBg);
        saveBg.color = new Color(0.82f, 0.36f, 0.14f, 1f);
        CreateLabel("SaveLbl", saveGo.transform, "Simpan", 30f, FontStyles.Bold, Color.white);

        GameObject discGo = CreateRawPill("DiscardPreviewBtn", previewOverlayGo.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(-180f, 110f), new Vector2(300f, 96f), () =>
            {
                if (ARGuidanceHUD.IsScreenshotPreviewActive) hud.DiscardPendingScreenshot();
                else hud.DiscardPendingVideo();
            }, out RawImage discBg);
        discBg.color = new Color(0.15f, 0.12f, 0.10f, 1f);
        CreateLabel("DiscardLbl", discGo.transform, "Buang", 30f, FontStyles.Bold, Ivory);

        previewOverlayGo.SetActive(false);
    }

    private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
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

    private static GameObject CreateRawPill(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, out RawImage rawImg)
    {
        GameObject go = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
        rawImg = go.AddComponent<RawImage>();
        if (onClick != null)
        {
            Button btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
        }
        return go;
    }

    private static TMP_Text CreateLabel(string name, Transform parent, string text, float fontSize,
        FontStyles style, Color color)
    {
        GameObject go = CreateRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }
}
