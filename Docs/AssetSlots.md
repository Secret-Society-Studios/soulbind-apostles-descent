# Asset slots

Every asset on the OKR lists has a folder to drop files into and a slot to drag them into.
An empty slot keeps today's look (or stays silent), so assets can land one at a time.

## Map: `Assets/Resources/MapSkin.asset`

Sprites: **Sky** (tiled, empty = placeholder stars), **Fire Sea** (tiled, scrolls, must tile seamlessly,
Mesh Type Full Rect), **Island** (replaces the plain table), **Edge Rocks** (list of painted rock
sprites), **Lava Glow**, **Rocks** (list of floating rocks) and **Ember**. Everything else on the asset
is a number or colour (sizes, depth, scroll, tints, counts, the 3D island areas). An empty sprite slot
keeps a drawn fallback. Empty on the asset today: Sky, Fire Sea, Lava Glow and Ember (drawn fallbacks).

**Edge Rock Model** is the imported FBX or prefab used around the full island rim. Its child meshes
provide rock variants, keeping their assigned materials. Models are sized with **Edge Rock Height**
and placed with overlapping footprints. An empty model slot keeps the sprite or generated-rock fallback.
The current model is `Assets/Art/Map/Edgeborder/source/Desert Rocks.fbx`; its themed materials live
in `Assets/Art/Map/Edgeborder/Materials/`.

## Animations: `Assets/Resources/FxLibrary.asset`

Slice each sprite sheet in the Sprite Editor, then drag the frames into the slot's **Frames** list.
Set **Fps** and **Loop** per slot.

| Folder (`Assets/Art/Animations/...`) | Slot |
| --- | --- |
| `Lava` | Lava |
| `Island` | Island Layers (back to front) + Island Layer Clips |
| `Spawn` | Spawn Fall (+ Spawn Fall Height) |
| `Death` | Death |
| `Aura/Corruption`, `Heal`, `Purify`, `Shield`, `Awakened` | Corruption Aura, Heal Aura, Purify Aura, Shield Aura, Awakened Aura |
| `Aura/Buff`, `Debuff`, `Soul` | Buff Effect, Debuff Effect, Soul Pick |
| `Cards/Radiance`, `Celeste`, `Crimson`, `Nocturne` | Card Elements 0-3 (same order) |
| `Sun`, `Moon` | Sun Animation, Moon Animation (+ Height each): played once on the Apostle who plays the card, over the drawn rays / darkness |
| `World` | World Clock (+ Height), Time Stop Color and Shadows, Time Stop Sound, Time Resume Sound |
| `MainMenuBackground` | Main Menu Background |
| `UI` | Button Press, Popup Open, Turn Banner |

The legendary card sounds are also on FxLibrary: **Sun Sound**, **Moon Sound** and **Emperor Sound**
(the World uses Time Stop and Time Resume). Their files are in `Assets/Audio/SFX/Cards`.
`Aura/summon`, `Aura/soulPick`, `Aura/deathAnimation` and every `Source/` folder hold source art only,
with no slot.

## Avatar forms: `Assets/Resources/AvatarSkin.asset`

Normal frames live in `Assets/Art/Avatar/` (`Idle`, `WalkUp/Down/Left/Right`, `AttackLeft/Right`,
`DamagedLeft/Right`). The `Corrupted/` subfolder supplies the 5-9 Corruption appearance;
`SevereCorrupted/` supplies the 10+ appearance. The severe folders are lower_snake_case (`attack_left`,
`attack_right`, `damaged_left`, `idle_left`, `idle_right`, `walk_up`, `walk_down`, `walk_left`,
`walk_right`) and the frames are `severe_<clip>_<nn>.png`. Assign frames in animation order to the
matching list: **Severe Idle Left/Right, Walk Up/Down/Left/Right, Attack Left/Right, Damaged
Left/Right**. Empty severe clips use the Corrupted frames, then the normal frames. Severe Damaged Right
is empty on purpose: Severe Damaged Left is mirrored. **Mirror Severe Idle Left** is on while the severe
idle-right art still has the grey hood (see `Docs/Features/avatar-severe-idle-right.md`).
Import each frame as a Single sprite with Point filtering and no compression. The current 32 x 64
severe frames use a custom pivot of `(0.5, 0.09375)` for Walk Up and Walk Down and `(0.5, 0.03125)`
for the other clips. This places the resting robe near the center of the seat disc and preserves the
vertical motion drawn into each clip.

The `Awakened/` subfolder (`Assets/Art/Avatar/Awakened/`, same lower_snake_case clip folders as the severe
ones) supplies the look shown while an Apostle is Awakened. Assign frames in animation order to **Awakened
Idle Left/Right, Walk Up/Down/Left/Right, Attack Left/Right, Damaged Left/Right**. It wins over the
Corruption looks, and any empty clip falls back to whatever the Apostle would show otherwise. If Awakened
Idle Right or Damaged Right is empty, the left frames are mirrored for it. See `Docs/Features/awakened-avatar.md`.

The skin also holds frame rates, height, tints and the HUD
portrait head anchors (baked by `AvatarHeadAnchorBaker`, with hand-set overrides).

## UI design: `Assets/Resources/UiSkin.asset`

