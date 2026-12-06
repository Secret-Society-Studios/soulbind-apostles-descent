# Card handling sounds (2026-12-01)

Real deal, draw and play sounds replace the `placeholder_card_draw` and `placeholder_card_play` stand-ins.

## What plays where

| Moment | Slot on `SoundLibrary.asset` | File (`Assets/Audio/SFX/Game`) |
|---|---|---|
| Each card in the opening deal, and each draw during the match | **Card Draw Variants** (picked at random) | `oxidvideos-taking-playing-card-522520.mp3` (short snap), `oxidvideos-taking-playing-card-2-522516.mp3` (a slide) |
| Same, when the variant list is empty | **Card Draw** | `oxidvideos-taking-playing-card-522520.mp3` |
| The pointer lifts a card in your hand (a finger landing on it, on a phone) | **Card Hover** | `freesound_community-card-sounds-35956.mp3` |
| A card is played and has no sound of its own | **Card Play** | `freesound_community-flipcard-91468.mp3` |

The placeholders are still on disk but no longer used.

## Decisions

- **Random variants for draws.** The opening deal plays one draw sound per card, about 0.1 s apart
  (5 cards × up to 6 Apostles). One clip played that many times sounds like a machine gun. `SoundLibrary.CardDraw`
  now picks a random clip from Card Draw Variants and never the same clip twice in a row. With two clips
  that means they simply alternate. Callers didn't change (`TableHandsView` still reads `CardDraw`).
- **No shuffle sound yet.** The user asked for a shuffle sound, but none of the four new files is a shuffle.
  All four are single hits under 1 s, checked by measuring their loudness over time. A riffle sounds like many
  ticks over 1–2 s. A Shuffle slot (played before the opening deal and when the discard pile is reshuffled)
  can be added once there is a real riffle sound.

- **Hover sound gap.** Sweeping the pointer across the hand lifts a new card every few frames. The hover
  sound waits at least 0.06 s between plays (`TableHandsView.HoverSoundGap`), so a fast sweep doesn't buzz.

## Tuning

- Each file starts with a short silence: about 0.2 s for both draw sounds and about 0.37 s for flipcard.
  So the sound comes in slightly after the card starts moving. If that feels late, trim the start of the file
  in an audio editor and overwrite it in place so the slot doesn't break.
- Add more clips to Card Draw Variants for more variety. Empty entries are skipped.

## Files

- `Assets/Scripts/Managers/SoundLibrary.cs`: `cardDrawVariants`, `PickCardDraw`, `cardHover`
- `Assets/Scripts/UI/TableHandsView.cs`: `PlayHoverSound` (called from `OnHoverStarted`)
- `Assets/Resources/SoundLibrary.asset`: the slot assignments above
- `Docs/AssetSlots.md`: the Sound table lists Card Draw Variants
