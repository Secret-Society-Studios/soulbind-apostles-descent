# Audit 3 fixes: Medium findings (2026-11-30)

Follows [audit-3-fixes.md](audit-3-fixes.md), which covers the Critical and High findings. IDs match
[../Audits/2026-11-30-experience-ui-assets-audit.pdf](../Audits/2026-11-30-experience-ui-assets-audit.pdf).

## Already covered before this pass

These were fixed by earlier work the same day:
- **UX-09, UX-10, UX-11:** Setup and tutorial sizes, and the Leave confirm.
- **UX-19:** plate clamping.
- **UI-08:** Setup choices kept in memory.
- **UI-09:** Setup layout.
- **UI-16:** hint clamping.
- **UI-17:** the Singleplayer screen, removed with Pass & Play.

## Main menu

| ID | Fix | Where |
|---|---|---|
| UX-13 | On the first PLAY, the tutorial offer comes **before** Match Setup. Start in Setup then plays straight away | `MainMenuView.PlayBots`, `MainMenuView.Setup.StartSetup` |
| UX-12 | The offer explains "You can replay it any time from Tutorial on the main menu". Skip became "Not now", which marks the tutorial done and opens Setup. A visible X, a tap outside or Back closes it without deciding | `MainMenuView.BuildTutorialPopup` |
| UX-20 | *(Removed on request, 2026-11-30: the Tutorial covers the rules, so the main menu has no How to Play. It stays in the in-match Menu and the "?" button.)* | `MainMenuView` |
| UX-16 | Online stop messages: "The online room was closed." (host), "Lost the connection to the host. Check your internet." (no internet), otherwise "The host left the match, or their connection dropped." | `OnlineSession.StoppedMessage` |
| UI-10 | PLAY is the only gold Primary. Multiplayer, Tutorial and How to Play are Secondary, and Quit is Ghost | `MainMenuView.BuildMain` |
| UI-11 | The profile and utilities block, the version label and the back buttons pin to the **screen's** safe-area corners, so they no longer float inside the 16:9 frame on 20:9 phones | `MainMenuView.PinToScreenCorner` (re-applied in `LateUpdate`) |
| UI-14 | One popup builder, `PopupKit.Create(...)`: shared scrim, tap-outside close, a panel that swallows clicks, one title style (30 pt, y 22), and an optional X. Quit, tutorial offer, Match Setup and profile use it | `Assets/Scripts/UI/PopupKit.cs` |
| UI-18 | Lobby seat cards: a seat-colour disc with the seat number replaces the white disc. Chips are 48 tall and the stepper arrows 48x48 | `MainMenuView.Lobby.cs` |
| UI-01 (follow-up) | Main-menu rows went from 50 to 56 px, and each row gets an invisible hit area of `Kit.MenuTouchMin` (74) so the gaps count as part of the button | `MainMenuView.Screens.AddMenuButton` (lead review) |

## Match

| ID | Fix | Where |
|---|---|---|
| UX-14 | The "Tutorial complete!" card ends with "More on Corruption, Phases and tiles: tap ? for How to Play." | `TutorialGuide` (`DoneAction`) |
| UX-15 | Online: a human seat that times out **2 turns in a row** goes to a bot through the existing `ReleaseSeat` / `SeatTakenRpc`, with the same banner. Any applied command resets the count. A released player's commands are refused | `MatchController` (`_timeoutStreak`, `TimeoutsBeforeBot`, `ApplyRemoteCommand`) |
| UX-17 | An empty draw pile shows a card-shaped well with a card-back outline and "Draw pile / Empty". The flat yellow placeholder back is restyled in UiKit colours. The ActionBar hint has a dark backing strip | `DrawPileView`, `ActionBar`, `MatchHudBuilder` |
| UX-18 | Touch: **long-press (0.4 s)** a hand card to see the big preview, including the "can't play because..." reason. Moving past the tap slop cancels it, so drags still work. A quick tap still pins the preview | `TableHandsView.UpdateTouch` |
| UX-20 | "How to Play" was already in the in-match Menu | `MatchOverlay` |
| UX-21 | After the tutorial, Play Again reads **"Play vs Bots"** and starts a bot match with the saved Match Setup choices | `MatchOverlay.UseSavedBotSetup` |
| UX-22 | In the last 10 s the End Turn button pulses red (colour only, at 1 Hz, with Reduce flashing on). There is a haptic tick at 5 s and every second after | `ActionBar.Update`, `MatchNarration.PlayTimerCues` |

No protocol change: still **13**. The UX-15 banner reuses "{Name} left. A bot plays their seat." Saying "is
away" instead would need a reason flag on the RPC and protocol 14.

## Visual system

