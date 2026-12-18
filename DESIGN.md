---
name: Wayang AR
description: Kelir Dalang Stage visual system for Indonesian Wayang Kulit AR and the 3D Card Gallery
colors:
  brass-accent: "#e5a93b"
  brass-hairline: "#9e7838"
  outer-teak: "#120d09"
  drawer-teak: "#140f0b"
  blencong-glow: "#2b1f16"
  control-surface: "#18120c"
  track-trough: "#0c0806"
  parchment-ivory: "#f7efe2"
  body-parchment: "#e5ddd0"
  muted-parchment: "#c7b8a3"
  quiet-rule: "#32271b"
  close-hover: "#7a241e"
  crimson-ember: "#b5382a"
typography:
  display:
    fontFamily: "TMP Default / LanguageSwitcher Localized Font"
    fontSize: "2.875rem"
    fontWeight: 700
    lineHeight: 1.15
    letterSpacing: "0em"
  body:
    fontFamily: "TMP Default / Aksara Jawa Font"
    fontSize: "1.6875rem"
    fontWeight: 400
    lineHeight: 1.45
    letterSpacing: "0em"
  label:
    fontFamily: "TMP Default Bold"
    fontSize: "1.3125rem"
    fontWeight: 700
    lineHeight: 1.2
    letterSpacing: "0em"
rounded:
  stage-control: "16px"
  pill: "999px"
  drawer: "0px"
  underline-bar: "0px"
spacing:
  xs: "6px"
  sm: "12px"
  md: "24px"
  lg: "32px"
components:
  button-stage:
    backgroundColor: "{colors.control-surface}"
    textColor: "{colors.parchment-ivory}"
    rounded: "{rounded.stage-control}"
    padding: "12px 16px"
    height: "64px"
  button-stage-active:
    backgroundColor: "{colors.brass-accent}"
    textColor: "{colors.drawer-teak}"
    rounded: "{rounded.stage-control}"
    padding: "12px 16px"
    height: "64px"
  button-primary:
    backgroundColor: "{colors.brass-accent}"
    textColor: "{colors.drawer-teak}"
    rounded: "{rounded.stage-control}"
    padding: "12px 16px"
    height: "48px"
  tab-underline:
    backgroundColor: "{colors.drawer-teak}"
    textColor: "{colors.parchment-ivory}"
    rounded: "{rounded.underline-bar}"
    height: "64px"
---

# Design System: Wayang AR

## Overview

**Creative North Star: "The Kelir Dalang Stage"**

Wayang AR pairs physical Wayang Kulit trading cards with interactive 3D puppets. Rather than trapping 3D artifacts inside nested modal boxes and generic gradient washes, the system stages each figure against solid dark-ironwood surfaces lit from a clean 3D stage setup, keeping HUD and modal chrome matte and restrained so gold leaf, carved buffalo-hide silhouettes, and live camera AR command the viewport.

Supporting interfaces rely on solid `#120d09` and `#140f0b` teak grounds, `1px` quiet rules, and functional brass hairlines, reserving `#e5a93b` strictly for active states, progress fills, and primary export actions.

**Key Characteristics:**
- Solid matte Kelir grounds (`#120d09`, `#140f0b`) with zero radial gradient washes or blurred backdrops
- Strict dark-wood/parchment core tones plus 1 gilded brass accent (`#e5a93b`)
- Mobile-first `>= 48px` physical tap targets across `390x844` portrait and `844x390` landscape
- Trilingual support (Indonesian, English, Aksara Jawa) with automatic `TMP_FontAsset` and line-spacing adaptation

## Colors

A four-role palette rooted in dark teak wood, parchment ivory typography, crimson recording/close accents, and sparse gilded brass reserved strictly for active states.

