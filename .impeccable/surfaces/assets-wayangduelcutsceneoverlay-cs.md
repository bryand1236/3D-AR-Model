---
version: 1
slug: "assets-wayangduelcutsceneoverlay-cs"
primary_target: "Assets/WayangDuelCutsceneOverlay.cs"
related_targets: ["Assets/WayangPairInteraction.cs"]
---

---
version: 1
slug: "assets-wayangduelcutsceneoverlay-cs"
primary_target: "Assets/WayangDuelCutsceneOverlay.cs"
related_targets:
  - "Assets/WayangPairInteraction.cs"
---

# Wayang Challenge & Duel Overlay

## Mode & Audience
- Mode: Experience + Operate (live AR 2-card puppet duel/dance theater where puppets remain centerpiece and duel/action controls frame the Perang Kembang showcase)
- Surface: `Assets/WayangDuelCutsceneOverlay.cs` (Unity UGUI `ScreenSpaceOverlay` canvas, adaptive portrait + landscape/desktop inside `SafeAreaFitter`)
- Audience: Cultural visitors scanning two physical Wayang Kulit cards simultaneously on mobile WebGL (`ZapparARScene`) or Android (`MainARScene`)

## Direction contract

THESIS: Replaces uniform thick-gold-bordered arcade pills over the puppets with a Kelir Dalang Stage theater overlay featuring dark teak letterbox curtains, a sweeping Perang Kembang clash and KO plaque, dual antique-brass HP meters with lingering damage trails, and an edge-docked action strip above the camera bar.

OWN-WORLD: Inherits the Kelir Dalang Stage palette from `DESIGN.md`: `#120D09` outer teak curtains, `#140F0B` / `#18120C` matte plaque & control surfaces, `#9E7838` crisp 1.5px brass hairlines, `#E5A93B` gilded brass reserved under the One Brass Voice rule for the active mode/primary CTA and left HP bar, muted ember terracotta `#B5382A` for right opponent HP and clash ember accents, `#F7EFE2` / `#E5DDD0` parchment ivory ink, zero rounded-pill-in-box nesting, and zero em dashes.

STORY: When two cards enter the camera frame, the visitor chooses between Fight (`Bertarung!` / `Fight!` / `Perang!`) and Dance Together (`Menari Bersama` / `Dance Together` / `Joged Bareng`) from a balanced bottom-stage action strip that clears the shutter dock. Choosing Fight sweeps in top and bottom brass-edged teak letterbox curtains with the Challenge Issued / Challenge Accepted matchup banner, erupts into a centered Perang Kembang clash callout (`FIGHT!`), transitions cleanly into dual damage-trailing HP meters below the top HUD bar, celebrates the outcome with a sweeping upper-center KO plaque (`{WINNER} WINS`), and lets the visitor Rematch or switch straight into Dance Together.

FIRST VIEWPORT: Live AR puppets command center viewport unobstructed. Top HUD clears into a sleek matchup plaque inside the upper theater frame during cutscene or dual HP meter strip (`900px` wide portrait / `980px` landscape, `y = -250f` portrait) during combat. Bottom `PairActionBar` (`680x76` portrait above `BottomDock` at `y = 665f`) anchors Fight (gilded brass `#E5A93B` primary when idle/finished) beside Dance Together (matte teak `#18120C` + `#9E7838` hairline, taking the brass voice while actively dancing).

FORM: Inherited Kelir Dalang Stage system (`DESIGN.md`) refined per user choices: Cinematic Perang Kembang framing (stronger brass-trimmed teak letterbox + bold center clash/KO banners that sweep out on transition) paired with restrained brass-and-teak One Brass Voice meters with damage-trail HP decay, seed: none (pinned) "inherit Kelir Dalang Stage with Cinematic Perang Kembang letterbox/banners and Restrained brass & teak meters".

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance
