# Online menu polish (2026-11-29)

From the user's screenshots of the Online, Lobby and Avatar screens.

## Room code / room name fields: black band removed
**Cause:** the input fields use the menu frame art, drawn at 3x on the menu, so on a 54-56 px tall field the frame's
top and bottom edges cover most of the height. Their inner face is the panel colour (`#1C1B19`); the field's own
fill (`Kit.Field`, `#100F0E`) showed in the strip left between them and read as a black band.
**Fix:** `MainMenuView.CreateInputField` sets the fill to `Kit.Panel` when the frame art is on, so the face and fill
match. Without frame art the darker well and thin line stay. Applies to every input field (room code, room name,
profile name).

## Create Room / Join: busy state
- While a request is out, **Create Room** and **Join** are both disabled (`interactable = false`), and the pressed one
  reads "Creating..." or "Joining..." (`SetOnlineBusy`). They're restored when the request finishes or fails.
- New status line on the Host card, between the room name field and the button (`_hostStatus`): "Creating a
  room...", then the error if it fails. The old status line is on the Open Rooms card, far from the button, so the
  player never saw it. It still shows there too.
- Joining from the room list uses the same lock.

## Lobby: Avatar button is icon only
`BuildLobbyColors`: a 62x62 square with the avatar icon (framed sizing, like the in-game icon buttons). Falls back
to the wide "Avatar" text button when the icon slot is empty.

## Avatar screen: clicking a colour changed its card's background
**Cause:** each colour card is a `Button` with Unity's default colour-tint transition on the card's background image,
so hover, press and the "selected" state (which sticks after the click) recoloured the card, and while a lobby
colour was saving every card went non-interactable and washed out.
**Fix:** `transition = None`. The gold "Picked" frame and the disc pulse already show the choice. Taken colours (online)
are dimmed by hand: the disc drops to 30% alpha, and the name still says "(taken)". Saving only blocks clicks.

## Check in Play mode
- The room code and name fields have no band.
- Create Room with the network off: the button reads "Creating...", is disabled, then the error shows above it.
- The lobby Avatar button is a square icon.
- On the Avatar screen, clicking colours changes only the gold mark and the preview, never the card background.

## Round 2 (2026-11-29, from new screenshots)

- **Seat cards showed a box inside the frame.** `ShowSeat` tinted the frame art bronze (`Border.color = BronzeLine`) and,
  for open seats, the fill art grey. A tint darkens that layer's face too, so frame and fill faces no longer matched
  and the fill read as an inner box. With panel art on, both now stay white (untinted), like the Match panel. Open
  seats still read as open through "Open seat", the empty portrait and the BOT tag.
- **Seat portraits are square,** not circles (`Kit.Box` with a 4 px radius and a 3 px border in the seat colour).
- **Lobby Avatar icon is bigger:** the button is 76x76 and the icon fills about 70% of it (anchors 0.15-0.85),
  still inside the frame.
- **Avatar swatches bled past the frame.** Their fill was the lighter, rounded `Kit.Raised`, which showed as an inner
  box and poked out past the frame art's cut corners. They now use `Kit.Panel`, so they get the same panel art as
  every other panel. The gold "picked" outline is drawn 14 px inside the card, within the frame band, instead of
  as a rounded ring around the outside.

## Round 3 (2026-11-29)

- **Avatar preview panel** had the same "box inside the frame": its fill was the darker `Kit.Inset` under the frame
  art. It now uses `Kit.Panel`, so the skin's panel art draws the whole box.
- **Lobby Avatar button** looked cramped after round 2 stretched the icon to 70% over the frame. It's now built
  exactly like the in-game icon buttons (same art, the standard framed icon share `UiKit.FramedIconInset`). It's
  bigger because the **button** is 96x96 (the phone size of the in-game icon buttons), which makes the icon about
  42 px.

## Round 4: Avatar button frame too thick (2026-11-29)

`PixelArtFit` scales the 16 px button art to the button's full height, so a 96-tall button drew each art pixel at 6x
and the 6 px frame became about 36 units a side (the menu canvas is also drawn larger than the HUD, which made it
look heavier still). `PixelArtFit` has a new optional `MaxPixelScale`; the lobby Avatar button caps it at
`UiKit.MenuPixelScale` (3x), so the frame is about 18 units, the same pixel size as the menu panels. With the cap,
the art no longer fills the height, so its middle rows stretch; the secondary art has nothing in those rows that
would look wrong stretched.

## Round 5: seat portrait frame thickness (2026-11-29)

A player's seat filled its whole portrait square with the seat colour, and the portrait sat 8 units inside it, so
that colour margin read as a thick frame next to the open seats' thin 3-unit border. Every seat now has the dark
`Kit.Inset` well with a thin border in the seat colour, and the portrait fills the square inside the border (4 units
in, 56x56). The initial letter (no portrait art) still sits in the middle. The lobby Avatar icon inset also went from
the standard 28% to 16%, since its frame is capped thin.

## Main menu footer tiles match the lobby Avatar button (2026-11-29)

Collections, Avatar and Settings (`MainMenuView.AddFooterButton`) are now 88x88 squares (were 88x72), with the
frame capped at `UiKit.MenuPixelScale` (`PixelArtFit.MaxPixelScale`) and the icon at a 16% inset (about 60 units,
was 32). Same row width (3 x 88 + 2 x 8 = 280), so the profile card above is unchanged; the Utilities rect grew
from 156 to 172 tall. If the icon art is missing, the tile shows its name, as before.
