# How to Play popup

## What it does

The How to Play popup (opened from the match Menu) is six picture pages with tabs, built from a mock-up the
user supplied:

| Tab | Picture | Caption |
|---|---|---|
| GOAL | Souls icon + "20", your Apostle on a start hex, a dotted trail to a gold Ascension hex | Collect 20 Souls to Awaken, then reach the Ascension Hex. Or be the last Apostle standing. |
| TURN | 8 capacity pips (5 lit), then MOVE + PLAY + ATTACK icons | Spend Capacity to move (2 per step), play cards and attack. Capacity grows every phase: 8 · 12 · 15. |
| STATS | Heart, Souls flame, Corruption flame with VESSEL / SOULS / CORRUPTION | Vessel is your health, Souls win the game, Corruption hurts (-2 a turn from 5, -4 from 10). |
| TILES | Heal, Purify and Soul hexes with their amounts, "Return every phase" | Step on tiles to heal, cleanse or gain Souls. They return every phase. |
| ELEMENTS | The four element medallions with their combo effect, "2 of a kind = combo" | Play 2 cards of the same element in one turn to trigger its combo. |
| CARDS | "{count} ARCANA" over a fan of card backs with The Fool in the middle | Each card has its own power. Tap a card in game to read it. |

The numbers above are today's values. In code, every number comes from `GameConstants`, `ElementCombo` or
`CardCatalog`, so the pages stay correct when the rules change.

**Controls:**
- **Tabs:** jump to any page.
- **CLOSE:** closes the popup.
- **Square dots:** show which page you're on.
- **NEXT:** goes to the next page, and becomes DONE on the last page.

It always opens on GOAL. Escape (via `MatchOverlay`) still closes it.

## Files

- `Assets/Scripts/UI/HelpPopup.cs`: rewritten. `HelpPopup.Open(Transform)` is unchanged.
- `Assets/Scripts/UI/HexShape.cs` (new): a drawn hex graphic with an optional darker edge for depth. The help
  pages use pointy-top, like the board's tiles.

## Art, with fallbacks

Every picture uses art the game already has. If a slot is empty, a drawn shape is used instead, so a page is
never blank.

| Picture | Art | Fallback |
|---|---|---|
| Apostle | `AvatarSkin.Idle[0]` | A drawn block |
| Souls, heart, corruption icons | `UiSkin.ApostleHudSoulIcon / Heart / CorruptionIcon` | Coloured discs |
| Capacity pips | `UiSkin.CapacityPipLit / Spent` | Gold and dark squares |
| Card back, The Fool | `CardArtLibrary.Back`, `GetFront(Fool)` | Drawn cards |
| Attack icon | `EffectIcons` sword (from the drag aura) | n/a, drawn in code |
| Move icon | A drawn double chevron | n/a |
| Special tiles | `BoardView.SpecialArt(type)` on drawn hexes in the board's tile colours | Drawn marks: +, star, Souls icon |
| Element medallions | `CardArtLibrary.GetElement` | Gold-ringed discs in the element colours |

## Decisions

- **Mock-up layout, game colours.** The mock-up was navy and yellow. The user chose to keep its layout (tabs,
  picture box, caption, Close, dots, Next/Done) in the game's own dark-and-gold menu style, so it matches the
  other menus. The active tab is gold.
- **Rules come from the code, not the mock-up.** Two places in the mock-up didn't match the rules:
  - **Soul tile:** the mock-up said +2 Souls. The game gives +3 (`SoulTileAmount`).
  - **Combos:** the mock-up said "x2 x3 combo". A combo triggers once, on the second card of an element
    (`ElementCombo.CardsNeeded`), so the page says "2 OF A KIND = COMBO".
  - The element sub-lines add the real amounts to the mock-up's words, for example "SHIELD +2 DEF".
- **The interactive demos were removed.** The old popup had tap-to-try demos, fact cards, a Reset button and
  a Back button, and covered Combos and Corruption on their own tabs. The new design is picture pages:
  Combos became ELEMENTS, and the Corruption details moved into the STATS caption. The tabs replace Back.
