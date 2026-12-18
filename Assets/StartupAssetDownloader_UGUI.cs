using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full UGUI Canvas implementation of StartupAssetDownloader unified onto the
/// Kelir Dalang Stage system (DESIGN.md), with responsive portrait/landscape sizing,
/// Escape handling, drawn toggle indicators, and dirty-checked UI updates.
/// </summary>
[DisallowMultipleComponent]
public class StartupAssetDownloader_UGUI : MonoBehaviour
{
    private StartupAssetDownloader dl;
    private CanvasScaler scaler;
    private GameObject backdropGo;
    private RectTransform modalCardRt;

    private int lastScreenW = -1;
    private int lastScreenH = -1;
    private bool isLandscapeLayout = false;

    private TMP_Text titleText;
    private TMP_Text subtitleText;
    private RectTransform bodyWrapRt;

    // Prompt state
    private GameObject promptGroup;
    private bool showCustomList = false;
    private GameObject customizeToggleGo;
    private TMP_Text customizeToggleText;
    private TMP_Text summaryText;
    private GameObject selectAllGo;
    private TMP_Text selectAllText;
    private GameObject clearSelGo;
    private TMP_Text clearSelText;
    private GameObject choicesScrollGo;
    private RectTransform choicesScrollRt;
    private Image[] promptRowBgs;
    private Image[] promptCheckBoxes;
    private Image[] promptCheckBorders;
    private TMP_Text[] promptRowLabels;
    private TMP_Text[] promptRowStatuses;
    private Image primaryBtnBg;
    private Image primaryBtnBorder;
    private TMP_Text primaryBtnText;
    private TMP_Text laterBtnText;
    private RectTransform primaryBtnRt;
    private RectTransform laterBtnRt;
    private RectTransform promptDividerRt;

    // Downloading state
    private GameObject downloadingGroup;
    private TMP_Text dlStatusText;
    private RectTransform barFillRt;
    private TMP_Text barPctText;
    private Image[] dlRowBgs;
    private Image[] dlRowBorders;
    private TMP_Text[] dlRowLabels;
    private TMP_Text[] dlRowStatuses;
    private TMP_Text cancelDlText;

    // Completed / Failed state
    private GameObject messageGroup;
    private TMP_Text messageBodyText;
    private TMP_Text msgPrimaryText;
    private GameObject msgSecondaryGo;
    private TMP_Text msgSecondaryText;

    // Dirty-check caches
    private StartupAssetDownloader.DialogState lastState = StartupAssetDownloader.DialogState.Closed;
    private int lastPromptKey = -1;
    private int lastDlPercent = -1;
    private int lastDlIdx = -2;
    private int lastDlLang = -1;
    private string lastDlStatus = null;
    private int lastMsgLang = -1;
    private StartupAssetDownloader.DialogState lastMsgState = StartupAssetDownloader.DialogState.Closed;
    private string lastErrMsg = null;

    private void Start()
    {
        dl = GetComponent<StartupAssetDownloader>();
        if (dl == null || !dl.UseUGUI)
        {
            enabled = false;
            return;
        }
        WayangKelirUI.EnsureEventSystem();
        BuildCanvas();
    }

