# Strike impact pass (trauma shake, hit-stop, squash)

## What it does

Each card that lands in a Strike now hits with weight that matches its damage, following the game-feel skill
(`.claude/skills/game-feel/`, see [game-feel-skill.md](game-feel-skill.md)):

| Tier | When | Camera trauma | Hit-stop | Squash on the target | Extra |
|---|---|---|---|---|---|
| Small | Blocked, or 1-2 damage | 0.15 | none | 0.5 | |
| Medium | 3-7 damage, or DEF broken | 0.35 | 0.05 s | 0.8 | |
| Large | 8+ damage, or a knockout | 0.75 | 0.12 s | 1.0 | Damage number at 1.4x |

- A card's trauma and hit-stop use the highest tier among its targets. Each target's squash uses its own tier.
- A knockout means the shown Vessel reaches 0.
- Hit-stop only happens when damage was dealt.
- The DarkPulse effect, the sounds and the vibration are unchanged.

## How each part works

- **Trauma shake** (`TableEffects.AddTrauma`):
  - Trauma (0 to 1) builds up across hits and decays 1.2 per real second.
  - The camera offset is trauma² × shake strength × 0.24 world units, using Perlin noise along the camera's
    right and up, plus up to 1.2° of roll.
  - It moves the camera only, never the pieces.
  - `Shake(strength, duration)` remains as a wrapper (0.05→0.15, 0.12→0.35, 0.3→0.6) for older calls such as
    the Emperor's cinematic.
- **Hit-stop** (`Assets/Scripts/Managers/HitStop.cs`):
  - Sets `Time.timeScale` to 0.05 and restores it after real time passes. The newest freeze owns the restore,
    and freezes are capped at 0.15 s.
  - Skipped when time is already changed by something else (the pause menu).
  - The pause menu cancels a running freeze first, so 0.05 can't come back after closing the menu.
  - Also cancelled on scene unload and quit, and reset on Play.
  - The only other code that sets `timeScale` is the offline pause. Online code doesn't use scaled time, and the
    rules resolve instantly, so online play isn't affected.
  - Scaled presentation timers (lunge, effect beats, the turn timer) stretch by up to about 0.12 s per freeze.
    They never skip.
- **Squash** (`AvatarAnimator.Squash`, via `ApostleView.Squash`): a scale pop to (1+0.3a, 1−0.3a) that eases back
  over 0.18 s (EaseOutBack, real time). It squashes into the ground because the sprite's feet are at its origin.

## Setting

