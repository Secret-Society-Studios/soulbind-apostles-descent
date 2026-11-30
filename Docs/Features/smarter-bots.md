# Smarter bots (2026-11-29)

## What it does

`SmartBot` (the bot every bot seat uses; `MatchController` creates it when `smartBots` is on, the default)
plays much better. All changes are in `Assets/Scripts/Core/SmartBot.cs`; no rules changed. This builds on
the same day's "queue joins the attack" change (audit 2-6), which is kept.

## What was wrong, and the fix

Found by instrumented bot-vs-bot runs, then each fix kept only if it clearly won.

1. **Bots shied away from Awakening.** Being Awakened was worth `800 - 120 per tile` to the Ascension tile,
   so almost nothing when the tile was far, and the Awakening was usually lost before the next turn.
   **Fix:** `AwakenedValue` 800 to 4000.
2. **Crowding.** The bot only looked at the nearest opponent, but one Strike hits every adjacent Apostle.
   **Fix:** `ExposureCost` 10 per opponent within 4 tiles, scaled by closeness. The chase weight is split into
   `ChaseDuel` and `ChaseGroup` (both 4).
3. **A step away could never win.** After a step, the bot's turn-finishing logic walked straight back.
   **Fix:** every Move candidate is also scored as "move, then end the turn"; the better score counts.
4. **No pull toward an Awakened rival.** **Fix:** `HuntAwoken` 40 per tile toward an Awakened rival (or the
   Ascension tile if the bot can get there first). Neutral in win rate; there for believable behaviour.

Checked and not a problem: going over the 7-card hand (0.1-2% of turns, already priced in), unspent
Capacity (mostly cards deliberately kept), tile and Corruption weights (flat when swept).

## Results

New bot's share of decisive wins against the old SmartBot, half the seats each, rotated, 4000 matches per
player count (fair = 50%):

| Seed set | 2 players | 4 players | 6 players |
|---|---|---|---|
| 101 | 77.5% | 88.9% | 92.3% |
| 202 | 79.0% | 89.6% | 91.5% |

- One new bot against old bots: 78.6% (2p), 68.1% (4p, fair 25%), 56.8% (6p, fair 16.7%).
- Against SimpleBot: 91.7 / 96.5 / 98.2%.
- No refused actions and no stalled matches in any run.
- Cost: about 0.02 to 0.06 ms per decision (old: 0.016 to 0.045), far under budget for phones.
- 566 EditMode tests pass (run outside Unity with .NET 10; re-checked by the reviewer). New tests in
  `SmartBotTests.cs`: Awakened bot heads to the Ascension tile; a bot with nothing to attack with leaves a
  crowd; a bot closes in on an Awakened rival; at least 10 of 12 seeded duels reach an Awakening.

## Side effects (important)

- **Matches are shorter** with all-new bots: about 13.8 / 29.2 / 36.0 rounds (was about 22 / 33 / 39), and
  about 95% now end by Ascension because bots race for it. This touches audit 2.1 (match length), which the
  user had chosen to leave for now; it is a side effect of better play, not a rule change.
- **Bots are much harder for people.** If playtests show bots are too strong or Phase 1 feels like a rush to
  20 Souls, lower `AwakenedValue` (1500 gave nearly the same results in tests) or add a difficulty setting.
- **Balance numbers move.** Card win-lift figures in the audit were measured with the old bot. Re-run
  SoulBind > Balance Simulation.

## How it was measured

A throwaway .NET harness (not in the repo) compiled `Assets/Scripts/Core` directly, with a frozen copy of
the old SmartBot and SimpleBot as baselines, and ran seat-rotated head-to-head matches on two seed sets. A
second project ran the EditMode tests with NUnit. It lived in the session scratchpad; ask to have it added
to the repo (e.g. `Tools/BotLab`) if it should be kept.
