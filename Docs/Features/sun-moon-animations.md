# Sun and Moon animations (2026-12-01)

The Sun and The Moon can play a frame animation when they resolve, the same way The World plays its clock.

## Where

| Card | Art folder | Slot on `Assets/Resources/FxLibrary.asset` |
|---|---|---|
| The Sun (19) | `Assets/Art/Animations/Sun/` | Legendary card animations > **Sun Animation** (+ **Sun Animation Height**, default 3) |
| The Moon (18) | `Assets/Art/Animations/Moon/` | Legendary card animations > **Moon Animation** (+ **Moon Animation Height**, default 3) |

Each clip plays once (12 fps by default) on the Apostle who played the card, under the pieces, at the moment the
card's existing effect starts (`CardCinematic.Begin`). It plays on top of the drawn effect (the Sun's rays, the Moon's
darkness and glow). The user chose to keep both. An empty slot plays nothing, and the drawn effect still shows.

## Decisions

- **Like The World:** the user asked for the same placement as the World clock. Both go through
  `FrameFx.Play(..., FrameFx.UnderPieces)` at the Apostle's seat point.
- **The Height setting** sizes the animation in world units (the avatar is about 1.1 tall). The sprite's pivot is the
  point that sits on the Apostle.
- The Sun and Moon effects last 1.5 s and 1.9 s. An animation that runs longer still finishes, because FrameFx
  doesn't depend on the cinematic.

## Files

- `Assets/Scripts/UI/FxLibrary.cs`: `sunAnimation`, `moonAnimation` and their heights
- `Assets/Scripts/UI/CardCinematic.cs`: takes `FrameFx` in `Create` and plays the clips in `Begin`
- `Assets/Scripts/Managers/MatchController.cs`: passes `_frameFx` to `CardCinematic.Create`

## Art assigned (2026-12-01)

- The Sun is `Animations/Sun/pixilart-sprite (2).png` (a face that opens its eyes and frowns). The Moon is
  `Animations/Moon/pixilart-sprite (1).png` (a face that whistles). Each is a 6160 × 560 strip of 11 frames, 560 × 560 each.
- Both sheets were grid-sliced in the `.meta` (11 frames, pivot `(0.5, 0.25)` like the World clock) and assigned on
  FxLibrary at 12 fps (0.9 s), played once, height 3.
- Import fixes: **Max Size 8192.** At 2048, Unity would have shrunk the 6160-wide sheet to a third of its size and
  blurred it. Also Point filter and no compression.
- **Memory:** each sheet is about 13.8 MB uncompressed in memory. If the art was drawn small and scaled up for export,
  re-exporting it at the drawn size would cut that a lot. Overwrite the file in place so the slot keeps working.
  The slices would then need re-cutting for the new frame size.

## Special moments play before the attack (2026-12-01, replaces the Moon-only version)

The user asked that every special card's moment play out first (1 to 2 seconds) and the card's attack come after.

| Card | Moment, in order | Length before the swing |
|---|---|---|
| The Sun | The screen darkens. At 40% the sun rises: the face animation starts and the rays wash the dark away | 1.5 s |
| The Moon | The reverse: a pale shine first. At 40% night falls around the moon's glow and the face animation starts | 1.9 s |
| The World | The time-stop wave plays (map turns to a negative, the clock spins), and time is frozen before the swing | 1.3 s (the wave) |
| The Emperor | Unchanged gold wave and shake. It now also plays before its swing ("all the special animations") | 1.1 s |

- `MatchController.Strike.cs`: when a step's card is special, `_inPrelude` holds the step until `PreludeDone`, then
  `PlayStepCard()` runs the swing (or the effect beat for a card with no ATK). For The World, "done" is
  `TimeStopEffect.IsSettled` (no wave running or still due). If time was already stopped, it goes on at once.
  For the others, it waits for `CardCinematic.IsPlaying` to go false. The cinematic counts as playing while it waits
  for the card to land, so the wait can't end early.
- `CardCinematic.cs`: Sun and Moon now use both layers, in two phases split at `TurnShare` (0.4).
  The face animations start at the turn (`ShowFace`), not at the start.
- Outside a Strike (a special card played on its own), the new Sun and Moon looks play the same way. Nothing waits on them.
- The 20 s Strike limit still covers it, so playback can't hang.

## Cutscene (2026-12-01)

The user asked for the special animations to be "a cutscene that plays before the attack". The prelude above is now one.

Flow of a Strike step whose card is the Sun, Moon, Emperor or World:

1. `MatchCutscene.Begin(card, casterId, focus)`: black bars slide in (12% of the screen height each, 0.45 s), the card name
   fades in on the lower bar with the caster's name under it, the camera eases in on the caster (60% of the current
   distance, 0.45 s), and the HUD, hands and piles fade to nothing. A full-screen invisible blocker takes every tap.
2. Once `IsIn` (bars and camera done), the moment starts: `CardCinematic.Play` for Sun, Moon and Emperor. For The World the
   time-stop wave was held back (`IsWorldWaveHeld` in the `TimeStopEffect.Hold` line) and is released now (`_worldMomentStarted`).
