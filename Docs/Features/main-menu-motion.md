# Main menu motion (lava shimmer, embers, moon glow)

## What it does

The main menu's background art (`menu_background.png`) gets three gentle effects, so the menu catches the eye
at the convention. The art itself is unchanged, and nothing is drawn over it.

| Effect | How |
|---|---|
| **Lava shimmer** | A shader on the backdrop brightens and dims only the lava pixels with flowing noise, so the river seems to flow. |
| **Embers** | 24 tiny orange squares rise from random points along the lava river, wobbling and flickering, and fade over 2.5-5 s before respawning. |
| **Moon glow** | A soft pale-blue glow around the moon, pulsing between 15% and 30% on a 6 s cycle. |

With UI animation off (`GraphicsQuality.AnimateUi`) there are no embers, the moon glow holds at 20%, and the lava
doesn't move.

## Files

- `Assets/Resources/Shaders/MenuLavaShimmerUI.shader` (new, `SoulBind/MenuLavaShimmerUI`): based on UI-Default.
  Lava mask: `smoothstep(0.5,0.6,r) * smoothstep(1.2,1.5,r/g) * (1 - smoothstep(0.25,0.35,b))`. Brightness
  × `1 + mask * _Strength * (noise - 0.5)`. Properties: `_Strength` 0.35, `_Scale` 40, `_Speed` 0.15.
- `Assets/Scripts/UI/MenuAmbience.cs` (new): the ember pool and the moon glow.
- `Assets/Scripts/UI/MenuBackdrop.cs`: puts the shader on the backdrop, falling back to the plain picture if the
  shader is missing, and creates and ticks the ambience.

## Decisions

- **No characters or cards over the art.** The user turned down an Apostle and a card fan on the menu, because
  they would waste the artwork. The motion only brings out what's already painted.
- **The effects are placed in the picture's own coordinates** (moon at UV 0.505, 0.219; the lava path is a
  7-point line from top right to the pool bottom left). Their layer copies the picture's crop, its 1.08 overscan
  and its slow drift every frame, so they stay on the art at any screen shape.
- **The lava mask was checked against the real image:** it catches all 742 clearly orange lava pixels sampled,
  plus 335 darker-orange lava-edge pixels out of about 97,000 others, which is fine. The backdrop's slight blur
  softens the mask by 1-2 pixels at the edges.
- **The embers and moon glow sit above the dim layer**, so they stay bright against the darkened picture.

## Tuning

- **Shimmer:** `_Strength` (how strong), `_Scale` (blob size), `_Speed` (flow speed) on the shader.
- **Embers, moon size and positions:** constants in `MenuAmbience.cs`.