Settings > Accessibility > **Screen shake** slider, 0-100% (PlayerPrefs `shakeStrength`, default 80%, following
the skill's advice to start below full). 0% turns all shake off; hit-stop and squash stay, since they're tiny.
There was no shake setting before, only an Inspector bool on `MatchController`, which still works as a master
switch.

## Files

- New: `Assets/Scripts/Managers/HitStop.cs`
- `Assets/Scripts/UI/TableEffects.cs`
- `Assets/Scripts/UI/MotionStyle.cs` (`ShakeStrength`, `AppliedShake`; `ScreenShake` reads as "shake > 0")
- `Assets/Scripts/UI/SettingsPanel.cs`
- `Assets/Scripts/Entities/AvatarAnimator.cs`, `ApostleView.cs`
- `Assets/Scripts/Managers/MatchController.Strike.cs` (`Impact()` tiers), `MatchController.cs` (pause cancels
  hit-stop)

## Check in Play mode

- The shake size (0.24), roll (1.2°) and noise speed.
- Whether the camera roll ever looks off when the camera is moving. The shake undoes last frame's roll, which
  relies on `MatchCamera` setting the rotation every frame.
- The Accessibility page layout with the new slider row.

## 2026-11-29: made stronger

The user said hits were "not so noticeable". Everything is roughly doubled, still presentation only (Core is
untouched) and still all real time.

| What | Old | New |
|---|---|---|
| Camera shake offset | 0.24 | 0.45 world units at trauma 1 |
| Camera roll | 1.2 deg | 2.5 deg |
| Trauma small / medium / large | 0.15 / 0.35 / 0.75 | 0.22 / 0.55 / 0.95 |
| Hit-stop medium / large | 0.05 / 0.12 s | 0.07 / 0.15 s (the `HitStop` cap went 0.15 to 0.18 so the large tier is never clipped) |
| Squash share (axis movement at amount 1) | 0.30 | 0.45, eased back over 0.24 s (was 0.18 s) |
| Squash amount small / medium / large | 0.5 / 0.8 / 1.0 | 0.6 / 0.9 / 1.0 |
| Target recoil | none | Pushed away from the attacker 0.10 / 0.22 / 0.38 Apostle diameters, out in the first fifth of 0.22 s, then eased home. Real time. `AvatarAnimator.Recoil`, called from `Impact()` |
| Hit tint on the target | none | Sprite tinted toward `UiKit.HitFlash` for 0.14 s, quadratic fade, starts at up to 75% |
| Damage number size small / medium / large | 1 / 1 / 1.4 | 1 / 1.25 / 1.8 |
| Damage number pop | gentle settle from 0.8x | Starts 1.25x / 1.4x / 1.7x and shrinks to size over about 0.23 s (`FloatingNumbers.Show(..., pop)`) |
| Large-hit edge flash | none | Red `UiKit.HitFlash` vignette at the screen edges, 0.15 s, peak alpha 0.5, edges only (`TableEffects.HitFlash`) |

- **Settings.** Screen shake 0% also turns off the recoil and the edge flash (both are motion or flashing). The
  flash and the body tint also need UI animation on. There is no separate reduce-flash setting yet.
- **Flash safety.** At most one edge flash per large card, and cards are at least one effect beat (0.36 s)
  apart, so under 3 flashes a second. The flash is edges only.
- **Why a red tint, not white.** The avatar tint is multiplicative, so it can only darken or colour the
  sprite, never go whiter. A real white flash needs a shader property, left for later.
- **Flash sits under the HUD.** It lives on the DarkPulse canvas (sorting -5), so panels are not tinted.

### Check in Play mode (new)

- Whether 0.45 / 2.5 deg is too much on a phone, and whether a large hit with the 0.15 s freeze feels like lag.
- That the recoil direction looks right from every camera angle, and that the avatar ends exactly at rest.
- Whether the red body tint reads on the red-heavy Corruption art.

## 2026-11-29: hit polish (white blink, crunch, slash arc, sparks)

Presentation only, Core untouched. Nothing here has been compiled or seen in Play mode yet.

| Channel | What | Numbers | Files |
|---|---|---|---|
| White blink | The target's sprite goes pure white (alpha kept), replacing the red body tint | Full white for 0.05 s, then eases back (squared) over 0.10 s. Real time. Peak 0.65 for a small hit, 1.0 for medium and large | `AvatarAnimator.cs`, `AvatarSeatTint.shader` |
| Crunch | A heavy crunch layered on every damaging hit, next to the normal impact sound | Pitch +1 semitone per hit in a row, capped at +7. Volume 0.6 / 0.85 / 1.0 by tier, times the Sounds volume | `MatchController.Strike.cs`, `GameAudio.cs`, `SoundLibrary.cs` (slot `hitCrunch`), `placeholder_hit_crunch.wav` |
| Slash arc | A bright additive white-gold crescent sweeps across the target, along the attacker-to-target direction | Medium and large only. Grows 0.35x to 1x and rotates 35 deg to rest in 0.08 s, fades over 0.15 s. Length 1.5 / 2.1 world units | `HitFx.cs`, `SpriteAdditive.shader`, `TableEffects.HitBurst` |
| Sparks | Small bright sparks fly out from the contact point with gravity and fade | 3 (small) / 8 (medium) / 18 (large). Speed 2.2-5.2 (x1.25 large), life 0.35-0.6 s, gravity 7 | `HitFx.cs` |

- **White blink.** `AvatarSeatTint` has a new `_FlashAmount` (0 to 1) that lerps the final premultiplied rgb to
  white at the pixel's own alpha. `AvatarAnimator` writes it per renderer with a `MaterialPropertyBlock` (no material
  instance, so nothing leaks) and clears the block when the blink ends, so the renderer returns to exactly its rest
  state. The squash starts in the same `Squash()` call, so the two always fire together. The HUD portrait keeps its
  own red hit tint: its UI shader is a shared material on an `Image`, and a white blink there would need a material
  per portrait, which was not worth it.
