# Drag preview aura on your Apostle

## What it does

While you drag a card you can play over the play queue (and not over the discard pile), your Apostle on the
board shows three things, all coloured by what the card does:

1. **Ripple rings** on the tile: three rings lie flat on the board and ripple out from 0.7x to 2.0x the disc
   over 1.2 s each, fading as they grow and staggered 0.4 s apart.
2. **An effect icon** bobbing just above the head: 16x16 pixel art drawn in code, 32 px tall on a 1080p
   screen (2 screen pixels per art pixel), tinted with the colour lightened 35% toward white.
3. **A soft glow** behind the piece, pulsing gently.

| Card effect | Cards | Colour | Icon |
|---|---|---|---|
| Attack (Slash) | Magician, Chariot, Emperor, Lovers, Death, World | Red | Sword |
| Heal | Empress, Star, Sun, Judgement | Green | Heart |
| Purify | Fool, Strength | Pale blue-white | Cross |
| Debuff | Justice, Devil, Tower, Moon | Purple | Down arrow |
| Buff | All others | Gold | Up arrow |

Everything fades in over 0.15 s and fades out when the card leaves the queue or the drag ends. If UI
animation is off (`GraphicsQuality.AnimateUi`), there is one still ring at 1.4x, no bob, no pulse, and
the fades snap.

## Files

- `Assets/Scripts/Entities/ApostleView.cs`: `SetPreviewAura(Color?, ArcanaEffect)`, which builds the glow,
  the rings and the icon.
- `Assets/Scripts/UI/EffectIcons.cs` (new): the pixel-art icons, generated once and cached.
- `Assets/Scripts/Managers/MatchController.cs`: `ShowCardAuraOnAvatar(ArcanaId?)`, `EffectOf(ArcanaId)`
  and the five aura colours.
- `Assets/Scripts/UI/TableHandsView.cs`: `FollowPointer` turns the aura on and off, and `EndDrag` clears it.
- `Assets/Scripts/Entities/AvatarAnimator.cs`: the gesture code was removed (see below).

## Decisions

- **The aura replaced an animation.** Dragging a card over the queue used to make your Apostle act it out,
  once per drag (`PreviewCardOnAvatar`): a lean-and-stretch gesture, the full attack swing for attack
  cards, and the card's Arcana effect animation from FrameFx. That's a lot of motion for a drag you might
  cancel. The aura shows the same information (what the card will do) without moving the piece.
- **The glow alone was too subtle**, so ripple rings and an icon were added. Four options were offered:
  ripple rings plus an icon, a silhouette outline, rising motes, and a stronger glow. Rings plus an icon was
  chosen: the rings show where (your piece) and the icon shows what (the effect), without a shader change.
- **The World counts as an attack card**, so it gets the red colour and the sword. It first had its own
  violet "clock" look. Nothing else used that, so the clock colour and icon were dropped. `ArcanaEffect.Clock`
  is still used by FrameFx for The World's real effect animation when the card resolves.
- **Icon size: 32 px** (was 22 px, which was too small). 22 px was chosen to fit under a name plate,
  which floats 28 px above the head. But the icon only shows on your own piece, and your own name plate is
  hidden, so nothing limits its size. 32 px is a clean 2x of the 16x16 art. Its world size is worked out
  from the camera every frame, so it stays 32 px at any zoom. It stays the same size when the piece grows on
  its turn.
- **The rings lie flat on the board** like the coloured disc and don't face the camera. They draw over the
  tiles and under the avatar. The icon draws above the avatar.
- **The aura is steady while you hover**, not a one-shot. It stays on while the card is over the queue and
  goes away when it leaves, so it tracks what you're doing.
- **The real effects are unchanged.** Attack swings and Arcana effect animations still play when cards
  resolve. Only the drag preview changed.
- **The preview gesture was removed**: `ApostleView.PreviewGesture` and `AvatarAnimator.PreviewGesture`,
  with its squash-and-lean code. Nothing else used them.
- **The aura sits behind** the turn-queue glow and the awakened halo (sorting order `HaloSortingOrder - 2`),
  and is a bit larger (about 1.9x the avatar's height wide), so all three can show together.
- **The aura only changes when its state changes** (card or none), not on every pointer move.

## Known limits

- The aura is cleared when a drag ends, which covers every normal case. Nothing clears it separately on a
  turn change or match end, but a drag can't outlive those.