- **The tile marks are cream, not coloured.** A red "+" on the red Heal hex would vanish.
- **No ⟳ symbol on "Return every phase".** The pixel font may not have that glyph, and a missing glyph shows
  as a box.

## Check in Play mode

- **Caption fit:** the longest captions (TURN, STATS) may need three lines. The caption auto-sizes down to
  18 pt.
- **Card fan:** it assumes the card art is about 5:7.
- **Pixel art:** the avatar, icons and sword should look crisp.

## 2026-11-29: Animated mini tutorial

Each page's picture now plays a short looping demonstration of its rule. Nothing was added to the layout; the
animation moves, tints and scales the pieces each page already builds.

| Page | Loop | What happens |
|---|---|---|
| GOAL | 4.4 s | Souls counter ticks 0 to 20 (0.1-1.1 s). The Apostle hops 4 steps along the dotted trail (1.3-3.1 s), dots light as it passes. The Ascension hex flashes twice (3.2-4.0 s). |
| TURN | 4.6 s | Capacity pips drain 2 at a time (`MoveCapacityCost`) as MOVE (0.5 s), PLAY (1.5 s), ATTACK (2.5 s) pop and their labels light gold. All pips refill left to right at 3.5-4.0 s. |
| STATS | 4.2 s | Corruption counter ticks to the threshold (5) while the flame grows and wobbles, then flushes red. At 1.9 s the heart pulses, Vessel drops 50 to 48 and "-2" floats off it. Numbers fade out at the end of the loop. |
| TILES | 6.2 s | The Apostle hops in from the left and lands on Heal (0.85 s), Purify (2.65 s), Soul (4.45 s). Each hex pops and its amount (+5 VESSEL, -1 CORRUPTION, +3 SOULS) floats up above it. |
| ELEMENTS | 8.4 s | 2.1 s per element, in order. Two medallions slide together, burst in a ring in the element's colour, the medallion pops and its effect line glows. The "2 OF A KIND = COMBO" text pops. |
| CARDS | 4.4 s | The four card backs start folded behind The Fool (face down), spread into the fan (0.5-1.3 s), then The Fool lifts and flips face up (1.6-2.3 s). It folds shut again at 3.8-4.3 s. |

All numbers still come from `GameConstants` and `ElementCombo`.

**How it works.** Each page is a pure function of one clock (`ApplyPage(page, t)` in
`HelpPopupAnimations.cs`). The clock restarts at 0 whenever `ShowPage` runs (opening, a tab, NEXT), and runs
on `Time.unscaledDeltaTime`, so it plays while the match is paused behind the popup. `Update` only runs while
the popup is active, so closing it stops everything. Easing is `MotionStyle` (InOut, Out), and
`MotionStyle.Speed` scales the whole clock.

**Tuning.** Loop lengths are `LoopSeconds` (one per tab). Event times are the literals at the top of each
`ApplyXxx` method (TILES and TURN have named constants).

**Reduced motion.** On Low graphics (`GraphicsQuality.AnimateUi` false) nothing animates and each page shows
its still picture (`ApplyPage` with t = -1): the same pictures as before, including the Apostle at START on
GOAL, 5 lit pips on TURN, and no extra numbers or floating text. There is no separate reduce-motion setting
in the game.

**New text.** The demo adds Vessel and Corruption numbers (44 px), "-2" (56 px) and the tile amounts (30 px),
all over the 20 / 26 px minimum.

**Limits and checks.**
- Nothing was compiled or run when this was written. Check in Play mode: the Apostle's size on TILES (it is
  104 px and covers part of the tile art while it stands there), the float text above the hex tips (it sits
  near the top edge of the picture), and the ELEMENTS ghost medallions when the element art slot is empty
  (a soft coloured disc is used).
