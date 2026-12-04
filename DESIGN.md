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
  parchment-ivory: "#f7efe2"
  body-parchment: "#e5ddd0"
  muted-parchment: "#c7b8a3"
  quiet-rule: "#32271b"
  close-hover: "#7a241e"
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
    height: "56px"
  button-stage-active:
    backgroundColor: "{colors.brass-accent}"
    textColor: "{colors.drawer-teak}"
    rounded: "{rounded.stage-control}"
    padding: "12px 16px"
    height: "56px"
  tab-underline:
    backgroundColor: "{colors.drawer-teak}"
    textColor: "{colors.parchment-ivory}"
    rounded: "{rounded.underline-bar}"
    height: "64px"
---

# Design System: Wayang AR

## Overview

**Creative North Star: "The Kelir Dalang Stage"**

Wayang AR pairs physical Wayang Kulit trading cards with interactive 3D puppets. Rather than trapping 3D artifacts inside nested dark modal boxes and pill buttons, the system stages each figure inside a full-bleed dark-ironwood showcase lit softly from behind like a traditional *kelir* cloth screen under a *blencong* oil lamp.

Supporting interfaces stay calm and matte so illuminated gold leaf, carved buffalo-hide silhouettes, and collector card artwork command the first viewport. Ornament is rationed to functional brass hairlines, active tab indicators, and active states.

**Key Characteristics:**
- Full-bleed edge-to-edge 3D stage backed by a warm backlit radial *kelir* screen glow
- Strict restraint: 3 dark-wood/parchment core tones plus 1 gilded brass accent (`#e5a93b`)
- Unboxed horizontal underline character tabs instead of rounded chip grids
- Trilingual support (Indonesian, English, Aksara Jawa) with automatic `TMP_FontAsset` and line-spacing adaptation

## Colors

A four-role palette rooted in dark teak wood, backlit linen kelir amber, parchment ivory typography, and sparse gilded brass reserved strictly for active states.

### Primary
- **Gilded Brass Accent** (`#e5a93b`): Reserved exclusively for the 2px drawer divider rule, active character tab underline, active voice/card-only button fill (`#140f0b` dark ink on `#e5a93b`), loading state highlight, and primary retry CTA.
- **Brass Hairline** (`#9e7838`): Thin border defining stage utility triggers against the backlit kelir glow (`4.71:1` contrast over `#140f0b`).

### Neutral
- **Outer Teak** (`#120d09`): Edge-to-edge screen background and stage camera ground.
- **Drawer Teak** (`#140f0b`): Solid reading panel ground for the character tab rail and lore biography (`16.68:1` contrast with Parchment Ivory).
- **Blencong Glow** (`#2b1f16`): Soft warm radial transition lighting the *kelir* stage center and subtle language toggle fill.
- **Parchment Ivory** (`#f7efe2`): Headings, active tab labels, and interactive stage control labels.
- **Body Parchment** (`#e5ddd0`): Multi-line biography copy (`14.5:1` contrast on Drawer Teak).
- **Muted Parchment** (`#c7b8a3`): Inactive character tabs, step arrows, and secondary captions (`9.80:1` contrast on Drawer Teak).
- **Quiet Rule** (`#32271b`): Horizontal divider separating the character tab rail from lore copy and scrollbar track.

### Named Rules
**The One Brass Voice Rule.** `#e5a93b` marks the active focus, active voice/mode toggle, or the drawer seam rule, never every static button at rest.

## Typography

**Display & Body Font:** TextMeshPro Default Asset (auto-switching per `LanguageSwitcher` when rendering Aksara Jawa glyph assets).

**Character:** Clear editorial hierarchy separating character titles (`46px` Bold) from multi-line lore copy (`27px` Normal) and compact stage triggers (`21px–22px` Bold), with increased line spacing (`14f` in Aksara Jawa vs `8f` in Latin) so tall Javanese vowels and sub-glyphs never clip.

### Hierarchy
- **Display** (Bold, `46px` max): Character heading inside the lore drawer (`22px` margin above heading, `10px` below).
- **Title** (Bold, `28px`): Screen context title (`Galeri Kartu 3D`) in top-left corner capsule.
- **Body** (Regular, `27px`, lineSpacing `8f` Latin / `14f` Jawa): Scrollable character lore copy.
- **Label** (Bold, `21px–24px`): Tab rail names and stage control triggers (`>= 4.5:1` WCAG AA contrast everywhere).

## Layout

