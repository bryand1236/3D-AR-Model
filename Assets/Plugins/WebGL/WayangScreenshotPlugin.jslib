mergeInto(LibraryManager.library, {
    WayangSavePngToBrowser: function (ptr, size, filenamePtr) {
        var filename = UTF8ToString(filenamePtr);
        var bytes = new Uint8Array(HEAPU8.buffer, ptr, size);
        var copy = new Uint8Array(bytes.length);
        copy.set(bytes);
        var blob = new Blob([copy], { type: "image/png" });
        var blobUrl = URL.createObjectURL(blob);

        try {
            var autoLink = document.createElement("a");
            autoLink.style.display = "none";
            autoLink.href = blobUrl;
            autoLink.download = filename;
            document.body.appendChild(autoLink);
            autoLink.click();
            document.body.removeChild(autoLink);
        } catch (e) {}

        var existing = document.getElementById("wayang-save-bar");
        if (existing) {
            existing.remove();
        }

        var bar = document.createElement("div");
        bar.id = "wayang-save-bar";
        bar.style.cssText = [
            "position:fixed",
            "left:50%",
            "bottom:20px",
            "transform:translateX(-50%)",
            "z-index:999999",
            "display:flex",
            "align-items:center",
            "gap:10px",
            "padding:10px 14px",
            "border-radius:14px",
            "background:rgba(24,14,9,0.95)",
            "border:1px solid rgba(217,173,89,0.8)",
            "box-shadow:0 6px 24px rgba(0,0,0,0.5)",
            "font-family:sans-serif",
            "color:#f5ead6",
            "max-width:92vw",
            "flex-wrap:wrap",
            "justify-content:center"
        ].join(";");

        var downloadLink = document.createElement("a");
        downloadLink.href = blobUrl;
        downloadLink.download = filename;
        downloadLink.textContent = "Download PNG";
        downloadLink.style.cssText = [
            "padding:8px 14px",
            "border-radius:10px",
            "background:#b8571f",
            "color:#fff",
            "text-decoration:none",
            "font-weight:bold",
            "font-size:14px",
            "cursor:pointer"
        ].join(";");
        bar.appendChild(downloadLink);

        if (typeof window.showSaveFilePicker === "function") {
            var folderBtn = document.createElement("button");
            folderBtn.type = "button";
            folderBtn.textContent = "Choose Folder...";
            folderBtn.style.cssText = [
                "padding:8px 14px",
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
                        return writable.write(blob).then(function () {
                            return writable.close();
                        });
                    });
                }).then(function () {
                    if (bar.parentNode) bar.parentNode.removeChild(bar);
                    URL.revokeObjectURL(blobUrl);
                }).catch(function () {});
            };
            bar.appendChild(folderBtn);
        }

        var closeBtn = document.createElement("button");
        closeBtn.type = "button";
        closeBtn.textContent = "✕";
        closeBtn.style.cssText = [
            "padding:6px 10px",
            "border-radius:8px",
            "border:none",
            "background:transparent",
            "color:#d9c7a8",
            "font-size:15px",
            "cursor:pointer"
        ].join(";");
        closeBtn.onclick = function () {
            if (bar.parentNode) bar.parentNode.removeChild(bar);
            URL.revokeObjectURL(blobUrl);
        };
        bar.appendChild(closeBtn);

        document.body.appendChild(bar);
        setTimeout(function () {
            if (document.getElementById("wayang-save-bar") === bar) {
                bar.remove();
                URL.revokeObjectURL(blobUrl);
            }
        }, 15000);
    },

    WayangStartVideoRecording: function () {
        try {
            var canvas = document.getElementById("unity-canvas") || document.querySelector("canvas");
            if (!canvas || typeof canvas.captureStream !== "function" || typeof MediaRecorder === "undefined") {
                return 0;
            }
            if (window._wayangRecorder && window._wayangRecorder.state === "recording") {
                return 1;
            }

            var stream = canvas.captureStream(30);
            var mimeType = "";
            var candidates = [
                "video/webm;codecs=vp9",
                "video/webm;codecs=vp8",
                "video/webm",
                "video/mp4"
            ];
            for (var i = 0; i < candidates.length; i++) {
                if (MediaRecorder.isTypeSupported(candidates[i])) {
                    mimeType = candidates[i];
                    break;
                }
            }

            var options = mimeType ? { mimeType: mimeType } : {};
            var recorder = new MediaRecorder(stream, options);
            var chunks = [];
            window._wayangVideoExt = mimeType.indexOf("mp4") >= 0 ? "mp4" : "webm";
            window._wayangVideoMime = mimeType || "video/webm";

            recorder.ondataavailable = function (e) {
                if (e.data && e.data.size > 0) {
                    chunks.push(e.data);
                }
            };

            recorder.onstop = function () {
                stream.getTracks().forEach(function (t) { t.stop(); });
                if (chunks.length === 0) return;

                var blob = new Blob(chunks, { type: window._wayangVideoMime });
                var blobUrl = URL.createObjectURL(blob);
                var now = new Date();
                var pad = function (n) { return n < 10 ? "0" + n : "" + n; };
                var filename = "WayangAR_" + now.getFullYear() + pad(now.getMonth() + 1) + pad(now.getDate()) + "_" + pad(now.getHours()) + pad(now.getMinutes()) + pad(now.getSeconds()) + "." + window._wayangVideoExt;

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
                    "background:rgba(0,0,0,0.75)",
                    "padding:16px",
                    "font-family:sans-serif"
                ].join(";");

                var card = document.createElement("div");
                card.style.cssText = [
                    "background:rgba(24,14,9,0.98)",
                    "border:1px solid rgba(217,173,89,0.8)",
                    "border-radius:16px",
                    "padding:14px",
                    "max-width:360px",
                    "width:90vw",
                    "display:flex",
                    "flex-direction:column",
                    "gap:10px",
                    "color:#f5ead6",
                    "text-align:center"
                ].join(";");

                var vid = document.createElement("video");
                vid.src = blobUrl;
                vid.controls = true;
                vid.autoplay = true;
                vid.loop = true;
                vid.playsInline = true;
                vid.style.cssText = "width:100%;max-height:52vh;border-radius:10px;background:#000;";
                card.appendChild(vid);

                var row = document.createElement("div");
                row.style.cssText = "display:flex;gap:8px;justify-content:center;flex-wrap:wrap;";

                var dl = document.createElement("a");
                dl.href = blobUrl;
                dl.download = filename;
                dl.textContent = "Save Video";
                dl.style.cssText = "flex:1;min-width:110px;padding:10px 12px;border-radius:10px;background:#b8571f;color:#fff;text-decoration:none;font-weight:bold;font-size:14px;";
                row.appendChild(dl);

                if (typeof window.showSaveFilePicker === "function") {
                    var folderBtn = document.createElement("button");
                    folderBtn.type = "button";
                    folderBtn.textContent = "Choose Folder...";
                    folderBtn.style.cssText = "flex:1;min-width:110px;padding:10px 12px;border-radius:10px;border:1px solid rgba(217,173,89,0.7);background:#2d1a10;color:#f5ead6;font-weight:bold;font-size:14px;cursor:pointer;";
                    folderBtn.onclick = function () {
                        window.showSaveFilePicker({
                            suggestedName: filename,
                            types: [{ description: "Video", accept: { "video/webm": [".webm"], "video/mp4": [".mp4"] } }]
                        }).then(function (fh) {
                            return fh.createWritable().then(function (w) {
                                return w.write(blob).then(function () { return w.close(); });
                            });
                        }).then(function () {
                            modal.remove();
                            URL.revokeObjectURL(blobUrl);
                        }).catch(function () {});
                    };
                    row.appendChild(folderBtn);
                }

                var discardBtn = document.createElement("button");
                discardBtn.type = "button";
                discardBtn.textContent = "Discard";
                discardBtn.style.cssText = "padding:10px 14px;border-radius:10px;border:1px solid rgba(255,255,255,0.2);background:#1b110c;color:#d9c7a8;font-weight:bold;font-size:14px;cursor:pointer;";
                discardBtn.onclick = function () {
                    modal.remove();
                    URL.revokeObjectURL(blobUrl);
                };
                row.appendChild(discardBtn);

                card.appendChild(row);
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
