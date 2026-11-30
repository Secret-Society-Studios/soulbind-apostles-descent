# Phase start banner

## What it does

At the start of every Phase, a banner appears in the common banner's spot (top-centre): a round medallion
with the Phase number in Roman numerals, above a ribbon that reads "Capacity N" (that Phase's base
Capacity: 8, 12, 12, then 15). Based on the user's sketch (2026-11-29): medallion "XIII" over a ribbon
"Capacity 15" with folded tails.

## Files

- `Assets/Scripts/UI/PhaseBanner.cs`: the `PhaseBanner` component, `ToRoman` (1 to 3999, digits above),
  and two drawn graphics, `PhaseDiscGraphic` (medallion) and `PhaseTailGraphic` (ribbon tail with a V notch).
- `Assets/Scripts/UI/MatchOverlay.cs`: creates it after its own UI, and holds the turn banner while it shows.
- `Assets/Scripts/UI/UiSkin.cs`: slots `phaseMedallion`, `phaseRibbon` (whole ribbon with tails), and
  `phaseRibbonTail` (right tail; the left is mirrored).
- `Assets/Scripts/Managers/SoundLibrary.cs`: slot `phaseStart`, played when the banner appears.

## When it shows

It listens to `MatchController.StateChanged`. It shows when `match.Turns.Phase` differs from the last
announced Phase, and the match is in normal play: not over, not between Phases (`IsAwaitingPhaseStart`),
with a current Apostle and turn. So Phase I appears when the first turn starts after spawn picking, and
later Phases after the chooser picks the direction. A new `Match` resets it; a client joining mid-match
sees the current Phase once.

## Decisions

- **Numeral = Phase number.** Phases keep counting past 3 (Capacity stays 15 from Phase 4), so the
  sketch's "XIII / Capacity 15" is a real Phase 13.
- **"Your turn" waits.** While `PhaseBanner.IsBusy`, MatchOverlay keeps its banner hidden and its queue
  intact, so the two never stack. A banner already on screen is not cut.
- **Fallback art in the art bible style.** Medallion: near-black disc, antique-gold ring, dark outline.
  Ribbon: the existing announcement banner art (`UiSkin.GameBanner`) as the centre band, darker tails behind
  its ends, 10 px lower. Text in gold.
- **Placed where the common banner is (user request, 2026-11-29).** The band is MatchOverlay's banner size
  and place: 531.25 x 106.25, top edge 116 px below the screen top (`CommonBannerTop`). That is also the
  announcement art's 5:1 shape. The 84 px medallion sits 4 px above the band, in the strip above the banner,
  so it briefly covers the top-centre of that strip. It was first centred mid-screen with a 420 x 84 band.
  Text is 27.5 px like the common banner; the numeral is 38 px; the drop-in is 24 px.

## Motion

Scaled by the animation-speed setting (`MotionStyle`), unscaled time. The medallion drops 24 px with scale
0.6 to 1.1 to 1 and fades in (0.35 s). The ribbon unfurls from the centre (0.3 s, from 0.15 s). The text
fades in (from 0.4 s), holds 1.8 s, then everything fades out over 0.4 s.

## Tune

Constants at the top of `PhaseBanner`: sizes, `MedallionY`, `RibbonY`, `DropDistance`, timings.

## Limits

- Silent and drawn from fallbacks until `phaseStart` and the three art slots are assigned.
- Not timed to the match camera intro: Phase I appears as soon as the first turn starts.
