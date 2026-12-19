using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full UGUI Canvas implementation of ARGuidanceHUD unified onto the Kelir Dalang Stage
/// design system (DESIGN.md) with dirty-checked updates, landscape adaptation,
/// Escape modal exit, and cardless Gallery onboarding guidance.
/// </summary>
[DisallowMultipleComponent]
public class ARGuidanceHUD_UGUI : MonoBehaviour
{
    private ARGuidanceHUD hud;
    private Canvas canvas;
    private CanvasScaler scaler;
    private CanvasGroup liveHudGroup;

    private int lastScreenW = -1;
    private int lastScreenH = -1;

    // Top bar
    private RectTransform topBarRt;
    private GameObject langPillGo;
    private TMP_Text langLabel;
    private RawImage langFlagImg;
    private GameObject dlBtnGo;
    private RawImage dlBtnImg;
    private GameObject settingsBtnGo;
    private RawImage settingsBgImg;
    private RawImage settingsCogImg;
    private GameObject camSwitchGo;
    private RawImage camSwitchImg;

    // Toast
    private GameObject toastGo;
    private RectTransform toastRt;
    private TMP_Text toastText;

    // Reticle
    private RectTransform reticleRt;
    private RawImage reticleImg;

    // Bottom / Thumb dock & Guidance banner
    private RectTransform dockRt;
    private GameObject bannerGo;
    private RectTransform bannerRt;
    private CanvasGroup bannerGroup;
    private TMP_Text bannerText;
    private Button bannerBtn;
    private float untrackedElapsed = 0f;
    private float trackedBannerElapsed = 0f;
    private GameObject shutterGo;
    private RectTransform shutterRt;
    private RawImage shutterImg;
    private Image shutterCoreImg;
    private GameObject galleryBtnGo;
    private RectTransform galleryBtnRt;
    private RawImage galleryBgImg;
    private RawImage galleryIconImg;
    private GameObject swapCamBtnGo;
    private RectTransform swapCamBtnRt;
    private RawImage swapCamBgImg;
    private RawImage swapCamIconImg;
    private GameObject recDurationGo;
    private RectTransform recDurationRt;
    private TMP_Text recDurationText;
    private GameObject modePillGo;
    private RectTransform modePillRt;
    private RectTransform modeSliderRt;
    private Image modeSliderImg;
    private TMP_Text fotoTabText;
    private TMP_Text videoTabText;
    private float modeSlideT = 0f;

    // Overlays
    private Image flashOverlayImg;
    private GameObject previewOverlayGo;
    private RectTransform previewCardRt;
    private RectTransform previewNavRt;
    private RectTransform previewStageBandRt;
    private RectTransform previewDeckRt;
    private RectTransform previewDeckLeftRuleRt;
    private RectTransform previewShotContainerRt;
    private TMP_Text previewTitleText;
    private RectTransform previewCloseBtnRt;
    private RawImage previewShotImg;
    private AspectRatioFitter previewShotArf;
    private TMP_Text previewInfoText;
    private TMP_Text previewTabExportText;
    private TMP_Text previewTabDetailsText;
    private RectTransform previewTabUnderlineRt;
    private GameObject previewExportPanelGo;
    private GameObject previewDetailsPanelGo;
    private TMP_Text previewSpecFileText;
    private TMP_Text previewSpecResText;
    private TMP_Text previewDetFileLbl;
    private TMP_Text previewDetFileVal;
    private TMP_Text previewDetResLbl;
    private TMP_Text previewDetResVal;
    private TMP_Text previewDetSizeLbl;
    private TMP_Text previewDetSizeVal;
    private TMP_Text previewDetDestLbl;
    private TMP_Text previewDetDestVal;
    private RectTransform previewDiscRt;
    private RectTransform previewSaveRt;
    private TMP_Text previewDiscardText;
    private TMP_Text previewSaveText;
    private int previewActiveTab = 0;
    private int lastPreviewTab = -1;
    private string cachedPreviewFileName = "";
    private int cachedPreviewBytes = 0;

    private GameObject cacheConfirmGo;
    private RectTransform cacheCardRt;
    private TMP_Text cacheTitleText;
    private TMP_Text cacheBodyText;
    private TMP_Text cacheCancelText;
    private TMP_Text cacheConfirmText;

    private GameObject settingsOverlayGo;
    private RectTransform settingsCardRt;
    private RectTransform settingsTitleRt;
    private RectTransform settingsTopRuleRt;
    private RectTransform settingsRow1Rt;
    private RectTransform settingsRule1Rt;
    private RectTransform settingsRow2Rt;
    private RectTransform settingsRule2Rt;
    private RectTransform settingsRow3Rt;
    private RectTransform settingsRule3Rt;
    private RectTransform settingsRow4Rt;
    private RectTransform settingsCloseRt;
    private TMP_Text settingsTitleText;
    private TMP_Text settingsToggleLabel;
    private TMP_Text settingsToggleSub;
    private TMP_Text settingsToggleState;
    private TMP_Text settingsLangLabel;
    private TMP_Text settingsLangSub;
    private TMP_Text settingsLangValue;
    private TMP_Text settingsFpsLabel;
    private TMP_Text settingsFpsSub;
    private TMP_Text settingsFpsValue;
    private GameObject settingsCacheRuleGo;
    private GameObject settingsCacheRowGo;
    private TMP_Text settingsCacheLabel;
    private TMP_Text settingsCacheSub;
    private TMP_Text settingsCacheValue;
    private TMP_Text settingsCloseText;

    // Dirty-check state caches (prevent per-frame allocations and TMP rebuilds)
    private int lastTopLang = -1;
    private int lastLayoutState = -1;
    private string lastToastStr = null;
    private bool lastWasTracked = false;
    private string lastTrackedName = null;
    private int lastBannerVariant = -1;
    private int lastBannerLang = -1;
    private int lastGalleryLang = -1;
    private int lastRecSecond = -1;
    private int lastModeLang = -1;
    private float lastSliderEased = -1f;
    private float lastReticleAlpha = -1f;
    private float lastBannerAlpha = -1f;
    private float lastShutterColorEased = -1f;
    private int lastShutterRecState = -1;
    private int lastSettingsKey = -1;
    private float currentIconAngle = 0f;
    private float lastAppliedIconAngle = float.NaN;
    private int lastCacheLang = -1;
    private bool lastPreviewIsPhoto = false;
    private int lastPreviewLang = -1;
    private Texture lastPreviewTex = null;

    private static readonly Color Ivory = WayangKelirUI.ParchmentIvory;
    private static readonly Color BodyParchment = WayangKelirUI.BodyParchment;
    private static readonly Color MutedParchment = WayangKelirUI.MutedParchment;
    private static readonly Color Gold = WayangKelirUI.BrassAccent;
    private static readonly Color SoftGold = new Color(1.0f, 0.92f, 0.65f, 1f);
    private static readonly Color HintIvory = WayangKelirUI.BodyParchment;

    private void Start()
    {
        hud = GetComponent<ARGuidanceHUD>();
        if (hud == null || !hud.UseUGUI)
        {
            enabled = false;
            return;
        }
        EnsureEventSystem();
        BuildCanvas();
    }

    public static void EnsureEventSystem()
    {
        WayangKelirUI.EnsureEventSystem();
    }

