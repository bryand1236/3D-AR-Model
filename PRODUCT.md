# Product

<!-- impeccable:product-schema 1 -->

## Platform

adaptive

## Users

Cultural and educational visitors scanning physical Wayang Kulit trading cards to learn character stories, explore 3D puppets and card artwork, and capture or share photos and videos on mobile web or Android.

## Product Purpose

Deliver an accessible, interactive Augmented Reality and 3D showcase for traditional Indonesian Wayang Kulit characters (`Arjuna`, `Bima`, `Gatotkaca`, `Puntadewa`, `Rahwana`, `Semar`, `Wawa`) through both a mobile WebGL experience (`ZapparARScene`) and a native Android AR app (`MainARScene`).

## Positioning

Combines physical collectible Wayang cards with instant browser AR (`Zappar`) and native Android AR (`Vuforia`), trilingual storytelling (Indonesian, English, and Aksara Jawa script), pair character interactions (traditional duel cutscene and dance), and an interactive 3D card gallery usable even without a physical card on hand.

## Operating Context

- Real-time camera AR views in portrait and mobile browser viewports (`Assets/Scenes/ZapparARScene.unity` for WebGL and `Assets/Scenes/MainARScene.unity` for Android).
- Dual-card interactions triggered when two Wayang cards are scanned simultaneously, offering user-selected Fight (with intro cutscene, combat exchanges, winner/loser outcome) and Dance Together modes.
- In-app 3D Card Gallery (`Assets/WayangCardGallery.cs`) for inspecting cards and GLB models offline/off-card.
- Photo and video capture shared or downloaded straight to mobile galleries (`Assets/ARGuidanceHUD.cs`, `Assets/Plugins/WebGL/WayangScreenshotPlugin.jslib`).

## Capabilities and Constraints

- Preserve full trilingual localization across Indonesian, English, and Aksara Jawa (`Assets/LanguageSwitcher.cs`), including proper `TMP_FontAsset` switching so Javanese script glyphs render cleanly.
- Keep photo capture and video recording reliable on mobile WebGL browsers (Web Share API, saveable image/video previews, `preserveDrawingBuffer: true`).
- Do not modify `Arjuna`'s tracked `localPositionOffset` (`(0, -0.1, 0)` in `ZapparARScene`, `(0, -0.01, 0)` in `MainARScene`).
- Support both legacy IMGUI fallbacks and Unity UGUI HUD canvases (`Assets/ARGuidanceHUD_UGUI.cs`).

## Brand Commitments

- User-confirmed identity constraint: preserve the dark teakwood and antique gold Wayang visual look across web overlays and in-app UI (`Assets/ARGuidanceHUD_UGUI.cs`, `Assets/Plugins/WebGL/WayangScreenshotPlugin.jslib`, `Assets/WayangCardGallery.cs`).
- WebGL entry page template: `Assets/WebGLTemplates/Zappar/index.html`.

## Product Principles

- Keep the live camera and 3D Wayang puppets unobstructed; let controls stay compact and legible around screen edges.
- Honor all three scripts (Latin ID/EN and Aksara Jawa) equally across HUD banners, gallery lore, and capture dialogs.
- Make saving, sharing, and previewing work smoothly on real phone browsers without extra steps.
