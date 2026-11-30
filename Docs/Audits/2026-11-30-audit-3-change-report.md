# Change report: audit 3 fixes

**Date:** 2026-11-30
**Follows:** `2026-11-30-experience-ui-assets-audit.pdf` (93 findings)
**Branch:** `develop`. Nothing committed yet.

## Summary

All 93 findings were worked through the same day, in severity order: Critical and High first, then Medium,
then Low.

| Status | Count | Meaning |
|---|---|---|
| Fixed | 75 | Changed and compiled; rules changes covered by tests |
| Partly fixed | 7 | The main problem is fixed; a named remainder is left |
| Changed by decision | 5 | Fixed, then changed again on request, or closed by removing the feature |
| Open (needs art or sound) | 4 | Cannot be fixed in code |
| Needs the Editor | 1 | The tool is written; it has to be run inside Unity |
| No change needed | 1 | The audit itself found nothing wrong |

| Severity | Findings | Fixed | Partly | By decision | Open / Editor / none |
|---|---|---|---|---|---|
| Critical | 1 | 1 | 0 | 0 | 0 |
| High | 20 | 15 | 2 | 3 | 0 |
| Medium | 40 | 29 | 4 | 2 | 5 |
| Low | 32 | 30 | 1 | 0 | 1 |

**How it was checked**
- Every script, Editor tools included, compiles outside Unity against the project's Unity 6000.6.0f1 DLLs,
  and Unity's log shows no script errors.
- The EditMode rules tests went from 594 to **599**, and all pass.
- Every reference from the Resources libraries and art libraries still resolves after the file moves and
  deletions.
- **Nothing has been played in the Editor or on a phone yet.** Each section lists what to look at.

**Things that affect everyone**
- **Online protocol:** `BuildInfo.ProtocolVersion` went from 12 to **13**, so old and new builds no longer
  play together online. Online rooms now also show "Different version" before anyone joins.
- **Pass & Play is gone:** bots always play every seat that isn't a person.
- **Asset reimport:** about 800 assets were reimported under the new import rules, giving a large `.meta`
  diff to review before committing.

# Critical and High

## Critical

| ID | Area | Finding | Status | What changed |
|---|---|---|---|---|
| UI-01 | UI | Touch targets far below 7 mm on phones | Fixed | `Kit.EnsureHitArea` adds an invisible tap area of at least 111 units on the HUD (74 on the menu) without changing the art. Neighbouring areas split the gap. Applied to End Turn, Strike/queue, Chat, Menu, Re-center, the Turn Queue toggle and the tutorial buttons. Menu rows grew from 50 to 56 px with hit areas, Match Setup rows and buttons are 72 px, and steppers are 60 px. The help "?" button is built into the scene, so it still needs the same call |

## High: Experience and UX

| ID | Finding | Status | What changed |
|---|---|---|---|
| UX-01 | The main hint described a removed control | Changed by decision | The hint wording was corrected (and says "tap" on phones), then the whole hint line was removed on request. The empty discard pile says "Discard pile" |
| UX-02 | Online, an idle player blocked the starting-tile pick | Fixed | 30 s per pick (online, and offline when a timer is on), then a random edge tile is chosen, with a banner "Time's up: a tile was picked for you." The visible countdown was later removed on request; the limit remains |
| UX-03 | Match Setup choices were invisible after Start | Changed by decision | The setup line was added to the pause menu and result card, then removed on request |
| UX-04 | Pass & Play had no route from the menu | Changed by decision | First restored as a Mode row in Match Setup, then **removed completely** on request: menu, settings flag, the controller's hot-seat code and the developer toggle |
| UX-05 | The timer ran out silently and resolved the queued cards | Fixed | Banners "Time's up! Your cards were played." / "{Name} ran out of time". The rule itself is unchanged. Clients don't get the banner |
| UX-06 | Leaving counted as a loss with no warning | Fixed | The leave box adds "This counts as a loss." |
| UX-07 | A dropped player was replaced by a bot silently | Fixed | Banner "{Name} left. A bot plays their seat." on the host and all clients through the new `SeatTakenRpc` (protocol 13) |
| UX-08 | Online errors showed raw exception text | Fixed | `FriendlyError` maps the services' error codes to short advice ("That room is full.", "No room has that code."). A reachability check gives "No internet connection." first |

## High: Visual UI

