# Ascension music

## What it does

When an Apostle Awakens (20 Souls) and the Ascension tile appears, the match music switches to the
Ascension track for the race to the tile. If the Awakening is lost (the Apostle drops below 20 Souls or is
eliminated), it switches back to the match music. Both switches fade in over 1.5 s.

## Files

- `Assets/Audio/Music/ascension-music.wav`: the track (added by the user, 2026-11-29).
- `Assets/Scripts/Managers/SoundLibrary.cs`: new `ascensionMusic` slot and `AscensionMusic` property.
- `Assets/Resources/SoundLibrary.asset`: the slot points at the track.
- `Assets/Scripts/Managers/MatchController.cs`, `PlayTurnSounds`: switches the music on the same Awakened
  change that already plays the Awaken sound.

## Decisions

- **Plays on Awakening, not on the Ascension win.** The result screen already has its own music. Changing the
  mood of the endgame chase does more than changing the music on the result screen. Two options were offered
  and this one was recommended.
- **Hooked into the existing diff** (`_wasAwakened`), so it works the same offline and online, and waits for
  the Strike display to finish like the Awaken sound does.
- **Not after the match ends:** if the Awakened Apostle's death ends the match, the result screen's music must
  not be replaced by the match music.
- An empty slot falls back to the match music, so nothing goes silent.

## Tune

The 1.5 s fade in `PlayTurnSounds`. The track's import settings are in its `.meta` (Vorbis, Decompress On
Load, the same as the other tracks).

## Limits

- `GameAudio.PlayMusic` cuts the old track and fades the new one in. There is no true crossfade.

## Also on the result screen (2026-11-29)

The user asked for the Ascension track when the match is done too. `MatchOverlay.ShowEndScreen` now plays
`AscensionMusic` for every ending, with `ResultMusic` (still `placeholder_result.wav`) only as a fallback when
the slot is empty. It fades in over 1.5 s. If the match ended while someone was Awakened, the track is
already playing and `PlayMusic` keeps it going without restarting it.
