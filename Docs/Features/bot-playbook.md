# Bot playbook: how a strong player wins (2026-11-30)

## What it is

How I would play SoulBind to win, written as instructions for `SmartBot`. Each tactic comes from the real
rules in `Assets/Scripts/Core` (quoted below), not from guesses. Each one is built as its own switch in
`SmartBot.cs`, measured bot-vs-bot against the previous SmartBot, and kept only if it wins more. The results
table at the end says which ones made it.

Builds on [smarter-bots.md](smarter-bots.md) (rush Awakening, avoid crowds, hunt the Awakened).

## Rules that decide the strategy

- **A Strike splits its ATK evenly between every adjacent Apostle** (`Match.ResolveStrike`, `Combat.GetShare`).
  Each target's DEF absorbs its own share first.
- **A Soul is stolen per target whose DEF breaks, always exactly 1,** however big the hit
  (`Combat.ResolveHit`). Damage beyond breaking DEF buys Vessel damage, not Souls.
- **Breaking any DEF costs the attacker +1 Corruption, once per Strike.** At 5 Corruption you are
  Soullocked: no Soul gains at all, and you take 2 damage each turn (4 at 10+).
- **Souls stop at 20.** The Awakened Apostle has no spare Soul, so a single broken DEF ends the Awakening.
- **The Ascension tile is placed on the farthest free tile** from where you Awaken (`AscensionTracker`).
  Expect a run of several turns at 2 Capacity per step.
- **DEF (shield) lasts until the start of your own next turn.** DEF played now protects you through every
  opponent's turn.
- **You can still walk after a Strike.** Only cards are locked once Disengaged (`Match.Move` refuses only
  while Engaged). SimpleBot ends the turn after striking, so bots never use this.
- **Ending a turn above 7 cards adds +1 Corruption.** You draw 1 at the end of your turn, plus 1 per
  High Priestess.

## The playbook

1. **Hit and run.** Walk in, attack, Strike, then spend the Capacity you have left stepping away, out of
   the victim's reach for its next turn. Plan the turn as: steps in + cards + steps out.
2. **Fight one at a time.** Don't Strike with two Apostles next to you, unless your ATK breaks every
   target's DEF. Then it is a bonus: 1 Soul from each.
3. **Cheap hits for Souls, big hits for kills.** Against a target with 0 to 2 DEF, the Magician (1 Capacity,
   2 ATK) steals the same 1 Soul as the Sun does. Keep the big ATK cards for a kill, a Death execute or the
   Awakened rival.
4. **Watch your Corruption.** Never make a Soul-stealing Strike at 4 Corruption: it Soullocks you. Cleanse
   first with the Empress, Strength (doubled with a second cleansing card), the Fool, the Sun, the Celeste
   combo or a Purify tile.
5. **Soullock the leader.** Justice (+2 to every opponent), the Devil (+3) and the Nocturne combo can push
   the opponent closest to 20 Souls up to 5 Corruption. A Soullocked rival can't gain Souls, so it can't
   Awaken.
6. **Pick the moment to Awaken.** Hold at 17 to 19 Souls. Take the last Soul (a Soul tile or a Strike) only
   when no opponent can reach you next round, and only after playing or queuing your DEF that turn.
   Holding the World, the Hermit or the Tower makes it even better.
7. **The Ascension run.** Each turn, walk toward the tile as far as you can while keeping enough Capacity
   for the best DEF card in hand. Avoid tiles next to opponents. The World gives you two turns in a row.
   The Tower cuts every opponent's reach by one step. The Hermit adds 2 Capacity, which is one more step.
8. **Stop the Awakened rival.** Any DEF break ends the Awakening, so a cheap attack that beats its DEF is
   enough. If you can reach the Ascension tile first, wait next to it.
9. **Shield up when exposed.** If you end the turn within an opponent's reach, spend the Capacity left on
   DEF (the Moon also gives an attacker who fails +2 Corruption).
10. **Hand hygiene.** End the turn holding at most 6 cards (5 with a High Priestess played): dump a cheap
    card rather than take Corruption.
11. **Set up the big turns.** Raise a target's Corruption above yours before the Emperor resolves, since it
    doubles that share. Death executes an opponent under 10 Vessel when its DEF breaks.