| ID | Finding | Status | What changed |
|---|---|---|---|
| UI-02 | Tutorial card text and buttons too small | Fixed | Title 30, body 26, buttons 26. Next and Leave sit side by side, and Leave needs a second tap |
| UI-03 | Tiny HUD labels | Fixed | `Kit.HudReadable` sets a 26 px floor on phones for the play queue, chat, timer and pile labels |
| UI-04 | Opponent plates clipped at the screen edge | Fixed | Plates are clamped inside the safe area, with a reserved top lane, and flip below their piece near the top |
| UI-05 | Seat identity shown by colour only | Partly fixed | Plates already had seat numbers. Ping and fps now show OK / FAIR / POOR text. The turn strip that got a number badge was never on screen and was later deleted |
| UI-06 | Time-stop washed the screen white | Fixed | Brightness is capped at 0.5, the flash is softened, and Reduce flashing is respected. A dark plate behind the Awakening text was tried and removed after playtest; the text is plain gold again |
| UI-07 | Colour literals bypassed UiKit | Partly fixed | About 20 named colour tokens were added. Literals outside UiKit went from 123 to 107; the rest are effect tints |

## High: Assets

| ID | Finding | Status | What changed |
|---|---|---|---|
| AS-01 | Narrator audio built up as stereo 48 kHz PCM | Fixed | New `ImportRules` postprocessor: narrator is mono, Compressed In Memory, quality 0.5, 32 kHz |
| AS-02 | HUD icons were 3200 px and uncompressed | Fixed | Rebuilt losslessly from their 16x16 pixel grid at 256 px. About 42 MB saved |
| AS-03 | Music decompressed into RAM | Fixed | Big tracks stream; the battle loop is Compressed In Memory |
| AS-04 | No Android texture overrides | Fixed | Android ASTC 6x6 with size caps by group. Pixel-art special tiles stay uncompressed (a lead-review correction) |
| AS-05 | Large menu art uncompressed | Fixed | The menu background is compressed on Android; turn icons shrunk from 1254 to 256 px |
| AS-17 | No per-type audio settings | Fixed | Rules for music, narrator and effects (mono, sensible quality, load type by size) |

Estimated memory saved, worst case: about 300 MB (narrator about 180, HUD icons about 42, music about 31,
textures about 60). Confirm with the Memory Profiler on a device.

# Medium

## Medium: Experience and UX

| ID | Finding | Status | What changed |
|---|---|---|---|
| UX-09 | Setup touch targets small | Fixed | 72 px rows and buttons, 60 px stepper |
| UX-10 | Tutorial card below the text minimum | Fixed | See UI-02 |
| UX-11 | "Leave tutorial" had no confirm | Fixed | Needs a second tap within 3 s |
| UX-12 | Tutorial offer had a hidden Cancel | Fixed | "Not now", a visible X, and a note that it can be replayed from the menu |
| UX-13 | Tutorial offer came after Setup | Fixed | It now comes first on the first PLAY |
| UX-14 | Tutorial skipped Corruption and Phases | Fixed | The final card points to "?" / How to Play |
| UX-15 | Idle online players never handed to a bot | Fixed | Two timeouts in a row hand the seat to a bot; any action resets the count |
| UX-16 | Host leaving showed a generic message | Partly fixed | Separate messages for a closed room, no internet, and "host left or dropped". Telling the last two apart needs a new message (protocol 14) |
| UX-17 | Piles were placeholders and the hint ran over them | Fixed | The empty draw pile is drawn as a card well. (The hint strip added here was later removed with the hint line) |
| UX-18 | No way to inspect a card on touch | Fixed | Long-press (0.4 s) shows the big preview with the "can't play" reason |
| UX-19 | Top plates clipped | Fixed | See UI-04 |
| UX-20 | No How to Play in the menus | Changed by decision | Added to the main menu, then removed on request because the Tutorial covers the rules. It stays in the match menu and the "?" button |
| UX-21 | Play Again misbehaved after the tutorial | Fixed | It becomes "Play vs Bots" with the saved setup |
| UX-22 | Timer warning was mostly audio | Fixed | End Turn pulses red in the last 10 s, with a vibration tick from 5 s |

## Medium: Visual UI

