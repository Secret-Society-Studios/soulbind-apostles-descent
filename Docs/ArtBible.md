# Art Bible — SoulBind: Apostle's Descent

> **Status: APPROVED** (2026-11-28). It was written from choices already in the game: the `UiKit`
> palette, the seat and element colours, the fonts in use, and the pixel art. Nothing here is new, it just
> writes the rules down. New art and UI must follow it; change this file first if a rule needs to change.

## The three lines

1. **Style:** dark gothic fantasy in **crisp pixel art**: hooded Apostles, flat-coloured icons and pixel type,
   over a moody 3D-lit lava island. Pixel art is never smoothed or blurred.
2. **Palette:** near-black warm panels with **antique gold** lines. Colour is meaning: red Vessel, gold Souls,
   purple Corruption, and the four element hues. Lava orange is the world, not the UI.
3. **Type:** **Silkscreen** (pixel) for all game text; **Playfair Display SC** only for button labels. Text on
   busy backgrounds gets a dark outline.

## Palette (source of truth: `Assets/Scripts/UI/UiKit.cs`)

**UI surfaces and lines**

| Name | Hex | Use |
|---|---|---|
| Background | `#100F0D` | Deepest backdrop |
| Field / Inset | `#100F0E` / `#161513` | Inset wells, picture boxes |
| Panel | `#1C1B19` | Panels and popups |
| Raised | `#2D2B27` | Raised controls, inactive tabs |
| Line | `#46413A` | Quiet borders and dividers |
| BronzeLine | `#5A4628` | Secondary frames |
| GoldLine | `#8A6D3B` | Panel borders |

**Gold and text**

| Name | Hex | Use |
|---|---|---|
| Gold | `#DBB261` | Accents, active states, drop cues |
| GoldBright | `#FFDB80` | Highlights, hover, "over target" |
| Title | `#F2C766` | Titles |
| Text | `#F5EBD8` | Body text |
| Soft / Muted | `#D9C9A8` / `#B8AA92` | Secondary text |
| PlayFill / PlayText | `#B8862E` / `#1A1008` | Primary button fill / text |

**Meaning colours**

| Meaning | Colour |
|---|---|
| Vessel (HP) | red `(0.90, 0.40, 0.45)`, ring `#9A0000` |
| Souls | Gold |
| Corruption | purple `(0.55, 0.30, 0.70)`, severe `(0.85, 0.15, 0.30)` |
| Shield / DEF | pale blue `#9BD2F4` |
| Heal / Purify / Soul tiles | `(0.90, 0.40, 0.45)` / `(0.50, 0.75, 0.95)` / `(0.68, 0.45, 0.90)` |
| Card effect aura | attack red, heal green, purify pale blue, buff gold, debuff purple (`MatchController.Aura*`) |

**Seat colours** (`ApostleColors`): red `(0.85,0.25,0.25)` · blue `(0.25,0.50,0.95)` · green `(0.30,0.80,0.40)` ·
yellow `(0.95,0.80,0.20)` · violet `(0.70,0.40,0.90)` · orange `(0.95,0.55,0.20)`. These tint the grey parts of
the avatars (70%) and the painted Corruption art lightly (25%). See `Docs/Features/avatar-seat-tint.md`.

**Elements:** Radiance (gold), Celeste (blue), Crimson (red), Nocturne (purple). Use `CardView.GetElementColor`;
never pick a new hue for an element.

## Rules

- **Pixel art:**
  - Point filter, no compression.
  - Scale by whole numbers (2x, 3x) where the art is shown at its own pixel size, for example the effect
    icons at 32 px for 16 px art.
  - A logo shown smaller than its source may use bilinear.
- **New colours go in `UiKit`** (or a named constant beside the feature), never as a one-off literal. *Today about
  270 `new Color(...)` literals live across 49 files. Move them over time; don't add more.*
- **Readable text:** at least 26 canvas px on phones and 20 on desktop for anything gameplay-critical
  (`Docs/Features/readable-text.md`).
- **Outlines:** text over art or colour gets a dark outline. Use 8 shifted copies (the strike button's
  technique); TMP's own outline doesn't work with the runtime pixel font.
- **Frames:** panels use the menu frame art (`UiSkin.MenuFrame` / `UiKit.PanelArt`) with GoldLine borders.
  Avoid boxing every element; spend the boldness on one thing per screen.
- **Effects:** short (0.3-0.8 s), palette-coloured, no white defaults. One glowing accent per frame.

## Known exceptions (to resolve)

- **Card art:** some card illustrations are painted and semi-realistic (for example Judgement), which clashes
  with the pixel art everywhere else. Either give all 22 cards one consistent treatment, or keep the painted
  cards as "artifacts" but make sure every card shares that one painted style and the same frame. This needs
  an artist.
- **Severe idle-right avatar frames** still have the normal form's grey hood. A workaround mirrors idle-left
  (`Docs/Features/avatar-severe-idle-right.md`).
