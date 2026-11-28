# Severe idle-right art workaround

## Problem

The severe Corruption (10+) idle-right frames (`Assets/Art/Avatar/SevereCorrupted/idle_right_no color`)
still have the grey hood of the normal form on the back of the head. Every other severe clip, including
idle-left, is fully recoloured purple. Whenever a severe Apostle stood still facing right, the board
piece and the HUD portrait both showed the grey hood.

## Fix (code workaround until the art is redrawn)

`AvatarSkin > Mirror Severe Idle Left` (on by default). While it's on, a severe Apostle at rest facing
right plays the idle-left frames mirrored. The severe damaged-right clip already works this way (it is
empty and mirrors damaged-left).

- `Assets/Scripts/UI/AvatarSkin.cs`: the `mirrorSevereIdleLeft` toggle.
- `Assets/Scripts/Entities/AvatarAnimator.cs`: `PlayIdle` picks idle-left with a flip, and `ShowFrame` sets
  `flipX`. The HUD portrait copies the flip and mirrors the head anchor, so it frames correctly too.

## When the art is fixed

Recolour the grey hood pixels in `idle_right_no color` to the severe purples. Overwrite the files in
place to keep their GUIDs. Then turn off **Mirror Severe Idle Left**, and check the
`severeIdleRight` entry under **HUD portrait framing**: measure its eye centre and store the eye centre
minus (3.5, 11).
