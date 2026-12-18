mergeInto(LibraryManager.library, {
    glClear: function (mask) {
        if (mask === 0x00004000 && typeof GLctx !== "undefined" && GLctx) {
            var v = GLctx.getParameter(GLctx.COLOR_WRITEMASK);
            if (!v[0] && !v[1] && !v[2] && v[3]) return;
        }
        if (typeof GLctx !== "undefined" && GLctx) {
            GLctx.clear(mask);
        }
    }
});
