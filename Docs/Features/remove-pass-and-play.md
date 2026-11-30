# Pass & Play removed (2026-11-30)

## What changed

Pass & Play (hot-seat: several people sharing one device, with the screen following whose turn it is) is
gone completely. Every seat that is not a person is now always played by a bot. "Bots off" is no longer a
state the game can reach.

The user decided this the same day Pass & Play had been brought back as a Mode row in Match Setup (audit 3,
UX-04). See [audit-3-fixes.md](audit-3-fixes.md).

## What was removed

| Where | Removed |
|---|---|
| `MainMenuView.Setup.cs` | The Mode row ("vs Bots" / "Pass & Play"), the Players count, and the `setupMode` / `setupPlayers` prefs |
| `MainMenuView.cs`, `.Screens.cs`, `.Lobby.cs` | The unreachable Singleplayer screen (`Screen.Singleplayer`, `BuildSingleplayer`), `PassAndPlay()`, `Play(bool)`, `ChangePlayers` / `ShowPlayers` and their labels |
| `MatchSettings.cs` | `BotsPlayOthers` and the `botsPlayOthers` parameters. The overloads are now `Set(playerCount, chooseSpawns)` and `Set(playerCount, chooseSpawns, difficulty, turnSeconds)` |
| `MatchController` (+ `.PreMove`, `.Profile`) | The `botsPlayOthers` Inspector field, `BotsPlayOthers`, `DevSetBots`, `_lastViewerId`, and every hot-seat branch. `ViewerId` is simply `localApostleId`. Profile and pre-move checks now depend only on `IsTutorial` |
| `DevTurnHud.cs` | The "Bots: ON/OFF (hot-seat)" button. "You: Apostle N (switch)" stays |
| `MatchOverlay.cs`, `MatchHud.cs` | The `BotsPlayOthers` checks (result wording, spawn guide, setup line) and the hot-seat comments |
| `TableHandsView.cs` | Nothing removed. The "turn the table" rebuild also serves the developer seat switch, so only its comment changed |

## Match Setup layout now

The panel is 640x476 at (320, 122), centred on the 720 frame. Inside the panel:

| Row | y |
|---|---|
| Title | 20 |
| Bots label | 76 (stepper at 424, 82) |
| Summary line | 148 |
| Difficulty | 192 |
| Turn timer | 276 |
| Cancel, Start | 372 (270x72 each) |

Every row ends at x 600, and the rows and buttons are 72 px tall.

## Decisions and why

- **The developer toggle went too.** "Totally" was taken to include the Inspector and `DevTurnHud`
  hot-seat switch, because that switch was the same code path. To test another seat, use the developer
  panel's "You: Apostle N (switch)".
- **The scene was not edited.** `SampleScene.unity` may still hold a `botsPlayOthers` value on
  MatchController. Unity ignores serialized fields that no longer exist, and the value goes away the next
  time the scene is saved.
- **Old PlayerPrefs keys were left alone.** Stale `setupMode` / `setupPlayers` keys are harmless and
  never read.

## Status

All scripts, Editor included, compile outside Unity, and Unity's log shows no script errors. Not yet tried
in Play mode. Things to check:
- Match Setup layout
- a bot match from PLAY
- the developer seat switch
