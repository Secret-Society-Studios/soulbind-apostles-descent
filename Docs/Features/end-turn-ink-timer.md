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