    private void Update()
    {
        if (hud == null || canvas == null) return;

        if (hud.HideUIForCapture)
        {
            if (canvas.enabled) canvas.enabled = false;
            return;
        }
        if (!canvas.enabled) canvas.enabled = true;

        ApplyOrientationLayout();
        UpdateIconRotation();

        // Camera flash
        if (flashOverlayImg != null)
        {
            bool showFlash = hud.FlashAlpha > 0.01f;
            flashOverlayImg.gameObject.SetActive(showFlash);
            if (showFlash) flashOverlayImg.color = new Color(1f, 1f, 1f, hud.FlashAlpha);
        }

        bool modalActive = StartupAssetDownloader.IsModalActive || WayangCardGallery.IsOpen;
        bool showPhotoPrev = ARGuidanceHUD.IsScreenshotPreviewActive && hud.PendingScreenshotTex != null;
        bool showVideoPrev = hud.IsVideoPreviewActive;
        bool showCacheConf = hud.IsCacheConfirmOpen;
        bool showSettings = hud.IsSettingsOpen;

        if (modalActive)
        {
            SetLiveHudVisible(false);
            if (previewOverlayGo != null) previewOverlayGo.SetActive(false);
            if (cacheConfirmGo != null) cacheConfirmGo.SetActive(false);
            if (settingsOverlayGo != null) settingsOverlayGo.SetActive(false);
            return;
        }

        // Escape / Android Back exits active HUD overlay cleanly
        if (WayangKelirUI.WasEscapePressedThisFrame())
        {
            if (showCacheConf) { hud.CloseCacheConfirm(); return; }
            if (showSettings) { hud.CloseSettings(); return; }
            if (showPhotoPrev) { hud.DiscardPendingScreenshot(); return; }
            if (showVideoPrev) { hud.DiscardPendingVideo(); return; }
        }

        if (showPhotoPrev || showVideoPrev)
        {
            SetLiveHudVisible(false);
            if (cacheConfirmGo != null) cacheConfirmGo.SetActive(false);
            if (settingsOverlayGo != null) settingsOverlayGo.SetActive(false);
            if (previewOverlayGo != null && !previewOverlayGo.activeSelf)
            {
                previewActiveTab = 0;
                lastPreviewTab = -1;
            }
            UpdatePreviewOverlay(showPhotoPrev);
            return;
        }

        if (showCacheConf)
        {
            SetLiveHudVisible(false);
            if (previewOverlayGo != null) previewOverlayGo.SetActive(false);
            if (settingsOverlayGo != null) settingsOverlayGo.SetActive(false);
            UpdateCacheConfirmOverlay();
            return;
        }

        if (showSettings)
        {
            SetLiveHudVisible(false);
            if (previewOverlayGo != null) previewOverlayGo.SetActive(false);
            if (cacheConfirmGo != null) cacheConfirmGo.SetActive(false);
            UpdateSettingsOverlay();
            return;
        }

        if (previewOverlayGo != null) previewOverlayGo.SetActive(false);
        if (cacheConfirmGo != null) cacheConfirmGo.SetActive(false);
        if (settingsOverlayGo != null) settingsOverlayGo.SetActive(false);
        SetLiveHudVisible(true);

        UpdateLiveHud();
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
        scaler.referenceResolution = landscape ? new Vector2(1020f, 574f) : new Vector2(480f, 854f);
        scaler.matchWidthOrHeight = landscape ? 1f : 0.15f;

        // Keep HUD element positions consistent across portrait and landscape;
        // only the icons rotate to follow orientation rather than relocating controls.
        if (topBarRt != null)
        {
            topBarRt.anchoredPosition = new Vector2(0f, -12f);
            topBarRt.sizeDelta = new Vector2(-36f, 88f);
        }
        if (toastRt != null)
        {
            toastRt.anchoredPosition = new Vector2(0f, -114f);
            toastRt.sizeDelta = new Vector2(432f, 60f);
        }
        if (reticleRt != null)
        {
            reticleRt.anchoredPosition = new Vector2(0f, 70f);
            reticleRt.sizeDelta = new Vector2(244f, 312f);
        }
        if (bannerRt != null)
        {
            bannerRt.anchorMin = new Vector2(0.5f, 0f);
            bannerRt.anchorMax = new Vector2(0.5f, 0f);
            bannerRt.pivot = new Vector2(0.5f, 0f);
            bannerRt.anchoredPosition = new Vector2(0f, 272f);
            bannerRt.sizeDelta = new Vector2(440f, 62f);
        }
        if (dockRt != null)
        {
            dockRt.anchorMin = new Vector2(0.5f, 0f);
            dockRt.anchorMax = new Vector2(0.5f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = new Vector2(0f, 16f);
            dockRt.sizeDelta = new Vector2(456f, 250f);
        }
        if (modePillRt != null)
        {
            modePillRt.anchoredPosition = new Vector2(0f, 6f);
            modePillRt.sizeDelta = new Vector2(288f, 64f);
        }
        if (shutterRt != null)
        {
            shutterRt.anchoredPosition = new Vector2(0f, 82f);
            shutterRt.sizeDelta = new Vector2(134f, 134f);
        }
        if (galleryBtnRt != null)
        {
            galleryBtnRt.anchoredPosition = new Vector2(-158f, 149f);
            galleryBtnRt.sizeDelta = new Vector2(86f, 86f);
        }
        if (swapCamBtnRt != null)
        {
            swapCamBtnRt.anchoredPosition = new Vector2(158f, 149f);
            swapCamBtnRt.sizeDelta = new Vector2(86f, 86f);
        }
        if (recDurationRt != null)
        {
            recDurationRt.anchoredPosition = new Vector2(0f, 232f);
            recDurationRt.sizeDelta = new Vector2(150f, 56f);
        }
        if (previewNavRt != null)
        {
            previewNavRt.sizeDelta = new Vector2(0f, landscape ? 74f : 92f);
        }
        if (previewStageBandRt != null)
        {
            if (landscape)
            {
                previewStageBandRt.anchorMin = new Vector2(0f, 0f);
                previewStageBandRt.anchorMax = new Vector2(0.58f, 1f);
                previewStageBandRt.offsetMin = Vector2.zero;
                previewStageBandRt.offsetMax = new Vector2(0f, -74f);
            }
            else
            {
                previewStageBandRt.anchorMin = Vector2.zero;
                previewStageBandRt.anchorMax = Vector2.one;
                previewStageBandRt.offsetMin = new Vector2(0f, 380f);
                previewStageBandRt.offsetMax = new Vector2(0f, -92f);
            }
        }
        if (previewDeckRt != null)
        {
            if (landscape)
            {
                previewDeckRt.anchorMin = new Vector2(0.58f, 0f);
                previewDeckRt.anchorMax = new Vector2(1f, 1f);
                previewDeckRt.pivot = new Vector2(0.5f, 0.5f);
                previewDeckRt.offsetMin = Vector2.zero;
                previewDeckRt.offsetMax = new Vector2(0f, -74f);
            }
            else
            {
                previewDeckRt.anchorMin = new Vector2(0f, 0f);
                previewDeckRt.anchorMax = new Vector2(1f, 0f);
                previewDeckRt.pivot = new Vector2(0.5f, 0f);
                previewDeckRt.anchoredPosition = Vector2.zero;
                previewDeckRt.sizeDelta = new Vector2(0f, 380f);
            }
        }
        if (previewDeckLeftRuleRt != null)
        {
            previewDeckLeftRuleRt.gameObject.SetActive(landscape);
        }
        if (previewShotContainerRt != null)
        {
            previewShotContainerRt.offsetMin = landscape ? new Vector2(22f, 18f) : new Vector2(36f, 22f);
            previewShotContainerRt.offsetMax = landscape ? new Vector2(-22f, -18f) : new Vector2(-36f, -22f);
        }

        if (cacheCardRt != null)
        {
            cacheCardRt.sizeDelta = landscape ? new Vector2(540f, 270f) : new Vector2(448f, 290f);
        }
        if (settingsCardRt != null)
        {
            lastSettingsKey = -1; // Force crisp size recalculation on orientation switch
        }
    }

    private float GetTargetIconRotationAngle()
    {
        DeviceOrientation devOri = Input.deviceOrientation;
        if (devOri == DeviceOrientation.LandscapeLeft) return 90f;
        if (devOri == DeviceOrientation.LandscapeRight) return -90f;
        if (devOri == DeviceOrientation.PortraitUpsideDown) return 180f;
        if (devOri == DeviceOrientation.Portrait) return 0f;

        if (Screen.width > Screen.height * 1.05f)
            return Screen.orientation == ScreenOrientation.LandscapeRight ? -90f : 90f;

        return 0f;
    }

    private void UpdateIconRotation()
    {
        float targetAngle = GetTargetIconRotationAngle();
        currentIconAngle = Mathf.LerpAngle(currentIconAngle, targetAngle, Mathf.Clamp01(Time.unscaledDeltaTime * 12f));
        if (Mathf.Abs(Mathf.DeltaAngle(currentIconAngle, targetAngle)) < 0.1f)
            currentIconAngle = targetAngle;

        if (!float.IsNaN(lastAppliedIconAngle) && Mathf.Abs(Mathf.DeltaAngle(currentIconAngle, lastAppliedIconAngle)) < 0.05f)
            return;
        lastAppliedIconAngle = currentIconAngle;

        Quaternion rot = Quaternion.Euler(0f, 0f, currentIconAngle);
        if (settingsCogImg != null) settingsCogImg.rectTransform.localRotation = rot;
        if (galleryIconImg != null) galleryIconImg.rectTransform.localRotation = rot;
        if (swapCamIconImg != null) swapCamIconImg.rectTransform.localRotation = rot;
        if (dlBtnImg != null) dlBtnImg.rectTransform.localRotation = rot;
        if (camSwitchImg != null) camSwitchImg.rectTransform.localRotation = rot;
        if (shutterCoreImg != null) shutterCoreImg.rectTransform.localRotation = rot;
    }

    private void SetLiveHudVisible(bool visible)
    {
        if (liveHudGroup == null) return;
        float targetAlpha = visible ? (hud != null ? hud.PairInteractionHudDim : 1f) : 0f;
        if (Mathf.Abs(liveHudGroup.alpha - targetAlpha) > 0.001f)
            liveHudGroup.alpha = Mathf.MoveTowards(liveHudGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 4f);
        liveHudGroup.blocksRaycasts = visible;
        liveHudGroup.interactable = visible;
    }

    private void UpdateLiveHud()
    {
        int lang = LanguageSwitcher.GlobalLanguageIndex;

        // 1. Language Pill
        if (langPillGo != null && langPillGo.activeSelf != hud.ShowLanguageButton)
            langPillGo.SetActive(hud.ShowLanguageButton);
        if (hud.ShowLanguageButton && lang != lastTopLang)
        {
            hud.GetLanguagePillInfo(out Texture2D flagTex, out string code);
            if (langFlagImg != null && flagTex != null) langFlagImg.texture = flagTex;
            if (langLabel != null) langLabel.text = code;
        }

        // 2. Top-Right Action Buttons (recalculate packed offsets only when flags or language change)
        bool showCam = false;
#if !UNITY_WEBGL
        showCam = hud.ShowCameraSwitchButton && !hud.IsZapparScene && !hud.HasMindARBridge;
#endif
        bool isRec = hud.IsRecordingVideo;
        bool showSettingsBtn = !isRec;
        bool showDl = !isRec && !StartupAssetDownloader.AreAllModelsCached();
        bool showCamBtn = showCam && !isRec;

        int layoutState = (showSettingsBtn ? 1 : 0) | (showDl ? 2 : 0) | (showCamBtn ? 4 : 0);
        if (layoutState != lastLayoutState || lang != lastTopLang)
        {
            lastLayoutState = layoutState;
            float rightOffsetX = 0f;
            const float topBtnGap = 14f;

            if (settingsBtnGo != null)
            {
                settingsBtnGo.SetActive(showSettingsBtn);
                if (showSettingsBtn)
                {
                    ((RectTransform)settingsBtnGo.transform).anchoredPosition = new Vector2(rightOffsetX, 0f);
                    rightOffsetX -= 84f + topBtnGap;
                    if (settingsBgImg != null && settingsBgImg.texture == null)
                        settingsBgImg.texture = MakeCircleBtnBgTex(96);
                }
            }

            if (dlBtnGo != null)
            {
                dlBtnGo.SetActive(showDl);
                if (showDl)
                {
                    ((RectTransform)dlBtnGo.transform).anchoredPosition = new Vector2(rightOffsetX, 0f);
                    rightOffsetX -= 88f + topBtnGap;
                    if (dlBtnImg != null && dlBtnImg.texture == null && hud.DownloadIconTex != null)
                        dlBtnImg.texture = hud.DownloadIconTex;
                }
            }

            if (camSwitchGo != null)
            {
                camSwitchGo.SetActive(showCamBtn);
                if (showCamBtn)
                {
                    ((RectTransform)camSwitchGo.transform).anchoredPosition = new Vector2(rightOffsetX, 0f);
                    if (camSwitchImg != null && camSwitchImg.texture == null && hud.CameraSwitchIconTex != null)
                        camSwitchImg.texture = hud.CameraSwitchIconTex;
                }
            }
        }
        if (hud.ShowLanguageButton)
        {
            lastTopLang = lang;
        }

        // 3. Toast Banner
        if (toastGo != null)
        {
            bool hasToast = hud.ToastTimer > 0f && !string.IsNullOrEmpty(hud.ToastMessage);
            if (toastGo.activeSelf != hasToast) toastGo.SetActive(hasToast);
            if (hasToast && toastText != null && hud.ToastMessage != lastToastStr)
            {
                lastToastStr = hud.ToastMessage;
                toastText.text = lastToastStr;
            }
        }

        // 4. Center AR Reticle
        if (reticleImg != null)
        {
            if (reticleImg.texture == null && hud.ReticleTex != null) reticleImg.texture = hud.ReticleTex;
            bool showRet = hud.ShowCenterReticle && hud.ReticleAlpha > 0.01f && !isRec;
            if (reticleImg.gameObject.activeSelf != showRet) reticleImg.gameObject.SetActive(showRet);
            if (showRet && Mathf.Abs(hud.ReticleAlpha - lastReticleAlpha) > 0.002f)
            {
                lastReticleAlpha = hud.ReticleAlpha;
                reticleImg.color = new Color(1f, 1f, 1f, lastReticleAlpha);
            }
        }

        // 5. Bottom Guidance Banner (shows tracked name for 1s then fades out; untracked nudge after 3.5s)
        bool tracked = hud.IsCardTracked;
        if (tracked && !isRec)
        {
            if (!lastWasTracked || hud.CurrentTrackedName != lastTrackedName)
                trackedBannerElapsed = 0f;
            else
                trackedBannerElapsed += Time.unscaledDeltaTime;
            untrackedElapsed = 0f;
        }
        else
        {
            trackedBannerElapsed = 0f;
            lastWasTracked = false;
            if (!isRec) untrackedElapsed += Time.unscaledDeltaTime;
            else untrackedElapsed = 0f;
        }

        if (bannerGo != null)
        {
            float targetBanAlpha = tracked
                ? Mathf.Clamp01(1f - (trackedBannerElapsed - 1.0f) * 3.5f)
                : hud.HintAlpha;
            bool showBan = hud.ShowTrackingHint && targetBanAlpha > 0.01f && !isRec;
            if (bannerGo.activeSelf != showBan) bannerGo.SetActive(showBan);
            if (showBan)
            {
                if (Mathf.Abs(targetBanAlpha - lastBannerAlpha) > 0.002f)
                {
                    lastBannerAlpha = targetBanAlpha;
                    bannerGroup.alpha = targetBanAlpha;
                }
                int variant = tracked ? 0 : (untrackedElapsed >= 3.5f ? 2 : 1);
                if (bannerBtn != null) bannerBtn.interactable = variant == 2;

                if (variant != lastBannerVariant || lang != lastBannerLang ||
                    (tracked && hud.CurrentTrackedName != lastTrackedName) || tracked != lastWasTracked)
                {
                    lastBannerVariant = variant;
                    lastBannerLang = lang;
                    lastWasTracked = tracked;
                    lastTrackedName = hud.CurrentTrackedName;

                    if (tracked)
                    {
                        bannerText.text = hud.CurrentTrackedName;
                        bannerText.color = Gold;
                        bannerText.fontStyle = FontStyles.Bold;
                    }
                    else if (variant == 2)
                    {
                        bannerText.text = lang == 1
                            ? "No card? Open Gallery  •  2 cards = Duel"
                            : (lang == 2 ? "Tanpa kertu? Bukak Galeri  •  2 kertu = Tandhing" : "Tanpa kartu? Buka Galeri  •  2 kartu = Duel");
                        bannerText.color = SoftGold;
                        bannerText.fontStyle = FontStyles.Normal;
                    }
                    else
                    {
                        bannerText.text = lang == 1
                            ? "Point camera at Wayang card"
                            : (lang == 2 ? "Arahna kamera marang kertu Wayang" : "Arahkan kamera ke kartu Wayang");
                        bannerText.color = HintIvory;
                        bannerText.fontStyle = FontStyles.Normal;
                    }
                }
            }
        }

        // 6. Gallery + Shutter + Swap Camera (Zappar only) + Recording Duration + Mode Pill
        if (galleryBtnGo != null)
        {
            bool showGal = !isRec;
            if (galleryBtnGo.activeSelf != showGal) galleryBtnGo.SetActive(showGal);
        }
        if (swapCamBtnGo != null)
        {
            bool showSwap = (hud.IsZapparScene || hud.HasMindARBridge) && !isRec;
            if (swapCamBtnGo.activeSelf != showSwap) swapCamBtnGo.SetActive(showSwap);
        }
        if (shutterGo != null && shutterGo.activeSelf != hud.ShowSnapshotButton)
            shutterGo.SetActive(hud.ShowSnapshotButton);

        if (hud.ShowSnapshotButton)
        {
            float targetT = (hud.CurrentCaptureMode == ARGuidanceHUD.CaptureMode.Photo) ? 0f : 1f;
            modeSlideT = Mathf.MoveTowards(modeSlideT, targetT, Time.unscaledDeltaTime * 4.5f);
            float eased = Mathf.SmoothStep(0f, 1f, modeSlideT);

            if (shutterImg != null && shutterCoreImg != null)
            {
                int recState = isRec ? 1 : 0;
                if (isRec)
                {
                    if (lastShutterRecState != recState)
                    {
                        lastShutterRecState = recState;
                        shutterImg.texture = hud.VideoStopIconTex;
                        shutterImg.enabled = true;
                        shutterCoreImg.enabled = false;
                    }
                }
                else
                {
                    if (lastShutterRecState != recState || Mathf.Abs(eased - lastShutterColorEased) > 0.002f)
                    {
                        lastShutterRecState = recState;
                        lastShutterColorEased = eased;
                        shutterImg.texture = MakeShutterRingTex(96);
                        shutterImg.enabled = true;
                        shutterCoreImg.enabled = true;
                        shutterCoreImg.color = Color.Lerp(Color.white, new Color(0.90f, 0.16f, 0.16f, 1f), eased);
                    }
                }
            }

            if (recDurationGo != null)
            {
                if (recDurationGo.activeSelf != isRec)
                {
                    recDurationGo.SetActive(isRec);
                    lastRecSecond = -1;
                }
                if (isRec && recDurationText != null)
                {
                    int wholeSecs = Mathf.FloorToInt(Mathf.Max(0f, Time.realtimeSinceStartup - hud.VideoRecordStartTime));
                    if (wholeSecs != lastRecSecond)
                    {
                        lastRecSecond = wholeSecs;
                        recDurationText.text = $"{wholeSecs / 60:00}:{wholeSecs % 60:00}";
                    }
                }
            }

            if (modePillGo != null)
            {
                bool showPill = !isRec;
                if (modePillGo.activeSelf != showPill) modePillGo.SetActive(showPill);

                if (showPill && (Mathf.Abs(eased - lastSliderEased) > 0.001f || lang != lastModeLang))
                {
                    lastSliderEased = eased;
                    lastModeLang = lang;
                    if (modeSliderRt != null)
                    {
                        modeSliderRt.anchorMin = new Vector2(Mathf.Lerp(0.02f, 0.50f, eased), 0.09f);
                        modeSliderRt.anchorMax = new Vector2(Mathf.Lerp(0.50f, 0.98f, eased), 0.91f);
                        modeSliderRt.offsetMin = Vector2.zero;
                        modeSliderRt.offsetMax = Vector2.zero;
                    }

                    Color activeInk = WayangKelirUI.DrawerTeak;
                    Color inactiveInk = MutedParchment;
                    if (fotoTabText != null)
                    {
                        fotoTabText.text = lang == 1 ? "Photo" : "Foto";
                        fotoTabText.color = Color.Lerp(activeInk, inactiveInk, eased);
                    }
                    if (videoTabText != null)
                    {
                        videoTabText.color = Color.Lerp(inactiveInk, activeInk, eased);
                    }
                }
            }
        }
        else
        {
            if (recDurationGo != null && recDurationGo.activeSelf) recDurationGo.SetActive(false);
            if (modePillGo != null && modePillGo.activeSelf) modePillGo.SetActive(false);
        }
    }

    private void UpdatePreviewOverlay(bool isPhoto)
    {
        if (previewOverlayGo == null) return;
        if (!previewOverlayGo.activeSelf) previewOverlayGo.SetActive(true);

        int l = LanguageSwitcher.GlobalLanguageIndex;
        Texture2D tex = isPhoto ? hud.PendingScreenshotTex : hud.PendingVideoThumbTex;
        if (!isPhoto && hud.PendingVideoGifFrames != null && hud.PendingVideoGifFrames.Count > 0)
        {
            int frameIdx = Mathf.FloorToInt(Time.realtimeSinceStartup * 5f) % hud.PendingVideoGifFrames.Count;
            tex = hud.PendingVideoGifFrames[frameIdx];
        }

        string fileName = isPhoto
            ? (!string.IsNullOrEmpty(hud.PendingScreenshotFileName) ? hud.PendingScreenshotFileName : "WayangAR_Capture.png")
            : (!string.IsNullOrEmpty(hud.PendingVideoFileName) ? hud.PendingVideoFileName : "WayangAR_Video.mp4");
        int byteCount = isPhoto ? hud.PendingScreenshotByteCount : 0;

        bool texChanged = tex != lastPreviewTex || fileName != cachedPreviewFileName || byteCount != cachedPreviewBytes;

        if (texChanged)
        {
            lastPreviewTex = tex;
            cachedPreviewFileName = fileName;
            cachedPreviewBytes = byteCount;

            previewShotImg.texture = tex;
            previewShotImg.uvRect = new Rect(0f, 0f, 1f, 1f);
            if (previewShotArf != null && tex != null && tex.height > 0)
                previewShotArf.aspectRatio = (float)tex.width / tex.height;

            string dimText = tex != null ? $"{tex.width} \u00d7 {tex.height}" : (isPhoto ? "PNG" : "VIDEO");
            if (previewSpecFileText != null) previewSpecFileText.text = fileName;
            if (previewSpecResText != null) previewSpecResText.text = dimText;
            if (previewDetFileVal != null) previewDetFileVal.text = fileName;
            if (previewDetResVal != null) previewDetResVal.text = tex != null ? $"{tex.width} \u00d7 {tex.height} px" : "-";
            if (previewDetSizeVal != null)
            {
                string fmt = isPhoto ? "PNG" : (fileName.EndsWith(".webm", System.StringComparison.OrdinalIgnoreCase) ? "WebM" : "MP4");
                string sizeStr = byteCount > 0 ? FormatByteSize(byteCount) : "";
                previewDetSizeVal.text = string.IsNullOrEmpty(sizeStr) ? fmt : $"{fmt} \u00b7 {sizeStr}";
            }
        }

        bool hasTex = tex != null;
        if (previewShotImg != null && previewShotImg.gameObject.activeSelf != hasTex)
            previewShotImg.gameObject.SetActive(hasTex);
        if (previewInfoText != null)
        {
            if (hasTex)
            {
                if (previewInfoText.gameObject.activeSelf)
                    previewInfoText.gameObject.SetActive(false);
            }
            else
            {
                if (!previewInfoText.gameObject.activeSelf)
                    previewInfoText.gameObject.SetActive(true);
                previewInfoText.text = isPhoto
                    ? (l == 1 ? "Preview unavailable" : (l == 2 ? "Pratinjau ora kasedhiya" : "Pratinjau tidak tersedia"))
                    : $"{fileName}\n" + (l == 1 ? "Video ready to save" : (l == 2 ? "Video siap disimpen" : "Video siap disimpan"));
            }
        }

        if (l != lastPreviewLang || isPhoto != lastPreviewIsPhoto || previewActiveTab != lastPreviewTab)
        {
            lastPreviewLang = l;
            lastPreviewIsPhoto = isPhoto;
            lastPreviewTab = previewActiveTab;

            if (isPhoto)
            {
                previewTitleText.text = l == 1 ? "Save Photo" : (l == 2 ? "Simpen Foto" : "Simpan Foto");
                if (previewTabExportText != null)
                    previewTabExportText.text = l == 1 ? "Export Photo" : "Ekspor Foto";
                if (previewSaveText != null)
                    previewSaveText.text = l == 1 ? "Save Photo" : (l == 2 ? "Simpen Foto" : "Simpan Foto");
            }
            else
            {
                previewTitleText.text = l == 1 ? "Save Video" : (l == 2 ? "Simpen Video" : "Simpan Video");
                if (previewTabExportText != null)
                    previewTabExportText.text = l == 1 ? "Export Video" : "Ekspor Video";
                if (previewSaveText != null)
                    previewSaveText.text = l == 1 ? "Save Video" : (l == 2 ? "Simpen Video" : "Simpan Video");
            }

            if (previewTabDetailsText != null)
                previewTabDetailsText.text = l == 1 ? "File Details" : (l == 2 ? "Rincian Berkas" : "Detail Berkas");
            if (previewDiscardText != null)
                previewDiscardText.text = l == 1 ? "Cancel" : "Batal";

            if (previewDetFileLbl != null) previewDetFileLbl.text = l == 1 ? "Filename" : (l == 2 ? "Jeneng Berkas" : "Nama Berkas");
            if (previewDetResLbl != null) previewDetResLbl.text = l == 1 ? "Dimensions" : "Dimensi";
            if (previewDetSizeLbl != null) previewDetSizeLbl.text = l == 1 ? "Format & Size" : (l == 2 ? "Format & Ukuran" : "Format & Ukuran");
            if (previewDetDestLbl != null) previewDetDestLbl.text = l == 1 ? "Destination" : (l == 2 ? "Tujuan Simpen" : "Tujuan Simpan");
            if (previewDetDestVal != null)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                previewDetDestVal.text = l == 1 ? "Browser Share / Download" : "Bagikan / Unduh Browser";
#elif UNITY_ANDROID && !UNITY_EDITOR
                previewDetDestVal.text = l == 1 ? "Device Gallery" : "Galeri Perangkat";
#else
                previewDetDestVal.text = "Pictures / WayangAR";
#endif
            }

            bool exportActive = previewActiveTab == 0;
            if (previewExportPanelGo != null) previewExportPanelGo.SetActive(exportActive);
            if (previewDetailsPanelGo != null) previewDetailsPanelGo.SetActive(!exportActive);

            if (previewTabExportText != null)
            {
                previewTabExportText.color = exportActive ? Ivory : MutedParchment;
                previewTabExportText.fontStyle = exportActive ? FontStyles.Bold : FontStyles.Normal;
            }
            if (previewTabDetailsText != null)
            {
                previewTabDetailsText.color = !exportActive ? Ivory : MutedParchment;
                previewTabDetailsText.fontStyle = !exportActive ? FontStyles.Bold : FontStyles.Normal;
            }
            if (previewTabUnderlineRt != null)
            {
                previewTabUnderlineRt.anchorMin = exportActive ? new Vector2(0f, 0f) : new Vector2(0.5f, 0f);
                previewTabUnderlineRt.anchorMax = exportActive ? new Vector2(0.5f, 0f) : new Vector2(1f, 0f);
            }
        }
    }

