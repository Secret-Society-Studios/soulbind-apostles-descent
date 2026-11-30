# Features and decisions

One file per feature set. Each says what the feature does, which files hold it, what was decided
and why, and how to tune it. Update the file in the same commit as the code it describes.

The project-wide look rules (style, palette, fonts) are in [../ArtBible.md](../ArtBible.md) (approved 2026-11-28).
Art briefs for assets still to be drawn are in [../ArtBriefs/](../ArtBriefs/) (menu buttons: `menu-buttons.md`).

| Feature | File | Status |
|---|---|---|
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
