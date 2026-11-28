# HUD portrait shows the live board avatar

## What it does

Each Apostle's HUD portrait is the head and shoulders of that Apostle's board piece, copied every frame.
It shows the same frame, flip and tint as the piece: idle breathing, walking, attacks, flinches, the
Corrupted (5+) and severe (10+) looks, and the frozen tint in The World's stopped time.

## Files

| File | Role |
|---|---|
| `Assets/Scripts/UI/ApostlePortraitSync.cs` | Copies the avatar's frame into the portrait and places it in the circle |
| `Assets/Scripts/UI/ApostleHudArt.cs` | Builds the portrait circle and adds `ApostlePortraitSync` |
| `Assets/Scripts/Entities/AvatarAnimator.cs` | Read-only state for the HUD: `CurrentSprite`, `FlipX`, `CurrentColor`, `IsCorrupted`, `IsSevere`, `IsFrozen`, hit and attack counters |
| `Assets/Scripts/Entities/ApostleView.cs` | `ApostleView.FindAvatar(id)`: a registry from Apostle id to the board avatar |
| `Assets/Scripts/UI/AvatarSkin.cs` | Holds the baked head anchors (`TryGetHeadAnchor`) |
| `Assets/Scripts/Editor/AvatarHeadAnchorBaker.cs` | Measures where the head is in each clip and stores it in `AvatarSkin` |

## Decisions

- **The HUD only reads the board avatar.** The rules already drive the avatar through `MatchController`
  and `ApostleView`. The portrait copies what the avatar shows, so it can't disagree with the board.
  It never calls into the rules, and the same code works offline and online.
- **The live avatar replaced the painted colour portraits** (`UiSkin.apostlePortraits`). The painted
  portraits are still used if there is no avatar art. A small live inset on the painted portrait was
  tried first and dropped in favour of the live portrait.
- **The portrait is placed by the head, not by a fixed crop.** All frames are 32x64, but the head sits
  in different places per state. Its top is at row 5 to 8 in the normal clips, row 3 for Corrupted and
  rows 0 to 3 for severe, and attacks move it sideways by up to 9 px. A fixed crop cut off the
  Corrupted and severe heads and moved the portrait between states. Now the whole frame is shown and
  positioned so the head's centre is on the circle's centre line and its top sits at the same height
  every time.
- **One anchor per clip, not per frame.** The anchor is the average over a clip's frames. Motion inside
  a clip (breathing, an attack lunge) still shows in the portrait, and switching states doesn't jump.
- **The anchors are baked in the editor.** The avatar textures aren't readable at runtime, and making
  193 textures readable would cost memory on Android. The baker reads the PNG files, stores the
  results in `AvatarSkin`, and runs again whenever avatar art or the skin changes. You can also run it
  from `SoulBind > Avatar > Bake Portrait Head Anchors`. A frame without an anchor uses (16, 6), the
  normal idle head. The baker only saves when the results change, because otherwise saving
  `AvatarSkin.asset` would start another bake in a loop. It doesn't run while Play mode is starting or
  while scripts are compiling. A bake marks `AvatarSkin.asset` as modified, so commit it with the art.
- **Corrupted and severe clips use hand-set anchors** (`AvatarSkin > HUD portrait framing`).
  Their topmost pixels are the purple aura above the hood, so the automatic "top of the head"
  measurement put their faces too low, and some were cut off at the bottom of the circle. Finding the
  eyes automatically was tried and failed: aura sparkles look like eye pixels, and the hit frames have no
  clear eyes. So the eye centre of each of the 17 Corrupted and severe clips was measured by hand on a
  zoomed pixel grid. Right-facing clips store the eye centre minus (3.5, 11). That is the offset from
  the normal idle anchor to its eyes, so the face lands where the normal idle face does, slightly right
  of centre. Left-facing clips mirror it and store the eye centre plus (3.5, -11). The face then sits
  slightly left of centre, with the hood and aura trailing behind it on the right. Before this, left-facing
  faces were pushed toward the back of the hood, leaving empty space in front of them. The Corrupted
  walk-up and walk-down art faces left. The severe walk-up and walk-down art faces right and is mirrored at
  runtime, which mirrors its anchor too. The normal clips keep
  the automatic anchors, which already line up. If you redraw a Corrupted or severe clip, measure its
  eyes again and update its entry.
- **Spacing above the head:** the circle's height covers 40 source rows, and the head's top sits
  5 rows below the circle's top. The hood has room to breathe and still clears the curved top of the
  circle. The head and shoulders fill the circle.
- **Flips mirror around the image's centre** (pivot 0.5, 0.5), and the head anchor is mirrored with them.
  An earlier version flipped around the top-left corner and threw the head out of the circle.
- **The circle has a dark backing** (`UiKit.Inset`), so the stone frame doesn't show through the
  pixel art's transparent edges.

## Tuning

- `ApostlePortraitSync.VisibleRows` (40): lower zooms in, higher zooms out.
- `ApostlePortraitSync.HeadroomRows` (5): the space above the head.
- If you add or replace avatar art, the baker runs on import. If a state looks off, run the menu item.
- A clip whose face sits wrong: add or edit its entry in `AvatarSkin > HUD portrait framing`. Use the
  clip's field name (for example `corruptedIdleLeft`), and set the anchor to its eye centre minus
  (3.5, 11) in source pixels from the frame's top-left. Then run the menu item.

## Not changed

The turn queue icons (`TurnTimerView`) still use their own fixed head crop of the first idle frame.
