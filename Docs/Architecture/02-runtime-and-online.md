# 02. Runtime layer and online play

Developer guide to `Assets/Scripts/Managers/**`, `Assets/Scripts/Utility/**`, and how the two scenes
start up. Read `CLAUDE.md` first for the overall picture. This file explains how the glue code works and
why it was written that way.

Two namespace notes that surprise newcomers:

- Most files in `Managers/` use `SoulBind.Managers`, but `NetworkMatch.cs` and `OnlineSession.cs` use the
  **`SoulBind.Online`** namespace (the folder is the same).
- Files in `Utility/` use `SoulBind.Utility`.

## Contents

1. [Role of this layer](#1-role-of-this-layer)
2. [MatchController](#2-matchcontroller)
3. [MatchSettings and the scene hand-off](#3-matchsettings-and-the-scene-hand-off)
4. [Online play](#4-online-play)
5. [StrikeDisplay and the Strike playback](#5-strikedisplay-and-the-strike-playback)
6. [Audio, narration and feel](#6-audio-narration-and-feel)
7. [Utility](#7-utility)
8. [Patterns used in this code base](#8-patterns-used-in-this-code-base)
9. [API reference](#9-api-reference)
10. [Common tasks](#10-common-tasks)

---

## 1. Role of this layer

The project has three layers:

```mermaid
flowchart LR
    Core["SoulBind.Core<br/>pure rules, no Unity"] --> Managers["Managers + Utility<br/>runtime glue"]
    Managers --> UI["UI and views<br/>BoardView, HUD, hands"]
    UI -- "player input (clicks)" --> Managers
    Managers -- "commands" --> Core
```

**What this layer is for.** `Managers/` owns the live `Match` object (from `Soulbind.core`), feeds it the
player's input, runs bots, runs the turn timer, talks to the network, and announces "something changed" so
the views can redraw. `Utility/` holds small device-level services: saved player data, names, colours,
build version.

**What it may do**

- Own a `Match` instance and call into Core to change it (`MatchCommands.Apply`, `Match.Create`,
  `Match.ApplySnapshot`).
- Own runtime-only state that the rules do not care about: which card is selected, which tile is marked for a
  two-tap move, pre-moves, animation state, the Strike playback.
- Talk to Unity: scenes, audio, `PlayerPrefs`, Netcode, Unity Services, haptics.
- Raise C# events for views to listen to.

**What it must not do**

- Decide rules. Who wins, how much damage a Strike does, what a card does, which tiles are legal: all of that
  belongs in `Assets/Scripts/Core` with an EditMode test. If you catch yourself writing `if (vessel <= 0)` in
  a manager, stop and look for the Core method instead.
- Let a view change the match. Views read `controller.CurrentMatch` and the controller's properties; they
  call controller methods (`ClickCard`, `TryMove`, `EndTurn`, ...) to *ask* for something. They never touch the
  `Match` directly.
- Let presentation change the result. `StrikeDisplay`, `HitStop`, camera shake and narrator lines are all
  "display only". The result of a Strike is already final before any of them play.

Why: the same rules code has to run on the host, in a bot-only offline game and in tests, and online players
must get identical results. Keeping Core free of Unity and keeping views read-only is what makes that possible
(see `Docs/TechPlan.md` section 1 for the security side).

---

## 2. MatchController

`Assets/Scripts/Managers/MatchController.cs` (about 2500 lines) is the central class of the match scene:
`public sealed partial class MatchController : MonoBehaviour`. One instance lives in `SampleScene.unity`. It is
not a singleton: views get it by Inspector reference, by `Create(...)` factory arguments, or by search.

### 2.1 Partial classes

The class is split across files so each concern is readable on its own. They are all the same class.

| File | What it holds |
|---|---|
| `MatchController.cs` | Core of the class: setup, `Update`, input, online entry points, turn timer, bots, syncing the views |
| `MatchController.Chat.cs` | Quick chat: `SayChat`, `ReceiveRemoteChat`, `ShowRemoteChat`, events `ChatShown` / `ChatSubmitted`, spam limiter (`ChatLimiter`) |
| `MatchController.Profile.cs` | Counts this player's card uses and combos and saves them to `PlayerProfile` when the match ends; `RecordAbandon` |
| `MatchController.Strike.cs` | Plays a resolved Strike card by card on screen (see [section 5](#5-strikedisplay-and-the-strike-playback)) |
| `MatchController.PreMove.cs` | Pre-moves: staging hand cards in the play queue while an opponent plays. Input only (see `Docs/Features/pre-move.md`) |

Pre-move is easy to misunderstand: a staged card exists only in the controller (`_preMoves`). The match, the
rules and the network never see it. When the player's turn comes and they press Strike, `UpdatePreMoveCommit`
plays the staged cards one at a time through the normal `ClickCard` path, so the rules and the protocol are
unchanged.

### 2.2 Inspector settings

All `[SerializeField]` fields on the controller. These are the values used when you press Play on
`SampleScene` directly, with no menu in front of it.

| Field | Meaning |
|---|---|
| `boardView`, `apostlePrefab`, `hud` (a `DevTurnHud`) | Scene references. `Start` logs an error and returns if the board view or prefab is missing |
| `playerCount` (2 to 6) | Seats. Overridden by `MatchSettings.PlayerCount` when the menu started the game |
| `seed` | 0 = a new match every time (the seed used is logged); any other number replays the same match |
| `apostleDiameter` | Size of the disc sprite made by `DiscSpriteFactory` |
| `chooseSpawns` | Whether Apostles pick their starting edge tile before turn 1 |
| `localApostleId` (1 to 6) | Which seat this screen belongs to |
| `smartBots` | `SmartBot` (looks one step ahead) or `SimpleBot`. Used only when no menu settings exist, and by the online host |
| `botActionDelay`, `botTurnStartDelay` | Pauses so a human can follow what a bot does |
| `useTurnTimer`, `turnSeconds` | Timer when started directly from the Editor (`TurnTimer` allows 30 to 60) |
| `animationSpeed`, `screenShake` | Copied to `MotionStyle.Speed` / `MotionStyle.ScreenShake` (also in `OnValidate`, so changes apply live) |
| `defenseGlowColor`, `discMoveSpeed`, `lungeDistance`, `lungeTime` | Feel of piece movement and the Strike lunge |
| `showStatPopups`, `popupFontSize` | Floating damage / heal / Soul / Corruption numbers |
| `tapTwiceToMove` | First tap marks a tile, the second moves there (prevents misclicks) |

### 2.3 Start-up

`Start()` does these things, in this order:

1. Validates `boardView` and `apostlePrefab`.
2. **If `MatchSettings.IsSet`**, copies `PlayerCount`, `LocalApostleId` and `ChooseSpawns`
   over the Inspector values. If you opened `SampleScene` directly in the Editor, `IsSet` is false and the
   Inspector wins. That is on purpose, so you can test the scene quickly.
3. Keeps the screen awake (`Screen.sleepTimeout`, restored in `OnDestroy`), calls `Narrator.BeginMatch()` and
   starts match music with `GameAudio.PlayMusic`.
4. Creates the `TurnTimer`: none in the tutorial; `OnlineTurnSeconds` online; the Match Setup choice
   (`MatchSettings.TurnSeconds`, where 0 means no timer) for an offline match started from the menu; otherwise
   the Inspector's `useTurnTimer` / `turnSeconds`.
5. Offline only: clears `PlayerNames`, puts the typed local name on the local seat, and calls
   `ApostleColors.AssignOffline`. (Online, `NetworkMatch` sets names and colours for everyone.)
6. Creates the seeded `System.Random` objects, sets `MotionStyle`, and creates helper components at runtime:
   `TableEffects`, `MatchNarration`, `FrameFx`, `TimeStopEffect`, `CardCinematic`, `FloatingNumbers`.
7. Branches:
   - **Online:** sets the role to `Waiting`, shows "Waiting for every player to arrive...", and replays any
     host message that arrived before `Start` ran (`_pendingSeat`, `_pendingDraft`, `_pendingSnapshot`).
     Returns. `NetworkMatch` later calls `StartOnlineHost` or `StartOnlineClient`.
   - **Tutorial:** `CreateViews()` then `StartTutorial()` (a hand-built match from `TutorialMatch`).
   - **Normal with `chooseSpawns`:** draws a random seat order and makes a `SpawnDraft`. `UpdateSpawnDraft`
     runs each frame until everyone has picked, then `StartMatch`.
   - **Normal without spawn choice:** `StartMatch(SpawnPlanner.PickSpread(...), null)`.

`StartMatch` calls `Match.Create(...)` and then `AfterMatchChange()`. From here on the match exists.

### 2.4 The Update loop

`Update()` is a sequence of early-returning gates. In order:

```text
if paused: return
AnimateDiscs()                       // piece movement, lunges, and the Strike playback
set Hold on TimeStop / Cinematic     // while queued cards play
PlayNewEffects() if no cards/strike  // the card lands first, then its effect shows
if camera intro or opening hands:    cancel board press, return (nobody acts, no timer)
if choosing spawns:                  UpdateSpawnDraft(), return
if phase rotation reveal:            return
UpdateTurnTimer()                    // host / offline only
UpdatePendingOnlineMove()
UpdateWalk()                         // multi-tile walking, one step per command
UpdatePreMoveCommit()
RunBots()                            // host / offline only
if not local turn, menu open, or discard list open: return
handle right-click / keyboard / touch / mouse: select tile, attack target, TapTile, ...
```

Points worth knowing:

- **Turn timer** (`UpdateTurnTimer`): `TurnTimer` (Core) counts down and says once when time runs out. On
  expiry the controller applies `EndTurn` (or "keep the current direction" while a Phase direction is awaited)
  for whoever was acting, through `MatchCommands.Apply`. A joined online player never runs this: they only
  *display* a count extrapolated from the host's last ping (`ReceiveHostTimer`, `TurnSecondsLeft`). The timer
  pauses while a Strike plays, the camera intro runs, hands are dealt or the Phase rotation shows
  (`IsTimerAdvancing`).
- **Bots** (`RunBots`): host and offline only. When the current actor is neither the local seat nor a remote
  human seat, the bot waits `_botWait`, asks `IBot.Decide(CurrentMatch)` for one action and applies it with
  `SimpleBot.Apply`. If the rules refuse the action, that bot's turn is ended so it can never get stuck. A bot is
  capped at `MaxBotActionsPerTurn` (60). Offline games from the menu build the bot with
  `BotFactory.Create(MatchSettings.Difficulty, ...)`; the online host keeps `SmartBot` or `SimpleBot` per
  `smartBots`. In the tutorial the bot only passes.
- **Walking** (`StartWalk` / `UpdateWalk`): moving to a tile further away is sent as a series of single-step
  `Move` commands, one per tile, so each step passes the same validation as any move. Online it waits for the
  host to show each step (`WalkStepTimeout` = 3 s) before giving up.
- **Input**: mouse, touch (Enhanced Touch from the Input System package, enabled in `OnEnable`) and keyboard
  moves on non-mobile platforms (`PcControls`). Right-click cancels a card selection. Escape belongs to the
  pause menu.

### 2.5 The command path: `Submit`

Every player action funnels through one private method, `Submit(MatchCommand command)`. This is the most
important method to understand.

```text
Submit(command)
  if paused                      -> Refused
  if tutorial and not allowed    -> TutorialActionBlocked event, Refused
  PrepareProfileNote(command)    // what the profile stats would gain
  if online client:
        CommandSubmitted?.Invoke(command)     // NetworkMatch sends it to the host
        NetLag.ActionSent(...)
        return Applied                         // "sent", not "accepted": the next snapshot decides
  else (offline or host):
        result = MatchCommands.Apply(CurrentMatch, MatchCommands.GetActorId(CurrentMatch), command)
        if Applied: CommitProfileNote(); LogIfOver(); AfterMatchChange()
```

Why one door: it makes offline, host and client behave the same from the UI's point of view, and it is the
single place to block input (pause, tutorial) and to record stats.

### 2.6 Events: how views learn about changes

| Event | Raised when | Typical subscriber |
|---|---|---|
| `StateChanged` | After anything that changes what the player should see | Most HUD views (`ActionBar`, `DiscardPileView`, `DrawPileView`, `DevTurnHud`, ...) |
| `MatchChanged` | Offline and on the host: the match itself changed | `NetworkMatch` (host) sends snapshots |
| `CommandSubmitted` | Online client: a command to send | `NetworkMatch` (client) |
| `DraftChanged` | Host: a spawn pick was made | `NetworkMatch` (host) |
| `SpawnSubmitted` | Online client: the player picked a starting tile | `NetworkMatch` (client) |
| `ChatShown` / `ChatSubmitted` | A chat line to show / a chat id to send | HUD / `NetworkMatch` |
| `TutorialActionBlocked` | The tutorial refused an action | `TutorialGuide` |

Two private methods produce `StateChanged`:

```csharp
// The match itself changed: online, the host sends everyone a snapshot; then the screen updates.
private void AfterMatchChange()  { MatchChanged?.Invoke(); AfterStateChange(); }

private void AfterStateChange()
{
    PrunePreMoves();
    boardView.ClearAttackMarks();
    DetectStrike();      // first: a Strike holds its eliminations back from SyncViews
    SyncViews();
    // ... special tiles, highlights, attack marks, SaveProfileIfOver ...
    Hint = BuildHint();
    StateChanged?.Invoke();
    ShowStatChanges();
}
```

The difference matters: `AfterMatchChange` means the real match was modified (so the host must tell clients);
`AfterStateChange` only means "redraw", for example when the selection changed or a snapshot arrived on a
client. A client calls `AfterStateChange` from `ReceiveSnapshot`, never `AfterMatchChange`, so a client never
re-broadcasts anything.

Views follow the "diff" rule from `CLAUDE.md`: they keep the previous state and compare it with
`controller.CurrentMatch` to decide what to animate. The controller does the same in `DetectStrike` (was the
match Engaged and now is not, with hits recorded?) and `ShowStatChanges` (compare Vessel, Souls and Corruption
with `_lastVessel` and friends).

### 2.7 Sequence: a player plays a card

```mermaid
sequenceDiagram
    participant P as Player (tap on card)
    participant H as TableHandsView / HUD
    participant C as MatchController
    participant R as MatchCommands + Match (Core)
    participant V as Views (HUD, board, hands)
    participant N as MatchNarration / GameAudio

    P->>H: tap card
    H->>C: ClickCard(card)
    C->>C: IsLocalTurn? GetUnplayableReason? attack target?
    C->>C: PlayFromHand(card, targetId, comboTargetId)
    C->>C: Submit(MatchCommand.PlayCard(...))
    C->>R: MatchCommands.Apply(match, actorId, command)
    R-->>C: CommandResult.Applied (match state changed)
    C->>C: CommitProfileNote, AfterMatchChange
    C-->>C: MatchChanged (host sends snapshots, see section 4)
    C->>C: AfterStateChange: DetectStrike, SyncViews, highlights, Hint
    C-->>V: StateChanged
    V->>V: diff old vs new state, animate (card flies to queue, numbers, glows)
    N->>N: next frame: MatchNarration diffs the match, Narrator.Say(...)
```

Notes on the diagram:

- `ClickCard` is also what drop-on-queue and pre-move commits use, so there is one rules path.
- If the card has ATK and several enemies are adjacent, the controller first sets `HasSelectedCard` and calls
  `AfterStateChange()`. The player taps a red-ringed enemy and `PlayFromHand` runs then.
- When Strike is pressed the same flow runs, but `DetectStrike` notices "was Engaged, now not, with hits" and
  starts the card-by-card playback (section 5).
- `MatchNarration` does not subscribe to `StateChanged`. It looks at the controller each frame and compares.

### 2.8 Whose turn is it: `IsLocalTurn`, `ViewerId`, online roles

- **`ViewerId`**: the Apostle whose hand and portrait the screen shows. It is always `localApostleId`
  (Pass & Play, where it followed the turn, was removed on 2026-11-30).
- **`IsLocalTurn`**: true when the screen's player may act. The match must be live and not paused, opening
  hands must not be dealing, no Strike may be playing (`!StrikeDisplay.Active`), the Phase rotation must not be
  showing, and (when bots play the others) the current Apostle must be the local one. Cards, moves and buttons
  all check it.
- **`IsLocalPhaseChooser`**: the same idea for choosing the next Phase's turn direction.
- **Online roles** (private `OnlineRole` enum): `Offline`, `Waiting` (online, not seated yet), `Host`,
  `Client`. Public views of it: `IsOnline`, `IsOnlineClient`, `IsWaitingForOnlineStart`.
  - Host: `StartOnlineHost(seats, remoteSeats)`. This screen is Apostle 1. `_remoteSeat[seat]` marks seats
    played by humans; every other seat is a bot. `IsRemoteSeat` makes `RunBots` skip them.
  - Client: `StartOnlineClient(seat, seats)`. The client's `CurrentMatch` is a copy built from the host's
    snapshots (`Match.FromSnapshot` the first time, then `ApplySnapshot`). A snapshot whose sequence number is
    not greater than `_lastSequence` is ignored.

### 2.9 Tutorial gating

`IsTutorial` is `MatchSettings.IsSet && MatchSettings.IsTutorial`. In the tutorial the `TutorialGuide` (UI)
restricts what the player may do, one step at a time:

- `TutorialActions` (`Managers/TutorialActions.cs`) is a `[Flags]` enum: `Move`, `Cards`, `Attack`, `EndTurn`,
  `ResolveCombo`, plus `None` and `All`.
- `SetTutorialActions(TutorialActions allowed)` is called by `TutorialGuide` at every step (and with `All` when
  the guide ends).
- `Submit` calls `IsAllowedInTutorial(command)`. A refused command stops any walk, raises
  `TutorialActionBlocked` (so the coach can point at its current step) and returns `Refused`.
- `SetTutorialMoveGoal(bool hasGoal, HexCoord goal)` adds one more restriction: a step only works if it brings
  the Apostle closer to the goal, so the player cannot waste the turn's Capacity.
- Profile stats, pre-moves and the turn timer are all off in the tutorial.

### 2.10 Pause and menu

`SetMenuPaused(bool)` sets `Time.timeScale` to 0 for offline play. Online play never pauses (`IsMenuOpen` is
still set so board input is blocked). The Strike playback uses a real-time watchdog, so the pause adds its
length to `_strikeDeadline`. `HitStop.Cancel()` is called first so a half-finished hit-stop slow-down is not
saved as the "time scale before pause".

### 2.11 Profile stats (partial `Profile`)

The controller counts the local player's card plays and combos (`_myCardUses`, `_myCombos`) with a two-step
"note, then commit" (`PrepareProfileNote`, `CommitProfileNote`) so a refused command adds nothing.
`SaveProfileIfOver` writes the result once through `PlayerProfile.RecordMatch`. `RecordAbandon` (called by the
Leave Match button and `OnApplicationQuit`) records a loss for a match left unfinished. Hot-seat and the
tutorial never count (`CountsForProfile`). See [section 7](#7-utility) for the on-disk "match in progress"
flag.

---

## 3. MatchSettings and the scene hand-off

### 3.1 Why a static class

`MainMenu.unity` and `SampleScene.unity` are separate scenes, and loading a scene destroys the old scene's
objects. The menu needs a way to say "four players, hard bots, 45 second turns" to a controller that does not
exist yet. `MatchSettings` (`Managers/MatchSettings.cs`) is a plain static class that survives the scene load.
It is the simplest possible hand-off: the menu writes, the controller reads once in `Start`.

```mermaid
sequenceDiagram
    participant M as MainMenu scene (MainMenuView)
    participant S as MatchSettings (static)
    participant SM as SceneManager
    participant C as MatchController (SampleScene)

    M->>S: Set(playerCount, bots, chooseSpawns, difficulty, turnSeconds)
    M->>SM: LoadScene("SampleScene")
    SM-->>C: scene loads, Start()
    C->>S: IsSet? read PlayerCount, Difficulty, ...
    C->>C: replaces its Inspector values
```

### 3.2 What it carries

| Property | Default | Notes |
|---|---|---|
| `IsSet` | false | True after any `Set*` call |
| `PlayerCount` | 4 | Clamped 2 to 6 |
| `LocalApostleId` | 1 | Always 1 for now |
| `ChooseSpawns` | true | Menu passes true; the tutorial uses false |
| `Difficulty` (`BotDifficulty`) | `Hard` | From the Match Setup popup |
| `TurnSeconds` | 45 | From the Match Setup popup. Only 0 (no timer), 30, 45 or 60 are accepted; anything else becomes 45 |
| `OnlineTurnSeconds` | 40 | Set by `SetOnline`. Only 30, 40 or 60 are accepted |
| `IsOnline` | false | Set by `SetOnline` |
| `IsTutorial` | false | Set by `SetTutorial` |

### 3.3 Who calls what

- `MainMenuView.PlayWithSetup()` (in `UI/MainMenuView.Setup.cs`) calls
  `MatchSettings.Set(_setupBots + 1, true, true, _setupDifficulty, _setupTurnSeconds)` and then
  `SceneManager.LoadScene(gameSceneName)`. `gameSceneName` is a serialized field on `MainMenuView` that
  defaults to `"SampleScene"`. The path from the button is: Play vs Bots, the Match Setup popup
  (`OpenSetup` / `StartSetup`, which saves the choices with `SaveSetup`), then (first time only, see
  `TutorialProgress`) the tutorial offer, then `PlayWithSetup`.
- `MatchSettings.Set(playerCount, chooseSpawns)` (the two-argument overload) fills in `Hard` and 45 seconds.
  Pass & Play and its `Play(bool)` entry point were removed on 2026-11-30.
- `MainMenuView.PlayTutorial()` calls `MatchSettings.SetTutorial()`: a 2-player match against a bot with
  `ChooseSpawns` off.
- `OnlineSession.JoinAsync` / `JoinByIdAsync` call `MatchSettings.SetOnline(GameConstants.MaxPlayers)` on the
  joining player. The seat count is ignored there; the host sends the real number.
- `OnlineSession.StartMatchAsync` (host only) calls `MatchSettings.SetOnline(Mathf.Max(seats, PlayerCount),
  turnSeconds)` and then loads the scene through Netcode's `SceneManager.LoadScene`, so every client follows.

### 3.4 The static reset, and why it matters

Domain reload is switched off in this project (this makes entering Play Mode much faster). With it off, Unity
does **not** reset C# static fields between Play sessions in the Editor. A static class keeps whatever the last
session left in it.

For `MatchSettings` that would be a real bug. You press Play on `SampleScene` to test something, and `IsSet`
is still `true` with last session's difficulty, tutorial flag or online flag. The controller would silently
use those instead of the Inspector values, or try to start an online match with no network.

The fix is a reset hook:

```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
private static void ResetOnPlay()
{
    IsSet = false;
    Difficulty = BotDifficulty.Hard;
    TurnSeconds = 45;
    IsOnline = false;
    IsTutorial = false;
}
```

`SubsystemRegistration` is the earliest callback, running before any scene loads, which is exactly when a reset
must happen. Other statics in this layer use the same hook: `StrikeDisplay`, `Narrator`, `GameAudio`,
`HitStop`, `UiSounds`, `MemoryCare`, `PlayerNames`, `ApostleColors`, `ProfilePortraits`, `SoundLibrary`,
`PlayerProfile`, `OnlineSession` (its cached sign-in task), `GraphicsQuality` and `Haptics` (Android only).

Rule of thumb: **any `static` field that holds mutable state needs a reset method.** The bug is invisible on a
phone build (the process always starts fresh), so it only shows up in the Editor.

`ResetOnPlay` does not reset `PlayerCount` and a few others. That is fine because every
reader checks `IsSet` first and every `Set*` method rewrites those fields.

---

## 4. Online play

### 4.1 The pieces

```mermaid
flowchart TB
    subgraph Services["Unity services"]
        Auth["Authentication (anonymous)"]
        Lobby["Lobby (room list, join code, player properties)"]
        Relay["Relay (connection without opening ports)"]
    end
    OS["OnlineSession<br/>room lifecycle"] --> Services
    OS --> NM["NetworkManager + UnityTransport<br/>created at run time"]
    NMatch["NetworkMatch<br/>NetworkBehaviour, in SampleScene"] --> NM
    NMatch <--> MC["MatchController"]
    NL["NetLag<br/>measurements only"] -.-> NMatch
```

There are three layers:

1. **`OnlineSession`** (`Managers/OnlineSession.cs`): everything about the *room*, from pressing Host or Join in
   the menu until the player leaves.
2. **Netcode for GameObjects** (2.13): the actual connection, RPCs and scene sync.
3. **`NetworkMatch`** (`Managers/NetworkMatch.cs`): the glue between Netcode and `MatchController` while a
   match runs.

### 4.2 OnlineSession: rooms, lobby and Unity services

What it actually uses (checked in the code):

- **Unity Services Core and Authentication**: `UnityServices.InitializeAsync()` then
  `AuthenticationService.Instance.SignInAnonymouslyAsync()`. Nobody has an account; each install is an
  anonymous player. In the Editor it first calls `SwitchProfile(...)` with a random name, so several
  Multiplayer Play Mode players on one computer each get their own identity.
- **Unity Multiplayer Services** (`Unity.Services.Multiplayer`, the `ISession` API,
  `MultiplayerService.Instance.CreateSessionAsync`, `JoinSessionByCodeAsync`). A session combines:
  - **Lobby**: the room itself, with a name, a **join code** (`Code`), public or private (`IsPrivate`),
    `MaxPlayers = GameConstants.MaxPlayers`, a lock flag, and per-player *properties*. The code uses player
    properties named `name`, `ready`, `portrait`, `color`, `colorRequest`, plus reserved `avatar_` seat keys.
  - **Relay**: added with `.WithRelayNetwork()` on `SessionOptions`. The host does not need open ports, and
    players join from any network.
  - The session starts Netcode by itself: the host as host, everyone else as client.
- **Netcode `NetworkManager` + `UnityTransport`**, created in code by `EnsureNetworkManager()` the first time
  it is needed, with `EnableSceneManagement = true`, and kept with `DontDestroyOnLoad`. No scene needs a
  hand-placed NetworkManager.

If the room exists but Netcode did not start, `AfterEntering` logs a hint to check that Relay and Lobby are
enabled in the Unity Cloud dashboard.

Lifecycle:

| Step | Method | Notes |
|---|---|---|
| Get the object | `OnlineSession.GetOrCreate()` | Creates a `DontDestroyOnLoad` GameObject on first call and assigns `Instance` |
| Host | `HostAsync(bool isPrivate, string name)` | Sign in, make the `NetworkManager`, `CreateSessionAsync` |
| Join by code | `JoinAsync(string code)` | Trims and upper-cases the code |
| Join from list | `JoinByIdAsync(string id)` | Id comes from `FindRoomsAsync` |
| Room list | `static FindRoomsAsync(List<RoomInfo>)` | Public rooms with a free seat that have not started |
| Lobby state | `GetRoomPlayers`, `EveryoneReady`, `LocalReady`, `SetReadyAsync`, `SetAvatarColorAsync`, `SetSeatCount`, `SharePortrait` | Used by `MainMenuView.Lobby.cs` and friends |
| Start | `StartMatchAsync(gameSceneName, seats, turnSeconds)` | Host only; see below |
| Leave | `Leave()` / `static LeaveIfActive()` | Shuts down Netcode and leaves the session |

Async methods that can fail return `Task<string>`: `null` means success, otherwise the string is an error
message for the menu to show. They catch exceptions and do not throw to the UI. Sign-in is shared
(`SignInAsync` keeps one in-flight `Task`) so the host button and the room list can start at the same moment
without a second, throwing sign-in.

**Starting a match** (`StartMatchAsync`) is careful, because several things can race:

1. Check everyone's connection and ready state (`EveryoneConnected`, `EveryoneReady`), that seat count and colour
   saves have finished, and that no start is already running.
2. Lock the room (`IsLocked = true`) and save, then refresh and *re-check*. A late joiner admitted just before
   the lock reached Lobby would otherwise be missed.
3. Verify each player's requested colour was confirmed by the host.
4. `MatchSettings.SetOnline(...)` and `network.SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single)`.
5. If the load did not start, unlock the room again in `finally`.

**Colours** are granted by the host in `Update()` (an `async void`, polled every 0.5 s in the lobby): earlier
requests win, and existing assignments are reserved before new requests are processed.

**Ending unexpectedly.** `OnNetworkStopped` handles "the host left or the connection dropped". It stores a
reason in the static `OnlineSession.LastMessage` (the host's disconnect reason if given, else a default text),
leaves the session, clears the "match in progress" flag in `PlayerProfile` (a dropped connection is not the
player's fault and must not count as a loss), and loads scene 0, the menu. The menu shows `LastMessage` once.
**The main menu must be scene 0 in Build Settings**: `OnSceneLoaded` also uses `buildIndex != 0` to decide
that "the match scene has loaded".

### 4.3 NetworkMatch: Netcode glue in the match scene

`NetworkMatch : NetworkBehaviour` sits on a GameObject with a `NetworkObject` in `SampleScene`. The editor
menu item **SoulBind > Set Up Online** (`Editor/OnlineSetupBuilder.cs`) adds it, wires its `controller` field
and puts the scene in the Build Settings.

On `OnNetworkSpawn` it subscribes to controller events by role:

| Role | Subscribes to | Why |
|---|---|---|
| Host (`IsServer`) | `MatchChanged`, `DraftChanged`, `ChatShown`, client disconnect, scene load completed | Send snapshots, draft picks and chat; free seats; know when clients loaded |
| Client | `CommandSubmitted`, `SpawnSubmitted`, `ChatSubmitted` | Send the player's actions to the host |

`OnNetworkDespawn` unsubscribes everything. Always pair `+=` with `-=`.

### 4.4 Host-authoritative model

```mermaid
flowchart LR
    subgraph Host["Host (the only real Match)"]
        HM["MatchController<br/>Match (full truth)"]
        NMH["NetworkMatch"]
        HM <--> NMH
    end
    subgraph C1["Client A (seat 2)"]
        NMA["NetworkMatch"] --> CA["MatchController<br/>Match = copy"]
    end
    subgraph C2["Client B (seat 3)"]
        NMB["NetworkMatch"] --> CB["MatchController<br/>Match = copy"]
    end
    NMA -- "9-byte command" --> NMH
    NMB -- "9-byte command" --> NMH
    NMH -- "snapshot (A's view)" --> NMA
    NMH -- "snapshot (B's view)" --> NMB
```

- Only the host has the real `Match`. Clients keep a *copy* that every snapshot overwrites.
- Clients send **commands**, not results. A command is a `MatchCommand` encoded in exactly
  `MatchCommand.EncodedSize` = 9 bytes. Kinds: `ChooseDirection`, `Move`, `PlayCard`, `Strike`, `EndTurn`,
  `ReturnCard`, `PlayQueued`, `ReorderQueue`.
- The host replies with **per-player snapshots**: `controller.CurrentMatch.CaptureSnapshot(seat, sequence)`
  builds a `MatchSnapshot` for that seat. Their own hand is included; for everyone else only the hand *size* is.
  The draw pile is hidden. A modified client cannot read other players' cards, because they are never sent to
  it.
- The client's `Submit` returns "Applied" as soon as the command is *sent*. The truth arrives with the next
  snapshot. If the host refused the command, a fix-up snapshot corrects the client's screen.
- On the host, bots and remote humans are told apart by `_remoteSeat`. A human seat is only ever acted on
  through `ApplyRemoteCommand`.

### 4.5 One online turn

```mermaid
sequenceDiagram
    participant CL as Client (seat 2) MatchController
    participant NC as Client NetworkMatch
    participant NH as Host NetworkMatch
    participant HC as Host MatchController
    participant R as Core: MatchCommands / Match

    Note over CL: Client taps a card
    CL->>CL: Submit(PlayCard)
    CL->>NC: CommandSubmitted
    NC->>NH: SubmitCommandRpc(byte[9])
    NH->>NH: Allow(sender)? seat from connection? length == 9?
    NH->>HC: ApplyRemoteCommand(seat, bytes)
    HC->>R: MatchCommands.Apply(match, seat, command)
    R-->>HC: Applied / NotYourTurn / Refused
    alt Applied
        HC->>HC: AfterMatchChange
        HC-->>NH: MatchChanged
        NH->>NH: sequence++ then CaptureSnapshot(seat) per player
        NH->>NC: SnapshotRpc(bytes), one per player, own view
        NC->>CL: ReceiveSnapshot(bytes)
        CL->>CL: ignore if old, ApplySnapshot, AfterStateChange
        CL-->>CL: StateChanged, then views animate
    else Not applied
        NH->>NH: CanResync(sender)? send fix-up snapshot
        NH->>NC: SnapshotRpc (corrects the screen)
    end
    loop about 4 times a second
        NH->>NC: TimerRpc (unreliable): turn key, seconds left, last snapshot number
    end
```

Also notable:

- **Anything the host's own screen does** (a bot acts, the timer ends a turn, the host plays a card) goes
  through `AfterMatchChange` too, so `MatchChanged` fires and the snapshots go out. `NetworkMatch` does not care
  who caused the change.
- **Match start** (`NetworkMatch.StartMatch`): the host waits until Netcode's scene-load event has completed
  *and* every client has sent `ClientReadyRpc`. Then it counts down 5 seconds (`StartBufferSeconds`, shown on
  clients from a server-time deadline) and assigns seats in the order players connected (host = seat 1). It
  sends names (`NamesRpc`) and colours (`ColorsRpc`), then `AssignSeatRpc` to each client, and finally calls
  `controller.StartOnlineHost(seats, _remoteSeats)`. Spawn picks go out first through `DraftRpc`, then the first
  `MatchChanged` sends snapshots. A client that has not loaded within `maxWaitSeconds` (or Netcode's
  `LoadSceneTimeOut`, whichever is longer) is kicked.
- Spawn picks go `PickSpawnRpc(q, r)` to the host, which checks it is that seat's pick and the tile is legal.
  The whole pick state is re-sent as `DraftRpc(int[])`.
- Quick chat goes as `SubmitChatRpc(byte)`. The host validates the id and the spam limiter, then broadcasts
  with `ChatRpc`.

### 4.6 Security reasoning

(Full discussion: [`Docs/TechPlan.md`](../TechPlan.md), section 1.)

The threat model is "a player with a modified game". The design answers it in layers:

1. **The host is the only referee.** A client cannot tell the game it won; it can only ask. Every command goes
   through `MatchCommands.Apply`, which checks that the sender is the current actor and that the rules allow it.
2. **The seat comes from the connection, never from the message.** `rpcParams.Receive.SenderClientId` is looked
   up in `_seatByClient`. A client cannot claim to be someone else, and the command has no seat field.
3. **Command bytes must be exactly 9 long.** Anything else is dropped before decoding. Decoding itself
   (`MatchCommand.TryDecode`) can still reject bad content (`CommandResult.Malformed`).
4. **Hidden information is never sent.** Snapshots are built per seat on the host.
5. **Flood control** (4.7), so one client cannot overload the host.
6. **Version check** (4.8), so two builds that disagree about the rules never share a match.
7. **Honest limit:** the host's own game can still cheat, since it is the referee. That is normal for
   player-hosted games. Ranked play would need the same `Match` code on a dedicated server. Core has no Unity
   references, so it can run there unchanged.

### 4.7 Flood limits

All in `NetworkMatch`, on the host, as a token bucket per client (`Budget`):

| Constant | Value | Meaning |
|---|---|---|
| `MessagesPerSecond` | 8 | Refill rate (a tap-walk sends about 3 a second) |
| `Burst` | 16 | Messages allowed at once after a quiet spell |
| `DropLimit` | 64 | Dropped messages before the sender is disconnected (`Kick`) |
| `ResyncGap` | 0.25 s | Minimum gap between fix-up snapshots to one player (4 a second) |

Every server-bound RPC starts with `Allow(sender)`. Without the resync cap, a cheater could spam illegal
commands and make the host send a snapshot for each one, turning the host into an amplifier. `Kick` calls
`NetworkManager.DisconnectClient(clientId, reason)` and never kicks the host itself. The reason string shows on
the kicked player's menu through `NetworkManager.DisconnectReason`.

### 4.8 Version check: `BuildInfo.ProtocolVersion`

`Utility/BuildInfo.cs` has `public const int ProtocolVersion` (currently 13). The client sends it in
`ClientReadyRpc(PlayerNames.LocalName, BuildInfo.ProtocolVersion)`. The host compares it and, if it differs,
kicks the player with `BuildInfo.MismatchMessage(theirs)` ("Your game is out of date..." or "The host's game
is out of date..."). This happens *before* the match starts, so nobody finds out halfway through that their
rules differ.

**Raise the number by one whenever anything players send each other changes:** command layout or kinds,
snapshot format, card rules or numbers, chat ids. Art-only and menu-only patches keep it. The comment above the
constant records why each recent bump happened; add a line when you bump.

This is different from `Application.version` (`BuildInfo.GameVersion`), which is only shown on menus.

### 4.9 NetLag

`Managers/NetLag.cs` is a static diagnostics class. It never changes the match. It exists to answer "the
online game feels laggy" reports:

- Client: `ActionSent(kind, lastSequence)` is called from `Submit`; `SnapshotApplied(sequence)` is called when
  a newer snapshot arrives. The difference is the action round trip (`LastActionMs`, `AverageActionMs`).
- Host: `HostHandled(kind, clientId, milliseconds)` times each command's handling, and
  `TrackHostFrame(unscaledDeltaTime)` tracks the host's own frame rate (the host's frame rate adds directly to
  every player's delay). Slow cases are logged as `[NetLag]` lines that testers can send back.
- `HostSeats` is assigned by `NetworkMatch` on the host so `PingTo(clientId)` can be looked up per seat.
- `ShowOverlay` is a `PlayerPrefs` flag (key `showNetStats`, default on) for the stats label (`NetStatsView`).

### 4.10 Reconnect, pause and host-stall handling

There is **no reconnect**: a player who drops cannot rejoin the same match. What exists instead:

- **Host side:** `OnClientDisconnected` frees the client's budget and calls `controller.ReleaseSeat(seat)`, so
  **a bot plays that seat from now on**. The match carries on.
- **Client side:** if the connection ends, `OnlineSession.OnNetworkStopped` returns the player to the menu with
  a message, without counting a loss.
- **Online play never pauses** (`SetMenuPaused` ignores online). Every turn timer keeps running.
- **Host went quiet:** the host sends a timer ping about 4 times a second (`TimerRpc`, unreliable). If a client
  hears nothing for `HostQuietSeconds` (5 s), `WatchHost` calls `SetHostStalled(true)` and the hint area shows
  "Waiting for the host...". Android freezes a backgrounded app, so a host who switches apps stalls the whole
  match. The client cannot fix that, only explain it.
- **Missed snapshots:** each timer ping carries the latest snapshot number. If the client's last one is older,
  it asks for a fresh one with `RequestSnapshotRpc` (at most once per second on the client, and the host also
  checks `CanResync`). `OnApplicationPause(false)` (a client returning from the background) asks at once.
  `RequestSnapshotRpc` reuses the existing flood checks, so the protocol did not need to change.

---

## 5. StrikeDisplay and the Strike playback

### 5.1 The problem

Rules code resolves a Strike in one call: `Match.Strike` computes all hits, damage, stolen Souls and
eliminations at once. But a Strike is built from several queued cards, and the player should *see* each card
hit in turn, with its own damage number and sound and the Vessel bars going down card by card. If the HUD
simply read the new `Match` state, the bars would drop to the final value before the first swing, and an
eliminated Apostle would vanish before being hit.

### 5.2 The design

> Rules resolve at once. The display replays it. The replay never changes the result.

1. `DetectStrike()` (called first in `AfterStateChange`) notices the transition "was Engaged, now not, and
   `LastStrikeHits` is not empty". It records the lunge direction and calls `BeginStrikeSteps(hits)`.
2. `BeginStrikeSteps` (`MatchController.Strike.cs`) uses the **`StrikeBreakdown`** helper from Core
   (`SplitAttack(hit.Attack, cardAttacks)`, then `DamagePerCard(attack, hit.Damage)`) to split each hit's attack
   and damage across the cards that built it. The shares always add up to what really happened (a
   largest-remainder split), so the playback agrees with the rules by construction. `StrikeBreakdown` is pure
   Core code with no Unity types.
3. It then calls `StrikeDisplay.Hold(...)` for every Apostle, seeding the *shown* Vessel, Souls and DEF with the
   values from before the Strike, and `HoldHit` for each hit.
4. While `StrikeDisplay.Active` is true, anything that would give the result away asks `StrikeDisplay` first.
   The HUD calls `ShownVessel(apostle)`, `ShownSouls(apostle)` and `ShownDefense(apostle)`, which return the
   staged numbers instead of the real ones. Eliminations (`SyncViews`), the Ascension tile, narrator lines, the
   phase banner and the end screen all wait.
5. `AdvanceStrikeSteps()` (called every frame from the animation code in `Update`) swings one card at a time
   once that card has landed on the pile (`NoteCardLanded`, called by `TableHandsView`). Each swing plays
   `HitStop.Freeze`, camera trauma, squash and recoil, a damage number and a crunch sound whose pitch climbs a
   semitone per damaging hit in a row (`CrunchMaxSemitones` = 7). Strength depends on the damage: small,
   medium (3 or more, `MediumDamage`) or large (8 or more, `LargeDamage`).
6. `StrikeDisplay.Deal(...)` lowers the shown Vessel as each hit lands. `FinishStrike()` calls
   `StrikeDisplay.End()`, lets eliminated Apostles fall, redraws highlights and raises `StateChanged`.

### 5.3 Why input is locked, and why 20 seconds

`IsLocalTurn` includes `!StrikeDisplay.Active`, so during the playback the player cannot play cards, move or end
the turn. If they could, they would act on a screen that is already out of date compared to the real state
(and, online, would send commands based on it).

An animation system can always fail (a missing sprite, a state that never advances, an app sent to the
background). A locked screen that never unlocks would soft-lock the match. So there is a watchdog:
`MaxStrikeSeconds = 20f` in real (unscaled) time, stored as `_strikeDeadline`. `AdvanceStrikeSteps` calls
`FinishStrike()` when `Time.unscaledTime > _strikeDeadline`. The menu pause adds its own duration to the
deadline so time spent in the pause menu does not count. The turn timer also stops while a Strike plays
(`IsTimerAdvancing`).

On an online client the same code runs from the snapshot diff, so a client sees the same card-by-card
playback. If the client joined mid-attack and never saw the cards, `_cardAttack` falls back to a single swing.

---

## 6. Audio, narration and feel

### 6.1 GameAudio

`Managers/GameAudio.cs` is a static service for all sound. It makes one hidden `DontDestroyOnLoad` GameObject
(`EnsureSources`) holding separate `AudioSource` components:

| Source | Used for | Volume property | PlayerPrefs key |
|---|---|---|---|
| `_music` (looping) | Music | `MusicVolume` | `musicVolume` |
| `_sfx` | One-shots (`PlaySfx`, `PlaySfxSemitones`) | `SoundVolume` | `soundVolume` |
| `_voice` | Narrator, one line at a time | `NarratorVolume` | `narratorVolume` (starts at the Sounds volume until moved) |
| `_countdown` | Timer ticks | `SoundVolume` | |
| `_playerVoice` | Received player voice clips | `VoiceVolume` | `voiceChatVolume` |

There is also `MasterVolume` (`audioMasterVolume`, applied to `AudioListener.volume`). The sliders are in
`UI/SettingsPanel.cs`. Writing a volume property sets the source immediately; call `GameAudio.Save()` when the
player lets go of the slider (calling `PlayerPrefs.Save` on every slider tick is wasteful). Old installs had a
single `masterVolume` key, which is used as the starting value for music and sounds until the player moves them.

`PlayMusic(clip, fadeInSeconds)` keeps the same track going if it is already playing, and fades in through a
small `MusicFade` MonoBehaviour. `PlaySfxSemitones` pitches a clip up for the climbing combo sound. Chime
notes for the card stack and timer cues are generated in code.

### 6.2 SoundLibrary and UiSounds

- `SoundLibrary` (a `ScriptableObject`, asset `Assets/Resources/SoundLibrary.asset`) has a slot per music track
  and sound effect, exposed as read-only properties (`MatchMusic`, `AttackHit`, `ButtonClick`, ...) and
  `GetCard(ArcanaId)`. An empty slot plays nothing, so sounds can arrive one at a time. Reach it through
  `SoundLibrary.Current` (loaded from Resources once; may be null).
- `UiSounds` is a static helper for small interface sounds: `Click()`, `Hover()` (rate-limited, off on phones),
  `PopupOpen()`, `PopupClose()`, `NotAllowed()` (rate-limited). All go through `GameAudio.PlaySfx`, so the
  Sounds volume applies. `UiSounds.Mute(button)` and the `QuietButton` marker stop a button from clicking when
  its result already plays a sound. `ButtonSound.Attach` is added once to every button styled by `UiKit`.

### 6.3 Narrator and NarratorLibrary

`Narrator` (static) decides **whether and when** a line is spoken. `NarratorLibrary` decides **which
recording** it is.

- `NarratorLine` is a large enum of every line. Its numbers are saved in `NarratorLibrary.asset`, so do not
  renumber existing ones. `NarratorVoice` is `Mixed`, `Normal`, `Raspy` or `Off`, saved in `PlayerPrefs`
  (`narratorVoice`).
- `NarratorLibrary` (a `ScriptableObject`, asset `Assets/Resources/NarratorLibrary.asset`): each `Entry` has
  arrays of takes `normal[]` and `raspy[]`. `Pick(line, voice)` returns a random take (from both arrays in
  Mixed). `HasTake(line, voice)` checks for one. A voice with no take stays silent on that line. `Current`
  loads the asset once from Resources. The recording script is `Docs/08-narrator-lines.csv`.
- **Rules per line** (`Narrator.RuleFor`, a `switch`): a `Rule(priority, cooldown)`. Priority runs from 1 to 6
  (higher is more important). The cooldown in seconds stops a line repeating (`DeckThin` uses 999, "once per
  match"). It is a switch rather than an array so a new line can never shift another line's rule. A line with
  no case gets `Rule(2)`.
- **`Say(line)` logic:**
  1. Voice is Off or no library: return.
  2. Still in its cooldown (`NextAllowed[line]`): return.
  3. No take in this voice: return (the cooldown is not spent).
  4. Nothing playing and the queue empty: speak now.
  5. Priority is at least `InterruptPriority` (5) and higher than what is speaking: cut in.
  6. Otherwise `Enqueue`. The queue holds at most `MaxWaiting` (3), most important first, and a waiting line
     older than `WaitSeconds` (6 s) is dropped because its moment has passed.
- Helpers: `SayEither(a, b)` picks one of two at random (only one with a take); `SayFirstAvailable(preferred,
  fallback)` is for lines still being recorded; `Welcome()` greets once per launch; `Preview()` is for the
  Settings button; `CycleVoice()` moves Mixed, Normal, Raspy, Off; internal `CancelTurnCallouts`, `ReactToCard`
  and `BeginMatch`.
- `Narrator.BeginMatch()` is called by `MatchController.Start`, because the narrator survives scene loads and
  title and lobby lines must not leak into the match.

### 6.4 MatchNarration

`MatchNarration` is a `MonoBehaviour` created at runtime by `MatchController.Start`
(`MatchNarration.Create(transform, this)`). In `Update` it **diffs the match against what it remembered last
frame** and speaks for the differences: a new Phase, a combo (`NewCombos`), Corruption thresholds, Souls nearly
enough or stolen, Awakening, an Apostle's Vessel falling through 15 or 5 (`FailingVessel`, `LastBlowVessel`), a
big hit (10 or more damage is `CrushingBlow`), a thin deck, your hand full, the match ending, the timer's last
10 seconds, and so on.

Because it works from state alone, it behaves identically offline, on the host and on a client, and it needs no
hook in the rules. Two details:

- What happens to one Apostle is only said to that player (`viewer = _controller.ViewerId`).
- While `StrikeDisplay.Active` it returns early, so the Strike's outcome is narrated once the last card has
  landed rather than spoiled early.

### 6.5 Haptics, HitStop, GraphicsQuality, MemoryCare

- **`Haptics`**: `Pulse(int milliseconds)` vibrates on Android only (the body is inside
  `#if UNITY_ANDROID && !UNITY_EDITOR`). It uses a cached Java `Vibrator`, falling back to
  `Handheld.Vibrate()`. That fallback call must stay: Unity only adds the `VIBRATE` permission to the manifest
  when it sees it. `Enabled` is a saved setting (PlayerPrefs key `vibration`, on by default). Called when your
  own piece is hit and at the start of your turn.
- **`HitStop`**: `Freeze(seconds)` slows `Time.timeScale` to 0.05 for at most 0.18 s, using a hidden runner
  object. It only affects presentation, and it never fights the pause: if `timeScale` is already not 1 (the
  menu paused), the freeze is skipped. `Cancel()` restores time at once and is called by the pause and by scene
  changes.
- **`GraphicsQuality`**: tiers `Low`, `Medium`, `High`, auto-picked on first launch from RAM, CPU cores and
  video memory, and changeable from the match menu (`Cycle`). It sets frame rate, render scale, HDR and
  post-processing on a *copy* of the URP asset, so project files are never changed. It exposes `EffectsScale`,
  `AnimateUi` and `ShowFarLayers` to views. `SetHosting(true)` (called by `NetworkMatch` on the host) stops the
  Low tier running at 30 FPS, because host frame time adds to everyone's lag. It also holds the desktop display,
  aspect, resolution, brightness, gamma and bloom choices.
- **`MemoryCare`**: hooks `Application.lowMemory` and `SceneManager.sceneLoaded` to call
  `Resources.UnloadUnusedAssets()` and a garbage collection. `CleanUp()` is public but causes a short pause, so
  never call it mid-turn. Its start method uses `BeforeSceneLoad`, with a separate `SubsystemRegistration` hook
  that undoes it for the next Play.

---

## 7. Utility

Everything in `Assets/Scripts/Utility` (namespace `SoulBind.Utility`) is small and mostly static.

| Class | Purpose | Saved in PlayerPrefs |
|---|---|---|
| `BuildInfo` | `ProtocolVersion`, `GameVersion`, `MismatchMessage` | nothing |
| `PlayerProfile` | Stats: matches, wins, ascensions, streaks, cards played, combos, per-card uses. Also abandoned-match recovery | `SoulBind.Profile` (one pipe-separated string with format tag `p1`), `SoulBind.MatchInProgress` |
| `PlayerNames` | Names of the Apostles in this match, and the typed local name | `SoulBind.PlayerName` |
| `ProfilePortraits` | Cosmetic profile picture list and the chosen one | `SoulBind.Portrait` |
| `ApostleColors` | Palette, the colour this player picked, which seat has which colour | `SoulBind.ApostleColor` |
| `TutorialProgress` | Whether the tutorial was finished or skipped | `tutorialDone` |
| `ChatSettings` | Chat on or off, mute others | `SoulBind.MatchChatEnabled`, `SoulBind.ChatMuted` |
| `DiscSpriteFactory`, `HexSpriteFactory` | Build placeholder disc and hexagon sprites in code | nothing |

Other keys saved in this layer: audio (`musicVolume`, `soundVolume`, `narratorVolume`, `audioMasterVolume`,
`voiceChatVolume`), `narratorVoice`, `vibration`, `showNetStats`, and several graphics keys. The Match Setup
choices are saved by `MainMenuView` (UI layer). Everything is device-local; none of it is sent to other
players except the typed name and chosen colour (sent at the start of an online match), and the portrait id
(lobby only, `OnlineSession.SharePortrait`).

### PlayerProfile in detail

- `Load()` returns a `Stats` object (all zeros on a new device or if the format tag does not match). The
  private `Read` helper turns broken or negative numbers into 0.
- `RecordMatch(won, ascended, cardUses, combos)` adds a match, updates streaks and saves. It also clears the
  in-progress flag.
- **Abandoned-match recovery.** Android often kills a swiped-away app without calling `OnApplicationQuit`, so
  quitting a losing match could dodge the loss. The fix is a flag on disk:
  - `MarkMatchInProgress()` is called by the controller (`SaveProfileIfOver`) on state changes of a live,
    counted match. It is cheap when already set, and it calls `PlayerPrefs.Save()` immediately because a killed
    app gets no second chance.
  - `RecordMatch` or `ClearMatchInProgress()` removes it.
  - `RecoverAbandonedMatch()` is called once by `MainMenuView` at start-up. If the flag is still set, it records
    a loss. Card counts of that match are lost with the process, only the loss is kept.
  - `OnlineSession.OnNetworkStopped` clears the flag when the host drops, so a dead host is not a loss for
    clients.

### PlayerNames

`Get(apostleId)` returns the name, or "Apostle N" for bots and empty slots. `Set`, `Clear`, `Pack()` and
`Unpack()` support sending every name from the host to the clients in one string. `Clean(raw)` strips
disallowed characters (no rich-text tags such as `<color>`), collapses spaces and enforces `MaxLength` (12).
The host passes every incoming name through `Clean`.

---

## 8. Patterns used in this code base

### 8.1 MonoBehaviours added at runtime

Many components are created in code, not placed in a scene. They are small GameObjects parented under the
controller, so they are destroyed with the scene.

```csharp
// MatchNarration.cs
public static MatchNarration Create(Transform parent, MatchController controller)
{
    var go = new GameObject("MatchNarration");
    go.transform.SetParent(parent, false);
    MatchNarration narration = go.AddComponent<MatchNarration>();
    narration._controller = controller;
    return narration;
}
```

The same style is used for `TableEffects.Create(transform)`, `FloatingNumbers.Create(...)`,
`OnlineSession.GetOrCreate()`, the hidden audio object in `GameAudio.EnsureSources`, and the `NetworkManager`
in `OnlineSession.EnsureNetworkManager`. Benefits: no scene wiring to break, and the factory sets dependencies
right after creation.

### 8.2 Singletons and `Instance`

Used sparingly, and only for things that are one-per-run:

- `OnlineSession.Instance` (set in `GetOrCreate`, cleared in `OnDestroy`), plus `NetworkManager.Singleton`
  from Netcode.
- `MatchController` is *not* a singleton. Views receive it by reference, or search once
  (`FindAnyObjectByType<TableHandsView>()` in the controller's `Hands` property, cached).

### 8.3 ScriptableObject libraries loaded from Resources (`Current`)

`SoundLibrary`, `NarratorLibrary`, `UiSkin`, `FxLibrary`, `MapSkin`, `CardArtLibrary` and `AvatarSkin` follow
the same recipe: a data asset in `Assets/Resources`, a static `Current` that loads it once, and code that
tolerates `null`.

```csharp
public static NarratorLibrary Current
{
    get
    {
        if (!_looked) { _looked = true; _current = Resources.Load<NarratorLibrary>("NarratorLibrary"); }
        return _current;
    }
}
```

Artists fill slots in the Inspector and code never needs to know which files exist. An empty slot or a missing
library means silence or a drawn fallback, so the game always runs.

### 8.4 Static service classes

Device-level services are `static class`es: `GameAudio`, `Narrator`, `UiSounds`, `Haptics`, `HitStop`,
`MemoryCare`, `GraphicsQuality`, `NetLag`, `StrikeDisplay`, `MatchSettings`, `PlayerProfile`, `PlayerNames`,
`BuildInfo`. They are easy to call from anywhere, but they keep state across Play sessions when domain reload
is off, so each one with mutable state has a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` reset
(see 3.4).

### 8.5 C# events and observer

Controller to view is `event System.Action`: `StateChanged`, `MatchChanged`, `ChatShown` and so on. Views
subscribe in `OnEnable` and unsubscribe in `OnDisable`, in matched pairs. Otherwise the event keeps a reference
to a destroyed object.

```csharp
// UI/ActionBar.cs
matchController.StateChanged += Refresh;   // OnEnable
matchController.StateChanged -= Refresh;   // OnDisable
```

Raise events with `?.Invoke()`. That is safe because an event is a plain C# delegate, not a Unity object (see
8.8).

### 8.6 Partial classes

`MatchController` is split into five files (2.1). The compiler merges them into one class, so private fields
are shared. `MainMenuView` does the same (`.Setup`, `.Portrait`, `.Lobby`, `.Online`, `.Avatar`). Use partials
to separate *concerns*, not just to shorten a file, and put a comment at the top of each saying what it is.

### 8.7 Coroutines versus Update

Most time-based logic here is a **state machine in `Update`**: the Strike playback (`AdvanceStrikeSteps`),
walking (`UpdateWalk`), the turn timer, bot waits and pre-move commits. This is deliberate. It is easy to pause
(`return` at the top), easy to cancel (set a flag), easy to watch with a deadline (the 20 s watchdog), and it
cannot leak when objects are destroyed. Coroutines are used for short, fire-and-forget sequences:
`MatchController.PlaySpawnLand` (started with `StartCoroutine`), `TableHandsView.DealOpeningHands` (the
controller then polls `Hands.IsDealingOpeningHand`), `MatchHud.FlyStatToBar` and `MainMenuView.GreetAfterIntro`.
`OnlineSession` uses `async` / `await` with `Task` for the Unity Services calls, because those APIs are
asynchronous.

### 8.8 Ternary null checks instead of `?.` for Unity objects

The project rule is `x != null ? x.Y : null`, never `x?.Y`. Examples in the code:
`SoundLibrary.Current != null ? SoundLibrary.Current.MatchMusic : null`, and
`OnlineSession.Instance != null ? OnlineSession.Instance.LocalAvatarColor : ApostleColors.LocalChoice`.

Why: `UnityEngine.Object` overloads `==` so that a *destroyed* object compares equal to `null`, even though the
C# reference is not actually null. The `?.` and `??` operators skip that overload and test the raw reference,
so they treat a destroyed object as alive and let you call into it (`MissingReferenceException`). `x != null`
goes through Unity's overload and is correct. For plain C# types (events, `Task`, delegates) `?.` is fine and
is used (`StateChanged?.Invoke()`).

### 8.9 Other recurring habits

- **Fallbacks everywhere:** a missing library, clip or sprite never throws. The code does nothing or draws a
  shape.
- **Defensive decoding on the host:** never trust the bytes, the seat or the name.
- **Log lines prefixed with the class** (`"MatchController: ..."`), so `Logs/Editor.log` is searchable.
- **`internal` for plumbing between classes** in the same assembly (`ReceiveHostTimer`, `SetHostStalled`,
  `DropCardOnQueue`), so the public API stays small.

---

## 9. API reference

Signatures are copied from the code. Private members and `UNITY_EDITOR` dev helpers (`DevSetBots`,
`DevCycleLocalApostle`, `DevChangeCurrentSouls`, `DevAddShieldToCurrent`) are left out.

### 9.1 MatchController

`Assets/Scripts/Managers/MatchController.cs` and its partials. `public sealed partial class MatchController : MonoBehaviour`

**Events**

| Member | Meaning |
|---|---|
| `event System.Action StateChanged` | Redraw: anything the player should see changed |
| `event System.Action MatchChanged` | The match itself changed (offline and host) |
| `event System.Action<MatchCommand> CommandSubmitted` | Client: command to send |
| `event System.Action DraftChanged` | Host: a spawn pick was made |
| `event System.Action<HexCoord> SpawnSubmitted` | Client: starting tile to send |
| `event System.Action TutorialActionBlocked` | The tutorial refused an action |
| `event Action<int, int> ChatShown` | Seat and chat id to display |
| `event Action<int> ChatSubmitted` | Client: chat id to send |

**State**

| Member | Meaning |
|---|---|
| `bool IsOnline` / `IsOnlineClient` / `IsWaitingForOnlineStart` | Online role |
| `Match CurrentMatch { get; }` | The live match (a copy on a client) |
| `BoardView BoardView` | The board view |
| `bool IsTurnTimerRunning` | Timer counting down for whoever acts |
| `float TurnSecondsLeft` / `float TurnSecondsLimit` | Timer values (client: extrapolated from the host) |
| `bool IsTutorial` | Tutorial match |
| `HexCoord TutorialTarget { get; }` | The Soul tile the tutorial points at first |
| `bool IsWalking` | Piece walking toward a far tile |
| `bool HasSelectedCard { get; }`, `ArcanaId SelectedCard { get; }` | Selected card awaiting a target |
| `bool IsChoosingComboTarget { get; }`, `ArcanaId ChoosingTargetFor`, `bool IsChoosingNocturneTarget` | Combo target selection |
| `string Hint { get; }` | The one-line hint |
| `bool IsChoosingSpawns`, `int SpawnPickerId`, `bool IsLocalSpawnPick` | Spawn draft state |
| `int ViewerId` | Whose hand the screen shows |
| `bool IsLocalTurn` / `bool IsLocalPhaseChooser` | May the local player act |
| `bool IsPaused { get; }`, `bool IsMenuOpen { get; }` | Pause state |
| `IReadOnlyList<ArcanaId> PreMoves`, `bool HasPreMoves`, `int PreMoveCapacity` | Staged pre-move cards |
| `bool IsFinishingStrikeCard` | The next Strike card waits for the last swing |
| `ApostleView GetPieceView(int apostleId)` | The piece for an Apostle |

**Methods**

| Signature | Purpose |
|---|---|
| `void SetTutorialActions(TutorialActions allowed)` | Tutorial: allow only these actions |
| `void SetTutorialMoveGoal(bool hasGoal, HexCoord goal)` | Tutorial: only steps toward goal |
| `void SetMenuPaused(bool paused)` | Pause (offline only) |
| `string GetUnplayableReason(ArcanaId card)` | Why a card cannot be played now, or null |
| `void ClickCard(ArcanaId card)` | Tap on a hand card |
| `bool TryDropCardOnBoard(ArcanaId card, Vector2 screenPoint)` | Drop a card on the board |
| `void PlaySelectedWithoutAttacking()` | Play the selected ATK card without attacking |
| `void CancelSelection()` | Clear card selection |
| `void ChooseComboTarget(int apostleId)` | Choose the combo's target |
| `void TryMove(HexCoord destination)` | Move (walks if farther than one step) |
| `void PlayCard(ArcanaId card, bool attack, int comboTargetId)` | Play a card from the current Apostle's hand |
| `void Strike()` | Resolve the built-up attack |
| `void ReorderQueuedCard(int from, int to)` | Reorder the play queue |
| `void ReturnQueuedCard(int index)` | Take a queued card back |
| `void PlayQueued()` | Play the queued cards |
| `void EndTurn()` | End the turn |
| `void BeginNextPhase(TurnDirection direction)` | Choose the next Phase's direction |
| `void NoteCardLanded()` | A queued card reached the pile (called by `TableHandsView`) |
| `void SayChat(int chatId)` | Say a chat line or emote |
| `void RecordAbandon()` | Count an unfinished match as a loss |
| `void ShowOnlineMessage(string message)` | Hint-area message when there is no match yet |
| `void StartOnlineHost(int seats, IReadOnlyList<int> remoteSeats)` | Host: start (called by NetworkMatch) |
| `void StartOnlineClient(int seat, int seats)` | Client: seat assigned |
| `void ReceiveSnapshot(byte[] bytes)` | Client: apply a snapshot |
| `CommandResult ApplyRemoteCommand(int seat, byte[] bytes)` | Host: apply a client's command |
| `void ReleaseSeat(int seat)` | Host: a bot takes the seat |
| `int[] GetDraftData()` / `void ReceiveDraft(int[] data)` | Spawn draft transfer |
| `bool ApplyRemoteSpawn(int seat, HexCoord tile)` | Host: a client's starting tile |
| `bool ReceiveRemoteChat(int seat, int chatId)` | Host: a client's chat |
| `void ShowRemoteChat(int seat, int chatId)` | Client: a chat line from the host |

### 9.2 MatchSettings

`public static class MatchSettings` in `SoulBind.Managers`.

| Member | Meaning |
|---|---|
| `bool IsSet { get; }` | Menu choices exist |
| `int PlayerCount { get; }` | 2 to 6 |
| `int LocalApostleId { get; }` | |
| `bool ChooseSpawns { get; }` | |
| `int OnlineTurnSeconds { get; }` | 30, 40 or 60 |
| `BotDifficulty Difficulty { get; }` | Offline bot strength |
| `int TurnSeconds { get; }` | Offline turn length; 0 = no timer |
| `bool IsOnline { get; }`, `bool IsTutorial { get; }` | |
| `const int TutorialPlayers = 2` | |
| `static void Set(int playerCount, bool chooseSpawns)` | Hard bots, 45 s |
| `static void Set(int playerCount, bool chooseSpawns, BotDifficulty difficulty, int turnSeconds)` | Match Setup choices |
| `static void SetTutorial()` | The tutorial |
| `static void SetOnline(int playerCount, int turnSeconds = 40)` | An online match |

### 9.3 NetworkMatch

`public sealed class NetworkMatch : NetworkBehaviour` in `SoulBind.Online`. It has no public API of its own
beyond Netcode's overrides. The controller talks to it through events, and everything else is private RPCs.

| Member | Meaning |
|---|---|
| `override void OnNetworkSpawn()` | Subscribes to controller events by role |
| `override void OnNetworkDespawn()` | Unsubscribes |
| Inspector: `controller`, `maxWaitSeconds` (20) | Wiring and the scene-load wait |

RPCs (private; direction and use):

| RPC | Direction | Purpose |
|---|---|---|
| `ClientColorRpc(int color)` | client to host | Picked colour |
| `ClientReadyRpc(string playerName, int protocol)` | client to host | Ready, name, version check |
| `SubmitCommandRpc(byte[] bytes)` | client to host | A 9-byte command |
| `PickSpawnRpc(int q, int r)` | client to host | Starting tile |
| `SubmitChatRpc(byte chatId)` | client to host | Quick chat |
| `RequestSnapshotRpc(int lastReceived)` | client to host | Resync request |
| `StartCountdownRpc(double serverDeadline)` | host to clients | Start countdown (0 cancels) |
| `AssignSeatRpc(int seat, int seats, RpcParams rpcParams)` | host to one client | Seat (0 = full or already started) |
| `SnapshotRpc(byte[] bytes, RpcParams rpcParams)` | host to one client | That player's snapshot |
| `TimerRpc(int key, float limit, float left, double sampledAt, bool advancing, int sequence, RpcParams rpcParams)` | host to one client, unreliable | Heartbeat, turn timer, latest snapshot number |
| `DraftRpc(int[] data)` | host to clients | Spawn picks so far |
| `NamesRpc(string packed)` / `ColorsRpc(int[] colors)` | host to clients | Names and colours |
| `ChatRpc(byte seat, byte chatId)` | host to clients | A chat line |

### 9.4 OnlineSession

`public sealed class OnlineSession : MonoBehaviour` in `SoulBind.Online`.

| Member | Meaning |
|---|---|
| `static OnlineSession Instance { get; }` | The room, or null |
| `static string LastMessage { get; set; }` | Why the last room ended (menu shows it once) |
| `static OnlineSession GetOrCreate()` | Create or fetch the session object |
| `static void LeaveIfActive()` | Leave if in a room |
| `static async Task<string> FindRoomsAsync(List<RoomInfo> rooms)` | Public rooms list |
| `async Task<string> HostAsync(bool isPrivate, string name)` | Create a room |
| `async Task<string> JoinAsync(string code)` | Join by code |
| `async Task<string> JoinByIdAsync(string id)` | Join from the list |
| `void GetRoomPlayers(List<RoomPlayer> players)` | Lobby seat cards |
| `async void SharePortrait()` | Share the profile portrait id (lobby only) |
| `async Task<string> SetReadyAsync(bool ready)` | Ready toggle |
| `async Task<string> SetAvatarColorAsync(int color)` | Request a colour |
| `bool CanPickAvatarColor(int color)` / `int LocalAvatarColor` | Colour state |
| `int SeatCount { get; }` / `async void SetSeatCount(int seats)` | Seats including bots |
| `async Task<string> StartMatchAsync(string gameSceneName, int seats, int turnSeconds)` | Host: start |
| `async void Leave()` | Leave the room |
| `bool InSession`, `bool IsHost`, `string Code`, `string Name`, `bool IsStarting` | Room state |
| `bool EveryoneConnected`, `bool EveryoneReady`, `bool LocalReady`, `bool MatchStarted`, `int PlayerCount` | Lobby state |
| `const int RoomNameLimit = 32` | |
| `readonly struct RoomPlayer`, `readonly struct RoomInfo` | Lobby data carriers |

### 9.5 GameAudio

`public static class GameAudio` in `SoulBind.Managers`.

| Member | Meaning |
|---|---|
| `float MasterVolume { get; set; }` | Whole game |
| `float VoiceVolume { get; set; }` | Player voice channel |
| `float MusicVolume { get; set; }` | Music |
| `float SoundVolume { get; set; }` | Sound effects |
| `float NarratorVolume { get; set; }` | Narrator (starts at the Sounds volume) |
| `static void Save()` | Write to disk |
| `static void PlayPlayerVoice(AudioClip clip)` | Received player voice |
| `static bool IsVoicePlaying { get; }` | Narrator speaking |
| `static void PlayVoice(AudioClip clip)` | Narrator clip |
| `static void StopVoice()` | Stop the narrator |
| `static void PlaySfx(AudioClip clip, float volumeScale = 1f)` | One-shot |
| `static void PlaySfxSemitones(AudioClip clip, int semitones, float volumeScale = 1f)` | Pitched one-shot |
| `static void PlayMusic(AudioClip clip, float fadeInSeconds = 0f)` | Loop a track; null stops |

### 9.6 Narrator

`public static class Narrator` in `SoulBind.Managers`.

| Member | Meaning |
|---|---|
| `NarratorVoice Voice { get; }` | Chosen voice |
| `static void CycleVoice()` | Mixed, Normal, Raspy, Off |
| `static void Say(NarratorLine line)` | Speak or queue (priority, cooldown) |
| `static void SayEither(NarratorLine first, NarratorLine second)` | One of two at random |
| `static void SayFirstAvailable(NarratorLine preferred, NarratorLine fallback)` | Prefer a recorded line |
| `static void Welcome()` | Greeting, once per launch |
| `static void Preview()` | Try the voice now |

`internal static` members used inside the assembly: `BeginMatch()`, `CancelTurnCallouts()`,
`ReactToCard(NarratorLine line)`.

---

## 10. Common tasks

### 10.1 Add a new setting from the menu to the match

Example: a "starting Corruption" option.

1. **Rules first.** If it changes rules, add it to Core (for example a parameter on `Match.Create`) with an
   EditMode test. Core cannot read `MatchSettings`, because it has no access to Managers. The controller passes
   the value in.
2. **Carry it:** in `MatchSettings.cs`, add a property with a default
   (`public static int StartCorruption { get; private set; } = 0;`). Extend the `Set(...)` overload, or add a
   new overload and keep the old one as a wrapper (the three-argument `Set` is one). Validate the input there,
   as `TurnSeconds` does. Add the property to `ResetOnPlay()`.
3. **Collect it:** in `UI/MainMenuView.Setup.cs`, add the control to the Match Setup popup, save the choice in
   `PlayerPrefs` in `SaveSetup()`, load it with a safe fallback in `LoadSetup()`, and pass it in
   `PlayWithSetup()`.
4. **Use it:** in `MatchController.Start`, read it inside the `if (MatchSettings.IsSet)` block, so the Editor
   Inspector still works when `IsSet` is false. Pass it to the Core call in `StartMatch`.
5. **Online:** if the setting must apply in an online match, the host decides it. A joined client must not use
   its own `MatchSettings`. Because it affects the result, it must live in the host's `Match` and reach clients
   through snapshots. If that changes the snapshot, bump the protocol (10.2).
6. Document it in a new or existing file under `Docs/Features/`.

### 10.2 Add a new network command

1. **Core:** add a value to `CommandKind` in `Core/MatchCommand.cs` (at the **end**, so existing numbers do not
   shift), a factory such as `MatchCommand.YourCommand(...)`, and handling in `MatchCommands.Apply`. The
   encoding must fit `EncodedSize` (9 bytes). If you need more bytes, change `EncodedSize`: the host's length
   check (`bytes.Length != MatchCommand.EncodedSize`) follows automatically. Add tests for encode/decode and for
   the rule.
2. **Controller:** add a public method on `MatchController` that checks `IsLocalTurn` and calls
   `Submit(MatchCommand.YourCommand(...))`. Do not add a separate online path: `Submit` already routes the
   command to the host for a client and applies it directly otherwise.
3. **Tutorial and profile:** extend `IsAllowedInTutorial` (its `switch` has `default: return true`, so decide
   explicitly) and `PrepareProfileNote` if it should count in the profile.
4. **NetworkMatch:** nothing to add for a normal command, because `SubmitCommandRpc` carries any
   `MatchCommand`. If you need a *different kind* of message (like chat), add an `[Rpc(SendTo.Server)]` method
   that starts with `Allow(sender)` and looks up the seat in `_seatByClient`, never taking a seat from the
   message, plus a controller event pair like `ChatSubmitted` / `ChatShown`.
5. **Raise `BuildInfo.ProtocolVersion`** by one and add a one-line comment above it saying why. Old and new
   builds must not share a match: an old host would drop the new command, and an old client would not
   understand new snapshot data.
6. Update `Docs/TechPlan.md` only if the security model changed.

### 10.3 Add a narrator trigger

1. **Line:** add a value at the **end** of `NarratorLine` in `Managers/NarratorLibrary.cs` (numbers are
   serialized in `NarratorLibrary.asset`, so never reorder). Add the script row to
   `Docs/08-narrator-lines.csv`. Check `NarratorLibrary.TryFromScriptId` and `LineCount` if the line has a
   script id.
2. **Rule:** add the line to the `switch` in `Narrator.RuleFor` with a priority and cooldown. Without a case it
   gets `Rule(2)` with no cooldown. Use priority 5 or more only if it must interrupt, and 6 for results.
3. **Recording:** put the takes in the library entry's `normal` and `raspy` arrays. Until a take exists in the
   current voice, `Say` quietly does nothing. Use `SayFirstAvailable(newLine, oldLine)` if an older line should
   play meanwhile.
4. **Trigger:** in `MatchNarration`, add a check in the relevant method that compares the *current* match with
   the remembered value (add a field if you need one, and update it in `Remember(match)` or after the check)
   and call `Narrator.Say(NarratorLine.YourLine)`. Remember that what happens to one Apostle is only said to
   that player (`viewer`), and that nothing is said while `StrikeDisplay.Active`.
5. **Turn-bound lines** (those that should be cut when the turn changes) must also be listed in
   `Narrator.IsTurnCallout`.
6. Do not call the narrator from Core or from rules code. Triggering from a state diff is what makes it work
   identically online.