- **Crunch pitch.** `GameAudio.PlaySfxSemitones` plays a cached, resampled copy per semitone (made on first use,
  cleared on every Play), so the shared SFX source's pitch is never changed and overlapping hits keep their own. The
  higher copies are also shorter, like a tape speed-up. If a clip cannot be read it plays unchanged.
- **Chain rules.** The first damaging hit is unpitched. Each next damaging card is +1 semitone, capped at +7. A
  Strike that starts within 1.5 s (real time) of the last damaging hit continues the chain; cards inside one Strike
  always continue it. A blocked card (no damage), or a gap over 1.5 s before the next Strike, resets it. One crunch
  per card, however many targets it hits.
- **Timing against hit-stop.** The blink and the arc use real time, so the freeze frame shows a white target and a
  slash. The sparks use scaled time, so they hang in the air during the freeze (timescale 0.05) and burst out when
  time resumes. The squash, recoil and trauma are real time as before.
- **Look.** The arc is an additive crescent sprite made in code, drawn with the new `SoulBind/SpriteAdditive` shader
  (one texture read, no lighting). Sparks reuse the soft glow sprite, coloured between `UiKit.GoldBright` and
  `UiKit.HitSpark` (new). Both are pooled (6 arcs, 48 sparks) and billboard to the camera. The older red slash
  from `FrameFx` and the red `TableEffects.Strike` still play under them.
- **Settings.** New **Reduce flashing** toggle in Settings > Accessibility (PlayerPrefs `reduceFlashing`, default
  off, `MotionStyle.ReduceFlashing`). On: the white blink becomes the old soft red tint, the large-hit screen-edge
  flash is skipped, and the arc is a dim gold. UI animation off still removes the blink, arc and sparks entirely.
- **Flash safety (WCAG 2.3.1).** Cards land at least one effect beat (0.36 s) apart, so a target blinks at most
  about 2.8 times a second, and each blink is one sprite, not a screen-sized flash.

### How to tune

- Blink: `BlinkHoldSeconds`, `BlinkFadeSeconds` and the 0.65 small-hit peak in `AvatarAnimator`.
- Crunch: `CrunchChainSeconds`, `CrunchMaxSemitones`, `TierCrunchVolume` in `MatchController.Strike.cs`. Replace the
  placeholder by dropping a new wav over `placeholder_hit_crunch.wav` (overwrite in place, keep the GUID).
- Arc: `ArcInSeconds`, `ArcOutSeconds`, `ArcLength` in `HitFx`. Sparks: `SparkCount`, `SparkGravity`, and the
  speed, life and size ranges in `StartSparks`.
- Colours: `UiKit.GoldBright`, `UiKit.HitSpark`.

### Check in Play mode

- Everything: none of it has run. Check the shader compiles (`AvatarSeatTint`, `SpriteAdditive`) and that the
  blink is visible on a Corrupted (painted purple) avatar.
- The arc's size, angle and which side its belly faces, from several camera angles; the contact height (mid-body).
- That the crunch placeholder reads as heavy, and that the pitched copies sound right (the clip must stay
  Decompress On Load so its samples can be read).
- That the Reduce flashing row fits on the Accessibility page above the colorblind note.
