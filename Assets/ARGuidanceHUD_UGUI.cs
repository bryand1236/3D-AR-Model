using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Full UGUI Canvas implementation of ARGuidanceHUD using 9-sliced SDF pill sprites
/// for smooth unstretched edges and complete parity with OnGUI() interactions.
/// </summary>
[DisallowMultipleComponent]
public class ARGuidanceHUD_UGUI : MonoBehaviour
{
    private ARGuidanceHUD hud;
    private Canvas canvas;
    private CanvasGroup liveHudGroup;

    // Top bar
    private GameObject langPillGo;
    private Image langPillBg;
    private RawImage langFlagImg;
    private TMP_Text langLabel;
    private GameObject dlBtnGo;
    private RawImage dlBtnImg;
    private TMP_Text dlLabelText;
    private GameObject settingsBtnGo;
    private RawImage settingsBgImg;
    private RawImage settingsCogImg;
    private TMP_Text settingsLabelText;
    private GameObject camSwitchGo;
    private RawImage camSwitchImg;
    private TMP_Text camLabelText;

    // Toast
    private GameObject toastGo;
    private Image toastBg;
    private TMP_Text toastText;

    // Reticle
    private RawImage reticleImg;

    // Bottom dock
    private GameObject bannerGo;
    private CanvasGroup bannerGroup;
    private Image bannerBg;
    private TMP_Text bannerText;
    private GameObject shutterGo;
    private RawImage shutterImg;
    private Image shutterCoreImg;
    private GameObject galleryBtnGo;
    private RawImage galleryBgImg;
    private RawImage galleryIconImg;
    private TMP_Text galleryLabelText;
    private GameObject swapCamBtnGo;
    private RawImage swapCamBgImg;
    private RawImage swapCamIconImg;
    private GameObject recDurationGo;
    private Image recDurBg;
    private TMP_Text recDurationText;
    private GameObject modePillGo;
    private Image modePillBg;
    private RectTransform modeSliderRt;
    private Image modeSliderImg;
    private Image fotoTabBg;
    private Image videoTabBg;
    private TMP_Text fotoTabText;
    private TMP_Text videoTabText;
    private float modeSlideT = 0f;

    // Overlays
    private Image flashOverlayImg;
    private GameObject previewOverlayGo;
    private Image previewCardBg;
    private TMP_Text previewTitleText;
    private RawImage previewShotImg;
    private TMP_Text previewInfoText;
    private Image previewDiscardBg;
    private TMP_Text previewDiscardText;
    private Image previewSaveBg;
    private TMP_Text previewSaveText;

    private GameObject cacheConfirmGo;
    private Image cacheCardBg;
    private TMP_Text cacheTitleText;
    private TMP_Text cacheBodyText;
    private Image cacheCancelBg;
    private TMP_Text cacheCancelText;
    private Image cacheConfirmBg;
    private TMP_Text cacheConfirmText;

    private GameObject settingsOverlayGo;
    private Image settingsCardBg;
    private TMP_Text settingsTitleText;
    private Image settingsToggleRowBg;
    private TMP_Text settingsToggleLabel;
    private TMP_Text settingsToggleSub;
    private TMP_Text settingsToggleState;
    private Image settingsLangRowBg;
    private TMP_Text settingsLangLabel;
    private TMP_Text settingsLangSub;
    private TMP_Text settingsLangValue;
    private RectTransform settingsCardRt;
    private GameObject settingsCacheRowGo;
    private Image settingsCacheRowBg;
    private TMP_Text settingsCacheLabel;
    private TMP_Text settingsCacheSub;
    private TMP_Text settingsCacheValue;
    private Image settingsCloseBg;
    private TMP_Text settingsCloseText;

    // Cached 9-sliced sprites
    private Sprite simplePillSprite;
    private Sprite pillBgSprite;
    private Sprite modePillBgSprite;
    private Sprite modeActiveSprite;
    private Sprite cancelPillSprite;
    private Sprite confirmPillSprite;
    private Sprite toastSprite;