12. **Free value.** Take a Soul tile (+3, three Strikes' worth) whenever it is safe, and a Heal tile when
    hurt and no threat is near.

**Reach.** An opponent's reach next turn is (its Capacity next turn − 1) / 2 steps, plus 1 for being
adjacent. The bot can't see hands, so it assumes the cheapest attack (1 Capacity). It counts the phase
Capacity (8, 12, 15), the Tower and the Hermit. This was meant to replace the fixed `ExposureRadius = 4`, which
is right for Phase 1 only. **It was tried and dropped** (see Results): the fixed radius wins as much or more.

**Fair play.** The bot never reads another Apostle's hand or the draw pile. The one-turn look-ahead copies
the whole match, but only plays to the end of the bot's own turn.

## Results

Measured with a throwaway .NET harness that compiles `Assets/Scripts/Core` directly (not in the repo). The
baseline is a frozen copy of the SmartBot from before this work. Every figure is the new bot's share of
decisive wins, half the seats each, seats rotated, 2000 matches per player count per seed set (fair = 50%,
about plus or minus 2). No tactic caused a refused action or a stalled match.

### Per tactic, on its own against the baseline (seed set 101 / 202)

| Tactic | 2 players | 4 players | 6 players | Verdict |
|---|---|---|---|---|
| Control (every tactic off) | 49.8 / 51.1 | 50.1 / 50.3 | 50.6 / 51.2 | fair, so the lab is sound |
| 1. Hit and run (walk out after the Strike) | 60.8 / 60.4 | 71.0 / 72.1 | 70.0 / 72.3 | **kept** |
| 3. One-card Strike (on top of hit and run) | 71.9 / 72.7 | 80.1 / 79.5 | 76.6 / 76.7 | **kept** (needs the walk out) |
| 6, 7. Awakened: risk of being reached, DEF held | 50.7 / 52.4 | 58.5 / 59.5 | 59.7 / 60.4 | **kept** |
| 2. Reach-based exposure (phase Capacity, Tower, Hermit) | 60.0 / 58.4 | 61.5 / 59.3 | 52.6 / 54.3 | **dropped** (see below) |
| 4. Corruption budget (own-attack Soullock penalty, extra cost from 3 Corruption) | 46.0 / 46.7 | 50.9 / 49.4 | 55.3 / 52.8 | dropped |
| 5. Soullock the leader (value Corruption on the rival near 20 Souls) | 49.5 / 50.9 | 50.9 / 51.0 | 51.4 / 54.5 | dropped |
| 9. Shield up when exposed (DEF cuts the crowding cost) | 46.9 / 48.8 | 47.9 / 50.4 | 45.6 / 47.4 | dropped (worse) |
| Strike splitting penalty (playbook 2) | 49.8 / 51.1 | 51.1 / 48.9 | 49.8 / 50.9 | dropped (no effect) |
| Phase direction (weak rival acts next) | 51.1 (202) | 49.2 (202) | 49.6 (202) | dropped (no effect) |

Notes on what was dropped and why:

- **Reach-based exposure** beats the baseline on its own, but only because it helps the old bot see danger in a
  rough way. Once hit and run is in, the fixed radius of 4 does as well or better: the final bot scores
  74.7 / 88.1 / 88.8 with the fixed radius and 76.5 / 88.2 / 83.4 with real reach (seed set 202, 4000 matches).
  In Phases 2 and up the reach is 6 to 8 tiles, which covers most of the board, so the bot fears everyone
  equally and stops choosing between them. A version that caps the reach at 4 (so only the Tower and Hermit
  could shrink it) tied with the fixed radius, so there was nothing to keep. The bot does not read the Tower or
  Hermit effects.
- **Corruption budget.** The bot already pays 25 per Corruption and 400 for a Soullock in its look-ahead, so
  it already avoids locking itself with its own attack. Extra penalties changed nothing at 4 players and hurt at
  2. Hand hygiene is in the same position: the look-ahead plays to the end of the turn, so the draw and the
  over-7 Corruption are already in the score. Not changed.
- **Soullock the leader.** Valuing Corruption on a rival near 20 Souls (which favours Justice, Devil and the
  Nocturne combo) made the bot win no more. On top of the full bot it lost 3 to 12 points.
- **Shield up when exposed.** Cutting the crowding cost when holding DEF made the bot hold DEF instead of
  attacking. It lost 3 to 15 points.
- **Reserved Capacity versions** (try each attack with 2 or 4 Capacity kept back) were measured with the other
  tactics on. They added nothing over the one-card Strike, so only the one-card Strike was kept. The walk out
  itself is the part that wins.

### What changed in the playbook text

- Tactic 2 (fight one at a time) and tactic 3 (cheap hits) became one habit: the bot tries each attack as the
  full attack and as one card, and the look-ahead picks. A split penalty on its own did nothing.
- Tactics 6 and 7 (Awakening timing, the Ascension run) became one weight: while Awakened, each opponent within
  4 tiles costs 800, and holding 6 DEF takes that cost away (linearly). Plus 40 per DEF point held while Awakened.
  So a bot at 17 to 19 Souls prefers a turn in which it can raise DEF, and an Awakened bot plays DEF before it
  walks. Values 400 to 1200 and a DEF of 4 to 6 all gave the same result within noise. The World, the Tower and
  the Hermit have no value of their own: the look-ahead already plays the second turn of a World, and the
  Tower and Hermit show only in the cards they spend.
- Tactic 8 (stop the Awakened rival) is untouched (SimpleBot rules, from the earlier work).

### Final combined bot against the baseline (4000 matches per player count)

| Seed set | 2 players | 4 players | 6 players |
|---|---|---|---|
| 101 | 74.8% | 88.7% | 87.8% |
| 202 | 75.7% | 87.6% | 88.2% |

(95% range about plus or minus 1.4 points at 2 players, 1.0 at 4 and 6.)

- One new bot against all-baseline seats (seed set 101 / 202): 74.8 / 75.7% (2p, fair 50%), 72.4 / 72.4%
  (4p, fair 25%), 53.2 / 53.5% (6p, fair 16.7%).
- Against SimpleBot, half the seats each: 97.2% (2p), 99.8% (4p), 100.0% (6p). One new bot against all-SimpleBot
  seats: 97.2 / 96.8 / 92.0%.
- A game with every seat the new bot splits evenly between the two halves (50.4 / 50.9 / 48.1%), so the lab is fair.

### Side effects

- **Matches are shorter again.** All-new bots: 12.4 / 19.9 / 26.7 rounds at 2 / 4 / 6 players (the baseline:
  14.0 / 28.8 / 36.1). Almost every match (98.9% at 2 players, 99.9% at 4 and 6) ends by Ascension, and last
  Apostle standing is now very rare. That touches the match length question (audit 2.1); it is a side effect of
  better play, not a rule change.
- **Harder for people.** The bot hits and walks out of reach, so it is hard to catch and punish. If playtests
  say it is too hard, the quickest dial is the walk out (`TryRetreatStep` always false), which alone is worth
  about 10 to 15 points against the baseline.
- **Cost.** 0.048 / 0.033 / 0.040 ms per decision at 2 / 4 / 6 players (the baseline: 0.029 / 0.019 / 0.021).
  Well under the 0.3 ms budget for phones.
- **Balance numbers move again.** Card win-lift figures need a new run of SoulBind > Balance Simulation, as the
  one-card Strike changes which cards the bots play.
- 588 EditMode tests pass outside Unity (.NET 10). New tests in `SmartBotTests.cs`: the bot walks away after a
  Strike; while Disengaged it only walks or ends the turn, without refusals and without changing the match; against
  an undefended victim it strikes with one card (Lovers) and keeps the Magician; an Awakened bot in reach plays
  its DEF. Three of them fail with the old bot (walk away, one card, hold DEF).
- Fair play holds: the new code only reads positions, Souls, Vessel, Corruption, DEF and the bot's own hand.

### Not done

- The Tower, Hermit and World were not given values of their own (see above). Holding the World for the
  Ascension run was not measured on its own.
- The phase direction choice was tried in two simple forms and did nothing, so the bots still always pick Forward.
- Checked only bot against bot. Not played in the game by people.