Adaptive dual-orientation split synced with `SafeAreaFitter` and `CanvasScaler`:
- **Portrait (`width <= height * 1.05`, reference `1080x1920`, match `0.25`):** Upper `66%` dedicated to the full-bleed Kelir 3D stage (`StageArea` `0.34..1.0`); lower `34%` forms the solid teak lore drawer (`0..0.34`) capped by a full-width `2px` brass horizontal rule.
- **Landscape / Desktop (`width > height * 1.05`, reference `1920x1080`, match `0.5`):** Left `58%` holds the full-height Kelir stage; right `42%` holds the reading drawer separated by a vertical `2px` brass seam rule.

## Elevation & Depth

Flat tonal layering with camera-lit 3D geometry. UI overlays do not cast diffuse drop shadows; separation comes from `#18120c` translucent scrims (`90%` alpha), `2px` brass hairlines (`#9e7838` / `#e5a93b`), and warm blencong light intensity behind the 3D artifact.

## Shapes

- **Stage Utility Controls & Corner Clusters:** `16px` rounded rectangle (`stagePillSprite`) paired with an un-tinted `2px` crisp border (`stageOutlineSprite`).
- **Lore Drawer & Tab Rail:** Flush sharp structural seam (`0px` bottom corners, straight `2px` brass rule) with `0px` rectangular `4px`-tall underline bar under the active character tab.

## Components

### Stage Control Triggers (`Kartu Saja`, `Suara`, `Reset`)
- **Shape:** `56px` tall (`16px` radius), single bottom row (`24px` inset) on the 3D stage so puppet geometry never collides with stacked buttons.
- **States:** `#18120ce6` fill + `#f7efe2` text + `#9e7838` hairline border at rest; `#e5a93b` fill + `#140f0b` dark ink when active (`Card Only` or `Sound` playing); smooth `0.08s` hover/press/disabled ColorBlock transitions.

### Top Corner Clusters (`Galeri Kartu 3D` + `1 / 6 | ID | ×`)
- **Style:** Unified right-hand capsule housing specimen counter, inline `ID/EN/JV` toggle, and crisp `×` close trigger (`CloseHoverTint` `#7a241e` on hover/press).

### Underline Character Tab Rail
- **Style:** Borderless transparent hit areas (`64px` height, auto-sized to fit all 6 names unclipped on narrow portrait screens) with a sharp `4px` `#e5a93b` underline beneath the selected figure and `<` / `>` step controls (`Left`/`Right` arrow keyboard support included).

### Stepped Kelir Print & Export Deck (`ARGuidanceHUD_UGUI` + `WayangScreenshotPlugin.jslib`)
- **Structure:** Top darkroom navigation bar (`#140f0b` + `#32271b` rule, `Simpan Foto` / `Save Photo` title left, `×` close trigger right) over an unobstructed blencong-vignetted stage preview band (`#0c0806` matte frame with `#9e7838` border) and a `2px` `#e5a93b`-capped stepped deck (`#140f0b`).
- **Tab Rail & Panels:** Interactive underline tabs switching cleanly between **Ekspor Foto / Export Photo** (tabular filename & pixel dimensions, sole `#e5a93b` primary save/share CTA, secondary download/copy-name trigger, quiet `#32271b` discard trigger) and **Detail Berkas / File Details** (real pixel dimensions, formatted PNG/video size, aspect ratio / save target, copy filename action).
- **Responsive Orientation:** Vertical stacked deck (`342px` deck below stage frame) on mobile portrait; horizontal split (`58%` preview stage left, `42%` / `356px` stepped deck right) on desktop/mobile landscape.

## Do's and Don'ts

### Do:
- **Do** validate every new text and border pairing against WCAG AA (`>= 4.5:1` text, `>= 3:1` non-text borders).
- **Do** keep portrait controls single-line and size horizontal tab rails so all 6 Wayang names remain visible without clipping.
- **Do** implement explicit Empty, Loading, and Error recovery states (`R-27`) plus full keyboard shortcuts (`Escape`, `Left`/`Right`, `M`, `R`, `Space`).

### Don't:
- **Don't** wrap the 3D gallery inside nested rounded modal cards over another rounded box.
- **Don't** use em dashes (`—`) in UI copy (`R-02`), glow-everywhere effects, or pill-shaped containers for character bio panels.
- **Don't** place high-intensity (`15+`) point lights inside the gallery stage; keep key/rim lights calibrated (`6.5f` / `5.5f`) to preserve gold-leaf detail.
