# Tutorial hints and coach card on top (2026-11-30)

## What it does

- **The coach card is always on top.** The tutorial's step card (top centre) used to sit under
  MatchOverlay's banners ("Your turn" etc.) and the Phase banner, which share the same spot. Now the card
  sorts above them, and in the tutorial those banners appear just below the card instead.
- **Hints point at what to touch.** Each step shows a bobbing gold pixel arrow, a pulsing gold ring around
  the target and a short callout:

| Step | Points at | Callout |
|---|---|---|
| 1 Move | The purple Soul tile | Tap the Soul tile |
| 2, 4 End your turn | End Turn button | Press End Turn |
| 3 Combo | The Magician, then (once queued) The Lovers | Drag to the queue |
| 3 Use the cards | ATK / DEF button | Press ATK / DEF |
| 5 Attack | The enemy until you are next to it, then The Chariot | Walk next to the enemy / Drag onto the enemy |
| 5 Strike | The Magician, then (once queued) the Strike button | Drag onto the enemy / Press Strike |
| 6 Ascend | The gold Ascension tile | Walk onto the gold tile |

- **An action line on the card.** Under each step's explanation, a bold gold line says just the thing to do
  ("Tap the purple Soul tile twice."). The explanations were shortened to fit.
- **Stuck nudge.** After 8 s on your turn with no progress, the card's border breathes gold and the arrow
  and ring grow and brighten. Progress means any change in step, queued cards, round, your position or the
  attack state.
- The welcome text now mentions the Match Setup timer choices (see [match-setup.md](match-setup.md)).

## Files

| File | Change |
|---|---|
| `Assets/Scripts/UI/TutorialHints.cs` | New: the arrow, ring and callout, plus the `TutorialHint` enum |
| `Assets/Scripts/UI/TutorialGuide.cs` | Action line, hint per step, idle nudge, sort order, `BannerTop` / `ObjectiveTop` |
| `Assets/Scripts/UI/MatchOverlay.cs` | Common banner and spawn guide start at `TutorialGuide.BannerTop` in the tutorial |
| `Assets/Scripts/UI/PhaseBanner.cs` | Same; in the tutorial the medallion sits beside the ribbon |
| `Assets/Scripts/UI/MatchHud.cs` | Ascension objective label at `TutorialGuide.ObjectiveTop` in the tutorial |
| `Assets/Scripts/UI/ActionBar.cs` | `EndTurnRect` accessor for the hints |
| `Assets/Scripts/UI/TableHandsView.cs` | `IsDraggingCard`, `TryGetYourCard(ArcanaId, out RectTransform)` for the hints |

## Decisions and why

- **Sorting: coach card 200, hints 190.** The HUD pieces run from 100 to 160, and MatchOverlay with its
  banners is 110. Pause, settings, quit-confirm and the discard viewer are 500 and up. So a banner never
  covers the card, but a menu still does. The card uses `Kit.OnTop`, which also adds the raycaster that its
  Next and Leave buttons need. The hint layer has no raycaster, and every graphic in it has `raycastTarget`
  off, so it can never eat a tap.
- **Move the banners in the tutorial, not hide them.** The phase and turn banners still teach something.
  The offset is `BannerTop = 20 + 150 x scale + 10`: 180 on desktop and 195 on phones (scale 1.1). Outside
  the tutorial the layout is unchanged (116).
- **Medallion beside the ribbon in the tutorial.** Above the ribbon it would climb back under the card.
- **The hint hides rather than guesses.** It hides when it isn't your turn, while walking, during a Strike,
  while dragging a card and after the match ends. A wrong arrow confuses more than no arrow.
- **Card steps point at the card, not the queue.** The callout says where to drag. A second arrow to the
  play queue was skipped to keep it simple. Add it if playtests show people don't find the queue.
- **The card grew from 138 to 150 px** to fit the action line.

## How to tune

- In `TutorialHints.cs`:
  - `BobDistance`, `BobSpeed` and `NudgeScale` set the arrow's motion and its nudge size.
  - `Unit` and `ArrowRows` set the arrow's pixel size and shape.
  - The two side thresholds in `Place` (430 from the top, 420 from the right) decide when the arrow comes
    from below or from the left instead of from above.
- `TutorialGuide.IdleSeconds` (8) sets when the nudge starts.

## Status and limits

- All game scripts compile outside Unity against the 6000.6.0f1 DLLs with no errors. The Editor hadn't
  recompiled yet when this was written.
- Not yet seen in Play mode or on a phone. Things to check:
  - arrow and callout placement and side choice
  - the ring size on hex tiles
  - the action line fits on one line (longest: "Drag The Magician, then The Lovers, onto the play queue.")
  - Next and Leave still take taps
  - the banners and medallion sit below the card
