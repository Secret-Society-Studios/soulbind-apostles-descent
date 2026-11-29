# End Turn timer: ink dissolve edge

## What it does

The End Turn button shows the turn timer: the elapsed part of the button is covered from the right as time
runs out. That part is now near-black ink with a ragged, organic edge, with blobs breaking off ahead of it
and holes behind it, instead of a dark see-through rectangle with a straight edge. The edge slowly churns.
In the last warning seconds (`EndTurnWarningSeconds`, when the button also turns to the warning colour), it
churns three times faster. The look is based on a reference image the user supplied: black ink with a
torn, hard edge.

## Files

- `Assets/Resources/Shaders/InkDissolveUI.shader` (new, `SoulBind/InkDissolveUI`): a UI shader based on
  UI-Default (stencil, clip rect and alpha clip kept).
- `Assets/Scripts/UI/ActionBar.cs`: the "ElapsedTime" overlay on the End Turn button. It now covers the
  whole button, and the shader draws the edge from `_Progress`.

## How the shader works

- Procedural value-noise fbm (3 octaves, a sine-free hash so it behaves the same on mobile GPUs, no texture)
  is sampled at `(u * _Aspect, v) * _NoiseScale`, drifting with time × `_Speed`. `_Aspect` is the button's
  width / height, so blobs aren't stretched on the wide button.
- Ink shows where `u + (noise - 0.5) * _EdgeWidth` passes the edge. The edge position is
  `lerp(-_EdgeWidth/2, 1 + _EdgeWidth/2, _Progress)`, so there's no ink at all at full time and full ink at
  zero.
- `_Softness` (0.015) keeps the edge crisp, like the reference.

| Property | Default | Effect |
|---|---|---|
| `_EdgeWidth` | 0.22 | How far the ragged edge and loose blobs spread around the front |
| `_NoiseScale` | 6 | Blob size: higher gives smaller, busier blobs |
| `_Speed` | 0.08 (0.24 in warning, 0 with UI animation off) | How fast the edge churns |
| `_Softness` | 0.015 | Edge blur: keep it small for hard ink |

## Decisions

- **Ink colour:** near-black (0.02, 0.01, 0.02) at 80% alpha, darker than the old 65% overlay, so it reads
  as ink.
- **RawImage for the overlay, not Image.** An Image with no sprite gives the shader all-zero texture
  coordinates, so the edge couldn't be placed. A RawImage always gives 0 to 1 across the button.
- **Fallback:** if the shader is missing or unsupported, the old dark rectangle with a straight edge is used,
  moved by its anchor as before.
- **No per-frame cost** beyond setting `_Progress`. The aspect and speed are only set when they change, and
  the property ids are cached.

## Known limits

- The ink is one front with a ragged edge, not separately moving fragments. Loose blobs and holes come
  from the noise near the edge. For bigger chunks, lower `_NoiseScale` or raise `_EdgeWidth`.

## 2026-11-29: easier to read at a glance

The user liked the ink look but found the time left hard to see. Changes:

| What | Old | New | Why |
|---|---|---|---|
| Ember rim | none | A glowing band along the torn edge: long falloff on the clear side, a short hot line on the ink side (`_RimColor`, `_RimWidth` 0.04, `_RimStrength` 0.9) | The edge is the thing the eye tracks, so it is the thing that should glow |
| Rim colour | n/a | `UiKit.Gold`; in the warning seconds a 2.5 Hz pulse between `UiKit.GoldBright` and white | The button turns red in warning, so a red rim would vanish; gold-white keeps contrast. Steady when UI animation is off |
| Ink alpha | 0.80 | 0.92 | The inked part must clearly differ from the clear part |
| Clear-part sheen (`_Lift`) | none | 6% white over the part not yet inked | Lifts the clear part against the near-black ink |
| Countdown number | none | Label reads "End Turn (7)" (or "Opponent's turn (7)") for the last `EndTurnWarningSeconds` | The label's autosize range is 16 to 24 px on PC and 16 to 30 px or more on phones, normally at the top of it. Check it fits |

- Rim and sheen fade out above 97% progress (`gate`), because at full time the ragged edge sits just off the
  right side and would show a stray glow.
- The shader is still texture-free with the same stencil and clip-rect support. The rim adds one `pow`, a
  few `saturate`s and two "over" blends per pixel.
- The label is rebuilt only when the whole second changes, so it makes no garbage per frame.
- Code: `InkDissolveUI.shader`, `ActionBar.cs`.
