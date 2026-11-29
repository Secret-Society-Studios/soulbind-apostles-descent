# UI sounds and phone vibration

## What it does

**Sounds** (through `GameAudio.PlaySfx`, so the Sounds volume applies):

| Sound | When |
|---|---|
| Click | Any button styled by `UiKit.StyleButton` |
| Hover | Pointer enters a styled button. Desktop only, at most one every 60 ms |
| Popup open / close | How to Play, Settings, the discard list and the match menu, once per real open or close (Escape included) |
| Not allowed | The game refuses something you tried: an unplayable card, a refused play or move (including tutorial-blocked actions), or a tap out of reach on an empty tile. At most one every 250 ms |

**Vibration** (Android): a 40 ms pulse when your Apostle takes damage during strike playback, and 25 ms when your
turn starts. It can be switched off in Settings > Vibration (PlayerPrefs `vibration`, on by default).

## Files

- `Assets/Scripts/Managers/UiSounds.cs` (new): `Click`, `Hover`, `PopupOpen`, `PopupClose`, `NotAllowed`, plus
  the `ButtonSound` component that `StyleButton` attaches once per button, and `UiSounds.Mute(button)`.
- `Assets/Scripts/Managers/Haptics.cs` (new): `Pulse(ms)` and `Enabled`.
- `Assets/Audio/SFX/UI/` (new): `ui_click`, `ui_hover`, `ui_popup_open`, `ui_popup_close` and `ui_not_allowed`
  (.wav), assigned in `Assets/Resources/SoundLibrary.asset`.
- Hooks:
  - `UiKit.StyleButton`
  - `HelpPopup`, `SettingsPanel` (the Vibration row too), `MatchOverlay` and `DiscardViewer` for open and close
  - `MatchController` (not-allowed and the turn-start pulse)
  - `MatchController.Strike.cs` (the damage pulse)

## Decisions

- **The slots existed, but were empty and never played.** The audit found menus and invalid actions silent. The
  five clips are **generated placeholders** (sine and square synthesis written as WAV by a script, with no downloads
  and no licensing issues). Replace them with real sounds by overwriting the files in place, which keeps their GUIDs:
  - click: 45 ms at 1100 Hz
  - hover: 30 ms at 1700 Hz, quiet
  - popup open: 150 ms sweep up (480 to 880 Hz)
  - popup close: 130 ms sweep down (880 to 420 Hz)
  - not allowed: two 150 Hz buzzes
- **No double sounds.** Buttons that open or close a popup are muted with `UiSounds.Mute`, so you hear the popup
  sound rather than click plus popup. Muted: Close on Help and Settings, the discard list's X, the Menu button,
  and Resume / Settings / How to Play in the menu. No other button handler played its own sound.
- **Not-allowed is kept narrow:**
  - Taps out of reach also deselect, so it only sounds when no tile is marked and no Apostle is there.
  - Walk steps, strike, end turn and queue actions stay silent.
  - Dropping a card the drag code already filters out is silent too.
- **Vibration uses the Android vibrator service** (`VibrationEffect.createOneShot` on API 26+) for short pulses.
  `Handheld.Vibrate()` only does one long buzz. It's still kept as a fallback, because Unity only adds the
  `android.permission.VIBRATE` permission when that call is in the code.

- **Import settings for the UI clips** (in their `.meta` files): normalize **off** (normalizing would boost the
  deliberately quiet hover tick to full volume), PCM (uncompressed: clean and tiny for clips this short), and
  preload on (no delay on the first click). The first `.meta` files were bare stubs, which Unity read as a very
  old importer version and warned about on every import. They were replaced with full settings, keeping the same
  GUIDs.

## Known limits

- The sounds are placeholders: they're clean, but synthetic.
- The Vibration setting also shows on desktop, where it does nothing.
