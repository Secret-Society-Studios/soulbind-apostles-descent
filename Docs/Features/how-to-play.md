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