    private void Update()
    {
        if (dl == null || backdropGo == null) return;

        bool active = dl.currentState != StartupAssetDownloader.DialogState.Closed;
        if (backdropGo.activeSelf != active)
        {
            backdropGo.SetActive(active);
            if (!active)
            {
                lastState = StartupAssetDownloader.DialogState.Closed;
                return;
            }
            InvalidateCaches();
        }
        if (!active) return;

        if (WayangKelirUI.WasEscapePressedThisFrame())
        {
            if (dl.currentState == StartupAssetDownloader.DialogState.Downloading)
                dl.CancelDownloads();
            else
                dl.CloseDialog();
            return;
        }

        ApplyOrientationLayout();

        int lang = LanguageSwitcher.GlobalLanguageIndex;
        if (dl.currentState != lastState)
        {
            lastState = dl.currentState;
            promptGroup.SetActive(dl.currentState == StartupAssetDownloader.DialogState.Prompt);
            downloadingGroup.SetActive(dl.currentState == StartupAssetDownloader.DialogState.Downloading);
            messageGroup.SetActive(dl.currentState == StartupAssetDownloader.DialogState.Completed
                || dl.currentState == StartupAssetDownloader.DialogState.Failed);
            InvalidateCaches();
        }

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

    private void InvalidateCaches()
    {
        lastPromptKey = -1;
        lastDlPercent = -1;
        lastDlIdx = -2;
        lastDlLang = -1;
        lastDlStatus = null;
        lastMsgLang = -1;
        lastMsgState = StartupAssetDownloader.DialogState.Closed;
        lastErrMsg = null;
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
        scaler.referenceResolution = landscape ? new Vector2(1020f, 574f) : new Vector2(520f, 924f);
        scaler.matchWidthOrHeight = landscape ? 0.5f : 0.20f;
        InvalidateCaches();
    }

    private void UpdateCardSize(float portraitW, float portraitH, float landscapeW, float landscapeH)
    {
        if (modalCardRt == null) return;
        modalCardRt.sizeDelta = isLandscapeLayout
            ? new Vector2(landscapeW, landscapeH)
            : new Vector2(portraitW, portraitH);
    }

    private void UpdatePrompt(int lang)
    {
        int selMask = 0;
        int cachedMask = 0;
        for (int i = 0; i < StartupAssetDownloader.AllModels.Length; i++)
        {
            if (StartupAssetDownloader.AllModels[i].isSelected) selMask |= (1 << i);
            if (StartupAssetDownloader.IsModelCached(StartupAssetDownloader.AllModels[i])) cachedMask |= (1 << i);
        }

        int key = lang | (showCustomList ? 8 : 0) | (isLandscapeLayout ? 16 : 0) | (selMask << 5) | (cachedMask << 12);
        if (key == lastPromptKey) return;
        lastPromptKey = key;

        UpdateCardSize(480f, showCustomList ? 760f : 490f, 720f, showCustomList ? 510f : 390f);
        ApplyPromptFooterLayout();

        titleText.text = L(lang, "Unduh Model Wayang 3D", "Download 3D Wayang Models", "Undhuh Modhel Wayang 3D");
        subtitleText.text = L(lang,
            "Simpan model 3D di perangkat agar AR tampil instan.",
            "Cache 3D models on your device for instant AR display.",
            "Simpen modhel 3D ing piranti supaya AR langsung katon.");

        if (selectAllGo != null) selectAllGo.SetActive(showCustomList);
        if (clearSelGo != null) clearSelGo.SetActive(showCustomList);
        if (choicesScrollGo != null) choicesScrollGo.SetActive(showCustomList);
        if (summaryText != null) summaryText.gameObject.SetActive(!showCustomList);

        selectAllText.text = L(lang, "Pilih Semua", "Select All", "Pilih Kabeh");
        clearSelText.text = L(lang, "Kosongkan", "Clear", "Busek");

        int selectedCount = 0;
        int missingCount = 0;
        long missingBytes = 0;
        for (int i = 0; i < StartupAssetDownloader.AllModels.Length; i++)
        {
            var entry = StartupAssetDownloader.AllModels[i];
            if (entry.isSelected) selectedCount++;
            bool cached = (cachedMask & (1 << i)) != 0;

            promptRowLabels[i].text = $"{entry.displayName}  ({entry.formattedSize})";
            promptRowBgs[i].color = entry.isSelected ? WayangKelirUI.ControlSurface : WayangKelirUI.OuterTeak;
            promptCheckBoxes[i].color = entry.isSelected ? WayangKelirUI.BrassAccent : WayangKelirUI.TrackTrough;
            promptCheckBorders[i].color = entry.isSelected ? WayangKelirUI.BrassAccent : WayangKelirUI.BrassHairline;

            if (cached)
            {
                promptRowStatuses[i].text = L(lang, "Tersedia", "Ready", "Cumepak");
                promptRowStatuses[i].color = WayangKelirUI.ReadySage;
            }
            else if (entry.isSelected)
            {
                promptRowStatuses[i].text = L(lang, "Dipilih", "Selected", "Dipilih");
                promptRowStatuses[i].color = WayangKelirUI.BrassAccent;
                missingCount++;
                missingBytes += entry.fileSizeBytes;
            }
            else
            {
                promptRowStatuses[i].text = L(lang, "Lewati", "Skip", "Liwati");
                promptRowStatuses[i].color = WayangKelirUI.MutedParchment;
            }
        }

        int totalCount = StartupAssetDownloader.AllModels.Length;
        if (customizeToggleText != null)
        {
            customizeToggleText.text = showCustomList
                ? L(lang, "Sembunyikan daftar  ▲", "Hide character list  ▲", "Singidake dhaptar  ▲")
                : L(lang, $"Pilih karakter ({selectedCount}/{totalCount})  ▼", $"Choose characters ({selectedCount}/{totalCount})  ▼", $"Pilih paraga ({selectedCount}/{totalCount})  ▼");
        }
        if (summaryText != null && !showCustomList)
        {
            summaryText.text = missingCount > 0
                ? L(lang,
                    $"{missingCount} model siap diunduh (~{StartupAssetDownloader.FormatBytes(missingBytes)}).",
                    $"{missingCount} models ready to download (~{StartupAssetDownloader.FormatBytes(missingBytes)}).",
                    $"{missingCount} modhel siap diundhuh (~{StartupAssetDownloader.FormatBytes(missingBytes)}).")
                : L(lang,
                    "Semua model pilihan sudah tersimpan di perangkat.",
                    "All selected models are already cached on this device.",
                    "Kabeh modhel pilihan wis kasimpen ing piranti.");
        }

        primaryBtnBg.color = WayangKelirUI.BrassAccent;
        primaryBtnBorder.color = WayangKelirUI.BrassAccent;
        primaryBtnText.color = WayangKelirUI.DrawerTeak;
        primaryBtnText.text = missingCount > 0
            ? L(lang,
                $"Unduh ({missingCount})  •  ~{StartupAssetDownloader.FormatBytes(missingBytes)}",
                $"Download ({missingCount})  •  ~{StartupAssetDownloader.FormatBytes(missingBytes)}",
                $"Undhuh ({missingCount})  •  ~{StartupAssetDownloader.FormatBytes(missingBytes)}")
            : L(lang, "Mulai Jelajah AR", "Start AR Experience", "Miwiti Jelajah AR");

        laterBtnText.text = L(lang, "Nanti Saja (Unduh Saat Pindai)", "Later (Download on Scan)", "Mengko Wae (Undhuh Pas Dipindai)");
    }

    private void UpdateDownloading(int lang)
    {
        float ratio = Mathf.Clamp01(dl.OverallProgress);
        int pct = Mathf.RoundToInt(ratio * 100f);
        int currIdx = dl.CurrentlyDownloadingIndex;
        int filePct = Mathf.Clamp(Mathf.RoundToInt(dl.CurrentFileProgress * 100f), 0, 100);
        string statusMsg = dl.CurrentStatusMessage ?? "";

        if (lang != lastDlLang)
        {
            UpdateCardSize(480f, 760f, 720f, 510f);
            titleText.text = L(lang, "Mengunduh Model 3D...", "Downloading 3D Models...", "Ngundhuh Modhel 3D...");
            subtitleText.text = "";
            cancelDlText.text = L(lang, "Batal / Lanjutkan Nanti", "Cancel / Continue Later", "Batal / Banjurake Mengko");
        }

        if (statusMsg != lastDlStatus)
        {
            lastDlStatus = statusMsg;
            dlStatusText.text = statusMsg;
        }

        if (barFillRt != null)
        {
            barFillRt.gameObject.SetActive(ratio > 0.01f);
            barFillRt.anchorMax = new Vector2(Mathf.Max(0.03f, ratio), 1f);
        }

        if (pct != lastDlPercent || currIdx != lastDlIdx || lang != lastDlLang)
        {
            long est = dl.TotalBytesDownloadedSoFar + (long)(dl.CurrentFileProgress *
                (currIdx >= 0 ? StartupAssetDownloader.AllModels[currIdx].fileSizeBytes : 0));
            barPctText.text = $"{pct}%  ({StartupAssetDownloader.FormatBytes(est)} / {StartupAssetDownloader.FormatBytes(dl.TotalBytesToDownload)})";
        }

        if (currIdx != lastDlIdx || pct != lastDlPercent || lang != lastDlLang)
        {
            for (int i = 0; i < StartupAssetDownloader.AllModels.Length; i++)
            {
                var entry = StartupAssetDownloader.AllModels[i];
                bool cached = StartupAssetDownloader.IsModelCached(entry);
                bool isCurr = i == currIdx;
                dlRowBgs[i].color = isCurr ? WayangKelirUI.BlencongGlow : WayangKelirUI.ControlSurface;
                dlRowBorders[i].color = isCurr ? WayangKelirUI.BrassAccent : WayangKelirUI.QuietRule;
                dlRowLabels[i].text = $"{entry.displayName}  ({entry.formattedSize})";

                if (!entry.isSelected)
                {
                    dlRowStatuses[i].text = L(lang, "Dilewati", "Skipped", "Diliwati");
                    dlRowStatuses[i].color = WayangKelirUI.MutedParchment;
                }
                else if (cached)
                {
                    dlRowStatuses[i].text = L(lang, "Tersedia", "Ready", "Cumepak");
                    dlRowStatuses[i].color = WayangKelirUI.ReadySage;
                }
                else if (isCurr)
                {
                    dlRowStatuses[i].text = $"{filePct}%";
                    dlRowStatuses[i].color = WayangKelirUI.BrassAccent;
                }
                else
                {
                    dlRowStatuses[i].text = L(lang, "Antrean", "Queued", "Antri");
                    dlRowStatuses[i].color = WayangKelirUI.BodyParchment;
                }
            }
        }

        lastDlPercent = pct;
        lastDlIdx = currIdx;
        lastDlLang = lang;
    }

    private void UpdateCompleted(int lang)
    {
        if (lastMsgState == StartupAssetDownloader.DialogState.Completed && lastMsgLang == lang) return;
        lastMsgState = StartupAssetDownloader.DialogState.Completed;
        lastMsgLang = lang;

        UpdateCardSize(480f, 460f, 680f, 410f);
        titleText.text = L(lang, "Unduhan Berhasil", "Download Complete", "Pangundhuhan Kasil");
        subtitleText.text = "";
        messageBodyText.text = L(lang,
            "Model 3D pilihan telah tersimpan di perangkat.\nKartu AR kini dapat ditampilkan secara instan.",
            "Selected 3D models are cached on your device.\nAR cards will now display instantly.",
            "Modhel 3D pilihan wis kasimpen ing piranti.\nKertu AR saiki bisa langsung katon.");
        msgPrimaryText.text = L(lang, "Mulai Jelajah AR", "Start AR Experience", "Miwiti Jelajah AR");
        msgSecondaryGo.SetActive(false);
    }

    private void UpdateFailed(int lang)
    {
        string err = dl.ErrorMessage ?? "";
        if (lastMsgState == StartupAssetDownloader.DialogState.Failed && lastMsgLang == lang && err == lastErrMsg) return;
        lastMsgState = StartupAssetDownloader.DialogState.Failed;
        lastMsgLang = lang;
        lastErrMsg = err;

        UpdateCardSize(480f, 500f, 680f, 440f);
        titleText.text = L(lang, "Unduhan Terputus", "Download Interrupted", "Pangundhuhan Pedhot");
        subtitleText.text = "";
        messageBodyText.text = string.IsNullOrEmpty(err)
            ? L(lang, "Periksa koneksi internet Anda lalu coba lagi.", "Check your internet connection and try again.", "Priksa sambungan internet panjenengan banjur coba maneh.")
            : err;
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

        scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960f, 1705f);
        scaler.matchWidthOrHeight = 0.25f;
        canvasGo.AddComponent<GraphicRaycaster>();

        backdropGo = CreateRect("Backdrop", canvasGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image bg = backdropGo.AddComponent<Image>();
        bg.color = WayangKelirUI.ScrimBackdrop;

        Transform safeArea = SafeAreaFitter.CreateSafeAreaContainer(backdropGo.transform);
        GameObject card = WayangKelirUI.CreateFramedPlate("ModalCard", safeArea, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 560f),
            WayangKelirUI.DrawerTeak, WayangKelirUI.BrassHairline, out _, out _);
        modalCardRt = card.GetComponent<RectTransform>();

        GameObject contentWrap = CreateRect("ContentWrap", card.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        bodyWrapRt = contentWrap.GetComponent<RectTransform>();
        bodyWrapRt.offsetMin = new Vector2(32f, 26f);
        bodyWrapRt.offsetMax = new Vector2(-32f, -26f);

        titleText = CreateLabel("Title", contentWrap.transform, "", 24f, FontStyles.Bold, WayangKelirUI.ParchmentIvory,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), new Vector2(0f, 38f));
        subtitleText = CreateLabel("Subtitle", contentWrap.transform, "", 17f, FontStyles.Normal, WayangKelirUI.MutedParchment,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -66f), new Vector2(0f, 36f));

