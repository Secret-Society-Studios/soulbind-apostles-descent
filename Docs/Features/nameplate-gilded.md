# Name plates: "Gilded reliquary" (2026-11-30)

## What it does

Opponents' name plates (`Assets/Scripts/UI/NamePlates.cs`) are restyled to option A of the design canvas
"Name Plate HP Bar" (the user said the old plate was off theme). Built with the Unity uGUI skill's rules
(fully qualified UI types in new code, TMP text, raycastTarget off on decoration). Not yet seen in game.

Plate parts (object names under `Plate N`):

| Part | Look |
|---|---|
| Panel | `UiKit.Panel` fill; 1 px rims: `PlateOutline` (outside, near-black), `PlateBorder` (antique gold; bright gold on the current turn), `PlateRaised` (inside) |
| Name row | the Apostle's name in its seat colour, above the HP well (kept for colour-blind players) |
| Seat number | `SeatNumber`: a gold-edged diamond outside the plate's left, centred on the HP row; the number is not rotated |
| HP well | `VesselWell` dark border, `WellRim` bronze, `VesselTrack` dark red; `Fill` in the ring red (`RingHealthColor`) with 2 px `Shine` / `Shade` bands; purple when Corrupted; `Tick 1..9` every 10 HP of the bar's scale (`ApostleHealthDisplay.GetCapacity`, so ticks move when a shield stretches the scale); white HP text with dark outline; shield segment with its own bands; the white damage trail is kept |
| Souls | `SoulPips`: 20 gold pips, then the number in gold; the soul-lock padlock sits over the pips' right end |
| Corruption | `CorruptionPips`: 10 purple pips (the severe threshold; above 10 all stay lit), then the number |
| Buffs | `BuffChip`: inset fill, gold rim, bright-gold text, sized to the text, hidden when empty |

## Files

- `NamePlates.cs`: the plate builder was rewritten; `Create`, `LateUpdate` (distance fade, eliminated-viewer
  fix, on-screen clamp), `IsAlive`, `OnPlateClicked` keep their behaviour. Plate is 300 x 83.
- `UiKit.cs`: colours `PlateOutline`, `HpTrack`, `HpHighlight`, `HpShade`, `CorruptedHighlight`,
  `CorruptedShade`, `ShieldHighlight`, `ShieldShade`, `PlateTick`, `PipUnlit`, `PipUnlitTop`, `PipCorruption`,
  `PipCorruptionTop`.
- `UiSkin.cs`: optional slots `plateFrame` (9-sliced panel and border), `plateSeatDiamond`, `platePip` (white,
  tinted by the game). Empty slots use the drawn shapes.
- `ApostleHudArt.cs`: `ApostleHealthDisplay.GetCapacity` (split out of `GetSegments`, same maths) and an
  optional font size on `CreateShield`. Your own panel and the compact bar look the same.

## Decisions

- **Plates no longer use the HUD art (`ApostleHudArt`).** So there is no hover/tap expansion and no "Souls
  locked · -N HP per turn" sentence on opponents' plates; the tag line (SOULLOCKED, AWAKENED...), the
  Corrupted mark and the padlock still show those states.
- **The name row stays**, so the plate is 83 tall instead of about 61.
- Buff text keeps its per-kind colours over the gold base.

## Check in game

- The padlock covers about 5 of the 20 Souls pips when Souls are locked.
- Ticks at 20/40/60/80 % with no shield; shifted with a big shield.
- On phones the 1 px rims are drawn at 1.2 px (scale), so slightly soft rather than pixel-sharp.

## Second pass: closer to the mockup (2026-11-30)

The user said the first build didn't look like the mockup. Differences fixed:

- **No name row** (the mockup has none): the plate is frame, HP well, pips row. The seat-colour strip and its
  recolour logic went with it; seat identity is the diamond number. Plate 300 x 66 (was 83).
- **Thicker lines**, since 1 px rims vanished at real size: outline, gold border and raised line are 2 px each.
- **HP well 34 px** (2 px dark border, 2 px bronze rim, 26 px track), 3 px shine/shade bands, 2 px ticks.
- **Pips 5 x 14 px** with 1 px gaps and a 2 px top highlight; Souls group left, Corruption group packed right;
  icons 18 px; number boxes 30 px.
- **Seat diamond** 34 px square (about 48 px across) with a 2 px gold border, 4 px outside the plate.
- **Buff chip** 2 px gold border, 4 px padding, 4 px above the plate.

The table above (name row, 1 px rims, 83 px) describes the first pass. Check on a phone: two-digit numbers
at 22 px may crowd the 6 px gap between the Souls and Corruption groups, and the padlock (up to 22 px) sits in
an 18 px row.