    private static readonly Color Ivory = new Color(0.96f, 0.93f, 0.88f, 1f);
    private static readonly Color Gold = new Color(1.0f, 0.70f, 0.18f, 1f);
    private static readonly Color SoftGold = new Color(1.0f, 0.92f, 0.65f, 1f);
    private static readonly Color HintIvory = new Color(0.96f, 0.92f, 0.85f, 0.95f);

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
        if (EventSystem.current != null || Object.FindAnyObjectByType<EventSystem>() != null) return;
        GameObject esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        esGo.AddComponent<InputSystemUIInputModule>();
#else
        esGo.AddComponent<StandaloneInputModule>();
#endif
        DontDestroyOnLoad(esGo);
    }

    private void Update()
    {
        if (hud == null || canvas == null) return;

        // Hide entire UGUI canvas while capturing a clean camera screenshot
        if (hud.HideUIForCapture)
        {
            if (canvas.enabled) canvas.enabled = false;
            return;
        }
        if (!canvas.enabled) canvas.enabled = true;

        BindSpritesIfNeeded();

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

        if (showPhotoPrev || showVideoPrev)
        {
            SetLiveHudVisible(false);
            if (cacheConfirmGo != null) cacheConfirmGo.SetActive(false);
            if (settingsOverlayGo != null) settingsOverlayGo.SetActive(false);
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

    private void SetLiveHudVisible(bool visible)
    {
        if (liveHudGroup == null) return;
        float targetAlpha = visible ? (hud != null ? hud.PairInteractionHudDim : 1f) : 0f;
        liveHudGroup.alpha = Mathf.MoveTowards(liveHudGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 4f);
        liveHudGroup.blocksRaycasts = visible;
        liveHudGroup.interactable = visible;
    }

    private void BindSpritesIfNeeded()
    {
        if (simplePillSprite == null && hud.SimplePillTex != null)
        {
            simplePillSprite = ToSlicedSprite(hud.SimplePillTex, 20);
            if (langPillBg != null) langPillBg.sprite = simplePillSprite;
            if (recDurBg != null) recDurBg.sprite = simplePillSprite;
            if (settingsToggleRowBg != null) settingsToggleRowBg.sprite = simplePillSprite;
            if (settingsLangRowBg != null) settingsLangRowBg.sprite = simplePillSprite;
            if (settingsCacheRowBg != null) settingsCacheRowBg.sprite = simplePillSprite;
            if (settingsCloseBg != null) settingsCloseBg.sprite = simplePillSprite;
        }
        if (pillBgSprite == null && hud.PillBgTex != null)
        {
            pillBgSprite = ToSlicedSprite(hud.PillBgTex, 14);
            if (bannerBg != null) bannerBg.sprite = pillBgSprite;
            if (previewCardBg != null) previewCardBg.sprite = pillBgSprite;
            if (cacheCardBg != null) cacheCardBg.sprite = pillBgSprite;
            if (settingsCardBg != null) settingsCardBg.sprite = pillBgSprite;
        }
        if (modePillBgSprite == null && hud.ModePillBgTex != null)
        {
            modePillBgSprite = ToSlicedSprite(hud.ModePillBgTex, 17);
            if (modePillBg != null) modePillBg.sprite = modePillBgSprite;
        }
        if (modeActiveSprite == null && hud.ModePillActiveTex != null)
        {
            modeActiveSprite = ToSlicedSprite(hud.ModePillActiveTex, 13);
            if (modeSliderImg != null) modeSliderImg.sprite = modeActiveSprite;
        }
        if (cancelPillSprite == null && hud.CacheCancelPillTex != null)
        {
            cancelPillSprite = ToSlicedSprite(hud.CacheCancelPillTex, 20);
            if (cacheCancelBg != null) cacheCancelBg.sprite = cancelPillSprite;
        }
        if (confirmPillSprite == null && hud.CacheConfirmPillTex != null)
        {
            confirmPillSprite = ToSlicedSprite(hud.CacheConfirmPillTex, 20);
            if (cacheConfirmBg != null) cacheConfirmBg.sprite = confirmPillSprite;
        }
        if (toastSprite == null && hud.SimplePillTex != null)
        {
            toastSprite = simplePillSprite;
            if (toastBg != null) toastBg.sprite = toastSprite;
        }
        if (previewDiscardBg != null && previewDiscardBg.sprite == null && simplePillSprite != null)
            previewDiscardBg.sprite = simplePillSprite;
        if (previewSaveBg != null && previewSaveBg.sprite == null && modeActiveSprite != null)
            previewSaveBg.sprite = modeActiveSprite;
    }

    private void UpdateLiveHud()
    {
        // 1. Language Pill
        if (langPillGo != null) langPillGo.SetActive(hud.ShowLanguageButton);
        if (hud.ShowLanguageButton)
        {
            hud.GetLanguagePillInfo(out Texture2D flagTex, out string code);
            if (langFlagImg != null && flagTex != null) langFlagImg.texture = flagTex;
            if (langLabel != null) langLabel.text = code;
        }

        // 2. Top-Right Action Buttons (Settings sticks to the right; optional buttons pack cleanly to its left)
        bool showCam = false;
#if !UNITY_WEBGL
        showCam = hud.ShowCameraSwitchButton;
#endif
        int lang = LanguageSwitcher.GlobalLanguageIndex;
        bool isRec = hud.IsRecordingVideo;
        bool showSettingsBtn = !isRec;
        bool showDl = !isRec && !StartupAssetDownloader.AreAllModelsCached();
        bool showCamBtn = showCam && !isRec;

        float rightOffsetX = 0f;
        const float topBtnGap = 14f;

        if (settingsBtnGo != null)
        {
            settingsBtnGo.SetActive(showSettingsBtn);
            if (showSettingsBtn)
            {
                ((RectTransform)settingsBtnGo.transform).anchoredPosition = new Vector2(rightOffsetX, 0f);
                rightOffsetX -= 84f + topBtnGap;
                if (settingsBgImg != null && settingsBgImg.texture == null && hud.DownloadIconTex != null)
                    settingsBgImg.texture = MakeCircleBtnBgTex(96);
                if (settingsLabelText != null)
                    settingsLabelText.text = lang == 1 ? "Settings" : (lang == 2 ? "Setelan" : "Setelan");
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
                if (dlLabelText != null)
                    dlLabelText.text = lang == 1 ? "Models" : (lang == 2 ? "Undhuh" : "Unduh");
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
                if (camLabelText != null)
                    camLabelText.text = lang == 1 ? "Camera" : "Kamera";
            }
        }

        // 3. Toast Banner
        if (toastGo != null)
        {
            bool hasToast = hud.ToastTimer > 0f && !string.IsNullOrEmpty(hud.ToastMessage);
            toastGo.SetActive(hasToast);
            if (hasToast && toastText != null) toastText.text = hud.ToastMessage;
        }

        // 4. Center AR Reticle
        if (reticleImg != null)
        {
            if (reticleImg.texture == null && hud.ReticleTex != null) reticleImg.texture = hud.ReticleTex;
            bool showRet = hud.ShowCenterReticle && hud.ReticleAlpha > 0.01f && !hud.IsRecordingVideo;
            reticleImg.gameObject.SetActive(showRet);
            if (showRet) reticleImg.color = new Color(1f, 1f, 1f, hud.ReticleAlpha);
        }

        // 5. Bottom Guidance Banner
        if (bannerGo != null)
        {
            bool tracked = hud.IsCardTracked;
            bool showBan = hud.ShowTrackingHint && (tracked || hud.HintAlpha > 0.01f) && !hud.IsRecordingVideo;
            bannerGo.SetActive(showBan);
            if (showBan)
            {
                bannerGroup.alpha = tracked ? 1f : hud.HintAlpha;
                if (tracked)
                {
                    bannerText.text = hud.CurrentTrackedName;
                    bannerText.color = Gold;
                    bannerText.fontStyle = FontStyles.Bold;
                }
                else
                {
                    int l = LanguageSwitcher.GlobalLanguageIndex;
                    bannerText.text = l == 1
                        ? "Point camera at Wayang card"
                        : (l == 2 ? "Arahna kamera marang kertu Wayang" : "Arahkan kamera ke kartu Wayang");
                    bannerText.color = HintIvory;
                    bannerText.fontStyle = FontStyles.Normal;
                }
            }
        }

        // 6. Gallery Button + Shutter + Swap Camera (Zappar only) + Recording Duration + Mode Pill
        if (galleryBtnGo != null)
        {
            galleryBtnGo.SetActive(!hud.IsRecordingVideo);
            if (galleryBgImg != null && galleryBgImg.texture == null)
                galleryBgImg.texture = MakeCircleBtnBgTex(96);
            if (galleryLabelText != null)
                galleryLabelText.text = LanguageSwitcher.GlobalLanguageIndex == 1 ? "Gallery" : "Galeri";
        }
        if (swapCamBtnGo != null)
        {
            swapCamBtnGo.SetActive(hud.IsZapparScene && !hud.IsRecordingVideo);
            if (swapCamBgImg != null && swapCamBgImg.texture == null)
                swapCamBgImg.texture = MakeCircleBtnBgTex(96);
            if (swapCamIconImg != null && swapCamIconImg.texture == null)
                swapCamIconImg.texture = MakeCameraSwapIconTex(64);
        }
        if (shutterGo != null) shutterGo.SetActive(hud.ShowSnapshotButton);
        if (hud.ShowSnapshotButton)
        {
            float targetT = (hud.CurrentCaptureMode == ARGuidanceHUD.CaptureMode.Photo) ? 0f : 1f;
            modeSlideT = Mathf.MoveTowards(modeSlideT, targetT, Time.unscaledDeltaTime * 4.5f);
            float eased = Mathf.SmoothStep(0f, 1f, modeSlideT);

            if (shutterImg != null && shutterCoreImg != null)
            {
                if (hud.IsRecordingVideo)
                {
                    shutterImg.texture = hud.VideoStopIconTex;
                    shutterImg.enabled = true;
                    shutterCoreImg.enabled = false;
                }
                else
                {
                    shutterImg.texture = MakeShutterRingTex(96);
                    shutterImg.enabled = true;
                    shutterCoreImg.enabled = true;
                    shutterCoreImg.color = Color.Lerp(Color.white, new Color(0.90f, 0.16f, 0.16f, 1f), eased);
                }
            }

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

            if (modePillGo != null)
            {
                modePillGo.SetActive(!hud.IsRecordingVideo);

                if (modeSliderRt != null)
                {
                    modeSliderRt.anchorMin = new Vector2(Mathf.Lerp(0.02f, 0.50f, eased), 0.09f);
                    modeSliderRt.anchorMax = new Vector2(Mathf.Lerp(0.50f, 0.98f, eased), 0.91f);
                    modeSliderRt.offsetMin = Vector2.zero;
                    modeSliderRt.offsetMax = Vector2.zero;
                }

                Color inactiveCol = new Color(0.78f, 0.74f, 0.68f, 1f);
                int l = LanguageSwitcher.GlobalLanguageIndex;
                if (fotoTabText != null)
                {
                    fotoTabText.text = l == 1 ? "Photo" : "Foto";
                    fotoTabText.color = Color.Lerp(Color.white, inactiveCol, eased);
                }
                if (videoTabText != null)
                {
                    videoTabText.color = Color.Lerp(inactiveCol, Color.white, eased);
                }
            }
        }
        else
        {
            if (recDurationGo != null) recDurationGo.SetActive(false);
            if (modePillGo != null) modePillGo.SetActive(false);
        }
    }

    private void UpdatePreviewOverlay(bool isPhoto)
    {
        if (previewOverlayGo == null) return;
        previewOverlayGo.SetActive(true);

        int l = LanguageSwitcher.GlobalLanguageIndex;
        Texture2D tex = isPhoto ? hud.PendingScreenshotTex : hud.PendingVideoThumbTex;
        if (!isPhoto && hud.PendingVideoGifFrames != null && hud.PendingVideoGifFrames.Count > 0)
        {
            int frameIdx = Mathf.FloorToInt(Time.realtimeSinceStartup * 5f) % hud.PendingVideoGifFrames.Count;
            tex = hud.PendingVideoGifFrames[frameIdx];
        }
        previewShotImg.gameObject.SetActive(true);
        previewShotImg.texture = tex;
        previewShotImg.uvRect = new Rect(0f, 0f, 1f, 1f);
        AspectRatioFitter arf = previewShotImg.GetComponent<AspectRatioFitter>();
        if (arf != null && tex != null && tex.height > 0)
            arf.aspectRatio = (float)tex.width / tex.height;
        previewInfoText.gameObject.SetActive(false);

        if (isPhoto)
        {
            previewTitleText.text = l == 1 ? "Save this photo to Gallery?" : (l == 2 ? "Simpen foto iki ing Galeri?" : "Simpan foto ini ke Galeri?");
            previewDiscardText.text = l == 1 ? "Discard" : "Batal";
            previewSaveText.text = l == 1 ? "Save" : (l == 2 ? "Simpen" : "Simpan");
        }
        else
        {
            previewTitleText.text = l == 1 ? "Save this video to Gallery?" : (l == 2 ? "Simpen video iki ing Galeri?" : "Simpan video ini ke Galeri?");
            previewDiscardText.text = l == 1 ? "Discard" : "Batal";
            previewSaveText.text = l == 1 ? "Save" : (l == 2 ? "Simpen" : "Simpan");
        }
    }

    private void UpdateCacheConfirmOverlay()
    {
        if (cacheConfirmGo == null) return;
        cacheConfirmGo.SetActive(true);

        int l = LanguageSwitcher.GlobalLanguageIndex;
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
        settingsOverlayGo.SetActive(true);

        int l = LanguageSwitcher.GlobalLanguageIndex;
        settingsTitleText.text = l == 1 ? "Settings" : (l == 2 ? "Setelan" : "Pengaturan");

        settingsToggleLabel.text = l == 1
            ? "Hide 3D Objects"
            : (l == 2 ? "Singidake Objek 3D" : "Sembunyikan Objek 3D");
        settingsToggleSub.text = l == 1
            ? "Keep only 3D card & Wayang model"
            : (l == 2 ? "Sisakake kertu 3D & modhèl Wayang" : "Sisakan kartu 3D & model Wayang saja");
        bool on = hud.HideExtraCardUI;
        settingsToggleState.text = on ? "ON" : "OFF";
        settingsToggleState.color = on ? new Color(0.42f, 0.90f, 0.48f, 1f) : new Color(0.65f, 0.60f, 0.55f, 1f);

        settingsLangLabel.text = l == 1 ? "Language" : (l == 2 ? "Basa" : "Bahasa");
        settingsLangSub.text = l == 1
            ? "Tap to switch app language"
            : (l == 2 ? "Tutul kangge ganti basa" : "Ketuk untuk ganti bahasa");
        settingsLangValue.text = l == 1 ? "EN" : (l == 2 ? "JV" : "ID");

        bool showCacheRow = false;
#if !UNITY_WEBGL || UNITY_EDITOR
        showCacheRow = StartupAssetDownloader.GetCachedModelCount() > 0;
#endif
        if (settingsCacheRowGo != null)
        {
            settingsCacheRowGo.SetActive(showCacheRow);
            if (settingsCardRt != null)
                settingsCardRt.sizeDelta = new Vector2(500f, showCacheRow ? 560f : 448f);
            if (showCacheRow)
            {
                int cached = StartupAssetDownloader.GetCachedModelCount();
                int total = StartupAssetDownloader.AllModels.Length;
                settingsCacheLabel.text = l == 1 ? "Model Cache" : (l == 2 ? "Cache Modhèl" : "Cache Model");
                settingsCacheSub.text = l == 1 ? "Tap to free local 3D storage" : (l == 2 ? "Tutul kanggo mbusak cache 3D" : "Ketuk untuk hapus penyimpanan 3D");
                settingsCacheValue.text = $"{cached}/{total}";
            }
        }

        settingsCloseText.text = l == 1 ? "Close" : (l == 2 ? "Tutup" : "Tutup");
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
        scaler.referenceResolution = new Vector2(574f, 1020f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // Live HUD Container
        GameObject liveGo = CreateRect("LiveHUD", canvasGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        liveGo.AddComponent<SafeAreaFitter>();
        liveHudGroup = liveGo.AddComponent<CanvasGroup>();

        BuildReticle(liveGo.transform);
        BuildTopBar(liveGo.transform);
        BuildToast(liveGo.transform);
        BuildBottomDock(liveGo.transform);

        // Overlays
        BuildPreviewOverlay(canvasGo.transform);
        BuildCacheConfirmOverlay(canvasGo.transform);
        BuildSettingsOverlay(canvasGo.transform);

        GameObject flashGo = CreateRect("FlashOverlay", canvasGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        flashOverlayImg = flashGo.AddComponent<Image>();
        flashOverlayImg.color = Color.clear;
        flashOverlayImg.raycastTarget = false;
        flashGo.SetActive(false);
    }

    private void BuildReticle(Transform parent)
    {
        GameObject retGo = CreateRect("ARReticle", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 348f));
        reticleImg = retGo.AddComponent<RawImage>();
        reticleImg.raycastTarget = false;
    }

    private void BuildTopBar(Transform parent)
    {
        GameObject topBar = CreateRect("TopBar", parent, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(-48f, 96f));

        // Left: Language Pill (Flag + Code)
        langPillGo = CreateSlicedPill("LanguagePill", topBar.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), Vector2.zero, new Vector2(180f, 84f), () => hud.TriggerLanguageButton(), out langPillBg);

        GameObject flagGo = CreateRect("FlagIcon", langPillGo.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(66f, 44f));
        langFlagImg = flagGo.AddComponent<RawImage>();
        langFlagImg.raycastTarget = false;

        langLabel = CreateLabel("LangLabel", langPillGo.transform, "ID", 32f, FontStyles.Bold, Ivory);
        RectTransform lblRt = langLabel.GetComponent<RectTransform>();
        lblRt.offsetMin = new Vector2(80f, 0f);

        // Top-Right: Settings Circle Button with Cog Icon (anchored flush to right edge)
        settingsBtnGo = CreateRect("SettingsButton", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
        settingsBgImg = settingsBtnGo.AddComponent<RawImage>();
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
        settingsLabelText = CreateIconSubLabel("SettingsLbl", settingsBtnGo.transform, "Setelan");

        // Top-Right: Download Button (shown to the left of Settings only when models are missing & not recording)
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
        dlLabelText = CreateIconSubLabel("DownloadLbl", dlBtnGo.transform, "Unduh");

        // Optional Camera Switch Button (to the left of Settings when enabled on mobile)
        camSwitchGo = CreateRect("CameraSwitchButton", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), new Vector2(-200f, 0f), new Vector2(84f, 84f));
        camSwitchImg = camSwitchGo.AddComponent<RawImage>();
        Button camBtn = camSwitchGo.AddComponent<Button>();
        ApplyTapFeedback(camBtn);
        camBtn.onClick.AddListener(() => hud.SwitchCameraFacing());
        camLabelText = CreateIconSubLabel("CamLbl", camSwitchGo.transform, "Kamera");
    }

    private void BuildToast(Transform parent)
    {
        toastGo = CreateSlicedPill("ToastBanner", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -142f), new Vector2(460f, 62f), null, out toastBg);
        toastText = CreateLabel("ToastText", toastGo.transform, "", 24f, FontStyles.Bold, SoftGold);
        toastGo.SetActive(false);
    }

    private void BuildBottomDock(Transform parent)
    {
        GameObject dock = CreateRect("BottomDock", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(510f, 320f));

        // Guidance Banner
        bannerGo = CreateSlicedPill("GuidanceBanner", dock.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(490f, 64f), null, out bannerBg);
        bannerGroup = bannerGo.AddComponent<CanvasGroup>();
        bannerText = CreateLabel("BannerText", bannerGo.transform, "Arahkan kamera ke kartu Wayang", 22f, FontStyles.Normal, HintIvory);

        // Shutter Button (outer ring + inner white/red fading core)
        shutterGo = CreateRect("ShutterButton", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(138f, 138f));
        shutterImg = shutterGo.AddComponent<RawImage>();
        GameObject coreGo = CreateRect("ShutterCore", shutterGo.transform, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(114f, 114f));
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

        // 3D Card Gallery Button (to the left of Shutter in bottom dock)
        galleryBtnGo = CreateRect("GalleryButton", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0.5f), new Vector2(-166f, 161f), new Vector2(88f, 88f));
        galleryBgImg = galleryBtnGo.AddComponent<RawImage>();
        galleryBgImg.texture = MakeCircleBtnBgTex(96);
        Button galBtn = galleryBtnGo.AddComponent<Button>();
        ApplyTapFeedback(galBtn);
        galBtn.onClick.AddListener(() =>
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            WayangCardGallery.Instance.Open(hud != null && hud.IsCardTracked ? hud.CurrentTrackedName : null);
        });
        GameObject galIconGo = CreateRect("GalleryIcon", galleryBtnGo.transform, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f));
        galleryIconImg = galIconGo.AddComponent<RawImage>();
        galleryIconImg.texture = WayangCardGallery.GetGalleryIconTexture();
        galleryIconImg.raycastTarget = false;
        galleryLabelText = CreateLabel("GalleryLbl", galleryBtnGo.transform, "Galeri", 18f, FontStyles.Bold, SoftGold);
        RectTransform glRt = galleryLabelText.GetComponent<RectTransform>();
        glRt.anchorMin = new Vector2(0.5f, 0f);
        glRt.anchorMax = new Vector2(0.5f, 0f);
        glRt.pivot = new Vector2(0.5f, 1f);
        glRt.anchoredPosition = new Vector2(0f, -6f);
        glRt.sizeDelta = new Vector2(110f, 26f);

        // Swap Camera Button (to the right of Shutter in bottom dock, ZapparARScene only)
        swapCamBtnGo = CreateRect("SwapCameraButton", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0.5f), new Vector2(166f, 161f), new Vector2(88f, 88f));
        swapCamBgImg = swapCamBtnGo.AddComponent<RawImage>();
        swapCamBgImg.texture = MakeCircleBtnBgTex(96);
        Button swapCamBtn = swapCamBtnGo.AddComponent<Button>();
        ApplyTapFeedback(swapCamBtn);
        swapCamBtn.onClick.AddListener(() =>
        {
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
            if (hud != null) hud.SwitchCameraFacing();
        });
        GameObject swapCamIconGo = CreateRect("SwapCameraIcon", swapCamBtnGo.transform, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f));
        swapCamIconImg = swapCamIconGo.AddComponent<RawImage>();
        swapCamIconImg.texture = MakeCameraSwapIconTex(64);
        swapCamIconImg.raycastTarget = false;
        swapCamBtnGo.SetActive(hud != null && hud.IsZapparScene);

        // Recording Duration Pill (only MM:SS above shutter)
        recDurationGo = CreateSlicedPill("RecordingDuration", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 246f), new Vector2(150f, 58f), null, out recDurBg);
        recDurationText = CreateLabel("DurationText", recDurationGo.transform, "00:00", 28f, FontStyles.Bold, Color.white);
        recDurationGo.SetActive(false);

        // Mode Pill [ Foto | Video ]
        modePillGo = CreateSlicedPill("ModePill", dock.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(290f, 68f), null, out modePillBg);
        HorizontalLayoutGroup hlg = modePillGo.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(6, 6, 6, 6);
        hlg.spacing = 4f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        // Sliding active pill indicator behind tabs
        GameObject sliderGo = CreateSlicedPill("ActiveSlider", modePillGo.transform, new Vector2(0.02f, 0.09f),
            new Vector2(0.50f, 0.91f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, null, out modeSliderImg);
        LayoutElement le = sliderGo.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        modeSliderImg.raycastTarget = false;
        modeSliderRt = sliderGo.GetComponent<RectTransform>();

        GameObject fotoGo = CreateSlicedPill("FotoTab", modePillGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, () => hud.SetCaptureMode(ARGuidanceHUD.CaptureMode.Photo), out fotoTabBg);
        fotoTabBg.color = Color.clear;
        fotoTabText = CreateLabel("FotoText", fotoGo.transform, "Foto", 26f, FontStyles.Bold, Color.white);

        GameObject videoGo = CreateSlicedPill("VideoTab", modePillGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, () => hud.SetCaptureMode(ARGuidanceHUD.CaptureMode.Video), out videoTabBg);
        videoTabBg.color = Color.clear;
        videoTabText = CreateLabel("VideoText", videoGo.transform, "Video", 26f, FontStyles.Bold, Ivory);
    }

    private void BuildPreviewOverlay(Transform parent)
    {
        previewOverlayGo = CreateRect("PreviewOverlay", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image dim = previewOverlayGo.AddComponent<Image>();
        dim.color = new Color(0.03f, 0.02f, 0.02f, 0.80f);

        Transform safeArea = SafeAreaFitter.CreateSafeAreaContainer(previewOverlayGo.transform);
        GameObject card = CreateSlicedPill("PreviewCard", safeArea, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 760f), null, out previewCardBg);

        GameObject shotContainer = CreateRect("ShotContainer", card.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        RectTransform scRt = shotContainer.GetComponent<RectTransform>();
        scRt.offsetMin = new Vector2(24f, 185f);
        scRt.offsetMax = new Vector2(-24f, -24f);

        GameObject shotGo = CreateRect("PreviewShot", shotContainer.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        previewShotImg = shotGo.AddComponent<RawImage>();
        AspectRatioFitter arf = shotGo.AddComponent<AspectRatioFitter>();
        arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        previewInfoText = CreateLabel("VideoInfo", card.transform, "", 38f, FontStyles.Bold, SoftGold);
        RectTransform infoRt = previewInfoText.GetComponent<RectTransform>();
        infoRt.anchorMin = new Vector2(0.5f, 0.5f);
        infoRt.anchorMax = new Vector2(0.5f, 0.5f);
        infoRt.anchoredPosition = new Vector2(0f, 100f);
        infoRt.sizeDelta = new Vector2(700f, 120f);

        previewTitleText = CreateLabel("PromptTitle", card.transform, "", 28f, FontStyles.Bold, SoftGold);
        RectTransform titleRt = previewTitleText.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0.5f, 0f);
        titleRt.anchorMax = new Vector2(0.5f, 0f);
        titleRt.anchoredPosition = new Vector2(0f, 128f);
        titleRt.sizeDelta = new Vector2(460f, 54f);

        GameObject discGo = CreateSlicedPill("DiscardBtn", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(-115f, 32f), new Vector2(210f, 72f), () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                if (ARGuidanceHUD.IsScreenshotPreviewActive) hud.DiscardPendingScreenshot();
                else hud.DiscardPendingVideo();
            }, out previewDiscardBg);
        previewDiscardText = CreateLabel("DiscardLbl", discGo.transform, "Batal", 26f, FontStyles.Bold, Ivory);

        GameObject saveGo = CreateSlicedPill("SaveBtn", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(115f, 32f), new Vector2(210f, 72f), () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                if (ARGuidanceHUD.IsScreenshotPreviewActive) hud.ConfirmSavePendingScreenshot();
                else hud.ConfirmSavePendingVideo();
            }, out previewSaveBg);
        previewSaveText = CreateLabel("SaveLbl", saveGo.transform, "Simpan", 26f, FontStyles.Bold, Color.white);

        previewOverlayGo.SetActive(false);
    }

    private void BuildCacheConfirmOverlay(Transform parent)
    {
        cacheConfirmGo = CreateRect("CacheConfirmOverlay", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image dim = cacheConfirmGo.AddComponent<Image>();
        dim.color = new Color(0.03f, 0.02f, 0.02f, 0.72f);

        Transform safeArea = SafeAreaFitter.CreateSafeAreaContainer(cacheConfirmGo.transform);
        GameObject card = CreateSlicedPill("CacheCard", safeArea, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 290f), null, out cacheCardBg);

        cacheTitleText = CreateLabel("CacheTitle", card.transform, "Hapus Cache Model?", 30f, FontStyles.Bold, Gold);
        RectTransform tRt = cacheTitleText.GetComponent<RectTransform>();
        tRt.anchorMin = new Vector2(0.5f, 1f);
        tRt.anchorMax = new Vector2(0.5f, 1f);
        tRt.anchoredPosition = new Vector2(0f, -50f);
        tRt.sizeDelta = new Vector2(460f, 54f);

        cacheBodyText = CreateLabel("CacheBody", card.transform, "Model 3D akan diunduh ulang.", 24f, FontStyles.Normal, SoftGold);
        RectTransform bRt = cacheBodyText.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 1f);
        bRt.anchorMax = new Vector2(0.5f, 1f);
        bRt.anchoredPosition = new Vector2(0f, -114f);
        bRt.sizeDelta = new Vector2(460f, 60f);

        GameObject cancelGo = CreateSlicedPill("CancelCacheBtn", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(-115f, 32f), new Vector2(210f, 72f), () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                hud.CloseCacheConfirm();
            }, out cacheCancelBg);
        cacheCancelText = CreateLabel("CancelLbl", cancelGo.transform, "Batal", 26f, FontStyles.Bold, Color.white);

        GameObject confirmGo = CreateSlicedPill("ConfirmCacheBtn", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(115f, 32f), new Vector2(210f, 72f), () =>
            {
                hud.ConfirmClearCache();
            }, out cacheConfirmBg);
        cacheConfirmText = CreateLabel("ConfirmLbl", confirmGo.transform, "Hapus", 26f, FontStyles.Bold, Color.white);

        cacheConfirmGo.SetActive(false);
    }

    private void BuildSettingsOverlay(Transform parent)
    {
        settingsOverlayGo = CreateRect("SettingsOverlay", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image dim = settingsOverlayGo.AddComponent<Image>();
        dim.color = new Color(0.03f, 0.02f, 0.02f, 0.72f);

        Transform safeArea = SafeAreaFitter.CreateSafeAreaContainer(settingsOverlayGo.transform);
        GameObject card = CreateSlicedPill("SettingsCard", safeArea, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 448f), null, out settingsCardBg);
        settingsCardRt = card.GetComponent<RectTransform>();

        settingsTitleText = CreateLabel("SettingsTitle", card.transform, "Pengaturan", 30f, FontStyles.Bold, Gold);
        RectTransform tRt = settingsTitleText.GetComponent<RectTransform>();
        tRt.anchorMin = new Vector2(0.5f, 1f);
        tRt.anchorMax = new Vector2(0.5f, 1f);
        tRt.anchoredPosition = new Vector2(0f, -44f);
        tRt.sizeDelta = new Vector2(460f, 50f);

        GameObject rowGo = CreateSlicedPill("MinimalCardRow", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(448f, 106f), () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                hud.ToggleHideExtraCardUI();
            }, out settingsToggleRowBg);

        settingsToggleLabel = CreateLabel("ToggleLbl", rowGo.transform, "Sembunyikan Objek 3D", 23f, FontStyles.Bold, Ivory);
        settingsToggleLabel.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform lRt = settingsToggleLabel.GetComponent<RectTransform>();
        lRt.anchorMin = new Vector2(0f, 0.5f);
        lRt.anchorMax = new Vector2(0.76f, 1f);
        lRt.offsetMin = new Vector2(20f, 2f);
        lRt.offsetMax = new Vector2(-8f, -10f);

        settingsToggleSub = CreateLabel("ToggleSub", rowGo.transform, "Sisakan kartu 3D & model Wayang saja", 18f, FontStyles.Normal, SoftGold);
        settingsToggleSub.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform sRt = settingsToggleSub.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0f, 0f);
        sRt.anchorMax = new Vector2(0.76f, 0.5f);
        sRt.offsetMin = new Vector2(20f, 10f);
        sRt.offsetMax = new Vector2(-8f, -2f);

        settingsToggleState = CreateLabel("ToggleState", rowGo.transform, "OFF", 24f, FontStyles.Bold, SoftGold);
        settingsToggleState.alignment = TextAlignmentOptions.MidlineRight;
        RectTransform stRt = settingsToggleState.GetComponent<RectTransform>();
        stRt.anchorMin = new Vector2(0.76f, 0f);
        stRt.anchorMax = new Vector2(1f, 1f);
        stRt.offsetMin = new Vector2(0f, 0f);
        stRt.offsetMax = new Vector2(-20f, 0f);

        // Language Switcher Row below Hide 3D Objects
        GameObject langRowGo = CreateSlicedPill("SettingsLangRow", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -206f), new Vector2(448f, 100f), () =>
            {
                hud.TriggerLanguageButton();
            }, out settingsLangRowBg);

        settingsLangLabel = CreateLabel("LangRowLbl", langRowGo.transform, "Bahasa", 23f, FontStyles.Bold, Ivory);
        settingsLangLabel.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform llRt = settingsLangLabel.GetComponent<RectTransform>();
        llRt.anchorMin = new Vector2(0f, 0.5f);
        llRt.anchorMax = new Vector2(0.76f, 1f);
        llRt.offsetMin = new Vector2(20f, 2f);
        llRt.offsetMax = new Vector2(-8f, -10f);

        settingsLangSub = CreateLabel("LangRowSub", langRowGo.transform, "Ketuk untuk ganti bahasa", 18f, FontStyles.Normal, SoftGold);
        settingsLangSub.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform lsRt = settingsLangSub.GetComponent<RectTransform>();
        lsRt.anchorMin = new Vector2(0f, 0f);
        lsRt.anchorMax = new Vector2(0.76f, 0.5f);
        lsRt.offsetMin = new Vector2(20f, 10f);
        lsRt.offsetMax = new Vector2(-8f, -2f);

        settingsLangValue = CreateLabel("LangRowVal", langRowGo.transform, "ID", 24f, FontStyles.Bold, Gold);
        settingsLangValue.alignment = TextAlignmentOptions.MidlineRight;
        RectTransform lvRt = settingsLangValue.GetComponent<RectTransform>();
        lvRt.anchorMin = new Vector2(0.76f, 0f);
        lvRt.anchorMax = new Vector2(1f, 1f);
        lvRt.offsetMin = new Vector2(0f, 0f);
        lvRt.offsetMax = new Vector2(-20f, 0f);

        // Cache Management Row (relocated from first-run downloader)
        settingsCacheRowGo = CreateSlicedPill("SettingsCacheRow", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -318f), new Vector2(448f, 100f), () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                hud.CloseSettings();
                hud.OpenCacheConfirm();
            }, out settingsCacheRowBg);

        settingsCacheLabel = CreateLabel("CacheRowLbl", settingsCacheRowGo.transform, "Cache Model", 23f, FontStyles.Bold, Ivory);
        settingsCacheLabel.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform clRt = settingsCacheLabel.GetComponent<RectTransform>();
        clRt.anchorMin = new Vector2(0f, 0.5f);
        clRt.anchorMax = new Vector2(0.76f, 1f);
        clRt.offsetMin = new Vector2(20f, 2f);
        clRt.offsetMax = new Vector2(-8f, -10f);

        settingsCacheSub = CreateLabel("CacheRowSub", settingsCacheRowGo.transform, "Ketuk untuk hapus penyimpanan 3D", 18f, FontStyles.Normal, SoftGold);
        settingsCacheSub.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform csRt = settingsCacheSub.GetComponent<RectTransform>();
        csRt.anchorMin = new Vector2(0f, 0f);
        csRt.anchorMax = new Vector2(0.76f, 0.5f);
        csRt.offsetMin = new Vector2(20f, 10f);
        csRt.offsetMax = new Vector2(-8f, -2f);

        settingsCacheValue = CreateLabel("CacheRowVal", settingsCacheRowGo.transform, "0/6", 22f, FontStyles.Bold, new Color(0.95f, 0.45f, 0.35f, 1f));
        settingsCacheValue.alignment = TextAlignmentOptions.MidlineRight;
        RectTransform cvRt = settingsCacheValue.GetComponent<RectTransform>();
        cvRt.anchorMin = new Vector2(0.76f, 0f);
        cvRt.anchorMax = new Vector2(1f, 1f);
        cvRt.offsetMin = new Vector2(0f, 0f);
        cvRt.offsetMax = new Vector2(-20f, 0f);

        GameObject closeGo = CreateSlicedPill("CloseSettingsBtn", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(220f, 70f), () =>
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayButtonClick();
                hud.CloseSettings();
            }, out settingsCloseBg);
        settingsCloseText = CreateLabel("CloseLbl", closeGo.transform, "Tutup", 25f, FontStyles.Bold, Ivory);

        settingsOverlayGo.SetActive(false);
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

                // Central compact camera silhouette with top viewfinder bump and lens cutout
                float bodySd = SdRoundedBox(p - new Vector2(0f, -0.04f), new Vector2(0.38f, 0.24f), 0.08f);
                float bumpSd = SdRoundedBox(p - new Vector2(0f, 0.21f), new Vector2(0.15f, 0.09f), 0.045f);
                float lensCutSd = (p - new Vector2(0f, -0.04f)).magnitude - 0.13f;
                float camSd = Mathf.Max(Mathf.Min(bodySd, bumpSd), -lensCutSd);

                // Two clockwise curved swap arrows around the camera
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

    private static Texture2D cachedRingTex;
    private static Sprite cachedCircleSprite;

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

    private static Sprite ToSlicedSprite(Texture2D tex, int border)
    {
        if (tex == null) return null;
        int b = Mathf.Min(border, Mathf.Min(tex.width, tex.height) / 2 - 1);
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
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

    private static void ApplyTapFeedback(Button btn)
    {
        if (btn == null) return;
        ColorBlock cb = btn.colors;
        cb.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
    }

    private static GameObject CreateSlicedPill(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, out Image imgOut)
    {
        GameObject go = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
        imgOut = go.AddComponent<Image>();
        imgOut.type = Image.Type.Sliced;
        imgOut.pixelsPerUnitMultiplier = 0.5f;
        if (onClick != null)
        {
            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.onClick.AddListener(onClick);
        }
        return go;
    }

    private static TMP_Text CreateIconSubLabel(string name, Transform parent, string text)
    {
        TMP_Text lbl = CreateLabel(name, parent, text, 14f, FontStyles.Bold, SoftGold);
        RectTransform rt = lbl.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -4f);
        rt.sizeDelta = new Vector2(96f, 22f);
        return lbl;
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