| ID | Fix | Where |
|---|---|---|
| UI-12 | `Kit.SafeInsets(rect)` (cached; recomputed when the safe area, resolution or size changes) and `Kit.CreateSafeRoot`. `SafeHud` and `NamePlates` use it | `UiKit` |
| UI-13 | `Kit.Line` goes from 46413A to **6F675C** (1.70:1 up to 3.1:1 on Panel). The Corruption text colour goes from 8C4DB3 to **B57FD6** (3.14:1 up to 5.7:1). Icons and help scenes using Corruption get lighter too | `UiKit` |
| UI-15 | New **Reduce motion** setting (Settings, Accessibility; PlayerPrefs `reduceMotion`; `MotionStyle.ReduceMotion`). It turns off screen shake and hit-stop, stops the menu backdrop drift and embers, uses a plain fade for time-stop, and stops the floating-number pop | `MotionStyle`, `SettingsPanel`, `HitStop`, `MenuBackdrop`, `MenuAmbience`, `TimeStopEffect`, `FloatingNumbers` |
| UI-19 | `PixelArtFit` snaps to whole screen pixels per art pixel when that is within 15% of the exact fit. `Kit.PhoneHudScale` stays **1.15**: the canvas scale changes per device, so no constant can promise whole pixels, and other values would break text sized to the 26 px floor | `PixelArtFit` |
| AS-20 | Silkscreen and Playfair get a fallback chain: Inter (bundled `.ttf`), then TMP's LiberationSans SDF, so accents and symbols render. `Kit.Inter*` still return Silkscreen, and a comment now says so | `UiKit.LoadFonts` |

## Assets

| ID | Fix |
|---|---|
| AS-25 | `.gitignore` ignores `/UI-Exports/`, `/output/`, `/tmp/` |
| AS-06 | The three broken `CardArtLibrary` icons are cleared (CardView hides empty icons). New `SoulBind > Assets > Validate Library References`, which also runs before every build and warns about GUIDs with no file |
| AS-07 | 15 unused rock normal maps deleted (18.9 MB), each listed in `Docs/RemovedAssets.json` |
| AS-08 | Rock diffuse textures: Default type, mipmaps, trilinear (an `ImportRules` rule) |
| AS-09, AS-12 | Special tiles rebuilt from their 16x16 pixel grid to 256 px, losslessly, with Point filter. Element icons go from 9900 to 450 px (lossless, 150x150 grid). The studio logo goes from 2160 to 512 px. Sprite rects and pixels-per-unit were scaled so their world size is unchanged. Originals are backed up outside the repo |
| AS-11 | `judgement`, `the_lovers` and `the_magician` now match the other card fronts (trilinear, mipmaps, aniso 4), plus a folder rule |
| AS-16 | Already resolved by the reimport: 0 stub audio `.meta` files left |
| AS-10 | New tool `SoulBind > Assets > Convert Single-Sprite Multiples` (with a DRY RUN item). It converts about 39 one-sprite "Multiple" textures to Single and rewrites the 37 references in 5 files. **Not run yet** |
| AS-21 | The unused Montserrat fonts are deleted. Inter is kept because it is now the fallback font |

`ImportRules.Version` is now **3**.

## Not done here (needs a person)

- **AS-22, unreferenced files.** *(Later the same day: deleted, see [hud-trims.md](hud-trims.md).)* 98 files (3.6 MB), mostly 88 narrator clips in `Narrator/Normal` and
  `Narrator/Raspy`. Nothing was deleted. The list is in
  [../Audits/2026-11-30-unreferenced-assets.txt](../Audits/2026-11-30-unreferenced-assets.txt); decide which
  narrator lines are still wanted.
- **AS-18:** 43 placeholder sounds (`placeholder_*`) to replace before release.
- **AS-19:** empty art slots: 12 UiSkin slots plus 8 emotes, 4 in MapSkin, and 4 card sounds in SoundLibrary.
- **AS-26:** the 31 profile portraits are placeholders.
- **AS-27:** the severe idle-right frames still have the grey hood. The mirror workaround stays.
- **UX-16 (partly):** a client can't tell "host quit" from "host's connection dropped" without a new
  host-closing message (protocol 14).
- **UI-13 (partly):** no dark backings were added behind menu captions over the backdrop.
- **UI-12 (partly):** safe-area code still to move onto the shared helper:
  - `MainMenuView`
  - `MatchHud` (2 places)
  - `PhaseRotationView`
  - `DiscardPileView`
  - `TableHandsView`
  - `NetStatsView`

## To do in the Editor

1. Let Unity reimport (`ImportRules` version 3, plus the resized PNGs).
2. Save `SampleScene`, run **Convert Single-Sprite Multiples (DRY RUN)**, check the log, then run the real
   one.
3. Run **Validate Library References** once.

## Check in Play mode

- the tutorial offer, then Setup, on a fresh profile
- How to Play from the menu
- long-press inspect on a phone
- the End Turn pulse and haptics
- the draw pile well
- Reduce motion
- the special tiles and element icons
- the fallback font for "✓" (it may still show a box)
- the online two-timeout bot hand-off