    private void UpdateCacheConfirmOverlay()
    {
        if (cacheConfirmGo == null) return;
        if (!cacheConfirmGo.activeSelf) cacheConfirmGo.SetActive(true);

        int l = LanguageSwitcher.GlobalLanguageIndex;
        if (l == lastCacheLang) return;
        lastCacheLang = l;

        cacheTitleText.text = l == 1 ? "Clear Model Cache?" : (l == 2 ? "Busak Cache Model?" : "Hapus Cache Model?");
        cacheBodyText.text = l == 1
            ? "3D models will be re-downloaded."
            : (l == 2 ? "Model 3D bakal diundhuh maneh." : "Model 3D akan diunduh ulang.");
        cacheCancelText.text = l == 1 ? "Cancel" : "Batal";
        cacheConfirmText.text = l == 1 ? "Clear" : (l == 2 ? "Busak" : "Hapus");
    }

    private void UpdateSettingsOverlay()
    {
        if (settingsOverlayGo == null) return;
        if (!settingsOverlayGo.activeSelf) settingsOverlayGo.SetActive(true);

        int l = LanguageSwitcher.GlobalLanguageIndex;
        bool on = hud.HideExtraCardUI;
        int fpsPreset = ARAppOptimizer.GetSavedFpsCap();
        int cached = 0;
        bool showCacheRow = false;
#if !UNITY_WEBGL || UNITY_EDITOR
        cached = StartupAssetDownloader.GetCachedModelCount();
        showCacheRow = cached > 0;
#endif
        bool landscape = Screen.width > Screen.height * 1.05f;
        int fpsKey = fpsPreset == 30 ? 0 : (fpsPreset == 60 ? 1 : 2);
        int key = l + (on ? 8 : 0) + (showCacheRow ? 16 : 0) + (landscape ? 32 : 0) + (fpsKey * 64) + (cached * 256);
        if (key == lastSettingsKey) return;
        lastSettingsKey = key;

        settingsTitleText.text = l == 1 ? "Settings" : (l == 2 ? "Setelan" : "Pengaturan");

        settingsToggleLabel.text = l == 1
            ? "Hide 3D Objects"
            : (l == 2 ? "Singidake Objek 3D" : "Sembunyikan Objek 3D");
        settingsToggleSub.text = l == 1
            ? "Keep only 3D card & Wayang model"
            : (l == 2 ? "Sisakake kertu 3D & modhèl Wayang" : "Sisakan kartu 3D & model Wayang saja");
        settingsToggleState.text = on
            ? (l == 1 ? "ON" : (l == 2 ? "Urip" : "Aktif"))
            : (l == 1 ? "OFF" : (l == 2 ? "Paten" : "Mati"));
        settingsToggleState.color = on ? Gold : MutedParchment;

        settingsLangLabel.text = l == 1 ? "Language" : (l == 2 ? "Basa" : "Bahasa");
        settingsLangSub.text = l == 1
            ? "Tap to switch app language"
            : (l == 2 ? "Tutul kangge ganti basa" : "Ketuk untuk ganti bahasa");
        settingsLangValue.text = l == 1 ? "EN" : (l == 2 ? "JV" : "ID");

        settingsFpsLabel.text = l == 1 ? "FPS Cap" : (l == 2 ? "Wates FPS" : "Batas FPS");
        settingsFpsSub.text = l == 1
            ? "Tap to switch 30, 60, or Max FPS"
            : (l == 2 ? "Tutul kanggo pilih 30, 60, utawa Maks" : "Ketuk untuk pilih 30, 60, atau Maks");
        settingsFpsValue.text = fpsPreset == 0
            ? (l == 1 ? "Max" : "Maks")
            : $"{fpsPreset} FPS";
        settingsFpsValue.color = fpsPreset == 30 ? MutedParchment : Gold;

        // Orientation-aware spacing so all rows fit cleanly without overflow
        float rowH = landscape ? 72f : 92f;
        float topRuleY = landscape ? -60f : -74f;
        float r1Y = topRuleY - 4f;
        float mid1Y = r1Y - rowH - 2f;
        float r2Y = mid1Y - 4f;
        float mid2Y = r2Y - rowH - 2f;
        float r3Y = mid2Y - 4f;
        float mid3Y = r3Y - rowH - 2f;
        float r4Y = mid3Y - 4f;

        if (settingsTitleRt != null)
        {
            settingsTitleRt.anchoredPosition = new Vector2(0f, landscape ? -10f : -16f);
            settingsTitleRt.sizeDelta = new Vector2(-48f, landscape ? 44f : 52f);
        }
        if (settingsTopRuleRt != null) settingsTopRuleRt.anchoredPosition = new Vector2(0f, topRuleY);
        if (settingsRow1Rt != null) { settingsRow1Rt.anchoredPosition = new Vector2(0f, r1Y); settingsRow1Rt.sizeDelta = new Vector2(-40f, rowH); }
        if (settingsRule1Rt != null) settingsRule1Rt.anchoredPosition = new Vector2(0f, mid1Y);
        if (settingsRow2Rt != null) { settingsRow2Rt.anchoredPosition = new Vector2(0f, r2Y); settingsRow2Rt.sizeDelta = new Vector2(-40f, rowH); }
        if (settingsRule2Rt != null) settingsRule2Rt.anchoredPosition = new Vector2(0f, mid2Y);
        if (settingsRow3Rt != null) { settingsRow3Rt.anchoredPosition = new Vector2(0f, r3Y); settingsRow3Rt.sizeDelta = new Vector2(-40f, rowH); }
        if (settingsRule3Rt != null) settingsRule3Rt.anchoredPosition = new Vector2(0f, mid3Y);
        if (settingsRow4Rt != null) { settingsRow4Rt.anchoredPosition = new Vector2(0f, r4Y); settingsRow4Rt.sizeDelta = new Vector2(-40f, rowH); }
        if (settingsCloseRt != null)
        {
            settingsCloseRt.anchoredPosition = new Vector2(0f, landscape ? 16f : 22f);
            settingsCloseRt.sizeDelta = new Vector2(220f, 64f);
        }

        if (settingsCacheRowGo != null)
        {
            settingsCacheRowGo.SetActive(showCacheRow);
            if (settingsCacheRuleGo != null) settingsCacheRuleGo.SetActive(showCacheRow);
            if (settingsCardRt != null)
            {
                float cardW = landscape ? 580f : 448f;
                float cardH = landscape ? (showCacheRow ? 472f : 398f) : (showCacheRow ? 566f : 468f);
                settingsCardRt.sizeDelta = new Vector2(cardW, cardH);
            }
            if (showCacheRow)
            {
                int total = StartupAssetDownloader.AllModels.Length;
                settingsCacheLabel.text = l == 1 ? "Model Cache" : (l == 2 ? "Cache Modhèl" : "Cache Model");
                settingsCacheSub.text = l == 1 ? "Tap to free local 3D storage" : (l == 2 ? "Tutul kanggo mbusak cache 3D" : "Ketuk untuk hapus penyimpanan 3D");
                string clearWord = l == 1 ? "Clear" : (l == 2 ? "Busak" : "Hapus");
                settingsCacheValue.text = $"{cached}/{total} • {clearWord}";
            }
        }

        settingsCloseText.text = l == 1 ? "Close" : "Tutup";
    }

