# Smarter floating plates (2026-11-30)

## Why

Apostles stand next to each other constantly, because attacks need a neighbour. Their floating plates,
each with a "SOULLOCKED" / "AWAKENED" tag and a buff line ("+3 DEF (1R) NEXT -4 CAP (1R)") above it, piled
into one unreadable stack. The Awakening objective added two more lines over the board.

A docked roster (full plates in a fixed list at the top-left) was built and tried first. The user reverted
it; a backup is in the session scratchpad. This is the alternative they picked: plates stay above their
Apostles, but show less and keep out of each other's way.

## What it does

1. **Status is icon chips on the plate.**
   - A padlock for Soullocked.
   - A gold star for Awakened.
   - Buff chips in the buff's colour: `DEF n`, `ATK n`, `CAP +n`, `CAP -n`, `COR n`. Each has 1 to 3 dots for
     rounds left, and an upcoming buff is dimmed.
   - At most 6 chips; any that don't fit are dropped.
   - The tag line and the buff line above the plate are gone, along with "TURN", "PRIMARY TARGET" and
     "TAP TO PICK". Those are now shown by a bright gold border, or the pickable fill.
2. **Full vs compact.**
   - **Full** plates go to the Apostle whose turn it is, every pickable Apostle during a combo-target pick, and
     the primary target of your engaged attack. They keep the panel, HP well, Souls and Corruption pips, and the
     chip row.
   - **Everyone else is compact:** a thin 90x10 HP bar with its shield segment, and at most one icon (star or
     padlock). Since 2026-12-01 the gold Souls count sits on its left where the seat diamond was, and full plates
     have no seat diamond either ([playtest-fixes-2026-12-01.md](playtest-fixes-2026-12-01.md)).
   - The switch eases over 0.2 s, and is instant with Reduce motion.
   - Full plates no longer fade with distance, so the turn indicator can't vanish.
3. **Overlaps are pushed apart.**
   - Plates are sorted by screen height. Up to 6 passes push overlapping pairs apart vertically with a 6-unit
     gap, then everything is re-clamped into the safe area.
   - The push eases in; following the piece stays tight, so camera moves don't lag.
   - A plate pushed more than 12 units from its spot gets a thin gold leader line to its Apostle.
4. **The Awakening objective is one line at the top.**
   - Plain gold text: "Apostle 3 is Awakened. Stop their Ascension!" or "You are Awakened. Reach the gold
     tile!".
   - It sits at y 118 to 152, just under the turn-queue buttons. The plates' top lane reserves room for it.
   - In the tutorial it stays below the coach card.

5. **Inspect any Apostle.** Tap or click an Apostle's piece to pin its plate **full**. Tap it again to unpin,
   or tap another Apostle to move the pin. **Press and hold** a piece to show its full plate only while held
   (0.35 s). This is skipped while a card is selected or a combo target is picked, where a tap on a piece
   already means "attack" or "pick". Camera drags and two-finger pinches don't count. The pin clears when
   that Apostle is eliminated or the match ends. Built in `NamePlates.UpdateInspect`, display only. Your own
   Apostle is excluded, since its plate is hidden (you have the bottom-right panel).

Plates still take taps only while a combo target is being picked
([hud-trims.md](hud-trims.md)).

## Files

| File | Change |
|---|---|
| `NamePlates.cs` | Chips, full and compact plates, separation, leader lines, `ObjectiveLane` |
| `BuffText.cs` | `KindColor`, `ChipLabel` |
| `MatchHud.cs` | One-line objective and its lane |

## Known limits and checks

- **Splash targets.** Apostles hit only by splash from your attack stay compact; only the primary target is
  available easily.
- **Banner overlap.** The phase banner and other banners start at y 116, so they can cover the objective line
  for a couple of seconds.
- **Untested on screen.** Check in a crowded melee:
  - the chip sizes and their phone text
  - the compact plate size
  - where leader lines start and end
  - whether plates jitter while the camera moves
  - the full/compact fade
