mergeInto(LibraryManager.library, {
    $WayangOpenSteppedExportDialog: function (opts) {
        var modalId = opts.modalId || "wayang-save-modal";
        var existingBar = document.getElementById("wayang-save-bar");
        if (existingBar) existingBar.remove();
        var existing = document.getElementById(modalId);
        if (existing) {
            if (typeof existing._wyCleanup === "function") existing._wyCleanup();
            else existing.remove();
        }

        var lang = opts.lang | 0;
        var isVideo = !!opts.isVideo;
        var t = lang === 1
            ? {
                tabExport: isVideo ? "Export Video" : "Export Photo",
                tabDetails: "File Details",
                save: isVideo ? "Save Video" : "Save Photo",
                download: isVideo ? "Download Video" : "Download PNG",
                close: "Cancel",
                fileLbl: "Filename",
                dimLbl: "Dimensions",
                sizeLbl: "Format & Size",
                ratioLbl: "Aspect Ratio",
                closeAria: isVideo ? "Close save video dialog" : "Close save photo dialog"
            }
            : (lang === 2
                ? {
                    tabExport: isVideo ? "Ekspor Video" : "Ekspor Foto",
                    tabDetails: "Rincian Berkas",
                    save: isVideo ? "Simpen Video" : "Simpen Foto",
                    download: isVideo ? "Undhuh Video" : "Undhuh PNG",
                    close: "Batal",
                    fileLbl: "Jeneng Berkas",
                    dimLbl: "Dimensi",
                    sizeLbl: "Format & Ukuran",
                    ratioLbl: "Rasio",
                    closeAria: isVideo ? "Tutup dialog simpen video" : "Tutup dialog simpen foto"
                }
                : {
                    tabExport: isVideo ? "Ekspor Video" : "Ekspor Foto",
                    tabDetails: "Detail Berkas",
                    save: isVideo ? "Simpan Video" : "Simpan Foto",
                    download: isVideo ? "Unduh Video" : "Unduh PNG",
                    close: "Batal",
                    fileLbl: "Nama Berkas",
                    dimLbl: "Dimensi",
                    sizeLbl: "Format & Ukuran",
                    ratioLbl: "Rasio",
                    closeAria: isVideo ? "Tutup dialog simpan video" : "Tutup dialog simpan foto"
                });

        if (!document.getElementById("wayang-stepped-export-css")) {
            var styleEl = document.createElement("style");
            styleEl.id = "wayang-stepped-export-css";
            styleEl.textContent = [
                "@keyframes wyDeckIn{from{opacity:0;transform:translateY(8px)}to{opacity:1;transform:translateY(0)}}",
                ".wy-export-backdrop{position:fixed;inset:0;z-index:999999;display:flex;align-items:center;justify-content:center;background:rgba(10,7,5,0.92);font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;touch-action:manipulation}",
                ".wy-export-backdrop *{box-sizing:border-box}",
                ".wy-shell{width:100%;height:100dvh;max-width:440px;max-height:860px;min-width:0;background:#120d09;display:flex;flex-direction:column;overflow:hidden;color:#f7efe2;animation:wyDeckIn .2s cubic-bezier(.16,1,.3,1) both;box-shadow:0 24px 64px rgba(0,0,0,0.72)}",
                "@media (min-width:460px){.wy-shell{border:1px solid #32271b;border-radius:16px;height:min(92dvh,844px)}}",
                ".wy-nav{min-height:64px;flex-shrink:0;padding:max(12px,env(safe-area-inset-top)) max(18px,env(safe-area-inset-right)) 12px max(18px,env(safe-area-inset-left));background:#140f0b;border-bottom:1px solid #32271b;display:flex;align-items:center;justify-content:space-between;gap:12px}",
                ".wy-nav-title{font-size:20px;font-weight:700;line-height:1.2;color:#f7efe2;margin:0}",
                ".wy-icon-btn{width:48px;height:48px;min-width:48px;border-radius:10px;background:#18120c;border:1px solid #32271b;color:#f7efe2;display:flex;align-items:center;justify-content:center;cursor:pointer;padding:0;transition:background-color .14s ease,border-color .14s ease}",
                ".wy-icon-btn:hover{background:#7a241e;border-color:#9e7838}",
                ".wy-body{flex:1;min-height:0;min-width:0;display:flex;flex-direction:column;overflow:hidden}",
                ".wy-preview-band{flex:1;min-height:0;min-width:0;padding:16px max(16px,env(safe-area-inset-right)) 16px max(16px,env(safe-area-inset-left));background:#120d09;border-bottom:1px solid #32271b;display:flex;align-items:center;justify-content:center;overflow:hidden}",
                ".wy-frame{width:100%;height:100%;max-width:100%;max-height:100%;min-width:0;min-height:0;background:#0c0806;border:1px solid #9e7838;border-radius:12px;padding:10px;display:flex;align-items:center;justify-content:center;overflow:hidden}",
                ".wy-media{max-width:100%;max-height:100%;width:auto;height:auto;min-width:0;min-height:0;object-fit:contain;border-radius:8px;display:block;-webkit-touch-callout:default}",
                ".wy-deck{background:#140f0b;border-top:2px solid #e5a93b;padding:0 max(18px,env(safe-area-inset-right)) max(20px,env(safe-area-inset-bottom)) max(18px,env(safe-area-inset-left));display:flex;flex-direction:column;gap:12px;flex-shrink:0}",
                ".wy-tabs{display:flex;gap:20px;border-bottom:1px solid #32271b}",
                ".wy-tab{appearance:none;background:none;border:none;border-bottom:2px solid transparent;min-height:48px;padding:12px 4px;font-size:14px;cursor:pointer;font-family:inherit;margin-bottom:-1px;transition:color .14s ease,border-color .14s ease}",
                ".wy-tab[aria-selected='true']{color:#f7efe2;font-weight:700;border-bottom-color:#e5a93b}",
                ".wy-tab[aria-selected='false']{color:#c7b8a3;font-weight:600}",
                ".wy-panel{display:flex;flex-direction:column;gap:11px;min-height:178px;justify-content:flex-start}",
                ".wy-panel[hidden]{display:none}",
                ".wy-spec-line{display:flex;justify-content:space-between;align-items:center;gap:12px;font-size:13px;color:#c7b8a3;font-variant-numeric:tabular-nums}",
                ".wy-spec-name{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}",
                ".wy-spec-res{white-space:nowrap;flex-shrink:0}",
                ".wy-btn{appearance:none;min-height:48px;padding:10px 14px;border-radius:12px;font-family:inherit;font-weight:700;display:flex;align-items:center;justify-content:center;gap:8px;cursor:pointer;text-decoration:none;transition:background-color .14s ease,border-color .14s ease,transform .1s ease}",
                ".wy-btn:active{transform:scale(0.98)}",
                ".wy-btn:focus-visible,.wy-icon-btn:focus-visible,.wy-tab:focus-visible{outline:2px solid #e5a93b;outline-offset:2px}",
                ".wy-primary{background:#e5a93b;border:1px solid #e5a93b;color:#140f0b;font-size:15px}",
                ".wy-primary:hover{background:#eeb956}",
                ".wy-row{display:flex;gap:10px}",
                ".wy-sec{flex:1;min-height:48px;background:#18120c;border:1px solid #9e7838;color:#f7efe2;font-size:14px}",
                ".wy-sec:hover{background:#2b1f16;border-color:#e5a93b}",
                ".wy-quiet{min-width:104px;min-height:48px;background:#18120c;border:1px solid #32271b;color:#c7b8a3;font-size:14px}",
                ".wy-quiet:hover{background:#2b1f16;color:#f7efe2}",
                ".wy-ledger{background:#18120c;border:1px solid #32271b;border-radius:10px;padding:4px 12px;display:flex;flex-direction:column}",
                ".wy-ledger-row{display:flex;justify-content:space-between;align-items:center;gap:12px;padding:8px 0;font-size:13px;border-bottom:1px solid #32271b;font-variant-numeric:tabular-nums}",
                ".wy-ledger-row:last-child{border-bottom:none}",
                ".wy-ledger-lbl{color:#c7b8a3}",
                ".wy-ledger-val{color:#f7efe2;font-weight:600;text-align:right;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;max-width:62%}",
                "@media (min-width:700px) and (min-aspect-ratio:11/10){",
                "  .wy-shell{max-width:860px;width:min(calc(100vw - env(safe-area-inset-left) - env(safe-area-inset-right) - 24px),860px);height:min(92dvh,520px);border:1px solid #9e7838;border-radius:16px}",
                "  .wy-nav{padding:12px 20px}",
                "  .wy-body{flex-direction:row}",
                "  .wy-preview-band{padding:20px;border-bottom:none}",
                "  .wy-deck{width:356px;border-top:2px solid #e5a93b;border-left:1px solid #32271b;padding:0 20px max(18px,env(safe-area-inset-bottom));justify-content:flex-start;overflow-y:auto}",
                "  .wy-panel{flex:1;min-height:0;justify-content:space-between;padding-top:12px;gap:10px}",
                "}",
                "@media (prefers-reduced-motion:reduce){.wy-shell{animation:none}.wy-btn,.wy-icon-btn,.wy-tab{transition:none}}"
            ].join("");
            document.head.appendChild(styleEl);
        }

        var modal = document.createElement("div");
        modal.id = modalId;
        modal.className = "wy-export-backdrop";
        modal.setAttribute("role", "dialog");
        modal.setAttribute("aria-modal", "true");
        modal.setAttribute("aria-label", opts.title || "Save");

        var stopProp = function (ev) { ev.stopPropagation(); };
        modal.addEventListener("touchstart", stopProp, { passive: true });
        modal.addEventListener("mousedown", stopProp);

        var prevFocus = typeof document !== "undefined" ? document.activeElement : null;

        var cleanup = function () {
            document.removeEventListener("keydown", onKeyDown);
            modal._wyCleanup = null;
            if (typeof opts.onClose === "function") opts.onClose();
            if (modal.parentNode) modal.parentNode.removeChild(modal);
            if (prevFocus && typeof prevFocus.focus === "function" && prevFocus.isConnected) {
                try { prevFocus.focus({ preventScroll: true }); } catch (fErr) {}
            }
        };
        modal._wyCleanup = cleanup;
        var onKeyDown = function (ev) {
            if (ev.key === "Escape") {
                cleanup();
                return;
            }
            if (ev.key === "Tab") {
                var focusables = Array.prototype.filter.call(
                    modal.querySelectorAll("button:not([disabled]), a[href], [tabindex]:not([tabindex='-1'])"),
                    function (el) { return !el.closest("[hidden]") && (el.offsetParent !== null || el === document.activeElement); }
                );
                if (focusables.length === 0) return;
                var first = focusables[0];
                var last = focusables[focusables.length - 1];
                if (ev.shiftKey && (document.activeElement === first || !modal.contains(document.activeElement))) {
                    ev.preventDefault();
                    last.focus();
                } else if (!ev.shiftKey && (document.activeElement === last || !modal.contains(document.activeElement))) {
                    ev.preventDefault();
                    first.focus();
                }
            }
        };
        document.addEventListener("keydown", onKeyDown);
        modal.addEventListener("click", function (ev) {
            if (ev.target === modal) cleanup();
        });

        var shell = document.createElement("div");
        shell.className = "wy-shell";

        // 1. Top Navigation Bar
        var nav = document.createElement("div");
        nav.className = "wy-nav";
        var navTitle = document.createElement("h2");
        navTitle.className = "wy-nav-title";
        navTitle.textContent = opts.title || "Simpan";
        nav.appendChild(navTitle);

        var closeBtn = document.createElement("button");
        closeBtn.type = "button";
        closeBtn.className = "wy-icon-btn";
        closeBtn.setAttribute("aria-label", t.closeAria);
        closeBtn.innerHTML = "<svg width='18' height='18' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2.1' stroke-linecap='round'><line x1='6' y1='6' x2='18' y2='18'/><line x1='18' y1='6' x2='6' y2='18'/></svg>";
        closeBtn.onclick = cleanup;
        nav.appendChild(closeBtn);
        shell.appendChild(nav);

        // 2. Body (Preview Band + Stepped Export Deck)
        var body = document.createElement("div");
        body.className = "wy-body";

        var previewBand = document.createElement("div");
        previewBand.className = "wy-preview-band";
        var frame = document.createElement("div");
        frame.className = "wy-frame";
        if (opts.mediaEl) {
            opts.mediaEl.className = "wy-media";
            frame.appendChild(opts.mediaEl);
        }
        previewBand.appendChild(frame);
        body.appendChild(previewBand);

        var deck = document.createElement("div");
        deck.className = "wy-deck";

        var tabs = document.createElement("div");
        tabs.className = "wy-tabs";
        tabs.setAttribute("role", "tablist");

        var tabExport = document.createElement("button");
        tabExport.id = modalId + "-tab-export";
        tabExport.type = "button";
        tabExport.className = "wy-tab";
        tabExport.setAttribute("role", "tab");
        tabExport.setAttribute("aria-selected", "true");
        tabExport.setAttribute("tabindex", "0");
        tabExport.setAttribute("aria-controls", modalId + "-panel-export");
        tabExport.textContent = t.tabExport;

        var tabDetails = document.createElement("button");
        tabDetails.id = modalId + "-tab-details";
        tabDetails.type = "button";
        tabDetails.className = "wy-tab";
        tabDetails.setAttribute("role", "tab");
        tabDetails.setAttribute("aria-selected", "false");
        tabDetails.setAttribute("tabindex", "-1");
        tabDetails.setAttribute("aria-controls", modalId + "-panel-details");
        tabDetails.textContent = t.tabDetails;

        tabs.appendChild(tabExport);
        tabs.appendChild(tabDetails);
        deck.appendChild(tabs);

        var exportPanel = document.createElement("div");
        exportPanel.id = modalId + "-panel-export";
        exportPanel.className = "wy-panel";
        exportPanel.setAttribute("role", "tabpanel");
        exportPanel.setAttribute("aria-labelledby", tabExport.id);

        var detailsPanel = document.createElement("div");
        detailsPanel.id = modalId + "-panel-details";
        detailsPanel.className = "wy-panel";
        detailsPanel.setAttribute("role", "tabpanel");
        detailsPanel.setAttribute("aria-labelledby", tabDetails.id);
        detailsPanel.hidden = true;

        var setTab = function (idx) {
            var isExp = idx === 0;
            tabExport.setAttribute("aria-selected", isExp ? "true" : "false");
            tabDetails.setAttribute("aria-selected", !isExp ? "true" : "false");
            tabExport.setAttribute("tabindex", isExp ? "0" : "-1");
            tabDetails.setAttribute("tabindex", !isExp ? "0" : "-1");
            exportPanel.hidden = !isExp;
            detailsPanel.hidden = isExp;
        };
        tabExport.onclick = function () { setTab(0); };
        tabDetails.onclick = function () { setTab(1); };
        tabs.addEventListener("keydown", function (ev) {
            if (ev.key === "ArrowRight" || ev.key === "ArrowLeft") {
                ev.preventDefault();
                var cur = tabExport.getAttribute("aria-selected") === "true" ? 0 : 1;
                var nextIdx = (cur + 1) % 2;
                setTab(nextIdx);
                (nextIdx === 0 ? tabExport : tabDetails).focus();
            }
        });

        // Export Panel content: Spec line + Primary CTA + [Secondary | Cancel] row
        var specLine = document.createElement("div");
        specLine.className = "wy-spec-line";
        var specName = document.createElement("span");
        specName.className = "wy-spec-name";
        specName.textContent = opts.filename || "";
        var specRes = document.createElement("span");
        specRes.className = "wy-spec-res";
        specRes.textContent = opts.specRight || "";
        specLine.appendChild(specName);
        specLine.appendChild(specRes);
        exportPanel.appendChild(specLine);

        var shareSvg = "<svg width='17' height='17' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round' stroke-linejoin='round' style='flex-shrink:0'><path d='M4 12v7a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-7'/><polyline points='16 6 12 2 8 6'/><line x1='12' y1='2' x2='12' y2='15'/></svg>";
        var downloadSvg = "<svg width='17' height='17' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round' stroke-linejoin='round' style='flex-shrink:0'><path d='M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4'/><polyline points='7 10 12 15 17 10'/><line x1='12' y1='15' x2='12' y2='3'/></svg>";

        var actionsWrap = document.createElement("div");
        actionsWrap.style.cssText = "display:flex;flex-direction:column;gap:10px;";

        var primaryBtnEl = null;
        var cancelBtn = document.createElement("button");
        cancelBtn.type = "button";
        cancelBtn.className = "wy-btn wy-quiet";
        cancelBtn.textContent = t.close;
        cancelBtn.onclick = cleanup;

        if (opts.canShare && opts.shareFile) {
            var shareBtn = document.createElement("button");
            shareBtn.type = "button";
            shareBtn.className = "wy-btn wy-primary";
            shareBtn.innerHTML = shareSvg + "<span>" + t.save + "</span>";
            shareBtn.onclick = function () {
                navigator.share({ files: [opts.shareFile], title: opts.shareTitle || "Wayang AR" }).catch(function (err) {
                    if (err && err.name === "AbortError") return;
                    if (!modal.isConnected) return;
                    if (typeof console !== "undefined" && console.warn) console.warn("[WayangAR] Share failed, falling back to download:", err);
                    var dl = document.createElement("a");
                    dl.href = opts.blobUrl;
                    dl.download = opts.filename;
                    dl.style.display = "none";
                    document.body.appendChild(dl);
                    dl.click();
                    setTimeout(function () {
                        if (dl.parentNode) dl.parentNode.removeChild(dl);
                    }, 1000);
                });
            };
            actionsWrap.appendChild(shareBtn);
            primaryBtnEl = shareBtn;

            var secondaryRow = document.createElement("div");
            secondaryRow.className = "wy-row";

            var dlFallback = document.createElement("a");
            dlFallback.className = "wy-btn wy-sec";
            dlFallback.href = opts.blobUrl;
            dlFallback.download = opts.filename;
            dlFallback.innerHTML = downloadSvg + "<span>" + (opts.downloadLabel || t.download) + "</span>";
            secondaryRow.appendChild(dlFallback);
            secondaryRow.appendChild(cancelBtn);
            actionsWrap.appendChild(secondaryRow);
        } else {
            var dlPrimary = document.createElement("a");
            dlPrimary.className = "wy-btn wy-primary";
            dlPrimary.href = opts.blobUrl;
            dlPrimary.download = opts.filename;
            dlPrimary.innerHTML = downloadSvg + "<span>" + t.save + "</span>";
            actionsWrap.appendChild(dlPrimary);
            primaryBtnEl = dlPrimary;

            cancelBtn.style.width = "100%";
            actionsWrap.appendChild(cancelBtn);
        }

        exportPanel.appendChild(actionsWrap);

        // Details Panel content: Archival Metadata Ledger
        var ledger = document.createElement("div");
        ledger.className = "wy-ledger";
        var addLedgerRow = function (lbl, val) {
            var r = document.createElement("div");
            r.className = "wy-ledger-row";
            var lEl = document.createElement("span");
            lEl.className = "wy-ledger-lbl";
            lEl.textContent = lbl;
            var vEl = document.createElement("span");
            vEl.className = "wy-ledger-val";
            vEl.textContent = val;
            r.appendChild(lEl);
            r.appendChild(vEl);
            ledger.appendChild(r);
            return vEl;
        };
        addLedgerRow(t.fileLbl, opts.filename || "");
        var dimValEl = addLedgerRow(t.dimLbl, opts.dimValue || "-");
        addLedgerRow(t.sizeLbl, opts.sizeValue || "-");
        var ratioValEl = addLedgerRow(t.ratioLbl, opts.ratioValue || "-");
        detailsPanel.appendChild(ledger);

        deck.appendChild(exportPanel);
        deck.appendChild(detailsPanel);
        body.appendChild(deck);
        shell.appendChild(body);
        modal.appendChild(shell);
        document.body.appendChild(modal);

        if (primaryBtnEl && typeof primaryBtnEl.focus === "function") {
            try { primaryBtnEl.focus({ preventScroll: true }); } catch (fErr) {}
        }

        return {
            setDimensions: function (w, h) {
                if (!w || !h) return;
                var gcd = function (a, b) { return b ? gcd(b, a % b) : a; };
                var g = gcd(w, h);
                specRes.textContent = w + " \u00d7 " + h;
                dimValEl.textContent = w + " \u00d7 " + h + " px";
                ratioValEl.textContent = (w / g) + ":" + (h / g);
            }
        };
    },

    $WayangDrawCoverVideo: function (ctx, dstW, dstH) {
        ctx.fillStyle = "#000";
        ctx.fillRect(0, 0, dstW, dstH);
        var video = document.getElementById("mindar-video");
        if (!video || video.readyState < 2 || !video.videoWidth || !video.videoHeight) {
            return false;
        }
        var vw = video.videoWidth;
        var vh = video.videoHeight;
        var srcRatio = vw / vh;
        var dstRatio = dstW / dstH;
        var sx = 0, sy = 0, sw = vw, sh = vh;
        if (srcRatio > dstRatio) {
            sw = vh * dstRatio;
            sx = (vw - sw) * 0.5;
        } else if (srcRatio < dstRatio) {
            sh = vw / dstRatio;
            sy = (vh - sh) * 0.5;
        }
        ctx.drawImage(video, sx, sy, sw, sh, 0, 0, dstW, dstH);
        return true;
    },

    WayangSavePngToBrowser__deps: ["$WayangOpenSteppedExportDialog", "$WayangDrawCoverVideo"],
    WayangSavePngToBrowser: function (ptr, size, filenamePtr, langIdx) {
        var filename = UTF8ToString(filenamePtr);
        var bytes = HEAPU8.subarray(ptr, ptr + size);
        var copy = new Uint8Array(bytes.length);
        copy.set(bytes);
        var unityBlob = new Blob([copy], { type: "image/png" });
        var unityUrl = URL.createObjectURL(unityBlob);

        var lang = langIdx | 0;
        var strings = lang === 1
            ? { title: "Save Photo", share: "Share / Save to Photos", download: "Download PNG", folder: "Choose Folder...", cancel: "Discard" }
            : (lang === 2
                ? { title: "Simpen Foto", share: "Bagikna / Simpen Galeri", download: "Undhuh PNG", folder: "Pilih Folder...", cancel: "Batal" }
                : { title: "Simpan Foto", share: "Bagikan / Simpan ke Galeri", download: "Unduh PNG", folder: "Pilih Folder...", cancel: "Batal" });

        var openModal = function (blob) {
            var blobUrl = URL.createObjectURL(blob);
            if (window._wayangSaveBlobUrl) {
                try { URL.revokeObjectURL(window._wayangSaveBlobUrl); } catch (rErr) {}
            }
            window._wayangSaveBlobUrl = blobUrl;

            var img = document.createElement("img");
            img.src = blobUrl;
            img.alt = filename;

            var sizeKb = blob.size >= 1048576
                ? (blob.size / 1048576).toFixed(1) + " MB"
                : Math.max(1, Math.round(blob.size / 1024)) + " KB";

            var canShareFiles = false;
            var shareFile = null;
            try {
                if (typeof navigator !== "undefined" && typeof navigator.share === "function" && typeof File === "function") {
                    shareFile = new File([blob], filename, { type: "image/png" });
                    canShareFiles = typeof navigator.canShare === "function"
                        ? navigator.canShare({ files: [shareFile] })
                        : true;
                }
            } catch (err) {
                canShareFiles = false;
            }

            var ctrl = WayangOpenSteppedExportDialog({
                modalId: "wayang-save-modal",
                lang: lang,
                isVideo: false,
                title: strings.title,
                filename: filename,
                specRight: "PNG",
                dimValue: "-",
                sizeValue: "PNG \u00b7 " + sizeKb,
                ratioValue: "-",
                mediaEl: img,
                blob: blob,
                blobUrl: blobUrl,
                canShare: canShareFiles,
                shareFile: shareFile,
                shareLabel: strings.share,
                shareTitle: "Wayang AR",
                downloadLabel: strings.download,
                folderLabel: strings.folder,
                cancelLabel: strings.cancel,
                pickerTypes: [{ description: "PNG Image", accept: { "image/png": [".png"] } }],
                onClose: function () {
                    try { img.removeAttribute("src"); } catch (imgErr) {}
                    try { URL.revokeObjectURL(blobUrl); } catch (rErr) {}
                    if (window._wayangSaveBlobUrl === blobUrl) window._wayangSaveBlobUrl = null;
                }
            });

            img.onload = function () {
                if (ctrl && img.naturalWidth && img.naturalHeight) {
                    ctrl.setDimensions(img.naturalWidth, img.naturalHeight);
                }
            };
            if (img.complete && img.naturalWidth && img.naturalHeight) {
                ctrl.setDimensions(img.naturalWidth, img.naturalHeight);
            }
        };

        var reqId = (window._wayangSaveGen = (window._wayangSaveGen || 0) + 1);
        var mindarVideo = document.getElementById("mindar-video");
        if (mindarVideo && mindarVideo.readyState >= 2 && mindarVideo.videoWidth > 0) {
            var unityImg = new Image();
            unityImg.onload = function () {
                if (reqId !== window._wayangSaveGen) {
                    try { URL.revokeObjectURL(unityUrl); } catch (uErr) {}
                    return;
                }
                try {
                    var w = Math.max(1, unityImg.naturalWidth);
                    var h = Math.max(1, unityImg.naturalHeight);
                    var compCanvas = document.createElement("canvas");
                    compCanvas.width = w;
                    compCanvas.height = h;
                    var ctx = compCanvas.getContext("2d");
                    WayangDrawCoverVideo(ctx, w, h);
                    ctx.drawImage(unityImg, 0, 0, w, h);
                    try { URL.revokeObjectURL(unityUrl); } catch (uErr) {}
                    compCanvas.toBlob(function (compBlob) {
                        compCanvas.width = 0;
                        compCanvas.height = 0;
                        if (reqId !== window._wayangSaveGen) return;
                        openModal(compBlob || unityBlob);
                    }, "image/png");
                } catch (compErr) {
                    try { URL.revokeObjectURL(unityUrl); } catch (uErr) {}
                    if (reqId !== window._wayangSaveGen) return;
                    openModal(unityBlob);
                }
            };
            unityImg.onerror = function () {
                try { URL.revokeObjectURL(unityUrl); } catch (uErr) {}
                if (reqId !== window._wayangSaveGen) return;
                openModal(unityBlob);
            };
            unityImg.src = unityUrl;
        } else {
            try { URL.revokeObjectURL(unityUrl); } catch (uErr) {}
            openModal(unityBlob);
        }
    },

    WayangStartVideoRecording__deps: ["$WayangOpenSteppedExportDialog", "$WayangDrawCoverVideo"],
    WayangStartVideoRecording: function (langIdx) {
        try {
            var unityCanvas = document.getElementById("unity-canvas") || document.querySelector("canvas");
            if (!unityCanvas || typeof MediaRecorder === "undefined") {
                return 0;
            }
            if (window._wayangRecFinalizing) {
                return 0;
            }
            if (window._wayangRecorder && window._wayangRecorder.state === "recording") {
                return 1;
            }

            var recLang = langIdx | 0;

            // Downscale to <=720p via an offscreen 2D canvas so high-DPR mobile screens don't drop frames or OOM MediaRecorder
            var srcW = Math.max(2, unityCanvas.width || unityCanvas.clientWidth || 720);
            var srcH = Math.max(2, unityCanvas.height || unityCanvas.clientHeight || 1280);
            var scale = Math.min(1, 720 / Math.max(srcW, srcH));
            var recW = Math.max(16, (Math.round(srcW * scale)) & ~1);
            var recH = Math.max(16, (Math.round(srcH * scale)) & ~1);

            var stream = null;
            var proxyCanvas = null;
            var proxyCtx = null;
            var rafId = 0;
            var isStopping = false;

            try {
                proxyCanvas = document.createElement("canvas");
                proxyCanvas.width = recW;
                proxyCanvas.height = recH;
                proxyCtx = proxyCanvas.getContext("2d", { alpha: false });
                if (proxyCtx && typeof proxyCanvas.captureStream === "function") {
                    WayangDrawCoverVideo(proxyCtx, recW, recH);
                    proxyCtx.drawImage(unityCanvas, 0, 0, recW, recH);
                    stream = proxyCanvas.captureStream(24);
                    var lastDrawMs = 0;
                    var pumpFrame = function (nowMs) {
                        if (isStopping) return;
                        if (nowMs - lastDrawMs >= 40) {
                            lastDrawMs = nowMs;
                            try {
                                WayangDrawCoverVideo(proxyCtx, recW, recH);
                                proxyCtx.drawImage(unityCanvas, 0, 0, recW, recH);
                            } catch (drawErr) {}
                        }
                        rafId = window.requestAnimationFrame(pumpFrame);
                    };
                    rafId = window.requestAnimationFrame(pumpFrame);
                }
            } catch (proxyErr) {
                stream = null;
            }

            if (!stream) {
                if (typeof unityCanvas.captureStream !== "function") {
                    return 0;
                }
                stream = unityCanvas.captureStream(24);
            }

            var isApple = /iPhone|iPad|iPod/i.test(navigator.userAgent || "") ||
                (/Macintosh/.test(navigator.userAgent || "") && "ontouchend" in document);

            var candidates = isApple
                ? [
                    "video/mp4;codecs=avc1.42E01E",
                    "video/mp4;codecs=avc1",
                    "video/mp4",
                    "video/webm;codecs=vp8",
                    "video/webm"
                ]
                : [
                    "video/mp4;codecs=avc1.42E01E",
                    "video/mp4",
                    "video/webm;codecs=vp8",
                    "video/webm;codecs=vp9",
                    "video/webm"
                ];

            var mimeType = "";
            for (var i = 0; i < candidates.length; i++) {
                if (MediaRecorder.isTypeSupported(candidates[i])) {
                    mimeType = candidates[i];
                    break;
                }
            }

            var recorder = null;
            try {
                var opts = mimeType
                    ? { mimeType: mimeType, videoBitsPerSecond: 2500000 }
                    : { videoBitsPerSecond: 2500000 };
                recorder = new MediaRecorder(stream, opts);
            } catch (optErr) {
                recorder = mimeType ? new MediaRecorder(stream, { mimeType: mimeType }) : new MediaRecorder(stream);
            }

            var actualMime = recorder.mimeType || mimeType || "video/webm";
            var ext = actualMime.indexOf("mp4") >= 0 ? "mp4" : "webm";
            var cleanMime = actualMime.split(";")[0] || (ext === "mp4" ? "video/mp4" : "video/webm");
            var chunks = [];

            var stopPump = function () {
                isStopping = true;
                if (rafId) {
                    window.cancelAnimationFrame(rafId);
                    rafId = 0;
                }
            };
            recorder._wyStopPump = stopPump;

            var cleanupRecorderMedia = function () {
                stopPump();
                try {
                    if (proxyCanvas) {
                        proxyCanvas.width = 0;
                        proxyCanvas.height = 0;
                    }
                    if (stream) {
                        stream.getTracks().forEach(function (t) { t.stop(); });
                    }
                } catch (tErr) {}
                proxyCanvas = null;
                proxyCtx = null;
            };

            recorder.ondataavailable = function (e) {
                if (e.data && e.data.size > 0) {
                    chunks.push(e.data);
                }
            };

            recorder.onerror = function () {
                cleanupRecorderMedia();
                chunks.length = 0;
                if (window._wayangRecorder === recorder) window._wayangRecorder = null;
                window._wayangRecFinalizing = false;
                recorder.ondataavailable = null;
                recorder.onstop = null;
                recorder.onerror = null;
            };

            recorder.onstop = function () {
                cleanupRecorderMedia();
                if (window._wayangRecorder === recorder) window._wayangRecorder = null;
                window._wayangRecFinalizing = false;

                var l = recLang;
                var strings = l === 1
                    ? {
                        title: "Video Preview",
                        share: "Share / Save to Photos",
                        download: "Download Video",
                        folder: "Choose Folder...",
                        discard: "Close",
                        hint: "On mobile: tap Share -> Save Video to store it in Photos/Gallery.",
                        empty: "Could not capture video frames on this mobile browser. Try taking a Photo instead or use Chrome/Safari."
                    }
                    : (l === 2
                        ? {
                            title: "Pratinjau Video",
                            share: "Bagikna / Simpen Galeri",
                            download: "Undhuh Video",
                            folder: "Pilih Folder...",
                            discard: "Tutup",
                            hint: "Ing HP: tutul Bagikna -> Simpen Video kanggo nyimpen menyang Galeri.",
                            empty: "Ora bisa ngrekam frame video ing browser iki. Coba njupuk Foto utawa bukak ing Chrome/Safari."
                        }
                        : {
                            title: "Pratinjau Video",
                            share: "Bagikan / Simpan ke Galeri",
                            download: "Unduh Video",
                            folder: "Pilih Folder...",
                            discard: "Tutup",
                            hint: "Di HP: ketuk Bagikan -> Simpan Video agar tersimpan di Galeri / Foto.",
                            empty: "Browser HP ini gagal menangkap frame video. Coba gunakan tombol Foto atau buka di Chrome/Safari."
                        });

                var existing = document.getElementById("wayang-video-modal");
                if (existing) {
                    if (typeof existing._wyCleanup === "function") existing._wyCleanup();
                    else existing.remove();
                }
                if (window._wayangVideoBlobUrl) {
                    try { URL.revokeObjectURL(window._wayangVideoBlobUrl); } catch (rErr) {}
                    window._wayangVideoBlobUrl = null;
                }

                if (chunks.length === 0) {
                    var prevEmptyFocus = typeof document !== "undefined" ? document.activeElement : null;
                    var modal = document.createElement("div");
                    modal.id = "wayang-video-modal";
                    modal.setAttribute("role", "dialog");
                    modal.setAttribute("aria-modal", "true");
                    modal.setAttribute("aria-label", strings.title);
                    modal.style.cssText = [
                        "position:fixed",
                        "inset:0",
                        "z-index:999999",
                        "display:flex",
                        "flex-direction:column",
                        "align-items:center",
                        "justify-content:center",
                        "background:rgba(10,7,5,0.92)",
                        "padding:max(16px,env(safe-area-inset-top)) max(16px,env(safe-area-inset-right)) max(16px,env(safe-area-inset-bottom)) max(16px,env(safe-area-inset-left))",
                        "font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif",
                        "touch-action:manipulation"
                    ].join(";");

                    var stopProp = function (ev) { ev.stopPropagation(); };
                    modal.addEventListener("touchstart", stopProp, { passive: true });
                    modal.addEventListener("mousedown", stopProp);

                    var closeEmpty = function () {
                        document.removeEventListener("keydown", onEmptyKey);
                        modal._wyCleanup = null;
                        if (modal.parentNode) modal.parentNode.removeChild(modal);
                        if (prevEmptyFocus && typeof prevEmptyFocus.focus === "function" && prevEmptyFocus.isConnected) {
                            try { prevEmptyFocus.focus({ preventScroll: true }); } catch (fErr) {}
                        }
                    };
                    var okBtn = null;
                    var onEmptyKey = function (ev) {
                        if (ev.key === "Escape") {
                            closeEmpty();
                        } else if (ev.key === "Tab" && okBtn) {
                            ev.preventDefault();
                            okBtn.focus();
                        }
                    };
                    modal._wyCleanup = closeEmpty;
                    document.addEventListener("keydown", onEmptyKey);
                    modal.addEventListener("click", function (ev) {
                        if (ev.target === modal) closeEmpty();
                    });

                    var card = document.createElement("div");
                    card.style.cssText = [
                        "background:#140f0b",
                        "border:1px solid #9e7838",
                        "border-radius:16px",
                        "padding:18px",
                        "max-width:380px",
                        "width:100%",
                        "box-sizing:border-box",
                        "display:flex",
                        "flex-direction:column",
                        "gap:12px",
                        "color:#f7efe2",
                        "text-align:center"
                    ].join(";");

                    var warnText = document.createElement("div");
                    warnText.textContent = strings.empty;
                    warnText.style.cssText = "font-size:14px;line-height:1.45;color:#e5ddd0;padding:6px 4px;";
                    card.appendChild(warnText);

                    okBtn = document.createElement("button");
                    okBtn.type = "button";
                    okBtn.textContent = strings.discard;
                    okBtn.style.cssText = "min-height:48px;padding:12px 16px;border-radius:12px;border:1px solid #e5a93b;background:#e5a93b;color:#140f0b;font-weight:700;font-size:15px;cursor:pointer;";
                    okBtn.onclick = closeEmpty;
                    card.appendChild(okBtn);
                    modal.appendChild(card);
                    document.body.appendChild(modal);
                    try { okBtn.focus({ preventScroll: true }); } catch (fErr) {}
                    return;
                }

                var blob = new Blob(chunks, { type: cleanMime });
                chunks.length = 0;
                if (recorder) {
                    recorder.ondataavailable = null;
                    recorder.onstop = null;
                    recorder.onerror = null;
                }
                var blobUrl = URL.createObjectURL(blob);
                window._wayangVideoBlobUrl = blobUrl;
                var now = new Date();
                var pad = function (n) { return n < 10 ? "0" + n : "" + n; };
                var filename = "WayangAR_" + now.getFullYear() + pad(now.getMonth() + 1) + pad(now.getDate()) + "_" + pad(now.getHours()) + pad(now.getMinutes()) + pad(now.getSeconds()) + "." + ext;

                var vid = document.createElement("video");
                vid.src = blobUrl;
                vid.controls = true;
                vid.autoplay = true;
                vid.muted = true;
                vid.loop = true;
                vid.playsInline = true;
                vid.setAttribute("playsinline", "");
                vid.setAttribute("webkit-playsinline", "");

                var sizeLabel = blob.size >= 1048576
                    ? (blob.size / 1048576).toFixed(1) + " MB"
                    : Math.max(1, Math.round(blob.size / 1024)) + " KB";

                var canShareFiles = false;
                var shareFile = null;
                try {
                    if (typeof navigator !== "undefined" && typeof navigator.share === "function" && typeof File === "function") {
                        shareFile = new File([blob], filename, { type: cleanMime });
                        canShareFiles = typeof navigator.canShare === "function"
                            ? navigator.canShare({ files: [shareFile] })
                            : true;
                    }
                } catch (shareErr) {
                    canShareFiles = false;
                }

                var ctrl = WayangOpenSteppedExportDialog({
                    modalId: "wayang-video-modal",
                    lang: l,
                    isVideo: true,
                    title: strings.title,
                    filename: filename,
                    specRight: ext.toUpperCase(),
                    dimValue: "-",
                    sizeValue: ext.toUpperCase() + " \u00b7 " + sizeLabel,
                    ratioValue: "-",
                    mediaEl: vid,
                    blob: blob,
                    blobUrl: blobUrl,
                    canShare: canShareFiles,
                    shareFile: shareFile,
                    shareLabel: strings.share,
                    shareTitle: "Wayang AR Video",
                    downloadLabel: strings.download,
                    folderLabel: strings.folder,
                    cancelLabel: strings.discard,
                    pickerTypes: [{ description: "Video", accept: { "video/webm": [".webm"], "video/mp4": [".mp4"] } }],
                    onClose: function () {
                        try {
                            vid.pause();
                            vid.removeAttribute("src");
                            vid.load();
                        } catch (vErr) {}
                        try { URL.revokeObjectURL(blobUrl); } catch (rErr) {}
                        if (window._wayangVideoBlobUrl === blobUrl) window._wayangVideoBlobUrl = null;
                    }
                });

                vid.onloadedmetadata = function () {
                    if (ctrl && vid.videoWidth && vid.videoHeight) {
                        ctrl.setDimensions(vid.videoWidth, vid.videoHeight);
                    }
                };
            };

            window._wayangRecorder = recorder;
            if (ext === "mp4" || isApple) {
                recorder.start();
            } else {
                recorder.start(250);
            }
            return 1;
        } catch (err) {
            if (typeof stopPump === "function") {
                try { stopPump(); } catch (pErr) {}
            }
            if (typeof stream !== "undefined" && stream && typeof stream.getTracks === "function") {
                try { stream.getTracks().forEach(function (t) { t.stop(); }); } catch (tErr) {}
            }
            window._wayangRecorder = null;
            window._wayangRecFinalizing = false;
            return 0;
        }
    },

    WayangStopVideoRecording: function () {
        try {
            var rec = window._wayangRecorder;
            if (rec && typeof rec._wyStopPump === "function") {
                rec._wyStopPump();
            }
            if (rec && rec.state === "recording") {
                window._wayangRecFinalizing = true;
                rec.stop();
                window._wayangRecorder = null;
                return 1;
            }
        } catch (err) {}
        window._wayangRecorder = null;
        return 0;
    }
});