    private void BuildCanvas()
    {
        GameObject canvasGo = new GameObject("WayangAR_HUD_Canvas");
        canvasGo.transform.SetParent(transform, false);

        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(574f, 1020f);
        scaler.matchWidthOrHeight = 0.25f;

        canvasGo.AddComponent<GraphicRaycaster>();

        GameObject liveGo = CreateRect("LiveHUD", canvasGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        liveGo.AddComponent<SafeAreaFitter>();
        liveHudGroup = liveGo.AddComponent<CanvasGroup>();

        BuildReticle(liveGo.transform);
        BuildTopBar(liveGo.transform);
        BuildToast(liveGo.transform);
        BuildGuidanceBanner(liveGo.transform);
        BuildBottomDock(liveGo.transform);

        BuildPreviewOverlay(canvasGo.transform);
        BuildCacheConfirmOverlay(canvasGo.transform);
        BuildSettingsOverlay(canvasGo.transform);

        GameObject flashGo = CreateRect("FlashOverlay", canvasGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        flashOverlayImg = flashGo.AddComponent<Image>();
        flashOverlayImg.color = Color.clear;
        flashOverlayImg.raycastTarget = false;
        flashGo.SetActive(false);

        ApplyOrientationLayout(true);
    }

    private void BuildReticle(Transform parent)
    {
        GameObject retGo = CreateRect("ARReticle", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(244f, 312f));
        reticleRt = retGo.GetComponent<RectTransform>();
        reticleImg = retGo.AddComponent<RawImage>();
        reticleImg.raycastTarget = false;
    }

    private void BuildTopBar(Transform parent)
    {
        GameObject topBar = CreateRect("TopBar", parent, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-36f, 88f));
        topBarRt = topBar.GetComponent<RectTransform>();

        // Left: Language Pill
        langPillGo = CreateKelirControl("LanguagePill", topBar.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), Vector2.zero, new Vector2(180f, 84f),
            WayangKelirUI.DrawerTeak, WayangKelirUI.BrassHairline, () => hud.TriggerLanguageButton(), out _, true);

        GameObject flagGo = CreateRect("FlagIcon", langPillGo.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(66f, 44f));
        langFlagImg = flagGo.AddComponent<RawImage>();
        langFlagImg.raycastTarget = false;

        langLabel = CreateLabel("LangLabel", langPillGo.transform, "ID", 32f, FontStyles.Bold, Ivory);
        RectTransform lblRt = langLabel.GetComponent<RectTransform>();
        lblRt.offsetMin = new Vector2(80f, 0f);

        // Top-Right: Settings Circle Button with Cog Icon
        settingsBtnGo = CreateRect("SettingsButton", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
        settingsBgImg = settingsBtnGo.AddComponent<RawImage>();
        settingsBgImg.texture = MakeCircleBtnBgTex(96);
        Button setBtn = settingsBtnGo.AddComponent<Button>();
        ApplyTapFeedback(setBtn);
        setBtn.onClick.AddListener(() =>
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            hud.OpenSettings();
        });
        GameObject cogGo = CreateRect("CogIcon", settingsBtnGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
        settingsCogImg = cogGo.AddComponent<RawImage>();
        settingsCogImg.texture = MakeCogIconTex(64);
        settingsCogImg.raycastTarget = false;

        // Top-Right: Download Button
        dlBtnGo = CreateRect("DownloadButton", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), new Vector2(-98f, 0f), new Vector2(88f, 88f));
        dlBtnImg = dlBtnGo.AddComponent<RawImage>();
        Button dlBtn = dlBtnGo.AddComponent<Button>();
        ApplyTapFeedback(dlBtn);
        dlBtn.onClick.AddListener(() =>
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            if (StartupAssetDownloader.Instance != null) StartupAssetDownloader.Instance.OpenPrompt();
        });

