using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full UGUI Canvas implementation of StartupAssetDownloader using 9-sliced SDF
/// pill and panel sprites with complete parity across Prompt, Downloading,
/// Completed, and Failed states (including the 6-model checklist and Clear Cache button).
/// </summary>
[DisallowMultipleComponent]
public class StartupAssetDownloader_UGUI : MonoBehaviour
{
    private StartupAssetDownloader dl;
    private GameObject backdropGo;
    private Image modalBgImg;

    private TMP_Text titleText;
    private TMP_Text subtitleText;

    // Prompt state
    private GameObject promptGroup;
    private Image selectAllBg;
    private TMP_Text selectAllText;
    private Image clearSelBg;
    private TMP_Text clearSelText;
    private Image[] promptRowBgs;
    private TMP_Text[] promptRowLabels;
    private TMP_Text[] promptRowStatuses;
    private Image primaryBtnBg;
    private TMP_Text primaryBtnText;
    private Image laterBtnBg;
    private TMP_Text laterBtnText;
    private Image clearCacheBg;
    private TMP_Text clearCacheText;

    // Downloading state
    private GameObject downloadingGroup;
    private TMP_Text dlStatusText;
    private Image barTrackBg;
    private RectTransform barFillRt;
    private Image barFillImg;
    private TMP_Text barPctText;
    private Image[] dlRowBgs;
    private TMP_Text[] dlRowLabels;
    private TMP_Text[] dlRowStatuses;
    private Image cancelDlBg;
    private TMP_Text cancelDlText;

    // Completed / Failed state
    private GameObject messageGroup;
    private TMP_Text messageBodyText;
    private Image msgPrimaryBg;
    private TMP_Text msgPrimaryText;
    private GameObject msgSecondaryGo;
    private Image msgSecondaryBg;
    private TMP_Text msgSecondaryText;

    private Sprite panelSprite;
    private Sprite primarySprite;
    private Sprite secondarySprite;
    private Sprite barBgSprite;
    private Sprite barFillSprite;
    private Sprite rowBgSprite;
    private Sprite rowActiveSprite;

    private static readonly Color Gold = new Color(0.96f, 0.82f, 0.55f, 1f);
    private static readonly Color BodyCol = new Color(0.92f, 0.88f, 0.84f, 1f);
    private static readonly Color ReadyGreen = new Color(0.48f, 0.88f, 0.42f, 1f);
    private static readonly Color SelectedGold = new Color(0.92f, 0.84f, 0.65f, 1f);
    private static readonly Color Muted = new Color(0.55f, 0.50f, 0.46f, 1f);

    private void Start()
    {
        dl = GetComponent<StartupAssetDownloader>();
        if (dl == null || !dl.UseUGUI)
        {
            enabled = false;
            return;
        }
        ARGuidanceHUD_UGUI.EnsureEventSystem();
        dl.EnsureTextures();
        BuildCanvas();
    }

    private void Update()
    {
        if (dl == null || backdropGo == null) return;

        bool active = dl.currentState != StartupAssetDownloader.DialogState.Closed;
        backdropGo.SetActive(active);
        if (!active) return;

        BindSpritesIfNeeded();

        int lang = LanguageSwitcher.GlobalLanguageIndex;
        promptGroup.SetActive(dl.currentState == StartupAssetDownloader.DialogState.Prompt);
        downloadingGroup.SetActive(dl.currentState == StartupAssetDownloader.DialogState.Downloading);
        messageGroup.SetActive(dl.currentState == StartupAssetDownloader.DialogState.Completed
            || dl.currentState == StartupAssetDownloader.DialogState.Failed);

        switch (dl.currentState)
        {
            case StartupAssetDownloader.DialogState.Prompt:
                UpdatePrompt(lang);
                break;
            case StartupAssetDownloader.DialogState.Downloading:
                UpdateDownloading(lang);
                break;
            case StartupAssetDownloader.DialogState.Completed:
                UpdateCompleted(lang);
                break;
            case StartupAssetDownloader.DialogState.Failed:
                UpdateFailed(lang);
                break;
        }
    }

