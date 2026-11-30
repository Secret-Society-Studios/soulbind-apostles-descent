# Fixes from game audit 2 (2026-11-29)

Source: `Docs/Audits/2026-11-29-game-audit-2.txt` (also `.pdf`). Built 2026-11-29; nothing is compiled or
play-tested yet.

## Done

| Audit | Change | Files |
|---|---|---|
| 1.1 | **Screen stays awake in matches.** `Screen.sleepTimeout = NeverSleep` in `Start`, back to `SystemSetting` in `OnDestroy`. | `MatchController.cs` |
| 1.1 | **Client resync after pause.** On `OnApplicationPause(false)` the client sends the existing `RequestSnapshotRpc` at once (flood limits still apply). | `NetworkMatch.cs` |
| 1.1 | **"Waiting for the host..."** The host's timer ping (~4 a second) is the heartbeat. After 5 s with no ping, clients show the notice in the hint line (`SetHostStalled`); it clears when pings return. | `NetworkMatch.cs`, `MatchController.cs` |
| 1.2 | **Sign-in race.** `SignInAsync` shares one in-flight task (`_signIn`), so Host pressed while the room list signs in no longer throws. Cleared in `finally` so a failure can retry; reset on SubsystemRegistration. | `OnlineSession.cs` |
| 2.6 | **SmartBot stacks its queue into attacks.** New `BotActionKind.QueueCard` (appended, so saved values don't shift): queue a card without resolving it, then attack so it joins. Added as a candidate only when an opponent is in reach and another ATK card is still affordable. The hint reads "queued X". | `BotAction.cs`, `SimpleBot.cs`, `SmartBot.cs`, `BalanceSimulator.cs`, `MatchController.cs`, tests in `SmartBotTests.cs` |
| 3.1 | **Menu text at the readable minimum.** `UiKit.MinText` / `UiKit.Readable(size)`: 17.5 design px on phones, 13.5 on desktop. The menu's 1280x720 frame draws 1.5x on the 1920x1080 canvas, so this is the HUD's 26 / 20 rule. About 60 labels raised; boxes grown and some copy shortened to fit (e.g. "Best streak" to "Best run"). | `UiKit.cs`, `MainMenuView*.cs`, `SettingsPanel.cs` |
| 3.2 | **Android Back / Esc on the menu.** One popup per press: portrait picker, quit popup, tutorial offer, profile; otherwise the screen's own back. On Main it asks "Quit SoulBind?". In Settings, Esc first cancels a pending key binding. | `MainMenuView.cs` (`UpdateBackKey`, `HandleBack`, `GoBackOneScreen`) |
| 3.3 | **Turn Queue button shows on/off.** Gold frame and icon while the queue is shown; slightly dimmed icon while hidden. | `TurnQueueView.cs` |
| 3.4 | **Seat number badge** (1 to 6, the Apostle Id, same as the turn queue) on each opponent's name plate, for colour-blind players. | `NamePlates.cs` |
| 4.1 | **Leaving counts as a loss.** `RecordAbandon()` records a loss once when you leave a live match vs bots or online (Leave Match, You are out > Leave, or app quit). Not for the tutorial, pass-and-play or a finished match; shares `_profileSaved` with the normal end record, so nothing counts twice. | `MatchController.Profile.cs`, `MatchOverlay.cs` |
| 4.2 | **"N cards staged" banner** at the start of your turn when pre-moved cards carried over. | `MatchOverlay.cs` |

## Not changed, by decision (user, 2026-11-29)

- **2.2 bomb cards (The World, The Emperor):** left as printed.
- **2.3 duel bonus for Justice / The Tower:** left; re-simulate after the bot change first.
- **2.1 match length:** not yet; playtest first.

## Already done / not needed

- **4.3 replayable tutorial:** the main menu already has a Tutorial button in the PLAY column.
- **2.4 seat 1 at 4 players:** the audit says watch, don't fix.
- **1.3 playtest pass:** for the user.

## Follow-ups done (second pass, 2026-11-29)

- **Staged-card fly-back:** returning a staged card reuses the hand's queue-return slide
  (`MatchController.PreMove.cs` `TryReturnPreMove(index, source)`, `TableHandsView.TrackQueueReturn`). The hand
  now finds the returned card by value (`LastIndexOf`), since a staged card goes back to its old place, not the
  end. No slide when the return has no source row.
- **Telemetry text** (`MatchHud.Telemetry.cs`): all labels 26 phone / 20 desktop, panel 1500 wide. Note:
  `BuildTelemetry` has no caller, so this panel looks like dead code.
- **Seat badge on your own panel** (`ApostleHudArt.CreateSeatBadge`, `showSeat` from `ApostlePanelView`),
  top-left corner of the expanded panel, same look as the name plates. Not on the compact view.
- **Quit-as-loss survives a swipe-away:** `PlayerProfile.MarkMatchInProgress` writes a PlayerPrefs flag
  (`SoulBind.MatchInProgress`, once per match) while a counted match is live; `RecordMatch` clears it;
  `MainMenuView.Start` calls `RecoverAbandonedMatch`, which records the loss once on the next launch. A host
  drop or lost connection (`OnlineSession.OnNetworkStopped`) clears the flag and records nothing: not the
  player's fault. A recovered loss keeps no card-use or combo counts.

## Limits and follow-ups

- A backgrounded **host** still freezes the match: Android suspends the app. Clients now see why.
- Menu text widths were estimated, not measured. Check the Lobby, Online and Profile screens at 1280x720
  and on a phone.
- **Re-run SoulBind > Balance Simulation** after the SmartBot change; the earlier numbers predate it.
- Run the EditMode tests: new `SmartBotTests` cases (queue joins attack, queue refused while engaged, bot
  stacks a lethal queue, full SmartBot matches at 2/4/6 players). The lethal-stack test is the most likely
  to need a tweak.