3. When `PreludeDone` says the moment is over, `MatchCutscene.End()`: bars out, camera back, HUD back.
4. Once `IsOut` the swing (or the effect beat) starts as before.

Timing: about 0.45 s in, the moment (1.1 to 1.9 s), about 0.45 s out. With Reduce motion or Low graphics the bars and the
camera cut at once (still shown, just no ease).

Outside a Strike (Sun, Moon or Emperor played on its own, `PlayNewLegendary`): a small state machine in
`MatchController.Strike.cs` (`UpdateLegendaryCutscene`) does Begin, waits for `IsIn`, plays the moment, `End` when the
cinematic stops. The World played outside a Strike keeps its plain wave (no cutscene).

Input and bots: while `MatchCutscene.Active`, `MatchController.Update` returns early after the Strike steps (no timer, no
walking, no bots, board press cancelled), `RunBots` and `IsTimerAdvancing` also check it, and the blocker covers all UI.
A Strike waits for another card's cutscene to end before starting its own. It is view only, so it is the same on every
screen (host, client, bots).

Files: `Assets/Scripts/UI/MatchCutscene.cs` (new, canvas order 300, between the HUD at 100 to 160 and the menus at 500+),
`MatchCamera.cs` (`BeginCutsceneFocus`, `EndCutsceneFocus`, `ResetCutsceneFocus`, `IsCutsceneSettled`; a pose offset on top of the
follow view, so the player's pan, turn and zoom are kept), `MatchController.Strike.cs`, `MatchController.cs`.

Safety: the 20 s Strike limit ends in `FinishStrike`, which calls `MatchCutscene.ForceOff()` (bars gone, HUD alpha back, camera
released at once) if the Strike owned the cutscene. The non-Strike version has its own 8 s limit. `MatchController.OnDisable`
and `MatchCutscene.OnDisable/OnDestroy` also reset it, so a left match never stays letterboxed.
Decision: the camera is an offset applied after the normal pose each frame, not a change to `_pan`/`_yaw`/`distance`, so ending
it cannot lose the player's view.

## Face in front, board dark (2026-12-01, replaces the dark-then-shine look)

User feedback: the Sun and Moon faces should be in front of the Apostle, with the background darkened.
- The face animation now sorts at 40 (`FrameFx.OverPieces`, in front of the pieces) and starts at 15% of the moment,
  once it is dark. It used to sort at 9 (under the pieces) and start at 40%.
- For the Sun and Moon, the dark layer moves to sorting order 30 (over the tiles and pieces, under the face). The
  whole board darkens (Sun 0.75, Moon 0.7), holds while the face plays, and lifts over the last 15%. A soft glow
  (warm for the Sun, pale for the Moon) at order 31 lights the face from behind, centred on the face's middle
  (`FaceMiddle`).
- The Emperor keeps its old layers (dark -3, light -2, under the tiles).
- Constants in `CardCinematic.cs`: `FaceShare`, `FaceDarkness`, `FaceGlowRadius`, `FaceDarkOrder`, `FaceGlowOrder`,
  `FaceOrder`.

## World cutscene everywhere, and a beat after the Sun and Moon (2026-12-01)

- **The World played on its own** (not inside an attack) had no cutscene, only the plain freeze wave. It now gets the
  same cutscene. `BeginLegendaryCutscene` accepts it, `_legendaryWorldHeld` holds the time-stop wave
  (`IsWorldWaveHeld`) until the bars are in, and the moment ends when `TimeStopEffect.IsSettled`.
  Inside an attack, a World whose freeze already played (time stopped, no wave due) skips its cutscene.
- **After the Sun's or Moon's cutscene** there is now a pause (0.35 s, `AfterCutscenePause`). Then the card's own
  effect plays on the board (heal, purify, curse...), then a 0.8 s beat to see it (`AfterCutsceneEffects`), and
  only then the attack. Inside an attack this is `CutsceneStage.After`. The step's effect is marked
  (`_stepEffectShown`) so Impact doesn't play it a second time. On its own it is `LegendaryStage.After`. While
  `HoldEffectsForCutscene` is true, effects wait in `Update`.
- Both delays scale with Game speed / Reduce motion (`MotionStyle.Seconds`). The Emperor gets no extra beat.

## The Emperor gets the same cutscene, and everything is slower (2026-12-01)

- **The Emperor** now uses the same cutscene as the Sun and Moon. The board darkens (sorting order 30), a gold glow
  shows at the caster, there is a slot for an animation in front, the shake stays, and the same pause and effects
  beat follows before the attack. New slot: FxLibrary > **Emperor Animation** (+ Height, default 8 fps). The art
  folder is `Assets/Art/Animations/Emperror/` (the user's spelling, kept). It is empty for now, so only the
  darkness, glow and shake show.
- **Slower, at the user's request:**

| What | Before | Now |
|---|---|---|
| Bars and camera easing in and out (`MatchCutscene.InSeconds`, `MatchCamera.CutsceneSeconds`) | 0.45 s | 0.8 s |
| Sun moment (`SunSeconds`) | 1.5 s | 2.6 s |
| Moon moment (`MoonSeconds`) | 1.9 s | 2.8 s |
| Emperor moment (`EmperorSeconds`) | 1.1 s | 2.6 s |
| Sun and Moon face animations (FxLibrary Fps) | 12 fps (0.9 s) | 8 fps (1.4 s) |
| Pause after the cutscene (`AfterCutscenePause`) | 0.35 s | 0.6 s |
| Effects beat before the attack (`AfterCutsceneEffects`) | 0.8 s | 1.2 s |

  The World's freeze wave (1.3 s, `TimeStopEffect.WaveSeconds`) is unchanged, but its bars ease more slowly too.

## Slower faces (2026-12-01)

- The Sun and Moon face animations now run at **5 fps** (11 frames, 2.2 s). They were 8 fps.
- The moment now stretches to fit its face: `_seconds = max(base, (face length + 0.2 s) / (0.85 - 0.15))`, so the
  face always finishes before the dark lifts and the cutscene never cuts it off, whatever Fps is set on FxLibrary.
  At 5 fps that makes the Sun and Moon moments about 3.4 s. (`CardCinematic.FaceSeconds`, `FaceEndShare`, `FaceTail`)

## A little faster, except the Sun and Moon (2026-12-01)

Bars and camera 0.8 → 0.6 s, Emperor moment 2.6 → 2.0 s, pause after the cutscene 0.6 → 0.45 s, effect beat before
the attack 1.2 → 0.95 s. The Sun and Moon moments and their 5 fps faces are unchanged, as the user asked.

## Moon art: grey glow removed (2026-12-01)

The Moon sheet (`Animations/Moon/pixilart-sprite (1).png`) had a soft grey glow drawn around the face in every
frame: about 160,000 see-through pixels (alpha 5 to 107) out to the frame edges. The user asked for it to be
removed. Every pixel that wasn't fully opaque was made fully transparent. No see-through pixels sat inside the moon's
outline, so the face itself is unchanged. The file was overwritten in place, so its GUID, slicing and slot are kept.
The original is backed up in the session scratchpad only, so the copy in Drive or in the art tool is the real backup.
The cutscene's drawn pale glow behind the face (`CardCinematic`, `MoonLight`) is separate and still on.

## Emperor art and red glow (2026-12-01)

- The Emperor animation, `Animations/Emperror/pixilart-sprite (3).png`, is a hooded figure whose red eyes light up.
  It has 17 frames of 1120 × 420 and came as one 19,040 px wide row. That is over Unity's 16,384 px texture limit,
  so Unity would have shrunk and blurred it. The same frames were rearranged into a 6 × 3 grid (6720 × 1260, the last
  cell empty) and saved over the file, so the GUID is kept. The original is backed up in the session scratchpad only.
- It is grid-sliced into 17 frames, pivot `(0.5, 0.25)`, Point filter, no compression, Max Size 8192. It is assigned
  on FxLibrary at 10 fps (1.7 s) and Height 2.5. The frames are wide (2.7 : 1), so at Height 2.5 it is about 6.7
  units across. The moment stretches to about 2.7 s to fit it.
- The Emperor's glow is now red (`EmperorRed`), not gold, at the user's request. The title on the bar stays gold.
- Memory: the sheet is about 34 MB uncompressed. Re-exporting it at the size it was drawn would cut that.

## Faces drawn in front of everything (2026-12-01)

Screenshot report: during the Emperor cutscene, 3D edge rocks covered part of the face, the HP name plate showed on
top, and the red glow flooded the screen.
- **Rocks:** the zoomed-in camera can have a 3D rock between it and the face. Rocks test depth, so draw order can't
  put the face in front. `PlayFace` now draws the face 0.3 units in front of the camera (`FaceDepth`), shrunk by the
  same factor, so it looks exactly the same (a camera-facing picture scaled toward the camera keeps its spot on
  screen) and nothing can be in the way. It rides an anchor parented to the camera (`_faceAnchor`), so the
  Emperor's screen shake doesn't make it jump.
- **Order:** the dark, glow and face sorting orders went from 30/31/40 to 60/61/62, above the name plates' camera
  canvas (50).
- **Red flood:** the Emperor's glow strength dropped from 0.6 to 0.3 (`EmperorGlowStrength`). The Sun and Moon stay at 0.6.

## Emperor on black (2026-12-01)

From the user's mock-up (the hooded figure alone, centred on a black screen): the Emperor's board darkness is now
1.0 (`EmperorDarkness`, fully black), its glow is off (`EmperorGlowStrength` 0), and Emperor Animation Height on
FxLibrary went from 2.5 to 1.5, so the wide frame sits in the middle of the screen instead of filling it, like the
Sun and Moon faces. Bars, title, the face in front of the camera, the shake, and the pause and effects beat are
unchanged.
- Emperor Animation Height raised from 1.5 to 2.1 at the user's request (larger, still short of filling the screen as 2.5 did).
- The Emperor is now centred on the screen (its frame's middle on the view's centre line) instead of standing on the caster (`PlayFace`). The Sun and Moon still stand on the caster.