| ID | Finding | Status | What changed |
|---|---|---|---|
| UI-09 | Setup layout details | Fixed | Rows aligned to x 600 with even gaps |
| UI-10 | Flat main-menu hierarchy | Fixed | PLAY is the only gold button |
| UI-11 | 16:9 frame inside a 20:9 screen | Fixed | Corner items pin to the phone's safe-area corners |
| UI-12 | Safe area handled differently everywhere | Partly fixed | Shared `Kit.SafeInsets`, used by `SafeHud` and `NamePlates`; 7 older spots still to move onto it |
| UI-13 | Low-contrast borders and text | Partly fixed | Line colour went from 1.7:1 to 3.1:1, and Corruption text from 3.1:1 to 5.7:1. Menu captions over the backdrop have no backing yet |
| UI-14 | Popups behaved differently | Fixed | One `PopupKit` builder for every menu popup |
| UI-15 | No reduce-motion option | Fixed | New Reduce motion setting turns off shake, hit-stop, drift and the time-stop wave |
| UI-16 | Hint callouts could hit the card or edges | Fixed | Clamped on all sides and kept below the card |
| UI-17 | Two player-count controls | Changed by decision | The old Singleplayer screen was deleted with Pass & Play |
| UI-18 | Lobby seat cards hard to read | Fixed | Seat-colour numbered discs, with bigger chips and arrows |
| UI-19 | Non-integer pixel scaling | Partly fixed | `PixelArtFit` snaps to whole pixels; the phone HUD scale stays 1.15 (explained in the docs) |

## Medium: Assets

| ID | Finding | Status | What changed |
|---|---|---|---|
| AS-06 | Three broken card-icon references | Fixed | Cleared, plus a reference validator that also runs before builds |
| AS-07 | Unused rock normal maps | Fixed | 15 deleted (18.9 MB) |
| AS-08 | Rock textures imported as sprites | Fixed | Default type with mipmaps |
| AS-09 | Pixel art not on Point filter | Fixed | Special tiles rebuilt losslessly at 256 px, on Point filter |
| AS-10 | One-sprite "Multiple" imports | Needs the Editor | A conversion tool with a dry run is written: about 39 images and 37 references |
| AS-11 | Three cards with odd settings | Fixed | They now match the other card fronts |
| AS-12 | Oversized sources | Fixed | Element icons 9900 to 450 px, studio logo 2160 to 512 px |
| AS-16 | Stub audio `.meta` files | Fixed | Filled in by the reimport |
| AS-18 | 43 placeholder sounds | Open | Needs sound work |
| AS-19 | Empty art slots | Open | Needs art |
| AS-20 | No fallback font | Fixed | Inter, then LiberationSans |
| AS-22 | Unreferenced files | Fixed | 97 deleted (3.7 MB). `DefaultNetworkPrefabs.asset` kept for Netcode |
| AS-25 | Junk folders not ignored by git | Fixed | Added to `.gitignore` |
| AS-26 | Placeholder portraits | Open | Needs art |
| AS-27 | Grey-hood severe frames | Open | Needs art |

# Low

## Low: Experience and UX

| ID | Finding | Status | What changed |
|---|---|---|---|
| UX-23 | Jargon in Settings; testing aid shown to everyone | Fixed | Plain colour-vision names; Connection stats only online or in debug builds |
| UX-24 | First PLAY defaulted to 4 seats | Fixed | First-time default is 1 bot, with a match-length caption |
| UX-25 | No difficulty captions | Fixed | A one-line caption per difficulty |
| UX-26 | "Start" vs "Start Match" | Fixed | "Start Match" |
| UX-27 | Two views never created | Fixed | `TurnTimerView` and `ComboTracker` deleted |
| UX-28 | Mouse wording on touch | Fixed | "Tap" on phones |
| UX-29 | Bottom starting tiles hidden on phones | Fixed | The camera lifts the board during the pick (0.18, to tune) |
| UX-30 | Version mismatch found too late | Fixed | Rooms carry the protocol version; mismatches are greyed and refused |
| UX-31 | No game-speed control | Fixed | Game speed setting: Normal / Fast / Fastest |
| UX-32 | Full room and wrong code looked the same | Fixed | Covered by UX-08 |
| UX-33 | Quit button on phones | Fixed | Hidden on phones; Back asks to quit |

## Low: Visual UI

