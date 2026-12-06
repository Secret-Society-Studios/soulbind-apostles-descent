# Features and decisions

One file per feature set. Each says what the feature does, which files hold it, what was decided
and why, and how to tune it. Update the file in the same commit as the code it describes.

The project-wide look rules (style, palette, fonts) are in [../ArtBible.md](../ArtBible.md) (approved 2026-11-28).
Art briefs for assets still to be drawn are in [../ArtBriefs/](../ArtBriefs/) (menu buttons: `menu-buttons.md`).

| Feature | File | Status |
|---|---|---|
| Tile move cost: first tap on a tile pulses the Capacity it will spend; tiles in reach are easier to see | [tile-move-cost.md](tile-move-cost.md) | Built 2026-12-01; not seen in game |
| Trial (DebugScene only): smoke under the Apostle instead of the disc, one preview for hover/hold/drag, smoke preview auras in the effect's tint | [debug-smoke-trial.md](debug-smoke-trial.md) | Built 2026-12-01; not seen in game |
| Special-card cutscene: letterbox, title card, camera close-up and hidden HUD around the Sun, Moon, Emperor and World moments, before the attack | [sun-moon-animations.md](sun-moon-animations.md) | Built 2026-12-01; not seen in game |
| Debug scene: a copy of the match scene with an F1 debug panel (give cards, stats, every animation, sounds) | [debug-scene.md](debug-scene.md) | Built 2026-12-01; not run yet |
| Card preview animation: the card's effect plays on your Apostle (preview form) while it is hovered or dragged | [card-preview-animation.md](card-preview-animation.md) | Built 2026-12-01; not seen in game |
| Show me on cards: a camera setting that brings your Apostle into view while you hover or grab a card | [show-me-on-cards.md](show-me-on-cards.md) | Built 2026-12-01; not seen in game |
| Sun and Moon animations: frame clips on FxLibrary, played on the Apostle like the World clock, over the drawn effect | [sun-moon-animations.md](sun-moon-animations.md) | Built 2026-12-01; art assigned; not seen in game |
| Awakened avatar form: a new frame set shown while an Apostle is Awakened (falls back per clip) | [awakened-avatar.md](awakened-avatar.md) | Built 2026-12-01; art assigned; not seen in game |
| Card handling sounds: real deal/draw/hover/play sounds, random draw variants (no repeats), no shuffle sound yet | [card-handling-sounds.md](card-handling-sounds.md) | Built 2026-12-01; not heard in game |
| Custom profile photo: upload tile in the portrait picker (NativeGallery on Android, Windows dialog), draft until Save, local-only in online rooms | [profile-portraits.md](profile-portraits.md) | Built 2026-12-01; compiles outside Unity; not seen in game |
| Playtest fixes: orange Soul tiles, End Turn shows the opponent's name, seat number removed and Souls on compact plates, outlines on bar numbers, Quit back on phones, ping label bottom-left and smaller | [playtest-fixes-2026-12-01.md](playtest-fixes-2026-12-01.md) | Built 2026-12-01; compiles outside Unity; not seen in game |
| Smarter floating plates: status icon chips, full/compact plates, overlap separation with leader lines, one-line Awakening objective (docked roster tried and reverted) | [smart-plates.md](smart-plates.md) | Built 2026-11-30; compiles outside Unity; not seen in game |
| Audit 3 Low fixes: Setup captions and 1-bot default, version-tagged online rooms, Game speed setting, switch toggles, touch hover/disabled look, gold End Turn hint (Core `TurnAdvice`), result-card columns, narrator folder merge and validator, severe-frame renames, asset docs refreshed | [audit-3-low-fixes.md](audit-3-low-fixes.md) | Built 2026-11-30; 599 tests pass; compiles outside Unity; not seen in game |
| HUD trims: starting-tile panel, hint line and setup line removed; 97 unused files deleted | [hud-trims.md](hud-trims.md) | Done 2026-11-30; compiles outside Unity; not seen in game |
| Audit 3 Medium fixes: tutorial-first offer, How to Play in menus, long-press inspect, timer pulse, idle online seat to bot, PopupKit, Reduce motion, contrast, safe-area helper, fallback font, tile/icon rebuilds, reference validator | [audit-3-medium-fixes.md](audit-3-medium-fixes.md) | Built 2026-11-30; compiles outside Unity; Editor steps pending; not tested in game |
| Pass & Play / hot-seat removed completely (bots always play the other seats) | [remove-pass-and-play.md](remove-pass-and-play.md) | Built 2026-11-30; compiles outside Unity; not tested in game |
| Audit 3 fixes (Critical + High): hints, timeout and bot-takeover banners, spawn-pick timeout, friendly online errors, import rules, HUD readability | [audit-3-fixes.md](audit-3-fixes.md) | Built 2026-11-30; compiles outside Unity; protocol 13; not tested in game |
| Code guide: architecture, APIs and design patterns (4 chapters + PDF) | [../Architecture/README.md](../Architecture/README.md) | Written 2026-11-30; class and member names checked against the code |
| Tutorial hints (arrow, ring, callout per step), action line, stuck nudge; coach card above the banners | [tutorial-hints.md](tutorial-hints.md) | Built 2026-11-30; compiles outside Unity; not seen in game |
| Match Setup popup on PLAY: bot count, difficulty (Easy/Normal/Hard), turn timer (30/45/60/off) | [match-setup.md](match-setup.md) | Built 2026-11-30; 594 tests pass outside Unity; not seen in game |
| HUD portrait shows the live board avatar | [hud-portrait-live-avatar.md](hud-portrait-live-avatar.md) | Confirmed in Play mode (2026-11-29) |
| HUD portrait status effects | [hud-portrait-effects.md](hud-portrait-effects.md) | Confirmed in Play mode (2026-11-29) |
| Severe idle-right art workaround (mirrors idle-left) | [avatar-severe-idle-right.md](avatar-severe-idle-right.md) | Workaround until the art is redrawn |
| Avatar seat colour tint (selective: grey full, painted light) | [avatar-seat-tint.md](avatar-seat-tint.md) | Confirmed in Play mode (2026-11-29) |
| Smarter bots: rush Awakening, avoid crowds, hunt the Awakened | [smarter-bots.md](smarter-bots.md) | Built 2026-11-29; 566 tests pass outside Unity; not played in game |
| Bot playbook: hit and run, one-card strikes, Awakening timing (reach exposure, Corruption budget, Soullock the leader tried and dropped) | [bot-playbook.md](bot-playbook.md) | Built 2026-11-30; 588 tests pass outside Unity; not played in game |
| Special tile spawn: Soul tiles away from Apostles, Heal/Purify near those who need them, fresh set each Phase | [special-tile-spawn.md](special-tile-spawn.md) | Built 2026-11-30; wired into Match; 589 tests pass outside Unity; not played in game |
| Result card for every match ending (Ascension, last standing, loss, no survivors) | [result-card.md](result-card.md) | Built 2026-11-30, not yet seen in game |
| Name plates restyled: Gilded reliquary (option A) | [nameplate-gilded.md](nameplate-gilded.md) | Built 2026-11-30, not yet seen in game |
| Playtest fixes: own-only action queue, shield outline, plates after death, plate layout, turn numbers under cards | [playtest-fixes-2026-11-29.md](playtest-fixes-2026-11-29.md) | Built 2026-11-29, not yet re-tested |
| Game audit 2 fixes: screen awake, pause resync, sign-in race, bot queue, menu text, Back key, seat badges, quit = loss | [audit-2-fixes.md](audit-2-fixes.md) | Built 2026-11-29, not yet tested in game |
| Phase start banner (Roman numeral medallion + "Capacity N" ribbon) | [phase-banner.md](phase-banner.md) | Built 2026-11-29, not yet tested in game |
| Narrator second recording: 54 new lines, rebuild tool, new triggers | [narrator-second-recording.md](narrator-second-recording.md) | Library rebuilt 2026-11-29 (276 takes, 83 lines new); needs a listen in play |
| Ascension music while an Apostle is Awakened and on the result screen | [ascension-music.md](ascension-music.md) | Built 2026-11-29, not yet tested in game |
| Shield number on the shield bar (no "+ N"); shield badge + blue glow on the expanded HUD's heart | [shield-on-bar.md](shield-on-bar.md) | Bar confirmed (2026-11-29); heart badge built 2026-11-29, not yet tested in game |
| Turn Queue icon (people + circular arrows) | [turn-queue-icon.md](turn-queue-icon.md) | Confirmed (2026-11-29) |
| Card art update (22 new fronts, 2600x3640) | [card-art-update.md](card-art-update.md) | Confirmed (2026-11-29); some cards need art fixes from the team |
| Queued cards join the attack (rule change) | [queue-joins-attack.md](queue-joins-attack.md) | Done, all 554 tests pass; needs a check in Play mode |
| Card rules matched to printed cards (Death below 10, High Priestess draws at turn end, new Hermit art) | [card-rule-fixes.md](card-rule-fixes.md) | Done, all 556 tests pass; needs a check in Play mode |
| Online menu polish (field band, Creating... lock, icon-only Avatar button, swatch tint bug) | [online-menu-polish.md](online-menu-polish.md) | Built, needs a check in Play mode |
| Discard pile peeks from the screen edge | [discard-pile-peek.md](discard-pile-peek.md) | Confirmed in Play mode (2026-11-29) |
| Play queue look (discard-style backdrop, no drop guide) | [play-queue-look.md](play-queue-look.md) | Confirmed in Play mode (2026-11-29) |
| Drop target cue while dragging (play queue only; discard pile no longer a target) | [drop-target-cue.md](drop-target-cue.md) | Confirmed in Play mode (2026-11-29) |
| Drag preview aura on your Apostle (replaced the drag animation) | [drag-card-aura.md](drag-card-aura.md) | Confirmed in Play mode (2026-11-29) |
| How to Play popup (6 tabbed picture pages) | [how-to-play.md](how-to-play.md) | Scenes from game art built, needs a check in Play mode |
| End Turn timer ink dissolve edge | [end-turn-ink-timer.md](end-turn-ink-timer.md) | Made clearer 2026-11-29, needs a check in Play mode |
| HUD art status line removed | [hud-art-status-line.md](hud-art-status-line.md) | Done |
| Strike button: totals only, chips above (earlier look) | [strike-button.md](strike-button.md) | Confirmed in Play mode (2026-11-29) |
| Discard pile viewer (grouped by element, Balatro-style) | [discard-viewer.md](discard-viewer.md) | Full-deck view built, needs a check in Play mode |
| Your HUD panel no longer blocks board taps | [hud-panel-click-area.md](hud-panel-click-area.md) | Done |
| Typography: two fonts, no serif leak on name plates | [typography.md](typography.md) | Done |
| Readable HUD text on phones (26 px minimum) | [readable-text.md](readable-text.md) | Built, needs a check on a phone |
| UI sounds and phone vibration | [ui-sounds-and-haptics.md](ui-sounds-and-haptics.md) | Sounds confirmed (2026-11-29); vibration still needs a phone check |
| Main menu motion (lava shimmer, embers, moon glow) | [main-menu-motion.md](main-menu-motion.md) | Confirmed in Play mode (2026-11-29) |
| Main menu PLAY button (Con mode built, then removed) | [menu-play-button.md](menu-play-button.md) | Confirmed in Play mode (2026-11-29) |
| Text outline helper (ember button labels) | [text-outline.md](text-outline.md) | Confirmed in Play mode (2026-11-29) |
| game-feel skill installed (juice playbook) | [game-feel-skill.md](game-feel-skill.md) | Installed |
| Strike impact pass (tiered shake, hit-stop, squash) | [strike-impact.md](strike-impact.md) | Made stronger 2026-11-29, needs a check in Play mode. Hit polish (white blink, crunch, slash, sparks) built, needs a check in Play mode |
| Pixel-art menu buttons and panel frame (team-drawn, 3x on the menu) | [menu-button-art.md](menu-button-art.md) | Team remake installed; v2 panel frame |
| HUD health ring: thickness, lighter red, dark outline | [hud-health-ring.md](hud-health-ring.md) | Thickness 8, lighter red + outline (2026-11-29), not yet tested in game |
| Pre-move (stage cards in the queue while an opponent plays, commit on Strike) | [pre-move.md](pre-move.md) | Works (2026-11-29); staged Capacity on the bar added, needs a check |
| Profile portraits (31 pictures, picker on the profile page) | [profile-portraits.md](profile-portraits.md) | Works (2026-11-29); now also on online room seats (needs a check); placeholder portraits |
| Health/Souls bar trail and damage pop | [bar-trail.md](bar-trail.md) | Built, needs a check in Play mode |
| Online latency (ping and frame-rate overlay, action timing, host 60 fps) | [online-latency.md](online-latency.md) | Measuring tools built (2026-11-29), not compiled or tested yet |
| Effect layering (rings under figures, hits under HP bars) | [effect-layering.md](effect-layering.md) | Built, needs a check in Play mode |
| Death executes after the hit (under 10 left), Hanged Man +5 shows in the attack | [death-and-hanged-man.md](death-and-hanged-man.md) | Built 2026-12-01, not compiled or tested yet |
