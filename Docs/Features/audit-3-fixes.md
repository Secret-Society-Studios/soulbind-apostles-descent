# Audit 3 fixes: Critical and High findings (2026-11-30)

Fixes for the Critical and High findings in
[../Audits/2026-11-30-experience-ui-assets-audit.pdf](../Audits/2026-11-30-experience-ui-assets-audit.pdf)
(text version next to it). IDs below match the audit.

## What changed

### In-match messages (UX-01, 02, 03, 05, 06, 07)

| ID | Fix | Where |
|---|---|---|
| UX-01 | Default hint is now "Drag a card onto the play queue, or onto a marked enemy to attack." Phones say "tap" / "Tap Cancel", desktop keeps "click" / "Right-click". Empty discard pile says just "Discard pile" (the builder, plus `FixDiscardPlaceholder()` at runtime for the already-built scene) | `MatchController.cs` (`BuildHint`, `PointerVerb`, `CancelWords`, `FixDiscardPlaceholder`), `MatchHudBuilder.cs` |
| UX-06 | Leave box adds "This counts as a loss." when the match counts for the profile; the text auto-sizes 16 to 24 | `MatchOverlay.cs` (`AskToQuit`) |
| UX-05 | `TurnTimedOut(apostleId, cardsResolved)` event, with the banner "Time's up! Your cards were played." / "Time's up!" / "{Name} ran out of time" | `MatchController.UpdateTurnTimer`, `MatchOverlay.OnTurnTimedOut` |
| UX-07 | `SeatTakenByBot(seat)` event, with the banner "{Name} left. A bot plays their seat." Clients get it through a new `SeatTakenRpc` | `MatchController.ReleaseSeat`, `NetworkMatch`, `MatchOverlay` |
| UX-02 | Picking a starting tile has 30 s (`SpawnPickSeconds`) online, and offline when a turn timer is on. When it runs out, a random edge tile is chosen (the call bots use) and a banner says "Time's up: a tile was picked for you." A countdown shows on the pick guide | `MatchController.UpdateSpawnDraft`, `MatchOverlay.ShowGuideCountdown` |
| UX-03 | "vs 3 bots · Normal · 45 s turns" (or "No timer") on the in-match Menu panel and the result card, offline bot matches only | `MatchOverlay.SetupLine`, `MatchOverlay.ResultCard.cs` |

**Protocol:** `BuildInfo.ProtocolVersion` went from 12 to **13** because of the new `SeatTakenRpc`. Old and new
builds no longer play together online.

### Menu and online (UX-04, UX-08, UI-01 menu part, UI-08)

- **UX-04, Pass & Play (superseded).** It was first brought back as a Mode row in Match Setup. The same
  day the user asked for Pass & Play to be removed completely, so the mode no longer exists and the audit
  finding is closed that way. See [remove-pass-and-play.md](remove-pass-and-play.md).
- **UI-01, bigger menu targets.**
  - The Setup popup's rows and buttons are 72 design px tall, and the stepper is 60 (final layout in remove-pass-and-play.md).
  - Every row ends at x 600.
  - `BuildStepper` grew to 60x60 and the back button to 64x64.
- **UI-08, choices are kept.** They stay in memory for the session. A stray tap outside no longer loses
  them, and PlayerPrefs is written only on Start, so Cancel never saves.
- **UX-08, friendly online errors.** `OnlineSession.FriendlyError` maps the services' typed error codes to
  short advice such as "That room is full." and "No room has that code.". The raw message goes to the log.
  Hosting, joining and the room list first check `Application.internetReachability` and say "No internet
  connection. Check your Wi-Fi or mobile data."

### Assets (AS-01, 02, 03, 04, 05, 17)

- **New `Assets/Scripts/Editor/ImportRules.cs`** (an `AssetPostprocessor`). Raising its `Version`
  constant makes Unity reimport everything it covers on the next Editor focus. A manual fallback is the
  menu `SoulBind > Assets > Reapply Import Rules`.
  - **Music:** Vorbis 0.7, stereo. Files of 5 MB or more stream (menu and ascension music); the rest are
    Compressed In Memory (the 15 s battle loop).
  - **Narrator:** Force To Mono, Compressed In Memory, Vorbis 0.5, 32 kHz.
  - **Other sounds:** Force To Mono, Vorbis 0.7. Files of 200 KB or less Decompress On Load; larger ones
    are Compressed In Memory.
  - **Textures, Android override only** (Default and Standalone untouched), ASTC 6x6 with a Max Size per
    group:
    - cards 1024
    - menu background 2048
    - rocks, map and models 1024
    - portraits 256
  - **Special tiles** (`Art/Tilesets`) stay **uncompressed**, capped at 512. They are upscaled pixel art,
    and ASTC would smear their edges. The lead review found this and raised `Version` to 2.