| ID | Finding | Status | What changed |
|---|---|---|---|
| UI-08 | A stray tap lost the Setup choices | Fixed | Kept in memory for the session |
| UI-20 | Three phone-scale constants | Fixed | One `Kit.PhoneHudScale` |
| UI-21 | Version label tiny | Fixed | Readable on the menu and in the match menu |
| UI-22 | Toggles looked like buttons | Fixed | Switches, plus bigger slider handles |
| UI-23 | Turn Queue button had no on/off state | Fixed | Gold ring and bar when the queue is open |
| UI-24 | Sticky hover; weak disabled look | Fixed | No hover on touch; disabled buttons fade and go grey |
| UI-25 | Stale fonts and screenshots | Partly fixed | Fonts done; the screenshot set needs re-exporting |
| UI-26 | End Turn had no emphasis | Fixed | Glows gold when nothing useful is left (Core `TurnAdvice`, 5 tests) |
| UI-27 | Crowded bottom-left lane | Fixed | The hint was moved, then removed |
| UI-28 | Loose result-card table | Fixed | Aligned columns |
| UI-29 | Setup popup used a drawn box | Fixed | Every popup uses the menu frame art |
| UI-30 | Two pop-ups in a row | Fixed | The tutorial offer now comes first |

## Low: Assets

| ID | Finding | Status | What changed |
|---|---|---|---|
| AS-13 | App icons had mipmaps | Fixed | Mipmaps off |
| AS-14 | Spawn frames uncompressed | Fixed | ASTC on Android (painted); pixel-art strips stay uncompressed |
| AS-15 | Non power-of-two textures | Fixed | Documented as fine with ASTC |
| AS-21 | Unused fonts | Fixed | Montserrat deleted; Inter kept as the fallback |
| AS-23 | Duplicate narrator folders | Fixed | One folder per voice, `Normal` and `Raspy`, with older clips in `legacy/` |
| AS-24 | Narrator coverage unchecked | Fixed | Validator added. Found 5 lines with no recording |
| AS-28 | Messy severe-frame names | Fixed | Renamed to `severe_<clip>_NN.png`, with GUIDs kept |
| AS-29 | Mipmaps and Read/Write | No change needed | Already correct |
| AS-30 | Stale asset docs | Fixed | `AssetSlots.md` and `AssetInventory.txt` refreshed |

# Other changes the same day

| Change | Notes |
|---|---|
| Match Setup on PLAY | Bots 1 to 5; difficulty Easy (simple bot), Normal (mixed per turn) or Hard (the smart bot); turn timer 30 / 45 / 60 s or none |
| Tutorial hints | Bobbing arrow, ring and callout per step, an action line, a stuck-player nudge, and the coach card drawn above the banners |
| HUD trims (on request) | Removed the starting-tile panel, the hint line, the setup line and the main-menu How to Play |
| Playtest fixes | The Awakening text is plain gold again; name plates only take taps while choosing a combo target, so they no longer block board taps on phones |
| Console warnings | Fixed an obsolete `FindObjectsByType` call and the `HexShape.depth` clash; re-encoded 30 narrator clips with bad length headers |
| Code guide | `Docs/Architecture/`: four chapters and a PDF |

# Still to do

**In the Unity Editor**
1. Let it reimport (import rules version 4, plus the moves).
2. Save `SampleScene`, then run **Convert Single-Sprite Multiples (DRY RUN)**, then the real one.
3. Run **Validate Library References** and **Validate Narrator Library**.
4. Give the scene-built "?" button a minimum tap area.

**Decisions**
- 5 narrator lines have no recording: `TimeLow`, `YouAreCorrupted`, `PhaseTwo`, `PhaseThree`, `FinalPhase`.
  Record them, or leave them silent?
- Is the spawn-pick camera lift (0.18) right on a phone?
- Is the Game speed setting in the right tab (Controls)?
- Is it worth protocol 14 to tell "host quit" from "host dropped" (UX-16)?

**Art and sound**
- 43 placeholder sounds
- 28 empty art slots
- 31 placeholder portraits
- the grey-hood severe frames

**Playtest on a phone**
- Setup, tutorial offer and tutorial hints
- long-press inspect
- End Turn pulse and gold hint
- switches and sliders
- Reduce motion
- rebuilt tiles and icons
- result card
- online: two-timeout hand-off, version tag

**Docs updated:** `Docs/Features/` (`audit-3-fixes.md`, `audit-3-medium-fixes.md`,
`audit-3-low-fixes.md`, `remove-pass-and-play.md`, `hud-trims.md`, `match-setup.md`, `tutorial-hints.md`)
and their README index, `CLAUDE.md` (protocol 13), `Docs/Architecture/`, `Docs/TechPlan.md`,
`Docs/AssetSlots.md`, `Docs/AssetInventory.txt` and `Docs/RemovedAssets.json`.
