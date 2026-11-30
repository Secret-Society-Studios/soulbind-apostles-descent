# 03. UI and views, and the editor tools

This document explains the part of SoulBind that you see and touch: the menus, the match HUD, the board and
card views, the art "skins", and the Unity Editor menu (`SoulBind/...`) that builds and checks things.

Read `CLAUDE.md` and `Docs/ArtBible.md` first. They set the rules and the look. This file explains how the
code that follows those rules is put together, and why.

**Scope**

- `Assets/Scripts/UI/**` (the views and `UiKit`)
- `Assets/Scripts/Editor/**` (the `SoulBind/...` menu tools)
- `Assets/Resources` (the skin and library assets the views load at runtime)
- `Docs/AssetSlots.md` is the list of which asset goes in which slot. This document links to it and does not
  repeat it.

**Contents**

1. [Principles](#1-principles)
2. [UiKit in depth](#2-uikit-in-depth)
3. [Skins and libraries](#3-skins-and-libraries)
4. [The main menu](#4-the-main-menu)
5. [The match scene views](#5-the-match-scene-views)
6. [Input](#6-input)
7. [Animation and feel](#7-animation-and-feel)
8. [OOP and Unity patterns used here](#8-oop-and-unity-patterns-used-here)
9. [API reference](#9-api-reference)
10. [Editor tools](#10-editor-tools)
11. [Common tasks](#11-common-tasks)
12. [Things to watch out for](#12-things-to-watch-out-for)

---

## 1. Principles

### 1.1 Views are display only

The rules live in `Assets/Scripts/Core` (`Soulbind.core` asmdef, no Unity references). A view reads the
`Match` and draws it. It never decides who wins, how much damage a card does, or which tile is legal.

When a player does something (taps a tile, drops a card, presses End Turn), the view calls a method on
`MatchController` (`Assets/Scripts/Managers/MatchController*.cs`). The controller builds a
`MatchCommand`, the `Match` accepts or rejects it, and the view finds out about the result the same way as
every other view: through the `StateChanged` event.

This is why you will see comments like "Display only: every action goes through MatchController" at the top of
`ActionBar`, `TableHandsView`, `MatchOverlay` and others. If you find yourself writing `match.Something = ...`
inside `Assets/Scripts/UI`, stop. That belongs in Core, with a test in `Assets/Tests/EditMode`.

### 1.2 Views diff the previous and current state

The game runs offline (the `Match` is local), as an online host (the `Match` is local, and clients are sent
snapshots) and as an online client (the "match" is rebuilt from the latest snapshot). A view cannot ask "what
just happened?", because a client never saw it happen. So each view remembers what it showed last and compares
it with what the match says now.

`MatchOverlay.Refresh` (`Assets/Scripts/UI/MatchOverlay.cs`) is the clearest example. It keeps fields such as
`_wasEliminated`, `_lastAwakenedId`, `_lastDrawCount` and `_lastTurnKey`. On every `StateChanged` it compares them
with the match and queues a banner when something changed ("X has been eliminated", "Draw pile empty: the
discard pile is shuffled into a new draw pile"). The first `Refresh` of a new match only records the starting
state and announces nothing, so you never get a banner for something that was already true.

`PhaseBanner.Refresh` does the same with one number: it keeps `_lastPhase` and plays the banner when
`match.Turns.Phase` differs from it.

```mermaid
sequenceDiagram
    participant Rules as Match (Core)
    participant MC as MatchController
    participant View as A view (e.g. MatchOverlay)
    participant Screen as What the player sees

    Note over MC: Command applied locally, or a snapshot arrived from the host
    MC->>MC: CurrentMatch is updated
    MC-->>View: StateChanged event
    View->>Rules: read CurrentMatch (never write)
    View->>View: compare with the _last... fields it kept
    View->>Screen: animate or play a sound only for what changed
    View->>View: store the new values for next time
```

The same code path serves offline and online. That is the point of the pattern.

### 1.3 UI is built at runtime, in code

Almost every screen is made by `new GameObject(...)` and `AddComponent<...>()` calls, through the helpers in
`UiKit`. There is no prefab for the main menu, the popups, the banners or the result card.

Why:

- Layout numbers sit in the C# file next to the logic that uses them, and they are easy to review in a diff.
  Unity scene and prefab YAML is not.
- The 1280x720 "design canvas" numbers can be copied straight from the design files (see section 2.1).
- The menu scene needs no hand setup. `SoulBind > Create Main Menu Scene` makes an almost empty scene and
  `MainMenuView.Start` builds everything.

Be honest about the exceptions, because a new programmer will find them. The match HUD is a hybrid. The editor
tool `SoulBind > Build Match HUD` (`Assets/Scripts/Editor/MatchHudBuilder.cs`) creates a skeleton in the match
scene: the HUD root, the `ActionBar` buttons, the opponents' portrait row, the discard and draw piles, the
table hands, and two prefabs (`ApostlePanelView` and `CardView`). Those pieces are serialized in
`SampleScene.unity`. Most of the rest of the match UI is added by code when `MatchHud.Start` runs
(section 5.1). Then `GothicTheme.ApplyToHud` restyles the skeleton at runtime, so the builder's plain
placeholders look right.

### 1.4 Art comes from slots, with drawn fallbacks

Art is not hard coded. Each piece of art that can be replaced has a **slot**: a serialized `Sprite` (or
`FrameClip`, or `GameObject`) field on a `ScriptableObject` in `Assets/Resources`. The code that draws the thing
always has two branches:

```csharp
// The idea, as in UiKit.UseSkinArt:
if (art == null) return;          // slot empty: keep the drawn rounded box
image.sprite = art;               // slot filled: use the art
```

An empty slot never breaks the game. It shows a shape drawn by code (a rounded box, a gold disc, a numbered
placeholder) or just text. That is why artists can drop in art one piece at a time. See section 3 for the rule
in detail, and `Docs/AssetSlots.md` for the full slot list.

---

## 2. UiKit in depth

`Assets/Scripts/UI/UiKit.cs` is a `public static class UiKit` in `namespace SoulBind.UI`. Nearly every file
aliases it:

```csharp
using Kit = SoulBind.UI.UiKit;
```

You will see both `Kit.Box(...)` and `UiKit.Box(...)`. They are the same thing.

### 2.1 The 1280x720 design canvas and the top-left origin

Menu screens are laid out on a 1280 x 720 "design frame", using the numbers from the design file. Unity's own
UI has its origin at the bottom-left and its anchors move around with the screen. `UiKit` gives you a simpler
model on top:

- `Kit.CreateFrame(parent, name)` makes a 1280 x 720 `RectTransform` centred in `parent`. A small private
  component `FitToParent` (a nested class in `UiKit`) scales the frame in `LateUpdate` by
  `min(parentWidth / 1280, parentHeight / 720)`. So the frame is as big as possible without leaving the screen,
  and clicks still land correctly because it is a real scaled `RectTransform`.
- `Kit.At(rect, x, y, width, height)` places `rect` with its **top-left corner** at (`x`, `y`) measured from the
  parent's top-left, in design pixels, y growing downward. Internally it sets anchors and pivot to (0, 1) and
  `anchoredPosition = (x, -y)`.
- `Kit.Stretch(rect, inset = 0f)` fills the parent, with an optional inset on every side. Use it for full-screen
  covers, backgrounds and anything that must follow its parent's size.

The scenes' root `CanvasScaler` is `ScaleWithScreenSize` at a 1920 x 1080 reference (see
`MainMenuBuilder.cs` and `MatchHudBuilder.cs`). The 1280 x 720 frame is therefore drawn 1.5 times larger than its
numbers. That is why `UiKit.MinText` is 13.5 on desktop and 17.5 on phones: after the 1.5x scale they come out
at 20 and 26 effective pixels, which is the readable-text rule.

```mermaid
flowchart TD
    Canvas["Canvas<br/>CanvasScaler 1920x1080"] --> Root["MainMenuView root<br/>(stretches the canvas)"]
    Root --> Frame["Kit.CreateFrame -> 1280x720 frame<br/>FitToParent scales it"]
    Frame --> Panel["Kit.At(panel, x, y, w, h)<br/>top-left origin, design pixels"]
    Panel --> Label["Kit.At(label.rectTransform, ...)"]
```

Not every view uses the design frame. The match HUD is anchored to the canvas edges (top-right buttons, bottom
hand) because it must hug the screen on every aspect ratio. Rule of thumb: **a screen or popup that is a box in
the middle uses a frame; a HUD piece pinned to an edge uses anchors** (see `TurnQueueView.Build`, which anchors a
button to the top-right corner with `anchorMin = anchorMax = pivot = Vector2.one`).

### 2.2 Building blocks

| Helper | What it does and why |
|---|---|
| `CreateRect(name, parent)` | A new child `RectTransform` on the parent's layer. Everything else starts here. It copies the layer so a UI built for a camera canvas stays on the right layer. |
| `Box(parent, name, fill, border, radius, borderWidth = 1f)` | A rounded panel: an `Image` filled with a sliced rounded sprite plus a thin ring child named `Border`. Either colour can be `Color.clear`. If `fill == Panel`, the box swaps in the skin's panel art (see 2.5). |
| `Circle(parent, name, size, fill, border, borderWidth = 1f)` | A box whose radius is half its size, for avatars and round badges. |
| `Label(parent, name, text, size, font, color, align = Center)` | A `TextMeshProUGUI` with sensible defaults: wrapping on, overflow on, `raycastTarget = false`. If you pass a null font it falls back to `UiKit.Inter`. |
| `Button(parent, name, text, style, onClick, fontSize = 0f, radius = 10f, distinguishMenuStyles = false)` | A box with a `UnityEngine.UI.Button` on it, a label inside, then `StyleButton`. **Returns the label**, not the button. The button is on `label.transform.parent`. |
| `StyleButton(button, style, radius, distinguishMenuStyles, useMainMenuArt)` | Gives any button the standard look: sliced skin art or a drawn box, hover and pressed states, label font and colour, click sound, and an outline on Primary labels. Safe to call again to restyle (this is how a picked choice turns gold). |
| `Divider(parent, x, y, width)` | A 1 px line in the `Line` colour. |
| `AddBorder(rect, color, radius, width)` | Adds the `Border` ring child. `Box` calls this for you. |
| `Round(image, radius)` | Makes an existing `Image` rounded. |
| `AddButtonIcon(label, sprite, iconOnly, framed)` | Puts an icon on a button made by `Button`. With `iconOnly` it hides the label. With `framed` the icon is inset by `FramedIconInset` (28%) so it stays inside the frame art. Null sprite does nothing (the fallback is the words). |
| `OnTop(popup, order = 500)` | Gives a GameObject its own `Canvas` with `overrideSorting` and a `GraphicRaycaster`, so it draws over other canvases and takes taps. See 2.4. |

**Button styles** (`UiKit.ButtonStyle`):

| Style | Meaning |
|---|---|
| `Primary` | Dark fill with bright gold emphasis. The one main action on a screen. |
| `Secondary` | Dark fill with a quiet border. |
| `Ghost` | No fill (in the match), quiet border. Cancel and back actions. |
| `Outline` | Dark fill with a gold border. Selected choices and supporting actions. |

`distinguishMenuStyles` exists because the main menu normally gives every button the same "ember" art (so the
menu looks uniform) and only `Quit` gets the grey art. Popups that need Primary and Secondary to look different
(Match Setup) pass `distinguishMenuStyles: true`.

### 2.3 Readable text

```csharp
public static float MinText => Application.isMobilePlatform ? 17.5f : 13.5f;
public static float Readable(float size) => Mathf.Max(size, MinText);
```

Wrap any small font size in `Kit.Readable(...)`. It raises the size to the minimum and leaves bigger sizes
alone. You will see `Kit.Readable(16f)` throughout the menu code. Do not write literal sizes under that for text
people must read. (`Docs/Features/readable-text.md` has the history.)

### 2.4 Sorting orders: `OnTop` and the layers

Inside one canvas, things draw in hierarchy order. The match has many canvases (the hand, the piles, the name
plates and others each have their own, because some are world-space and tilt with the table). When canvases
overlap, Unity sorts them by `sortingOrder`. `Kit.OnTop(go, order)` is how a popup says "draw me above these":

```csharp
public static void OnTop(GameObject popup, int order = 500)
{
    Canvas canvas = popup.GetComponent<Canvas>();
    if (canvas == null)
        canvas = popup.AddComponent<Canvas>();
    canvas.overrideSorting = true;
    canvas.sortingOrder = order;
    if (popup.GetComponent<GraphicRaycaster>() == null)
        popup.AddComponent<GraphicRaycaster>();
}
```

The `GraphicRaycaster` is not optional. A nested canvas that has no raycaster does not receive taps, which is a
classic "my button is dead" bug.

The real numbers, from grepping `sortingOrder` and `OnTop` in `Assets/Scripts`, are shown in section 5.8. The
summary: world sprites use small numbers (-60 to 43, plus floating numbers at 70), HUD canvases sit between 50
and 200, popups start at 500, and the studio intro in the menu is at 1000.

On the main menu, popups do **not** use `OnTop`. They are children of the menu root and rely on sibling order:
`SetAsLastSibling()` before `SetActive(true)` (see `OpenSetup`). That is enough because the menu is one canvas.

### 2.5 `MenuFrames`, `PanelArt` and the skin art

`UiKit.MenuFrames` (a static bool) tells `UiKit` which art set to use. While the main menu is up
(`MainMenuView.Build` sets it to true, `OnDestroy` sets it back), `Box` and `StyleButton` use the **menu** art in
`UiSkin` (`MenuPanel`, `MenuButton`, `MenuFrame`). In the match they use the **in-game** art (`GamePanel`,
`GameButton`, `GameFrame`). The public properties `PanelArt`, `ButtonArt` and `FrameArt` pick between them.

Details worth knowing:

- A `Box` only takes the panel art when its fill is exactly `Kit.Panel`. A box with any other fill is a plain
  drawn box on purpose.
- On the menu, art is shown at `MenuPixelScale` (3x), so each art pixel is a crisp 3 by 3 block. In the match
  it is 1x. The private `SkinArtMultiplier` converts this to `Image.pixelsPerUnitMultiplier`.
- `PixelArtFit` (section 7.3) is added to buttons that use sliced art so the art's height matches the button's.
- `MenuFrames` is a static, so it is reset in a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`
  method (`ResetFrames`). Domain reload is off in this project (see section 8.7).

`UiKit.UseFrame(box)` puts the frame art on a box's `Border` child, for boxes such as input fields that want the
decorative frame.

### 2.6 Colours and fonts

All colours are `public static readonly Color` fields on `UiKit`. The Art Bible lists them by hex. The ones you
will use most:

| Token | Use |
|---|---|
| `Background`, `Panel`, `Raised`, `Inset`, `Field` | surfaces, darkest to lighter |
| `Line`, `BronzeLine`, `GoldLine` | borders: quiet, secondary, panel |
| `Gold`, `GoldBright`, `Title`, `Link` | accents, highlights, titles |
| `Text`, `Soft`, `Muted` | body text, secondary text, hints |
| `PlayFill`, `PlayText` | primary button fill and text |
| `Scrim` | the 70% black behind popups |
| `Vessel`, `Corruption`, `SevereCorruption` | meaning colours for HP and Corruption |
| `HitFlash`, `HitSpark` | combat feedback |
| `PingGood`, `PingFair`, `PingPoor`, `ReadyFill`, `ReadyText`, `OpenFill` | online states |
| `PlateOutline`, `HpTrack`, `HpHighlight`, `HpShade`, `CorruptedHighlight`, `CorruptedShade`, `ShieldHighlight`, `ShieldShade`, `PlateTick`, `PipUnlit`, `PipUnlitTop`, `PipCorruption`, `PipCorruptionTop` | the name plate's bars and pips |

**Add new colours to `UiKit`, not as one-off `new Color(...)` literals in a view** (a rule from `CLAUDE.md`).
You will find a few older literals in the code (for example `MatchHud` tints a Purify pickup with
`new Color(0.73f, 0.54f, 1f)`). Do not copy those. Use a token.

`Hex(0xRRGGBB)` builds a colour from a number and is how the tokens are written.

**Fonts.** The properties `Display`, `DisplayHeavy`, `Inter`, `InterSemiBold`, `InterBold` and `ButtonFont` are
`TMP_FontAsset`s. The names are legacy: today `Inter` is Silkscreen Regular, `InterBold` and `Display` are
Silkscreen Bold, and `ButtonFont` is Playfair Display SC Bold. The `.ttf` files are in `Assets/Resources/Fonts`
and `UiKit.Make` turns each into a TextMesh Pro font at runtime with `TMP_FontAsset.CreateFontAsset`, so nobody
has to generate a font asset by hand. Fonts load lazily on first access (`LoadFonts`) and the cache is cleared
on every Play (`ResetOnPlay`).

`ApplyTypography(text, heading, emphasized, allowButtonFont)` restyles a label to the house fonts. Text inside a
`Button` gets the serif `ButtonFont` unless you pass `allowButtonFont: false` (name plates do, because small
serif stat text was hard to read).

### 2.7 A real example: building a popup

This is the pattern every menu popup follows. It is `BuildQuitPopup` in
`Assets/Scripts/UI/MainMenuView.cs`:

```csharp
private void BuildQuitPopup()
{
    // 1. A full-screen cover. The dim Image is the scrim, and the Button on the same object
    //    means "tapping outside the box" runs CancelQuit.
    RectTransform cover = Kit.Stretch(Kit.CreateRect("QuitPopup", _root));
    Image dim = cover.gameObject.AddComponent<Image>();
    dim.color = Kit.Scrim;
    Button outside = cover.gameObject.AddComponent<Button>();
    outside.transition = Selectable.Transition.None;
    outside.onClick.AddListener(CancelQuit);
    _quitPopup = cover.gameObject;

    // 2. A design frame inside the cover, so the box is laid out in 1280x720 numbers.
    RectTransform frame = Kit.CreateFrame(cover, "Frame");
    RectTransform panel = Kit.Box(frame, "Panel", Kit.Panel, Kit.GoldLine, 14f);
    Kit.At(panel, 370f, 240f, 540f, 240f);
    // 3. The panel takes its own clicks, otherwise a click on the box would reach the cover below it.
    panel.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;

    // 4. Content: a title, text and two buttons.
    TMP_Text title = Kit.Label(panel, "Title", "Quit SoulBind?", 30f, Kit.Display, Kit.Title);
    Kit.At(title.rectTransform, 0f, 28f, 540f, 40f);
    TMP_Text text = Kit.Label(panel, "Text", "SoulBind will close.", Kit.Readable(16f), Kit.Inter, Kit.Soft);
    Kit.At(text.rectTransform, 40f, 80f, 460f, 60f);

    TMP_Text stay = Kit.Button(panel, "Cancel", "Cancel", Kit.ButtonStyle.Ghost, CancelQuit, Kit.Readable(16f));
    Kit.At((RectTransform)stay.transform.parent, 40f, 152f, 220f, 56f);   // the Button is the label's parent
    TMP_Text quit = Kit.Button(panel, "Quit", "Quit", Kit.ButtonStyle.Primary, Quit, 20f);
    Kit.At((RectTransform)quit.transform.parent, 280f, 152f, 220f, 56f);

    // 5. Built hidden. Opening it is SetAsLastSibling() then SetActive(true).
    _quitPopup.SetActive(false);
}
```

Points to notice:

- `Kit.Button` returns the **label**. To position the button you cast `label.transform.parent` to
  `RectTransform` and call `Kit.At` on that. This trips up everyone once.
- The panel gets its own `Button` with `Transition.None` as a click shield. Without it, tapping the panel would
  count as tapping outside it.
- Popups are built once at startup and toggled with `SetActive`, not created on demand. Open with
  `transform.SetAsLastSibling(); SetActive(true)`.
- `BuildSetupPopup` (`MainMenuView.Setup.cs`) is the same skeleton with more content: a stepper for bots,
  and rows of choice buttons whose look is switched by `StyleSetupChoice` calling `Kit.StyleButton` again with
  `Primary` (picked) or `Secondary`.

---

## 3. Skins and libraries

All the replaceable art lives in a handful of `ScriptableObject` assets. They are plain data: sprites, frame
lists, colours and tuning numbers. Views read them, never write them.

| Asset | Class (`Assets/Scripts/UI`) | What it holds |
|---|---|---|
| `Resources/UiSkin.asset` | `UiSkin` | HUD bar art (Capacity, Vessel, Corruption, Souls), Apostle portraits and HUD art, name plate art, quick-chat emotes, menu and in-game panel/button/frame art, icons, phase banner art, studio intro logo or video |
| `Resources/CardArtLibrary.asset` | `CardArtLibrary` | Each card's front picture, element medallions, ATK/DEF/CAP icons, card back |
| `Resources/FxLibrary.asset` | `FxLibrary` (with `FrameClip`) | Frame-by-frame animations: lava, spawn, death, UI animations, menu background animation, card element animations, layered island, auras |
| `Resources/MapSkin.asset` | `MapSkin` | The map around the board: sky, fire sea, island, lava glow, rocks, embers, plus tuning numbers |
| `Resources/AvatarSkin.asset` | `AvatarSkin` | The animated 2D avatar: idle, walk four ways, attack, hit, severe-corruption frames, head anchors |
| `Resources/SoundLibrary.asset`, `NarratorLibrary.asset` | in `Assets/Scripts/Managers` | Audio. Not UI, but loaded the same way |
| (an asset assigned in the Inspector) | `ApostleArtLibrary` | Each Apostle's portrait and board piece prefab. **It has no `Current` and is not loaded from Resources.** It is a serialized field on `MatchHud` and `ApostleView`. |

Other things in `Assets/Resources`: `Fonts/`, `Shaders/`, three `.shader` files (`CardFaceUi`, `CardGloss`,
`TimeStopWave`), `IslandMaterial.mat`, `ArcanaEffects.png`, `ProfilePortraits/`, `TurnIcons/` and `Credits.txt`.

### 3.1 The `Current` pattern

Each skin class has a static `Current` property that loads the asset the first time it is asked, then caches
it. This is the idea, as in `UiSkin`:

```csharp
public static UiSkin Current
{
    get
    {
        // first call only: _looked = true;
        _current = Resources.Load<UiSkin>("UiSkin");
        // ...
        return _current;
    }
}
```

(`CardArtLibrary`, `FxLibrary`, `MapSkin` and `AvatarSkin` do the same with their own names.) Because domain
reload is off, the cache would survive between Play sessions and show stale data. Each class therefore has a
`[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` method that clears `_looked`
and `_current`.

The reason for `Resources.Load` rather than an Inspector reference is that most UI is built from code with no
prefab to hold a reference. A static lookup lets any code, anywhere, ask for the skin.

### 3.2 The fallback rule

**Never assume the skin exists, and never assume a slot is filled.**

- `UiSkin.Current` can be `null` (no asset). Write `UiSkin.Current != null ? UiSkin.Current.GameChatIcon : null`.
  Because these are Unity objects, use the ternary, not `?.` (section 8.6).
- A slot can be `null` even when the skin exists. Every slot has a drawn or text fallback:
  - bar art empty: a drawn fill rectangle
  - panel or button art empty: a `UiKit` drawn rounded box
  - icon empty: the words (`TurnQueueView` shows the text "Turn Queue" when `GameTurnQueueIcon` is empty)
  - emote empty: a numbered placeholder (`ChatView`)
  - `FxLibrary` clip with no frames: the effect is skipped or keeps its code-drawn look. Test with
    `clip.HasFrames`
  - `MapSkin` empty slots: small pixel placeholders drawn in code. `MapSkin.Current` is the one skin that
    never returns null: if the asset is missing it returns `CreateInstance<MapSkin>()` with defaults
  - `AvatarSkin` with empty Idle frames: the avatar is switched off and the 3D pieces from `ApostleArtLibrary`
    come back
- Art that the game tints (panels, frames, buttons) must be drawn in white and greys. The comment on `UiSkin`
  says so: "Panels, buttons and the game frame are tinted by the game".

### 3.3 Example: one slot, end to end

The phase banner medallion, from `UiSkin`:

```csharp
[Tooltip("The round medallion behind the Roman numeral. Drawn square (about 96 px on the 1280x720 canvas). Empty: a drawn gold-ringed disc.")]
[SerializeField] private Sprite phaseMedallion;
```

A `[Tooltip]` that says what the art is, how big, and what happens when it is empty is the house style for new
slots (section 11.3). `PhaseBanner` falls back to a drawn disc when the slot is empty.

---

## 4. The main menu

### 4.1 One class, many files

`MainMenuView` (`Assets/Scripts/UI/MainMenuView*.cs`) is a `partial class`. The files each own one area, and all
the fields and methods are shared between them.

| File | Contents |
|---|---|
| `MainMenuView.cs` | Fields, `Start`, `Update`, the `Screen` enum, `ShowScreen`, main-screen actions (Play, tutorial, quit), `Build`, the main screen, profile, quit and tutorial popups, shared helpers like `CreateInputField` |
| `MainMenuView.Screens.cs` | Sub-screens and their pieces: `BuildSubScreen`, `BuildSingleplayer`, `BuildCollections` (gallery, filters, 3D card preview), `BuildSettings`, footer and menu button helpers |
| `MainMenuView.Online.cs` | The Play Online screen: host card, room list, privacy, join by code |
| `MainMenuView.Lobby.cs` | The lobby: seat cards, colours, ready toggle, match panel, copy code |
| `MainMenuView.Avatar.cs` | The Avatar screen: colour swatches, animated preview, save |
| `MainMenuView.Portrait.cs` | The profile portrait picker popup and the Back-key logic (`UpdateBackKey`, `HandleBack`, `GoBackOneScreen`) |
| `MainMenuView.Profile.cs` | The profile page stat tiles (`BuildProfileStats`, `ShowProfileStats`) |
| `MainMenuView.Setup.cs` | The Match Setup popup that PLAY opens: bots, difficulty, turn timer |

Why partial: the class is large (the menu has seven screens and several popups) and one huge file would be
unreadable. A partial class keeps one type, with shared private state, but splits it by feature. This is not
inheritance and not several classes. See section 8.3.

### 4.2 The `Screen` enum and `ShowScreen`

```csharp
private enum Screen { Main, Singleplayer, Online, Lobby, Collections, Avatar, Settings }
```

The enum is nested and private (section 8.5). Beware the name clash: inside `MainMenuView`, `Screen` means this
enum, so Unity's `Screen` class must be written `UnityEngine.Screen` (you can see this in `LateUpdate`).

Every screen is a child GameObject built once in `Build()` (`_mainScreen`, `_singleScreen`,
`_collectionsScreen`, `_avatarScreen`, `_settingsScreen`, `_onlineScreen`, `_lobbyScreen`). `ShowScreen(Screen)`
sets `_screen` and does `SetActive(screen == X)` on all of them, then runs the screen's entry code
(`OnOpenOnline`, `ShowLobby`, `ShowProfileName`). Switching screens is only show/hide, so state such as a
half-typed room code survives.

`Update` also drives the state machine from outside the buttons. If the online session says you are in a room
and you are not on the Lobby or Avatar screen, it calls `ShowScreen(Screen.Lobby)`. If the room ended, it
returns to `Screen.Online` with the reason from `OnlineSession.LastMessage`. The view follows the session, it
does not own it.

```mermaid
stateDiagram-v2
    [*] --> Main
    Main --> Singleplayer
    Main --> Online
    Main --> Collections
    Main --> Avatar
    Main --> Settings
    Online --> Lobby: joined or hosted (driven by OnlineSession)
    Lobby --> Avatar: change colour or look
    Avatar --> Lobby: if opened from the lobby
    Avatar --> Main: otherwise
    Lobby --> Online: room ended
    Singleplayer --> Main: Back
    Collections --> Main: Back
    Settings --> Main: Back
    Online --> Main: Back
```

(Back from the Lobby leaves the room, and `Update` then moves to `Online`.)

### 4.3 Popups and the Back key

Popups are fields (`_profilePopup`, `_portraitPicker`, `_quitPopup`, `_setupPopup`, `_tutorialPopup`), each
built once and toggled. Build order matters because later siblings draw on top: the portrait picker is built
after the profile page, and the setup popup before the tutorial offer, which is why `Build()` has comments like
"before the tutorial offer, so that draws over it".

The Back key is one rule in one place. Esc is also Android's Back button in the Input System, so
`UpdateBackKey` reads `Keyboard.current.escapeKey.wasPressedThisFrame` (and does nothing while
`StudioIntro.Showing`). `HandleBack` closes **one** thing per press, top-most first:

1. portrait picker
2. quit popup
3. tutorial popup
4. setup popup
5. profile popup
6. otherwise `GoBackOneScreen()`, which acts as the screen's own back button (on `Main` it opens "Quit?", in
   `Lobby` it leaves the room, in `Settings` it first cancels a key rebind waiting for input)

When you add a popup, add it to `HandleBack` in the right place in that list. Section 11.1 has the checklist.

### 4.4 `MenuBackdrop`, `StudioIntro`, `MenuAmbience`

- **`MenuBackdrop`** (`MenuBackdrop.Create(parent, art, dim)`) is the first child of the menu root. It shows
  `UiSkin.MenuBackground`, blurred once (the picture is halved into small render textures, `BlurSteps = 1`),
  dimmed, and drifting slowly side to side. It optionally runs a lava shimmer shader loaded from
  `Resources/Shaders/MenuLavaShimmerUI`. If the picture is missing, the dim colour shows alone. It creates the
  `MenuAmbience` on top.
- **`MenuAmbience`** (`MenuAmbience.Create(parent, source)`) adds rising embers and a moon pulse. Its rect copies
  the picture's size, position and scale every frame, and all positions are fractions (0 to 1) of the picture,
  so the effects stay glued to the art whatever the screen shape.
- **`StudioIntro`** (`StudioIntro.PlayOnce()`) shows the Made with Unity badge and the studio logo or video on a
  canvas at sorting order 1000, above every menu canvas. A `static bool _played` makes it run once per app run,
  and `StudioIntro.Showing` tells the menu to hold the Back key and the narrator's welcome (`GreetAfterIntro`)
  until it ends. With no studio video or logo in `UiSkin` it does not show at all.

All three obey the "static state is reset on Play" rule.

---

## 5. The match scene views

### 5.1 `MatchHud`: the hub that builds the rest

`MatchHud` (`MatchHud.cs`, `MatchHud.Telemetry.cs`) sits on the HUD root that `Build Match HUD` made. It has
serialized references (the controller, the opponents' row, the `ApostlePanelView` prefab, `ApostleArtLibrary`,
the reserved areas for the board). In `Start()` it creates the views that need no scene setup, in roughly this
order. They subscribe to `StateChanged` themselves.

```mermaid
flowchart TD
    Hud["MatchHud.Start()"] --> Overlay["MatchOverlay.Create<br/>banners, menu, end screen"]
    Overlay --> Phase["PhaseBanner.Create<br/>(made by MatchOverlay)"]
    Hud --> Rot["PhaseRotationView.Create"]
    Hud --> Cam["MatchCamera.Create<br/>+ Re-center button"]
    Hud --> Gothic["GothicTheme.ApplyToHud / Overlay / Table"]
    Hud --> Map["MapBackdrop.Create(BoardView)"]
    Hud --> Queue["PlayQueue.Create(hud, controller, actionBar)"]
    Hud --> Plates["NamePlates.Create"]
    Hud --> Low["LowHealthIndicator.Create"]
    Hud --> Chat["ChatView.Create"]
    Hud --> TQ["TurnQueueView.Create"]
    Hud --> Net["NetStatsView.Create<br/>online matches only"]
    Hud --> Tut["TutorialGuide.Create<br/>tutorial only"]
    Tut --> Hints["TutorialHints.Create"]
    Hud --> Obj["AscensionObjective label"]
    Hud --> Lift["Other HUD children: UiKit.OnTop 100"]
    Hud --> Panels["Refresh creates ApostlePanelView per Apostle"]
```

Things that are **not** created by `MatchHud`:

- `TableEffects`, `FrameFx`, `TimeStopEffect`, `CardCinematic` and `FloatingNumbers` are created by
  `MatchController` (`MatchController.cs`, around line 476), because the controller triggers them from game
  events.
- `HitFx` is created by `TableEffects`. `CardFlightLayer` is created by `TableHandsView`.
  `DiscardViewer` is created by `DiscardPileView`.
- `HelpPopup` and `SettingsPopup` are created on first use from `MatchOverlay`'s menu
  (`HelpPopup.Open(...)`).
- `ComboTracker` and `TurnTimerView` were never created by any code or scene, so they were deleted.
  `DevTurnHud` is a development HUD that `MatchController` holds as an optional serialized reference, and a
  comment in `MatchController` says it will be removed.

After creating things, `MatchHud` calls `OnTop(child, 100)` on its other direct children (the Recenter button
gets 120) unless they are the opponent row, `PlayerHand`, or already own a `Canvas`, a `TableHandsView` or a
`NamePlates`. This is the "world labels stay below cards; screen controls stay above the hand and piles" rule
written as a loop.

`MatchHud` also keeps the board clear of the HUD (`KeepBoardClearOfHud`), telling `BoardView` how much of the
top and bottom of the screen the HUD covers (`SetReservedTopAndBottom`), so the board never hides behind the
hand.

### 5.2 The board: `BoardView`, `IslandMesh`, `MapBackdrop`, `MatchCamera`

**`BoardView`** (`BoardView.cs`) draws the hex tiles from the `HexTile` prefab, in `Awake`, so other scripts
can use it from `Start`. It is where hex coordinates become world positions and back.

- `GetWorldPosition(HexCoord tile)` calls `tile.ToPlane(hexSize, out x, out y)` (in Core, `HexCoord.cs`) and
  returns `transform.position + (x - _centerX, y - _centerY, 0)`.
- `TryGetTileAt(worldPoint, out tile)` is the reverse, using `HexCoord.FromPlane`, then checks
  `Board.Contains`.
- `TryGetTileAtScreen(screenPoint, out tile)` is the screen version. `TryPickTile(screenPoint, pickable,
  out tile)` is the finger-friendly version: if the tap is within `tapRadiusCm` of a tile that can be picked
  now, that tile wins, even if the exact point fell on a neighbour. This is why tapping near a target on a phone
  just works.

The board lies in the XY plane and the camera looks from -Z. A larger Z is further "down". The board draws
special tiles (`ShowSpecialTiles`), the Ascension beacon (`ShowAscensionTile`), move highlights
(`SetHighlights`, `SetMoveTarget`), reach rings (`SetReach`) and attack marks (`SetAttackMarks`). It also
holds the colour-blind modes (`ColorVisionMode`) used by marks and rings.

**`IslandMesh`** is a `static class` of mesh builders (`MakeRim`, `BuildIsland`, `BuildRock`, `ToTexture`). The
bumpy rim is seeded so the same seed gives the same island. It is called by `MapBackdrop`.

**`MapBackdrop`** (`MapBackdrop.Create(BoardView board)`) builds the world around the board from `MapSkin`: sky,
scrolling fire sea, the island, lava glow, floating rocks, edge rocks and embers, each a sprite or mesh at a
fixed sorting order (-60 to -28).

**`HexShape`** is **not** part of the board. It is a small `MaskableGraphic` that draws a hexagon in UI (with an
optional darker side edge), used by the How to Play pictures (`HelpPopup`, `HelpPopupScenes`) so they work with
no tile art. The real board tiles are made by `BoardView`.

**`MatchCamera`** (`MatchCamera.Create(MatchController)`) is the auto-battler style camera: tilted down, close,
following your avatar, sweeping in at the start of a match (a tap hurries it), swipe to pan and turn, wheel or
pinch to zoom. `MatchCamera.Recenter()` is wired to the Re-center button. Its player options
(`InvertRotation`, `InvertY`, `Sensitivity`, `Acceleration`) are static, saved properties set in Settings.
`PcControls` supplies the keyboard bindings (section 6.3). `ScreenPlane` is a small helper (used by the table
hands) for deciding whether a canvas is a screen overlay.

### 5.3 Cards on the table: `TableHandsView`, `CardView`, `CardBody`, `PlayQueue`, `CardFlightLayer`

**`TableHandsView`** (`TableHandsView.cs`, about 2200 lines, the biggest view) lays every Apostle's hand along
one side of the hexagonal table, like seated players. Yours is the bottom side and face-up. The others are
face-down, so only the count shows. It subscribes to `StateChanged`, pools its `CardView`s, and diffs hands
between refreshes to decide which cards to fly in (drawn) or out (played). Hover lifts a card and shows it
large with the reason if it cannot be played (`GetUnplayableReason`); click plays it; drag is section 6.1.
Online, other players' hands arrive as blank cards (`MatchSnapshot.HiddenCard`), so their played cards are
found from the discard pile rather than from their hand.

The hand's canvas is **world space** (so it tilts with the table), at sorting order 60 (6 when the hands are
not on screen). When the hand is inside the HUD overlay it gets `overrideSorting` with order 60 so the turn
badges (52) and piles (55) sort under it.

**`CardView`** (`CardView.cs`) draws one card from `CardCatalog` data, so it can never show a stat the rules do
not use. It implements the pointer handlers (enter, exit, click, begin/drag/end drag) and exposes C# events:
`HoverStarted`, `HoverEnded`, `Clicked`, `DragStarted`, `Dragged`, `DragEnded`. It does not know what a drag
means. `TableHandsView` subscribes and decides.

**`CardBody`** (`CardBody.cs`) is a `MaskableGraphic` with `[RequireComponent(typeof(CanvasRenderer))]`. It is
a single UI mesh with rounded corners, a coloured edge with thickness, a shadow and the `CardFaceUi` shader's
moving gloss, so cards look like the Collections' 3D card without a camera or render texture. Sizes are
shares of the card's width, so it looks right at any size. `CardBody.Create(parent, siblingIndex)` builds one
(called by `CardView`, `DrawPileView` and `PlayQueue`); `Show(sprite)` sets the art and `SetEdge(color)` the
edge colour.

**`CardViewer360`** is the Collections preview: one card as a real 3D object in its own small scene far from
everything, drawn into a texture only while on screen.

**`PlayQueue`** (`PlayQueue.Create(hudRoot, controller, actionBar)`) is the stack of queued cards on the left.
Each shows its real artwork and stats. Cards whose element combo is active glow and carry a COMBO tag. The
Strike button shows the element counters and totals. `ActionBar` executes the stack. It uses `DropTargetCue`
(the shared gold "drop here" border and halo, also used by the discard pile) and exposes `ContainsDrop(point)`
and `ShowDropGuide(...)` to `TableHandsView`.

**`CardFlightLayer`** (`CardFlightLayer.Create(Canvas canvas, CardView cardPrefab, RectTransform backTemplate,
float arcHeight)`) draws cards in flight, hand to discard and draw pile to hand. A flight is only a picture. The
rules already moved the card, and the pile and hand hide it until it lands. Opponents' cards fly face-down and
turn face-up as they land on the public discard pile.

Related: `DiscardPileView`, `DrawPileView` (world-space piles, sorting 55), `DiscardViewer` (the "Full Deck"
screen, `OnTop` 530, opened by tapping the discard pile).

### 5.4 Turn controls: `ActionBar`, `NamePlates`, `TurnQueueView`

- **`ActionBar`** holds the End Turn, Strike, No Attack, Cancel and direction buttons. It is assigned in the
  Inspector (built by `Build Match HUD`), subscribes in `OnEnable`, and unsubscribes in `OnDisable`. Every
  button just calls `MatchController`. It also decides what the hint text says.
- **`NamePlates`** (`NamePlates.Create(hudRoot, controller)`) floats a plate over each avatar: a sunken HP well
  with a shield segment and a tick every 10 HP, Souls and Corruption pips, a seat-number diamond, and a chip for
  buffs. It lives on its own **ScreenSpaceCamera** canvas (sorting 50), re-parented outside the HUD, so a
  plate tracks the avatar's world position through the perspective camera. Every drawn piece has an optional
  `UiSkin` slot (`PlateFrame`, `PlateSeatDiamond`, `PlatePip`). During a combo target pick a plate can be
  tapped. `BarTrail` is the "delayed white bar" under HP bars, shared by the plates, the HUD art and the panel.
- **`TurnQueueView`** (`internal`, `TurnQueueView.Create(hudRoot, controller, namePlates, phone)`) is the
  top-right "Turn Queue" button (an icon if `GameTurnQueueIcon` is filled, words otherwise) that shows seat-number
  badges over the avatars. Its badges are on their own canvas at 52, below the hand and piles.
- **`ApostlePanelView`** and **`ApostleHudArt`** are the portrait panel (the local player's top-left HUD art
  and the old opponent row). `ApostleHudArt.Create(parent, id, width, portrait, alwaysExpanded, showSeat)`.
- **`PhaseRotationView`** (`internal`) shows the turn-direction choice (clockwise or counterclockwise arrows,
  `TurnDirection.Forward` and `Backward`). It is created on the canvas at 160, and `MatchController` pauses the
  turn timer while it is revealing (`IsShowingPhaseRotation`).

### 5.5 `MatchOverlay`, banners, `PhaseBanner`, the result card

**`MatchOverlay`** (`MatchOverlay.Create(Canvas canvas, MatchController controller)`) is a stretched layer over
the table. It is created last, `SetAsLastSibling`, and `OnTop(go, 110)`. It owns:

- **The banner queue** at the top centre: "Your turn", eliminations, Awakening, Corruption, "Draw pile empty...",
  card swaps. `QueueBanner(text)` adds a line; death banners use their own queue and cut in front. Banners wait
  while `StrikeDisplay.Active` so a death is not announced before the last card lands. Timings go through
  `MotionStyle.Seconds`.
- **The Menu button** (top-right) and the menu box: Resume, Settings (`SettingsPopup.Open`), How to Play
  (`HelpPopup.Open`) and Leave Match. Leave asks first (confirm box at order 520). `OnDestroy` calls
  `MatchController.SetMenuPaused(false)` so the game is never left paused.
- **The "you are out" panel** when the viewer is eliminated.
- **The end screen**, the result card (below).

**`PhaseBanner`** (`PhaseBanner.Create(parent, controller)`) is made by the overlay and plays when the Phase
changes: a medallion with a Roman numeral (`PhaseBanner.ToRoman`) drops in, a ribbon unfurls, and "Capacity N"
fades in. Its timeline is a pure function `Apply(t)` of elapsed time in "designed" seconds
(`elapsed * MotionStyle.Speed`), so changing the animation speed changes nothing else. The art slots are
`UiSkin` `PhaseMedallion`, `PhaseRibbon` and `PhaseRibbonTail`. In the tutorial it moves down to clear the coach
card (`TutorialGuide.BannerTop`).

**The result card** is `MatchOverlay.ResultCard.cs`, a `partial` of `MatchOverlay`. It is built once on a
1280x720 design frame (so, like the menu, with `Kit.CreateFrame`) and refilled by `ShowEndScreen`: a medallion
(`MedalKind`), title, winner portrait, four stat tiles, standings, profile strip and buttons. There is a
"Show Result" button for coming back to it after "View Board".

### 5.6 Feedback effects: `FloatingNumbers`, `HitFx`, `FrameFx`, `TableEffects`

These are world-space effects. They are not canvases. They are pooled renderers or text meshes that face the
camera. `MatchController` creates and drives them. Views diff the match, the controller decides which effect.

| Class | What | Notes |
|---|---|---|
| `FloatingNumbers` | Rising damage, heal, Souls and Corruption numbers over an Apostle | `FloatingNumbers.Create(parent, duration, rise, fontSize)`, then `Show(worldPosition, text, color, delay, instant, fontScale, pop)`. Pooled, sorting order 70. Damage uses `delay` so it appears when the strike lands |
| `HitFx` | Slash arc and sparks at the contact point of a Strike | Owned by `TableEffects`. The arc runs on **real** time so it sweeps through the hit-stop freeze. Sparks run on **scaled** time so they hang in the air during the freeze, then burst. Sorting 42 and 43 |
| `FrameFx` | Plays `FxLibrary` frame animations at a world point | `FrameFx.Create(parent)`; `Play(FrameClip, position, height, ...)`. `OverPieces = 40`, `UnderPieces = 9`. Arcana effects use `PlayArcana` |
| `TableEffects` | Smoke trails, strike slash and flash, the slow aura under the current Apostle, defence glows, the dark vignette pulse (a canvas at -5), hit flash and camera shake | `TableEffects.Create(parent)`; methods such as `Smoke`, `Strike`, `SetAura`, `DarkPulse`, `AddTrauma`, `Shake`. Orders 8 to 40 |
| `TimeStopEffect`, `CardCinematic` | The World's stopped time and the legendary cards' moments | Draw just above the map, so tiles, pieces and HUD keep their colours. On Low graphics there is no moving wave |
| `LowHealthIndicator` | Red screen-edge pulse while your Vessel is low | Subscribes to `StateChanged`. Not clickable |
| `DropTargetCue`, `BarTrail` | Smaller shared pieces | See their summaries |

Note the layering comment in `TableEffects` and `FrameFx`: effects sit "over the pieces, but under the name
plates", so a hit never covers the HP bar that shows the damage. `Docs/Features/effect-layering.md` has the
history.

### 5.7 The tutorial, settings, chat, help

- **`TutorialGuide`** (`TutorialGuide.Create(hudRoot, controller)`), created only when
  `matchController.IsTutorial`. A coach card at the top centre walking through steps (walk to a Soul tile, end
  turn, play a combo, attack, Awaken and ascend). Each step has an allowed action set
  (`controller.SetTutorialActions(Steps[0].Allowed)`); the controller refuses everything else and raises
  `TutorialActionBlocked`, which makes the coach flash (`OnBlocked`). It reads the match and never changes it.
  Sorting order 200.
- **`TutorialHints`** (`TutorialHints.Create(hudRoot, controller)`) is the pointer: a bobbing gold arrow, a ring
  around the thing to touch and a short callout. The `TutorialHint` enum says what a step wants touched. When it
  cannot find the target (a card is being dragged, a Strike is playing, it is the bot's turn) it fades out
  instead of pointing at the wrong thing. It has **no** `GraphicRaycaster` on purpose, so it never catches taps.
  Sorting 190. `TutorialGuide.OnDestroy` destroys it, because it lives beside the card, not under it.
  See `Docs/Features/tutorial-hints.md`.
- **`SettingsPanel`** (`SettingsPanel.Build(parent, x, y, width)`) is the settings rows, shared between the
  main-menu Settings screen and `SettingsPopup` (the in-match box, `SettingsPopup.Open(canvasRoot)`, order 510,
  "above the help popup too"). One class, two hosts, so the settings cannot drift apart.
  `CancelBindingWithEscape` lets the Back key cancel a key rebind first.
- **`ChatView`** (`ChatView.Create(hudRoot, controller)`) is the Chat button (left of Menu), the picker with the
  preset lines (`QuickChat.Lines`), the emote slots and the mute switch, and the bubbles above each speaker's
  cards. It subscribes to `controller.ChatShown`, not `StateChanged`.
- **`HelpPopup`** (`HelpPopup.Open(canvasRoot)`, a `partial` with `HelpPopupScenes.cs` and
  `HelpPopupAnimations.cs`) is the six-page How to Play (Goal, Turn, Stats, Tiles, Elements, Cards). Each
  picture is a small animated scene made from the game's own art, falling back to `HexShape` and other drawn
  shapes piece by piece. Every number comes from `GameConstants`, `ElementCombo` and `CardCatalog`, so the help
  text cannot go out of date. It is built once per canvas and reused.

### 5.8 Canvas and sorting layers

The numbers below are the real ones from the code. World-space sprite orders and canvas orders share one
sorting-order scale in the camera, which is why they are listed together. A bigger number is drawn on top.

```mermaid
flowchart TB
    subgraph Popups["Popups (500 and above)"]
        P1000["1000  StudioIntro (menu only)"]
        P530["530  DiscardViewer"]
        P520["520  Leave-match confirm"]
        P510["510  SettingsPopup"]
        P500["500  HelpPopup and the OnTop default"]
    end
    subgraph Hud["HUD canvases (50 to 200)"]
        H200["200  TutorialGuide"]
        H190["190  TutorialHints (no raycaster)"]
        H160["160  PhaseRotationView"]
        H130["130  Chat picker"]
        H120["120  Chat, Turn Queue, Menu buttons, Re-center"]
        H110["110  MatchOverlay (banners, PhaseBanner, result card)"]
        H106["106  Stat pickups flying to bars"]
        H105["105  Card being inspected"]
        H100["100  Other HUD children, NetStatsView, telemetry"]
        H70["70  FloatingNumbers"]
        H60["60  Hand (TableHandsView)"]
        H55["55  Discard and draw piles"]
        H52["52  Turn queue badges"]
        H50["50  NamePlates (ScreenSpaceCamera)"]
    end
    subgraph World["World sprites and effects (-60 to 43)"]
        W43["43 and 42  HitFx sparks and arc"]
        W40["40  FrameFx over pieces, TableEffects strike"]
        W14["14  Avatars and piece art"]
        W13["13  Board icons"]
        W12["12 and 11  Pick ring, ring"]
        W10["10 and 9  Disc, halo, aura, FrameFx under pieces"]
        W8["8  Smoke"]
        Wm28["-28 to -60  Map: edge rocks, glow, island, embers, rocks, sea, sky"]
        Wm5["-5  Dark pulse vignette canvas"]
    end
    Popups --> Hud --> World
```

Reading it:

- The hand (60) is above the name plates (50) and badges (52): cards cover plates, not the other way round.
- Almost all HUD controls are lifted to 100 or 120 by `MatchHud` so they stay above the hand and piles.
- `MatchOverlay` (110) holds the banners and result card. The menus and confirmations it opens use their own,
  higher `OnTop` orders so they cover the overlay.
- Popups start at 500 so they cover everything in the HUD. The in-match Settings box (510) is above the Help
  popup (500) on purpose, as its code comment says.
- `FloatingNumbers` (70) is a world-space mesh above the board, pieces, piles and strike effects.
- Several canvas and sprite orders are close in value but live on different renderers. When you add something,
  choose its number from this ladder and explain why in a comment, as the existing code does.

---

## 6. Input

### 6.1 Drag and drop of cards

The chain is `CardView` (raw pointer events) then `TableHandsView` (meaning) then `MatchController` (rules).

1. `CardView` implements `IBeginDragHandler`, `IDragHandler`, `IEndDragHandler` and re-raises them as
   `DragStarted`, `Dragged` and `DragEnded` events.
2. `TableHandsView` subscribes when it creates a face (`CreateFace`: `face.DragStarted += OnDragStarted;` and so
   on).
   - `OnDragStarted`: only if `CanDrag(card)` (not choosing a combo target, menu closed,
     `GetUnplayableReason` is null). It remembers `_dragged`, tells the controller `SetDraggedAttackCard`, ends
     hover, brings the card to the front, and sets `CanvasGroup.blocksRaycasts = false` so the pointer can see
     what is under the card.
   - `OnDragged` / `FollowPointer`: moves the card to the pointer with
     `RectTransformUtility.ScreenPointToWorldPointInRectangle` (the hand is world-space), shows the queue's
     drop guide (`PlayQueue.ShowDropGuide`) and the card's aura on the avatar (`ShowCardAuraOnAvatar`).
   - `OnDragEnded`: if over the queue (`PlayQueue.ContainsDrop`) it calls `DropCardOnQueue`; if over your own
     hand it slides back; otherwise it calls `TryDropCardOnBoard(card, point)`, which attacks only if the drop is
     on a red-ringed Apostle. The comment in the code is clear: **the play queue is the only place cards are
     dragged into**, and the discard pile is not a drop target.
3. `EndDrag` restores `blocksRaycasts` and clears the guide and aura.

If the screen was resized mid-drag (`_screenResolution` changed) the drop is cancelled, because the hand's
layout is stale.

### 6.2 Tap to move, with a confirm tap

Board taps are handled in `MatchController` (`MatchController.cs`, search `TapTile`), not in a view, because
a tap is an action. The view side is `BoardView`, which turns a screen point into a tile and draws the marks.

- A board tap fires when the finger lifts without having swiped (`TryGetPress`), so panning or turning the
  camera never picks a tile by accident.
- `PickTile` uses `BoardView.TryPickTile` (the finger-friendly picker, section 5.2).
- `TapTile(tile)`: if the tile is in reach, and the serialized option `tapTwiceToMove` is on, the **first tap
  marks the tile** (`_moveTarget`, `RedrawMoveMarks`, and a "Tap again to move" floating number). A **second tap
  on the same tile** calls `TryMove`. A tap elsewhere picks that tile instead, or if out of reach clears the
  mark (and plays `UiSounds.NotAllowed()` when nothing was marked). With the option off, one tap moves.
- `TryMove` walks tiles further than one step along the shortest path (`StartWalk`).
- Online client: after sending a move, `MarkOnlineMovePending` shows the target with `SetMoveTarget(tile,
  pending: true)` until the host's snapshot confirms it. That is the same "show it now, the host decides" idea.

### 6.3 `PcControls`

`PcControls` (`internal static class`) is the keyboard side. `PcControls.Action` lists the actions (six move
directions `MoveEast`..`MoveSouthEast`, pan, turn, `Recenter`, zoom). Defaults are D, E, W, A, Z, X for moves,
arrow keys for pan, Q and R for turn, C for re-center, `=` and `-` for zoom. They are saved and re-bindable from
Settings (`Bind`, `Binding`, `CanBind`, `Label`; Esc cannot be bound).
`MoveFromScreen(origin, direction, board, camera)` maps a key (east, north-east, ...) to the correct neighbour
**as it appears on screen**, by projecting the six neighbours through the tilted camera and finding the best
rotation, so "east" is screen-right even when the camera has turned. Static state is cleared on Play.

### 6.4 Mobile safe area: `SafeHud`

`SafeHud.Apply(RectTransform root, Vector2 margin, ref Vector4 appliedInset)` moves the HUD in from the screen
edges to clear notches and rounded corners, using `Screen.safeArea` plus a margin on phones. It walks the
children a few levels deep: anything anchored to a point (a corner or edge) is shifted in, and anything that
stretches across the screen is looked inside instead. It applies only the **change** from the last inset
(`appliedInset`), so calling it every frame is cheap and it does not double-apply. On a PC with no notch it
moves nothing. `MatchHud` calls it from `KeepClearOfScreenEdges`, with `phoneHudMargin` as the margin. The
main menu does its own smaller version in `MainMenuView.LateUpdate` for the profile shortcuts.

`IsPhone` in `MatchHud` is `Application.isMobilePlatform` or, in the Editor, the `previewMobileInEditor`
checkbox, so you can test phone layout on a PC.

---

## 7. Animation and feel

### 7.1 `MotionStyle`

`MotionStyle` (static, `MotionStyle.cs`) is the single place for animation speed and easing. The style is
"heavy, deliberate": ease in and out, never bounce or overshoot.

| Member | Meaning |
|---|---|
| `Speed` | 1 is normal. Every animation divides its time by it. Set from the Inspector on `MatchController` |
| `Seconds(float designed)` | `designed / max(0.1, Speed)`. Wrap every designed duration in it |
| `InOut(t)`, `Out(t)`, `In(t)` | The easing curves, for `t` in 0..1 |
| `ShakeStrength`, `ShakeAllowed`, `AppliedShake`, `ScreenShake` | Screen shake setting (0 to 1), saved in PlayerPrefs |
| `ReduceFlashing` | Accessibility: white hit blink becomes a soft red tint, edge flash skipped |
| `Ring`, `Glow`, `Vignette` | Shared drawn sprites used by effects |

Use `MotionStyle` instead of your own easing or magic durations, so the speed and accessibility options apply to
your animation too. `PhaseBanner.Update` is a good model: it accumulates **unscaled** time, converts it to
designed seconds with `elapsed * MotionStyle.Speed`, and calls `Apply(t)`.

### 7.2 Unscaled time and hit-stop

The game freezes briefly on a hit (`HitStop.Freeze` in `Assets/Scripts/Managers` slows time for a fraction of a
second, at most 0.18 s). UI that must keep moving through the freeze (banners, `BarTrail`, the slash arc in
`HitFx`) uses unscaled time. Things that should hang in the air during the freeze (sparks) use scaled time.
Decide on purpose, and write which one in a comment, as `HitFx` does.

### 7.3 `PixelArtFit`

Button frames are 16 px tall with details (gold studs) in the middle rows. A 9-slice stretches the middle rows
when the button is taller, which turns studs into tall bars. `PixelArtFit` (`[RequireComponent(typeof(Image))]`)
sets `Image.pixelsPerUnitMultiplier` so the art's height equals the button's height. Only the middle columns
stretch sideways and every art pixel stays square. `StyleButton` adds it automatically when the button has art.
`MaxPixelScale` caps the pixel size so a big square icon button does not draw its frame at 6x.

### 7.4 `TextOutline`

Text on a busy background needs a dark outline (Art Bible, line 3). TextMesh Pro's own outline does nothing on
fonts created at runtime, and uGUI's `Outline` ignores TMP, so `TextOutline.Add(text, color, distance = 2f)`
creates eight copies of the label shifted around it and placed just behind it as siblings. Because they are
siblings, a `CanvasGroup` fade on the parent fades them too. `TextOutline.Remove`, `IsCopy` and `FindLabel` are
the helpers. `UiKit.StyleButton` adds an outline to Primary button labels and removes it when a button is
restyled to a calmer style. **Do not restyle a copy** (`ApplyTypography` returns early if `IsCopy`).

### 7.5 Other feel helpers

- `GothicTheme` (static) applies the dark gothic look over the HUD that `Build Match HUD` made:
  `ApplyToHud`, `ApplyToOverlay`, `ApplyToTable`, and `StylePanel(image, framed)`.
- `BarTrail` (delayed white bar plus a number that pops off the bar's end) is shared by every bar.
- `GraphicsQuality.AnimateUi` (in `Managers`, false on the Low tier) switches off decorative motion such as the
  menu shimmer.
- `Haptics` and `UiSounds` (in `Managers`) give tactile and audio feedback. `UiKit.StyleButton` attaches
  `UiSounds.ButtonSound` so every styled button clicks and hovers the same.
- `Docs/Features/game-feel-skill.md` and `Docs/Features/strike-impact.md` describe the hit-stop, shake and
  impact timing choices.

---

## 8. OOP and Unity patterns used here

### 8.1 Static `Create(...)` factories

Most views are made by a static method that builds the GameObject, adds the component, passes it its
dependencies, wires events, and returns it. Nobody writes `AddComponent<PhaseBanner>()` outside the class.

```csharp
// PhaseBanner.cs
public static PhaseBanner Create(RectTransform parent, MatchController controller)
{
    var go = new GameObject("PhaseBanner", typeof(RectTransform));
    go.layer = parent.gameObject.layer;
    var rect = (RectTransform)go.transform;
    rect.SetParent(parent, false);
    // ... anchors and size ...
    PhaseBanner banner = go.AddComponent<PhaseBanner>();
    banner._controller = controller;     // private field set from inside the class
    banner.Build(rect);
    if (controller != null)
        controller.StateChanged += banner.Refresh;
    banner.Refresh();
    return banner;
}
```

Why: Unity components cannot take constructor arguments, so a factory is the closest thing to "construct with
dependencies". It keeps `_controller` private (a static method inside the class may set another instance's
private fields), guarantees the wiring happens, and gives callers one line: `MatchOverlay.Create(canvas,
controller)`.

Note the last line: `banner.Refresh()` runs once at the end, so the view shows the current state immediately
instead of waiting for the next `StateChanged`.

### 8.2 Subscribe in one place, unsubscribe in `OnDestroy` (or `OnDisable`)

Two shapes exist. Pick the one that matches how the object is created.

**Created by a factory** (no scene object): subscribe in `Create`, unsubscribe in `OnDestroy`.

```csharp
// PhaseBanner.cs
private void OnDestroy()
{
    if (_controller != null)
        _controller.StateChanged -= Refresh;
}
```

**Placed in the scene** (assigned in the Inspector): subscribe in `OnEnable`, unsubscribe in `OnDisable`, as in
`MatchHud` and `ActionBar`:

```csharp
private void OnEnable()
{
    if (matchController != null)
        matchController.StateChanged += Refresh;
}
private void OnDisable()
{
    if (matchController != null)
        matchController.StateChanged -= Refresh;
}
```

Why it matters: `MatchController` can outlive a view (a new match, the HUD being rebuilt). A view that forgets
to unsubscribe stays in the event's list, gets called after it was destroyed, and throws
`MissingReferenceException`, or keeps garbage alive. Also note `if (_controller != null)` is a Unity null check
(the controller may already be destroyed during scene unload), see 8.6.

The same applies to other events (`ChatView` unsubscribes `ChatShown`; `TutorialGuide` unsubscribes
`TutorialActionBlocked`). Subscribe and unsubscribe must use the **same method** (`Refresh`), never a lambda,
or you cannot remove it.

### 8.3 Partial classes

`MainMenuView` (8 files), `MatchHud` (2), `MatchOverlay` (2) and `HelpPopup` (3) are `partial`. The parts share
private fields.

Use it to split a big view by **feature** (`MainMenuView.Lobby.cs` holds everything about the lobby). Do not use
it to hide a class that has too many responsibilities. If a part could stand alone with its own state, make it
a class (as `PhaseBanner` is separate from `MatchOverlay`).

### 8.4 `[RequireComponent(typeof(CanvasRenderer))]` on custom Graphics

```csharp
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CardBody : MaskableGraphic
```

`HexShape` has the same. In this project's uGUI version, `Graphic` does not add a `CanvasRenderer` by itself
(noted in `CLAUDE.md`). If a custom `MaskableGraphic` is added with `AddComponent` and has no `CanvasRenderer`,
it silently draws nothing, and there is no error to search for. The attribute makes Unity add the renderer
automatically whenever the component is added. Always put it on a new custom `Graphic`.

### 8.5 Nested enums for screens and modes

State that only one class cares about is declared inside it, as a private nested `enum`:

```csharp
private enum Screen { Main, Singleplayer, Online, Lobby, Collections, Avatar, Settings }
```

It cannot leak into other files, and adding a value is a local change. A `switch` over it (as in
`GoBackOneScreen`) is easy to review. Public enums are used only when other classes need them
(`UiKit.ButtonStyle`, `BoardView.ColorVisionMode`; `PcControls.Action` is `internal`; `TutorialHint` is top
level). Watch for name clashes with Unity or .NET types (`Screen`, and `Action`, which clashes with
`System.Action`).

### 8.6 Avoid `?.` and `??` on Unity objects

```csharp
// Wrong: ?. only checks the C# reference, not whether Unity destroyed the object.
var icon = UiSkin.Current?.GameChatIcon;

// Right, and what the codebase does:
Sprite icon = UiSkin.Current != null ? UiSkin.Current.GameChatIcon : null;
```

`UnityEngine.Object` overloads `==` so a destroyed object compares equal to `null`. The `?.`, `??` and `is
null` operators bypass that overload, so they would let a destroyed object through and you would hit a
`MissingReferenceException`. Use `!= null` and the ternary. (Plain C# objects that are not `UnityEngine.Object`
are fine with `?.`, and `StateChanged?.Invoke()` on a delegate is the normal, correct use.)

### 8.7 Static state is reset for "domain reload off"

Domain reload is off for faster Play mode, so statics survive between Play sessions. Every static cache or flag
must be reset:

```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
private static void ResetOnPlay()
{
    _looked = false;
    _current = null;
}
```

You will find this in `UiKit`, every skin class, `StudioIntro`, `MotionStyle`, `PcControls` and others. When you
add a `static` field to a view, add or extend its reset method.

### 8.8 Other conventions you will see

- **Events as the extension point.** `CardView` exposes C# events instead of knowing about its parent. The parent
  decides what they mean.
- **Object pools** for anything per-hit or per-frame (`FloatingNumbers`, `HitFx`, `FrameFx`, `TableEffects`,
  card views). After warm-up, nothing is allocated.
- **`internal` for helper views** that only the HUD creates (`TurnQueueView`, `PhaseRotationView`, `BarTrail`,
  `PcControls`), `public` for those others call.
- **Comments say why.** Look at the comment above `MatchHud`'s `OnTop` loop. It states the layering rule, not
  what each line does.

---

## 9. API reference

Signatures are copied from the source. If code and this table disagree, trust the code and fix the table.

### 9.1 `UiKit` (`Assets/Scripts/UI/UiKit.cs`)

**Layout**

| Signature | Notes |
|---|---|
| `public static RectTransform CreateFrame(RectTransform parent, string name)` | 1280x720 box, auto-scaled |
| `public static RectTransform CreateRect(string name, Transform parent)` | Plain child rect |
| `public static RectTransform At(RectTransform rect, float x, float y, float width, float height)` | Top-left origin, design pixels |
| `public static RectTransform Stretch(RectTransform rect, float inset = 0f)` | Fill the parent |
| `public static void OnTop(GameObject popup, int order = 500)` | Own canvas, override sorting, raycaster |

**Building blocks**

| Signature | Notes |
|---|---|
| `public static RectTransform Box(Transform parent, string name, Color fill, Color border, float radius, float borderWidth = 1f)` | Rounded panel, `Border` child |
| `public static RectTransform Circle(Transform parent, string name, float size, Color fill, Color border, float borderWidth = 1f)` | Round box |
| `public static TMP_Text Label(Transform parent, string name, string text, float size, TMP_FontAsset font, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)` | TMP text |
| `public static TMP_Text Button(Transform parent, string name, string text, ButtonStyle style, UnityAction onClick, float fontSize = 0f, float radius = 10f, bool distinguishMenuStyles = false)` | Returns the label |
| `public static void StyleButton(UnityEngine.UI.Button button, ButtonStyle style = ButtonStyle.Secondary, float radius = 10f, bool distinguishMenuStyles = false, bool useMainMenuArt = false)` | Restyles any button |
| `public static RectTransform Divider(Transform parent, float x, float y, float width)` | 1 px line |
| `public static Image AddBorder(RectTransform rect, Color color, float radius, float width)` | Ring child named `Border` |
| `public static void Round(Image image, float radius)` | Rounded sprite on an image |
| `public static void UseFrame(RectTransform box)` | Skin frame art on a box's border |
| `public static void AddButtonIcon(TMP_Text label, Sprite sprite, bool iconOnly = false, bool framed = false)` | Icon on a button |
| `public static void ApplyTypography(TMP_Text text, bool heading = false, bool emphasized = false, bool allowButtonFont = true)` | House fonts |

**Text, colour, art**

| Signature | Notes |
|---|---|
| `public static float MinText { get; }` | 17.5 on mobile, 13.5 otherwise |
| `public static float Readable(float size)` | Raise to the readable minimum |
| `public static Color Hex(uint rgb)` | Colour from `0xRRGGBB` |
| `public static bool MenuFrames { get; set; }` | True while the main menu is up |
| `public const float MenuPixelScale = 3f` | Menu art pixel size |
| `public const float FramedIconInset = 0.28f` | Icon inset on framed icon buttons |
| `public static Sprite PanelArt`, `ButtonArt`, `FrameArt` | From `UiSkin`, by `MenuFrames` |
| `public static TMP_FontAsset Display`, `DisplayHeavy`, `Inter`, `InterSemiBold`, `InterBold`, `ButtonFont` | Fonts |
| `public enum ButtonStyle { Primary, Secondary, Ghost, Outline }` | |

### 9.2 Public `Create` and `Open` methods of the main views

| Signature | File | Created by |
|---|---|---|
| `public static MatchOverlay Create(Canvas canvas, MatchController controller)` | `MatchOverlay.cs` | `MatchHud.Start` |
| `public static PhaseBanner Create(RectTransform parent, MatchController controller)` | `PhaseBanner.cs` | `MatchOverlay.Create` |
| `internal static PhaseRotationView Create(Canvas canvas, MatchController controller)` | `PhaseRotationView.cs` | `MatchHud.Start` |
| `public static MatchCamera Create(MatchController controller)` | `MatchCamera.cs` | `MatchHud.Start` |
| `public static MapBackdrop Create(BoardView board)` | `MapBackdrop.cs` | `MatchHud.Start` |
| `public static PlayQueue Create(RectTransform hudRoot, MatchController controller, ActionBar actionBar)` | `PlayQueue.cs` | `MatchHud.Start` |
| `public static NamePlates Create(RectTransform hudRoot, MatchController controller)` | `NamePlates.cs` | `MatchHud.Start` |
| `public static LowHealthIndicator Create(Canvas canvas, MatchController controller)` | `LowHealthIndicator.cs` | `MatchHud.Start` |
| `public static ChatView Create(RectTransform hudRoot, MatchController controller)` | `ChatView.cs` | `MatchHud.Start` |
| `internal static void Create(RectTransform hudRoot, MatchController controller, NamePlates namePlates, bool phone)` | `TurnQueueView.cs` | `MatchHud.Start` |
| `public static NetStatsView Create(RectTransform hudRoot, bool phone)` | `NetStatsView.cs` | `MatchHud.Start` (online only) |
| `public static TutorialGuide Create(RectTransform hudRoot, MatchController controller)` | `TutorialGuide.cs` | `MatchHud.Start` (tutorial only) |
| `public static TutorialHints Create(RectTransform hudRoot, MatchController controller)` | `TutorialHints.cs` | `TutorialGuide.Create` |
| `public static CardFlightLayer Create(Canvas canvas, CardView cardPrefab, RectTransform backTemplate, float arcHeight)` | `CardFlightLayer.cs` | `TableHandsView` |
| `public static DiscardViewer Create(Canvas canvas, MatchController controller, CardView cardPrefab, Func<int> heldCount)` | `DiscardViewer.cs` | `DiscardPileView` |
| `public static CardBody Create(Transform parent, int siblingIndex)` | `CardBody.cs` | `CardView`, `DrawPileView`, `PlayQueue` |
| `public static CardViewer360 Create(RectTransform box, float inset, Vector2 size)` | `CardViewer360.cs` | main menu Collections |
| `public static CardCinematic Create(Transform parent, TableEffects effects)` | `CardCinematic.cs` | `MatchController` |
| `public static TableEffects Create(Transform parent)` | `TableEffects.cs` | `MatchController` |
| `public static FrameFx Create(Transform parent)` | `FrameFx.cs` | `MatchController` |
| `public static TimeStopEffect Create(Transform parent, FrameFx frameFx)` | `TimeStopEffect.cs` | `MatchController` |
| `public static FloatingNumbers Create(Transform parent, float duration, float rise, float fontSize)` | `FloatingNumbers.cs` | `MatchController` |
| `public static HitFx Create(Transform parent)` | `HitFx.cs` | `TableEffects` |
| `public static ApostleHudArt Create(RectTransform parent, int id, float width, Sprite portrait = null, bool alwaysExpanded = false, bool showSeat = false)` | `ApostleHudArt.cs` | `ApostlePanelView` |
| `public static void Open(Transform canvasRoot)` (on `HelpPopup`) | `HelpPopup.cs` | `MatchOverlay` menu |
| `public static void Open(Transform canvasRoot)` (on `SettingsPopup`) | `SettingsPanel.cs` | `MatchOverlay` menu |
| `public static SettingsPanel Build(RectTransform parent, float x, float y, float width)` | `SettingsPanel.cs` | menu Settings, `SettingsPopup` |
| `public static void Create(RectTransform parent, Sprite art, Color dim)` (on `MenuBackdrop`) | `MenuBackdrop.cs` | `MainMenuView.Build` |
| `public static MenuAmbience Create(RectTransform parent, RectTransform source)` | `MenuAmbience.cs` | `MenuBackdrop` |
| `public static void PlayOnce()` (on `StudioIntro`) | `StudioIntro.cs` | `MainMenuView.Start` |

(`MenuBackdrop.Create` returns `void`. Check this before you write `var x = MenuBackdrop.Create(...)`.
`TurnQueueView.Create` also returns `void`.)

### 9.3 Helpers

| Signature | File |
|---|---|
| `public static float MotionStyle.Seconds(float designed)`, `InOut(float t)`, `Out(float t)`, `In(float t)` | `MotionStyle.cs` |
| `public static void SafeHud.Apply(RectTransform root, Vector2 margin, ref Vector4 appliedInset)` | `SafeHud.cs` |
| `public static TextOutline TextOutline.Add(TMP_Text text, Color color, float distance = 2f)` | `TextOutline.cs` |
| `public static void TextOutline.Remove(TMP_Text text)`, `IsCopy(TMP_Text)`, `FindLabel(Component root)` | `TextOutline.cs` |
| `public void PixelArtFit.Apply()`, `public float MaxPixelScale` | `PixelArtFit.cs` |
| `public Vector3 BoardView.GetWorldPosition(HexCoord tile)` | `BoardView.cs` |
| `public bool BoardView.TryGetTileAt(Vector3 worldPoint, out HexCoord tile)` | `BoardView.cs` |
| `public bool BoardView.TryGetTileAtScreen(Vector2 screenPoint, out HexCoord tile)` | `BoardView.cs` |
| `public bool BoardView.TryPickTile(Vector2 screenPoint, IReadOnlyList<HexCoord> pickable, out HexCoord tile)` | `BoardView.cs` |
| `public void FloatingNumbers.Show(Vector3 worldPosition, string text, Color color, float delay = 0f, bool instant = false, float fontScale = 1f, float pop = 0f)` | `FloatingNumbers.cs` |
| `public void FrameFx.Play(FrameClip clip, Vector3 position, float height, int sortingOrder = OverPieces, ...)` (two overloads, the second takes a `Color tint`) | `FrameFx.cs` |
| `public static string PhaseBanner.ToRoman(int number)` | `PhaseBanner.cs` |
| `public static ... Current { get; }` on `UiSkin`, `CardArtLibrary`, `FxLibrary`, `MapSkin`, `AvatarSkin` | each skin file |

---

## 10. Editor tools

All tools are in `Assets/Scripts/Editor` (namespace `SoulBind.Editor`) and show up under the **SoulBind** menu in
the Unity Editor. They are editor-only (not in builds). Most of them modify scenes or assets, so use version
control: look at the diff afterwards.

### 10.1 Build and release

| Menu item | File | What it does and when to use it |
|---|---|---|
| `SoulBind/Build Android APK...` | `AndroidBuilder.cs` | Raises the version (for example 1.0.3 to 1.0.4) and the Android version code (must go up so a phone accepts the APK as an update), then builds `Builds/Android/SoulBind-v<version>.apk` from the scenes in Build Profiles. If the build fails, the version is put back. Use for every release. Afterwards commit `ProjectSettings/ProjectSettings.asset` so the team continues from the same number. APKs are shared by sideloading from Google Drive. |
| `SoulBind/Build Windows` | `WindowsBuilder.cs` | Builds the PC version with the **current** version number into `Builds/Windows/SoulBind-v<version>/`. It does not raise the version (the Android build does that), so run the Android build first on a release. |

### 10.2 Scenes and HUD

| Menu item | File | What it does and when to use it |
|---|---|---|
| `SoulBind/Create Main Menu Scene` | `MainMenuBuilder.cs` | Run with the match scene open. Creates `Assets/Scenes/MainMenu.unity` (camera, EventSystem, Canvas with `MainMenuView`, 1920x1080 reference `CanvasScaler`) and puts the menu first and the match second in Build Settings. Use once for a fresh checkout, or if the menu scene is lost. The menu itself needs no other setup. |
| `SoulBind/Build Match HUD` | `MatchHudBuilder.cs` | Select the Canvas first. Builds the HUD hierarchy and saves the `ApostlePanelView` and `CardView` prefabs, all wired up. **Running it again replaces the HUD and the panel prefab with fresh placeholders**, so hand edits are lost. Use for a new match scene, not for small changes. |
| `SoulBind/Add Discard Pile` | `MatchHudBuilder.cs` | Adds only the discard pile on the table. Replaces the old one if run again. |
| `SoulBind/Add Draw Pile` | `MatchHudBuilder.cs` | Adds only the face-down draw pile, below the discard pile. |
| `SoulBind/Set Up Table Hands` | `MatchHudBuilder.cs` | Puts every Apostle's hand on the table, one along each side of the mat, and removes the old screen hand. Needs the HUD and both piles. |
| `SoulBind/Tidy HUD Layout` | `MatchHudBuilder.cs` | Moves HUD pieces that covered the table (card preview to the right edge, hint to bottom-left). Nothing is rebuilt. |
| `SoulBind/Set Up Online` | `OnlineSetupBuilder.cs` | Run with the match scene open. Adds the `NetworkMatch` object (a `NetworkObject` plus `NetworkMatch`, wired to the `MatchController`) and puts the scene right after the menu in Build Settings. Safe to run again, it only rewires. `NetworkManager` is created by `OnlineSession` at runtime. |

### 10.3 Art import and repair

| Menu item | File | What it does and when to use it |
|---|---|---|
| `SoulBind/Add Card Art Support` | `CardArtTools.cs` | Adds art layers to the `CardView` prefab and creates `Assets/Resources/CardArtLibrary.asset`. Needs the prefab from Build Match HUD. |
| `SoulBind/Fill Card Art From Folder` | `CardArtTools.cs` | Fills the `CardArtLibrary` from a folder of sprites (the folder selected in the Project window, otherwise `Assets/Art/Sprites/Cards`). |
| `SoulBind/Fix Card Art Import` | `CardArtImportTools.cs` | Sets every card image (fronts, element medallions, stat icons, the card back on the open scene's `DrawPileView`) to import with mipmaps and smooth filtering, so small cards on the table look clean instead of noisy. Safe to repeat after new art. |
| `SoulBind/Repair Menu Icon Assets` | `MenuIconAssetRepair.cs` | Re-points the `UiSkin` icon slots (`menuAvatarIcon`, `menuCollectionIcon`, `menuSettingsIcon`, `gameChatIcon`, `gameRecenterIcon`, `gameMenuIcon`, `gameBanner`) at the PNGs under `Assets/Art/UI`, forcing them to import as Single sprites. It also runs once per editor session automatically (`[InitializeOnLoad]`, guarded by `SessionState`). Use when an icon slot has gone empty after a re-import. See section 11.4. |
| `SoulBind/Avatar/Bake Portrait Head Anchors` | `AvatarHeadAnchorBaker.cs` | Works out where the head sits in every avatar frame and stores it on `AvatarSkin`, so the HUD portrait lines the head up the same way in every state. The textures are not readable at runtime, so it reads the source PNGs here. Run after changing avatar frames. |

### 10.4 Narrator, balance and simulation

| Menu item | File | What it does and when to use it |
|---|---|---|
| `SoulBind/Rebuild Narrator Library` | `NarratorLibraryTools.cs` | Fills `Resources/NarratorLibrary.asset` from the recordings in `Assets/Audio/Narrator/Normal` and `Raspy`, using `Docs/narrator-takes.csv` (voice, file, line id). A voice with new takes for a line replaces that voice's old clips; a voice without any keeps what it had. Same CSV, same result, so it is safe to repeat. Use after recording or renaming takes. |
| `SoulBind/Run Balance Simulation` | `BalanceSimulationMenu.cs` | Plays bot-vs-bot matches for 2, 4 and 6 Apostles and writes one report per size into `BalanceReports/` (next to `Assets`, not imported). Use after changing card or rule numbers. |
| `SoulBind/Run Balance Simulation (Smart Bots)` | `BalanceSimulationMenu.cs` | The same with `SmartBot`, which plays closer to a real player but is much slower, so it plays fewer matches. |
| `SoulBind/Simulate Special Tile Spawns (CSV)` | `SpecialTileSpawnSimMenu.cs` | Plays bot matches and records where the `Match` really places the special tiles at every Phase start. One row per tile into `Logs/`: phase, tileType, distanceToNearestApostle, targetSeat, targetVessel, targetCorruption. Use when tuning spawn numbers. |

A note on tests: EditMode tests (`Assets/Tests/EditMode`, `Tests.asmdef` references only `Soulbind.core`) are
run from the Test Runner window, since batchmode runs do not work while the Editor is open. That is outside the
`SoulBind` menu but is part of the same workflow.

---

## 11. Common tasks

### 11.1 Add a new menu popup

Say you want a "Credits" popup on the main menu.

1. **Add a field** to `MainMenuView.cs` (or a new `MainMenuView.Credits.cs` partial):
   `private GameObject _creditsPopup;`
2. **Write `BuildCreditsPopup()`** by copying the shape of `BuildQuitPopup` (section 2.7): a full-screen cover
   with `Kit.Scrim` and an "outside" `Button`, a `Kit.CreateFrame`, a `Kit.Box(..., Kit.Panel, Kit.GoldLine,
   14f)` panel with its own click shield, `Kit.Label`s with `Kit.Readable(...)` sizes, and `Kit.Button`s. End with
   `_creditsPopup.SetActive(false)`.
3. **Call it from `Build()`**, in the right order. Later popups draw on top of earlier ones. If it must show
   over the profile page, build it after `BuildProfilePopup`.
4. **Add `OpenCredits()`**: `_creditsPopup.transform.SetAsLastSibling(); _creditsPopup.SetActive(true);`
   and **`CloseCredits()`**: `_creditsPopup.SetActive(false);`.
5. **Add it to `HandleBack`** in `MainMenuView.Portrait.cs`, at the right depth, so Esc and Android Back close
   it before leaving the screen:
   `else if (_creditsPopup != null && _creditsPopup.activeSelf) CloseCredits();`
6. **Wire an opener**, for example a `Kit.Button(...)` with `OpenCredits` as the click action.
7. If it is a new **screen** rather than a popup, add a value to the `Screen` enum, a `_creditsScreen` object,
   a `SetActive` line in `ShowScreen`, and a case in `GoBackOneScreen` only if Back should not simply return to
   `Main`.
8. Use `distinguishMenuStyles: true` on buttons if Primary and Secondary must look different inside the popup.
9. Document it in `Docs/Features/` (a project rule: every change gets a note, with the decisions and why).

For a popup in the **match** instead, follow `HelpPopup.Open(Transform canvasRoot)`: build it once on first
call, find it again with `canvasRoot.Find("Name")`, `SetAsLastSibling`, and call `UiKit.OnTop(go, order)` with
an order from the ladder in section 5.8 (500 and up).

### 11.2 Add a new HUD widget that reacts to match changes

Say you want a small "Round N" label that pulses when the round changes.

1. Create `Assets/Scripts/UI/RoundPulse.cs`: `public sealed class RoundPulse : MonoBehaviour`.
2. Keep the controller and the **last seen** value:
   ```csharp
   private MatchController _controller;
   private TMP_Text _label;
   private int _lastRound;
   ```
3. Write a static factory (section 8.1):
   ```csharp
   public static RoundPulse Create(RectTransform hudRoot, MatchController controller)
   {
       RectTransform rect = Kit.At(Kit.CreateRect("RoundPulse", hudRoot), 20f, 20f, 200f, 40f);
       RoundPulse view = rect.gameObject.AddComponent<RoundPulse>();
       view._controller = controller;
       view._label = Kit.Label(rect, "Text", "", Kit.Readable(18f), Kit.Display, Kit.Title);
       controller.StateChanged += view.Refresh;
       view.Refresh();
       return view;
   }
   ```
   (For an edge-pinned widget set anchors yourself instead of `Kit.At`, which anchors to the top-left.)
4. Unsubscribe in `OnDestroy` (section 8.2).
5. In `Refresh`, read `_controller.CurrentMatch`, return if it is null, compare with `_lastRound`, animate only
   on change, then store the new value. On the first refresh of a new match, record without animating (see
   `MatchOverlay.Refresh`).
6. Run animations in `Update` with unscaled time converted by `MotionStyle` (section 7.1), not coroutines you
   cannot cancel.
7. Pick a sorting order from section 5.8. `MatchHud` lifts its **direct children** to 100, so if you create the
   widget under `hudRoot` before that loop runs it is raised for you. If you need a different order, add a
   `Canvas` yourself (the loop skips children that already have one) and call `Kit.OnTop(go, order)`.
8. Create it from `MatchHud.Start` next to the others, guarded the same way if it is online-only or
   tutorial-only.
9. Do not change match state from the widget. If it needs a new fact, add it to Core with a test.
10. If the fact must be visible online, remember snapshots: raise `BuildInfo.ProtocolVersion` if you change what
    snapshots, commands, card numbers or chat ids carry (see `CLAUDE.md`).

### 11.3 Add a new art slot with a fallback

1. Open the skin that fits (`UiSkin` for UI, `FxLibrary` for animations, `MapSkin` for the map).
2. Add a serialized field with a tooltip that says what the art is, its size, and what happens when empty:
   ```csharp
   [Tooltip("The badge behind the round number. About 64 px square. Empty: a drawn gold disc.")]
   [SerializeField] private Sprite roundBadge;
   public Sprite RoundBadge => roundBadge;
   ```
3. In the view, always check both the skin and the slot, and always have the drawn branch:
   ```csharp
   Sprite art = UiSkin.Current != null ? UiSkin.Current.RoundBadge : null;
   if (art != null) { image.sprite = art; image.color = Color.white; }
   else Kit.Round(image, 20f);            // the fallback shape
   ```
4. If the art is tinted by the game, say so in the tooltip: "Draw it in white".
5. Open `Assets/Resources/UiSkin.asset` in the Inspector and drop the sprite in. New fields show up empty on
   existing assets, so the game still runs before the art exists, which is the point.
6. Add the slot to `Docs/AssetSlots.md` and write the feature note in `Docs/Features/`.

For an animation, add a `FrameClip` field to `FxLibrary` and test `clip.HasFrames` before playing. For
something with no sprite at all (a colour), add a token to `UiKit`.

### 11.4 Import art without breaking slots

The full list is in `CLAUDE.md`, section "Art import gotchas". The short version, because it bites often:

- **Sprite Mode.** New PNGs often import as Multiple (auto-sliced). Skin slots expect a single sprite
  (`fileID: 21300000`). Set Single in the importer, or edit the `.meta`. `SoulBind/Repair Menu Icon Assets`
  does this for the menu icons.
- **Never replace an image by deleting it.** A deleted file gets a **new GUID** when you add it back, and every
  slot pointing at the old GUID goes empty. Overwrite the file in place so the `.meta` stays.
- **Pixel art settings.** Point filter, no compression. A logo shown smaller than its source looks better on
  Bilinear.
- **9-slice art.** Set the borders in the Sprite Editor. Frames and panels that the game tints are drawn in
  white and grey.
- **`.m4a` audio** cannot be imported. Convert it to `.ogg`.
- **Card art.** After adding card fronts run `SoulBind/Fix Card Art Import`.
- See `Docs/AssetSlots.md` for where each file goes, and `Docs/HowToAddAssets.txt` and
  `Assets/Art/UI/_README.txt` for folder conventions.

---

## 12. Things to watch out for

- **`Kit.Button` returns the label.** The button and its `RectTransform` are `label.transform.parent`.
- **A nested canvas needs a `GraphicRaycaster`**, or its buttons are dead. `Kit.OnTop` adds one. If you write
  `AddComponent<Canvas>()` yourself, add the raycaster too (unless you want taps to pass, as `TutorialHints`
  does on purpose).
- **`Screen` is ambiguous inside `MainMenuView`** (the nested enum versus `UnityEngine.Screen`).
  Fully qualify. `SoulBind.Element` (legacy) and `SoulBind.Core.Element` clash in the same way.
- **Do not use `?.` or `??` on Unity objects** (section 8.6).
- **Reset your statics** (section 8.7).
- **Popups on the menu rely on sibling order.** Build order and `SetAsLastSibling` decide what is on top.
- **The match HUD is a hybrid** (section 1.3). If something you expect to find in code is missing, look in
  `SampleScene.unity` and `MatchHudBuilder.cs`.
- **On desktop everything runs on a 1.5x scaled canvas** (1920x1080 reference over a 1280x720 frame), so a
  number in design pixels is not a screen pixel.
- **After changing what commands, snapshots, card numbers or chat ids contain**, raise
  `BuildInfo.ProtocolVersion` (currently 12 in `Assets/Scripts/Utility/BuildInfo.cs`). It is a Managers and
  Core concern, but UI changes such as new chat lines or emotes can trigger it.
- **Release checklist:** raise `bundleVersion` and the Android version code, then
  `SoulBind > Build Android APK...`. Never commit keystores or secrets (the repo is public).

### Related documents

- `CLAUDE.md`: project rules and import gotchas
- `Docs/ArtBible.md`: the approved style, palette and type
- `Docs/AssetSlots.md`: which asset goes in which slot
- `Docs/TechPlan.md`: security, updates, memory, platforms
- `Docs/Features/README.md`: index of feature notes. Good starting points for this layer are `phase-banner.md`,
  `result-card.md`, `play-queue-look.md`, `nameplate-gilded.md`, `tutorial-hints.md`, `match-setup.md`,
  `effect-layering.md`, `readable-text.md`, `text-outline.md` and `menu-button-art.md`.