    private void BindSpritesIfNeeded()
    {
        dl.EnsureTextures();
        if (panelSprite == null && dl.PanelBgTex != null)
        {
            panelSprite = ToSlicedSprite(dl.PanelBgTex, 16);
            if (modalBgImg != null) modalBgImg.sprite = panelSprite;
        }
        if (primarySprite == null && dl.BtnPrimaryTex != null)
        {
            primarySprite = ToSlicedSprite(dl.BtnPrimaryTex, 21);
            if (primaryBtnBg != null) primaryBtnBg.sprite = primarySprite;
            if (msgPrimaryBg != null) msgPrimaryBg.sprite = primarySprite;
        }
        if (secondarySprite == null && dl.BtnSecondaryTex != null)
        {
            secondarySprite = ToSlicedSprite(dl.BtnSecondaryTex, 21);
            if (selectAllBg != null) selectAllBg.sprite = secondarySprite;
            if (clearSelBg != null) clearSelBg.sprite = secondarySprite;
            if (laterBtnBg != null) laterBtnBg.sprite = secondarySprite;
            if (cancelDlBg != null) cancelDlBg.sprite = secondarySprite;
            if (msgSecondaryBg != null) msgSecondaryBg.sprite = secondarySprite;
        }
        if (clearCacheBg != null && clearCacheBg.sprite == null)
        {
            clearCacheBg.sprite = MakeWhitePillSprite();
        }
        if (barBgSprite == null && dl.BarBgTex != null)
        {
            barBgSprite = ToSlicedSprite(dl.BarBgTex, 11);
            if (barTrackBg != null) barTrackBg.sprite = barBgSprite;
        }
        if (barFillSprite == null && dl.BarFillTex != null)
        {
            barFillSprite = ToSlicedSprite(dl.BarFillTex, 11);
            if (barFillImg != null) barFillImg.sprite = barFillSprite;
        }
        if (rowBgSprite == null && dl.ItemRowBgTex != null)
        {
            rowBgSprite = ToSlicedSprite(dl.ItemRowBgTex, 8);
            for (int i = 0; i < promptRowBgs.Length; i++) promptRowBgs[i].sprite = rowBgSprite;
        }
        if (rowActiveSprite == null && dl.ItemRowActiveTex != null)
        {
            rowActiveSprite = ToSlicedSprite(dl.ItemRowActiveTex, 8);
        }
    }

    private void UpdatePrompt(int lang)
    {
        titleText.text = L(lang, "Unduh Model Wayang 3D", "Download 3D Wayang Models", "Undhuh Modhèl Wayang 3D");
        subtitleText.text = L(lang,
            "Pilih model 3D yang ingin diunduh untuk AR instan:",
            "Choose 3D models to download for instant AR:",
            "Pilih modhèl 3D kangge diundhuh supados AR langkung cepet:");

        selectAllText.text = L(lang, "Pilih Semua", "Select All", "Pilih Kabeh");
        clearSelText.text = L(lang, "Kosongkan Pilihan", "Clear Selection", "Busek Pilihan");

        int missingCount = 0;
        long missingBytes = 0;
        for (int i = 0; i < StartupAssetDownloader.AllModels.Length; i++)
        {
            var entry = StartupAssetDownloader.AllModels[i];
            bool cached = StartupAssetDownloader.IsModelCached(entry);
            promptRowLabels[i].text = entry.isSelected ? entry.checkedRowLabel : entry.uncheckedRowLabel;

            if (cached)
            {
                promptRowStatuses[i].text = L(lang, "Tersedia", "Ready", "Cumepak");
                promptRowStatuses[i].color = ReadyGreen;
            }
            else if (entry.isSelected)
            {
                promptRowStatuses[i].text = L(lang, "Dipilih", "Selected", "Dipilih");
                promptRowStatuses[i].color = SelectedGold;
                missingCount++;
                missingBytes += entry.fileSizeBytes;
            }
            else
            {
                promptRowStatuses[i].text = L(lang, "Lewati", "Skip", "Liwati");
                promptRowStatuses[i].color = Muted;
            }
        }

        primaryBtnText.text = missingCount > 0
            ? L(lang,
                $"Unduh Pilihan ({missingCount})  •  ~{StartupAssetDownloader.FormatBytes(missingBytes)}",
                $"Download Selected ({missingCount})  •  ~{StartupAssetDownloader.FormatBytes(missingBytes)}",
                $"Undhuh Pilihan ({missingCount})  •  ~{StartupAssetDownloader.FormatBytes(missingBytes)}")
            : L(lang, "Semua Pilihan Tersedia (Mulai AR)", "All Selected Ready (Start AR)", "Kabeh Pilihan Cumepak (Miwiti AR)");

        laterBtnText.text = L(lang, "Nanti Saja (Unduh Saat Pindai)", "Later (Download on Scan)", "Mengko Wae (Undhuh Pas Dipindai)");
        clearCacheText.text = L(lang, "Hapus Cache", "Clear Cache", "Busak Cache");
    }

