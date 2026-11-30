# HUD trims and unused-file clean-up (2026-11-30)

The user asked, from Play-mode screenshots, for three things to be removed and for the unused files to be
deleted.

## Removed from the match screen

| What | Where it was | Now |
|---|---|---|
| The empty-looking starting-tile panel at the top ("Choose your ground" / "{Name} is choosing", with the 30 s pick countdown) | `MatchOverlay.RefreshGuide`, `ShowGuideCountdown` | Not shown while tiles are picked. The highlighted edge tiles, and the narrator's "choose your ground" line on your own pick, carry it. The panel is still used for the online "waiting for the host" message |
| The hint line with its dark strip ("Apostle 4 is choosing a starting tile...", "Drag a card onto the play queue...") | `ActionBar` (`hintText`, `HintBacking`) | The scene's hint text is hidden for good and the strip is gone. `MatchController.Hint` still exists; it feeds the online waiting panel |
| The setup line "vs 3 bots · Normal · 45 s turns" | `MatchOverlay` (in-match Menu panel and result card subtitle, `SetupLine()`) | Removed from both |

What this reverses:
- **UX-03:** the setup line from [audit-3-fixes.md](audit-3-fixes.md).
- **UX-17:** the hint strip from [audit-3-medium-fixes.md](audit-3-medium-fixes.md).
- **UX-02:** the visible pick countdown. The 30 s pick limit and its "Time's up: a tile was picked for you."
  banner still work. Only the countdown text is gone.
- **UX-01:** the wording fix still lives in `MatchController.Hint`, but the line is no longer shown.

## Main menu

"How to Play" was removed from the main menu (added earlier the same day for UX-20) because the Tutorial
covers the rules. The help popup still opens from the in-match Menu and the "?" button.

## Playtest fixes (later the same day)

- **The Awakening message is plain gold text again.** The dark plate and thick outline added for audit
  UI-06 made the pixel font look like dark smudges and covered the board and plates. The time-stop
  brightness cap is what keeps it readable now. (`MatchHud`)
- **Name plates no longer block the board.** Plates are buttons so a combo target can be picked from them,
  but they took every tap, so on phones a plate over a tile made that tile untappable (it made the tutorial
  hard). They now take taps only while a combo target is being chosen. (`NamePlates`)
- **Tutorial arrows point at their target again.** The arrow was anchored to the bottom edge of the hint
  layer while the ring and callout used its centre, so every arrow sat about half a screen below its target
  (a bug since the hints were first built). It now uses the centre too. (`TutorialHints`)

## Unused files deleted

The 97 files on [../Audits/2026-11-30-unreferenced-assets.txt](../Audits/2026-11-30-unreferenced-assets.txt)
were deleted with their `.meta` files: 194 files, 3.7 MB. That covers:
- 88 unused narrator takes in `Narrator/Normal` and `Narrator/Raspy` (the 13 the library uses stay)
- the two online placeholder takes (their empty `online` folders went too)
- `placeholder_main_menu.wav`
- the old `menu-bg.png`, `menu_button.png` and `menu_panel.png`
- two blank severe-corruption frames
- `CardVisual.prefab`

Each file is listed with its size and SHA-256 in `Docs/RemovedAssets.json`, and git still has them.

`Assets/DefaultNetworkPrefabs.asset` was kept on purpose. Netcode for GameObjects creates and expects it, so
deleting it would only make Netcode generate it again.

Checks done before deleting:
- no remaining scene, prefab, material or asset references any deleted GUID
- no script loads them by name
- the narrator rebuild tool skips the online placeholder rows before it loads any file

## Status

Everything compiles outside Unity. Not yet seen in Play mode.
