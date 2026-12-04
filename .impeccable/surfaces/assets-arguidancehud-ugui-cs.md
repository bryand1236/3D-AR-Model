---
version: 1
slug: "assets-arguidancehud-ugui-cs"
primary_target: "Assets/ARGuidanceHUD_UGUI.cs"
related_targets: ["Assets/Plugins/WebGL/WayangScreenshotPlugin.jslib"]
---

# Wayang Save Photo & Video Export Dialog

## Mode & Audience
- Mode: Operate (single-purpose export inspection and file save workflow for captured AR photos and videos)
- Surface: `Assets/ARGuidanceHUD_UGUI.cs` (in-app Unity UGUI capture preview) paired with `Assets/Plugins/WebGL/WayangScreenshotPlugin.jslib` (WebGL browser PNG & video download/share dialog)
- Audience: Mobile WebGL and native AR visitors saving, sharing, verifying, or discarding a captured Wayang AR scene photograph or video

## Direction contract

THESIS: Frames the captured AR stage photo or video inside a quiet darkroom preview band above a brass-capped, two-tab Stepped Kelir Print & Export Deck so the image stays unobstructed while export actions and real file metadata live cleanly in separate tabs.

OWN-WORLD: Preserves Wayang AR's Kelir Dalang Stage tokens (`#120d09` darkroom outer canvas, `#140f0b` deck teak, `#2b1f16` blencong ambient vignette, `#0c0806` archival photo frame with `#9e7838` muted brass border, `#f7efe2` / `#c7b8a3` parchment ivory inks, and `#e5a93b` gilded brass capped to the top deck rule, active tab underline, and primary Save CTA). One Brass Voice rule enforced; zero kickers above headings, zero em-dashes, trilingual ID / EN / Aksara Jawa parity.

STORY: Visitor snaps a photo or stops recording, inspects the full capture unobstructed in the darkroom stage band with an interactive Ekspor / Detail Berkas stepped deck below, checks dimensions/filename/size if desired, saves via native Share sheet or direct PNG download/save, or discards back to the live AR camera.

FIRST VIEWPORT: Top darkroom header bar (`Simpan Foto` / `Save Photo` + compact corner `×` close trigger) above the flex-height blencong-vignetted stage preview band (`#0c0806` framed photo), resting over the `2px` brass-capped `#140f0b` stepped export deck featuring two underline tabs (`Ekspor Foto` | `Detail Berkas`), tabular filename + pixel resolution spec line, primary brass CTA, and secondary/cancel row (adapting side-by-side cleanly in landscape).

FORM: Selected Option 4 (`challenger-tabbed-export`, Stepped Kelir Print & Export Deck) via interactive decision picker (`QUESTION KEY: c726115e`, `buildPath: code`), `seed:f44057ee064eef67`.

FINISH: Verify Unity Editor + WebGL (`37` assemblies) clean compile, live Play Mode mobile portrait + desktop landscape captures for both Save Dialog tabs (`Ekspor` and `Detail Berkas`) and Gallery mobile scaling, and complete final finish review against `.impeccable/mocks/decision-save/challenger-tabbed-export.html`.