| Folder | Slots |
| --- | --- |
| `Assets/Art/UI/MainMenu` | Menu Background, Menu Logo (Menu Frame art is also here) |
| `Assets/Art/UI/Buttons` | Menu Button (+ Pressed, Highlighted), Secondary Button (+ Highlighted, Pressed), Menu Back Button |
| `Assets/Art/UI/Panels` | Menu Panel, Menu Frame (the 9-slice border, menu only) |
| `Assets/Art/UI/MainMenu/Icons` | Menu Avatar Icon, Menu Collection Icon, Menu Settings Icon |
| `Assets/Art/UI/InGame` | Game Panel, Game Button, Game Button Pressed, Game Frame, Game Menu Icon, Game Help Icon, Game Banner, Game Chat Icon, Game Recenter Icon, Game Turn Queue Icon |
| `Assets/Art/UI/InGame` (phase banner) | Phase Medallion, Phase Ribbon, Phase Ribbon Tail |
| `Assets/Art/UI/HUD` | Apostle HUD Frame, Souls, Corruption, Heart, Soul / Corruption / Defense icons; Capacity Pip Lit / Spent / Frame; Vessel, Corruption and Souls bars (Back, Fill, Frame) |
| `Assets/Art/Sprites/UI/Portraits` | Apostle Portraits (6 seats: Crimson, Azure, Emerald, Gold, Violet, Ember) |
| none | Opponent name plate: Plate Frame, Plate Seat Diamond, Plate Pip |
| none | Quick chat Emotes (8) |
| `Assets/Art/UI/StudioIntro` | Unity Splash Logo, Studio Video, Studio Logo, Studio Background, Studio Seconds, Studio Fade Seconds |
| `Assets/Art/Credits` | Text in `Assets/Resources/Credits.txt` |

Empty on the asset today (the drawn fallback shows): Plate Frame, Plate Seat Diamond, Plate Pip,
Vessel / Corruption / Souls Fill, Game Button Pressed, Game Help Icon, Phase Medallion, Phase Ribbon,
Phase Ribbon Tail, Studio Video and all 8 Emotes. **Tint Fills** decides whether fill sprites keep their
own colours. When filled, Menu Panel, Menu Button and Menu Frame also stand in for the in-game panel,
button and frame.

## Cards: `Assets/Resources/CardArtLibrary.asset`

One entry per card (22 Arcana) with the flat **Front** (character art and border in one image, from
`Assets/Art/Sprites/Cards/Fronts`), the **Back** (`Assets/Art/Sprites/Cards`), four **Element medallions**
(Radiance, Celeste, Crimson, Nocturne) and the stat icons **Attack, Defense and Cap**. Flags: Front Is
Complete, Hide Plates Over Art, Show Name Over Art, Text Color Over Art. Import card fronts as Single
sprites: a Sprite Multiple import changes the sprite id and breaks the slot. The three stat icon slots
are empty (the fronts already carry them).

## Sound: `Assets/Resources/SoundLibrary.asset`

| Folder (`Assets/Audio/...`) | Slots |
| --- | --- |
| `Music` | Main Menu Music, Match Music, Result Music, Ascension Music (+ Extra Music list) |
| `SFX/Game` | Move, Spawn Land, Attack Hit, Hit Crunch, Shield Break, Heal, Purify, Soul Gained, Awaken, Death, Card Draw (+ Card Draw Variants, picked at random), Card Hover, Card Play, Buff, Debuff, Corrupt, Turn Start, Phase Start, Victory, Defeat |
| `SFX/UI` | Button Click, Button Hover, Popup Open, Popup Close, Not Allowed |
| `SFX/Cards` | Cards 0-21 (0 Fool ... 21 World), played instead of Card Play |

The music and every in-game and card sound play in the game. Files named `placeholder_*` are stand-ins:
drag a real file over the slot, or overwrite the placeholder file to keep the slot as it is.
The Emperor (4), Moon (18), Sun (19) and World (21) card entries are empty on purpose: those four
moments use the sounds on FxLibrary. Extra Music is empty. UI sounds are slots only.
Code: `GameAudio.PlaySfx(clip)` and `GameAudio.PlayMusic(clip)`; a null clip does nothing.

## Narrator: `Assets/Resources/NarratorLibrary.asset`

One line can hold several takes per voice: one plays at random. With Mixed, the default, it picks from
both voices. There is one folder per voice, with no spaces: `Assets/Audio/Narrator/Normal` and
`Assets/Audio/Narrator/Raspy`. Each holds the recordings by topic (`awakened`, `turn`, ...) and a
`legacy/` folder with the first, flat recordings that some lines still use. The files are `.ogg`, cut
from `.m4a` recordings, because Unity can't import `.m4a`. Lines, priorities and cooldowns:
`Docs/08-narrator-lines.csv` and `Narrator.cs`. The take list is `Docs/narrator-takes.csv`.
**SoulBind > Rebuild Narrator Library** fills the asset from the CSV, and
**SoulBind > Audio > Validate Narrator Library** checks the CSV against the asset.
Players choose Mixed, Normal, Raspy or Off in Settings. Moments: `MatchNarration.cs`.

## Studio opening billboard

Plays once per launch, after Unity's own splash, over the main menu (UI/StudioIntro.cs).
A video (.mp4, H.264) wins over the logo; the logo fades in and out over Studio Seconds.
Studio Fade Seconds controls each smooth fade (default 0.6 seconds). Videos fade in when playback
starts and fade out after their last frame. Only the logo/video fades; the background stays solid
until the fade finishes, then the main menu appears. Skipping fades from the artwork's current opacity.
A tap, click or key skips it. With both slots empty nothing shows.

## Android expansion files (not the billboard)

An OBB lets the Android build go over the store's size limit by moving assets out of the APK.
Turn it on in **Player Settings > Android > Publishing Settings > Split Application Binary**.
Google Play now expects an AAB for new apps; there the same setting produces Play Asset Delivery packs instead of an OBB.