    private void UpdateDownloading(int lang)
    {
        titleText.text = L(lang, "Mengunduh Model 3D...", "Downloading 3D Models...", "Ngemot / Ngundhuh Modhèl 3D...");
        subtitleText.text = "";
        dlStatusText.text = dl.CurrentStatusMessage;

        float ratio = Mathf.Clamp01(dl.OverallProgress);
        if (barFillRt != null)
        {
            barFillRt.gameObject.SetActive(ratio > 0.01f);
            barFillRt.anchorMax = new Vector2(Mathf.Max(0.04f, ratio), 1f);
        }

        int pct = Mathf.RoundToInt(ratio * 100f);
        long est = dl.TotalBytesDownloadedSoFar + (long)(dl.CurrentFileProgress *
            (dl.CurrentlyDownloadingIndex >= 0 ? StartupAssetDownloader.AllModels[dl.CurrentlyDownloadingIndex].fileSizeBytes : 0));
        barPctText.text = $"{pct}%  ({StartupAssetDownloader.FormatBytes(est)} / {StartupAssetDownloader.FormatBytes(dl.TotalBytesToDownload)})";

        for (int i = 0; i < StartupAssetDownloader.AllModels.Length; i++)
        {
            var entry = StartupAssetDownloader.AllModels[i];
            bool cached = StartupAssetDownloader.IsModelCached(entry);
            bool isCurr = i == dl.CurrentlyDownloadingIndex;
            dlRowBgs[i].sprite = isCurr ? rowActiveSprite : rowBgSprite;
            dlRowLabels[i].text = entry.downloadingRowLabel;

            if (!entry.isSelected)
            {
                dlRowStatuses[i].text = L(lang, "- Dilewati", "- Skipped", "- Diliwati");
                dlRowStatuses[i].color = Muted;
            }
            else if (cached)
            {
                dlRowStatuses[i].text = L(lang, "Tersedia", "Ready", "Cumepak");
                dlRowStatuses[i].color = ReadyGreen;
            }
            else if (isCurr)
            {
                dlRowStatuses[i].text = $"{Mathf.Clamp(Mathf.RoundToInt(dl.CurrentFileProgress * 100f), 0, 100)}%";
                dlRowStatuses[i].color = Gold;
            }
            else
            {
                dlRowStatuses[i].text = L(lang, "Antrean", "Queued", "Antri");
                dlRowStatuses[i].color = BodyCol;
            }
        }

        cancelDlText.text = L(lang, "Batal / Lanjutkan Nanti", "Cancel / Continue Later", "Batal / Banjurake Mengko");
    }

    private void UpdateCompleted(int lang)
    {
        titleText.text = L(lang, "Unduhan Berhasil!", "Download Complete!", "Pangundhuhan Kasil!");
        subtitleText.text = "";
        messageBodyText.text = L(lang,
            "Model 3D pilihan telah tersimpan di perangkat.\nKartu AR kini dapat ditampilkan secara instan!",
            "Selected 3D models are cached on your device.\nAR cards will now display instantly!",
            "Modhèl 3D pilihan wis kasimpen ing piranti.\nKertu AR saiki bisa langsung katon!");
        msgPrimaryText.text = L(lang, "Mulai Jelajah AR", "Start AR Experience", "Miwiti Jelajah AR");
        msgSecondaryGo.SetActive(false);
    }

