# 01. Core rules layer (`SoulBind.Core`)

Developer guide to the game-rules code in `Assets/Scripts/Core/**`, and to the tests that protect it
(`Assets/Tests/EditMode`).

You should know C#. You do not need to know this game or Unity to read this page.
For the game itself, read `CLAUDE.md` ("Rules at a glance") first.

## Contents

1. [Purpose and boundaries](#1-purpose-and-boundaries)
2. [Domain model](#2-domain-model)
3. [Lifecycle of a match](#3-lifecycle-of-a-match)
4. [Commands and snapshots](#4-commands-and-snapshots)
5. [Bots](#5-bots)
6. [OOP and design patterns used](#6-oop-and-design-patterns-used)
7. [API reference](#7-api-reference)
8. [Key constants](#8-key-constants)
9. [Testing](#9-testing)
10. [How to add a card, and how to add a rule](#10-how-to-add-things)
11. [Things that look odd but are on purpose](#11-things-that-look-odd)

---

## 1. Purpose and boundaries

### What the layer is

`Assets/Scripts/Core` is one assembly: `Soulbind.core` (file `Assets/Scripts/Core/SoulBind.Core.asmdef`).
Its code lives in the namespace `SoulBind.Core`. It holds every rule of the game:
who can move where, what a card does, how damage works, who wins.

The asmdef has `"noEngineReferences": true` and `"references": []`. That means the compiler
refuses any `using UnityEngine;` in this folder. This is on purpose.

### Why a pure C# assembly

| Reason | What it buys us |
|---|---|
| **Testable outside Unity** | Tests are plain NUnit. They build a `Match`, call methods and assert numbers. No scenes, no GameObjects, no `MonoBehaviour`. They run in milliseconds. |
| **The host is authoritative online** | In an online game the host runs the only real `Match`. Clients cannot cheat because they never run the rules. They send small commands, and the host decides. See [section 4](#4-commands-and-snapshots). |
| **Bots can copy and simulate a match** | `SmartBot` tries each play on a scratch copy of the match and scores the result. `BalanceSimulator` plays thousands of bot matches. Both need a match that can be built and thrown away cheaply, with no engine. |
| **One source of truth** | Views never decide a result. If a number changes, it changed in Core. Offline and online play go through the same code. |

### What depends on what

```mermaid
flowchart TD
    UI["Assets/Scripts/UI<br/>views, HUD, menus"] --> MGR
    MGR["Assets/Scripts/Managers<br/>MatchController, NetworkMatch,<br/>Narrator, MatchNarration"] --> CORE
    UI --> CORE
    EDITOR["Assets/Scripts/Editor<br/>balance simulation menu, tools"] --> CORE
    TESTS["Assets/Tests/EditMode<br/>Tests.asmdef"] --> CORE
    UTIL["Assets/Scripts/Utility<br/>BuildInfo, PlayerProfile"] -.->|"protocol number must be<br/>raised when Core changes<br/>the wire format"| CORE
    CORE["SoulBind.Core (Soulbind.core)<br/>pure C#, no UnityEngine"]
```

- Everything points **into** Core. Core points at nothing outside itself except the .NET base library.
- `Tests.asmdef` references `Soulbind.core` (plus the NUnit and Test Runner assemblies).
- `Managers` (for example `MatchController`) owns the `Match` instance, feeds it commands and reads it back.
- `BuildInfo.ProtocolVersion` (`Assets/Scripts/Utility/BuildInfo.cs`) is not in Core. But you must raise it when
  Core changes what goes over the wire (see [section 10](#10-how-to-add-things)).

Some small types in Core are not match rules but are kept here because they are pure logic and need tests:
`QuickChat` / `ChatLimiter`, `SeatColors`, `TurnTimer`, `TutorialMatch`, `StandardBoard`, `SpawnPlanner`.

---

## 2. Domain model

### 2.1 The big picture

A `Match` owns everything about one game. Views call `Match` methods (through commands) and read properties.
Nothing outside `Match` should change rules state in normal play.

```mermaid
classDiagram
    direction LR

    class Match {
        <<sealed partial>>
        +Battlefield Battlefield
        +TurnTracker Turns
        +Deck Deck
        +AscensionTracker Ascension
        +ApostleState CurrentApostle
        +TurnCapacity CurrentCapacity
        +EngagementState Engagement
        +bool IsOver
        +MatchEndReason EndReason
        +Create()$ Match
        +Move() MoveResult
        +PlayCard() CardPlayResult
        +Strike() bool
        +EndTurn() TurnEvent
        +BeginNextPhase()
        +CaptureSnapshot() MatchSnapshot
        +FromSnapshot()$ Match
    }
    class Battlefield {
        <<sealed>>
        +HexBoard Board
        +SpecialTiles Specials
        +Apostles
        +TryMove() MoveResult
        +GetAttackTargets()
    }
    class HexBoard {
        <<sealed>>
        +Tiles
        +EdgeTiles
        +Contains()
        +IsEdge()
    }
    class HexCoord {
        <<readonly struct>>
        +int Q
        +int R
        +Distance()$
        +AreAdjacent()$
    }
    class ApostleState {
        <<sealed>>
        +int Id
        +HexCoord Position
        +int Vessel
        +int Souls
        +int Corruption
        +int Shield
        +TimedEffects
    }
    class TimedEffect {
        <<readonly struct>>
        +TimedEffectKind Kind
        +int Amount
    }
    class SpecialTiles {
        <<sealed>>
        +Active
        +TryTrigger()
        +event Triggered
        +event Respawned
    }
    class TurnTracker {
        <<sealed>>
        +int RoundNumber
        +int Phase
        +TurnDirection Direction
        +EndTurn() TurnEvent
        +BeginNextPhase()
    }
    class TurnCapacity {
        <<sealed>>
        +int Maximum
        +int Remaining
        +Spend()
    }
    class AscensionTracker {
        <<sealed>>
        +int AwakenedId
        +HexCoord Tile
        +Update()
        +HasAscended()
    }
    class Deck {
        <<sealed>>
        +TryDraw()
        +Discard()
    }
    class Hand {
        <<sealed>>
        +Cards
    }
    class CardCatalog {
        <<static>>
        +All
        +Get()
    }
    class CardDefinition {
        <<sealed, immutable>>
        +ArcanaId Id
        +Element Element
        +int Attack
        +int Defense
        +int Cap
    }
    class CardEffects {
        <<static>>
        +Get()
    }
    class CardEffect {
        <<abstract>>
        +OnPlayed(CardPlayContext)*
        +AttackBonus
        +ReducesCorruption
    }
    class CardPlayContext {
        <<sealed>>
        +Player
        +AddToAttack()
        +ArmExecute()
    }
    class Combat {
        <<static>>
        +ResolveHit()
        +GetShare()
    }
    class MatchSnapshot {
        <<sealed>>
        +ToBytes()
        +FromBytes()$
    }
    class MatchCommand {
        <<readonly struct>>
        +CommandKind Kind
        +Encode()
        +TryDecode()$
    }
    class MatchCommands {
        <<static>>
        +Apply()
        +GetActorId()
    }

    Match *-- Battlefield : owns
    Match *-- TurnTracker : owns
    Match *-- Deck : owns
    Match *-- AscensionTracker : owns
    Match *-- Hand : one per Apostle
    Match *-- TurnCapacity : current turn
    Match *-- CardPlayContext : one, reused
    Battlefield *-- HexBoard
    Battlefield *-- SpecialTiles
    Battlefield o-- ApostleState : 2 to 6
    ApostleState --> HexCoord
    ApostleState *-- TimedEffect : 0 to n
    Deck ..> CardCatalog : full deck is built from
    CardCatalog *-- CardDefinition : 22
    CardEffects o-- CardEffect : one per card
    CardEffect ..> CardPlayContext : its only way to act
    CardPlayContext ..> Match : calls internal methods
    Match ..> Combat : resolves hits with
    Match ..> MatchSnapshot : saves and loads
    MatchCommands ..> Match : applies commands to
    MatchCommands ..> MatchCommand : reads
```

How to read it:

- **Filled diamond (`*--`)**: ownership. The owner creates the object and it lives and dies with it.
- **Open diamond (`o--`)**: the container holds references to objects that are also looked up elsewhere.
  `Battlefield.Apostles` is a list that `Match` also indexes by position (`_hands[i]` belongs to `Apostles[i]`).
- **Dotted arrow**: "uses".

### 2.2 `Match` and its partials

`Match` is `public sealed partial class Match`. It is split over three files:

| File | What is in it |
|---|---|
| `Assets/Scripts/Core/Match.cs` (about 1270 lines) | State, `Create`, `Move`, `PlayCard`, the attack queue, `Strike`, `EndTurn`, phase start, game-over checks. |
| `Assets/Scripts/Core/Match.Online.cs` | Questions a player's screen can answer from its own copy before sending a command: `GetElementsPlayedThisTurn`, `AttackCards`, `GetCapacityPreview`, `NeedsComboTarget`. |
| `Assets/Scripts/Core/Match.Snapshot.cs` | `CaptureSnapshot`, `FromSnapshot`, `ApplySnapshot`. The one place that copies every private field in and out. |

Why partial: the class has a lot of private state and the snapshot code must touch all of it. Putting the
snapshot code in its own file keeps `Match.cs` readable and still lets it see the private fields.
There is no inheritance involved. See [section 6](#6-oop-and-design-patterns-used).

What `Match` is responsible for, and what it hands to others:

| Concern | Who does it |
|---|---|
| Turn flow, engagement, queue, game over, hands | `Match` itself |
| Who is where, who is next to whom, movement cost | `Battlefield` |
| The numbers on one Apostle | `ApostleState` |
| Whose turn, rounds, direction, phase end | `TurnTracker` |
| Damage maths | `Combat` |
| What one card does | one `CardEffect` subclass per card |
| Awakening and the Ascension tile | `AscensionTracker` |

`Match` is the **gatekeeper**: it checks the rules (is it your turn, do you have the Capacity, is the
target adjacent) and only then asks the smaller classes to change numbers.

### 2.3 Board: `HexBoard`, `HexCoord`, `Battlefield`, `ApostleState`

**`HexCoord`** (`Assets/Scripts/Core/HexCoord.cs`) is a `readonly struct` with axial coordinates `Q` and `R`
(and a derived `S`). It implements `IEquatable<HexCoord>`, overrides `Equals` and `GetHashCode`, and has
`==` and `!=`. That makes it safe as a dictionary key (`SpecialTiles.Active` is keyed by it) and it never allocates.
It also does the maths: `Neighbor`, `GetNeighbors`, `Distance`, `AreAdjacent`, and `ToPlane` / `FromPlane`
for converting to a flat plane. Those use plain `float`s, not `Vector2`, so Core stays Unity-free.

**`HexBoard`** (`Assets/Scripts/Core/HexBoard.cs`) is the set of tiles. It is built once from coordinates
(`new HexBoard(IEnumerable<HexCoord>)`) or from text rows (`HexBoard.FromRows`). It answers `Contains`, `IsEdge`,
`GetNeighborsOnBoard` and `IsConnected`. It never changes after construction.
`StandardBoard.Create()` builds the real island from a row table.

**`Battlefield`** (`Assets/Scripts/Core/Battlefield.cs`) puts Apostles on a board:

- It holds `Board`, `Specials` (the special tiles) and the `Apostles` list.
- `TryMove` is the movement rule: not eliminated, on the board, adjacent, tile free, enough Capacity.
  On success it spends 2 Capacity, moves the Apostle and calls `Specials.TryTrigger`.
- It also has the path-finding helpers (`GetLegalDestinations`, `GetReachableTiles`, `TryGetPath`) and
  `GetAttackTargets` (every living Apostle on an adjacent tile).
- Methods that return lists take a caller-owned `List<T>` and fill it. That is a deliberate
  "do not allocate" style: these run in bot loops and in views.

**`ApostleState`** (`Assets/Scripts/Core/ApostleState.cs`) is one player's numbers: `Id` (1 to N),
`Position`, `Vessel`, `Souls`, `Corruption`, `Shield`, `TurnsStarted` and a list of `TimedEffect`s.
It owns the rules that keep those numbers valid. Examples:

- `AddSouls` returns 0 when Soullocked (`IsSoullocked` means `Corruption >= 5`) and caps Souls at 20.
- `LoseSouls` adds 5 Corruption when Souls drop to 0 from a positive number.
- `AddCorruption` caps at 15.
- `AbsorbAttack` spends the shield first, then timed DEF (soonest-expiring first). DEF that blocks ATK is used up.
- `BeginTurn` counts the turn, clears the shield and removes expired timed effects.

`ApostleState` decides **what** a change does. `Match` decides **when** it is allowed.

### 2.4 Turns: `TurnTracker`, `PhaseRules`, `TurnCapacity`

- **`TurnTracker`** (`Assets/Scripts/Core/TurnTracker.cs`) keeps a fixed seat order and builds each round's
  turn sequence in the chosen `TurnDirection`, skipping eliminated Apostles. `EndTurn` returns a `TurnEvent`:
  `NextTurn`, `NewRound` or `PhaseEnded`. After `PhaseEnded`, `IsAwaitingPhaseStart` is true and
  `CurrentApostleId` throws until `BeginNextPhase` is called.
- **`PhaseRules`** is a static class with two rules: `GetPhase(round)` is `(round - 1) / 3 + 1`, and
  `GetBaseCapacity(phase)` is 8, then 12, then 15.
- **`TurnCapacity`** is the Capacity budget for one turn. `Maximum` is fixed. `Remaining` has a private setter.
  `Spend` throws if you cannot afford it. `Match` checks `CanSpend` first, so players get a result code, not an exception.

A *round* is one turn for every living Apostle. A *Phase* is three rounds.

### 2.5 Special tiles and Ascension

- **`SpecialTiles`** (`Assets/Scripts/Core/SpecialTiles.cs`) holds the Heal, Purify and Soul tiles that are
  still unused. `TryTrigger(apostle)` applies the tile under an Apostle. A tile that would do nothing
  (Heal at full Vessel, Purify at 0 Corruption, Soul for a Soullocked or full-Souls Apostle) stays on the board.
  It raises the C# event `Triggered`. `Match` subscribes in its constructor (`OnSpecialTileUsed`) and turns it
  into a `MatchEffect` for the screen. `Respawn(planned)` replaces the set at each Phase start.
- **`SpecialTileSpawner.Plan`** (`Assets/Scripts/Core/SpecialTileSpawner.cs`) is a pure function that decides
  where each Phase's tiles appear. It leans towards need: a hurt Apostle is more likely to get a Heal tile nearby,
  a Corrupted one a Purify tile. It takes a `seed`, so the host always gets a repeatable result.
  `SpecialTileSpawnConfig` holds the tuning numbers (`Match.SpawnConfig` has a public setter).
- **`AscensionTracker`** (`Assets/Scripts/Core/AscensionTracker.cs`) tracks the one Awakened Apostle
  (20 Souls) and the Ascension tile, which is placed on the farthest free tile. `HasAscended` is true when
  the living Awakened Apostle stands on that tile.

### 2.6 Cards

| Type | Role |
|---|---|
| `ArcanaId` (`Cards/ArcanaId.cs`) | `enum : byte`, the 22 cards numbered 0 to 21. **This number is saved and sent over the network. Never reorder or renumber.** |
| `CardDefinition` (`Cards/CardDefinition.cs`) | Immutable data for one card: name, `Element`, ATK, DEF, `Cap`, copy `Count`, rulebook text, derived `Rarity`. The constructor validates. |
| `CardCatalog` (`Cards/CardCatalog.cs`) | Static array of all 22 definitions, indexed by `ArcanaId`. `Get`, `All`, `DeckSize` (63). |
| `Element` (`Cards/Element.cs`) | `Radiance`, `Celeste`, `Crimson`, `Nocturne`. |
| `ElementCombo` (`Cards/ElementCombo.cs`) | Constants for the combo bonuses. Two cards of one element in a turn trigger it (once per turn, on the 2nd card). `Match.ApplyCombo` applies them. |
| `Deck` (`Cards/Deck.cs`) | Shared draw and discard piles, shuffled with the match's seeded `Random`. `CreateFull`, and `CreateStacked` (a fixed order, for tests and the tutorial). |
| `Hand` (`Cards/Hand.cs`) | One Apostle's cards. `Match` keeps `Hand[] _hands`, at the same index as `Battlefield.Apostles`. |
| `CardRarity`, `CardPlayResult`, `EngagementState`, `CardSwap` | Small enums and structs: display rarity, result codes, the engage-once flow, the last Wheel of Fortune swap. |

All paths in this table are under `Assets/Scripts/Core/`.

**Effects** (`Assets/Scripts/Core/Cards/Effects/`): there is one small class per card (`SunEffect`, `TowerEffect`, ...).
All are `sealed` subclasses of the abstract `CardEffect`. `CardEffects.Get(ArcanaId)` returns the shared instance
from a static table that is built once.

A `CardEffect` has:

- `public abstract void OnPlayed(CardPlayContext context)`: what happens when the card resolves.
- Optional `virtual` hooks with safe defaults: `ReducesCorruption`, `AttackBonus`, `GetAttackPreview(phase, sameBefore)`.

Effects hold no state, so one instance is shared by every match. They do not touch `Match` directly.
They get a `CardPlayContext`, a small window onto the match with methods like `AddToAttack`, `ArmExecute`,
`ArmEmperor`, `SwapRandomCardWith`, `AddCapacityThisTurn`, `EndTurnAfterThisCard` and `SkipRestOfRound`.
The context calls `internal` methods on `Match`. So an effect can only do what the context exposes, and every
change stays inside the rules `Match` enforces.

Real example, `Assets/Scripts/Core/Cards/Effects/SunEffect.cs`:

```csharp
public sealed class SunEffect : CardEffect
{
    public const int CorruptionReduction = 1;
    public const int HealAmount = 2;

    public override bool ReducesCorruption => true;

    public override void OnPlayed(CardPlayContext context)
    {
        context.Player.ReduceCorruption(CorruptionReduction);
        context.Player.Heal(HealAmount);
    }
}
```

The card's printed ATK, DEF and CAP are not in the effect. They are plain data on `CardDefinition`, and
`Match` applies them (DEF goes to the shield, ATK to the pending attack, CAP is paid from Capacity).
The effect is only "the extra". `CardAttack.Of(card)` returns printed ATK plus the effect's `AttackBonus`
(The Hierophant has 0 printed ATK but can still start an attack).

### 2.7 Combat

| Type | Role |
|---|---|
| `Combat` (`Combat.cs`) | Static maths. `ResolveHit` makes one hit: target DEF absorbs ATK (and is used up), the rest is damage, one Soul moves to the attacker unless it is Soullocked, and The Moon's punishment applies on a 0-damage hit. `Resolve` adds the attacker's +1 Corruption. `GetShare` splits a total ATK across several targets. |
| `AttackOutcome` | `readonly struct`: `Damage`, `SoulsStolen`, `CorruptionGained`, and `BrokeDefense`. |
| `AttackResult` | `enum`: `Resolved`, `TargetNotFound`, `TargetIsSelf`, `TargetEliminated`, `OutOfRange`. Whether an attack could be made. |
| `StrikeHit` | `readonly struct`: what a Strike did to one target. `Match.LastStrikeHits` lists them. |
| `StrikeBreakdown` | Static. Splits a finished Strike back across the cards that made it (`SplitAttack`, `DamagePerCard`), so the screen can show cards landing one by one. It does not change the result. |
| `CardAttack` | Static. The ATK a card brings (printed plus effect bonus). |
| `TimedEffect` / `TimedEffectKind` | A buff or debuff that lasts a number of the owner's turns. Kinds: `Defense`, `FailedAttackCorruption`, `Attack`, `MaxCapacity`, `CapacityPenalty`. A `readonly struct` with a start turn and an expiry turn, both counted by `ApostleState.TurnsStarted`. |
| `ActiveBuffs` / `ActiveBuff` | Static helper and struct for the HUD: lists the timed effects active now or starting next round, and gives short text such as "+4 DEF (2r)". |

Paths are under `Assets/Scripts/Core/`.

A multi-target Strike works like this (see `Match.ResolveStrike`, private):

1. Queued cards resolve first, in order. That builds `PendingAttack`.
2. All living Apostles adjacent to the attacker are targets. The primary target goes first.
3. `Combat.GetShare` splits the total ATK as evenly as possible (leftover points go to the first targets).
4. Each hit goes through `Combat.ResolveHit`. The Emperor can double a share. Death can execute.
5. The attacker gains +1 Corruption **once**, if any DEF broke.

The rules are one hit per target. `StrikeBreakdown` is only about how to show it.

### 2.8 Small result and event types

| Type | What it is |
|---|---|
| `MoveResult`, `CardPlayResult`, `AttackResult`, `CommandResult` | `enum : byte` outcomes. A refused action returns a code. It does **not** throw, and it changes nothing. |
| `TurnEvent` | Return value of `EndTurn`: `NextTurn`, `NewRound`, `PhaseEnded`. |
| `MatchEndReason` | `None`, `LastApostleStanding`, `NoSurvivors`, `Ascension`. |
| `MatchEffect` / `MatchEffectKind` | `readonly struct` log entry: a Buff, Debuff, Corrupt or tile pickup on an Apostle. For the screen only. Rules never read them. |

---

## 3. Lifecycle of a match

### 3.1 Creation and the spawn draft

```mermaid
sequenceDiagram
    participant Menu as Caller (Managers)
    participant TT as TurnTracker
    participant SD as SpawnDraft
    participant M as Match

    Menu->>TT: CreateRandomSeatOrder(playerCount, random)
    TT-->>Menu: seatOrder (ids 1..N shuffled)
    Menu->>SD: new SpawnDraft(board, seatOrder)
    loop each Apostle in seat order
        Menu->>SD: TryPick(tile) (bots: ChooseRandomTile)
    end
    SD-->>Menu: GetSpawnTiles()
    Menu->>M: Match.Create(count, board, spawnTiles, seatOrder, random, deck)
    Note over M: SpecialTiles.CreateRandom<br/>Deck.CreateFull (shuffled)<br/>Apostles 1..N with starting Souls<br/>deal 5 cards each<br/>StartTurn()
    M-->>Menu: running Match, first turn started
```

- `SpawnDraft` (`Assets/Scripts/Core/SpawnDraft.cs`) is the pre-match step where each Apostle picks a
  starting edge tile, one at a time in turn order. A pick may not be next to an earlier pick (nobody starts in
  combat), unless no other tile is left.
- `Match.Create` has three overloads. The one without `seatOrder` draws a random order first. The one with
  `deck` takes a prepared `Deck` (tests and the tutorial). All of them end in the private `CreateSeated`.
- **Seeded randomness.** One `System.Random` goes in. It is used in a fixed order (seat order, special tiles,
  deck shuffle), so the same seed gives the same start. This is what makes tests repeatable.
- Starting Souls depend on the player count (`GameConstants.GetStartingSouls`: 13 for 2 players down to 5 for 6).
- Round 1 starts at once. There is no direction choice before the first Phase (`TurnTracker.Direction` starts as `Forward`).

### 3.2 A turn

The private `StartTurn()` runs for each Apostle:

1. Reset engagement and the per-turn counters (element counts, Strength, Temperance flag, extra draw).
2. `UpdateGameOver()`. If the match ended, stop.
3. `apostle.BeginTurn()`: count the turn, clear the shield, drop expired timed effects.
4. `apostle.ApplyCorruptionDamage()` (2 at Corruption 5 or more, 4 at 10 or more, doubled at 0 Souls).
5. If that killed them, pass the turn on (the loop continues). Otherwise they become `CurrentApostle`, with
   `CurrentCapacity` set to the Phase Capacity, plus The Hermit and minus The Tower.

During their turn the Apostle may, in any order that the rules allow:

- **Move** one tile (cost 2 Capacity). Stepping on a special tile triggers it. Only the Awakened Apostle may enter the
  Ascension tile. Moving is blocked while `Engaged`.
- **Play cards.** See the queue below.
- **Strike**, when `Engaged`.
- **End the turn.**

### 3.3 The attack queue and engagement states

Cards do not resolve the moment you play them. `PlayCard` pays the CAP, takes the card out of the hand and
puts it in a **queue** (`_queuedCards`). The queue resolves later, all together.

```mermaid
stateDiagram-v2
    [*] --> Free : StartTurn
    Free --> Free : PlayCard with targetId 0<br/>(card waits in queue)
    Free --> Free : PlayQueued<br/>(queue resolves, ATK is lost)
    Free --> Engaged : PlayCard with a target<br/>(card has ATK, target adjacent)
    Engaged --> Engaged : PlayCard on same target<br/>(joins the attack)
    Engaged --> Free : ReturnQueuedCard empties the queue<br/>(attack called off)
    Engaged --> Disengaged : Strike<br/>(queue resolves, hits land)
    Disengaged --> Disengaged : Move (still allowed)
    Free --> [*] : EndTurn
    Disengaged --> [*] : EndTurn
    Engaged --> [*] : EndTurn (Strike happens first)
```

`EngagementState` (`Assets/Scripts/Core/Cards/EngagementState.cs`):

| State | Meaning | Allowed |
|---|---|---|
| `Free` | Nothing committed. | Move, play any card (queued), `PlayQueued`, start an attack. |
| `Engaged` | Building one attack on one target. | Add cards (same target only), reorder, return cards, `Strike`. **No moving.** |
| `Disengaged` | The attack is done. | No more cards. Moving and `EndTurn` still work. |

Details that surprise people:

- A card with a target and no ATK returns `CardHasNoAttack`. A card counts as having ATK if printed ATK plus
  its effect bonus is above 0 (`CardAttack.Of`).
- Cards already waiting in the queue **join** the attack when you engage. They do not resolve first.
- `ResolveCard` (private) runs one queued card in order: discard it, add its DEF to the shield, add its ATK
  to `PendingAttack` if Engaged, then run its effect and element combo.
- The 2nd card of an element this turn fires that element's combo. Nocturne's combo needs a victim
  (`comboTargetId`), and Wheel of Fortune outside an attack needs someone to swap with. Without one,
  `PlayCard` returns `ComboTargetRequired`. `Match.NeedsComboTarget` lets a UI ask first.
- `UpdateAttackPreview` keeps `PendingAttack` current while queuing, so the UI can show the total before Strike.
- Temperance sets `_endTurnRequested`. `Strike` and `PlayQueued` then call `EndTurn` afterwards.
- The World sets `_skipRestOfRound`. When the turn ends, `EndTurn` keeps ending turns until it is the
  same Apostle again, so everyone else loses theirs.

### 3.4 Ending a turn, rounds and phases

`EndTurn()`:

1. Resolve a waiting queue (if Free) or the Strike (if Engaged). If that ended the match, return.
2. `FinishTurn`: draw 1 card (plus The High Priestess's extra). If the hand is above 7, the Apostle gains 1 Corruption.
3. `Turns.EndTurn(apostles)` returns `NextTurn`, `NewRound` or `PhaseEnded`.
4. For `PhaseEnded`: `CurrentApostle` and `CurrentCapacity` become null. Nobody acts until a direction is chosen.
   Otherwise `StartTurn()` runs for the next Apostle.

Between Phases, the Apostle with the lowest Vessel (`GetNextPhaseChooserId`; ties go to the earlier seat)
picks `TurnDirection.Forward` or `Backward`. `BeginNextPhase(direction)`:

1. Moves `TurnTracker` into the next round, starting from the lowest-Vessel Apostle (or The World's player).
2. Plans and places new special tiles with `SpecialTileSpawner.Plan`. The seed comes from the match's own
   `Random` plus the Phase number (`SpecialTileSpawner.MixSeed`).
3. Calls `StartTurn()`.

### 3.5 Win conditions

The private `UpdateGameOver()` runs after anything that can change the outcome (a move, a card, a Strike, a turn start).
It:

1. Calls `Ascension.Update` (Awaken someone who reached 20 Souls, or un-Awaken one who fell below).
2. Counts living Apostles and moves the hands of eliminated ones to the discard pile.
3. Ends the match with `EndMatch(winner, reason)`:

| `MatchEndReason` | When |
|---|---|
| `LastApostleStanding` | Exactly one Apostle is alive. `WinnerId` is theirs. |
| `NoSurvivors` | Nobody is alive (for example everyone died to Corruption together). `WinnerId` is 0. |
| `Ascension` | The Awakened Apostle is standing on the Ascension tile. |

Order matters: "fewer than two alive" is checked before Ascension. After a match ends, any turn method
throws `InvalidOperationException("The match is over.")` through `RequireActiveTurn`. Callers should check
`IsOver` first. `MatchCommands.Apply` does this for you.

### 3.6 The whole flow at a glance

```mermaid
stateDiagram-v2
    [*] --> SpawnDraft : seat order made
    SpawnDraft --> TurnActive : Match.Create
    TurnActive --> TurnActive : EndTurn gives NextTurn or NewRound
    TurnActive --> AwaitingPhaseStart : EndTurn gives PhaseEnded<br/>(after every 3rd round)
    AwaitingPhaseStart --> TurnActive : BeginNextPhase(direction)<br/>new special tiles
    TurnActive --> Over : UpdateGameOver finds a winner
    AwaitingPhaseStart --> Over : UpdateGameOver
    Over --> [*] : IsOver, EndReason set
```

---

## 4. Commands and snapshots

### 4.1 The idea

Online, a client must never change the match itself. So the traffic has two directions:

```mermaid
sequenceDiagram
    participant C as Client (a player's phone)
    participant H as Host (runs the only real Match)
    C->>H: 9-byte MatchCommand ("play Devil on 2")
    H->>H: MatchCommands.Apply(match, senderSeat, command)
    Note over H: checks it is this sender's turn,<br/>then asks Match, which checks the rules
    H-->>C: MatchSnapshot bytes, one per player<br/>(hidden info removed)
    C->>C: match.ApplySnapshot(snapshot)
    Note over C: views diff old vs new state<br/>and animate or play sound
```

- Client to host: **commands** (small, 9 bytes).
- Host to client: **snapshots** (the full state that player is allowed to see).
- The client keeps its own `Match` object, but only to **show** it. It is made with `Match.FromSnapshot` and
  updated with `ApplySnapshot`. The client never runs rules methods on it (its random source is a dummy `Random(0)`).

### 4.2 `MatchCommand`

`MatchCommand` (`Assets/Scripts/Core/MatchCommand.cs`) is a `readonly struct` with a private constructor and
static factory methods. Fields: `Kind`, `Destination`, `Card`, `TargetId`, `ComboTargetId`, `Direction`.
Only the fields its `Kind` needs are meaningful.

`CommandKind`: `ChooseDirection`, `Move`, `PlayCard`, `Strike`, `EndTurn`, `ReturnCard`, `PlayQueued`, `ReorderQueue`.

Some kinds reuse fields to stay within 9 bytes: `ReturnCard` carries its queue index in `TargetId`;
`ReorderQueue` carries `from` in `TargetId` and `to` in `ComboTargetId`.

The wire layout (`Encode` / `TryDecode`, constant `MatchCommand.EncodedSize = 9`):

| Byte | Content |
|---|---|
| 0 | `Kind` |
| 1 to 2 | `Destination.Q` (16-bit, little-endian) |
| 3 to 4 | `Destination.R` (16-bit, little-endian) |
| 5 | `Card` (`ArcanaId`) |
| 6 | `TargetId` |
| 7 | `ComboTargetId` |
| 8 | `Direction` |

`TryDecode` returns `false` for garbage: an unknown kind (above `ReorderQueue`), a card number
at or above `CardCatalog.All.Count`, an invalid direction, or a short buffer. Kind 8 must stay invalid
(a test pins this: it was a retired discard command).

### 4.3 Validation: `MatchCommands.Apply`

`MatchCommands` (same file) is a static class. `Apply(match, senderId, command)` returns a `CommandResult`:

| Result | Meaning |
|---|---|
| `Applied` | The rules accepted it and the match changed. |
| `NotYourTurn` | The sender is not the one who acts now. Nothing changed. |
| `MatchOver` | The match has ended. Nothing changed. |
| `Refused` | The rules said no (no Capacity, not adjacent, wrong time). Nothing changed. |
| `Malformed` | The bytes could not be read as a command. |

The checks, in order:

1. `match.IsOver` gives `MatchOver`.
2. `senderId` must equal `GetActorId(match)`: the current Apostle, or the Phase's direction chooser between Phases.
   Otherwise `NotYourTurn`.
3. `ChooseDirection` is accepted only between Phases, and every other kind only during a turn. Otherwise `Refused`.
4. Dispatch to the `Match` method. Success becomes `Applied`.

The **sender id comes from the network connection, never from the message**. `MatchController.ApplyRemoteCommand(seat, bytes)`
takes the seat from the connection. A client therefore cannot act for someone else. (`MatchCommand` has no sender field.)

### 4.4 `MatchSnapshot` and hidden information

`MatchSnapshot` (`Assets/Scripts/Core/MatchSnapshot.cs`) is a plain data class: lists and ints that mirror the
match. `ToBytes()` and `FromBytes()` (a `BinaryWriter` and `BinaryReader`) pack it for the network.
`FromBytes` returns `null` for damaged bytes or another snapshot `FormatVersion`.

`Match.CaptureSnapshot(int viewerId, int sequence = 0)` builds one **per viewer**:

| Data | What the viewer sees |
|---|---|
| Own hand | Real cards |
| Other Apostles' hands | Same number of cards, but each is `MatchSnapshot.HiddenCard` |
| Draw pile | Same size, all `HiddenCard` (for every real viewer, including you) |
| Discard pile | Public: real cards |
| Last Wheel of Fortune swap (`LastSwap`) | Cards only for the two Apostles in it (`CardSwap.SeenBy`) |
| Everything else (positions, Vessel, Souls, Corruption, tiles, queue, timed effects) | Public |

`viewerId` 0 means "show everything". It is used by tests and by `SmartBot`'s scratch copy.
Note: `HiddenCard` is `(ArcanaId)0`, which is also `Fool`'s number. A hidden card is only a placeholder.
Hidden hands carry *how many* cards, never *which*.

The `Sequence` number counts up with every snapshot, so an old one that arrives late can be dropped
(`MatchController` ignores `snapshot.Sequence <= _lastSequence`).

What a snapshot does **not** carry: the host's `Random`, `_lastTargets` (who got targeted tiles), the picked
targets of queued cards (`_queuedPicks` is refilled with zeros), `_attackCards`, and `SpawnConfig`. These are
host-only, or not needed to *show* a match. It is also why `SmartBot` only looks ahead on a Free turn with an
empty queue (see section 5).

### 4.5 How views diff snapshots

Views do not get events from Core. They remember a counter and compare it on the next look. Core exposes
counters that only go up, for exactly this:

| Counter | Used to detect |
|---|---|
| `Match.EffectCount` with `RecentEffects` | New Buff, Debuff, Corrupt and tile pickups. `MatchController.PlayNewEffects` plays the entries since its last look. |
| `Match.CardPlayCount` with `LastPlayedCard` | A card resolved (narration in `MatchNarration` compares this). |
| `Match.LegendaryPlayCount`, `LastLegendaryCard`, `LastLegendaryPlayerId` | A legendary card was played. |
| `Match.LastSwap.Number` | A new Wheel of Fortune swap. |
| `Match.LastStrikeHits` | What the last Strike did, so it can be played card by card. |
| `Turns.RoundNumber`, `CurrentApostle`, `Engagement` | A new turn, round or phase. |

Because the same counters are in the snapshot, a client that applies a snapshot sees them go up and
animates, exactly as the host does when its own match changes.

### 4.6 Why one code path for offline and online

- Offline, `MatchController` builds `MatchCommand`s and runs them through `MatchCommands.Apply` on the local match
  (`MatchCommands.Apply(CurrentMatch, MatchCommands.GetActorId(CurrentMatch), command)`).
  Turn timeouts do the same (they apply `EndTurn` or `ChooseDirection` for the Apostle who ran out of time).
- Online host: `ApplyRemoteCommand` calls the same `MatchCommands.Apply`, then `NetworkMatch` sends each player a snapshot.
- Online client: the player's input becomes a `MatchCommand` and is sent. The result comes back as a snapshot.
- In every case the views read the same `Match` properties and diff the same counters.

So there is one rules implementation, one validation path and one display path. A bug fixed in
Core is fixed offline and online at the same time.

---

## 5. Bots

### 5.1 Interface and actions

```csharp
public interface IBot
{
    string Name { get; }
    BotAction Decide(Match match);   // the next action for whoever must act now
}
```

`BotAction` (`Assets/Scripts/Core/BotAction.cs`) is a `readonly struct` like `MatchCommand`, with factories:
`None`, `ChooseDirection`, `Move`, `PlayCard`, `QueueCard`, `Strike`, `EndTurn`.
`QueueCard` puts a card in the queue without attacking, so the attack the bot starts next carries it.

A bot returns **one action at a time**. The caller applies it, then asks again. That lets the UI show each
step. `SimpleBot.Apply(match, action)` is the one static method that carries an action out. It returns `false` if
the rules refused, and the caller then ends the turn so a bot can never get stuck.

### 5.2 The bots

| Class | How it decides |
|---|---|
| `SimpleBot` | A priority list. It deals with an Awakened rival first, then lethal targets, then weighs Souls and distance. It walks to special tiles when low on Vessel or near Awakening. While Engaged it adds cards until the attack is lethal. Cheap and predictable. |
| `SmartBot` | Looks one play ahead. It lists candidates (each step, each affordable card on each target, ending the turn), tries each on a **scratch copy** of the match, lets `SimpleBot` finish the turn on the copy, then scores the final position with `Evaluate` (Souls, Vessel, Corruption, being Awakened, opponents' Souls, crowding and more). The best score wins. A tie keeps `SimpleBot`'s choice. |
| `MixedBot` | Holds one `SimpleBot` and one `SmartBot`. It rolls once per turn (keyed by `TurnTimer.GetTurnKey`) to use the smart one with probability `smartShare`. Per turn, not per action, because `SmartBot` keeps a plan across a turn's steps. |

The **scratch copy** is how `SmartBot` simulates without touching the real game (from `SmartBot.Decide`):

```csharp
MatchSnapshot start = match.CaptureSnapshot(0);     // viewer 0 = sees everything
Match scratch = GetScratch(match, start);           // Match.FromSnapshot, reused per match
...
scratch.ApplySnapshot(start);                       // rewind
SimpleBot.Apply(scratch, candidate);                // try the play
FinishTurn(scratch, me, single);                    // SimpleBot plays the rest
int score = Evaluate(scratch, me);
```

This is only exact when the snapshot captures everything that matters. A Free turn with an empty queue
fits (`CanLookAhead`). In the middle of an attack it falls back to attack rules like `SimpleBot`'s
(`DecideEngaged`). It also only plays to the end of its own turn, so nothing it could learn about other hands or
the draw pile is used.

### 5.3 Difficulty

`BotDifficulty` (`Easy = 0`, `Normal = 1`, `Hard = 2`) and `BotFactory.Create(difficulty, seed)`:

| Difficulty | Bot |
|---|---|
| `Easy` | `new SimpleBot()` |
| `Normal` | `new MixedBot(0.5, seed)` |
| `Hard` | `new SmartBot()` |

`MatchController` uses `BotFactory.Create(MatchSettings.Difficulty, ...)` for offline matches from the menu.
A comment there says the online host keeps `SmartBot`.

### 5.4 `BalanceSimulator`

`BalanceSimulator.Run(players, matches, seed)` and `Run(players, matches, seed, IBot bot)`
(`Assets/Scripts/Core/BalanceSimulator.cs`) play many bot-only matches and fill a `BalanceReport`:
wins by seat, end reasons, average rounds, stalled matches (over `MaxActions = 20000` bot actions), and per-card and
per-combo stats (plays, win rate when held, how often a card was held but never played).
`ToText()` and `ToCsv()` print it. It is a design tool, not used in the shipped game.
The Editor menu items `SoulBind/Run Balance Simulation` and `SoulBind/Run Balance Simulation (Smart Bots)`
(`Assets/Scripts/Editor/BalanceSimulationMenu.cs`) run it. A seed makes it repeatable (a test pins that).
Use it after a card change: if one card's `Lift` jumps, the change probably needs a second look.

---

## 6. OOP and design patterns used

Short version: this code is **small sealed classes, composition, static data tables and value-type
structs**. There is almost no inheritance. Each point below names a real class.

### 6.1 Sealed classes

Almost every class in Core is `sealed`: `Match`, `Battlefield`, `ApostleState`, `TurnTracker`, `Deck`, `Hand`,
`SimpleBot`, `SmartBot`, `MixedBot`, `CardDefinition`, and every `*Effect`. Why: nothing is designed to be
subclassed, so we say so. A reader knows behaviour cannot be overridden somewhere else.

### 6.2 Partial classes

`Match` is split over `Match.cs`, `Match.Online.cs` and `Match.Snapshot.cs`. Partial is used to split a big class
by *topic* while keeping access to the same private fields. It is not used for generated code.

### 6.3 Interfaces and strategy

- **`IBot`** is the one real interface. `SimpleBot`, `SmartBot` and `MixedBot` are interchangeable strategies.
  `BalanceSimulator.Run` takes an `IBot` and does not care which. `MixedBot` is also a small *decorator-like*
  composition: it holds two other bots and picks one per turn.
- **Card effects** use the strategy idea, but through an **abstract class**, not an interface:
  `CardEffect` has one `abstract` method (`OnPlayed`) and some `virtual` hooks with defaults
  (`ReducesCorruption`, `AttackBonus`, `GetAttackPreview`). Each card is one `sealed` subclass.
  `Match` asks `CardEffects.Get(card)` and calls the effect without knowing which card it is.
  A class (not an interface) means the default hooks live in one place and the 22 effects stay short.
  The inheritance is one level deep: `CardEffect` to `XEffect`. No effect extends another effect.

### 6.4 Factory

- **`BotFactory.Create(difficulty, seed)`**: a static factory that maps a difficulty to an `IBot`.
- **`MatchCommand.Move(...)`, `PlayCard(...)`, `Strike()`** and **`BotAction.*`**: static factory methods with a
  *private* constructor, so a command can only be made in a valid shape.
- **`Match.Create(...)`**, **`Deck.CreateFull` / `CreateStacked`**, **`HexBoard.FromRows`**, **`StandardBoard.Create`**,
  **`SpecialTiles.CreateRandom`**, **`TutorialMatch.Create`**: named constructors that do setup work.
  `Match`'s own constructor is private, so every match goes through validation.

### 6.5 Value types with equality

- **`HexCoord`**: a `readonly struct` implementing `IEquatable<HexCoord>`, with `==`, `!=` and `GetHashCode` (via
  `HashCode.Combine`). Cheap to copy, never null, safe as a `Dictionary` key.
- Other small immutable structs: `AttackOutcome`, `StrikeHit`, `TimedEffect`, `ActiveBuff`, `MatchEffect`,
  `CardSwap`, `SpawnedTile`, `MatchCommand`, `BotAction`.

Rule of thumb in this code base: if it is a small bag of numbers that is copied around and compared by value,
it is a `readonly struct`. If it has identity and changes over time, it is a `sealed class`.

### 6.6 Immutable definitions vs mutable state

| Immutable (rules data) | Mutable (match state) |
|---|---|
| `CardDefinition`, `CardCatalog` | `Match`, `Battlefield`, `ApostleState` |
| `HexBoard` | `Hand`, `Deck` |
| `GameConstants`, `ElementCombo`, `PhaseRules` | `TurnTracker`, `TurnCapacity`, `SpecialTiles`, `AscensionTracker` |
| `CardEffect` instances (stateless, shared) | `MatchSnapshot` (a bag of data) |

Why it matters: the definitions are built once and shared, so any number of matches (a scratch copy per bot,
thousands in the simulator) cost no extra memory for card data. All the changing state lives in objects that a
snapshot can capture and restore.

### 6.7 Encapsulation

- **Private setters.** `ApostleState.Vessel`, `Souls`, `Corruption`, `Shield`, and `Match.IsOver`, `Engagement`,
  `PendingAttack`, `CurrentApostle` all have `private set`. Outside code must call `TakeDamage`, `AddSouls`, `PlayCard` and
  so on, which enforce the rules (caps, Soullock, validation).
- **Read-only collections.** `Battlefield.Apostles`, `ApostleState.TimedEffects`, `Hand.Cards`, `Match.GetHand`,
  `CardCatalog.All`, `Match.AttackCards`, `Match.LastStrikeHits` and `Match.RecentEffects` return
  `IReadOnlyList<T>` over a private list. (`CardCatalog.All` wraps its array with `Array.AsReadOnly`.)
- **`internal` for the engine's own use.** The snapshot `Restore` methods (`ApostleState.Restore`, `Hand.Restore`,
  `Deck.Restore`, `TurnTracker.Restore`, `TurnCapacity.RestoreRemaining`) and the `Match` hooks used by
  `CardPlayContext` (`AddToPendingAttack`, `ArmExecute`, `ArmEmperor`, ...) are `internal`. Views and
  other assemblies cannot reach them.
- **Guard clauses.** Public methods throw `ArgumentNullException` or `ArgumentOutOfRangeException` for programmer
  mistakes. A *player* mistake (a bad move) returns a result code instead.
- **No allocation in hot paths.** List-returning methods take a caller-owned `List<T>` (`GetLegalDestinations`,
  `GetAttackTargets`, `ActiveBuffs.Collect`). `Match` reuses `_playContext`, `_strikeTargets` and similar fields.
  This matters on Android.

### 6.8 Command pattern

`MatchCommand` is a command object: a request turned into data. It can be encoded to bytes, sent, decoded,
validated and then executed by `MatchCommands.Apply`. `BotAction` is the same idea for bots.
Benefits here: cheap network transport (9 bytes), a single validation point, and the same path for human, bot,
timeout and remote players.

### 6.9 Snapshot (memento) pattern

`MatchSnapshot` is a memento: the state of a `Match` captured as plain data (`CaptureSnapshot`) and restored
later (`ApplySnapshot`). It is used three ways: sending state to clients, `SmartBot` rewinding its scratch copy,
and tests that check a round trip. The *originator* (`Match`) is the only class that knows how to read and
write its private fields, so the format stays hidden. `MatchSnapshot` has its own `FormatVersion` byte
(currently 3, a private const) written first in `ToBytes`.

### 6.10 Events and observation

Core uses very few real C# events, on purpose:

| Mechanism | Where | Notes |
|---|---|---|
| **C# `event`** | `SpecialTiles.Triggered` (`Action<ApostleState, SpecialTileType, int>`) and `SpecialTiles.Respawned` | `Match` subscribes to `Triggered` to record a `MatchEffect`. |
| **Result enum** | `TurnEvent` (return value of `TurnTracker.EndTurn` and `Match.EndTurn`) | Not an event in the C# sense. It is "what happened", returned to the caller. |
| **Polled log** | `MatchEffect` with `Match.RecentEffects` and `EffectCount` | Also not a C# event. A list of the last 16 entries plus a counter. The view polls it. |

Why polling instead of events: the same state must be reproducible from a snapshot on a client that never
ran the rules. Events do not survive a network hop. Counters stored in the state do.

### 6.11 Static catalogs

`CardCatalog`, `CardEffects`, `GameConstants`, `PhaseRules`, `ElementCombo`, `StandardBoard`, `QuickChat` and
`SeatColors` are static classes holding tables or pure functions. The tables are built once (static field
initialisers or a `Build()` method) and are read-only afterwards. This matters because domain reload is off in
this project (see `CLAUDE.md`): a mutable static would leak state between Play sessions. The card tables never change,
so they are safe.

### 6.12 Composition over inheritance

`Match` **has** a `Battlefield`, a `TurnTracker`, a `Deck`, an `AscensionTracker`, hands and a play context.
It does not extend anything. Behaviour comes from handing work to small collaborators:

- Damage maths: `Match` calls the static `Combat`. `Combat` does not know about `Match`.
- Card behaviour: `Match` has no big per-card `switch`. It looks up a `CardEffect`.
  (A few card-specific checks remain in `Match`, such as Wheel of Fortune and Nocturne needing a picked opponent,
  because those are about *input validation*, not the effect itself.)
- Bots: `MixedBot` composes a `SimpleBot` and a `SmartBot`. `SmartBot` composes a `SimpleBot` and reuses it for its rollouts.

### 6.13 What is NOT used

- **No deep inheritance.** The only class hierarchy is `CardEffect` and its 22 direct subclasses. Everything else
  is sealed, a struct, a static class or an enum.
- **No dependency injection framework, service locator or singleton.** A `Match` is created with `Match.Create` and passed to
  whoever needs it. The static tables are read-only data, not services.
- **No Unity types** (`Vector2`, `MonoBehaviour`, `ScriptableObject`, `Debug.Log`, `Mathf`). `HexCoord.ToPlane` uses `float`s.
  Core uses `System.Math` and `System.Random`.
- **No exceptions for normal play.** A refused move is a result code. Exceptions mean a bug or a call at the wrong time.
- **No LINQ** anywhere in `Assets/Scripts/Core` (a search for `System.Linq` finds nothing), which keeps allocations out of the hot paths.
- **No reflection or auto-registration for effects.** The `CardEffects.Build()` table is written by hand,
  so a missing card is a visible gap.

---

## 7. API reference

Signatures are copied from the source. Only the main public members are listed; `internal` members are noted
where they matter. Paths are under `Assets/Scripts/Core/` unless shown.

### 7.1 `Match` (`Match.cs`, `Match.Online.cs`, `Match.Snapshot.cs`)

**Creation**

| Member | Signature | What it does |
|---|---|---|
| `Create` | `public static Match Create(int playerCount, HexBoard board, IReadOnlyList<HexCoord> spawnTiles, Random random)` | New match with a random seat order. Apostle `i+1` spawns on `spawnTiles[i]`. |
| `Create` | `public static Match Create(int playerCount, HexBoard board, IReadOnlyList<HexCoord> spawnTiles, Random random, Deck deck)` | As above, with a prepared deck (`null` means shuffle a full deck). For tests and scripted scenarios. |
| `Create` | `public static Match Create(int playerCount, HexBoard board, IReadOnlyList<HexCoord> spawnTiles, IReadOnlyList<int> seatOrder, Random random, Deck deck = null)` | Seat order decided beforehand (from the spawn draft). `seatOrder[0]` plays first. |
| `FromSnapshot` | `public static Match FromSnapshot(HexBoard board, MatchSnapshot snapshot)` | A display-only copy for a client, or a bot's scratch match. |

**State (read)**

| Member | Type | Meaning |
|---|---|---|
| `Battlefield` | `Battlefield` | Board, special tiles and Apostles. |
| `Turns` | `TurnTracker` | Round, Phase, direction. |
| `Deck` | `Deck` | Draw and discard piles. |
| `Ascension` | `AscensionTracker` | Awakened Apostle and the Ascension tile. |
| `CurrentApostle` | `ApostleState` | Whose turn. Null between Phases and after the match. |
| `CurrentCapacity` | `TurnCapacity` | Capacity left. Null when `CurrentApostle` is null. |
| `Engagement` | `EngagementState` | `Free`, `Engaged` or `Disengaged`. |
| `EngagedTargetId` | `int` | The attacked Apostle while Engaged, else 0. |
| `PendingAttack` | `int` | ATK built up so far while Engaged. |
| `IsOver`, `WinnerId`, `EndReason` | `bool`, `int`, `MatchEndReason` | The result. `WinnerId` is 0 when nobody won. |
| `IsAwaitingPhaseStart` | `bool` | True between Phases. |
| `AttackCards` | `IReadOnlyList<ArcanaId>` | The queue, in order. |
| `LastStrikeHits` | `IReadOnlyList<StrikeHit>` | What the last Strike did to each target. |
| `RecentEffects`, `EffectCount` | `IReadOnlyList<MatchEffect>`, `int` | Screen-effect log and its counter. |
| `CardPlayCount`, `LastPlayedCard` | `int`, `ArcanaId` | A card resolved. |
| `LegendaryPlayCount`, `LastLegendaryCard`, `LastLegendaryPlayerId` | `int`, `ArcanaId`, `int` | A legendary card resolved. |
| `LastSwap`, `LastSwapTargetId` | `CardSwap`, `int` | The latest Wheel of Fortune swap. |
| `TimeStopOwnerId` | `int` | Who stopped time with The World (0 = nobody). |
| `SpawnConfig` | `SpecialTileSpawnConfig` (get and set) | Tuning for special tile spawns. |

**Actions and queries**

| Member | Signature | What it does |
|---|---|---|
| `GetHand` | `public IReadOnlyList<ArcanaId> GetHand(int apostleId)` | An Apostle's cards. Hidden info: only send to the owner. |
| `Move` | `public MoveResult Move(HexCoord destination)` | One step. Costs 2 Capacity. Not while Engaged. |
| `GetLegalDestinations` | `public void GetLegalDestinations(List<HexCoord> results)` | Tiles one step away that can be entered now. |
| `GetReachableTiles` | `public void GetReachableTiles(List<HexCoord> results)` | Every tile reachable this turn with the Capacity left. |
| `TryGetPath` | `public bool TryGetPath(HexCoord destination, List<HexCoord> path)` | Shortest walk. Each step is still its own `Move`. |
| `PlayCard` | `public CardPlayResult PlayCard(ArcanaId card, int targetId, int comboTargetId = 0)` | Put a card in the queue. A `targetId` other than 0 starts or joins an attack. |
| `PlayQueued` | `public bool PlayQueued()` | Resolve queued cards outside an attack (their ATK is lost). |
| `ReturnQueuedCard` | `public bool ReturnQueuedCard(int index)` | Take a queued card back and refund its CAP. |
| `ReorderQueuedCard` | `public bool ReorderQueuedCard(int from, int to)` | Change queue order. |
| `Strike` | `public bool Strike(out AttackOutcome outcome)` | Resolve the attack on every adjacent living Apostle. Needs Engaged. |
| `GetAttackTargets` | `public void GetAttackTargets(List<ApostleState> results)` | Who a Strike would hit. |
| `EndTurn` | `public TurnEvent EndTurn()` | Resolve anything waiting, draw, go on to the next turn or Phase end. |
| `GetNextPhaseChooserId` | `public int GetNextPhaseChooserId()` | Who picks the direction (lowest Vessel). |
| `BeginNextPhase` | `public void BeginNextPhase(TurnDirection direction)` | Start the next Phase and respawn special tiles. |
| `RefreshGameState` | `public bool RefreshGameState()` | Re-check Awakening, eliminations and win conditions. Returns `IsOver`. |
| `IsComboTriggered` | `public bool IsComboTriggered(Element element)` | Has this element's combo fired (queue included). |
| `GetElementsPlayedThisTurn` | `public int GetElementsPlayedThisTurn(Element element)` | Cards of this element this turn, queue included. |
| `GetCapacityPreview` | `public int GetCapacityPreview(int apostleId)` | Capacity this Apostle's next turn would start with. |
| `NeedsComboTarget` | `public bool NeedsComboTarget(ArcanaId card, int targetId)` | Whether the UI must ask for an opponent first. |
| `Attack` | `public AttackResult Attack(int targetId, int totalAttack, out AttackOutcome outcome)` | **Low-level**, kept for tests. Players use `PlayCard` and `Strike`. |
| `CaptureSnapshot` | `public MatchSnapshot CaptureSnapshot(int viewerId, int sequence = 0)` | Save what this viewer may know. 0 = everything. |
| `ApplySnapshot` | `public void ApplySnapshot(MatchSnapshot snapshot)` | Load a snapshot of the same match into this copy. |

All turn actions call `RequireActiveTurn()` and throw `InvalidOperationException` if the match is over or between Phases.

### 7.2 `Battlefield`, `HexBoard`, `HexCoord`

| Member | Signature | What it does |
|---|---|---|
| `Battlefield` ctor | `public Battlefield(HexBoard board, SpecialTiles specialTiles = null)` | |
| `Board`, `Specials`, `Apostles` | `HexBoard`, `SpecialTiles`, `IReadOnlyList<ApostleState>` | |
| `GetApostleAt` | `public ApostleState GetApostleAt(HexCoord tile)` | Who stands there, or null. |
| `IsOccupied` | `public bool IsOccupied(HexCoord tile)` | |
| `CanSpawnAt` | `public bool CanSpawnAt(HexCoord tile)` | A free edge tile. |
| `AddApostle` | `public void AddApostle(ApostleState apostle)` | |
| `TryMove` | `public MoveResult TryMove(ApostleState apostle, HexCoord destination, TurnCapacity capacity)` | The movement rule. Triggers a special tile. |
| `GetLegalDestinations` | `public void GetLegalDestinations(ApostleState apostle, TurnCapacity capacity, List<HexCoord> results)` | |
| `GetReachableTiles` | `public void GetReachableTiles(ApostleState apostle, TurnCapacity capacity, bool hasClosedTile, HexCoord closedTile, List<HexCoord> results)` | |
| `TryGetPath` | `public bool TryGetPath(ApostleState apostle, TurnCapacity capacity, bool hasClosedTile, HexCoord closedTile, HexCoord destination, List<HexCoord> path)` | |
| `GetAttackTargets` | `public void GetAttackTargets(ApostleState attacker, List<ApostleState> results)` | Living Apostles on adjacent tiles. |
| `HexBoard` ctor | `public HexBoard(IEnumerable<HexCoord> tiles)` | |
| `HexBoard.FromRows` | `public static HexBoard FromRows(IReadOnlyList<string> rows, int firstColumnQ)` | Build from text rows. |
| `HexBoard` members | `TileCount`, `Tiles`, `EdgeTiles`, `Contains(HexCoord)`, `IsEdge(HexCoord)`, `GetNeighborsOnBoard(HexCoord)`, `IsConnected()` | |
| `HexCoord` ctor | `public HexCoord(int q, int r)` | Fields `Q`, `R`; property `S`. |
| `Neighbor` | `public HexCoord Neighbor(int direction)` | One of 6 neighbours (`DirectionCount = 6`). |
| `Distance` | `public static int Distance(HexCoord a, HexCoord b)` | In tiles. |
| `AreAdjacent` | `public static bool AreAdjacent(HexCoord a, HexCoord b)` | Distance 1. |
| `ToPlane` / `FromPlane` | `public void ToPlane(float hexSize, out float x, out float y)` / `public static HexCoord FromPlane(float x, float y, float hexSize)` | Hex to flat plane and back. |

### 7.3 `ApostleState`

| Member | Signature | What it does |
|---|---|---|
| ctor | `public ApostleState(int id, HexCoord startPosition, int startingSouls)` | Vessel starts at 50. |
| `Id`, `Position`, `Vessel`, `Souls`, `Corruption`, `Shield`, `TurnsStarted` | `int` / `HexCoord`, private setters | |
| `TimedEffects` | `IReadOnlyList<TimedEffect>` | |
| `Defense` | `int` | `Shield` plus active timed DEF. |
| `IsEliminated`, `IsCorrupted`, `IsSoullocked`, `HasFullVessel`, `HasMaxSouls` | `bool` | Vessel 0 or less; Corruption 5 or more; same as corrupted; Vessel 50 or more; Souls 20 or more. |
| `MoveTo` | `public void MoveTo(HexCoord destination)` | Sets position only. Legality is checked elsewhere. |
| `TakeDamage` | `public void TakeDamage(int amount)` | Never below 0. |
| `Heal` | `public int Heal(int amount)` | Returns the amount healed. |
| `AddSouls` / `LoseSouls` | `public int AddSouls(int amount)` / `public int LoseSouls(int amount)` | Cap 20. Reaching 0 adds 5 Corruption. |
| `AddCorruption` | `public int AddCorruption(int amount)` | Cap 15. Returns the amount gained. |
| `ReduceCorruption` | `public void ReduceCorruption(int amount)` | |
| `AddShield`, `ClearShield`, `ReduceShield` | `public void AddShield(int amount)`, `public void ClearShield()`, `public void ReduceShield(int amount)` | |
| `AddTimedEffect` | `public void AddTimedEffect(TimedEffectKind kind, int amount, int ownTurns, int delayTurns = 0)` | |
| `AbsorbAttack` | `public int AbsorbAttack(int attack)` | Spend DEF. Returns the damage that got through. |
| `GetTimedTotal` | `public int GetTimedTotal(TimedEffectKind kind)` | Sum of active effects of a kind. |
| `BeginTurn` | `public void BeginTurn()` | Count the turn, clear the shield, drop expired effects. |
| `GetCorruptionDamage` / `ApplyCorruptionDamage` | `public int GetCorruptionDamage()` / `public int ApplyCorruptionDamage()` | |

### 7.4 Turns, Capacity, Phase

| Member | Signature | What it does |
|---|---|---|
| `TurnTracker` ctor | `public TurnTracker(IReadOnlyList<int> seatOrder)` | |
| `CreateRandomSeatOrder` | `public static int[] CreateRandomSeatOrder(int playerCount, Random random)` | Fisher-Yates shuffle of ids 1..N. |
| `RoundNumber`, `Phase`, `Direction`, `IsAwaitingPhaseStart`, `CurrentApostleId` | | `CurrentApostleId` throws while awaiting a Phase start. |
| `CreateTurnCapacity` | `public TurnCapacity CreateTurnCapacity()` | |
| `EndTurn` | `public TurnEvent EndTurn(IReadOnlyList<ApostleState> apostles)` | |
| `BeginNextPhase` | `public void BeginNextPhase(IReadOnlyList<ApostleState> apostles, TurnDirection direction, int firstApostleId = 0)` | |
| `GetLowestVesselApostleId` | `public int GetLowestVesselApostleId(IReadOnlyList<ApostleState> apostles)` | |
| `GetRemainingTurns`, `GetDisplayTurns`, `GetRoundOrder`, `GetLivingSeatOrder` | each takes `(IReadOnlyList<ApostleState> apostles, List<int> result)` | For the turn-order UI. |
| `PhaseRules.GetPhase` | `public static int GetPhase(int roundNumber)` | |
| `PhaseRules.GetBaseCapacity` | `public static int GetBaseCapacity(int phase)` | |
| `PhaseRules.GetBaseCapacityForRound` | `public static int GetBaseCapacityForRound(int roundNumber)` | |
| `TurnCapacity` | `Maximum`, `Remaining`, `public TurnCapacity(int maximum)`, `public bool CanSpend(int amount)`, `public void Spend(int amount)` | |

### 7.5 Special tiles and Ascension

| Member | Signature | What it does |
|---|---|---|
| `SpecialTiles.Active` | `IReadOnlyDictionary<HexCoord, SpecialTileType>` | Unused tiles. |
| `CreateRandom` | `public static SpecialTiles CreateRandom(HexBoard board, Random random, int countPerType = GameConstants.SpecialTilesPerType)` | |
| `Add` | `public void Add(HexCoord tile, SpecialTileType type)` | Also see `CountOf` and `PlacedCountOf`. |
| `TryTrigger` | `public bool TryTrigger(ApostleState apostle)` | Use the tile under an Apostle if it would do something. |
| `Respawn` | `public void Respawn(IReadOnlyList<SpawnedTile> planned)` | Replace the set at Phase start. |
| `Replenish` | `public int Replenish(HexBoard board, Random random, Func<HexCoord, bool> isBlocked)` | Bring back used tiles. |
| Events | `public event Action<ApostleState, SpecialTileType, int> Triggered;` and `public event Action<IReadOnlyList<SpawnedTile>> Respawned;` | |
| `SpecialTileSpawner.Plan` | `public static List<SpawnedTile> Plan(HexBoard board, IReadOnlyList<ApostleState> apostles, bool hasAscensionTile, HexCoord ascensionTile, Func<HexCoord, bool> isBlocked, IReadOnlyCollection<int> previousTargets, SpecialTileSpawnConfig config, int seed)` | |
| `SpecialTileSpawner.MixSeed` | `public static int MixSeed(int drawn, int phase)` | |
| `AscensionTracker` | `AwakenedId`, `HasAwakened`, `Tile`, `public void Update(Battlefield battlefield, ApostleState priority, Random random)`, `public bool HasAscended(Battlefield battlefield)` | |

### 7.6 Cards

| Member | Signature | What it does |
|---|---|---|
| `CardCatalog.All` | `IReadOnlyList<CardDefinition>` | 22 cards in `ArcanaId` order. |
| `CardCatalog.DeckSize` | `int` | 63. |
| `CardCatalog.Get` | `public static CardDefinition Get(ArcanaId id)` | Throws for an unknown id. |
| `CardDefinition` | `Id`, `Name`, `Element`, `Attack`, `Defense`, `Cap`, `Count`, `Effect`, `Rarity`; ctor `public CardDefinition(ArcanaId id, string name, Element element, int attack, int defense, int cap, int count, string effect)`; `public static CardRarity GetRarity(int count)` | Immutable. |
| `CardEffects.Get` | `public static CardEffect Get(ArcanaId id)` | The shared effect for a card. |
| `CardEffect` | `public virtual bool ReducesCorruption`, `public virtual int AttackBonus`, `public virtual int GetAttackPreview(int phase, int sameBefore)`, `public abstract void OnPlayed(CardPlayContext context)` | |
| `CardAttack.Of` | `public static int Of(ArcanaId card)` | Printed ATK plus effect bonus. |
| `Deck` | `CreateFull(Random)`, `CreateStacked(IReadOnlyList<ArcanaId> topFirst, Random random)`, `DrawCount`, `DiscardCount`, `DiscardPile`, `public bool TryDraw(out ArcanaId card)`, `public void Discard(ArcanaId card)` | |
| `Hand` | `Cards`, `Count`, `IsOverLimit`, `Add(ArcanaId)`, `Contains(ArcanaId)`, `Remove(ArcanaId)`, `ReplaceAt(int index, ArcanaId card)`, `DiscardAllTo(Deck deck)` | |

`CardPlayContext` is what an effect may do. `Match` creates and owns it, and its constructor is `internal`.

| Member | What it does |
|---|---|
| `Player`, `Apostles`, `Target`, `PickedTarget`, `Phase`, `IsAttacking` | Read the situation. |
| `CountPlayedInAttack(ArcanaId card)` | Copies of a card already in this attack. |
| `CorruptionReducersPlayedThisTurn` | For Strength. |
| `AddToAttack(int amount)` | Add ATK. Only while attacking. |
| `ArmExecute(int vesselBelow)`, `ArmEmperor()` | Arm an execute (Death) or the Emperor's doubling for Strike. |
| `EndTurnAfterThisCard()`, `SkipRestOfRound()` | Temperance and The World. |
| `SwapRandomCardWith(ApostleState other)` | Wheel of Fortune. |
| `AddCapacityThisTurn(int amount)` | The Hermit. |
| `DrawCardAtTurnEnd()` | The High Priestess. |
| `MarkStrengthAwaitingPartner()` | Strength. |

### 7.7 Combat

| Member | Signature |
|---|---|
| `Combat.GetDamage` | `public static int GetDamage(int totalAttack, int targetDefense)` |
| `Combat.Resolve` | `public static AttackOutcome Resolve(ApostleState attacker, ApostleState target, int totalAttack)` |
| `Combat.ResolveHit` | `public static AttackOutcome ResolveHit(ApostleState attacker, ApostleState target, int attack)` |
| `Combat.GetShare` | `public static int GetShare(int totalAttack, int targetCount, int index)` |
| `StrikeBreakdown.SplitAttack` | `public static int[] SplitAttack(int total, IReadOnlyList<int> weights)` |
| `StrikeBreakdown.DamagePerCard` | `public static int[] DamagePerCard(IReadOnlyList<int> shares, int damage)` |
| `ActiveBuffs.Collect` | `public static void Collect(ApostleState apostle, List<ActiveBuff> results)` |
| `ActiveBuffs.Describe` | `public static string Describe(ActiveBuff buff)` |
| `TimedEffect.IsActiveOn` | `public bool IsActiveOn(int turn)` |

### 7.8 Commands and snapshots

| Member | Signature | What it does |
|---|---|---|
| `MatchCommand.EncodedSize` | `public const int EncodedSize = 9` | |
| Factories | `ChooseDirection(TurnDirection)`, `Move(HexCoord)`, `PlayCard(ArcanaId card, int targetId = 0, int comboTargetId = 0)`, `Strike()`, `EndTurn()`, `ReturnCard(int index)`, `ReorderQueue(int from, int to)`, `PlayQueued()` | All are `public static MatchCommand`. |
| `Encode` | `public void Encode(byte[] buffer, int offset)` | |
| `TryDecode` | `public static bool TryDecode(byte[] buffer, int offset, out MatchCommand command)` | |
| `MatchCommands.GetActorId` | `public static int GetActorId(Match match)` | |
| `MatchCommands.Apply` | `public static CommandResult Apply(Match match, int senderId, MatchCommand command)` | |
| `MatchSnapshot.ToBytes` | `public byte[] ToBytes()` | |
| `MatchSnapshot.FromBytes` | `public static MatchSnapshot FromBytes(byte[] bytes)` | `null` if damaged or another version. |
| `MatchSnapshot.HiddenCard` | `public const ArcanaId HiddenCard = (ArcanaId)0` | Placeholder for a hidden card. |

### 7.9 Bots

| Member | Signature | What it does |
|---|---|---|
| `IBot` | `string Name { get; }`, `BotAction Decide(Match match)` | |
| `SimpleBot.Apply` | `public static bool Apply(Match match, BotAction action)` | Carries out an action. `false` if refused. |
| `SimpleBot`, `SmartBot`, `MixedBot` | each has `Name` and `Decide(Match)`. `MixedBot` ctor: `public MixedBot(double smartShare, int seed)` | |
| `BotFactory.Create` | `public static IBot Create(BotDifficulty difficulty, int seed)` | |
| `BalanceSimulator.Run` | `public static BalanceReport Run(int players, int matches, int seed)` and `public static BalanceReport Run(int players, int matches, int seed, IBot bot)` | |
| `BalanceReport` | `ToText()`, `ToCsv()`, plus public data fields | |
| `TurnTimer.GetTurnKey` | `public static int GetTurnKey(Match match)` | A number that changes whenever someone new must act. |

---

## 8. Key constants

All in `Assets/Scripts/Core/GameConstants.cs`. Change them only with the team's approval. They are the rulebook.

| Constant | Value | Meaning |
|---|---|---|
| `MinPlayers`, `MaxPlayers` | 2, 6 | |
| `StartingVessel`, `MaxVessel` | 50, 50 | Hit points. 0 means eliminated. |
| `SoulsToAwaken` | 20 | Reaching it Awakens. Also the Souls cap. |
| `StartingHandSize`, `MaxHandSize` | 5, 7 | Over 7 at turn end costs 1 Corruption (`HandOverLimitCorruption`). |
| `CardsDrawnPerTurn` | 1 | Drawn at the end of the turn. |
| `MoveCapacityCost` | 2 | Capacity per step. |
| `RoundsPerPhase` | 3 | |
| `Phase1Capacity`, `Phase2To3Capacity`, `Phase4PlusCapacity` | 8, 12, 15 | Base Capacity. |
| `CorruptionThreshold` | 5 | Corrupted and Soullocked at or above this. |
| `SevereCorruptionThreshold` | 10 | Heavier damage. |
| `MaxCorruption` | 15 | |
| `CorruptedDamage`, `SevereCorruptionDamage` | 2, 4 | Vessel damage at each turn start. |
| `ZeroSoulCorruption` | 5 | Gained the moment Souls hit 0. |
| `ZeroSoulDamageMultiplier` | 2 | Corruption damage multiplier at 0 Souls. |
| `SpecialTilesPerType` | 3 | Heal, Purify, Soul. |
| `HealTileAmount`, `PurifyTileAmount`, `SoulTileAmount` | 5, 1, 3 | |
| `SoulsStolenPerAttack` | 1 | Per target whose DEF breaks. |
| `AttackCorruption` | 1 | The attacker gains this once per Strike that breaks DEF. |
| `GetStartingSouls(int playerCount)` | 13, 9, 7, 6, 5 for 2 to 6 players | Throws outside 2 to 6. |

Card numbers (ATK, DEF, CAP, copies) are in `CardCatalog`, from the rulebook. Combo bonuses are in `ElementCombo`.
Per-card numbers (for example `SunEffect.HealAmount`) are `const`s on each effect class.

---

## 9. Testing

### 9.1 Setup

- Tests are in `Assets/Tests/EditMode/`, namespace `SoulBind.Tests.EditMode`, plain NUnit `[Test]` and `[TestCase]`.
- `Tests.asmdef` is Editor-only and references `Soulbind.core`, `UnityEngine.TestRunner`,
  `UnityEditor.TestRunner` and NUnit. It has `"autoReferenced": false`.
- Because Core has no Unity types, no test needs a scene or a `GameObject`.
- Tests are deterministic: they pass a seeded `new Random(n)` and, when hands matter, a stacked deck.

### 9.2 Files by area

| Area | Test files |
|---|---|
| **Board and movement** | `HexCoordTests`, `HexBoardTests`, `BattlefieldTests`, `MoveReachTests` |
| **Apostle numbers** | `ApostleStateTests`, `ActiveBuffsTests`, `DefenseDepletionTests` |
| **Turns and phases** | `TurnTrackerTests`, `TurnCapacityTests`, `PhaseRulesTests`, `TurnTimerTests` |
| **Match flow** | `MatchTests`, `GameConstantsTests`, `MatchOnlineTests`, `TutorialMatchTests` |
| **Combat** | `CombatTests`, `StrikeBreakdownTests`, `MultiTargetStrikeTests` |
| **Cards (data, deck, hand, combos)** | `CardCatalogTests`, `DeckAndHandTests`, `ElementComboTests` |
| **Cards (play flow)** | `CardPlayTests`, `CardFixTests` |
| **Card effects** | `CardEffectTests`, `CardEffectBatchATests`, `CardEffectBatchBTests`, `CardEffectBatchCTests`, `CardEffectBatchDTests` |
| **Special tiles, Ascension, spawning** | `SpecialTilesTests`, `SpecialTileSpawnerTests`, `SpecialTileReplenishTests`, `AscensionTests`, `SpawnPlannerTests`, `SpawnDraftTests` |
| **Commands and snapshots** | `MatchCommandTests`, `MatchSnapshotTests` |
| **Bots** | `SimpleBotTests`, `SmartBotTests`, `BotDifficultyTests`, `BalanceSimulatorTests` |
| **Small systems** | `QuickChatTests`, `SeatColorsTests` |

The `CardEffectBatch*Tests` files are named by the order the cards were built in, not by theme.

### 9.3 Writing a new rules test

Pattern: **build a match, set up a known situation, call the public rules method, assert the numbers.**
Do not assert on private state. Use the public API.

The helper in `Assets/Tests/EditMode/CardEffectBatchATests.cs` stacks the deck so every Apostle gets the hand you choose:

```csharp
// Every Apostle gets the same 5-card hand, so the tests do not depend on who plays first.
// The draw pile after dealing is all Magicians.
private static Match MatchWithHand(int players, params ArcanaId[] hand)
{
    Assert.AreEqual(GameConstants.StartingHandSize, hand.Length, "Give exactly 5 cards");

    var stack = new List<ArcanaId>();
    foreach (ArcanaId card in hand)
    {
        for (int p = 0; p < players; p++)
            stack.Add(card);
    }
    for (int i = 0; i < 10; i++)
        stack.Add(ArcanaId.Magician);

    HexBoard board = StandardBoard.Create();
    return Match.Create(players, board, SpawnPlanner.PickSpread(board, players), new Random(1),
        Deck.CreateStacked(stack, new Random(2)));
}

private static void Play(Match match, ArcanaId card, int targetId = 0)
{
    Assert.AreEqual(CardPlayResult.Success, match.PlayCard(card, targetId), $"Playing {card}");
    // Cards played outside an attack wait in the queue: confirm them, like the PLAY button.
    if (match.Engagement == EngagementState.Free && match.AttackCards.Count > 0)
        match.PlayQueued();
}
```

And the test for The Sun, from the same file:

```csharp
[Test]
public void Sun_ReducesOneCorruptionAndHealsTwo()
{
    Match match = MatchWithHand(2, ArcanaId.Sun, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool, ArcanaId.Fool);
    ApostleState player = match.CurrentApostle;
    player.AddCorruption(3);
    player.TakeDamage(10);

    Play(match, ArcanaId.Sun);

    Assert.AreEqual(2, player.Corruption);
    Assert.AreEqual(42, player.Vessel);
}
```

A command test (`Assets/Tests/EditMode/MatchCommandTests.cs`) shows the same style for the network layer:

```csharp
[Test]
public void ACommandFromSomeoneElse_IsIgnored()
{
    Match match = NewMatch();
    int current = match.CurrentApostle.Id;

    CommandResult result = MatchCommands.Apply(match, SomeoneElse(match), MatchCommand.EndTurn());

    Assert.AreEqual(CommandResult.NotYourTurn, result);
    Assert.AreEqual(current, match.CurrentApostle.Id, "The turn did not change");
}
```

Tips:

- **Set up state with the public API** (`player.AddCorruption(3)`, `player.TakeDamage(10)`) instead of playing a long game.
- **Cards played outside an attack wait in the queue.** Call `match.PlayQueued()` (or `EndTurn`) before asserting on their effect.
- **Pin the randomness.** Pass `Deck.CreateStacked(...)` when the hand matters. Use a fixed seed otherwise.
- **Test the refusal as well as the success.** Assert the exact result code (`CardPlayResult.NotEnoughCapacity` and so on) and that nothing changed.
- **State a client must see needs a snapshot test.** Add a round trip to `MatchSnapshotTests`
  (`ThroughBytes(host.CaptureSnapshot(0))`, then `Match.FromSnapshot`, then compare).
- **Helpers are private to each test file.** `MatchWithHand` exists in several batch files. Copy the one you need.

### 9.4 Running the tests

In the Unity Editor:

1. Open **Window > General > Test Runner**.
2. Choose the **EditMode** tab.
3. Click **Run All**, or select a fixture or a single test and click **Run Selected**. You can filter by name in the search box.
4. A red test shows its assertion message and a stack trace. Double-click it to jump to the code.

From `CLAUDE.md`: the Unity Editor is usually open on this project, and a batch-mode run does not work while the
Editor has the project open. Use the Test Runner window. Runtime errors are in `Logs/Editor.log`.

Run the whole EditMode suite before you commit a Core change. It is fast.

---

## 10. How to add things

<a id="10-how-to-add-things"></a>

### 10.1 Add a new card

Say you are adding a card called "Hunger". The id and numbers here are made up.

1. **Add the id.** In `Assets/Scripts/Core/Cards/ArcanaId.cs`, add `Hunger = 22` at the **end**.
   Never insert it in the middle and never renumber. The number is saved and sent over the network.
2. **Add the definition.** In `Assets/Scripts/Core/Cards/CardCatalog.cs`, append
   `new CardDefinition(ArcanaId.Hunger, "Hunger", Element.X, atk, def, cap, copies, "rule text")`
   at the **end of the array**. The array index must equal the enum value (a test checks this).
   Rarity comes from `copies` (4 or more is Common, 2 to 3 Epic, 1 Legendary). Stats come from the rulebook.
3. **Write the effect**, if it does anything beyond ATK, DEF and CAP. Create
   `Assets/Scripts/Core/Cards/Effects/HungerEffect.cs`:
   ```csharp
   namespace SoulBind.Core
   {
       /// <summary>Hunger: "..." (copy the rule text)</summary>
       public sealed class HungerEffect : CardEffect
       {
           public const int SomeAmount = 2;   // a named const, not a magic number

           public override void OnPlayed(CardPlayContext context)
           {
               context.Player.Heal(SomeAmount);
           }
       }
   }
   ```
   Override `ReducesCorruption`, `AttackBonus` or `GetAttackPreview` only if they apply.
4. **Register it.** In `Assets/Scripts/Core/Cards/Effects/CardEffects.cs`, add
   `effects[(int)ArcanaId.Hunger] = new HungerEffect();` inside `Build()`.
5. **Needs something `CardPlayContext` cannot do?** Add a method on the context and an `internal` method on `Match`
   that does the work. Keep the effect free of direct `Match` access. If the card needs state that lasts between
   plays (like `_emperorArmed`), follow step 5 of "Add a rule" below (snapshot fields).
   If it needs a new timed buff, append a value to the **end** of `TimedEffectKind`.
6. **Tests.**
   - In `CardCatalogTests.cs`, update the hard-coded counts (it asserts 22 cards and a deck of 63). Check that the new card passes the
     "every card has a name and effect text" and "ids match positions" tests.
   - Add an effect test in the latest `CardEffectBatch*Tests.cs`, or a new file, in the style of section 9.3.
     Cover the effect itself, the CAP being charged, a refusal case, and any interaction (combos, Death or Moon-style reactions).
   - If it changes what a bot would do (an ATK bonus, a new trigger), run `BalanceSimulatorTests` and look at the report from
     `BalanceSimulator.Run` for a runaway win rate.
7. **Raise `BuildInfo.ProtocolVersion`** in `Assets/Scripts/Utility/BuildInfo.cs` and add a one-line comment saying why.
   A new card number changes what commands and snapshots can carry (`MatchCommand.TryDecode` accepts card
   numbers below `CardCatalog.All.Count`), so an older build would disagree about the rules.
8. **Outside Core** (not covered here): card art and the card slots (`Docs/AssetSlots.md`), narrator lines, and the
   per-feature note in `Docs/Features/` that this project keeps for every change.

### 10.2 Add a new rule

Example shapes: a new tile type, a new action a player can take, a new end condition, a new status.

1. **Decide where it belongs.** Per `CLAUDE.md`: anything about who wins, damage, cards or tiles goes in `SoulBind.Core` with a test.
   Views only show state.
   - A number on one Apostle: a method on `ApostleState` (with its caps).
   - A movement or placement rule: `Battlefield`.
   - Turn order, rounds, Capacity: `TurnTracker`, `PhaseRules`, `TurnCapacity`.
   - A flow rule (when something is allowed, the order things happen): `Match`.
   - A pure calculation: a static class like `Combat`.
2. **Put the number in `GameConstants`**, or on the effect class if it belongs to one card. No magic numbers in rules.
3. **Implement it with a result code.** If a player can try it and fail, return a result enum value
   (add the new value at the **end** of the enum). Do not throw for a normal refusal.
   Public `Match` actions start with `RequireActiveTurn()`.
4. **If it is a new player action**, add a `CommandKind` at the **end** of the enum and a factory on `MatchCommand`.
   Update `MatchCommand.TryDecode`, which rejects any kind above `ReorderQueue`. Add a `case` in `MatchCommands.Apply`.
   Stay inside the 9 bytes if you can (reuse `TargetId` and `ComboTargetId`).
   Add a matching `BotAction` and a `SimpleBot.Apply` branch only if bots must use it.
5. **If it adds state a client must see**, make the snapshot carry it:
   1. Add a field to `MatchSnapshot` (`MatchSnapshot.cs`).
   2. Write and read it in `ToBytes` and `FromBytes`, in the same order.
   3. Copy it in `Match.CaptureSnapshot` and back in `Match.ApplySnapshot` (`Match.Snapshot.cs`).
      Hide anything the viewer may not see, the way hands and the draw pile are hidden.
   4. Raise `MatchSnapshot.FormatVersion` (a private const near the top of `MatchSnapshot.cs`), so old bytes are rejected instead of misread.
6. **If the screen needs to react**, give the view something to diff: a counter that only goes up, or an entry in
   `MatchEffect` (add the new `MatchEffectKind` at the **end**). Do not add a C# event that only fires on the host.
7. **Check the bots still work.** `SimpleBot` and `SmartBot` must only return actions the rules accept.
   If the rule changes what is legal, update `SimpleBot`, then run `SimpleBotTests`, `SmartBotTests` and `BalanceSimulatorTests`.
   If the new state is not in the snapshot, `SmartBot`'s scratch copy will be wrong.
8. **Tests.**
   - A test for the rule in the right area file (section 9.2), covering the success path and each refusal.
   - A command test if you added a `CommandKind` (encode and decode round trip, wrong sender, wrong time).
   - A snapshot round trip test if you added state (`MatchSnapshotTests`).
   - A bot test if bot behaviour changed.
9. **Raise `BuildInfo.ProtocolVersion`** whenever the change touches commands, snapshots, card numbers, chat ids, or
   a rule that both host and client compute. A patch that only changes art or menus can keep it.
10. **Document it** in `Docs/Features/` (the team keeps one file per feature set, with the decisions and the why), and
    update `CLAUDE.md`'s "Rules at a glance" if a headline number changed.

### 10.3 Checklist before you push a Core change

- [ ] No `UnityEngine` reference (the asmdef would refuse it anyway).
- [ ] New enum values added at the end. Nothing renumbered.
- [ ] The number lives in `GameConstants` or a named `const`.
- [ ] A refusal returns a result code and changes nothing.
- [ ] Snapshot fields and `FormatVersion` updated if state was added.
- [ ] `BuildInfo.ProtocolVersion` raised if the wire changed.
- [ ] Tests added. The full EditMode suite is green in the Test Runner.

---

## 11. Things that look odd but are on purpose

<a id="11-things-that-look-odd"></a>

| You will see | Why |
|---|---|
| `Match.Attack(...)` is public, but its comment says it is for tests | Players attack through `PlayCard` plus `Strike`. `Attack` skips cards and the engage-once rule. It stays public only because tests still use it. |
| Methods that fill a `List<T>` passed in by the caller | No allocation in hot paths (bots, per-frame UI). |
| Result enums instead of exceptions | A refused move is normal gameplay. Exceptions are for bugs. |
| `MatchSnapshot.HiddenCard` equals Fool's number | It is only a placeholder. Only the count of hidden cards matters. |
| Queue-first card play (cards wait, then resolve on Strike or `PlayQueued`) | It lets the UI show the total ATK before Strike and lets a player take cards back (`ReturnQueuedCard`). A Strike also has to show cards landing one by one. |
| `MatchCommand` fields reused (`TargetId` as a queue index) | Keeps every command at 9 bytes. |
| `CardEffects.Get` is documented as possibly returning null | The table supports "no effect yet". Today all 22 cards have an effect class. |
| Comments marked `[Assumed]` in effect and combo docs | The rulebook was silent or unclear, and the team picked a reading. Check with the team before changing one. |
| `SmartBot` plays like `SimpleBot` while Engaged | A snapshot cannot copy a half-built attack exactly (the queued picks are not stored), so it only looks ahead on a Free turn with an empty queue. |
| Two version numbers (`MatchSnapshot.FormatVersion` and `BuildInfo.ProtocolVersion`) | `FormatVersion` guards the byte layout of a snapshot. `ProtocolVersion` guards the rules and numbers that two builds must agree on. Change both when you add snapshot state. |
