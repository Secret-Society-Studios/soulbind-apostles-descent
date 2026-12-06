# Audit 3 fixes: Low findings (2026-11-30)

The last pass on [../Audits/2026-11-30-experience-ui-assets-audit.pdf](../Audits/2026-11-30-experience-ui-assets-audit.pdf),
after [audit-3-fixes.md](audit-3-fixes.md) (Critical and High) and
[audit-3-medium-fixes.md](audit-3-medium-fixes.md).

## Already handled earlier the same day

- **UI-20:** one phone HUD scale.
- **UI-25:** unused fonts. Montserrat was deleted; Inter is now the fallback font.
- **UI-27:** the hint line was removed.
- **UI-30:** the tutorial offer comes before Setup.
- **UX-28:** touch wording.
- **UX-32:** friendly online errors.
- **AS-21:** fonts.
- **AS-29:** no change needed.

## Menu and settings

| ID | Fix | Where |
|---|---|---|
| UX-23 | Colour vision reads "Off / Red-weak (protanopia) / Green-weak (deuteranopia) / Blue-weak (tritanopia)". "Connection stats" only appears in debug builds or while online (decided when the panel is built) | `SettingsPanel` |
| UX-24 | First-time Setup defaults to **1 bot**, with a caption: Short match (1 bot), Medium (2 to 3), Long (4 to 5) | `MainMenuView.Setup` (`DefaultBots = 1`) |
| UX-25 | Difficulty caption: Easy "Bots play simply. Good for learning." Normal "Bots mix careful and careless turns." Hard "Bots plan every turn." | `MainMenuView.Setup` |
| UX-26 | The button says **Start Match** | `MainMenuView.Setup` |
| UX-30 | Hosts publish a public session property `protocol` = `BuildInfo.ProtocolVersion`. In the room list a mismatched (or old, property-less) room is greyed, disabled and labelled "Different version". Joining refuses it with "This room uses a different game version. Get the latest APK." A join by code can only check after joining, so it joins, checks and leaves | `OnlineSession`, `MainMenuView.Online` |
| UX-31 | New **Game speed** setting (Controls tab): Normal, Fast or Fastest, saved as PlayerPrefs `gameSpeed`. `MotionStyle.BotDelayScale` (1, 0.6, 0.35) shortens bot pauses, and `MotionStyle.GameSpeedAnim` (1, 1.25, 1.5) speeds up animation through `MotionStyle.Speed` | `MotionStyle`, `SettingsPanel`, `MatchController` (`BotActionDelay`, `BotTurnStartDelay`) |
| UX-33 | ~~No Quit button on phones~~ **Reverted the same day at the user's request:** Quit is back on phones too. Back still asks to quit as well | `MainMenuView.BuildMain` |
| UI-21 | Version labels are readable: Muted at a readable size, on the main menu and in the in-match Menu | `MainMenuView`, `MatchOverlay` |
| UI-22 | On/off settings are switches: a 64x32 pill with a knob, gold when on. Slider thumbs are 36 px with a 56 px invisible hit strip | `SettingsPanel`, `UiKit` (`SwitchOff`, `SwitchKnobOff`) |
| UI-24 | No hover or selected tint on touch, because they stuck after a tap. Disabled buttons fade to alpha 0.4 and go grey (`DisabledLook`, `DisabledTint`) | `UiKit` |
| UI-29 | Every PopupKit popup uses the bevelled menu frame art | `PopupKit` |

The Match Setup panel is now 640x526 at (320, 97). Inside the panel:

| Row | y |
|---|---|
| Bots | 76 |
| Summary | 148 |
| Length caption | 180 |
| Difficulty | 214 |
| Difficulty caption | 290 |
| Turn timer | 326 |
| Buttons | 422 |

## Match screen

| ID | Fix | Where |
|---|---|---|
| UX-27 | The never-created `TurnTimerView` and `ComboTracker` are deleted, and listed in `Docs/RemovedAssets.json` | n/a |
| UX-29 | On phones, the camera lifts the board while starting tiles are picked, so the bottom tiles clear the piles (`DraftLiftShare` 0.18, a first guess to tune) | `MatchCamera.FramedFocus` |
| UI-23 | When the turn queue is shown, the Turn Queue button gets a gold ring and a gold bar along its bottom | `TurnQueueView` |
| UI-26 | End Turn glows gold when nothing useful is left: nothing queued, Capacity below the move cost, and no card affordable. Pure rule in **`Core/TurnAdvice.cs`**, with 5 tests. The red last-10-seconds pulse wins | `TurnAdvice`, `ActionBar.ShouldSuggestEndTurn` |
| UI-28 | The result-card standings have a left-aligned name column plus fixed right-aligned Status and Souls columns | `MatchOverlay.ResultCard` |

## Assets and docs

| ID | Fix |
|---|---|
| AS-13 | App icons have mipmaps off (`ImportRules`, which is now **version 4**) |
| AS-14 | The Spawn frames are painted glow, so they get Android ASTC 6x6 (Max 1024). The aura, death and clock strips are real pixel art and stay uncompressed (reason in TechPlan) |
| AS-15 | `Docs/TechPlan.md` says NPOT textures are fine with ASTC and lists the groups |
| AS-23 | **Narrator folders:** one per voice, `Audio/Narrator/Normal` and `Audio/Narrator/Raspy` (they were `normal 1` / `raspy 1` plus older `Normal` / `Raspy`). The 23 older clips the library still uses moved to `legacy/` inside them. The empty `Audio/SFX/normal` and `raspy` stubs are deleted. `NarratorLibraryTools` maps voice to folder explicitly. GUIDs are unchanged |
| AS-24 | New `SoulBind > Audio > Validate Narrator Library` (`NarratorLibraryValidator.cs`). Offline result: every CSV row and library reference resolves, but **5 lines have no clip in either voice**: `TimeLow`, `YouAreCorrupted`, `PhaseTwo`, `PhaseThree`, `FinalPhase` |
| AS-28 | Severe-corruption frames renamed with their `.meta` files (GUIDs kept). Folders are `attack_left`, `attack_right`, `damaged_left`, `walk_down`, `walk_left`, `walk_right`, `walk_up`, `idle_left`, `idle_right`. Files are `severe_<clip>_NN.png` (the old names had `10+corr_`, spaces and mixed prefixes) |
| AS-30 | `Docs/AssetSlots.md` was rewritten from the real library fields: Shield, Awakened, WorldClock, TimeStop, Buff, Debuff and SoulPick slots were added, plus a Cards section. `Docs/AssetInventory.txt` was regenerated |

## Status and checks

- All scripts compile outside Unity, with Editor tools included.
- **599 EditMode tests pass**, including the 5 new `TurnAdviceTests`.
- Every library reference resolves after the moves and renames.
- Nothing has been seen in Play mode yet.

**In the Editor:**
- Let it reimport (`ImportRules` v4, plus the folder moves).
- Run **Validate Narrator Library**.

**Decide:**
- Should the 5 narrator lines with no clip stay silent, or be recorded?
- Is the spawn-pick camera lift (0.18) right on a phone?
- Is Game speed best on the Controls tab?

**Check in Play mode:**
- Setup captions and the 1-bot default on a fresh profile
- the switches and sliders
- the gold End Turn
- the Turn Queue ring
- result-card columns
- the "Different version" room tag between builds with different protocol versions