- **Sources resized in place** (same GUIDs; originals backed up outside the repo):
  - **HUD icons** (defense, souls, corruption, vessel heart): from 3200 or 1072 px down to 256. They are
    16x16-grid pixel art, so a NEAREST rebuild is lossless.
  - **TurnIcons:** 1254 down to 256, LANCZOS, because they are painted.
- **Estimated savings** (worst case, to be confirmed with the Memory Profiler on a device):
  - about 42 MB of HUD icon RAM
  - about 180 MB of narrator PCM over a long session
  - about 31 MB of music
  - about 60 MB from the Android caps on the rocks, tiles and menu background

### Match screen (UI-01 match part, UI-02 to UI-07)

- **UI-01, tap areas.**
  - `Kit.EnsureHitArea(button, minW, minH, space)` adds an invisible child that takes taps without
    changing the art. Neighbouring enlarged areas split the gap between them, so they never steal each
    other's taps.
  - Minimum sizes are `Kit.HudTouchMin` (111 on the 1920 HUD) and `Kit.MenuTouchMin` (74 on the menu).
  - Applied to: End Turn, Strike/queue, no-attack, cancel, Chat, Re-center, the Turn Queue toggle, the
    tutorial Next and Leave, and the in-match Menu button.
  - The Menu button was added in lead review.
- **UI-02, tutorial card.**
  - Text: title 30, body and action 26, buttons 26.
  - The card is 1040x260.
  - Next and Leave sit side by side. Leave needs a second tap within 3 s ("Tap again to leave").
  - One `Kit.PhoneHudScale` (1.15) replaces three different phone-scale constants (UI-20).
- **UI-16, hint callouts.** They are clamped on all sides and kept below the card (`CoveredHeight`). The
  arrow flips below its target when there is no room above.
- **UI-03, text floor.** `Kit.HudReadable(size)` gives the match HUD a floor: 26 px on phones, 20 on desktop.
  It now applies to the play queue, turn strip, chat, timer, ActionBar hint and discard placeholder.
- **UI-04, plates.**
  - Plates are clamped inside the safe area with a 16 px margin.
  - The top 150 px is a reserved lane (the coach card's height in the tutorial).
  - A plate that would enter the lane flips below its piece.
- **UI-05, seat identity.** Plates already show a seat-number diamond. The ping and fps lines now add
  OK / FAIR / POOR text next to the colour.
- **UI-06, time-stop.**
  - Brightness is capped at 0.5, and the flash is toned down.
  - The existing reduce-flashing setting now removes the flash and the ring.
  - The Awakening objective text sits on a dark plate with a gold border and an outline.
- **UI-07, colour tokens.** About 20 new UiKit colour names (`TrayDark`, `ChipBg`, `PlateDark`,
  `TurnGlow`, `DefenseGlow`, `PurifyPurple`, `Warn`, `TextPlate`, ...). `new Color(` literals outside
  UiKit went from 123 to 107. Most of the rest are effect tints or in menu files, and are left for a later
  pass.

Not done:
- The **help "?" button** is built in the scene, not in code, so it has no bigger tap area yet. Re-run
  `SoulBind > Build Match HUD` after giving the builder the same call.
- **`TurnTimerView`** got a seat-number pill, but nothing creates that view today.

> **Later the same day:** the setup line (UX-03), the visible pick countdown (UX-02) and the hint line (UX-01) were removed from the screen on request. See [hud-trims.md](hud-trims.md).

## Decisions and why

- **Pass & Play was removed, not restored** (user decision, 2026-11-30). See
  [remove-pass-and-play.md](remove-pass-and-play.md).
- **A timer running out still resolves the queued cards** (no rule change). Only the banner was added, so
  online and offline behave the same and no Core test changes.
- **The "player left" banner uses an RPC.** The snapshot has no human-or-bot seat field, and adding one
  would have changed the snapshot format as well.
- **The import rules live in code.** The Inspector settings drifted before (the audits found the same
  issues twice), and a versioned postprocessor puts them back automatically.

## Known limits and checks needed

- **What clients see.** Timer-expiry banners show on the host and offline only, because online clients
  don't run the timer. The spawn-pick countdown on clients is a local estimate.
- **Music looping.** Check that streamed music loops without a gap.
- **Phone softening.** Check the ASTC rocks and the 256 px portraits on a phone.
- **Reimport time.** The first Editor focus reimports about 800 assets, which can take a few minutes, and
  produces a large `.meta` diff to review before committing.
- **Untested.** Nothing has been run in Play mode or on a device yet. Everything was only compiled outside
  Unity.