### Primary
- **Gilded Brass Accent** (`#e5a93b`): Reserved exclusively for the 2px drawer divider rule, active character tab underline, active voice/card-only toggle fill (`#140f0b` dark ink on `#e5a93b`), progress fill, and primary save/download CTAs.
- **Antique Brass Hairline** (`#9e7838`): Thin `1px–1.5px` border defining stage utility triggers and modal frames (`4.71:1` contrast over `#140f0b`).

### Secondary
- **Crimson Ember** (`#b5382a`): Video recording indicator and WebGL error banner border.
- **Close Hover** (`#7a241e`): Hover/pressed state for modal dismiss triggers.

### Neutral
- **Outer Charred Teak** (`#120d09`): Edge-to-edge screen background, stage preview band ground, and WebGL splash screen.
- **Drawer Dark Teak** (`#140f0b`): Solid reading panel ground for the character tab rail, lore biography, and export deck (`16.68:1` contrast with Parchment Ivory).
- **Control Surface** (`#18120c`): Matte dark fill for idle buttons, ledger rows, and icon triggers.
- **Blencong Amber Glow** (`#2b1f16`): Active/pressed control fill and current download row highlight (no radial blur washes).
- **Track Trough** (`#0c0806`): Recessed progress track and preview matte container ground.
- **Quiet Rule** (`#32271b`): `1px` structural divider separating tab rails, ledger rows, and scrollbars.
- **Parchment Ivory** (`#f7efe2`): Headings, active tab labels, and interactive stage control labels.
- **Body Parchment** (`#e5ddd0`): Multi-line biography copy (`14.5:1` contrast on Drawer Teak).
- **Muted Parchment** (`#c7b8a3`): Inactive character tabs, step arrows, and secondary captions (`9.80:1` contrast on Drawer Teak).

### Named Rules
**The One Brass Voice Rule.** `#e5a93b` marks the active focus, active voice/mode toggle, or the drawer seam rule, never every static button at rest.

## Typography

**Display & Body Font:** TextMeshPro Default Asset (auto-switching per `LanguageSwitcher` when rendering Aksara Jawa glyph assets); system sans-serif stack (`-apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif`) on WebGL HTML overlays.

**Character:** Clear editorial hierarchy separating character titles (`46px` max Bold) from multi-line lore copy (`27px` Normal) and compact stage triggers (`21px–22px` Bold), with increased line spacing (`14f` in Aksara Jawa vs `8f` in Latin) so tall Javanese vowels never clip, and `tabular-nums` on all timers, percentages, and file dimensions.

### Hierarchy
- **Display** (Bold, `46px` max): Character heading inside the lore drawer.
- **Title** (Bold, `28px–30px` UGUI / `20px` Web): Screen and modal header titles.
- **Body** (Regular, `27px` UGUI / `14px–16px` Web): Scrollable character lore copy and modal body text.
- **Label** (Bold, `21px–24px` UGUI / `13px–15px` Web): Tab rail names, stage triggers, and metadata rows (`>= 4.5:1` WCAG AA contrast everywhere).

## Layout

Adaptive dual-orientation layout synced with `SafeAreaFitter`, `CanvasScaler`, and `env(safe-area-inset-*)`:
- **Live HUD Portrait (`480x854` ref, match `0.15`):** TopBar (`-12f` safe offset), center `ARReticle` (`y = 70f`), `GuidanceBanner` (`440x62`, auto-fades 1s after tracking lock), and bottom-center thumb dock (`456x250`).
- **Live HUD Landscape (`1020x574` ref, match `0.5`):** Right-side vertical thumb dock (`210x368`) holding Shutter, Gallery, SwapCam, and `Foto | Video` (`>= 66f` height = `>= 48px` physical at `844x390`), plus a slim bottom-center `GuidanceBanner` (`420x54`) keeping the center AR viewport unobstructed.
- **3D Card Gallery:** Portrait (`520x924` ref, `60%` stage / `40%` drawer), Mobile Landscape (`1080x608` ref, `56%` / `44%` split), Desktop (`1920x1080` ref, `58%` / `42%` split), with `LockedBadge` (`anchorY = 0.70f`) separated from `LoadingBadge` (`anchorY = 0.40f`).
- **Startup Downloader:** Portrait (`520x924` ref, max `480x760` card) and Landscape (`1020x574` ref, max `720x510` card) with `>= 64f` interactive controls.

