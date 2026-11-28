# HUD portrait status effects

## What it does

Effects on the HUD portrait, timed with the board piece:

| Board event | Portrait |
|---|---|
| The piece is hit (each card of a Strike) | A red flash that fades over 0.35 s, and a 3 px push away from the attacker |
| The piece attacks | A 4 px push towards the target and a 6% grow, out and back over 0.25 s |
| Severe Corruption (10+) | A soft purple glow behind the portrait, pulsing on a 0.9 s cycle |
| The World's stopped time | The frozen blue-violet tint (copied from the avatar), and the glow pulse holds still |
| Corrupted and severe looks | Shown by the live avatar art itself |

## Files

- `Assets/Scripts/UI/ApostlePortraitSync.cs`: all of the effects.
- `Assets/Scripts/Entities/AvatarAnimator.cs`: `HitCount`, `AttackCount`, `LastHitFromRight`,
  `LastAttackRight`. `FrozenTint` is now `internal`.
- `Assets/Scripts/UI/ApostleHudArt.cs`: builds the `SevereGlow` image behind the portrait.

## Decisions

- **The HUD spots hits and attacks by watching counters.** It doesn't subscribe to events, so there is
  nothing to unsubscribe when the board or the HUD is rebuilt. When the HUD first finds a board avatar,
  it starts from that avatar's current counts, so old hits don't replay.
- **The shake respects the Screen shake setting** (`MotionStyle.ScreenShake`). The flash always plays.
  All timings follow `MotionStyle.Seconds`, so the animation speed setting applies.
- **The position is always worked out from home.** Each frame, the portrait's position is its home
  position plus the current shake and push offsets, so overlapping effects never drift.
- **The portrait scales from its centre** (pivot 0.5, 0.5). Before, the attack grow scaled from the
  top-left corner.
- **The purple pulse on the face was removed.** It was there while the portrait was a painted picture.
  Now that the portrait is the live avatar, its Corrupted and severe art already shows the state, and the
  pulse washed out the severe frames, which are painted purple already.
- **Unscaled time,** so the effects don't depend on `Time.timeScale`.

## Known limits

- The effects follow the board avatar, not the match state. If a knocked-out Apostle's piece stays on
  the board, its portrait keeps copying it.
