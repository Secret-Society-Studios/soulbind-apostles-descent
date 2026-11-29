# Main menu PLAY button (and the removed Con mode)

## What it does

The main menu's first button is a large **PLAY** (420 x 70, label 32 pt, Primary/ember style). It starts a
4-player match against bots right away, using the same quick-start as before (`PlayBots`, `defaultPlayers`).
The first-play tutorial offer still appears. Below it: Multiplayer (y 80), Tutorial (y 140) and Quit (y 200),
each 50 px tall with 10 px gaps. The column is at (56, 314).

## Files

- `Assets/Scripts/UI/MainMenuView.cs`: `BuildMain` (PLAY replaces Singleplayer).
- `Assets/Scripts/UI/MainMenuView.Screens.cs`: `PlayButtonHeight = MenuButtonHeight * 1.4`, and
  `AddMenuButton` has an optional `top` offset.

## History and decisions

- **For the convention, a Con mode (kiosk) was built and then removed** at the user's request (2026-11-28). It had:
  - a Settings switch, one big PLAY button with Quit hidden, and a return to the menu after 120 s idle or 12 s
    after a match;
  - an **attract mode**: a bots-only demo after 30 s of menu idle, with TAP TO PLAY.

  All of that code is gone (`ConMode.cs`, `MainMenuView.Kiosk.cs`, the demo checks in `MatchController`,
  `MatchHud`, `MatchOverlay`, the profile skip and the Settings row). The game behaves as before, except for the
  menu.
- **The PLAY button was kept** as the permanent main call to action: one obvious way in, which also suits the
  convention.
- **The Singleplayer setup screen is no longer reachable** from the menu: PLAY goes straight in with the default
  player count. Its code (`Screen.Singleplayer`) is still in place, if a "custom game" entry is wanted later.