- The Fool is flipped by squashing its width; without card-back art it just hides its name while face down.
- The TURN pips show 8 lit at the start of the loop, not the still picture's 5.
- Files: `HelpPopup.cs` is now `partial` and stores references to the pieces it builds;
  `HelpPopupAnimations.cs` (new) holds the clock and the six animations.

## 2026-11-29: Scenes from game art

The first animation pass moved simple pieces (icons, drawn hexes, discs). Each page is now a small scene made
from the real game assets, like a still from the match: the map's hex tiles as the floor, the real Apostle
frames, real cards and the real effect animations, on a dark picture with a faint red lava glow under the
floor. Tabs, captions, dots, CLOSE / NEXT / Esc and every rule number are unchanged (numbers still come from
`GameConstants`, `ElementCombo` and `CardCatalog`).

| Page | Loop | Scene | Assets |
|---|---|---|---|
| GOAL | 6.4 s | A row of 5 hexes, the last one gold with a glow (Ascension). Big Souls counter ticks 0 to 20 (0.3-1.6 s). The awakened aura plays on the Apostle (from 1.7 s). It walks the row with the walk frames (2.4-4.6 s), dots along the route light as it passes, then the Ascension hex flashes twice. | Hex floor, `AvatarSkin` Idle / WalkRight, `FxLibrary.AwakenedAura`, `UiSkin.ApostleHudSoulIcon` |
| TURN | 7.0 s | Capacity pips on top, three hexes (you, empty, enemy), a small hand and a queue slot at the bottom. You step one hex (0.3-1.1 s, pips drop by `MoveCapacityCost`, "-2" floats). The Magician lifts and flies from the hand into the queue (1.4-2.2 s, pips drop by its CAP, "-1"). You strike (2.7 s, attack frames), the enemy flinches (3.0 s, damaged frames) and a red number shows the card's ATK. A Soul icon flies from the enemy to you ("+1"). Pips refill (5.2-5.8 s). | Hex floor, Apostle Idle / WalkRight / AttackRight / DamagedLeft (two seat colours), `CardArtLibrary` fronts for 3 cards, `UiSkin` capacity pips and soul icon |
| STATS | 7.0 s | Vessel, Souls and Corruption counters above one Apostle on a hex. Corruption ticks 0 to 5 (0.3-1.4 s): the Apostle switches to the Corrupted idle frames, the corruption aura plays, then Vessel drops 50 to 48 (2.0 s, "-2" floats off the heart, damaged frames). Corruption ticks to 10 (3.0-4.0 s): severe idle frames, then Vessel 48 to 44 ("-4", 4.5 s). | Apostle Corrupted and Severe frames, `FxLibrary.CorruptionAura`, `UiSkin` heart, soul and corruption icons |
| TILES | 7.0 s | A row of 7 hexes: plain ones with Heal, Purify and Soul between them (the real tile art floating over a tinted hex, like the map). The Apostle walks onto each (arrives at 0.8, 2.9 and 5.0 s): heal aura and "+5", purify aura and "-1 COR", soul pickup effect and "+3 SOULS". The hex pops. | `BoardView.SpecialArt`, `FxLibrary.HealAura / PurifyAura / SoulPick`, Apostle frames |
| ELEMENTS | 7.0 s | 1.75 s per element, in order. Two real cards of that element (the first two in `CardCatalog`) slide together, the element's card effect clip plays over them (0.65 s into its turn), the medallion pops and its effect line glows. Past elements stay lit, coming ones are dim. | `CardArtLibrary` fronts and medallions, `FxLibrary.GetCardElement(element)` |
| CARDS | 6.0 s | "{count} ARCANA" on top. A pile of five card backs fans out (0.3-1.2 s) and the cards turn face up one by one (Magician, High Priestess, Emperor, Sun). The Fool in the middle then lifts and flips (2.2-3.0 s). It folds shut again at 5.0-5.6 s. | `CardArtLibrary` fronts and back |

