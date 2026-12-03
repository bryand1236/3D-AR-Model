mergeInto(LibraryManager.library, {
    WayangSavePngToBrowser: function (ptr, size, filenamePtr, langIdx) {
        var filename = UTF8ToString(filenamePtr);
        var bytes = HEAPU8.subarray(ptr, ptr + size);
        var copy = new Uint8Array(bytes.length);
        copy.set(bytes);
        var blob = new Blob([copy], { type: "image/png" });
        var blobUrl = URL.createObjectURL(blob);
        var isMobile = /iPhone|iPad|iPod|Android/i.test(navigator.userAgent || "") ||
            (/Macintosh/.test(navigator.userAgent || "") && "ontouchend" in document);

        if (!isMobile) {
            try {
                var autoLink = document.createElement("a");
                autoLink.style.display = "none";
                autoLink.href = blobUrl;
                autoLink.download = filename;
                document.body.appendChild(autoLink);
                autoLink.click();
                document.body.removeChild(autoLink);
            } catch (e) {}
        }

        var lang = langIdx | 0;
        var strings = lang === 1
            ? {
                title: "Save Photo",
                share: "Share / Save to Photos",
                download: "Download PNG",
                folder: "Choose Folder...",
                close: "Close",
                hint: "On mobile: tap Share -> Save Image, or press and hold the photo above."
            }
            : (lang === 2
                ? {
                    title: "Simpen Foto",
                    share: "Bagikna / Simpen Galeri",
                    download: "Undhuh PNG",
                    folder: "Pilih Folder...",
                    close: "Tutup",
                    hint: "Ing HP: tutul Bagikna -> Simpen Gambar, utawa penet terus foto ing dhuwur."
                }
                : {
                    title: "Simpan Foto",
                    share: "Bagikan / Simpan ke Galeri",
                    download: "Unduh PNG",
                    folder: "Pilih Folder...",
                    close: "Tutup",
                    hint: "Di HP: ketuk Bagikan -> Simpan Gambar, atau tekan & tahan foto di atas."
                });

        var existingBar = document.getElementById("wayang-save-bar");
        if (existingBar) existingBar.remove();
        var existingModal = document.getElementById("wayang-save-modal");
        if (existingModal) existingModal.remove();

        var modal = document.createElement("div");
        modal.id = "wayang-save-modal";
        modal.style.cssText = [
            "position:fixed",
            "inset:0",
            "z-index:999999",
            "display:flex",
            "align-items:center",
            "justify-content:center",
            "background:rgba(8,5,4,0.82)",
            "padding:16px",
            "font-family:sans-serif",
            "touch-action:manipulation"
        ].join(";");

        var stopProp = function (ev) { ev.stopPropagation(); };
        modal.addEventListener("touchstart", stopProp, { passive: true });
        modal.addEventListener("mousedown", stopProp);

        var card = document.createElement("div");
        card.style.cssText = [
            "background:rgba(24,14,9,0.98)",
            "border:1px solid rgba(217,173,89,0.82)",
            "border-radius:16px",
            "padding:14px",
            "max-width:380px",
            "width:92vw",
            "display:flex",
            "flex-direction:column",
            "gap:10px",
            "color:#f5ead6",
            "text-align:center",
            "box-shadow:0 10px 32px rgba(0,0,0,0.65)"
        ].join(";");

        var heading = document.createElement("div");
        heading.textContent = strings.title;
        heading.style.cssText = "font-weight:bold;font-size:17px;color:#ffd05b;";
        card.appendChild(heading);

        var img = document.createElement("img");
        img.src = blobUrl;
        img.alt = filename;
        img.style.cssText = [
            "width:100%",
            "max-height:52vh",
            "object-fit:contain",
            "border-radius:10px",
            "background:#000",
            "-webkit-touch-callout:default"
        ].join(";");
        card.appendChild(img);

        var row = document.createElement("div");
        row.style.cssText = "display:flex;gap:8px;justify-content:center;flex-wrap:wrap;";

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

        if (canShareFiles && shareFile) {
            var shareBtn = document.createElement("button");
            shareBtn.type = "button";
            shareBtn.textContent = strings.share;
            shareBtn.style.cssText = [
                "flex:1 1 100%",
                "padding:11px 14px",
                "border-radius:10px",
                "border:none",
                "background:#c96420",
                "color:#fff",
                "font-weight:bold",
                "font-size:15px",
                "cursor:pointer"
            ].join(";");
            shareBtn.onclick = function () {
                navigator.share({ files: [shareFile], title: "Wayang AR" }).catch(function () {});
            };
            row.appendChild(shareBtn);
        }

        var dlLink = document.createElement("a");
        dlLink.href = blobUrl;
        dlLink.download = filename;
        dlLink.textContent = strings.download;
        dlLink.style.cssText = [
            "flex:1",
            "min-width:120px",
            "padding:10px 12px",
            "border-radius:10px",
            "background:" + (canShareFiles ? "#3b2316" : "#c96420"),
            "border:1px solid rgba(217,173,89,0.65)",
            "color:#fff",
            "text-decoration:none",
            "font-weight:bold",
            "font-size:14px",
            "cursor:pointer"
        ].join(";");
        row.appendChild(dlLink);

        if (typeof window.showSaveFilePicker === "function") {
            var folderBtn = document.createElement("button");
            folderBtn.type = "button";
            folderBtn.textContent = strings.folder;
            folderBtn.style.cssText = [
                "flex:1",
                "min-width:120px",
                "padding:10px 12px",
                "border-radius:10px",
                "border:1px solid rgba(217,173,89,0.7)",
                "background:#2d1a10",
                "color:#f5ead6",
                "font-weight:bold",
                "font-size:14px",
                "cursor:pointer"
            ].join(";");
            folderBtn.onclick = function () {
                window.showSaveFilePicker({
                    suggestedName: filename,
                    types: [{ description: "PNG Image", accept: { "image/png": [".png"] } }]
                }).then(function (fileHandle) {
                    return fileHandle.createWritable().then(function (writable) {
                        return writable.write(blob).then(function () { return writable.close(); });
                    });
                }).then(function () {
                    if (modal.parentNode) modal.parentNode.removeChild(modal);
                    URL.revokeObjectURL(blobUrl);
                }).catch(function () {});
            };
            row.appendChild(folderBtn);
        }

        var closeBtn = document.createElement("button");
        closeBtn.type = "button";
        closeBtn.textContent = strings.close;
        closeBtn.style.cssText = [
            "padding:10px 14px",
            "border-radius:10px",
            "border:1px solid rgba(255,255,255,0.22)",
            "background:#1b110c",
            "color:#d9c7a8",
            "font-weight:bold",
            "font-size:14px",
            "cursor:pointer"
        ].join(";");
        closeBtn.onclick = function () {
            if (modal.parentNode) modal.parentNode.removeChild(modal);
            URL.revokeObjectURL(blobUrl);
        };
        row.appendChild(closeBtn);

        card.appendChild(row);

        var hintEl = document.createElement("div");
        hintEl.textContent = strings.hint;
        hintEl.style.cssText = "font-size:12px;line-height:1.35;color:#d9c7a8;opacity:0.9;";
        card.appendChild(hintEl);

        modal.appendChild(card);
        document.body.appendChild(modal);
    },

    WayangStartVideoRecording: function (langIdx) {
        try {
            var unityCanvas = document.getElementById("unity-canvas") || document.querySelector("canvas");
            if (!unityCanvas || typeof MediaRecorder === "undefined") {
                return 0;
            }
            if (window._wayangRecorder && window._wayangRecorder.state === "recording") {
                return 1;
            }

            var lang = langIdx | 0;
            window._wayangRecLang = lang;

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
                    proxyCtx.drawImage(unityCanvas, 0, 0, recW, recH);
                    stream = proxyCanvas.captureStream(24);
                    var lastDrawMs = 0;
                    var pumpFrame = function (nowMs) {
                        if (isStopping) return;
                        if (nowMs - lastDrawMs >= 40) {
                            lastDrawMs = nowMs;
                            try {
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

            window._wayangStopPump = function () {
                isStopping = true;
                if (rafId) {
                    window.cancelAnimationFrame(rafId);
                    rafId = 0;
                }
            };

            recorder.ondataavailable = function (e) {
                if (e.data && e.data.size > 0) {
                    chunks.push(e.data);
                }
            };

            recorder.onstop = function () {
                isStopping = true;
                if (rafId) {
                    window.cancelAnimationFrame(rafId);
                    rafId = 0;
                }
                window._wayangStopPump = null;
                try {
                    stream.getTracks().forEach(function (t) { t.stop(); });
                } catch (tErr) {}
                proxyCanvas = null;
                proxyCtx = null;

                var l = window._wayangRecLang | 0;
                var strings = l === 1
                    ? {
                        title: "Video Preview",
                        share: "Share / Save to Photos",
                        download: "Save Video",
                        folder: "Choose Folder...",
                        discard: "Close",
                        hint: "On mobile: tap Share -> Save Video to store it in Photos/Gallery.",
                        empty: "Could not capture video frames on this mobile browser. Try taking a Photo instead or use Chrome/Safari."
                    }
                    : (l === 2
                        ? {
                            title: "Pratinjau Video",
                            share: "Bagikna / Simpen Galeri",
                            download: "Simpen Video",
                            folder: "Pilih Folder...",
                            discard: "Tutup",
                            hint: "Ing HP: tutul Bagikna -> Simpen Video kanggo nyimpen menyang Galeri.",
                            empty: "Ora bisa ngrekam frame video ing browser iki. Coba njupuk Foto utawa bukak ing Chrome/Safari."
                        }
                        : {
                            title: "Pratinjau Video",
                            share: "Bagikan / Simpan ke Galeri",
                            download: "Simpan Video",
                            folder: "Pilih Folder...",
                            discard: "Tutup",
                            hint: "Di HP: ketuk Bagikan -> Simpan Video agar tersimpan di Galeri / Foto.",
                            empty: "Browser HP ini gagal menangkap frame video. Coba gunakan tombol Foto atau buka di Chrome/Safari."
                        });

                var existing = document.getElementById("wayang-video-modal");
                if (existing) existing.remove();

                var modal = document.createElement("div");
                modal.id = "wayang-video-modal";
                modal.style.cssText = [
                    "position:fixed",
                    "inset:0",
                    "z-index:999999",
                    "display:flex",
                    "flex-direction:column",
                    "align-items:center",
                    "justify-content:center",
                    "background:rgba(8,5,4,0.82)",
                    "padding:16px",
                    "font-family:sans-serif",
                    "touch-action:manipulation"
                ].join(";");

                var stopProp = function (ev) { ev.stopPropagation(); };
                modal.addEventListener("touchstart", stopProp, { passive: true });
                modal.addEventListener("mousedown", stopProp);

                var card = document.createElement("div");
                card.style.cssText = [
                    "background:rgba(24,14,9,0.98)",
                    "border:1px solid rgba(217,173,89,0.82)",
                    "border-radius:16px",
                    "padding:14px",
                    "max-width:380px",
                    "width:92vw",
                    "display:flex",
                    "flex-direction:column",
                    "gap:10px",
                    "color:#f5ead6",
                    "text-align:center",
                    "box-shadow:0 10px 32px rgba(0,0,0,0.65)"
                ].join(";");

                if (chunks.length === 0) {
                    var warnText = document.createElement("div");
                    warnText.textContent = strings.empty;
                    warnText.style.cssText = "font-size:14px;line-height:1.45;color:#ffd05b;padding:8px 4px;";
                    card.appendChild(warnText);

                    var okBtn = document.createElement("button");
                    okBtn.type = "button";
                    okBtn.textContent = strings.discard;
                    okBtn.style.cssText = "padding:10px 14px;border-radius:10px;border:1px solid rgba(217,173,89,0.7);background:#b8571f;color:#fff;font-weight:bold;font-size:14px;cursor:pointer;";
                    okBtn.onclick = function () { modal.remove(); };
                    card.appendChild(okBtn);
                    modal.appendChild(card);
                    document.body.appendChild(modal);
                    return;
                }

                var blob = new Blob(chunks, { type: cleanMime });
                var blobUrl = URL.createObjectURL(blob);
                var now = new Date();
                var pad = function (n) { return n < 10 ? "0" + n : "" + n; };
                var filename = "WayangAR_" + now.getFullYear() + pad(now.getMonth() + 1) + pad(now.getDate()) + "_" + pad(now.getHours()) + pad(now.getMinutes()) + pad(now.getSeconds()) + "." + ext;

                var titleEl = document.createElement("div");
                titleEl.textContent = strings.title;
                titleEl.style.cssText = "font-weight:bold;font-size:17px;color:#ffd05b;";
                card.appendChild(titleEl);

                var vid = document.createElement("video");
                vid.src = blobUrl;
                vid.controls = true;
                vid.autoplay = true;
                vid.muted = true;
                vid.loop = true;
                vid.playsInline = true;
                vid.setAttribute("playsinline", "");
                vid.setAttribute("webkit-playsinline", "");
                vid.style.cssText = "width:100%;max-height:50vh;border-radius:10px;background:#000;";
                card.appendChild(vid);

                var row = document.createElement("div");
                row.style.cssText = "display:flex;gap:8px;justify-content:center;flex-wrap:wrap;";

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

                if (canShareFiles && shareFile) {
                    var shareBtn = document.createElement("button");
                    shareBtn.type = "button";
                    shareBtn.textContent = strings.share;
                    shareBtn.style.cssText = [
                        "flex:1 1 100%",
                        "padding:11px 14px",
                        "border-radius:10px",
                        "border:none",
                        "background:#c96420",
                        "color:#fff",
                        "font-weight:bold",
                        "font-size:15px",
                        "cursor:pointer"
                    ].join(";");
                    shareBtn.onclick = function () {
                        navigator.share({ files: [shareFile], title: "Wayang AR Video" }).catch(function () {});
                    };
                    row.appendChild(shareBtn);
                }

                var dl = document.createElement("a");
                dl.href = blobUrl;
                dl.download = filename;
                dl.textContent = strings.download;
                dl.style.cssText = [
                    "flex:1",
                    "min-width:110px",
                    "padding:10px 12px",
                    "border-radius:10px",
                    "background:" + (canShareFiles ? "#3b2316" : "#c96420"),
                    "border:1px solid rgba(217,173,89,0.65)",
                    "color:#fff",
                    "text-decoration:none",
                    "font-weight:bold",
                    "font-size:14px"
                ].join(";");
                row.appendChild(dl);

                var cleanupModal = function () {
                    try {
                        vid.pause();
                        vid.removeAttribute("src");
                        vid.load();
                    } catch (vErr) {}
                    if (modal.parentNode) modal.parentNode.removeChild(modal);
                    URL.revokeObjectURL(blobUrl);
                };

                if (typeof window.showSaveFilePicker === "function") {
                    var folderBtn = document.createElement("button");
                    folderBtn.type = "button";
                    folderBtn.textContent = strings.folder;
                    folderBtn.style.cssText = "flex:1;min-width:110px;padding:10px 12px;border-radius:10px;border:1px solid rgba(217,173,89,0.7);background:#2d1a10;color:#f5ead6;font-weight:bold;font-size:14px;cursor:pointer;";
                    folderBtn.onclick = function () {
                        window.showSaveFilePicker({
                            suggestedName: filename,
                            types: [{ description: "Video", accept: { "video/webm": [".webm"], "video/mp4": [".mp4"] } }]
                        }).then(function (fh) {
                            return fh.createWritable().then(function (w) {
                                return w.write(blob).then(function () { return w.close(); });
                            });
                        }).then(cleanupModal).catch(function () {});
                    };
                    row.appendChild(folderBtn);
                }

                var discardBtn = document.createElement("button");
                discardBtn.type = "button";
                discardBtn.textContent = strings.discard;
                discardBtn.style.cssText = "padding:10px 14px;border-radius:10px;border:1px solid rgba(255,255,255,0.22);background:#1b110c;color:#d9c7a8;font-weight:bold;font-size:14px;cursor:pointer;";
                discardBtn.onclick = cleanupModal;
                row.appendChild(discardBtn);

                card.appendChild(row);

                var hintEl = document.createElement("div");
                hintEl.textContent = strings.hint;
                hintEl.style.cssText = "font-size:12px;line-height:1.35;color:#d9c7a8;opacity:0.9;";
                card.appendChild(hintEl);

                modal.appendChild(card);
                document.body.appendChild(modal);
            };

            window._wayangRecorder = recorder;
            recorder.start(250);
            return 1;
        } catch (err) {
            return 0;
        }
    },

    WayangStopVideoRecording: function () {
        try {
            if (typeof window._wayangStopPump === "function") {
                window._wayangStopPump();
            }
            if (window._wayangRecorder && window._wayangRecorder.state === "recording") {
                window._wayangRecorder.stop();
                window._wayangRecorder = null;
                return 1;
            }
        } catch (err) {}
        window._wayangRecorder = null;
        return 0;
    }
});
