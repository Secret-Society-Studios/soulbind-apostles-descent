# Awakened avatar form

## What it does
While an Apostle is Awakened (20 Souls), its board avatar switches to a whole separate set of frames, the
Awakened form. Every clip (idle, four walks, attack, damaged, left and right) has its own list on the
avatar skin. A clip with no Awakened frames keeps showing whatever the Apostle would show otherwise
(Normal, Corrupted or Severe), so art can arrive one clip at a time. With no art at all, nothing changes.

## Files
- `Assets/Scripts/UI/AvatarSkin.cs`: ten new `awakened...` frame lists, getters, and entries in `AllClips()`.
- `Assets/Scripts/Entities/AvatarAnimator.cs`: `SetAwakened`, `IsAwakened`, and the `Form(...)` helper that
  puts Awakened art in front of the existing Corruption choice.
- `Assets/Scripts/Entities/ApostleView.cs`: `SetAwakened` also calls `SetAwakened` (the halo stays).
- `Assets/Art/Avatar/Awakened/_README.txt`: where the frames go and how to import them.
- `Docs/AssetSlots.md`: slot list.

## Decisions and why
- **Awakened wins over Corruption.** Awakening is the bigger game state, and players must be able to spot
  the Awakened Apostle at a glance, even a Corrupted one.
- **Per-clip fallback.** Awakened art is chosen clip by clip, so a half-finished set still works.
- **Mirroring.** If Awakened Idle Right or Damaged Right is empty but the Left one has frames, the left
  frames are shown mirrored. The severe form's mirror flags are switched off whenever Awakened frames are
  shown, otherwise those frames would be flipped by mistake.
- **Walk up and down** are shown as drawn (no flip), so the artist decides which way they face.
- **Facing at rest.** An Awakened idle follows the last walk or attack direction like the Corrupted idle.
- **Seat tint** applied like the other forms, through the shader's painted tint, until 2026-12-01 (see below).
- **HUD portrait** follows automatically because it shows the live avatar.

## Still to do
- Draw the frames and assign them in order on `AvatarSkin` > Awakened frames.
- Re-bake head anchors with `AvatarHeadAnchorBaker` once frames are in (it reads `AllClips()`).
- Check the picture in game: Awakening mid-attack finishes the attack first, then idle switches.

## Art assigned (2026-12-01)

- **Renamed from Ascended to Awakened.** The user had the name wrong at first. The folder is now
  `Assets/Art/Avatar/Awakened/` and the fields are `awakened*`. It was moved together with its `.meta`
  files, so the GUIDs stay the same.
- **All 10 clips are in:** idle 18 + 18, walk 6 per direction, attack 6 + 6, damaged 5 + 5.
- **Import settings were fixed.** The frames had come in as Sprite Mode Multiple, Bilinear and compressed.
  Each `.meta` was rewritten from the matching Severe frame's settings: Single, Point, no compression,
  32 px per unit, and the same custom pivot (`(0.5, -0.0625)`, or `(0.5, 0)` for walk up and walk down).
  Damaged Right used Damaged Left's settings, because the Severe set has no Damaged Right.
- **Frame order follows the number in the file name.** File names differ between folders (`pixil-frame-N`,
  `idleN`, `leftN`, `walk upN`, `damagedN`), and each folder is sorted by its number.
  `damaged_right` has both `damaged4.png` and `damaged_04.png`. They are assigned in that order, as frames 4 and 5.

## Glow drawn in code, not in the frames (2026-12-01)

The user asked for the Awakened glow to be separated from the art or done in code. Both were done.
- **Art:** every Awakened frame had a soft yellow-green ring painted around the body (see-through pixels, alpha 62
  to 201, while the body is fully solid). Those pixels were removed: 22,605 pixels across 76 frames. Only
  see-through pixels that were green-yellow (g > r + 8 and g > b + 30) went. The attack trails and hit flashes in
  the attack and damaged clips are also see-through, but they are purple or skin-coloured, so they stayed.
  The files were overwritten in place (GUIDs kept). The originals are backed up in the session scratchpad only.
- **Code:** `AvatarAnimator.UpdateGlow` draws a copy of the current frame's shape behind the avatar (sorting order
  minus 1), scaled from the frame's middle so the ring is even, filled with one colour by
  `Resources/Shaders/SpriteGlowSilhouette.shader` (alpha averaged over 9 taps, so the edge fades). It breathes on real
  time, holds still when UI animation is off, and greys out in The World's stopped time. It follows every frame,
  flip and squash, because it is a child of the avatar.
- **Tuning on AvatarSkin (Awakened glow):** Colour (default 0.84, 0.92, 0.54 at alpha 0.75, the old ring's colour),
  Size (1.12), Pulse (0.35), Speed (0.6 per second).
- The HUD portrait copies only the avatar's sprite, so it shows no glow.

## A light, not an outline (2026-12-01)

The user asked for the glow to look like light.
- `SpriteGlowSilhouette.shader` now **adds** its colour (`Blend SrcAlpha One`), so it brightens what's behind it like
  light instead of painting a flat ring. It also blurs wider: two rings of samples at 1.5 and 3.75 texels, so it
  fades out softly.
- New soft round **pool of light** behind the Apostle: the `MotionStyle.Glow` sprite with the additive
  `SpriteAdditive` shader, centred on the frame's middle, sorting order avatar minus 2, pulsing with the glow.
  New AvatarSkin settings: **Awakened Glow Pool** (0.45, its strength as a share of the glow) and
  **Awakened Glow Pool Size** (1.7 avatar heights).
- New defaults: colour (0.95, 1, 0.72) at alpha 0.85, a paler, lighter yellow, and size 1.18. The asset never saved
  the old values, so it uses these.
- Same day: the user saw a rectangular outline around the Apostle. The glow is drawn on each frame's rectangle and the body reaches its edges, so the blur stopped dead on the border. The shader now fades the light out over the outer 14% (sides) and 7% (top and bottom) of the rectangle.
- Same day: the bright Awakened halo on the tile under the Apostle no longer shows when there is Awakened art. The disc behaves as it does for any other Apostle, at the user's request. The halo is only the fallback without Awakened frames (`ApostleView.SetAwakened`).

## Awakened colour: white (2026-12-01)

The user asked for the Awakened Apostle to be white, its original colour. `AvatarAnimator.ShownColor` is now plain
white while Awakened and the skin has Awakened frames, so the art shows as drawn with no seat tint. The hit
flash and The World's frozen tint start from that white. Without Awakened art, the normal look keeps the seat tint.
The seat is still shown by the disc and the name plate.