**How it works.** The clock, restart on tab open, unscaled time, `MotionStyle.Speed` and the Low graphics still
frame are the same as in the first pass: each page is `ApplyPage(page, t)` and the still picture is `t = -1`.
New: every page has a `CanvasGroup`, and the scene fades in over 0.2 s and out over the last 0.35 s, to hide the
jump back to the first frame. The still picture shows the end of each scene's action (TURN: the Apostle next to
the enemy, the card in the queue and 5 pips; GOAL: 20 Souls, Apostle at START).

**Parts.** `HelpPopupScenes.cs` builds the pieces:
- `Actor`: the Apostle as a UI `Image`, feet at its pivot, frames chosen like the board's `AvatarAnimator`
  (normal / Corrupted / severe forms, the severe idle-right mirrored while `MirrorSevereIdleLeft` is on, the
  Corrupted attack borrowing its walk frames). Pixel art is zoomed by a whole number (`PixelScale`).
- `Fx`: one `FxLibrary` `FrameClip` played as UI frames (loops or plays once, hides when done).
- `TilePiece`: a map hex (`BoardView.PlainTileArt`, or a drawn `HexShape` in `BoardView.PlainTileColor`) with the
  special-tile art on top.
- `CardPiece`: a real card or a drawn one, with a face-up / face-down flip by squashing the width.

**Seat colours.** The board tints the Apostle with a shader (grey pixels fully, painted pixels lightly). A UI
`Image` can only multiply one colour, so the normal form uses `AvatarSkin.Tinted(seat)` and the Corrupted and
severe forms a lighter tint (`PaintedTintFraction`). You get your own saved colour (`ApostleColors.LocalChoice`),
the enemy the next palette colour.

**Fallbacks, piece by piece.**

| Missing | Shows instead |
|---|---|
| Plain tile art (it is empty in `SampleScene` today, so this is the normal look) | Drawn hex in the board's tile colour (`BoardView.PlainTileColor`, or stone grey when there is no board, e.g. in the main menu) |
| Special tile art | The plus, star and Souls marks (`DrawTileIcon`) |
| Apostle frames | A 34 x 60 block in the seat colour (it still moves) |
| An FX clip (aura, heal, purify, soul pick, card element) | A soft glow in that effect's colour. For an element with no clip, the old burst ring as well |
| Card fronts | Drawn card with the card's name (hidden while face down) |
| Card back | The front stays showing |
| UiSkin icons and pips | Coloured discs and squares, as before |

**Timings and tuning.** Loop lengths are `LoopSeconds` in `HelpPopupAnimations.cs` (all within 6 to 7 s). Event
times are the `const float` lines at the top of each `ApplyXxx` method. Sizes (tile width, Apostle height, card
size, row positions) are the constants at the top of `HelpPopupScenes.cs`. `ElementCycle` is the time per element.

**Text sizes.** New text uses `Txt(size)`: at least 20 px on desktop and 26 px on phones
(`Application.isMobilePlatform`). Scene colours are derived from `UiKit` and the existing tile colours; no new
literal colours were added except the tile tints already in `HelpPopup.cs`.

**Small additions elsewhere.** `BoardView` got two read-only getters, `PlainTileArt` and `PlainTileColor`.

**Check in Play mode (nothing was compiled or run when this was written).**
- The Apostle's size and feet position on the hexes (`ActorHeight`, `FeetOffset`), and that the walk frames
  face right.
- The tile art: `SampleScene` has no plain tile art, so check the drawn hex looks right beside the floating
  Heal / Purify / Soul icons. If plain art is added later, check `TileW` and `TileGap` against its shape.
- Effect clip sizes (`Fx.Target`, 150 to 170 px) against the Apostle, and that the loop clips (awakened,
  corruption) look right on the walk.
- Enemy idle faces the same way as yours (the base idle art has no left / right version).
- Card flight on TURN passes over the hexes cleanly; drawn-card names are small on the hand cards.
- Phone width: the 26 px text on the TILES row (names and lines under the hexes) and the STATS hint lines.
- The damage on TURN is the played card's printed ATK (the Magician's +1 ATK effect is not added).
