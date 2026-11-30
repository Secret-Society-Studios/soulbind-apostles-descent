# How the SoulBind code works

This folder explains the code of *SoulBind: Apostle's Descent* for a programmer who knows C# and some Unity
but has never opened this project. It covers how the pieces fit, the main APIs, the object-oriented design
behind them, and the reasons for the choices made. Start here, then read the chapters in order.

| Chapter | What it covers |
|---|---|
| This page | The big picture: layers, one turn end to end, game terms, where to find things |
| [01-core-rules.md](01-core-rules.md) | The rules engine (`SoulBind.Core`): match, board, cards, combat, commands, snapshots, bots, design patterns, tests |
| [02-runtime-and-online.md](02-runtime-and-online.md) | The glue: `MatchController`, menu-to-match settings, online host and client, Strike replay, audio, narrator, saved data |
| [03-ui-and-views.md](03-ui-and-views.md) | Everything on screen: `UiKit`, skins, the main menu, the match HUD and board views, input, animation, editor tools |

Feature-by-feature decisions (why a feature works the way it does, what was tried and dropped) are in
[../Features/](../Features/README.md). Look rules, palette and fonts are in [../ArtBible.md](../ArtBible.md).
Security, updates and memory are covered in [../TechPlan.md](../TechPlan.md).

---

## 1. The game in one paragraph

Two to six **Apostles** stand on a hex island. On their turn each one spends **Capacity** to walk (2 per
step) and to play **Arcana** cards. Cards attack a neighbouring Apostle or buff the player. An attack builds
up a queue of cards, then a **Strike** resolves it. Breaking an enemy's **DEF** steals **Souls**. Special
tiles heal, purify **Corruption**, or give Souls. At 20 Souls an Apostle **Awakens**, and walking onto the
**Ascension** tile then wins. You can also win by being the last one standing. Matches are played against
bots, by several people on one device, or online on a player-hosted server.

## 2. The three layers

The code is split into three layers. The arrows show which layer is allowed to call which.

```mermaid
flowchart TB
    subgraph UI["Views (Assets/Scripts/UI)"]
        Menu[MainMenuView]
        Hud[MatchHud, BoardView, TableHandsView, MatchOverlay...]
        Kit[UiKit + UiSkin / libraries]
    end
    subgraph RT["Runtime glue (Assets/Scripts/Managers, Utility)"]
        MC[MatchController]
        MS[MatchSettings]
        NET[NetworkMatch / OnlineSession]
        AUD[GameAudio, Narrator, StrikeDisplay]
    end
    subgraph CORE["Rules (Assets/Scripts/Core, SoulBind.Core, no Unity)"]
        M[Match]
        CMD[MatchCommand / MatchCommands]
        SNAP[MatchSnapshot]
        BOT[IBot: SimpleBot, SmartBot, MixedBot]
    end
    Menu -->|"MatchSettings.Set(...)"| MS
    MS --> MC
    Hud -->|"player input"| MC
    MC -->|"StateChanged event"| Hud
    MC -->|"commands"| CMD --> M
    BOT -->|"BotAction"| M
    NET <-->|"commands up, snapshots down"| MC
    M --> SNAP
```

1. **Rules (`SoulBind.Core`)** decide everything that matters: who wins, how much damage is done, what a
   card does, what a tile gives. They are a plain C# assembly with **no Unity references**. That has three
   benefits. The rules can be tested quickly outside Unity. The online host can run the one true copy of
   the match. And bots can copy a match and try moves on the copy.
2. **Runtime glue (`Managers`)** owns the live match in a scene. `MatchController` builds the `Match`,
   turns taps and drags into commands, runs bots and the turn timer, and raises `StateChanged` after every
   change. `NetworkMatch` carries commands and snapshots over the network.
3. **Views (`UI`)** only show the state. They never change a result. They compare the previous state with
   the current one to decide what to animate, so the same view code works offline and online.

The rule that holds it together: **if it changes the outcome, it goes in Core, with a test.**

## 3. One turn, end to end

What happens when you drag a card onto an enemy:

```mermaid
sequenceDiagram
    participant P as Player
    participant V as TableHandsView (view)
    participant C as MatchController (glue)
    participant R as Match (rules)
    participant O as Other views
    P->>V: drags The Chariot onto the enemy
    V->>C: asks to play the card on that target
    C->>R: MatchCommands.Apply(match, actor, command)
    R-->>C: CommandResult.Applied (or a refusal)
    C->>O: StateChanged
    O->>O: compare old and new state, animate the card, numbers, sounds
    P->>C: presses Strike
    C->>R: Strike command (resolved at once)
    C->>O: StrikeDisplay replays it card by card (input locked, at most 20 s)
```

Online, the same command is encoded into 9 bytes and sent to the host. The host checks it, applies it to
its own `Match`, and sends each player a snapshot that hides the other hands and the draw pile. The client
then raises the same `StateChanged`, and the same views animate. Chapter 02 covers this in detail.

## 4. Folder map