        BuildPromptGroup(contentWrap.transform);
        BuildDownloadingGroup(contentWrap.transform);
        BuildMessageGroup(contentWrap.transform);

        ApplyOrientationLayout(true);
        backdropGo.SetActive(false);
    }

    private void BuildPromptGroup(Transform parent)
    {
        promptGroup = CreateRect("PromptGroup", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        RectTransform pgRt = promptGroup.GetComponent<RectTransform>();
        pgRt.offsetMin = new Vector2(0f, 0f);
        pgRt.offsetMax = new Vector2(0f, -92f);

        summaryText = CreateLabel("SummaryTxt", promptGroup.transform, "", 19f, FontStyles.Normal, WayangKelirUI.BodyParchment,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), new Vector2(0f, 48f));

        customizeToggleGo = CreateKelirBtn("CustomizeToggleBtn", promptGroup.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(0f, 64f),
            WayangKelirUI.ControlSurface, WayangKelirUI.BrassHairline, () =>
            {
                showCustomList = !showCustomList;
                lastPromptKey = -1;
            }, out _, out _);
        customizeToggleText = CreateLabel("Lbl", customizeToggleGo.transform, "", 18f, FontStyles.Bold, WayangKelirUI.ParchmentIvory,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        selectAllGo = CreateKelirBtn("SelectAllBtn", promptGroup.transform, new Vector2(0f, 1f), new Vector2(0.49f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -158f), new Vector2(0f, 64f),
            WayangKelirUI.ControlSurface, WayangKelirUI.BrassHairline, () => { StartupAssetDownloader.SelectAll(); lastPromptKey = -1; }, out _, out _);
        selectAllText = CreateLabel("Lbl", selectAllGo.transform, "", 18f, FontStyles.Bold, WayangKelirUI.BodyParchment,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        clearSelGo = CreateKelirBtn("ClearSelBtn", promptGroup.transform, new Vector2(0.51f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -158f), new Vector2(0f, 64f),
            WayangKelirUI.ControlSurface, WayangKelirUI.BrassHairline, () => { StartupAssetDownloader.DeselectAll(); lastPromptKey = -1; }, out _, out _);
        clearSelText = CreateLabel("Lbl", clearSelGo.transform, "", 18f, FontStyles.Bold, WayangKelirUI.BodyParchment,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Scrollable Viewport anchored flexibly between top controls and bottom action footer
        choicesScrollGo = CreateRect("ChoicesScroll", promptGroup.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        choicesScrollRt = choicesScrollGo.GetComponent<RectTransform>();
        choicesScrollRt.offsetMin = new Vector2(0f, 168f);
        choicesScrollRt.offsetMax = new Vector2(0f, -232f);

        ScrollRect sr = choicesScrollGo.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 24f;

        GameObject viewport = CreateRect("Viewport", choicesScrollGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), new Vector2(-8f, 0f), new Vector2(-16f, 0f));
        viewport.AddComponent<RectMask2D>();
        Image vpImg = viewport.AddComponent<Image>();
        vpImg.color = Color.clear;

        int count = StartupAssetDownloader.AllModels.Length;
        float rowStride = 86f;
        GameObject content = CreateRect("Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, count * rowStride));

        promptRowBgs = new Image[count];
        promptCheckBoxes = new Image[count];
        promptCheckBorders = new Image[count];
        promptRowLabels = new TMP_Text[count];
        promptRowStatuses = new TMP_Text[count];

        for (int i = 0; i < count; i++)
        {
            int idx = i;
            float rowY = -i * rowStride;
            GameObject row = WayangKelirUI.CreateFramedPlate($"Row_{i}", content.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, rowY), new Vector2(0f, 76f),
                WayangKelirUI.ControlSurface, WayangKelirUI.QuietRule, out promptRowBgs[i], out _);
            promptRowBgs[i].raycastTarget = true;
            Button rowBtn = row.AddComponent<Button>();
            rowBtn.transition = Selectable.Transition.None;
            WayangKelirUI.AttachTapFeedback(row);
            rowBtn.onClick.AddListener(() =>
            {
                StartupAssetDownloader.AllModels[idx].isSelected = !StartupAssetDownloader.AllModels[idx].isSelected;
                lastPromptKey = -1;
            });

            // Authentic drawn SDF indicator square (replaces ASCII [✓] / [ ])
            WayangKelirUI.CreateFramedPlate("CheckBox", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(26f, 26f),
                WayangKelirUI.BrassAccent, WayangKelirUI.BrassAccent, out promptCheckBoxes[i], out promptCheckBorders[i]);

            promptRowLabels[i] = CreateLabel("Name", row.transform, "", 19f, FontStyles.Normal, WayangKelirUI.ParchmentIvory,
                new Vector2(0f, 0f), new Vector2(0.68f, 1f), new Vector2(34f, 0f), new Vector2(-72f, 0f));
            promptRowLabels[i].alignment = TextAlignmentOptions.MidlineLeft;

            promptRowStatuses[i] = CreateLabel("Status", row.transform, "", 17f, FontStyles.Bold, WayangKelirUI.ReadySage,
                new Vector2(0.68f, 0f), new Vector2(1f, 1f), new Vector2(-10f, 0f), new Vector2(-24f, 0f));
            promptRowStatuses[i].alignment = TextAlignmentOptions.MidlineRight;
        }

        // Scrollbar
        GameObject sbGo = CreateRect("Scrollbar", choicesScrollGo.transform, new Vector2(1f, 0f), new Vector2(1f, 1f),
            new Vector2(1f, 0.5f), Vector2.zero, new Vector2(6f, 0f));
        Image sbTrack = sbGo.AddComponent<Image>();
        sbTrack.color = WayangKelirUI.QuietRule;
        Scrollbar sb = sbGo.AddComponent<Scrollbar>();
        sb.direction = Scrollbar.Direction.BottomToTop;

        GameObject slideArea = CreateRect("SlidingArea", sbGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        GameObject handleGo = CreateRect("Handle", slideArea.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image handleImg = handleGo.AddComponent<Image>();
        handleImg.color = WayangKelirUI.BrassAccent;
        sb.handleRect = handleGo.GetComponent<RectTransform>();
        sb.targetGraphic = handleImg;

        sr.viewport = viewport.GetComponent<RectTransform>();
        sr.content = content.GetComponent<RectTransform>();
        sr.verticalScrollbar = sb;
        sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        // Divider above action footer
        Image divImg = WayangKelirUI.CreateHorizontalRule("Divider", promptGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            1.5f, WayangKelirUI.DividerRule);
        promptDividerRt = divImg.rectTransform;
        promptDividerRt.anchoredPosition = new Vector2(0f, 160f);

        GameObject primGo = CreateKelirBtn("PrimaryBtn", promptGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(0f, 68f),
            WayangKelirUI.BrassAccent, WayangKelirUI.BrassAccent, () =>
            {
                if (StartupAssetDownloader.GetSelectedMissingCount() > 0) dl.StartDownloadSelected();
                else dl.CloseDialog();
            }, out primaryBtnBg, out primaryBtnBorder);
        primaryBtnRt = primGo.GetComponent<RectTransform>();
        primaryBtnText = CreateLabel("Lbl", primGo.transform, "", 21f, FontStyles.Bold, WayangKelirUI.DrawerTeak,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        GameObject laterGo = CreateKelirBtn("LaterBtn", promptGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(0f, 64f),
            WayangKelirUI.ControlSurface, WayangKelirUI.BrassHairline, () => dl.CloseDialog(), out _, out _);
        laterBtnRt = laterGo.GetComponent<RectTransform>();
        laterBtnText = CreateLabel("Lbl", laterGo.transform, "", 18f, FontStyles.Normal, WayangKelirUI.BodyParchment,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    private void ApplyPromptFooterLayout()
    {
        float customTopShift = showCustomList ? 72f : 0f;
        if (customizeToggleGo != null)
        {
            ((RectTransform)customizeToggleGo.transform).anchoredPosition = new Vector2(0f, -84f + customTopShift);
        }
        if (selectAllGo != null)
        {
            ((RectTransform)selectAllGo.transform).anchoredPosition = new Vector2(0f, -158f + customTopShift);
        }
        if (clearSelGo != null)
        {
            ((RectTransform)clearSelGo.transform).anchoredPosition = new Vector2(0f, -158f + customTopShift);
        }
        if (choicesScrollRt != null)
        {
            choicesScrollRt.offsetMin = new Vector2(0f, isLandscapeLayout ? 92f : 168f);
            choicesScrollRt.offsetMax = new Vector2(0f, -232f + customTopShift);
        }
        if (promptDividerRt != null)
        {
            promptDividerRt.anchoredPosition = new Vector2(0f, isLandscapeLayout ? 82f : 160f);
        }
        if (primaryBtnRt != null)
        {
            primaryBtnRt.anchorMin = isLandscapeLayout ? new Vector2(0.52f, 0f) : new Vector2(0f, 0f);
            primaryBtnRt.anchorMax = new Vector2(1f, 0f);
            primaryBtnRt.anchoredPosition = new Vector2(0f, isLandscapeLayout ? 2f : 78f);
            primaryBtnRt.sizeDelta = new Vector2(0f, isLandscapeLayout ? 64f : 68f);
        }
        if (laterBtnRt != null)
        {
            laterBtnRt.anchorMin = new Vector2(0f, 0f);
            laterBtnRt.anchorMax = isLandscapeLayout ? new Vector2(0.48f, 0f) : new Vector2(1f, 0f);
            laterBtnRt.anchoredPosition = new Vector2(0f, 2f);
            laterBtnRt.sizeDelta = new Vector2(0f, 64f);
        }
    }

    private void BuildDownloadingGroup(Transform parent)
    {
        downloadingGroup = CreateRect("DownloadingGroup", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        RectTransform dgRt = downloadingGroup.GetComponent<RectTransform>();
        dgRt.offsetMin = Vector2.zero;
        dgRt.offsetMax = new Vector2(0f, -82f);

        dlStatusText = CreateLabel("StatusMsg", downloadingGroup.transform, "", 19f, FontStyles.Normal, WayangKelirUI.BrassAccent,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -14f), new Vector2(0f, 38f));

        GameObject track = WayangKelirUI.CreateFramedPlate("ProgressTrack", downloadingGroup.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(0f, 44f),
            WayangKelirUI.TrackTrough, WayangKelirUI.QuietRule, out _, out _);

        GameObject fillGo = CreateRect("ProgressFill", track.transform, Vector2.zero, Vector2.one,
            new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        Image fillImg = fillGo.AddComponent<Image>();
        fillImg.sprite = WayangKelirUI.GetBarFillSprite();
        fillImg.type = Image.Type.Sliced;
        fillImg.color = WayangKelirUI.BrassAccent;
        fillImg.raycastTarget = false;
        barFillRt = fillGo.GetComponent<RectTransform>();

        barPctText = CreateLabel("PctLbl", track.transform, "0%", 18f, FontStyles.Bold, WayangKelirUI.ParchmentIvory,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Scrollable list of downloads so even short landscape screens never clip
        GameObject listScroll = CreateRect("DlListScroll", downloadingGroup.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        RectTransform lsRt = listScroll.GetComponent<RectTransform>();
        lsRt.offsetMin = new Vector2(0f, 84f);
        lsRt.offsetMax = new Vector2(0f, -110f);
        ScrollRect sr = listScroll.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;

        GameObject vp = CreateRect("Viewport", listScroll.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        vp.AddComponent<RectMask2D>();
        vp.AddComponent<Image>().color = Color.clear;

        int count = StartupAssetDownloader.AllModels.Length;
        float stride = 74f;
        GameObject content = CreateRect("Content", vp.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, count * stride));

        dlRowBgs = new Image[count];
        dlRowBorders = new Image[count];
        dlRowLabels = new TMP_Text[count];
        dlRowStatuses = new TMP_Text[count];

        for (int i = 0; i < count; i++)
        {
            float rowY = -i * stride;
            GameObject row = WayangKelirUI.CreateFramedPlate($"DlRow_{i}", content.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, rowY), new Vector2(0f, 66f),
                WayangKelirUI.ControlSurface, WayangKelirUI.QuietRule, out dlRowBgs[i], out dlRowBorders[i]);

            dlRowLabels[i] = CreateLabel("Name", row.transform, "", 19f, FontStyles.Normal, WayangKelirUI.ParchmentIvory,
                new Vector2(0f, 0f), new Vector2(0.68f, 1f), new Vector2(14f, 0f), new Vector2(-18f, 0f));
            dlRowLabels[i].alignment = TextAlignmentOptions.MidlineLeft;

            dlRowStatuses[i] = CreateLabel("Status", row.transform, "", 17f, FontStyles.Bold, WayangKelirUI.BodyParchment,
                new Vector2(0.68f, 0f), new Vector2(1f, 1f), new Vector2(-10f, 0f), new Vector2(-24f, 0f));
            dlRowStatuses[i].alignment = TextAlignmentOptions.MidlineRight;
        }
        sr.viewport = vp.GetComponent<RectTransform>();
        sr.content = content.GetComponent<RectTransform>();

        GameObject cancelGo = CreateKelirBtn("CancelDlBtn", downloadingGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(0f, 66f),
            WayangKelirUI.ControlSurface, WayangKelirUI.BrassHairline, () => dl.CancelDownloads(), out _, out _);
        cancelDlText = CreateLabel("Lbl", cancelGo.transform, "", 19f, FontStyles.Bold, WayangKelirUI.ParchmentIvory,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    private void BuildMessageGroup(Transform parent)
    {
        messageGroup = CreateRect("MessageGroup", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        RectTransform mgRt = messageGroup.GetComponent<RectTransform>();
        mgRt.offsetMin = Vector2.zero;
        mgRt.offsetMax = new Vector2(0f, -80f);

        messageBodyText = CreateLabel("MsgBody", messageGroup.transform, "", 25f, FontStyles.Normal, WayangKelirUI.BodyParchment,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        RectTransform msgBodyRt = messageBodyText.GetComponent<RectTransform>();
        msgBodyRt.offsetMin = new Vector2(0f, 162f);
        msgBodyRt.offsetMax = new Vector2(0f, -8f);

        GameObject primGo = CreateKelirBtn("MsgPrimary", messageGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 82f), new Vector2(0f, 68f),
            WayangKelirUI.BrassAccent, WayangKelirUI.BrassAccent, () =>
            {
                if (dl.currentState == StartupAssetDownloader.DialogState.Failed) dl.StartDownloadSelected();
                else dl.currentState = StartupAssetDownloader.DialogState.Closed;
            }, out _, out _);
        msgPrimaryText = CreateLabel("Lbl", primGo.transform, "", 25f, FontStyles.Bold, WayangKelirUI.DrawerTeak,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        msgSecondaryGo = CreateKelirBtn("MsgSecondary", messageGroup.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(0f, 64f),
            WayangKelirUI.ControlSurface, WayangKelirUI.BrassHairline, () => dl.currentState = StartupAssetDownloader.DialogState.Closed, out _, out _);
        msgSecondaryText = CreateLabel("Lbl", msgSecondaryGo.transform, "", 23f, FontStyles.Normal, WayangKelirUI.BodyParchment,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    private static string L(int lang, string id, string en, string jv)
    {
        return lang == 1 ? en : (lang == 2 ? jv : id);
    }

    private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 pos, Vector2 size)
    {
        return WayangKelirUI.CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
    }

    private static GameObject CreateKelirBtn(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 pos, Vector2 size, Color fill, Color border,
        UnityEngine.Events.UnityAction onClick, out Image fillImg, out Image borderImg)
    {
        GameObject go = WayangKelirUI.CreateFramedPlate(name, parent, anchorMin, anchorMax, pivot, pos, size,
            fill, border, out fillImg, out borderImg);
        fillImg.raycastTarget = true;
        Button btn = go.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        WayangKelirUI.AttachTapFeedback(go);
        if (onClick != null) btn.onClick.AddListener(onClick);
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