    private void UpdateFailed(int lang)
    {
        titleText.text = L(lang, "Unduhan Terputus", "Download Interrupted", "Pangundhuhan Pedhot");
        subtitleText.text = "";
        messageBodyText.text = string.IsNullOrEmpty(dl.ErrorMessage)
            ? L(lang, "Periksa koneksi internet Anda.", "Please check your internet connection.", "Mangga priksa sambungan internet panjenengan.")
            : dl.ErrorMessage;
        msgPrimaryText.text = L(lang, "Coba Lagi", "Retry Download", "Cobi Malih");
        msgSecondaryGo.SetActive(true);
        msgSecondaryText.text = L(lang, "Tutup (Lanjutkan)", "Continue Anyway", "Tutup (Banjurake)");
    }

    private void BuildCanvas()
    {
        GameObject canvasGo = new GameObject("StartupDownloader_Canvas");
        canvasGo.transform.SetParent(transform, false);
        Canvas c = canvasGo.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 25;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960f, 1705f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        backdropGo = CreateRect("Backdrop", canvasGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image bg = backdropGo.AddComponent<Image>();
        bg.color = new Color(0.04f, 0.02f, 0.01f, 0.85f);

        GameObject card = CreateSliced("ModalCard", backdropGo.transform, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 1480f), null, out modalBgImg);

        GameObject contentWrap = CreateRect("ContentWrap", card.transform, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(710f, 1160f));
        contentWrap.transform.localScale = new Vector3(1.15f, 1.15f, 1f);

        titleText = CreateLabel("Title", contentWrap.transform, "", 34f, FontStyles.Bold, Gold,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(660f, 46f));
        subtitleText = CreateLabel("Subtitle", contentWrap.transform, "", 22f, FontStyles.Normal, new Color(0.76f, 0.72f, 0.66f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(660f, 44f));

        BuildPromptGroup(contentWrap.transform);
        BuildDownloadingGroup(contentWrap.transform);
        BuildMessageGroup(contentWrap.transform);

        backdropGo.SetActive(false);
    }

    private void BuildPromptGroup(Transform parent)
    {
        promptGroup = CreateRect("PromptGroup", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -65f), new Vector2(-64f, -190f));

        // Quick row: [Select All] [Clear Selection]
        CreateSliced("SelectAllBtn", promptGroup.transform, new Vector2(0f, 1f), new Vector2(0.49f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(0f, 76f), () => StartupAssetDownloader.SelectAll(), out selectAllBg);
        selectAllText = CreateLabel("Lbl", promptGroup.transform.Find("SelectAllBtn"), "", 29f, FontStyles.Normal, BodyCol,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        CreateSliced("ClearSelBtn", promptGroup.transform, new Vector2(0.51f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(0f, 76f), () => StartupAssetDownloader.DeselectAll(), out clearSelBg);
        clearSelText = CreateLabel("Lbl", promptGroup.transform.Find("ClearSelBtn"), "", 29f, FontStyles.Normal, BodyCol,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Scrollable Viewport + Scrollbar for the 6 Wayang rows
        GameObject scrollGo = CreateRect("ChoicesScroll", promptGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 94f), new Vector2(0f, -368f));
        ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 24f;

        GameObject viewport = CreateRect("Viewport", scrollGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), new Vector2(-10f, 0f), new Vector2(-20f, 0f));
        viewport.AddComponent<RectMask2D>();
        Image vpImg = viewport.AddComponent<Image>();
        vpImg.color = Color.clear;

        int count = StartupAssetDownloader.AllModels.Length;
        float contentH = count * 102f;
        GameObject content = CreateRect("Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, contentH));

        promptRowBgs = new Image[count];
        promptRowLabels = new TMP_Text[count];
        promptRowStatuses = new TMP_Text[count];

        for (int i = 0; i < count; i++)
        {
            int idx = i;
            float rowY = -i * 102f;
            GameObject row = CreateSliced($"Row_{i}", content.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, rowY), new Vector2(0f, 92f), () =>
                {
                    StartupAssetDownloader.AllModels[idx].isSelected = !StartupAssetDownloader.AllModels[idx].isSelected;
                }, out promptRowBgs[i]);

            promptRowLabels[i] = CreateLabel("Name", row.transform, "", 32f, FontStyles.Normal, BodyCol,
                new Vector2(0f, 0f), new Vector2(0.65f, 1f), new Vector2(18f, 0f), new Vector2(-18f, 0f));
            promptRowLabels[i].alignment = TextAlignmentOptions.MidlineLeft;

            promptRowStatuses[i] = CreateLabel("Status", row.transform, "", 30f, FontStyles.Bold, ReadyGreen,
                new Vector2(0.65f, 0f), new Vector2(1f, 1f), new Vector2(-18f, 0f), new Vector2(-18f, 0f));
            promptRowStatuses[i].alignment = TextAlignmentOptions.MidlineRight;
        }

        // Right-side Scrollbar (slim modern width)
        GameObject sbGo = CreateRect("Scrollbar", scrollGo.transform, new Vector2(1f, 0f), new Vector2(1f, 1f),
            new Vector2(1f, 0.5f), Vector2.zero, new Vector2(8f, 0f));
        Image sbTrack = sbGo.AddComponent<Image>();
        sbTrack.color = new Color(0.14f, 0.08f, 0.05f, 0.85f);
        Scrollbar sb = sbGo.AddComponent<Scrollbar>();
        sb.direction = Scrollbar.Direction.BottomToTop;

        GameObject slideArea = CreateRect("SlidingArea", sbGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        GameObject handleGo = CreateRect("Handle", slideArea.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image handleImg = handleGo.AddComponent<Image>();
        handleImg.color = Gold;
        sb.handleRect = handleGo.GetComponent<RectTransform>();
        sb.targetGraphic = handleImg;

        sr.viewport = viewport.GetComponent<RectTransform>();
        sr.content = content.GetComponent<RectTransform>();
        sr.verticalScrollbar = sb;
        sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        // Subtle gold hairline divider above action buttons
        GameObject divGo = CreateRect("Divider", promptGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 266f), new Vector2(0f, 1.5f));
        Image divImg = divGo.AddComponent<Image>();
        divImg.color = new Color(0.85f, 0.68f, 0.25f, 0.25f);
        divImg.raycastTarget = false;

        // Primary Download Selected Pill
        CreateSliced("PrimaryBtn", promptGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 168f), new Vector2(0f, 84f), () =>
            {
                if (StartupAssetDownloader.GetSelectedMissingCount() > 0) dl.StartDownloadSelected();
                else dl.CloseDialog();
            }, out primaryBtnBg);
        primaryBtnText = CreateLabel("Lbl", promptGroup.transform.Find("PrimaryBtn"), "", 31f, FontStyles.Bold, Color.white,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Later Pill
        CreateSliced("LaterBtn", promptGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 72f), new Vector2(0f, 84f), () => dl.CloseDialog(), out laterBtnBg);
        laterBtnText = CreateLabel("Lbl", promptGroup.transform.Find("LaterBtn"), "", 29f, FontStyles.Normal, BodyCol,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Clear Cache Pill directly under Later (red, closer to bottom)
        CreateSliced("ClearCacheBtn", promptGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, -24f), new Vector2(0f, 84f), () =>
            {
                dl.CloseDialog();
                if (ARGuidanceHUD.Instance != null) ARGuidanceHUD.Instance.OpenCacheConfirm();
            }, out clearCacheBg);
        clearCacheBg.color = new Color(0.95f, 0.14f, 0.14f, 1f);
        clearCacheText = CreateLabel("Lbl", promptGroup.transform.Find("ClearCacheBtn"), "Hapus Cache", 29f, FontStyles.Bold, Color.white,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    private void BuildDownloadingGroup(Transform parent)
    {
        downloadingGroup = CreateRect("DownloadingGroup", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -45f), new Vector2(-64f, -160f));

        dlStatusText = CreateLabel("StatusMsg", downloadingGroup.transform, "", 28f, FontStyles.Normal, Gold,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -20f), new Vector2(0f, 48f));

        // Pill Progress Bar
        GameObject track = CreateSliced("ProgressTrack", downloadingGroup.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(0f, 52f), null, out barTrackBg);

        GameObject fillGo = CreateSliced("ProgressFill", track.transform, Vector2.zero, Vector2.one,
            new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, null, out barFillImg);
        barFillRt = fillGo.GetComponent<RectTransform>();

        barPctText = CreateLabel("PctLbl", track.transform, "0%", 26f, FontStyles.Bold, Color.white,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        int count = StartupAssetDownloader.AllModels.Length;
        dlRowBgs = new Image[count];
        dlRowLabels = new TMP_Text[count];
        dlRowStatuses = new TMP_Text[count];

        for (int i = 0; i < count; i++)
        {
            float rowY = -168f - i * 86f;
            GameObject row = CreateSliced($"DlRow_{i}", downloadingGroup.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, rowY), new Vector2(0f, 76f), null, out dlRowBgs[i]);

            dlRowLabels[i] = CreateLabel("Name", row.transform, "", 28f, FontStyles.Normal, BodyCol,
                new Vector2(0f, 0f), new Vector2(0.65f, 1f), new Vector2(18f, 0f), new Vector2(-18f, 0f));
            dlRowLabels[i].alignment = TextAlignmentOptions.MidlineLeft;

            dlRowStatuses[i] = CreateLabel("Status", row.transform, "", 26f, FontStyles.Bold, BodyCol,
                new Vector2(0.65f, 0f), new Vector2(1f, 1f), new Vector2(-18f, 0f), new Vector2(-18f, 0f));
            dlRowStatuses[i].alignment = TextAlignmentOptions.MidlineRight;
        }

        CreateSliced("CancelDlBtn", downloadingGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(0f, 92f), () => dl.CancelDownloads(), out cancelDlBg);
        cancelDlText = CreateLabel("Lbl", downloadingGroup.transform.Find("CancelDlBtn"), "", 28f, FontStyles.Normal, BodyCol,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    private void BuildMessageGroup(Transform parent)
    {
        messageGroup = CreateRect("MessageGroup", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -45f), new Vector2(-64f, -160f));

        messageBodyText = CreateLabel("MsgBody", messageGroup.transform, "", 32f, FontStyles.Normal, BodyCol,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(780f, 240f));

        CreateSliced("MsgPrimary", messageGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(0f, 96f), () =>
            {
                if (dl.currentState == StartupAssetDownloader.DialogState.Failed) dl.StartDownloadSelected();
                else dl.currentState = StartupAssetDownloader.DialogState.Closed;
            }, out msgPrimaryBg);
        msgPrimaryText = CreateLabel("Lbl", messageGroup.transform.Find("MsgPrimary"), "", 30f, FontStyles.Bold, Color.white,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        msgSecondaryGo = CreateSliced("MsgSecondary", messageGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(0f, 92f), () =>
            {
                dl.currentState = StartupAssetDownloader.DialogState.Closed;
            }, out msgSecondaryBg);
        msgSecondaryText = CreateLabel("Lbl", msgSecondaryGo.transform, "", 28f, FontStyles.Normal, BodyCol,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    private static string L(int lang, string id, string en, string jv)
    {
        return lang == 1 ? en : (lang == 2 ? jv : id);
    }

    private static Sprite MakeWhitePillSprite()
    {
        int w = 96, h = 44, r = 21;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Color[] pix = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float cx = Mathf.Clamp(x, r - 0.5f, w - r - 0.5f);
                float cy = Mathf.Clamp(y, r - 0.5f, h - r - 0.5f);
                float dist = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                pix[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - dist + 0.65f));
            }
        }
        tex.SetPixels(pix);
        tex.Apply();
        return ToSlicedSprite(tex, r);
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

    private static GameObject CreateSliced(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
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

    private static TMP_Text CreateLabel(string name, Transform parent, string text, float fontSize,
        FontStyles style, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
    {
        GameObject go = CreateRect(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), pos, size);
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
