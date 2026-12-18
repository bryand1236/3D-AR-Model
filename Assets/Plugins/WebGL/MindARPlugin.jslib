mergeInto(LibraryManager.library, {
    MindARStart: function (gameObjectNamePtr, targetsUrlPtr) {
        var goName = UTF8ToString(gameObjectNamePtr);
        var targetsUrl = UTF8ToString(targetsUrlPtr);
        if (window.WayangMindAR && typeof window.WayangMindAR.start === "function") {
            window.WayangMindAR.start(goName, targetsUrl);
        } else {
            console.warn("[MindARPlugin] window.WayangMindAR.start not found (use MindAR WebGLTemplate).");
        }
    },

    MindARStop: function () {
        if (window.WayangMindAR && typeof window.WayangMindAR.stop === "function") {
            window.WayangMindAR.stop();
        }
    },

    MindARSwitchCamera: function () {
        if (window.WayangMindAR && typeof window.WayangMindAR.switchCamera === "function") {
            window.WayangMindAR.switchCamera();
        }
    },

    MindARSetPaused: function (paused) {
        if (window.WayangMindAR && typeof window.WayangMindAR.setPaused === "function") {
            window.WayangMindAR.setPaused(!!paused);
        }
    }
});
