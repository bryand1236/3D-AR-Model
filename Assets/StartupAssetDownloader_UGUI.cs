using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UGUI Canvas implementation for StartupAssetDownloader.
/// Renders the startup asset download modal using Unity UI instead of OnGUI().
/// </summary>
[DisallowMultipleComponent]
public class StartupAssetDownloader_UGUI : MonoBehaviour
{
    private StartupAssetDownloader downloader;
    private GameObject modalRoot;
    private TMP_Text titleText;
    private TMP_Text subtitleText;
    private Image progressFillImg;
    private TMP_Text progressText;
    private Button primaryBtn;
    private TMP_Text primaryBtnText;
    private Button secondaryBtn;
    private TMP_Text secondaryBtnText;

    private void Start()
    {
        downloader = GetComponent<StartupAssetDownloader>();
        if (downloader == null || !downloader.UseUGUI)
        {
            enabled = false;
            return;
        }
        BuildModal();
    }

    private void Update()
    {
        if (downloader == null || modalRoot == null) return;

        bool active = downloader.currentState != StartupAssetDownloader.DialogState.Closed;
        modalRoot.SetActive(active);
        if (!active) return;

        int lang = LanguageSwitcher.GlobalLanguageIndex;
        switch (downloader.currentState)
        {
            case StartupAssetDownloader.DialogState.Prompt:
                titleText.text = lang == 1 ? "Download 3D Wayang Assets" : "Unduh Aset Wayang 3D";
                subtitleText.text = lang == 1
                    ? "Download 3D models for faster offline AR."
                    : "Unduh model 3D agar AR lebih cepat dan offline.";
                progressFillImg.fillAmount = 0f;
                progressText.text = $"{StartupAssetDownloader.AllModels.Length} Model";
                primaryBtn.gameObject.SetActive(true);
                primaryBtnText.text = lang == 1 ? "Download All" : "Unduh Semua";
                secondaryBtn.gameObject.SetActive(true);
                secondaryBtnText.text = lang == 1 ? "Skip" : "Lewati";
                break;

            case StartupAssetDownloader.DialogState.Downloading:
                titleText.text = lang == 1 ? "Downloading Assets..." : "Mengunduh Aset...";
                subtitleText.text = lang == 1 ? "Please wait a moment" : "Mohon tunggu sebentar";
                float p = Mathf.Clamp01(downloader.OverallProgress);
                progressFillImg.fillAmount = p;
                progressText.text = $"{Mathf.RoundToInt(p * 100f)}%";
                primaryBtn.gameObject.SetActive(false);
                secondaryBtn.gameObject.SetActive(true);
                secondaryBtnText.text = lang == 1 ? "Cancel" : "Batal";
                break;

            case StartupAssetDownloader.DialogState.Completed:
                titleText.text = lang == 1 ? "Download Complete" : "Unduhan Selesai";
                subtitleText.text = lang == 1 ? "All Wayang models are ready." : "Semua model Wayang siap digunakan.";
                progressFillImg.fillAmount = 1f;
                progressText.text = "100%";
                primaryBtn.gameObject.SetActive(true);
                primaryBtnText.text = lang == 1 ? "Continue" : "Lanjutkan";
                secondaryBtn.gameObject.SetActive(false);
                break;

            case StartupAssetDownloader.DialogState.Failed:
                titleText.text = lang == 1 ? "Download Failed" : "Unduhan Gagal";
                subtitleText.text = lang == 1 ? "Check your connection and retry." : "Periksa koneksi lalu coba lagi.";
                primaryBtn.gameObject.SetActive(true);
                primaryBtnText.text = lang == 1 ? "Retry" : "Coba Lagi";
                secondaryBtn.gameObject.SetActive(true);
                secondaryBtnText.text = lang == 1 ? "Close" : "Tutup";
                break;
        }
    }

    private void BuildModal()
    {
        GameObject canvasGo = new GameObject("StartupDownloader_Canvas");
        canvasGo.transform.SetParent(transform, false);
        Canvas c = canvasGo.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 25;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        modalRoot = CreateRect("Backdrop", canvasGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image bg = modalRoot.AddComponent<Image>();
        bg.color = new Color(0.03f, 0.02f, 0.02f, 0.80f);

        GameObject card = CreateRect("ModalCard", modalRoot.transform, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 520f));
        Image cardImg = card.AddComponent<Image>();
        cardImg.color = new Color(0.12f, 0.09f, 0.06f, 0.98f);

        titleText = CreateLabel("Title", card.transform, "Unduh Aset Wayang 3D", 42f, FontStyles.Bold,
            new Color(0.95f, 0.78f, 0.32f, 1f), new Vector2(0f, 165f), new Vector2(760f, 70f));
        subtitleText = CreateLabel("Subtitle", card.transform, "", 28f, FontStyles.Normal,
            new Color(0.88f, 0.84f, 0.76f, 1f), new Vector2(0f, 95f), new Vector2(760f, 60f));

        GameObject trackGo = CreateRect("ProgressTrack", card.transform, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 15f), new Vector2(720f, 24f));
        Image trackImg = trackGo.AddComponent<Image>();
        trackImg.color = new Color(0.22f, 0.18f, 0.14f, 1f);

        GameObject fillGo = CreateRect("ProgressFill", trackGo.transform, Vector2.zero, Vector2.one,
            new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        progressFillImg = fillGo.AddComponent<Image>();
        progressFillImg.color = new Color(0.95f, 0.78f, 0.32f, 1f);
        progressFillImg.type = Image.Type.Filled;
        progressFillImg.fillMethod = Image.FillMethod.Horizontal;

        progressText = CreateLabel("ProgressPct", card.transform, "0%", 30f, FontStyles.Bold,
            Color.white, new Vector2(0f, -35f), new Vector2(400f, 50f));

        primaryBtn = CreateBtn("PrimaryBtn", card.transform, new Vector2(180f, -150f), new Vector2(320f, 92f),
            new Color(0.82f, 0.36f, 0.14f, 1f), "Unduh Semua", out primaryBtnText, () =>
            {
                if (downloader.currentState == StartupAssetDownloader.DialogState.Completed)
                    downloader.CloseDialog();
                else
                    downloader.StartDownloadSelected();
            });

        secondaryBtn = CreateBtn("SecondaryBtn", card.transform, new Vector2(-180f, -150f), new Vector2(320f, 92f),
            new Color(0.20f, 0.16f, 0.12f, 1f), "Lewati", out secondaryBtnText, () =>
            {
                if (downloader.currentState == StartupAssetDownloader.DialogState.Downloading)
                    downloader.CancelDownloads();
                else
                    downloader.CloseDialog();
            });

        modalRoot.SetActive(false);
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

    private static TMP_Text CreateLabel(string name, Transform parent, string text, float fontSize,
        FontStyles style, Color color, Vector2 pos, Vector2 size)
    {
        GameObject go = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), pos, size);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Button CreateBtn(string name, Transform parent, Vector2 pos, Vector2 size, Color bg,
        string label, out TMP_Text lblOut, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), pos, size);
        Image img = go.AddComponent<Image>();
        img.color = bg;
        Button btn = go.AddComponent<Button>();
        btn.onClick.AddListener(onClick);
        lblOut = CreateLabel("Label", go.transform, label, 30f, FontStyles.Bold, Color.white, Vector2.zero, size);
        return btn;
    }
}