## Elevation & Depth

Flat tonal layering with camera-lit 3D geometry. UI overlays use solid `#120d09` / `#140f0b` surfaces, `rgba(10,7,5,0.92)` modal scrims (zero `backdrop-filter: blur`), `1px–2px` `#32271b` / `#9e7838` hairlines, and calibrated gallery lighting (`6.5f` key, `5.5f` rim).

## Shapes

- **Stage Utility Controls & Corner Clusters:** `16px` rounded rectangle (`stagePillSprite` / `12px` web modal buttons) paired with an un-tinted `1px–2px` crisp border.
- **Lore Drawer & Tab Rail:** Flush sharp structural seam (`0px` corners, straight `2px` brass rule) with `0px` rectangular `4px`-tall underline bar under the active character tab.

## Components

### Stage Action Triggers (`Kartu Saja`, `Suara`, `Reset`)
- **Shape:** `64f`–`68f` tall on mobile (`>= 48px` physical at `390x844` and `844x390`), single bottom row on the 3D stage.
- **States:** `#18120c` fill + `#f7efe2` text + `#9e7838` hairline border at rest; `#e5a93b` fill + `#140f0b` ink when active; `0.08s` transition.

### Top Corner Clusters (`Galeri Kartu 3D` + `1 / 6 | ID | ×`)
- **Style:** Right-anchored capsule housing specimen counter, `>= 64f` `ID/EN/JV` toggle, and `>= 64f` `×` close trigger (`#7a241e` hover/press).

### Underline Character Tab Rail
- **Style:** Borderless transparent hit areas (`68f–70f` compact height) with a sharp `4px` `#e5a93b` underline beneath the selected figure and `>= 64f` `<` / `>` step controls (`Left`/`Right` arrow keyboard support).

### Stepped Kelir Export Deck (`ARGuidanceHUD_UGUI` + `WayangScreenshotPlugin.jslib`)
- **Structure:** Top darkroom navigation bar (`#140f0b` + `#32271b` rule, `48x48px` close trigger) over a solid `#120d09` preview band (`#0c0806` matte frame with `#9e7838` border) and a `2px` `#e5a93b`-capped stepped deck (`#140f0b`).
- **Tab Rail & Panels:** Underline tabs (`>= 48px` height) switching between **Ekspor Foto/Video** (tabular filename & dimensions, `#e5a93b` primary CTA, secondary fallback, quiet `#32271b` cancel) and **Detail Berkas** (`tabular-nums` ledger).
- **Responsive Orientation:** Stacked on portrait; side-by-side (`356px` scrollable deck right) on landscape with `env(safe-area-inset-*)` clearance.

## Do's and Don'ts

### Do:
- **Do** validate every new text and border pairing against WCAG AA (`>= 4.5:1` text, `>= 3:1` non-text borders).
- **Do** keep all interactive buttons `>= 48x48` physical px on `390x844` portrait and `844x390` landscape with `>= 8px` spacing.
- **Do** implement explicit Empty, Loading, and Error recovery states plus full keyboard shortcuts (`Escape`, `Left`/`Right`, `M`, `R`, `Space`) and `prefers-reduced-motion` support.

### Don't:
- **Don't** use radial gradient washes, `backdrop-filter: blur()`, pulsing decorative animations, or nested rounded modal boxes.
- **Don't** use em dashes (`—`) in UI copy (`R-02`), `user-scalable=no` in viewport meta, or pill-shaped containers for character bio panels.
- **Don't** place high-intensity (`15+`) point lights inside the gallery stage; keep key/rim lights calibrated (`6.5f` / `5.5f`) to preserve gold-leaf detail.
