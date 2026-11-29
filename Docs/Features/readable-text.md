# Readable HUD text on phones

## Rule

Gameplay-critical text renders at an effective height of at least **26 canvas px on phones**
(`Application.isMobilePlatform`) and **20 on desktop**. The canvas is 1920x1080 (scaled to match height).
On a 6.5" phone, 26 px is about 1.6 mm. Effective height = `fontSize` × every localScale from the text up
to the canvas.

This came from the UI audit (2026-11-28): HUD labels at 9-10 pt worked out to about 1.5 mm on a phone.

## What changed

| Text | Before (desktop / phone, px) | After (desktop / phone, px) |
|---|---|---|
| Your HUD art: name, Souls, Corruption | 18.4 / 22.1 | 20.2 / 26.5 |
| Your HUD art: HP | 16.6-25.8 / 19.9-30.9 | at least 20.2 / at least 26.5 (up to 14 pt) |
| Name plates: HP, Souls, Corruption, status tip | 13.2-15.8 / 15.8-19.0 | 20.4 / 26.1 |
| Name plates: tag and buffs | 12-16 / 14.4-19.2 | 20 / 26.4 |
| Capacity label | 20 / 20 | 20-24 / 26-30 (autosize) |

- `ApostleHudArt.ReadableFont(width)` works out the size from the art's scale (`width / 228`) and the 1.2
  phone scale that both your panel (`MatchHud`) and the plates (`NamePlates.PhoneScale`) use.
- Layout tweaks to fit the larger text:
  - Souls and Corruption labels are 16 tall (were 14).
  - The status tip wraps to two lines.
  - The plate tag is 30 tall.
  - The buff line is 32 tall.
- The capacity label is NoWrap at 500x34, so "CAPACITY 15/15" can't break across lines (it was seen as
  "CAPAC / ITY / 12/15").
- The capacity label no longer adds "· COST n" while a card is dragged (the user asked to remove it). The
  pips the card would use still pulse orange, which shows the cost without the extra text.

## Files

- `Assets/Scripts/UI/ApostleHudArt.cs`
- `Assets/Scripts/UI/NamePlates.cs`
- `Assets/Scripts/UI/TableHandsView.cs` (capacity label only)

## Status badges (made readable after the first pass)

The badges were about 16-20 px, and "CORRUPTED" at 26 px would have needed a badge about 95 wide covering
the HP number. Now:

| Badge | Before | Now |
|---|---|---|
| CORRUPTED on the plates' compact HP bar | Word in a 66x16 badge, about 14.5-17 px | **Purple flame icon** (`UiSkin.ApostleHudCorruptionIcon`) in a square badge at the bar's right end. The icon is 20 px on desktop and 26 px on phone, clear of the centred HP number. A bold "!" shows if the sprite is missing |
| "!" on your HUD ring | 16x16, about 20-24 px | The same flame icon badge, 20 px desktop / 26 px phone, at the ring's top-left |
| LOCK on the Souls bars | Word in a 27-29 x 13 badge, about 12-16 px | **Padlock** (drawn from two boxes) in a gold-bordered square badge, at least 20 px desktop / 26 px phone. The word "LOCK" is used only where it fits beside "20/20" at a readable size |

- `ApostleBarStatus.CreateIcon` and `CreateSoulLock` are in `ApostleHudArt.cs`. While Souls are locked, the Souls
  number is left-aligned so the badge has the right side of the bar.
- **Text width estimate:** the fit check for LOCK uses the pixel font's real width. Silkscreen capitals and
  digits are about 0.75-0.8 em, so "20/20" and "LOCK" are about 3.8 em each. A first estimate assumed Inter
  widths (2.9 em). That would have put the word LOCK on the full Souls bar, where it would overlap the number;
  an older screenshot already showed "13/20LOCK" touching. With the real width, both Souls bars use the padlock.
- **The old word badges** in `ApostlePanelView` and the plates' own layout only show in the fallback without the
  HUD frame art, so they weren't changed.

## Known limits
- **Long names** ellipsize in the fixed 100 px name slot rather than shrink below the rule.
- **The non-art plate fallback** (only shown without the HUD frame art) wasn't changed.