        // Optional Camera Switch Button (top-right when legacy flag enabled)
        camSwitchGo = CreateRect("CameraSwitchButton", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), new Vector2(-200f, 0f), new Vector2(84f, 84f));
        camSwitchImg = camSwitchGo.AddComponent<RawImage>();
        Button camBtn = camSwitchGo.AddComponent<Button>();
        ApplyTapFeedback(camBtn);
        camBtn.onClick.AddListener(() => hud.SwitchCameraFacing());
    }

    private void BuildToast(Transform parent)
    {
        toastGo = WayangKelirUI.CreateFramedPlate("ToastBanner", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -114f), new Vector2(432f, 60f),
            WayangKelirUI.DrawerTeak, WayangKelirUI.BrassAccent, out _, out _, true);
        toastRt = toastGo.GetComponent<RectTransform>();
        toastText = CreateLabel("ToastText", toastGo.transform, "", 22f, FontStyles.Bold, SoftGold);
        toastGo.SetActive(false);
    }

    private void BuildGuidanceBanner(Transform parent)
    {
        // Guidance Banner (tappable cardless Gallery recovery when untracked idle nudge appears)
        bannerGo = CreateKelirControl("GuidanceBanner", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 272f), new Vector2(440f, 62f),
            WayangKelirUI.DrawerTeak, WayangKelirUI.BrassHairline, () =>
            {
                if (hud != null && !hud.IsCardTracked && !hud.IsRecordingVideo)
                {
                    if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                    WayangCardGallery.Instance.Open(null);
                }
            }, out bannerBtn, true);
        bannerRt = bannerGo.GetComponent<RectTransform>();
        bannerBtn.interactable = false;
        bannerGroup = bannerGo.AddComponent<CanvasGroup>();
        bannerText = CreateLabel("BannerText", bannerGo.transform, "Arahkan kamera ke kartu Wayang", 21f, FontStyles.Normal, HintIvory);
    }

    private void BuildBottomDock(Transform parent)
    {
        GameObject dock = CreateRect("BottomDock", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(456f, 250f));
        dockRt = dock.GetComponent<RectTransform>();

        // Shutter Button
        shutterGo = CreateRect("ShutterButton", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 82f), new Vector2(134f, 134f));
        shutterRt = shutterGo.GetComponent<RectTransform>();
        shutterImg = shutterGo.AddComponent<RawImage>();
        GameObject coreGo = CreateRect("ShutterCore", shutterGo.transform, new Vector2(0.09f, 0.09f),
            new Vector2(0.91f, 0.91f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        shutterCoreImg = coreGo.AddComponent<Image>();
        shutterCoreImg.sprite = MakeCircleSprite(96);
        shutterCoreImg.raycastTarget = false;
        Button shutterBtn = shutterGo.AddComponent<Button>();
        ApplyTapFeedback(shutterBtn);
        shutterBtn.onClick.AddListener(() =>
        {
            if (hud.CurrentCaptureMode == ARGuidanceHUD.CaptureMode.Photo) hud.CapturePhoto();
            else hud.ToggleVideoRecording();
        });

        // 3D Card Gallery Button (preserved circular design)
        galleryBtnGo = CreateRect("GalleryButton", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0.5f), new Vector2(-158f, 149f), new Vector2(86f, 86f));
        galleryBtnRt = galleryBtnGo.GetComponent<RectTransform>();
        galleryBgImg = galleryBtnGo.AddComponent<RawImage>();
        galleryBgImg.texture = MakeCircleBtnBgTex(96);
        Button galBtn = galleryBtnGo.AddComponent<Button>();
        ApplyTapFeedback(galBtn);
        galBtn.onClick.AddListener(() =>
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            WayangCardGallery.Instance.Open(hud != null && hud.IsCardTracked ? hud.CurrentTrackedName : null);
        });
        GameObject galIconGo = CreateRect("GalleryIcon", galleryBtnGo.transform, new Vector2(0.21f, 0.21f),
            new Vector2(0.79f, 0.79f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        galleryIconImg = galIconGo.AddComponent<RawImage>();
        galleryIconImg.texture = WayangCardGallery.GetGalleryIconTexture();
        galleryIconImg.raycastTarget = false;

        // Swap Camera Button (ZapparARScene / MindAR WebGL, icon-only)
        swapCamBtnGo = CreateRect("SwapCameraButton", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0.5f), new Vector2(158f, 149f), new Vector2(86f, 86f));
        swapCamBtnRt = swapCamBtnGo.GetComponent<RectTransform>();
        swapCamBgImg = swapCamBtnGo.AddComponent<RawImage>();
        swapCamBgImg.texture = MakeCircleBtnBgTex(96);
        Button swapCamBtn = swapCamBtnGo.AddComponent<Button>();
        ApplyTapFeedback(swapCamBtn);
        swapCamBtn.onClick.AddListener(() =>
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            if (hud != null) hud.SwitchCameraFacing();
        });
        GameObject swapCamIconGo = CreateRect("SwapCameraIcon", swapCamBtnGo.transform, new Vector2(0.21f, 0.21f),
            new Vector2(0.79f, 0.79f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        swapCamIconImg = swapCamIconGo.AddComponent<RawImage>();
        swapCamIconImg.texture = MakeCameraSwapIconTex(64);
        swapCamIconImg.raycastTarget = false;
        swapCamBtnGo.SetActive(hud != null && (hud.IsZapparScene || hud.HasMindARBridge));

        // Recording Duration Pill
        recDurationGo = WayangKelirUI.CreateFramedPlate("RecordingDuration", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 232f), new Vector2(150f, 56f),
            WayangKelirUI.DrawerTeak, WayangKelirUI.BrassHairline, out _, out _, true);
        recDurationRt = recDurationGo.GetComponent<RectTransform>();
        recDurationText = CreateLabel("DurationText", recDurationGo.transform, "00:00", 26f, FontStyles.Bold, Ivory);
        recDurationGo.SetActive(false);

        // Mode Pill [ Foto | Video ] with BrassAccent active slider
        modePillGo = WayangKelirUI.CreateFramedPlate("ModePill", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(288f, 64f),
            WayangKelirUI.DrawerTeak, WayangKelirUI.BrassHairline, out _, out _, true);
        modePillRt = modePillGo.GetComponent<RectTransform>();
        HorizontalLayoutGroup hlg = modePillGo.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(6, 6, 6, 6);
        hlg.spacing = 4f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        GameObject sliderGo = CreateRect("ActiveSlider", modePillGo.transform, new Vector2(0.02f, 0.09f),
            new Vector2(0.50f, 0.91f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        modeSliderImg = sliderGo.AddComponent<Image>();
        modeSliderImg.sprite = WayangKelirUI.GetPillFillSprite();
        modeSliderImg.type = Image.Type.Sliced;
        modeSliderImg.color = WayangKelirUI.BrassAccent;
        LayoutElement le = sliderGo.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        modeSliderImg.raycastTarget = false;
        modeSliderRt = sliderGo.GetComponent<RectTransform>();

        GameObject fotoGo = CreateRect("FotoTab", modePillGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image fotoBg = fotoGo.AddComponent<Image>();
        fotoBg.color = Color.clear;
        Button fotoBtn = fotoGo.AddComponent<Button>();
        fotoBtn.transition = Selectable.Transition.None;
        fotoBtn.onClick.AddListener(() => hud.SetCaptureMode(ARGuidanceHUD.CaptureMode.Photo));
        fotoTabText = CreateLabel("FotoText", fotoGo.transform, "Foto", 25f, FontStyles.Bold, WayangKelirUI.DrawerTeak);
        fotoTabText.textWrappingMode = TextWrappingModes.NoWrap;

        GameObject videoGo = CreateRect("VideoTab", modePillGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image videoBg = videoGo.AddComponent<Image>();
        videoBg.color = Color.clear;
        Button videoBtn = videoGo.AddComponent<Button>();
        videoBtn.transition = Selectable.Transition.None;
        videoBtn.onClick.AddListener(() => hud.SetCaptureMode(ARGuidanceHUD.CaptureMode.Video));
        videoTabText = CreateLabel("VideoText", videoGo.transform, "Video", 25f, FontStyles.Bold, MutedParchment);
        videoTabText.textWrappingMode = TextWrappingModes.NoWrap;
    }

    private void BuildPreviewOverlay(Transform parent)
    {
        previewOverlayGo = CreateRect("PreviewOverlay", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image backdrop = previewOverlayGo.AddComponent<Image>();
        backdrop.color = new Color(0.071f, 0.051f, 0.035f, 0.99f); // #120d09 darkroom canvas

        Transform safeArea = SafeAreaFitter.CreateSafeAreaContainer(previewOverlayGo.transform);
        GameObject shellGo = CreateRect("PreviewShell", safeArea, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        previewCardRt = shellGo.GetComponent<RectTransform>();

        // 1. Top Nav Bar (#140f0b + #32271b bottom border, title left, close X right)
        GameObject navGo = CreateRect("PreviewNav", shellGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 86f));
        previewNavRt = navGo.GetComponent<RectTransform>();
        Image navBg = navGo.AddComponent<Image>();
        navBg.color = WayangKelirUI.DrawerTeak;
        WayangKelirUI.CreateHorizontalRule("NavBottomRule", navGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), 1f, WayangKelirUI.QuietRule);

        previewTitleText = CreateLabel("PromptTitle", navGo.transform, "Simpan Foto", 30f, FontStyles.Bold, Ivory);
        previewTitleText.alignment = TextAlignmentOptions.MidlineLeft;
        previewTitleText.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform titleRt = previewTitleText.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0f, 0f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.offsetMin = new Vector2(24f, 0f);
        titleRt.offsetMax = new Vector2(-92f, 0f);

        GameObject closeGo = CreateKelirControl("CloseBtn", navGo.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(64f, 64f),
            WayangKelirUI.ControlSurface, WayangKelirUI.QuietRule, () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                if (ARGuidanceHUD.IsScreenshotPreviewActive) hud.DiscardPendingScreenshot();
                else hud.DiscardPendingVideo();
            }, out _);
        previewCloseBtnRt = closeGo.GetComponent<RectTransform>();
        GameObject closeIconGo = CreateRect("CloseIcon", closeGo.transform, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
        RawImage closeIcon = closeIconGo.AddComponent<RawImage>();
        closeIcon.texture = MakeCloseXTex(48);
        closeIcon.color = Ivory;
        closeIcon.raycastTarget = false;

        // 2. Darkroom Stage Preview Band (solid OuterTeak #120d09 + #0c0806 framed shot)
        GameObject stageBandGo = CreateRect("StagePreviewBand", shellGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        previewStageBandRt = stageBandGo.GetComponent<RectTransform>();
        Image stageBgImg = stageBandGo.AddComponent<Image>();
        stageBgImg.color = WayangKelirUI.OuterTeak;
        stageBgImg.raycastTarget = false;

        GameObject shotContainer = WayangKelirUI.CreateFramedPlate("ShotContainer", stageBandGo.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            WayangKelirUI.TrackTrough, WayangKelirUI.BrassHairline, out _, out _);
        previewShotContainerRt = shotContainer.GetComponent<RectTransform>();
        previewShotContainerRt.offsetMin = new Vector2(36f, 22f);
        previewShotContainerRt.offsetMax = new Vector2(-36f, -22f);

        GameObject shotMatteGo = CreateRect("ShotMatte", shotContainer.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        RectTransform shotMatteRt = shotMatteGo.GetComponent<RectTransform>();
        shotMatteRt.offsetMin = new Vector2(14f, 14f);
        shotMatteRt.offsetMax = new Vector2(-14f, -14f);

        GameObject shotGo = CreateRect("PreviewShot", shotMatteGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        previewShotImg = shotGo.AddComponent<RawImage>();
        previewShotArf = shotGo.AddComponent<AspectRatioFitter>();
        previewShotArf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        previewInfoText = CreateLabel("VideoInfo", stageBandGo.transform, "", 28f, FontStyles.Bold, Ivory);
        previewInfoText.gameObject.SetActive(false);

        // 3. Stepped Kelir Print & Export Deck (#140f0b, 2px #e5a93b top border, 2-tab rail)
        GameObject deckGo = CreateRect("ExportDeck", shellGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 342f));
        previewDeckRt = deckGo.GetComponent<RectTransform>();
        Image deckBg = deckGo.AddComponent<Image>();
        deckBg.color = WayangKelirUI.DrawerTeak;

        Image deckTopBrass = WayangKelirUI.CreateHorizontalRule("DeckBrassTop", deckGo.transform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), 2.5f, WayangKelirUI.BrassAccent);
        deckTopBrass.rectTransform.anchoredPosition = new Vector2(0f, -1f);

        GameObject leftRuleGo = CreateRect("DeckLeftRule", deckGo.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
        Image leftRuleImg = leftRuleGo.AddComponent<Image>();
        leftRuleImg.color = WayangKelirUI.QuietRule;
        leftRuleImg.raycastTarget = false;
        previewDeckLeftRuleRt = leftRuleGo.GetComponent<RectTransform>();
        previewDeckLeftRuleRt.gameObject.SetActive(false);

        // Tab Rail
        GameObject tabRailGo = CreateRect("TabRail", deckGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(-48f, 58f));
        WayangKelirUI.CreateHorizontalRule("TabRailDivider", tabRailGo.transform,
            new Vector2(0f, 0f), new Vector2(1f, 0f), 1f, WayangKelirUI.QuietRule);

        GameObject tab0Go = CreateRect("TabExport", tabRailGo.transform, new Vector2(0f, 0f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image tab0Hit = tab0Go.AddComponent<Image>();
        tab0Hit.color = Color.clear;
        Button tab0Btn = tab0Go.AddComponent<Button>();
        tab0Btn.transition = Selectable.Transition.None;
        tab0Btn.onClick.AddListener(() =>
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            previewActiveTab = 0;
        });
        previewTabExportText = CreateLabel("TabExportLbl", tab0Go.transform, "Ekspor Foto", 24f, FontStyles.Bold, Ivory);
        previewTabExportText.textWrappingMode = TextWrappingModes.NoWrap;

        GameObject tab1Go = CreateRect("TabDetails", tabRailGo.transform, new Vector2(0.5f, 0f), new Vector2(1f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image tab1Hit = tab1Go.AddComponent<Image>();
        tab1Hit.color = Color.clear;
        Button tab1Btn = tab1Go.AddComponent<Button>();
        tab1Btn.transition = Selectable.Transition.None;
        tab1Btn.onClick.AddListener(() =>
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            previewActiveTab = 1;
        });
        previewTabDetailsText = CreateLabel("TabDetailsLbl", tab1Go.transform, "Detail Berkas", 24f, FontStyles.Normal, MutedParchment);
        previewTabDetailsText.textWrappingMode = TextWrappingModes.NoWrap;

        Image tabUnderline = WayangKelirUI.CreateHorizontalRule("TabUnderline", tabRailGo.transform,
            new Vector2(0f, 0f), new Vector2(0.5f, 0f), 2.5f, WayangKelirUI.BrassAccent);
        previewTabUnderlineRt = tabUnderline.rectTransform;
        previewTabUnderlineRt.anchoredPosition = new Vector2(0f, 1f);

        // Shared deck content container below TabRail
        GameObject deckBodyGo = CreateRect("DeckBody", deckGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        RectTransform deckBodyRt = deckBodyGo.GetComponent<RectTransform>();
        deckBodyRt.offsetMin = new Vector2(24f, 24f);
        deckBodyRt.offsetMax = new Vector2(-24f, -68f);

        // --- TAB 0: Ekspor Foto ---
        previewExportPanelGo = CreateRect("ExportPanel", deckBodyGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        GameObject specRowGo = CreateRect("SpecLine", previewExportPanelGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(0f, 36f));
        previewSpecFileText = CreateLabel("SpecFile", specRowGo.transform, "WayangAR.png", 21f, FontStyles.Normal, MutedParchment);
        previewSpecFileText.alignment = TextAlignmentOptions.MidlineLeft;
        previewSpecFileText.textWrappingMode = TextWrappingModes.NoWrap;
        previewSpecFileText.overflowMode = TextOverflowModes.Ellipsis;
        previewSpecFileText.enableAutoSizing = true;
        previewSpecFileText.fontSizeMin = 15f;
        previewSpecFileText.fontSizeMax = 21f;
        RectTransform sfRt = previewSpecFileText.GetComponent<RectTransform>();
        sfRt.anchorMin = new Vector2(0f, 0f);
        sfRt.anchorMax = new Vector2(0.69f, 1f);
        sfRt.offsetMin = Vector2.zero;
        sfRt.offsetMax = Vector2.zero;

        previewSpecResText = CreateLabel("SpecRes", specRowGo.transform, "1080 \u00d7 1920", 21f, FontStyles.Normal, MutedParchment);
        previewSpecResText.alignment = TextAlignmentOptions.MidlineRight;
        previewSpecResText.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform srRt = previewSpecResText.GetComponent<RectTransform>();
        srRt.anchorMin = new Vector2(0.69f, 0f);
        srRt.anchorMax = new Vector2(1f, 1f);
        srRt.offsetMin = Vector2.zero;
        srRt.offsetMax = Vector2.zero;

        // One Brass Voice: Primary Save CTA
        GameObject saveGo = CreateKelirControl("SaveBtn", previewExportPanelGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(0f, 76f),
            WayangKelirUI.BrassAccent, WayangKelirUI.BrassAccent, () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                if (ARGuidanceHUD.IsScreenshotPreviewActive) hud.ConfirmSavePendingScreenshot();
                else hud.ConfirmSavePendingVideo();
            }, out _);
        previewSaveRt = saveGo.GetComponent<RectTransform>();
        previewSaveText = CreateLabel("SaveLbl", saveGo.transform, "Simpan Foto", 26f, FontStyles.Bold, WayangKelirUI.DrawerTeak);
        previewSaveText.textWrappingMode = TextWrappingModes.NoWrap;

        // Cancel action full width under primary Save CTA
        GameObject discGo = CreateKelirControl("DiscardBtn", previewExportPanelGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -154f), new Vector2(0f, 68f),
            WayangKelirUI.ControlSurface, WayangKelirUI.QuietRule, () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                if (ARGuidanceHUD.IsScreenshotPreviewActive) hud.DiscardPendingScreenshot();
                else hud.DiscardPendingVideo();
            }, out _);
        previewDiscRt = discGo.GetComponent<RectTransform>();
        previewDiscardText = CreateLabel("DiscardLbl", discGo.transform, "Batal", 24f, FontStyles.Bold, MutedParchment);
        previewDiscardText.textWrappingMode = TextWrappingModes.NoWrap;

        // --- TAB 1: Detail Berkas ---
        previewDetailsPanelGo = CreateRect("DetailsPanel", deckBodyGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        GameObject ledger = WayangKelirUI.CreateFramedPlate("DetailsLedger", previewDetailsPanelGo.transform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(0f, 204f),
            WayangKelirUI.ControlSurface, WayangKelirUI.QuietRule, out _, out _);

        CreatePreviewDetailRow(ledger.transform, 0, "Nama Berkas", "WayangAR.png", out previewDetFileLbl, out previewDetFileVal);
        CreatePreviewDetailRow(ledger.transform, 1, "Dimensi", "1080 \u00d7 1920 px", out previewDetResLbl, out previewDetResVal);
        CreatePreviewDetailRow(ledger.transform, 2, "Format & Ukuran", "PNG", out previewDetSizeLbl, out previewDetSizeVal);
        CreatePreviewDetailRow(ledger.transform, 3, "Tujuan Simpan", "Galeri", out previewDetDestLbl, out previewDetDestVal, false);

        previewDetailsPanelGo.SetActive(false);
        previewOverlayGo.SetActive(false);
    }

    private static void CreatePreviewDetailRow(Transform parent, int index, string label, string value,
        out TMP_Text labelTmp, out TMP_Text valueTmp, bool showBottomRule = true)
    {
        float yTop = -8f - index * 48f;
        GameObject row = CreateRect("DetailRow" + index, parent, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, yTop), new Vector2(-32f, 44f));

        labelTmp = CreateLabel("Lbl", row.transform, label, 19.5f, FontStyles.Normal, MutedParchment);
        labelTmp.alignment = TextAlignmentOptions.MidlineLeft;
        labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform lRt = labelTmp.GetComponent<RectTransform>();
        lRt.anchorMin = new Vector2(0f, 0f);
        lRt.anchorMax = new Vector2(0.37f, 1f);
        lRt.offsetMin = Vector2.zero;
        lRt.offsetMax = Vector2.zero;

        valueTmp = CreateLabel("Val", row.transform, value, 20f, FontStyles.Bold, Ivory);
        valueTmp.alignment = TextAlignmentOptions.MidlineRight;
        valueTmp.textWrappingMode = TextWrappingModes.NoWrap;
        valueTmp.overflowMode = TextOverflowModes.Ellipsis;
        valueTmp.enableAutoSizing = true;
        valueTmp.fontSizeMin = 15f;
        valueTmp.fontSizeMax = 20f;
        RectTransform vRt = valueTmp.GetComponent<RectTransform>();
        vRt.anchorMin = new Vector2(0.37f, 0f);
        vRt.anchorMax = new Vector2(1f, 1f);
        vRt.offsetMin = Vector2.zero;
        vRt.offsetMax = Vector2.zero;

        if (showBottomRule)
        {
            WayangKelirUI.CreateHorizontalRule("RowRule", row.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), 1f, WayangKelirUI.QuietRule);
        }
    }

    private static string FormatByteSize(int bytes)
    {
        if (bytes < 1024) return bytes + " B";
        if (bytes < 1048576) return (bytes / 1024f).ToString("0") + " KB";
        return (bytes / 1048576f).ToString("0.0") + " MB";
    }

    private void BuildCacheConfirmOverlay(Transform parent)
    {
        cacheConfirmGo = CreateRect("CacheConfirmOverlay", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image dim = cacheConfirmGo.AddComponent<Image>();
        dim.color = WayangKelirUI.ScrimBackdrop;

        Transform safeArea = SafeAreaFitter.CreateSafeAreaContainer(cacheConfirmGo.transform);
        GameObject card = WayangKelirUI.CreateFramedPlate("CacheCard", safeArea, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 290f),
            WayangKelirUI.DrawerTeak, WayangKelirUI.BrassHairline, out _, out _);
        cacheCardRt = card.GetComponent<RectTransform>();

        cacheTitleText = CreateLabel("CacheTitle", card.transform, "Hapus Cache Model?", 29f, FontStyles.Bold, Ivory);
        RectTransform tRt = cacheTitleText.GetComponent<RectTransform>();
        tRt.anchorMin = new Vector2(0.5f, 1f);
        tRt.anchorMax = new Vector2(0.5f, 1f);
        tRt.anchoredPosition = new Vector2(0f, -48f);
        tRt.sizeDelta = new Vector2(460f, 52f);

        WayangKelirUI.CreateHorizontalRule("CacheRule", card.transform, new Vector2(0.10f, 0.68f), new Vector2(0.90f, 0.68f), 1f, WayangKelirUI.QuietRule);

        cacheBodyText = CreateLabel("CacheBody", card.transform, "Model 3D akan diunduh ulang.", 23f, FontStyles.Normal, BodyParchment);
        RectTransform bRt = cacheBodyText.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 1f);
        bRt.anchorMax = new Vector2(0.5f, 1f);
        bRt.anchoredPosition = new Vector2(0f, -124f);
        bRt.sizeDelta = new Vector2(440f, 60f);

        GameObject cancelGo = CreateKelirControl("CancelCacheBtn", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(-115f, 28f), new Vector2(210f, 68f),
            WayangKelirUI.ControlSurface, WayangKelirUI.BrassHairline, () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                hud.CloseCacheConfirm();
            }, out _);
        cacheCancelText = CreateLabel("CancelLbl", cancelGo.transform, "Batal", 25f, FontStyles.Bold, Ivory);

        GameObject confirmGo = CreateKelirControl("ConfirmCacheBtn", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(115f, 28f), new Vector2(210f, 68f),
            WayangKelirUI.CloseHover, WayangKelirUI.BrassHairline, () =>
            {
                hud.ConfirmClearCache();
            }, out _);
        cacheConfirmText = CreateLabel("ConfirmLbl", confirmGo.transform, "Hapus", 25f, FontStyles.Bold, Ivory);

        cacheConfirmGo.SetActive(false);
    }

    private void BuildSettingsOverlay(Transform parent)
    {
        settingsOverlayGo = CreateRect("SettingsOverlay", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image dim = settingsOverlayGo.AddComponent<Image>();
        dim.color = WayangKelirUI.ScrimBackdrop;

        Transform safeArea = SafeAreaFitter.CreateSafeAreaContainer(settingsOverlayGo.transform);
        GameObject card = WayangKelirUI.CreateFramedPlate("SettingsCard", safeArea, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 520f),
            WayangKelirUI.DrawerTeak, WayangKelirUI.BrassHairline, out _, out _);
        settingsCardRt = card.GetComponent<RectTransform>();

        settingsTitleText = CreateLabel("SettingsTitle", card.transform, "Pengaturan", 30f, FontStyles.Bold, Ivory);
        settingsTitleRt = settingsTitleText.GetComponent<RectTransform>();
        settingsTitleRt.anchorMin = new Vector2(0f, 1f);
        settingsTitleRt.anchorMax = new Vector2(1f, 1f);
        settingsTitleRt.pivot = new Vector2(0.5f, 1f);
        settingsTitleRt.anchoredPosition = new Vector2(0f, -16f);
        settingsTitleRt.sizeDelta = new Vector2(-48f, 52f);

        // Flat drawer rows separated by QuietRule hairlines (eliminates nested pill-in-pill boxes)
        Image topRule = WayangKelirUI.CreateHorizontalRule("TopRule", card.transform, new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), 1.5f, WayangKelirUI.BrassHairline);
        settingsTopRuleRt = topRule.rectTransform;
        settingsTopRuleRt.anchoredPosition = new Vector2(0f, -74f);

        GameObject rowGo = CreateSettingsRow("MinimalCardRow", card.transform, -78f, 92f, () =>
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            hud.ToggleHideExtraCardUI();
        });
        settingsRow1Rt = rowGo.GetComponent<RectTransform>();
        settingsToggleLabel = CreateRowTitle(rowGo.transform, "ToggleLbl", "Sembunyikan Objek 3D");
        settingsToggleSub = CreateRowSub(rowGo.transform, "ToggleSub", "Sisakan kartu 3D & model Wayang saja");
        settingsToggleState = CreateRowValue(rowGo.transform, "ToggleState", "Mati", MutedParchment);

        Image midRule1 = WayangKelirUI.CreateHorizontalRule("MidRule1", card.transform, new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), 1f, WayangKelirUI.QuietRule);
        settingsRule1Rt = midRule1.rectTransform;
        settingsRule1Rt.anchoredPosition = new Vector2(0f, -172f);

        GameObject langRowGo = CreateSettingsRow("SettingsLangRow", card.transform, -176f, 92f, () =>
        {
            hud.TriggerLanguageButton();
        });
        settingsRow2Rt = langRowGo.GetComponent<RectTransform>();
        settingsLangLabel = CreateRowTitle(langRowGo.transform, "LangRowLbl", "Bahasa");
        settingsLangSub = CreateRowSub(langRowGo.transform, "LangRowSub", "Ketuk untuk ganti bahasa");
        settingsLangValue = CreateRowValue(langRowGo.transform, "LangRowVal", "ID", Gold);

        Image midRule2 = WayangKelirUI.CreateHorizontalRule("MidRule2", card.transform, new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), 1f, WayangKelirUI.QuietRule);
        settingsRule2Rt = midRule2.rectTransform;
        settingsRule2Rt.anchoredPosition = new Vector2(0f, -270f);

        GameObject fpsRowGo = CreateSettingsRow("SettingsFpsRow", card.transform, -274f, 92f, () =>
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            ARAppOptimizer.CycleFpsCap();
            lastSettingsKey = -1;
        });
        settingsRow3Rt = fpsRowGo.GetComponent<RectTransform>();
        settingsFpsLabel = CreateRowTitle(fpsRowGo.transform, "FpsRowLbl", "Batas FPS");
        settingsFpsSub = CreateRowSub(fpsRowGo.transform, "FpsRowSub", "Ketuk untuk pilih 30, 60, atau Maks");
        settingsFpsValue = CreateRowValue(fpsRowGo.transform, "FpsRowVal", "30 FPS", MutedParchment);

        Image cacheRule = WayangKelirUI.CreateHorizontalRule("MidRule3", card.transform, new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), 1f, WayangKelirUI.QuietRule);
        settingsRule3Rt = cacheRule.rectTransform;
        settingsRule3Rt.anchoredPosition = new Vector2(0f, -368f);
        settingsCacheRuleGo = cacheRule.gameObject;

        settingsCacheRowGo = CreateSettingsRow("SettingsCacheRow", card.transform, -372f, 92f, () =>
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            hud.CloseSettings();
            hud.OpenCacheConfirm();
        });
        settingsRow4Rt = settingsCacheRowGo.GetComponent<RectTransform>();
        settingsCacheLabel = CreateRowTitle(settingsCacheRowGo.transform, "CacheRowLbl", "Cache Model");
        settingsCacheSub = CreateRowSub(settingsCacheRowGo.transform, "CacheRowSub", "Ketuk untuk hapus penyimpanan 3D");
        settingsCacheValue = CreateRowValue(settingsCacheRowGo.transform, "CacheRowVal", "0/6", MutedParchment);

        GameObject closeGo = CreateKelirControl("CloseSettingsBtn", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(220f, 62f),
            WayangKelirUI.ControlSurface, WayangKelirUI.BrassHairline, () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                hud.CloseSettings();
            }, out _);
        settingsCloseRt = closeGo.GetComponent<RectTransform>();
        settingsCloseText = CreateLabel("CloseLbl", closeGo.transform, "Tutup", 24f, FontStyles.Bold, Ivory);

        settingsOverlayGo.SetActive(false);
    }

    private static GameObject CreateSettingsRow(string name, Transform parent, float topOffset, float height, UnityEngine.Events.UnityAction onClick)
    {
        GameObject row = CreateRect(name, parent, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, topOffset), new Vector2(-40f, height));
        Image bg = row.AddComponent<Image>();
        bg.color = Color.clear;
        Button btn = row.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.1f, 1.05f, 0.95f, 1f);
        cb.pressedColor = new Color(0.8f, 0.75f, 0.65f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(onClick);
        WayangKelirUI.AttachTapFeedback(row);
        return row;
    }

    private static TMP_Text CreateRowTitle(Transform parent, string name, string text)
    {
        TMP_Text t = CreateLabel(name, parent, text, 23f, FontStyles.Bold, Ivory);
        t.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform rt = t.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.48f);
        rt.anchorMax = new Vector2(0.70f, 1f);
        rt.offsetMin = new Vector2(8f, 2f);
        rt.offsetMax = new Vector2(-4f, -8f);
        return t;
    }

    private static TMP_Text CreateRowSub(Transform parent, string name, string text)
    {
        TMP_Text t = CreateLabel(name, parent, text, 18f, FontStyles.Normal, MutedParchment);
        t.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform rt = t.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0.70f, 0.48f);
        rt.offsetMin = new Vector2(8f, 8f);
        rt.offsetMax = new Vector2(-4f, -2f);
        return t;
    }

    private static TMP_Text CreateRowValue(Transform parent, string name, string text, Color col)
    {
        TMP_Text t = CreateLabel(name, parent, text, 22f, FontStyles.Bold, col);
        t.alignment = TextAlignmentOptions.MidlineRight;
        RectTransform rt = t.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.68f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = new Vector2(0f, 0f);
        rt.offsetMax = new Vector2(-8f, 0f);
        return t;
    }

    private static GameObject CreateKelirControl(
        string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 pos, Vector2 size, Color fill, Color border,
        UnityEngine.Events.UnityAction onClick, out Button btnOut, bool pillRadius = false)
    {
        GameObject go = WayangKelirUI.CreateFramedPlate(name, parent, anchorMin, anchorMax, pivot, pos, size,
            fill, border, out Image fillImg, out _, pillRadius);
        fillImg.raycastTarget = true;
        btnOut = go.AddComponent<Button>();
        btnOut.transition = Selectable.Transition.None;
        WayangKelirUI.AttachTapFeedback(go);
        if (onClick != null) btnOut.onClick.AddListener(onClick);
        return go;
    }

    private static Texture2D cachedCircleBgTex;
    private static Texture2D cachedCogTex;
    private static Texture2D cachedCamSwapIconTex;

    private static Texture2D MakeCircleBtnBgTex(int size)
    {
        if (cachedCircleBgTex != null) return cachedCircleBgTex;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pix = new Color[size * size];
        float c = (size - 1) * 0.5f;
        float outerR = size * 0.48f;
        float borderW = 3f;
        Color fill = new Color(0.16f, 0.10f, 0.06f, 0.92f);
        Color border = new Color(0.88f, 0.70f, 0.35f, 0.85f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float outerA = Mathf.Clamp01(outerR - d + 0.65f);
                if (outerA <= 0f) { pix[y * size + x] = Color.clear; continue; }
                float bBlend = Mathf.Clamp01(d - (outerR - borderW) + 0.5f);
                Color col = Color.Lerp(fill, border, bBlend);
                col.a *= outerA;
                pix[y * size + x] = col;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        cachedCircleBgTex = tex;
        return cachedCircleBgTex;
    }

    private static Texture2D MakeCogIconTex(int size)
    {
        if (cachedCogTex != null) return cachedCogTex;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pix = new Color[size * size];
        float c = (size - 1) * 0.5f;
        float innerHole = size * 0.14f;
        float bodyOuter = size * 0.30f;
        float toothOuter = size * 0.42f;
        Color gold = new Color(0.95f, 0.78f, 0.32f, 1f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - c, dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float toothWave = Mathf.Cos(ang * 8f);
                float rMax = toothWave > 0.35f ? toothOuter : bodyOuter;
                float a = Mathf.Clamp01(rMax - d + 0.65f) * Mathf.Clamp01(d - innerHole + 0.65f);
                pix[y * size + x] = a > 0f ? new Color(gold.r, gold.g, gold.b, a) : Color.clear;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        cachedCogTex = tex;
        return cachedCogTex;
    }

    private static Texture2D MakeCameraSwapIconTex(int size)
    {
        if (cachedCamSwapIconTex != null) return cachedCamSwapIconTex;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pix = new Color[size * size];
        float c = (size - 1) * 0.5f;
        float halfSize = size * 0.5f;
        float invHalf = 1f / halfSize;
        Color gold = new Color(0.95f, 0.78f, 0.32f, 1f);

        const float arcR = 0.72f;
        const float arcHalfW = 0.055f;
        float topA0 = 38f * Mathf.Deg2Rad;
        float topA1 = 155f * Mathf.Deg2Rad;
        float topTipA = 19f * Mathf.Deg2Rad;
        Vector2 topTriA = new Vector2(Mathf.Cos(topA0), Mathf.Sin(topA0)) * (arcR - 0.145f);
        Vector2 topTriB = new Vector2(Mathf.Cos(topA0), Mathf.Sin(topA0)) * (arcR + 0.145f);
        Vector2 topTriC = new Vector2(Mathf.Cos(topTipA), Mathf.Sin(topTipA)) * arcR;

        float botA0 = 218f * Mathf.Deg2Rad;
        float botA1 = 335f * Mathf.Deg2Rad;
        float botTipA = 199f * Mathf.Deg2Rad;
        Vector2 botTriA = new Vector2(Mathf.Cos(botA0), Mathf.Sin(botA0)) * (arcR - 0.145f);
        Vector2 botTriB = new Vector2(Mathf.Cos(botA0), Mathf.Sin(botA0)) * (arcR + 0.145f);
        Vector2 botTriC = new Vector2(Mathf.Cos(botTipA), Mathf.Sin(botTipA)) * arcR;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x - c) * invHalf, (y - c) * invHalf);

                float bodySd = SdRoundedBox(p - new Vector2(0f, -0.04f), new Vector2(0.38f, 0.24f), 0.08f);
                float bumpSd = SdRoundedBox(p - new Vector2(0f, 0.21f), new Vector2(0.15f, 0.09f), 0.045f);
                float lensCutSd = (p - new Vector2(0f, -0.04f)).magnitude - 0.13f;
                float camSd = Mathf.Max(Mathf.Min(bodySd, bumpSd), -lensCutSd);

                float topArcSd = Mathf.Min(SdArc(p, arcR, topA0, topA1, arcHalfW), SdTriangle(p, topTriA, topTriB, topTriC));
                float botArcSd = Mathf.Min(SdArc(p, arcR, botA0, botA1, arcHalfW), SdTriangle(p, botTriA, botTriB, botTriC));
                float sd = Mathf.Min(camSd, Mathf.Min(topArcSd, botArcSd));

                float a = Mathf.Clamp01(0.75f - sd * halfSize);
                pix[y * size + x] = a > 0f ? new Color(gold.r, gold.g, gold.b, a) : Color.clear;
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        cachedCamSwapIconTex = tex;
        return cachedCamSwapIconTex;
    }

    private static float SdRoundedBox(Vector2 p, Vector2 b, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x) - b.x + r, Mathf.Abs(p.y) - b.y + r);
        return Mathf.Min(Mathf.Max(q.x, q.y), 0f) + new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude - r;
    }

    private static float SdArc(Vector2 p, float r, float a0, float a1, float halfThick)
    {
        float ang = Mathf.Atan2(p.y, p.x);
        if (ang < 0f) ang += Mathf.PI * 2f;
        float dist;
        if (ang >= a0 && ang <= a1)
        {
            dist = Mathf.Abs(p.magnitude - r);
        }
        else
        {
            Vector2 p0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r;
            Vector2 p1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
            dist = Mathf.Min((p - p0).magnitude, (p - p1).magnitude);
        }
        return dist - halfThick;
    }

    private static float SdTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
        Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
        Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
        Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
        Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
        float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
        Vector2 d0 = new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x));
        Vector2 d1 = new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x));
        Vector2 d2 = new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x));
        Vector2 d = Vector2.Min(Vector2.Min(d0, d1), d2);
        return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
    }

    private static float SdSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
        return (pa - ba * h).magnitude;
    }

    private static Texture2D cachedRingTex;
    private static Texture2D cachedCloseXTex;
    private static Sprite cachedCircleSprite;

    private static Texture2D MakeCloseXTex(int size)
    {
        if (cachedCloseXTex != null) return cachedCloseXTex;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pix = new Color[size * size];
        float m = size * 0.22f;
        Vector2 a1 = new Vector2(m, m), b1 = new Vector2(size - 1f - m, size - 1f - m);
        Vector2 a2 = new Vector2(m, size - 1f - m), b2 = new Vector2(size - 1f - m, m);
        float halfThick = size * 0.055f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x, y);
                float d = Mathf.Min(SdSegment(p, a1, b1), SdSegment(p, a2, b2));
                pix[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(halfThick + 0.7f - d));
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        cachedCloseXTex = tex;
        return cachedCloseXTex;
    }

    private static Texture2D MakeShutterRingTex(int size)
    {
        if (cachedRingTex != null) return cachedRingTex;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pix = new Color[size * size];
        float c = (size - 1) * 0.5f;
        float outerR = size * 0.48f;
        float innerR = size * 0.44f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01(outerR - d + 0.65f) * Mathf.Clamp01(d - innerR + 0.65f);
                pix[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        cachedRingTex = tex;
        return cachedRingTex;
    }

    private static Sprite MakeCircleSprite(int size)
    {
        if (cachedCircleSprite != null) return cachedCircleSprite;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pix = new Color[size * size];
        float c = (size - 1) * 0.5f;
        float r = size * 0.48f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                pix[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.65f));
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        cachedCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return cachedCircleSprite;
    }

    private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 pos, Vector2 size)
    {
        return WayangKelirUI.CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
    }

    private static void ApplyTapFeedback(Button btn)
    {
        if (btn == null) return;
        btn.transition = Selectable.Transition.None;
        WayangKelirUI.AttachTapFeedback(btn.gameObject);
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
