# Avatar seat colour tint

## What it does

Each Apostle's board avatar, and the HUD portrait that copies it, is tinted with the Apostle's seat
colour, so players can tell the pieces apart. The tint is **selective**:

| Pixel | Seat tint | Example |
|---|---|---|
| Grey (low saturation) | Full, `AvatarSkin > Tint` (0.7) | The normal grey art, the eye highlights, the grey hood rim and collar left in the severe art |
| Painted (saturated) | Light, `AvatarSkin > Painted Tint` (0.25) | The purple Corruption art and aura |

## Files

- `Assets/Resources/Shaders/AvatarSeatTint.shader` (`SoulBind/AvatarSeatTint`): the board sprite shader,
  based on Sprites-Default.
- `Assets/Resources/Shaders/AvatarSeatTintUI.shader` (`SoulBind/AvatarSeatTintUI`): the HUD portrait shader,
  based on UI-Default, with stencil support so it works inside the portrait's circular `Mask`.
- `Assets/Scripts/UI/AvatarSkin.cs`: `tint`, `paintedTint` (was `severeTint`), and `PaintedTintFraction`.
- `Assets/Scripts/Entities/AvatarAnimator.cs`: puts the material on the board sprite, and uses the full tint
  as the vertex colour for every form.
- `ApostleHudArt.cs` / `ApostlePortraitSync.cs`: put the UI material on the live portrait.

## How the shader works

Per pixel: saturation = (max - min) / max of the texture colour. A smoothstep from 0.25 to 0.45 blends
between the full tint (the vertex colour) and the light one (`lerp(1, vertex colour, _PaintedTint)`).
`_PaintedTint` is a global shader value set from `AvatarSkin.PaintedTintFraction` (Painted Tint / Tint),
because the vertex colour already holds the full tint. In the severe art, the grey pixels measure 0.0 to
0.2 saturation and the purples 0.5 and up. The cut-off sits in that gap, so no pixel is ambiguous.

## Decisions and history

1. **At first, severe (10+) Apostles had no seat colour at all.** Tinting multiplies colours. On grey art
   that gives a clean colour, but on the painted purple severe art a full tint gives a muddy mix, so severe
   pieces were drawn untinted. Players lost track of whose piece was whose.
2. **Next we tried a light tint (0.25) on the whole severe sprite.** The purples stayed clean, but the
   grey pixels left in the severe art (hood rim, collar, hem) stayed grey, because a light tint barely
   changes grey.
3. **Now: a selective tint in a shader.** Grey pixels get the full seat colour and painted pixels a light
   one. It was simulated on the real frames for all six seat colours before it was built. Every seat reads
   clearly and the purples stay clean.

## Side effects

- **Normal art** looks the same as before, since all of its pixels are low saturation.
- **The Corrupted (5 to 9) aura** now keeps its purple with a light tint. Before, it took the full tint,
  which muddied it the same way.
- **The frozen tint** (The World) and the **HUD hit flash** travel in the vertex colour, so on painted
  pixels they show at the light strength. Grey pixels show them fully.
- **Unlit under the 2D Renderer.** The project renders with URP's 2D Renderer
  (`Assets/Settings/Renderer2D.asset`). The shaders are legacy CG passes with no LightMode tag, which the
  2D Renderer draws as `SRPDefaultUnlit`, so 2D lights don't affect them. Today that looks the same,
  because the match scene's only 2D light is a white Global light at intensity 1 and no code changes it.
  If you add coloured or local 2D lights later, the avatars won't react to them. You would then need a
  `Universal2D` pass that samples the light textures, like Sprite-Lit-Default.
- **Fallback:** if the shader is missing or unsupported on a device, the default material is used with the
  full tint everywhere. The severe purples look muddy then, but the seat colour still shows.

## Tuning

- **Painted Tint** and **Tint** are on `Assets/Resources/AvatarSkin.asset`. They are read when a piece is
  created, so restart the match to see changes.
- The saturation cut-off is `_PaintedSatMin` and `_PaintedSatMax` (0.25 and 0.45) on the shaders. Only
  change it if new art has pixels between grey and painted.
