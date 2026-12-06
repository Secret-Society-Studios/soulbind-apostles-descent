# Debug scene

A copy of the match scene with a developer panel, for testing animations, sounds, cards and stats
without playing a whole match.

## How to open it

Open `Assets/Scenes/DebugScene.unity` and press Play. No menu is needed: with no menu settings, the
match uses the MatchController's Inspector values (a bot match), exactly like SampleScene. Press **F1**
or the **Debug** button (top right, works on a phone too) to open the panel. The scene is not in the
build settings on purpose.

## The panel

`Assets/Scripts/UI/DebugToolsView.cs` (IMGUI, like DevTurnHud). Buttons are queued and run in `Update`,
not in `OnGUI`. The last 6 results show as a log at the bottom. Every action works on the viewer's own
Apostle (the seat you play).

- **Cards:** one button per Arcana adds it to your hand (ignores the hand limit). Fill hand to 7 with a
  chosen card, Clear hand (cards go to the discard pile), Draw 1.
- **Stats:** Vessel +-5 / full (never kills), Souls +-5 / 19 / 20 (to test Awakening), Corruption +-1 /
  0 / 5 / 10, Shield +5, Refill Capacity. A Corrupted Apostle is Soullocked and cannot gain Souls.
- **Animations:** every FxLibrary clip (spawn fall, death, auras, buff, debuff, soul pick, World clock,
  Sun, Moon, element clips), the arcana effect atlas (each effect, and its preview form), avatar clips
  (attack, damaged, squash, recoil), three hit-feedback tiers (burst, shake, flash, hit stop), the Sun,
  Moon and Emperor cinematics, time stop on and off, the Awakened look and the Corruption looks.
  An empty FxLibrary slot says so in the log instead of failing.
- **Match:** End turn, cycle Game speed (bots think faster), switch seat (Editor only), toggle DevTurnHud,
  restart the scene.
- **Sounds:** every SoundLibrary clip, the FxLibrary sounds, and each card's sound.

Skipped: "skip to next phase". There is no safe Match API for it; the phase ends by playing rounds.

## Code

- `Assets/Scripts/Managers/MatchController.Debug.cs`: the actions (a partial class), all inside
  `#if UNITY_EDITOR || DEVELOPMENT_BUILD`.
- `Assets/Scripts/Core/Match.cs`: `DebugGiveCard`, `DebugClearHand`, `DebugDrawCard`,
  `DebugRefillCapacity`. Tests are in `Assets/Tests/EditMode/DebugHelperTests.cs`.
- `MatchController.cs` adds the panel at the end of its setup, only in a scene named `DebugScene`.

## Decisions and warnings

- These tools bypass the rules, so they are compiled only in the Editor and development builds, and they
  are disabled online (the host owns the match, and a change would desync).
- Time stop, the Corruption looks and the Awakened look are only visual. The next sync of the views
  can put them back from the real match state; press again, or use the Stats tab for the real number.
- The scene is a copy. Changes to SampleScene's objects are not carried over: copy them by hand, or
  delete `DebugScene.unity` and copy `SampleScene.unity` again (keep the `.meta`, so the GUID stays).
