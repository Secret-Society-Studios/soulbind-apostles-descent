# Profile portraits

## What it does

The player picks a profile picture on the main menu. The picture shows on the profile card (top of
the shortcut stack) and on the profile page. 31 pictures: 9 Apostles (the grey Apostle, six seat
colours, Corrupted, Severe) and 22 Arcana (one crop per card, in card order).

Open the profile page, tap the picture or **Change**, then tap a tile in **Choose your portrait**.
The preview changes at once. **Save** stores it. **Cancel** or tapping outside the page drops it, like the name.
In the picker, Back, Esc or a tap outside closes it without changing anything.

## Files

| File | Role |
|---|---|
| `Assets/Scripts/Utility/ProfilePortraits.cs` | The id lists and display names, `Selected` (PlayerPrefs `SoulBind.Portrait`), `Load(id)` with a cache |
| `Assets/Scripts/UI/MainMenuView.Portrait.cs` | The card picture, the preview + Change button, the picker overlay |
| `Assets/Scripts/UI/MainMenuView.cs` | Hooks: `BuildProfileCard`, `BuildProfilePopup`, `OpenProfile`, `SaveProfile`, `CloseProfile`, `ShowProfileName` |
| `Assets/Scripts/UI/MainMenuView.Profile.cs` | Stats block moved down (`StatTop`), panel is 640 tall |
| `Assets/Resources/ProfilePortraits/*.png` | The sprites (256x256, Single), loaded by id |
| `Docs/ArtBriefs/profile-portraits/make_portraits.py` | Generates the sprites |

## Decisions and why

- **Local and cosmetic only.** No Core change and no protocol change. Other players cannot see it yet (follow-up below).
- **Draft until Save.** Same as the name: Cancel must really cancel. The draft lives in `_portraitDraft`.
- **Unknown id falls back to "apostle".** A removed portrait must not leave a blank card.
- **Card fallback.** If the sprite fails to load, the old circle with the initial shows.
- **Picker is a separate overlay** (own dim cover) above the profile page, so the page keeps its state and Esc closes only the top layer.
- **Grid: 7 columns of 96 px tiles, 12 px gaps** (744 px) in a 756 px wide scroll view, so at least 5 fit on any phone (the menu is a fixed 1280x720 design frame scaled to the screen). The list scrolls vertically (drag or wheel). It opens scrolled to the current choice.
- **Chosen tile:** GoldBright border and 1.08x size, drawn over its neighbours. Other tiles use the quiet Line border.
- **Text sizes:** new text is 20 px on desktop and 26 px on phones (Docs/ArtBible.md). Existing labels were left alone.
- **Sprites:** card crops are tuned per card (Bilinear). Apostle crops are heads at 8x nearest (Point). The six seat colours are tints of the grey Apostle.
- **Sounds:** Change and Back are muted and the picker plays the popup open/close sounds; picking a tile plays the click.
- **Layout shift:** the profile panel grew from 580 to 640 px (top moved from y70 to y50) so the stats and buttons did not have to shrink. The name field is now 188..660.

## How to add a portrait

1. Drop a 256x256 PNG into `Assets/Resources/ProfilePortraits/` as **Single** sprite (Point filter for pixel art). Or add it to `make_portraits.py` and rerun it.
2. Add its id (file name without `.png`) to `ProfilePortraits.Apostles`, or to the Arcana list (that list is in card order, names come from `CardCatalog`).
3. Loading is by path, so a replaced file shows at once. Still overwrite in place rather than delete.

## Known limits

- Written without running Unity: needs a check in Play mode (card, popup, picker scroll, phone).
- Follow-up: show the portrait to other players online (needs a snapshot/lobby field and a `BuildInfo.ProtocolVersion` bump) and in the match HUD.
- The picker is code-built, so a tile is a Button with no hover state.

## Status (2026-11-29)

Tested and working. The 31 portraits are **placeholders**: the team will replace them with official portraits.
To swap one, overwrite its PNG in `Assets/Resources/ProfilePortraits/` with the same file name (keeps the id and
GUID). To add or remove one, edit the id lists in `Assets/Scripts/Utility/ProfilePortraits.cs`; a saved id that no
longer exists falls back to "apostle".

## Shown on the online room's seat cards (2026-11-29)

The user asked for the profile portrait to show in the online room (not in the match HUD, which keeps the live
avatar).

- `OnlineSession` shares it as a session player property, `portrait` (the id, e.g. `card_hermit`), next to name,
  colour and ready. It's sent when hosting or joining (`NameProperty`), and again by `SharePortrait()` when the
  profile is saved with a different portrait while in a room.
- `RoomPlayer.Portrait` carries it to the lobby. `ShowSeat` shows `ProfilePortraits.Load(id)` when the id is known
  on this build; otherwise (no property from an older build, or an id this build doesn't have) it falls back to
  the seat colour's picture, as before.
- **Protocol:** session properties go through Unity's session service, not the match's network messages, so
  `BuildInfo.ProtocolVersion` is unchanged.
- **Swapping in the official portraits:** keep the same file names (ids) and the room picks them up.