| Path | Holds |
|---|---|
| `Assets/Scripts/Core` | Rules: `Match` (partials `.Online`, `.Snapshot`), `Battlefield`, `HexBoard`, `HexCoord`, `ApostleState`, combat, `Cards/` (catalog, deck, hand, `Effects/`), bots, `GameConstants` |
| `Assets/Scripts/Managers` | `MatchController` (partials Chat, Profile, Strike, PreMove), `MatchSettings`, `NetworkMatch`, `OnlineSession`, `StrikeDisplay`, `GameAudio`, `Narrator`, `MatchNarration` |
| `Assets/Scripts/UI` | `UiKit`, `UiSkin`, `MainMenuView` (partials), `MatchHud`, `BoardView`, `TableHandsView`, `ActionBar`, `MatchOverlay`, `TutorialGuide`, ... |
| `Assets/Scripts/Utility` | `BuildInfo` (protocol version), `PlayerProfile`, `PlayerNames`, `TutorialProgress`, sprite factories |
| `Assets/Scripts/Editor` | `SoulBind/...` menu tools: build APK and Windows, build scenes and HUD, balance simulation, art and narrator import |
| `Assets/Tests/EditMode` | NUnit tests of the rules (they reference only `Soulbind.core`) |
| `Assets/Resources` | Skin and library assets loaded at runtime (`UiSkin`, `SoundLibrary`, `NarratorLibrary`, `FxLibrary`, ...) |

Scenes: `MainMenu.unity` (menus), then `SampleScene.unity` (the match). The menu passes its choices to the
match through the static `MatchSettings` class.

## 5. Design ideas you will see everywhere

| Idea | Where | Why |
|---|---|---|
| Pure rules assembly | `SoulBind.Core` | Testable, deterministic, the online host is the authority, bots can simulate |
| Command pattern | `MatchCommand`, `MatchCommands.Apply` | One path for taps, bots, the timer and network input. Easy to validate and send |
| Snapshot (memento) | `MatchSnapshot` | Online state sync with hidden information. Views diff snapshots |
| Strategy | `IBot` and its bots, and `CardEffect` subclasses | Swap bot brains (difficulty) and card behaviour without branching code |
| Factory | `BotFactory.Create`, static `Create(...)` on every view | One place decides what to build. Views build their own GameObjects |
| Observer | `MatchController.StateChanged` | Views react to changes without the controller knowing about them |
| Partial classes | `Match`, `MatchController`, `MainMenuView` | Split big classes by topic without inheritance |
| Composition over inheritance | Views add components at runtime. The only class hierarchy is one level of `CardEffect` | Flat, easy to follow, works with Unity's component model |
| Encapsulation | Private setters, `IReadOnlyList<T>` exposure | Only the rules can change rules state |
| Data in assets, fallbacks in code | `UiSkin` slots, `Current` libraries | Art can be missing and the game still runs with drawn shapes |

## 6. Project conventions that bite if you forget them

- **Domain reload is off.** Static fields keep their values between Play-mode runs. Reset them with
  `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` (see `MatchSettings`).
- **No `?.` on Unity objects.** Unity overrides `==` for destroyed objects, and `?.` skips that override.
  Write `x != null ? x.Y : null`.
- **Raise `BuildInfo.ProtocolVersion`** whenever commands, snapshots, card numbers or chat ids change, so
  old and new builds refuse to play together instead of going out of sync.
- **`SoulBind.Element` vs `SoulBind.Core.Element`**: two types with the same name. Write the full name.
- **Custom uGUI graphics** need `[RequireComponent(typeof(CanvasRenderer))]`.
- **Art imports:** overwrite images in place (deleting one gives it a new GUID and breaks its slot), and set
  the Sprite Mode to Single.
- **Every change gets a note** in `Docs/Features/`.

## 7. Game terms used in the code

| Term | Meaning | Code |
|---|---|---|
| Apostle | A player's piece and seat (id 1 to 6) | `ApostleState` |
| Vessel | Health, 50 at the start | `ApostleState`, `GameConstants` |
| Capacity | Points to spend per turn: 8, then 12, then 15 by Phase | `TurnCapacity`, `PhaseRules` |
| Phase | A block of 3 rounds. Each new Phase starts with a direction choice | `TurnTracker`, `TurnDirection` |
| Arcana | The 22 tarot cards | `ArcanaId`, `CardCatalog`, `CardDefinition` |
| Element | A card's family. Two of one element in a turn trigger a combo | `Element`, `ElementCombo` |
| Engagement | The attack state: free, engaged, disengaged | `EngagementState` |
| Strike | Resolving the queued attack cards at once | `Combat`, `StrikeBreakdown` |
| Corruption | Bad status: 5+ Corrupted, 10+ severe | `ApostleState`, `GameConstants` |
| Souls | Points toward Awakening (20) | `ApostleState` |
| Ascension | Awakened Apostle reaches the gold tile and wins | `AscensionTracker` |

## 8. Where do I look for...

| I want to... | Start at |
|---|---|
| Change a rule or a card | `Assets/Scripts/Core`, chapter 01 sections 10 and 11 |
| Change how bots play | `SmartBot.cs`, `SimpleBot.cs`, `BotFactory.cs`; `Docs/Features/smarter-bots.md` |
| Add a menu option that reaches the match | `MainMenuView.Setup.cs` then `MatchSettings` then `MatchController`, chapter 02 |
| Add or change a network message | `MatchCommand`, `NetworkMatch`, and raise `ProtocolVersion`, chapter 02 |
| Add a HUD widget | A view with a static `Create`, subscribe to `StateChanged`, chapter 03 |
| Add art | `Docs/AssetSlots.md`, the `UiSkin` slots, chapter 03 |
| Build the game | `SoulBind > Build Android APK...` (raise `bundleVersion` and the version code first) |
| Run the tests | Unity Test Runner, EditMode tab (batchmode can't run while the Editor is open) |
