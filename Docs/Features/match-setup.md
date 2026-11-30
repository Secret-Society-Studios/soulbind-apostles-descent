# Match Setup: bot count, difficulty, turn timer (2026-11-30)

## What it does

PLAY on the main menu no longer starts a bot match at once. It opens a **Match Setup** popup:

- **Bots**: 1 to 5 (you plus the bots fill 2 to 6 seats). Default 3.
- **Difficulty**: Easy / Normal / Hard. Default Normal.
- **Turn timer**: 30s / 45s / 60s / No timer. Default 45s.
- **Cancel** (or tap outside, or the Android Back key) closes it. **Start** plays.

The last choices are saved in PlayerPrefs (`setupBots`, `setupDifficulty`, `setupTurnSeconds`, where
0 = no timer). Bad stored values fall back to the defaults. The first-time tutorial offer still appears,
now after Start; Skip starts the match with the chosen setup, Cancel goes back to the setup popup.

## Files

| File | Holds |
|---|---|
| `Assets/Scripts/Core/BotDifficulty.cs` | `Easy`, `Normal`, `Hard` |
| `Assets/Scripts/Core/BotFactory.cs` | Difficulty to bot brain |
| `Assets/Scripts/Core/MixedBot.cs` | The Normal bot |
| `Assets/Tests/EditMode/BotDifficultyTests.cs` | Factory, MixedBot extremes, seed repeatability, Normal matches finish cleanly |
| `Assets/Scripts/Managers/MatchSettings.cs` | `Difficulty`, `TurnSeconds`, 5-argument `Set` |
| `Assets/Scripts/Managers/MatchController.cs` | Uses those for the turn timer and the bot |
| `Assets/Scripts/UI/MainMenuView.Setup.cs` | The popup |
| `MainMenuView.cs`, `MainMenuView.Portrait.cs` | PLAY opens the popup; Back key closes it |

## Decisions and why

- **Easy = SimpleBot, Hard = SmartBot.** These already exist and are far apart (SmartBot wins 92 to 98%
  against SimpleBot, see [smarter-bots.md](smarter-bots.md)). Hard is exactly what every bot played before,
  so nobody who liked the old challenge loses it.
- **Normal = MixedBot(0.5)**: each turn, a coin flip picks SmartBot or SimpleBot for the whole turn. Per turn,
  not per action, because SmartBot keeps a plan between the steps of a turn ("one card, then Strike"), and
  switching mid-turn would break it. This gives a bot that is sometimes sharp and sometimes careless, without
  writing a third bot or touching SmartBot's tuned weights.
- **Timer choices 30/45/60/off are offline only.** Online keeps the lobby's own 30/40/60 picker, so no
  network change and no `ProtocolVersion` bump. The tutorial still has no timer.
- **A popup, not the old Singleplayer screen.** That screen is no longer reachable from the main menu (PLAY
  went straight to a match); a popup keeps PLAY one tap away from a match. The Singleplayer screen was left
  as is.
- **Defaults when the match scene starts without the menu** (Play in the Editor): the Inspector's
  `smartBots`, `useTurnTimer` and `turnSeconds` still apply. The old 3-argument `MatchSettings.Set` means
  Hard + 45 s.

## Layout (panel-local, panel 640x450 at 320,135 on the 1280x720 frame)

Title y 28. Bots label y 96, stepper at x 448, summary line ("You and 3 bots · 4 Apostles") y 138.
Difficulty buttons y 190, 116 wide at x 236/360/484. Timer buttons y 270: 78 wide at x 236/322/408, "No
timer" 106 wide at x 494. All rows end at x 600, the 40 px margin. Cancel (40, 364) and Start (330, 364),
270x56.

## How to tune

- Normal's strength: the `0.5` in `BotFactory.Create` (share of turns SmartBot plays).
- Defaults: `DefaultBots`, `DefaultTurnSeconds` and the Normal default in `MainMenuView.Setup.cs`.

## Status and limits

- 594 EditMode tests pass, run outside Unity with `dotnet test`. Unity recompiled with no errors.
- The popup has not been seen in Play mode or on a phone yet. The builder's "No timer" button went 2 px
  past the panel; the review moved the timer row to end at x 600.
- How hard Normal feels against people is untested. It was only checked for clean finishes, not win rates.
