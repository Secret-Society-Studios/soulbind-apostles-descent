# Executive summary

**Scope.** The whole player experience and UX, the visual UI, and the game's assets (art, audio, fonts and
their import settings). It follows the two audits of 2026-11-29 in `Docs/Audits/`.

**How it was done.** Three parallel reviews read the code, the `.meta` import settings, the Resources
libraries and the docs. They also looked at the 2026-11-08 screenshot set in `UI-Exports/current`. A lead
reviewer then checked the headline claims against the files, corrected two of them (noted below) and wrote
this summary. **Nobody played the game for this audit**, and the screenshots are three weeks old. Anything
newer, such as the Match Setup popup, the tutorial hints and the result card, was judged from code. Each
finding gives its evidence, so it can be checked.

## Verdict

The game has strong bones. Feedback for actions is rich (Strike replay, banners, narrator, haptics). The
visual language is coherent, and most items from yesterday's audits are fixed in code: screen sleep, the
sign-in race, the Back key, quit counted as a loss, the staged-card banner, and a replayable tutorial. What
holds it back on its main platform, an Android phone, is three things:

1. **It is hard to touch and read on a phone.** Most buttons come out at 3 to 5 mm against a 7 mm target.
   Many labels are below the project's own readable minimum.
2. **The player is told the wrong thing, or nothing, at key moments.** The main hint still describes a
   control that was removed. Leaving counts as a loss with no warning. A timer running out, or a bot taking
   over a dropped player, happens silently.
3. **Audio and some images use far more memory than they need.** That is a crash risk on low-RAM phones.

## Scorecard

| Area | Score (1 to 5) | One line |
|---|---|---|
| Core loop and feedback | 4 | Rich, clear feedback for moves, cards and Strikes |
| Onboarding (setup, tutorial) | 3 | Hints and locked steps are good; small text, wrong hint line, gaps (Corruption, Phases) |
| Online experience | 2 | Raw errors, silent bot takeover, no AFK handling in spawn pick, late version check |
| Mobile ergonomics | 2 | Touch targets and text are too small for a 6.5" phone |
| Visual consistency (Art Bible) | 3.5 | Coherent look; about 130 colour literals bypass UiKit; mixed pixel scales |
| HUD in 4 to 6 player matches | 3 | Plates clip at the top; bottom-left lane is crowded |
| Accessibility | 3 | Colour-blind palette and reduce-flashing exist; colour-only seat meaning, no text scale, no reduce-motion |
| Asset memory and import | 2 | Narrator and music decompress to PCM; 43 MB of HUD icons; no Android overrides |
| Asset completeness | 3 | Core slots filled; 43 placeholder sounds, placeholder portraits, 3 broken references |

## Findings at a glance

| Report | Critical | High | Medium | Low | Total |
|---|---|---|---|---|---|
| Experience and UX (UX-) | 0 | 8 | 14 | 11 | 33 |
| Visual UI (UI-) | 1 | 6 | 11 | 12 | 30 |
| Assets (AS-) | 0 | 6 | 15 | 9 | 30 |
| **All** | **1** | **20** | **40** | **32** | **93** |

Lead-review corrections:
- **UI-08:** the first draft said the new Setup popup ignores Escape and Android Back. It doesn't: both
  close it (`MainMenuView.Portrait.cs`, `HandleBack`). The finding was cut down to "a stray tap outside
  loses the changes" (Low).
- **AS-01:** the first draft rated narrator audio Critical, assuming every clip loads with the library. The
  clips have `preloadAudioData: 0`, so each one decompresses when it is first played and then stays in
  memory. It is a growing, long-session cost, so it is now rated High.

## Fix first: the priority list

Ordered by player impact against effort. IDs point to the detailed findings in the following chapters.

| # | Fix | Why | IDs | Effort |
|---|---|---|---|---|
| 1 | Replace the main hint "Drag a card to the discard pile to play it" and the discard-pile placeholder text | It tells every new player to do something that no longer works | UX-01, UI-03 | S |
| 2 | Say "Leaving counts as a loss" in the leave box | It records a loss with no warning | UX-06 | S |
| 3 | Narrator and music audio: Force To Mono, Compressed In Memory (narrator) / Streaming (music), lower quality and sample rate | 100+ MB of audio RAM over a session; out-of-memory risk on phones | AS-01, AS-03, AS-17 | S to M |
| 4 | HUD icons: resize the sources to 256 px in place, or Max Size 128 to 256 | About 40 MB saved for icons drawn at 18 to 40 px | AS-02, AS-05 | S |
| 5 | One phone touch-target and text-size pass: buttons at least 74 design px on the menu canvas and about 111 units on the HUD; route literal font sizes through `Kit.Readable` | The game's main platform; currently 3 to 5 mm buttons and sub-minimum text | UI-01, UI-02, UI-03, UX-09, UX-10, UX-18 | M |
| 6 | Banners for silent events: "Time's up: cards played" and "Player X left, a bot takes over" | Players lose a turn or an opponent without knowing why | UX-05, UX-07 | S |
| 7 | Online spawn-pick timeout, AFK hand-off to a bot, friendly error messages, version check before joining | One idle or old-build player can stall or break a room | UX-02, UX-08, UX-15, UX-30 | M |
| 8 | Show the chosen difficulty and timer in the match (turn panel or menu) and on the result card; record difficulty in the profile | The Setup choices vanish after Start | UX-03, UX-21 | S to M |
| 9 | Give Pass & Play a route again: a mode switch in Match Setup | The mode exists but can't be reached | UX-04, UI-17 | S |
| 10 | Fix the top plates clipping and the time-stop wash-out | Readability in every 4+ player match and at every Awakening | UI-04, UI-06, UX-19 | M |
| 11 | Hygiene: gitignore `UI-Exports/`, `output/`, `tmp/` (183 MB); fix the 3 broken `CardArtLibrary` references; add Android texture overrides; remove unused fonts | Repo size, missing icons, build size | AS-25, AS-06, AS-04, AS-21 | S |
| 12 | Re-export the screenshot set, then playtest on a real phone | The 11-08 images predate the fonts, Setup, phase banner, result card and hints | UI-25 | S |

## Notes on today's new work

Three findings concern features added today, and should be fixed while that code is fresh:
- **The Match Setup popup:**
  - The touch targets are small (UX-09).
  - A stray tap outside loses the changes (UI-08).
  - There are no captions saying what Easy, Normal and Hard mean (UX-25).
  - The tutorial offer comes after it, giving two pop-ups in a row (UX-13, UI-30).
- **The tutorial card:** its text and buttons are below the readable minimum (UI-02, UX-10). "Leave
  tutorial" has no confirm and sits just under "Next" (UX-11).
- **The hints:** the callout can collide with the card or the screen edge (UI-16), and they use mouse
  words such as "click" and "right-click" on touch (UX-28).

## What needs a real playtest

These were judged from code or old images and need hands-on confirmation:
- the phone layout of Match Setup and the tutorial hints
- whether the 4.1 to 5.6 mm touch targets cause mis-taps
- whether the plates still clip after the readable-text pass
- the result card and phase banner in a real match
- narrator memory growth over a long session (Memory Profiler on device)
- the online drop, host-leave and version-mismatch paths

## Visual evidence (screenshots from 2026-11-08)

![Phone match HUD: opponent plates cut off at the top edge, the hint text runs over the draw pile, and the discard placeholder still says "Drag a card here to play it" (UI-03, UI-04, UX-01).](UI-Exports/current/phone/match-hud.png)

![Phone, time stop at Awakening: the screen washes near-white and the gold "YOU ARE AWAKENED" line loses its contrast (UI-06).](UI-Exports/current/phone/match-time-stop.png)

![Phone tutorial: small coach text and a tiny "Leave tutorial" button under Next. This predates today's action line and hints, but the sizes are unchanged in code (UI-02, UX-10, UX-11).](UI-Exports/current/phone/match-tutorial.png)

![Phone lobby: white avatar discs, small HOST and BOT chips and stepper arrows, and empty bars at both sides of the 16:9 frame (UI-18, UI-11, UI-01).](UI-Exports/current/phone/menu-lobby-offline-preview.png)

![Phone main menu: the buttons are close in weight, and the content sits in the 16:9 frame inside a 20:9 screen (UI-10, UI-11).](UI-Exports/current/phone/menu-main.png)
# SoulBind UX audit (2026-11-30)

Basis: code reading and the 2026-11-08 screenshots in `UI-Exports/current/{phone,desktop}`. Nobody played the game. The screenshots are 3 weeks old (the phone main menu still shows SINGLEPLAYER and v1.0.7), so only layout and sizes are taken from them; behaviour is taken from the code. Guesses are marked (guess) and listed again in section 6. Paths are under `C:\Users\hide\Documents\soulbind-apostles-descent\`; `S/` means `Assets/Scripts/`.

## 1. Summary

The core loop has good bones: a Strike replay, a pre-move queue, Back-key handling, screen-awake, quit-as-loss recovery, colour-blind and reduced-flashing settings, a shared sign-in task. Most items from audit 2 are fixed in code.

The biggest problems are in the newest work and in what the player is told:

- **Wrong instruction (UX-01).** The permanent hint line, and the empty discard pile, still say "Drag a card to the discard pile to play it". The discard pile stopped being a drop target on 2026-11-28.
- **Match Setup choices are invisible after Start (UX-03).** Difficulty appears nowhere in the match, on the result card or in the profile. Pass & Play has no route from the main menu any more (UX-04).
- **Silent surprises.** A timer expiry auto-Strikes with no banner (UX-05). Leaving a match records a loss but the confirm box does not say so (UX-06). A dropped online player is replaced by a bot without telling the others (UX-07). Online spawn pick has no timeout (UX-02).
- **Online errors (UX-08).** Raw exception text is shown, and there is no offline check.
- **Small touch targets and text** in the new Setup popup and the tutorial card (UX-09, UX-10).

## 2. Scorecard

| Area | Score | Reason |
|---|---|---|
| 1 First launch | 3 | Intro and greeting are sequenced correctly; the first PLAY defaults to a 4-seat match |
| 2 Match Setup | 3 | Clear, saved, Back closes it; small targets, no difficulty captions, no length hint |
| 3 Tutorial offer | 3 | Appears after Start; Skip is permanent; Cancel has no visible button |
| 4 Tutorial | 3 | Good hints and locked actions; no leave confirm, small text, little on Corruption and Phases |
| 5 Spawn selection | 3 | Clear banner; no timeout online; bottom tiles hidden on phone (old screenshot) |
| 6 Turn loop | 3 | Rich, but the main hint is wrong and phone card text is tiny |
| 7 Feedback | 4 | Strong visual, audio and haptic feedback; silent paths (timer expiry, bot takeover) |
| 8 Turn timer | 3 | Readout and tick sounds; expiry auto-resolves cards and Strike with no banner |
| 9 Bot difficulty | 2 | Exists, but never shown and not tracked in the profile |
| 10 Phase changes | 4 | Banner and direction choice (not seen in game) |
| 11 Corruption / Awakening | 4 | Banners, narrator, objective label |
| 12 Match end / result card | 3 | Rich card (not seen in game); Play Again cannot change the setup |
| 13 Back to menu | 3 | Works; loss recorded silently |
| 14 Online | 2 | Raw errors, silent bot takeover, no AFK handling, no reconnect, version checked late |
| 15 Settings | 4 | Good coverage; jargon labels, no text size or game speed |
| 16 Help | 3 | Six animated pages; no entry from the main menu |
| 17 Quitting mid-match | 3 | Confirm and Back exist; no loss warning |
| Accessibility | 3 | Colour-blind palette, seat badges, reduce flashing; no text scale; timer cue is mostly audio |
| Mobile ergonomics | 3 | Safe-area code exists; some targets look under 7 mm (estimate) |

## 3. Findings (ordered by severity)

No Critical finding: I did not verify any permanent dead end.

### High

**UX-01  The main hint and the empty discard pile tell players to do something that no longer works**
- Severity: High. Effort: S.
- Evidence: `S/Managers/MatchController.cs:2204` returns "Drag a card to the discard pile to play it, or onto a marked enemy to attack." `S/Editor/MatchHudBuilder.cs:256` gives the empty pile "Discard pile / Drag a card here to play it". `Docs/Features/drop-target-cue.md` (top note) says the discard pile is no longer a drop target, and a card dropped anywhere except the queue or a marked enemy returns to the hand. Screenshots `phone/match-hud.png`, `phone/match-menu.png` show both strings. The Play Queue panel says something else ("Play a card, or drag one onto an enemy") and the tutorial says "onto the play queue".
- Player impact: every new player reads this line every turn. Following it fails with no explanation.
- Fix: "Drag a card onto the play queue, or onto a marked enemy to attack." Pile text: "Discard pile" only.

**UX-02  Online: an idle player in the spawn pick blocks the match for everyone**
- Severity: High. Effort: S.
- Evidence: `S/Core/TurnTimer.cs` `GetTurnKey` returns `NoTurn` while nobody acts (comment: "picking tiles"); the draft code in `MatchController.cs` (around 1556-1565) only auto-picks for bots. I found no timeout or kick.
- Player impact: one idle or backgrounded phone holds up 1 to 5 others at the start; the only choice is to leave.
- Fix: a 30 s draft timer that auto-picks a random edge tile (`_draft.ChooseRandomTile`, the call bots use), with a countdown on the pick banner.

**UX-03  Match Setup choices cannot be seen after Start (difficulty especially)**
- Severity: High. Effort: S for the display, M for profile separation.
- Evidence: `MatchSettings.Difficulty` is read only at `MatchController.cs:1852`; grep of `S/UI` found no reader. `PlayerProfile.RecordMatch(won, ascended, cardUses, combos)` has no difficulty parameter.
- Player impact: after a loss you cannot tell which level you played; Easy wins count the same as Hard wins in win rate and streaks.
- Fix: show "Hard · 3 bots · 45 s" on the pause menu and result card. Decide how the profile treats Easy.

**UX-04  Pass & Play has no route from the main menu**
- Severity: High (a mode the player cannot reach). Effort: S.
- Evidence: `S/UI/MainMenuView.cs` `BuildMain` adds PLAY, Multiplayer, Tutorial, Quit. `ShowScreen(Screen.Singleplayer)` is never called, so the screen holding "Pass & Play" (`MainMenuView.Screens.cs:117`) is unreachable. `Docs/Features/match-setup.md` says so too.
- Player impact: hot-seat play cannot be started. The code is dead weight.
- Fix: product decision: add a mode choice to Match Setup, or remove the mode and its code.

**UX-05  Turn timer expiry auto-resolves queued cards and a pending Strike, with no banner**
- Severity: High. Effort: S for the banner, M to change the rule.
- Evidence: `MatchController.UpdateTurnTimer` (`MatchController.cs:1779-1804`) sends `EndTurn`. `Match.EndTurn` (`S/Core/Match.cs:957-976`) resolves queued cards and, when Engaged, calls `ResolveStrike`. The expiry only reaches `Debug.Log` ("ran out of time"); I found no banner.
- Player impact: a slow player gets an attack they had not committed to, with its Soul and Corruption results, and no on-screen reason.
- Fix: a "Time's up" banner at minimum. Optionally cancel the pending attack instead of striking (Core change, needs a test).

**UX-06  Leaving a match records a loss, but the confirm box does not say so**
- Severity: High (a surprise that changes saved progress). Effort: S.
- Evidence: `S/UI/MatchOverlay.cs:351-358` text: "This match will end and you will go back to the main menu." / "You will leave the online match and go back to the main menu." `MatchController.Profile.cs:129` `RecordAbandon` records the loss; `MainMenuView.Start` also records a swiped-away match on next launch (`PlayerProfile.RecoverAbandonedMatch`). Tutorial, Pass & Play and finished matches are exempt.
- Player impact: a mis-tap, a phone call or an accidental swipe costs win rate and streak with no warning.
- Fix: add "This counts as a loss." when `MatchCountsForProfile` is true. Consider no loss in the first 2 rounds.

**UX-07  Online: a player who drops is replaced by a bot with no message to anyone**
- Severity: High. Effort: S on the host's own screen; M for clients (protocol bump).
- Evidence: `S/Managers/NetworkMatch.cs:602` calls `controller.ReleaseSeat(seat)`, which only logs (`MatchController.cs:680-687`). I found no banner or chat line for it. The dropped player gets only "Lost the connection to the host." (`OnlineSession.cs:789`) and cannot rejoin.
- Player impact: the remaining humans see an opponent suddenly play like a bot and are not told why.
- Fix: banner "{Name} left. A bot plays their seat." For clients, send it through a snapshot field or an existing chat id (raise `BuildInfo.ProtocolVersion` if the format changes).

**UX-08  Online errors show raw exception text; there is no "no network" state**
- Severity: High. Effort: S.
- Evidence: `S/Managers/OnlineSession.cs:304, 328, 351, 379` return "Couldn't create a room: " / "Couldn't join: " / "Couldn't load the rooms: " + `e.Message`. No `Application.internetReachability` check anywhere in `S/` (grep). `phone/menu-online.png` shows only "Not connected yet".
- Player impact: no signal, a full room, a wrong code or a version problem all appear as whatever the Unity services exception says.
- Fix: map known exceptions to short advice ("Check your internet connection", "That room is full", "No room has that code"), keep the raw text in the log, and check reachability before sign-in.

### Medium

**UX-09  Match Setup touch targets look small on a phone (estimate)**
- Severity: Medium. Effort: S.
- Evidence: `MainMenuView.Setup.cs:149` difficulty buttons 116x48 design px; timer buttons 78x48 and "No timer" 106x48 (line 163); stepper arrows 44x44 (`MainMenuView.cs:313-317`). The frame is drawn about 1.5x on a 1920x1080 canvas. Rough physical size on a 6.5 inch phone is 4 to 5 mm (guess from screen height, not measured). Common guidance is 7 to 9 mm.
- Player impact: mis-taps between 30s/45s/60s; the stepper is easy to double-tap.
- Fix: rows 64 design px high, stepper 56, or five chips (1 to 5) for bots.

**UX-10  Tutorial card text and buttons are below the project's readable minimum**
- Severity: Medium. Effort: S.
- Evidence: `S/UI/TutorialGuide.cs` `Build`: title 22, text 17, action 17, Next 15, Leave 13, none wrapped in `Kit.Readable`. `UiKit.MinText` is 17.5 on phones. `phone/match-tutorial.png` shows the card also covers the top opponents' row.
- Player impact: the tutorial is the densest text on screen and is read by a new player on a phone.
- Fix: wrap sizes in `Kit.Readable(...)`, make the card taller, keep it clear of the opponents' row.

**UX-11  "Leave tutorial" has no confirm and sits 10 px under "Next"**
- Severity: Medium. Effort: S.
- Evidence: `TutorialGuide.cs:226-227` (Leave button under Next, 36 high, 10 px gap); `Leave()` at line 393 calls `SceneManager.LoadScene(0)`. Progress is not saved, so the next offer starts from step 1.
- Player impact: a thumb slip loses the tutorial progress.
- Fix: ask first, or move Leave away from Next.

**UX-12  The tutorial offer has a hidden Cancel and a permanent Skip**
- Severity: Medium. Effort: S.
- Evidence: `MainMenuView.cs:477-506` has Skip and Play Tutorial only; Cancel is tap-outside or Back (`CancelTutorial`, line 199). `SkipTutorial` calls `TutorialProgress.MarkDone()` (line 194), so the offer never returns. The menu Tutorial button does remain.
- Player impact: a player who taps Skip meaning "later" is not asked again, and nothing says the Tutorial button exists.
- Fix: text "You can replay it any time from the main menu"; rename Skip to "Not now"; add a visible way back.

**UX-13  The tutorial offer comes after Match Setup**
- Severity: Medium. Effort: S.
- Evidence: `MainMenuView.Setup.cs:48-58`: PLAY opens Match Setup, Start saves, and only then (first time) the offer opens.
- Player impact: a brand-new player picks bots, difficulty and timer before learning there is a tutorial; if they take it, those choices are unused.
- Fix: offer the tutorial first on the first PLAY, then Match Setup.

**UX-14  The tutorial does not cover Corruption, Phase direction or the timer**
- Severity: Medium. Effort: S for a pointer to Help, M for new steps.
- Evidence: the `Steps` array in `TutorialGuide.cs:63-141` ends with Ascension; Corruption appears only in `DoneText`. The scripted 2-player match has no Phase rotation within the steps. (The old screenshot text about "30 to 45 seconds" has since been rewritten in the code.)
- Player impact (guess): the first real match shows Phase direction choice and Corruption with no earlier exposure.
- Fix: at the end, point at the "?" button ("Corruption, Phases and tiles are in How to Play").

**UX-15  Online: idle players are never handed to a bot**
- Severity: Medium. Effort: S.
- Evidence: `UpdateTurnTimer` ends the turn each time; I found no strike counter or kick. Online timers are 30/40/60 and cannot be off (`MatchSettings.SetOnline`).
- Player impact: an AFK online player adds 30 to 60 s to every round for everyone. Matches are already 32 to 39 rounds at 4 to 6 players (audit 2, 2.1).
- Fix: after 2 consecutive timeouts call `ReleaseSeat` and show a banner.

**UX-16  Host leaving ends the match for everyone, with a generic message**
- Severity: Medium. Effort: S for the wording.
- Evidence: `OnlineSession.OnNetworkStopped` (`OnlineSession.cs:782-800`): "The online room was closed." or "Lost the connection to the host." No host migration. A backgrounded host stalls everyone; clients see "Waiting for the host..." after 5 s (`Docs/Features/audit-2-fixes.md`).
- Player impact: one host phone call ends a 6-player game.
- Fix: distinguish "the host left" from "the connection dropped". Host migration is not recommended (dedicated server is the real fix, see `Docs/TechPlan.md`).

**UX-17  The phone hint line is small and under the draw pile; both piles are placeholders**
- Severity: Medium. Effort: S.
- Evidence: `phone/match-hud.png`, bottom-left: a small italic grey hint line over lava, with the draw pile drawn on top of its right end. Both piles are flat yellow boxes with tiny text (`MatchHudBuilder.cs:256`); also in `phone/match-spawn-selection.png`.
- Player impact: the line that explains the next action is the hardest to read. (3 weeks old: the readable-text pass may have changed the size. Needs a phone check.)
- Fix: `Kit.Readable(16)`, a dark backing strip, move it clear of the pile; real pile art.

**UX-18  Card text in the phone hand is unreadable, and touch has no obvious inspect gesture**
- Severity: Medium. Effort: M.
- Evidence: `phone/match-hud.png`: five fanned, overlapping cards with illegible rules text. The large preview (`desktop/match-card-preview.png`) is hover based (`TableHandsView`). I did not find a long-press path (guess: may exist).
- Player impact: a player cannot read what a card does before playing it.
- Fix: long-press or tap-once-to-inspect showing the large card and the "cannot play because..." reason. Teach it in the tutorial.

**UX-19  Top opponent panels are clipped in the phone screenshot**
- Severity: Medium. Effort: S.
- Evidence: `phone/match-hud.png`: "Apostle 1", "Apostle 4" are cut at the top edge and the HP reads "/50"; the left "Apostle 3" panel is cut too.
- Player impact: opponents' Vessel is hard to read at a glance. (Old screenshot; `S/UI/SafeHud.cs` exists. Verify on a device.)
- Fix: check the row against the safe area and the reserved top band.

**UX-20  No How to Play on the main menu or the in-match Menu**
- Severity: Medium. Effort: S.
- Evidence: `BuildMain` (`MainMenuView.cs:254-270`) has no Help entry. The in-match Menu has Resume, Settings, Leave Match only (`phone/match-menu.png`); Help opens from the "?" button next to Chat.
- Player impact: rules cannot be read before a match; a bare "?" is easy to miss.
- Fix: add "How to Play" to both (reuse `HelpPopup`).

**UX-21  Play Again cannot change the setup and may misbehave after the tutorial**
- Severity: Medium. Effort: S.
- Evidence: `MatchOverlay.cs:608-620` `PlayAgain` reloads the scene with the same static `MatchSettings`. The result card shows Play Again, View Board, Main Menu (`phone/match-results-layout-preview.png`, a preview). I did not find where Play Again is hidden for the tutorial (guess: it reloads the tutorial).
- Player impact: moving up from Easy needs a trip to the menu; after the tutorial, Play Again may repeat it.
- Fix: show the setup line (UX-03); for the tutorial, replace Play Again with "Play vs Bots".

**UX-22  The timer's last-seconds cue is mostly audio; vibration is on by default**
- Severity: Medium. Effort: S.
- Evidence: `GameAudio.PlayCountdown` (`GameAudio.cs:216`) plays notes in the last 5 s; `MatchNarration.cs:29,90` narrates the last 10 s. The visual cue is the "40s" readout (`phone/match-hud.png`) and the End Turn ink dissolve (`Docs/Features/end-turn-ink-timer.md`: "needs a check in Play mode"). `Haptics.Enabled` defaults to on; `Pulse(25)` once per turn, `Pulse(40)` when your piece is hit; none for the timer.
- Player impact: with sound off, the warning is easy to miss.
- Fix: pulse the readout red under 10 s, add a haptic tick at 5 s.

### Low

**UX-23  Settings labels use jargon; a testing aid is shown to everyone**
- Severity: Low. Effort: S.
- Evidence: `S/UI/SettingsPanel.cs:213` shows `BoardView.ColorVision.ToString()` ("Protanopia", "Deuteranopia", "Tritanopia"). "Connection stats" is commented as "a testing aid" (line 228).
- Fix: "Red-weak (protanopia)" and so on; hide Connection stats outside online or debug.

**UX-24  The first PLAY defaults to a 4-seat match**
- Severity: Low. Effort: S.
- Evidence: `MainMenuView.Setup.cs:19` `DefaultBots = 3`; audit 2 measured 32 rounds at 4 players vs 21.5 at 2. No length hint in the popup.
- Fix: default to 1 bot on the first launch; add a rough length caption (measure first).

**UX-25  Match Setup has no difficulty captions**
- Severity: Low. Effort: S.
- Evidence: bare Easy/Normal/Hard buttons (`MainMenuView.Setup.cs:143-151`); Normal is a per-turn coin flip between two bots and untested against people (`match-setup.md`).
- Fix: a one-line caption that changes with the pick.

**UX-26  The popup's primary button says "Start", the lobby says "Start Match"**
- Severity: Low. Effort: S.
- Evidence: `MainMenuView.Setup.cs:169`.
- Fix: "Start Match".

**UX-27  `TurnTimerView` and `ComboTracker` exist but are not created**
- Severity: Low. Effort: S.
- Evidence: `Docs/Architecture/03-ui-and-views.md` 5.1 and section 12. The "40s" readout in the screenshot is a different widget; check which widget shows the timer and that it turns red at the end.
- Fix: remove the dead classes or wire them up.

**UX-28  Hints use mouse language on touch**
- Severity: Low. Effort: S.
- Evidence: `MatchController.cs:2196-2199` "click their portrait or piece. Right-click to cancel."; "Click a marked Apostle"; spawn banner "Click a highlighted tile" (`phone/match-spawn-selection.png`).
- Fix: choose wording with `Application.isMobilePlatform` ("Tap", "Press Cancel").

**UX-29  Bottom spawn tiles are hidden by the hand and piles on phone (old screenshot)**
- Severity: Low. Effort: M.
- Evidence: `phone/match-spawn-selection.png`, bottom edge tiles under the draw and discard piles and off screen.
- Fix: hide the hand during the pick or shift the camera. Check `KeepBoardClearOfHud` first.

**UX-30  Version mismatch is found only after joining, readying and loading the match scene**
- Severity: Low. Effort: M.
- Evidence: the check runs in `ClientReadyRpc` (`Docs/Architecture/02-runtime-and-online.md` 4.8). The room list shows only name and players (`MainMenuView.Online.cs` `ShowRooms`). Builds are sideloaded, so old APKs are likely.
- Player impact: an old build waits through the lobby before being refused.
- Fix: publish the protocol version as a session property and refuse in `JoinAsync` with "Get the latest APK".

**UX-31  No game-speed control for bots or animation**
- Severity: Low. Effort: S.
- Evidence: `botActionDelay` and `botTurnStartDelay` are 0.6 s (`MatchController.cs:52-54`), serialized only. `MotionStyle.Speed` is not in `SettingsPanel`. With 5 bots over 38 rounds the wait is large (guess at about 10 s per round).
- Fix: a "Game speed" choice scaling bot delays and `MotionStyle.Speed`.

**UX-32  A full room and a wrong code give the same generic failure (guess)**
- Severity: Low. Effort: S.
- Evidence: `OnlineSession.cs:325-328, 348-351` fold every failure into "Couldn't join: " + message. `JoinListedRoom` resets the list refresh "the room may be full or gone now" (`MainMenuView.Online.cs:160`).
- Fix: part of UX-08. The room list already hides full rooms (`FindRoomsAsync`), so this mostly affects code joins.

**UX-33  The Quit button on Android**
- Severity: Low. Effort: S.
- Evidence: `MainMenuView.cs:264, 212`. Back already asks "Quit SoulBind?"; a Quit button on a phone main menu is unusual but harmless (guess: not a store problem).
- Fix: optional: hide on mobile.

## 4. Status of audit 2 items

| Item | Status | Evidence |
|---|---|---|
| 1.1 Screen sleep / app pause online | Fixed for sleep and client resync; a backgrounded host still freezes everyone | `MatchController.cs:433` (NeverSleep), `:402` (restore); `NetworkMatch.cs:197` |
| 1.2 Sign-in race | Fixed | `OnlineSession.cs:670-681` shared `_signIn` task |
| 1.3 13 features unchecked | Still open, count not reduced: the Features README has many new rows marked "not seen in game" | `Docs/Features/README.md` |
| 2.1 to 2.7 Game design | Out of scope here; 2.6 (bot queueing) fixed per `audit-2-fixes.md`; 2.1, 2.2, 2.3 left by decision | `audit-2-fixes.md` |
| 3.1 Small menu text | Partly fixed (`Kit.Readable`); still open in the tutorial card (UX-10) and Setup targets (UX-09) | `TutorialGuide.cs` |
| 3.2 Android Back on menu | Fixed | `MainMenuView.Portrait.cs:272-278` |
| 3.3 Turn Queue on/off state | Fixed per code comment; not seen in game | `TurnQueueView.cs:181` |
| 3.4 Colour-only seats | Fixed (seat badges on plates and your panel); not seen in game | `ApostleHudArt.cs:161,259`; `NamePlates.cs` |
| 4.1 Quit is not a loss | Fixed, but the warning is missing (new UX-06) | `MatchController.Profile.cs:129-142` |
| 4.2 Staged cards carry-over | Fixed (banner "N cards staged") | `MatchOverlay.cs:266-269` |
| 4.3 Replayable tutorial | Fixed (main-menu Tutorial button) | `MainMenuView.cs:263` |

## 5. Quick wins (S effort, high value)

1. UX-01: fix the "drag to the discard pile" hint and the pile placeholder text.
2. UX-06: add "This counts as a loss" to the Leave confirm.
3. UX-08: plain error messages and a reachability check.
4. UX-02: spawn-pick timeout with an auto-pick.
5. UX-05: a "Time's up" banner.
6. UX-07: "X left, a bot plays" banner (host first).
7. UX-03: show "Hard · 3 bots · 45 s" in the menu and on the result card.
8. UX-10, UX-11: readable sizes and a confirm on Leave tutorial.
9. UX-12, UX-13: reorder and reword the tutorial offer.
10. UX-20: How to Play on the main menu and the in-match Menu.

## 6. Needs a real playtest to confirm

- UX-01: what a drop outside the queue looks like, and that the card returns.
- UX-09: real size of the Setup targets on a 6 to 6.7 inch phone; mis-taps.
- UX-17, UX-19, UX-29: whether the old-screenshot problems (hint line, clipped opponent panels, hidden spawn tiles) survive the readable-text pass and safe-area code.
- UX-18: whether touch has a long-press or tap-to-inspect preview and whether players find it.
- UX-05, UX-22: what a timer expiry looks like with no banner, and whether the End Turn dissolve and ticks are enough with sound off.
- UX-21: what Play Again does after the tutorial.
- UX-14: whether a first-time player copes with Phase direction and Corruption after the tutorial.
- UX-24, UX-31: match length and waiting time against 3 and 5 bots on the default settings.
- Normal difficulty (per-turn coin flip): does it feel like a middle level to people? Only clean finishes were tested.
- Studio intro, narrator greeting and menu music order; whether Back during the intro is swallowed.
- Online: a full room, a wrong code, an old-version join, no network, a player dropping mid-match, the host backgrounding.
- Result card for every ending: `result-card.md` says "not yet seen in game".
- Phase banner, narrator second recording, ascension music: all "not tested in game" in the Features README.
# UI audit (visual), 2026-11-30

Assumptions for physical sizes: a typical 6.5" 20:9 phone, 2400x1080 px, about 5.93" x 2.67", about 405 ppi, about 2.53 px per dp. 1 screen px = 0.063 mm. 44 dp = 111 px = 7.0 mm; 48 dp = 121 px = 7.6 mm.
- Menu: the 1280x720 design frame is scaled by min(2400/1280, 1080/720) = 1.5, so 1 design px = 1.5 screen px = 0.094 mm. A 44 dp target needs about 74 design px. The frame is effectively 1920x1080, with about 240 px bars each side showing only the backdrop.
- Match HUD: the canvas is 1920x1080 reference with Expand, so 1 HUD unit is about 1 screen px at 1080 high. A 44 dp target is about 111 HUD units.
- The screenshots (2026-11-08) are stale for typography. They show a Montserrat/Inter-style sans, while the code today loads Silkscreen (UiKit.LoadFonts) and Playfair Display SC for button labels. Font statements below come from code, not from the PNGs. The screenshots also predate the Match Setup popup, phase banner, result card, turn queue icon and the hint layer.

## 1. Summary

The visual language is coherent: near-black panels, antique gold, one button family, a shared UiKit. The readable-text pass fixed the HUD art and plates. Biggest remaining problems:
1. Touch targets. Almost every menu and in-match button is 3 to 5 mm on a 6.5" phone, against a 7 mm (44 dp) target. The new Match Setup popup and the tutorial coach card follow the same pattern.
2. Text below the readable minimum: tutorial card, queue panel, discard-pile placeholder, turn strip, chat title.
3. Colour discipline: about 130 `new Color(` and 77 `Color32` literals sit outside UiKit, against the Art Bible rule.
4. The match HUD is crowded for 4 to 6 players: plates clip at the top of the screen in the screenshots, and safe-area handling is patchy.
5. No reduce-motion switch, and the time-stop effect washes the screen near-white.
6. Seat identity is colour-led in the turn strip and on plates.

## 2. Scorecard

| Area | Score | Reason |
|---|---|---|
| Art Bible conformance (fonts, palette) | 3.5 | Fonts correct in code. About 130 colour literals bypass UiKit (BoardView 15, GothicTheme 12, ApostlePanelView 8, TableHandsView 8). |
| Typography / legibility | 3 | MinText is 17.5 design px (= 26 screen px on phone). Many literals bypass it: TutorialGuide 13/15/17, ChatView 13, TurnTimerView 13/14. |
| Layout and spacing | 3.5 | Clean 1280x720 layouts. HUD crowded and clipped in 4-player screenshots. |
| Safe area / aspect | 3 | Safe area read in 6 places, each its own way. Menu frame is 16:9 inside 20:9. |
| Touch targets | 2 | Menu buttons 48-56 design px = 4.5-5.3 mm. Tutorial buttons about 2.5-3 mm. |
| Visual hierarchy / button styles | 3.5 | Setup popup good (Primary Start, picked = gold). Main menu is flat: Singleplayer and Quit look alike. |
| HUD readability in 6-player | 3 | Plates, icons and a turn strip exist, but overlap and clip. |
| Colour-only meaning | 2.5 | Seat colours, ping good/poor, red/green HP and capacity, no shape or number backup in several places. |
| Pixel-art crispness | 3.5 | Point filter in skin. Menu uses integer 3x; match HUD uses several non-integer scales (1.1, 1.15, 1.2, width/228). |
| Popup consistency | 3 | Scrim shared, but title sizes and close behaviour differ. |
| Motion | 3.5 | Plenty of juice, a speed multiplier and a shake slider. No reduce-motion toggle; very bright time-stop. |

## 3. Findings (ordered by severity)

### Critical

**UI-01 Touch targets far below 44 dp on the main phone target**
- Severity: Critical. Effort: M.
- Evidence: `Assets/Scripts/UI/MainMenuView.Setup.cs:120-150` (choice buttons 48 high, Start/Cancel 56); `MainMenuView.cs:310-317` (`BuildStepper` 44x44); `MainMenuView.cs:324-326` (back button 52); `TutorialGuide.cs:27-28,225-227` (Next 44, Leave 36, times PhoneScale 1.1); screenshots `UI-Exports/current/phone/match-tutorial.png`, `phone/menu-lobby-offline-preview.png`.
- Wrong: at 1.5 px per design px, 48 = 72 px = 4.5 mm (about 28 dp). Steppers 44 = 4.1 mm (26 dp). Back 52 = 4.9 mm. Tutorial Next 44 x 1.1 = 48 px = 3.0 mm; Leave tutorial 36 x 1.1 = 40 px = 2.5 mm (16 dp). The lobby arrows in the Match panel are smaller still. Mis-taps are likely, worst in the tutorial.
- Fix: add a minimum size in `Kit.Button` (about 76 design px tall in the menu frame, 111 HUD px in the match), or pad the hit area with an invisible Graphic so the art stays. Setup popup: rows to 76 px and panel to about 560 tall (still fits 720).

### High

**UI-02 Tutorial coach card text and buttons are under the readable minimum**
- Severity: High. Effort: M.
- Evidence: `TutorialGuide.cs:213-227` (title 22, body 17, action 17, Next 15, Leave 13, none via `Readable`), PhoneScale 1.1 at line 29; `phone/match-tutorial.png`.
- Wrong: in the 1920 HUD canvas the body is 17 x 1.1 = 18.7 px (project rule: 26 px on phones) and "Leave tutorial" is about 14 px. This is the text new players most need to read. The card (`Top=20`, 880x150) also sits over the top opponent plates in the screenshot.
- Fix: body and action 26+ px, buttons 26 px, title 30; card about 190 tall; dock it away from the plate lane. Use a HUD-side readable helper.

**UI-03 Match HUD secondary text is tiny (queue panel, discard placeholder, hint, turn strip, chat)**
- Severity: High. Effort: M.
- Evidence: `phone/match-hud.png` ("0 cards - 0 Capacity", "RAD 0/2" chips, discard placeholder text about 10-12 px, italic hint bottom-left); `TurnTimerView.cs:110,123` (13/14); `ChatView.cs:124` (13); `MatchOverlay.cs:851` version label at 45% white.
- Wrong: the readable pass (2026-11-28) covered only HUD art and plates. These labels are about 10-16 effective px (about 1 mm). The discard pile is a flat tan rectangle with micro text and no art. The hint text runs across the deck pile.
- Fix: apply the 26 px phone floor to gameplay-critical labels; draw an outline/icon for the pile; shorten the hint and move it clear of the deck.

**UI-04 Opponent plates clip at the top edge and overlap the turn strip**
- Severity: High. Effort: M.
- Evidence: `phone/match-hud.png`, `phone/match-results-layout-preview.png` (Apostle 1 / 4 plates cut at y=0, names sliced, Apostle 3 plate half off the left edge), `phone/match-time-stop.png` (a plate under the banner and the Round/Phase box).
- Wrong: plates are anchored to pieces, so pieces near the board edge push plates off-screen, and the turn strip, banner and plates share the same zone.
- Fix: clamp plates inside the safe area on all four sides (`NamePlates.cs:193` reads safeArea; verify top and bottom) and flip them below the piece near the top; reserve a top lane for the strip. Screenshots are 3 weeks old, so re-verify.

**UI-05 Colour-only seat identity and status**
- Severity: High. Effort: M.
- Evidence: `phone/match-hud.png` (turn strip portraits differ mostly by border colour blue/red/yellow/green); `UiKit.cs:99-101` (ping good green vs poor red); the green capacity label; previous audit item 3.4 not fixed.
- Wrong: red, green and yellow merge for deuteranopia. HP red vs capacity green is also colour-only.
- Fix: seat number or glyph (1-6) on the plate, the piece base and the strip; text/icon for ping quality; a distinct shape on each seat's base ring.

**UI-06 Time-stop flash washes the screen and kills text contrast**
- Severity: High. Effort: S-M.
- Evidence: `phone/match-time-stop.png`: near-white/grey field, gold "YOU ARE AWAKENED / Reach the gold Ascension tile to win!" at roughly 1.4:1 against it, faint green CAPACITY label.
- Wrong: unreadable exactly when it carries an instruction. A bright full-screen change is also a photosensitivity risk (guess: depends on the real speed in `TimeStopEffect`).
- Fix: dark plate behind banner text; cap the brightness and avoid fast alternation; respect a reduce-motion setting.

**UI-07 Colour literals bypass UiKit, against the Art Bible**
- Severity: High. Effort: M.
- Evidence: `grep "new Color(" Assets/Scripts/UI/*.cs` gives 130 hits outside `UiKit.cs` (11 inside) plus 77 `Color32` outside it. Examples: `ActionBar.cs:49,128`, `TableHandsView.cs:89,106,108,139,218,626,1250,1300`, `MatchHud.cs:188` (Purify purple), `TutorialGuide.cs:48`, `PlayQueue.cs:349,354,399`.
- Wrong: CLAUDE.md and the Art Bible say new colours go in UiKit. Many are FX tints (acceptable), but the chrome ones (trays, plates, chips, glows) are a family of slightly different near-blacks (0.04,0.04,0.07 / 0.07,0.06,0.05 / 0.08,0.06,0.10) next to `Kit.Panel` 1C1B19.
- Fix: add tokens (TrayDark, ChipBg, GlowTurn, GlowDefense, Purify, Warn) and sweep chrome first; leave particle colours.

### Medium

**UI-08 Match Setup popup: a stray tap outside discards choices**
- Severity: Low. Effort: S.
- Evidence: `MainMenuView.Setup.cs` (the outside Button calls `CancelSetup`; choices are saved only in `StartSetup`). Escape and Android Back do close it (`MainMenuView.Portrait.cs` `HandleBack`, verified in review).
- Wrong: a stray tap outside the panel closes it and loses the changes made since it opened.
- Fix: save choices as they change (or keep them in memory until the menu closes).

**UI-09 Match Setup popup layout details (from coordinates)**
- Severity: Medium. Effort: S.
- Evidence: `MainMenuView.Setup.cs`: panel 640x450 at (320,135); rows at y 96 / 196 / 276; buttons 48 high; Cancel/Start 56 high at y 364; stepper at x 448 with 44 px parts.
- Wrong:
  - The stepper's right edge is x 592; the choice rows end at x 600. An 8 px misalignment.
  - Row gaps are uneven (100 then 80).
  - "No timer" is in a 106 px button at 17.5 px; it may be tight in Playfair (guess).
  - The title is Silkscreen 30; other popups use different title sizes.
  - Positive: selected = Primary gold fill plus gold-bright text, not colour-only; Start is clearly primary; muted caption about 7.5:1 on the panel.
- Fix: align the stepper to end at x 600; equalise gaps; share a `Kit.PopupTitle`.

**UI-10 Main menu hierarchy is flat**
- Severity: Medium. Effort: S.
- Evidence: `phone/menu-main.png`: Singleplayer, Multiplayer, Tutorial, Collections/Avatar, Settings and Quit all use the same dark bar; only caps and size differ.
- Wrong: no obvious primary action; Quit has the same weight as Singleplayer. Stale screenshot, so check the current build.
- Fix: Singleplayer Primary (gold), Quit Ghost.

**UI-11 Menu frame is 16:9 inside a 20:9 screen**
- Severity: Medium. Effort: M.
- Evidence: `UiKit.cs:205-224` (`FitToParent` uses the min scale); `phone/menu-lobby-offline-preview.png` (content spans x 270-1730 of 2000, about 13% dead each side).
- Wrong: the notch is avoided by accident, not by design. Corner furniture (back, profile chip, version) floats well inside the screen edge, and the wide screen is under-used.
- Fix: anchor corner furniture to safe-area edges; keep central content in the frame.

**UI-12 Safe area handled differently in each view**
- Severity: Medium. Effort: M.
- Evidence: `MainMenuView.cs:119-121` (right/bottom only), `MatchHud.cs:170,356`, `NamePlates.cs:193`, `PhaseRotationView.cs:288`, `DiscardPileView.cs:388`, `NetStatsView.cs:43`. No safeArea reads in `TutorialGuide.cs`, `ChatView.cs`, `MatchOverlay.cs`.
- Wrong: no shared helper, some views handle one side only, others none. The right-hand Apostle panel and End Turn sit about 40 px from the edge in `phone/match-hud.png`.
- Fix: one cached `Kit.SafeInsets` and a SafeArea root rect for HUD and popups.

**UI-13 Low-contrast quiet borders and some text colours**
- Severity: Medium. Effort: S.
- Evidence: `UiKit.cs:82-95`. Estimated WCAG ratios (my calculation from the hex values): Text F5EBD8 on Panel 1C1B19 about 15:1; Gold DBB261 about 9:1; Muted B8AA92 about 7.5:1; GoldLine 8A6D3B about 3.6:1; Line 46413A about 1.7:1; Corruption purple 8C4DB3 about 3.1:1.
- Wrong: unselected Secondary buttons rely on the `Line` border (fails 3:1 for control boundaries). Corruption text is marginal. Muted captions straight on the cloud backdrop (`phone/menu-singleplayer.png`) are about 3:1 (guess).
- Fix: put a panel or darker scrim under loose captions; raise `Line` to about 6B645A; lighten Corruption text.

**UI-14 Popup behaviour is inconsistent**
- Severity: Medium. Effort: M.
- Evidence: Setup uses `Kit.Scrim` 0.7 and tap-outside cancel; Help (`phone/match-help-cards.png`) has Back, Close and Next in one row; `phone/match-leave-confirmation.png` and `match-eliminated-dialog.png` are small boxes with other title sizes.
- Wrong: at least three title sizes and styles; Close vs Cancel vs none; Escape works only in some.
- Fix: one `Kit.Popup(title, size, closeBehavior)` builder with a shared scrim, title style and Escape.

**UI-15 No reduce-motion setting**
- Severity: Medium. Effort: M.
- Evidence: `MotionStyle.cs` has only Speed and shake strength. `TutorialHints.cs:30-40,136-138,299-343` (arrow bob 14 px at 4.2 Hz, ring pulse, nudge loops forever when idle); `MenuBackdrop` drift; `TableEffects`, `HitFx`.
- Wrong: idle loops and flashes cannot be turned off.
- Fix: a Reduce motion toggle in `SettingsPanel` that stops loops, drift and flashes and caps shake.

**UI-16 Tutorial hint arrow and callout can collide with the coach card and edges**
- Severity: Medium. Effort: S-M.
- Evidence: `TutorialHints.cs:320-363` (flip logic uses magic numbers `yMax - 430`, `xMax - 420`; `EdgeMargin` 12; the callout is clamped in X only); callout text 22 (not tied to Readable); `Unit = 7` pixel size.
- Wrong: for targets near the top the callout can land under the coach card (card spans y 20-170) and is not clamped in Y. The arrow art uses a 7 px unit, a different pixel grid from the menu (3x) and plates (guess).
- Fix: clamp Y and avoid the card rect; sort the hint layer correctly; use the HUD's pixel unit.

**UI-17 Two sources of "how many players" in Singleplayer**
- Severity: Medium. Effort: S.
- Evidence: `MainMenuView.Screens.cs:109-123` (old Apostles stepper, Play vs Bots, captions 13-14 via Readable) versus the new `MainMenuView.Setup.cs` (bots stepper); `phone/menu-singleplayer.png` (stale).
- Wrong: duplicate controls and a screen not retuned for the new popup.
- Fix: keep one flow.

**UI-18 Lobby seat cards: white avatar discs, tiny chips and arrows**
- Severity: Medium. Effort: S.
- Evidence: `phone/menu-lobby-offline-preview.png`: white filled circles, HOST/BOT chips about 12 px, stepper arrows about 36 design px, "3 bots fill the open / seats" wrapping, big empty gap above START MATCH.
- Wrong: the white disc is a harsh outlier (may be a preview artifact; fallback missing); chips and arrows are below minimum.
- Fix: seat-colour disc with the seat number as fallback; enlarge chips; fix wrapping.

**UI-19 Mixed pixel densities and non-integer scaling**
- Severity: Medium. Effort: M.
- Evidence: `UiKit.cs:305` `MenuPixelScale = 3`; HUD art scaled by `width/228` (`Docs/Features/readable-text.md`); PhoneScale 1.1 / 1.15 / 1.2; `MenuBackdrop.cs:146` bilinear (intentional blur).
- Wrong: the HUD frames and Silkscreen text are drawn at several non-integer scales, so pixel widths vary and edges can shimmer. Even the menu 1.5 frame scale gives 4.5 screen px per art pixel.
- Fix: snap UI scale to 0.5 steps and PixelArtFit to integers; unify PhoneScale (UI-20).

### Low

**UI-20 Three "phone scale" constants** - `TutorialGuide.cs:29` 1.1, `TutorialHints.cs:40` 1.15, `NamePlates.PhoneScale` 1.2. Unequal sizes across HUD pieces. Fix: one `UiKit.PhoneScale`. Effort: S.

**UI-21 Version string tiny and faint** - `MatchOverlay.cs:851` (white 45%); `phone/menu-main.png` bottom-right "v1.0.7" at about 13 px. It is the main support info for sideloaders. Fix: Muted colour at readable size. Effort: S.

**UI-22 Settings toggles and sliders** - `phone/menu-settings.png`: "Match chat: on" looks like a button, not a switch; slider thumbs about 40 design px. Fix: switch style; larger thumb and hit area. Effort: S-M.

**UI-23 Turn Queue button has no on/off state** - carried from the previous audit (3.3); not re-verified in code today. Effort: S.

**UI-24 Generic hover/pressed/disabled tints** - `UiKit.cs:484-500` (highlight 1.12, pressed 0.8, disabled 0.6 alpha 0.5). Sticky highlight on touch; disabled looks only slightly dimmer. Fix: no hover on touch; clear disabled look. Effort: S.

**UI-25 Stale font files and stale exports** - `typography.md`: `Inter-*.ttf` and `Montserrat-*.ttf` ship in Resources but are unused, and the exports still show Montserrat. Re-export screenshots before using them as a reference; remove unused fonts. Effort: S.

**UI-26 End Turn has the same weight as Chat and Menu** - `phone/match-help-cards.png`, `phone/match-time-stop.png`: flat dark bar at the lower right. Fix: gold when nothing useful is left to do. Effort: S.

**UI-27 Bottom-left lane crowded** - `phone/match-hud.png`: the italic hint overlaps the deck pile; the discard placeholder sits close to the right panel. Effort: S.

**UI-28 Result card preview table is loose** - `phone/match-results-layout-preview.png`: names and status columns are centred, not aligned, and the dialog sits over clipped plates. The result card was redone in 1.0.11 (`MatchOverlay.ResultCard.cs`), so re-export before judging. Effort: S.

**UI-29 Setup popup frame is a drawn box** - `MainMenuView.Setup.cs` uses `Kit.Box(... Kit.Panel, Kit.GoldLine, 14f)` while the Settings panel in the screenshots uses the beveled menu frame art. Fix: apply `Kit.UseFrame`. Effort: S.

**UI-30 Setup then tutorial offer is two modals in a row** - `MainMenuView.Setup.cs` `StartSetup` shows the tutorial popup after Setup the first time. Fix: say so on Setup, or fold the offer into it. Effort: S.

## 4. Best and worst screens

Best:
- `UI-Exports/current/phone/menu-settings.png` (clean panel, consistent rows)
- `UI-Exports/current/phone/match-help-cards.png` (clear tabs, colour-coded content)
- `UI-Exports/current/phone/menu-main.png` (clear logo, centred column)
- `UI-Exports/current/phone/match-hud.png`, lower strip only (capacity bar, hand, own panel)

Worst:
- `UI-Exports/current/phone/match-time-stop.png` (washed out, unreadable banner)
- `UI-Exports/current/phone/match-tutorial.png` (small coach text, tiny Leave, card over plates)
- `UI-Exports/current/phone/menu-lobby-offline-preview.png` (white discs, tiny chips and arrows)
- `UI-Exports/current/phone/match-results-layout-preview.png` (clipped plates behind the dialog, loose table)

## 5. Six screenshots that best illustrate the top findings

1. `UI-Exports/current/phone/match-tutorial.png` - UI-02 and UI-01: tiny coach text, tiny "Leave tutorial" and NEXT, card over the top plates.
2. `UI-Exports/current/phone/match-hud.png` - UI-03 and UI-04: clipped Apostle 1/3/4 plates at the top edge, tiny queue panel and discard placeholder, hint text over the deck.
3. `UI-Exports/current/phone/match-time-stop.png` - UI-06: washed-out screen, gold banner with almost no contrast.
4. `UI-Exports/current/phone/menu-lobby-offline-preview.png` - UI-18 and UI-01: white avatar discs, tiny HOST/BOT chips and stepper arrows, dead bars at both sides.
5. `UI-Exports/current/phone/menu-main.png` - UI-10 and UI-11: every button has the same weight; content boxed in the 16:9 frame.
6. `UI-Exports/current/phone/menu-singleplayer.png` - UI-17 and UI-13: the old Apostles stepper that the new Setup popup duplicates; muted captions over the clouds.
# SoulBind asset audit (read-only, 2026-11-30)

Scope: `Assets/` textures, audio, fonts, Resources libraries and `.meta` import settings. Numbers come from scripts in the audit scratchpad folder (`tex.py`, `an.py`, `slots.py`, `aud.py`) that read PNG/WAV/OGG headers and `.meta`/`.asset` YAML. Memory figures are estimates (RGBA32 = 4 B/px; compressed = about 1 B/px, +33% with mipmaps). Unused-asset results are a GUID-grep heuristic, because `Resources.Load` by name exists. Confirm on a device with the Memory Profiler.

Prior audit: `Docs/Audits/2026-11-29-asset-audit.pdf` (read via pdftotext; the Read tool's PDF mode needs poppler, which is missing here).

## 1. Summary

| Measure | Value |
|---|---|
| Textures | 380 (379 PNG + 1 JPG), 98.7 MB on disk |
| Audio clips | 440 (389 OGG, 51 WAV, 0 M4A), 51.5 MB on disk |
| Narrator clips | 389 files, 17.1 MB, 1136 s. NarratorLibrary references 299 of them |
| Estimated texture memory if all loaded | about 270 MB (106 MB of it uncompressed) |
| Estimated audio PCM if all loaded | narrator about 160 MB (278 explicit `loadType 0` stereo 48 kHz clips) + about 26 MB (111 stub-meta mono clips, computed from duration) ; music about 33 MB |
| Card art | 23 files at 2600x3640. As RGBA32 that is 37.9 MB each, 871 MB total (1.16 GB with mips). Imported at Max Size 1024 and compressed: about 1.0 MB each, 22 MB total |
| Placeholder sounds | 43 files named `placeholder_*` (23 cards, 18 game, 2 music) |
| Unreferenced files (heuristic) | 158 total, 111 outside Resources (22.4 MB) |
| Untracked junk at repo root | `UI-Exports/` 150 MB, `output/` 30 MB, `tmp/` 3.1 MB, none gitignored |

Changes since the 29 Nov audit:
- Card fronts: source art went from 1462x2048 to 2600x3640 and Max Size dropped 2048 to 1024. The old 85 MB card cost is now about 22 MB.
- Narrator: previously about 160 audio clips in total. Now 389, with 278 stereo 48 kHz clips in `normal 1/` and `raspy 1/`. This is the new biggest memory risk.
- Not fixed: HUD icons (defense/souls still 3200 px at 2048 uncompressed), music load types, Android overrides (0 textures have one), rock normal maps unused, element icons 9900 px, placeholders (43 now vs 42), `menu-bg.png`/`menu_button.png`/`menu_panel.png` unused.
- Changed: the 15 rock diffuse textures are now used by `Materials/Rock_*_SoulBind.mat`.

## 2. Scorecard

| Area | Score | Reason |
|---|---|---|
| Slot coverage | 3 | Core slots filled. 3 broken GUIDs, 12 named empty UiSkin slots plus 8 emotes, 4 empty card-sound slots, 43 placeholder sounds |
| Texture import settings | 2 | 0 Android overrides, 11 textures without an Android block, big uncompressed HUD/menu art, 22 cards Sprite Multiple with 1 sprite |
| Memory and size | 2 | Narrator PCM and HUD icons dominate. Card art is under control |
| Audio | 1 | Every clip with an importer block decompresses on load, 278 stereo narrator clips, no per-type settings, 152 stub metas |
| Fonts | 3 | Right families, but built at runtime with no fallback; 5 unused ttf shipped |
| Unused and orphan assets | 3 | 111 unreferenced files outside Resources, 3 junk folders at repo root |
| Art Bible consistency | 3 | Placeholder portraits, severe idle-right workaround, mixed filters |

## 3. Findings (ordered by severity)

### AS-01 Narrator audio decompresses to stereo 48 kHz PCM and builds up in memory
- Severity: High. Effort: M
- Review note: `preloadAudioData: 0` is set on these clips, so they are **not** all decompressed when the library loads. Each clip decompresses the first time it plays and then stays in RAM, so memory grows over a session toward the figure below. It is a worst case for long sessions, not a figure at load. That is why the severity was lowered from Critical to High.
- Evidence: `Assets/Resources/NarratorLibrary.asset` holds 299 clip references (all GUIDs resolve). The 278 clips in `Assets/Audio/Narrator/normal 1/` and `raspy 1/` are 2-channel 48 kHz, `loadType: 0` (Decompress On Load), `forceToMono: 0`, `preloadAudioData: 0`. Their PCM is about 160.5 MB (duration x 48000 x 2 ch x 2 B). The 111 stub-meta clips in `Normal/` and `Raspy/` (mono 44.1 kHz, defaults) add about 26.5 MB by the same maths. Disk size is only 17.1 MB.
- Impact: the library is a Resources asset, so its clip references load together (heuristic: I did not read `Narrator.cs` for lazy loading). On a phone this is 100+ MB of audio RAM for speech that plays one line at a time. Likely out-of-memory kills on low-RAM Android.
- Fix: set narrator clips to Force To Mono, Load Type Compressed In Memory (or Streaming), Vorbis quality 0.4 to 0.5, 22.05 or 32 kHz. Apply via an AssetPostprocessor or a one-off Editor menu on the folder. Consider loading only the chosen voice (Normal or Raspy) via separate libraries.

### AS-02 HUD icons are still huge and uncompressed
- Severity: High. Effort: S
- Evidence: `Assets/Art/UI/HUD/defense_icon.png` and `souls_icon.png` are 3200x3200, imported at 2048, `textureCompression: 0`: 16.8 MB each. `corruption_icon.png` and `vessel_heart_icon.png` are 1072x1072 uncompressed: 4.6 MB each. HUD folder total about 43.3 MB. This was finding 1 in the previous audit and is unchanged.
- Impact: 43 MB of RAM for icons drawn at roughly 18 to 40 px.
- Fix: Max Size 128 or 256, keep Point filter. Better, resize the sources to 256 and overwrite in place (keeps GUIDs). Saves about 40 MB.

### AS-03 Music clips decompress into RAM
- Severity: High. Effort: S
- Evidence: `Audio/Music/main-menu-bgm.wav` (110 s stereo, 19.4 MB file), `ascension-music.wav` (54 s, 9.5 MB), `ingame-battle.wav` (15 s, 2.7 MB) all have `loadType: 0`, Vorbis, `forceToMono: 0`. PCM about 31.6 MB. All four music slots sit on `SoundLibrary`, so they load together.
- Impact: about 32 MB resident the whole session, plus a load hitch when the library loads. Unchanged from the previous audit.
- Fix: Load Type Streaming for the menu and ascension tracks, Compressed In Memory for the 15 s loop. Convert the WAV sources to OGG to shrink the repo by about 25 MB.

### AS-04 Zero Android texture overrides; 11 textures have no Android block
- Severity: High. Effort: M
- Evidence: all 369 textures that have an Android block show `overridden: 0`. Missing block: `Assets/Art/Icon/*` (3), `Assets/Art/Models/Board Piece/boardgame_bits_texture.png`, 6 files in `Assets/Art/Sprites/UI/Portraits/`, `Assets/Resources/ArcanaEffects.png`. 301 of 380 textures are uncompressed (`textureCompression: 0`), about 106 MB of RAM.
- Impact: the main platform relies on defaults. Large art is not capped for phones.
- Fix: add an Android override (ASTC 6x6, Max Size per group) for cards, HUD, menu background, tiles, rocks and portraits. Keep Point/uncompressed only for sprites at 64 px or smaller.

### AS-05 Menu background and other large UI art are uncompressed
- Severity: High. Effort: S
- Evidence: `UI/MainMenu/menu_background.png` 1664x936, uncompressed, 6.2 MB. `UI/MainMenu/menu_logo.png` 1370x454 uncompressed, 2.5 MB. `Resources/TurnIcons/*.png` (6 files): 1254x1254 sources, Max Size 256, uncompressed, bilinear (downscaled 4.9x). `Map/island_board.png` 619x619 uncompressed 1.5 MB.
- Impact: about 12 MB uncompressed for art that is blurred or small.
- Fix: compress the menu background (MenuBackdrop blurs it, so artifacts will not show). Shrink TurnIcons sources to 256 in place.

### AS-17 No audio clip has a per-type configuration
- Severity: High. Effort: S
- Evidence: all 286 clips with importer blocks are `loadType 0`, `forceToMono 0`, `compressionFormat 1`, quality 1.0, `platformSettingOverrides: {}`. 159 clips are mono, 281 stereo. Sample rates: 278 at 48 kHz, 121 at 44.1 kHz, 41 at 22.05 kHz. The 5 UI sounds use `compressionFormat 0` (PCM), fine for 0.6 s total.
- Impact: quality 100 Vorbis is big and slow to decode, and everything is decompressed.
- Fix: music Streaming at quality 60 to 70; narrator Compressed In Memory, mono, quality 40 to 50; short SFX Decompress On Load, mono.

### AS-06 Three broken GUID references in CardArtLibrary
- Severity: Medium. Effort: S
- Evidence: `Assets/Resources/CardArtLibrary.asset`: `attackIcon` -> `66bbca666a4409f468f64092bb53a2a3`, `defenseIcon` -> `129bfe7246df08d45ba767b1a40a4633`, `capIcon` -> `c871e10c25f160b49b878758b24cb9aa`. None exists in any `.meta` under `Assets/`. They are read by `CardView.cs` (`artLibrary.AttackIcon`). `frontIsComplete: 1` and `hidePlatesOverArt: 1` likely make them unused today.
- Impact: null sprites, so the badge icons silently fall back, with no warning.
- Fix: clear the three slots or re-assign them. Add an Editor validator that logs missing references on build.

### AS-07 Rock normal maps are shipped but unused
- Severity: Medium. Effort: S
- Evidence: the 15 `Assets/Art/Map/Edgeborder/textures/Rock_*_pbr_pbr_normal.png` files are not referenced by any material or asset (GUID grep). 1.0 to 1.6 MB each on disk. They are Sprite (Multiple, 1 sprite), bilinear.
- Impact: repo and import time. They are only in the APK if referenced, so little build cost.
- Fix: delete them, or set Texture Type Normal map and wire them into `Materials/Rock_*_SoulBind.mat`.

### AS-08 Rock diffuse textures imported as Sprite (Multiple), no mipmaps, 2048 px
- Severity: Medium. Effort: S
- Evidence: 15 `Rock_*_diffuse.png` are `textureType: 8` (Sprite), `spriteMode: 2`, `enableMipMap: 0`, 2048x2048, Max Size 2048, compressed. 4.2 MB RAM each, about 63 MB for 15. They back real materials (`Rock_1_SoulBind.mat` references the GUID).
- Impact: 3D textures without mips shimmer at distance. 15 x 4.2 MB is heavy for 24 small rocks on a phone.
- Fix: Texture Type Default, mipmaps on, Max Size 512 or 1024 on Android. Drops RAM to about 5 to 16 MB.

### AS-09 Possible pixel art not on Point filter
- Severity: Medium. Effort: S
- Evidence: `filterMode` is Bilinear on `Assets/Art/Tilesets/*` (3), `Sprites/Elements/*` (4), `UI/InGame` (5), `UI/MainMenu/Icons` (3) and `menu_logo`, `Resources/TurnIcons` (6), `Resources/ProfilePortraits/card_*` (22), `Sprites/UI/Portraits` (6). Cards are trilinear (19) or bilinear (3), which suits painted card art. Totals: 272 Point, 88 Bilinear, 20 Trilinear.
- Impact: soft edges on any true pixel art, against `Docs/ArtBible.md` ("crisp pixel art"). CLAUDE.md allows Bilinear for a logo shown below its source size.
- Fix: review each group. Pixel-art tiles and portraits should be Point. Keep Bilinear for downscaled painted art (elements, turn icons).

### AS-10 Cards and many sprites are Sprite Multiple with a single sprite
- Severity: Medium. Effort: S
- Evidence: 81 textures are `spriteMode: 2`. `Sprites/Cards/Fronts/*.png` (22) have 1 sprite each with a generated fileID (`CardArtLibrary` stores values like `8354008295193314498`), while `card_back.png` is Single. Same pattern in Elements (4), Portraits (6), Tilesets (3), Icons (3), `island_board.png`, `menu-bg.png`, `Board Piece`, and the 30 rock textures. Real multi-sprite strips: auras (6, 3 to 11 sprites), `death.png` (19), `clock.png` (16), `rock_formation.png` (9).
- Impact: CLAUDE.md says skin slots expect Single (`fileID: 21300000`). Re-slicing or re-importing can change the ID and break the slot (this likely caused AS-06).
- Fix: switch the 1-sprite files to Single and re-assign slots in one pass. Add an Editor check.

### AS-11 Card art sources are 2600x3640
- Severity: Medium. Effort: M
- Evidence: 23 files, 21.6 MB on disk. At RGBA32: 37.86 MB each, 870.8 MB total. Current Max Size 1024 compressed gives 731x1024, about 1.0 MB each (22.2 MB). Three cards (`judgement`, `the_lovers`, `the_magician`) are bilinear without mipmaps; the other 19 and the back are trilinear with mipmaps.
- Impact: safe today. One wrong setting (uncompressed, or no cap) would cost 870 MB. The hand shows cards at most about 280 px tall, so 1024 is generous.
- Fix: make the three odd cards match. Consider Max Size 768 on Android. Keep the 2600x3640 masters outside `Assets/`.

### AS-12 Oversized sources: element icons, tiles, studio logo
- Severity: Medium. Effort: S
- Evidence: `Sprites/Elements/{radiance,celeste,crimson,nocturne}_icon.png` are 9900x9900 (1.9 MB each), imported at 256. `Tilesets/soul_tile.png` 3200x3200 (4.2 MB RAM), `heal_tile.png`/`purify_tile.png` 1072x1072 (1.1 MB each). `UI/StudioIntro/studio_logo.png` 2160x2160 (4.2 MB RAM).
- Impact: slow imports, repo weight, and 10+ MB of RAM for small art.
- Fix: resize sources to 512 in place (overwrite, keep GUIDs). Cap tiles at 512.

### AS-16 Stub .meta files for 152 audio clips
- Severity: Medium. Effort: S
- Evidence: 152 audio metas contain only `fileFormatVersion` and `guid` (no `AudioImporter` block): `Narrator/Normal` (47), `Narrator/Raspy` (64), `SFX/Cards` (23), `SFX/Game` (18). They are committed.
- Impact: Unity fills defaults on first import (Decompress On Load, quality 100). Settings are invisible in the repo and drift per machine.
- Fix: re-import these folders, commit the generated metas, then apply AS-01 and AS-17 settings.

### AS-18 43 placeholder sounds still in the game
- Severity: Medium. Effort: M
- Evidence: 23 in `Audio/SFX/Cards`, 18 in `Audio/SFX/Game`, `placeholder_result.wav` (resultMusic slot) and `placeholder_main_menu.wav` (unreferenced). The previous audit counted 42. FxLibrary's 5 sound slots (sun, moon, emperor, time stop, time resume) also use placeholders.
- Impact: card, game and result sounds are stand-ins, tracked in `Docs/AssetSlots.md`.
- Fix: replace before release. Delete `placeholder_main_menu.wav`.

### AS-19 Empty slots across libraries
- Severity: Medium. Effort: M
- Evidence: see the empty-slot table. UiSkin has 12 empty named slots plus 8 empty emote entries, MapSkin 4, SoundLibrary 4 card entries plus an empty `extraMusic` list, AvatarSkin 1 (`severeDamagedRight`, intentionally mirrored).
- Impact: drawn fallbacks, so no crash, but HUD fill bars, phase banner pieces and emotes stay plain. `phaseMedallion`, `phaseRibbon`, `phaseRibbonTail` relate to the in-progress `PhaseBanner.cs` change.
- Fix: list as art to-dos.

### AS-20 Fonts are built at runtime with no fallback
- Severity: Medium. Effort: M
- Evidence: `UiKit.LoadFonts` calls `TMP_FontAsset.CreateFontAsset(Resources.Load<Font>("Fonts/Silkscreen-Regular"))`. `Kit.Inter`, `InterBold`, `InterSemiBold`, `Display` and `DisplayHeavy` all resolve to Silkscreen Regular or Bold. `ButtonFont` is Playfair Display SC Bold (matches the Art Bible). No static font assets, and `TMP Settings.asset` has `m_fallbackFontAssets: []`.
- Impact: first-use glyph rasterization hitches on Android, and glyphs missing from Silkscreen (accents, Cyrillic, CJK in player names or chat) show as boxes. The `Inter` names are misleading.
- Fix: pre-generate font assets in the editor with a fallback font. Rename the properties later.

### AS-22 Unreferenced files outside Resources
- Severity: Medium. Effort: S
- Evidence (GUID grep, heuristic): 111 files, 22.4 MB. 15 rock normals, 90 narrator clips in the flat `Narrator/Normal` and `Narrator/Raspy` folders that no library entry uses, `UI/MainMenu/menu-bg.png`, `menu_button.png`, `menu_panel.png`, `placeholder_main_menu.wav`, and 2 files under `Avatar/SevereCorrupted/10+corr_damaged-left`.
- Impact: repo and import time. A few could be loaded by name (no name matches found in `Assets/Scripts`).
- Fix: delete after confirming, and record them in `Docs/RemovedAssets.json`.

### AS-25 UI-Exports, output and tmp are untracked and not gitignored
- Severity: Medium. Effort: S
- Evidence: `git check-ignore` prints nothing for them and `git ls-files` lists 0 files. `UI-Exports/` 150 MB (`SoulBind-current-UI.zip` 72 MB, `current/` 72 MB, `border-fix/` 6.5 MB), `output/` 30 MB (`pdf/` 25 MB, `button-states/` 5.5 MB), `tmp/` 3.1 MB.
- Impact: one `git add .` commits about 180 MB into a public repo.
- Fix: add them to `.gitignore` or move them outside the repo.

### AS-26 Profile portraits are still placeholders
- Severity: Medium. Effort: M
- Evidence: `Docs/Features/profile-portraits.md` line 52: "The 31 portraits are placeholders". `Resources/ProfilePortraits/` holds 31 PNGs at 256x256 (9 `apostle*`, 22 `card_*`), uncompressed, 0.3 MB each. The `apostle*` files are Point filtered, the `card_*` files bilinear. A separate `Sprites/UI/Portraits` set (6 files, 520x620) is bilinear with no Android block.
- Impact: mixed filters and pixel densities, plus two portrait sets. The Art Bible expects crisp pixel art.
- Fix: replace with the official art at one pixel density and Point filter.

### AS-27 Severe idle-right art still has the grey hood
- Severity: Medium. Effort: M
- Evidence: `Docs/Features/avatar-severe-idle-right.md`: idle-right frames keep the normal grey hood. The code mirrors idle-left (`AvatarSkin.mirrorSevereIdleLeft: 1`). `severeDamagedRight` is empty and mirrored too. `severeIdleRight` has 18 frames filled.
- Impact: severe Apostles at rest facing right use flipped left art, so asymmetric details are wrong. The head anchor for `severeIdleRight` was never measured.
- Fix: recolour the frames in place, then turn the toggle off and measure the anchor.

### AS-13 App icons import with mipmaps and no Android block
- Severity: Low. Effort: S
- Evidence: `Assets/Art/Icon/` (3 files, 1024x1024), Texture Type Default, `enableMipMap: 1`, uncompressed, 5.6 MB RAM each, no Android block.
- Impact: these only serve as launcher icons, so they cost RAM only if something loads them at runtime. They are not in Resources.
- Fix: disable mipmaps.

### AS-14 Spawn frames and strips are uncompressed
- Severity: Low. Effort: S
- Evidence: 25 `Animations/Spawn/spawn_*.png` (300x720) uncompressed, 0.84 MB RAM each, 21.6 MB total. 8 strips (448x64 to 1216x64: auras, `death.png`, `clock.png`) have Max Size 2048 but cost only 0.1 to 0.8 MB each.
- Impact: Spawn is the real cost.
- Fix: pack Spawn into one compressed atlas or compress each frame.

### AS-15 Non power-of-two textures
- Severity: Low. Effort: S
- Evidence: 40 compressed textures of at least 512 px are NPOT (cards 2600x3640, portraits 520x620, TurnIcons, HUD 1072).
- Impact: ASTC handles NPOT well, so it matters only on ETC2 fallback devices.
- Fix: none if ASTC is the Android format. Note it in `Docs/TechPlan.md`.

### AS-21 Unused fonts ship in Resources
- Severity: Low. Effort: S
- Evidence: `Resources/Fonts/Inter-{Regular,SemiBold,Bold}.ttf` (1.24 MB) and `Montserrat-{Bold,ExtraBold}.ttf` (75 KB) have no GUID reference and no code loads them (`GothicTheme.cs` only mentions them in a comment). Anything under Resources goes into the APK. TMP's default `LiberationSans SDF.asset` is 2.26 MB.
- Impact: about 1.3 MB of APK and confusing names.
- Fix: delete the Inter and Montserrat files and OFL notices.

### AS-23 Duplicate narrator folders and empty folder stubs
- Severity: Low. Effort: S
- Evidence: `Audio/Narrator/Normal`, `Raspy`, `normal 1`, `raspy 1` coexist (`Normal` vs `normal` is a case-collision risk off Windows). `Audio/SFX/normal` and `Audio/SFX/raspy` hold only `.meta` files and no audio. 23 clips in the old folders are still referenced by the library.
- Impact: confusion and possible case collisions.
- Fix: move the 23 live clips into the new folders, delete the rest, and rename the folders without spaces.

### AS-24 Narrator coverage versus the CSVs
- Severity: Low. Effort: S
- Evidence: `Docs/narrator-takes.csv` has 278 data rows, `Docs/08-narrator-lines.csv` 99 lines. `NarratorLibrary` references 299 clips and every reference resolves. I did not check that every CSV line id has a library entry.
- Impact: no missing-clip breakage found.
- Fix: add an Editor test that compares the CSV with the library.

### AS-28 Severe avatar frames have inconsistent names
- Severity: Low. Effort: S
- Evidence: `Assets/Art/Avatar/SevereCorrupted/` has 79 frames. Names mix `severe_corrupted_walk_up_00.png`, `walk_right_00.png`, `idle_left_00.png`, `10+corr_damaged-left`, and `idle_right_no color`. Folders contain `+` and spaces.
- Impact: error-prone for scripts.
- Fix: normalize names (overwrite in place, keep GUIDs).

### AS-29 Mipmaps and Read/Write are otherwise correct
- Severity: Low. Effort: S
- Evidence: 23 textures have mipmaps (20 cards, 3 app icons). No UI sprite has mipmaps. Read/Write is off on all 380 textures.
- Impact: none, this is correct. Noted so it is not changed later.
- Fix: none.

### AS-30 Asset docs are stale
- Severity: Low. Effort: S
- Evidence: `Docs/AssetSlots.md` lists FxLibrary slots such as `Lava`, `Button Press`, `Popup Open`, `Main Menu Background` and `Island Layers`, but `FxLibrary.asset` holds `death, spawnFall, healAura, corruptionAura, buffEffect, debuffEffect, soulPick, worldClock, purifyAura` plus 5 sound slots. `Docs/AssetInventory.txt` has 1635 lines and was not reconciled with the current files. `Docs/RemovedAssets.json` lists 198 removed assets (14.5 MB).
- Impact: contributors look for slots that do not exist.
- Fix: regenerate the inventory and update the slot tables.

## 4. Tables

### Empty slots per library

| Library | Empty slots | Notes |
|---|---|---|
| UiSkin | `plateFrame`, `plateSeatDiamond`, `platePip`, `vesselFill`, `corruptionFill`, `soulsFill`, `gameButtonPressed`, `gameHelpIcon`, `phaseMedallion`, `phaseRibbon`, `phaseRibbonTail`, `studioVideo`, `emotes` (8 of 8) | 12 named plus 8 emotes. `studioLogo` is filled |
| SoundLibrary | 4 card sounds (indexes 4 Emperor, 18 Moon, 19 Sun, 21 World), `extraMusic` | The four card moments are in FxLibrary (placeholders). 18 of 22 card slots, all game and UI slots filled. 43 placeholders in total |
| NarratorLibrary | none | 299 of 299 clip references resolve |
| FxLibrary | none | all entries filled; 5 sound slots are placeholders |
| MapSkin | `sky`, `fireSea`, `lavaGlow`, `ember`, `rocks` (list) | `edgeRockModel`, `island`, `edgeRocks` filled |
| AvatarSkin | `severeDamagedRight` (intentional, mirrored) | all other clip lists filled |
| CardArtLibrary | `attackIcon`, `defenseIcon`, `capIcon` are BROKEN (GUID not found) | 22 of 22 fronts, 4 elements, back filled |

### Top 15 largest assets (estimated RAM, then disk)

| # | Asset | Source | Imported | Est. RAM / size |
|---|---|---|---|---|
| 1 | `Narrator/raspy 1/*` (137 clips) | 425 s stereo 48 kHz | Decompress On Load | about 82 MB PCM |
| 2 | `Narrator/normal 1/*` (141 clips) | 411 s stereo 48 kHz | Decompress On Load | about 79 MB PCM |
| 3 | `UI/HUD/defense_icon.png` | 3200x3200 | 2048, uncompressed | 16.8 MB |
| 4 | `UI/HUD/souls_icon.png` | 3200x3200 | 2048, uncompressed | 16.8 MB |
| 5 | `Music/main-menu-bgm.wav` | 110 s stereo | Decompress On Load | about 19.4 MB PCM (19.4 MB file) |
| 6 | `Music/ascension-music.wav` | 54 s stereo | Decompress On Load | about 9.5 MB |
| 7 | `UI/MainMenu/menu_background.png` | 1664x936 | uncompressed | 6.2 MB |
| 8 | `Icon/` (3 files) | 1024x1024 | uncompressed + mips | 5.6 MB each |
| 9 | `UI/HUD/corruption_icon.png`, `vessel_heart_icon.png` | 1072x1072 | uncompressed | 4.6 MB each |
| 10 | `Map/Edgeborder/textures/Rock_*_diffuse.png` (15) | 2048x2048 | compressed | 4.2 MB each, up to 4.12 MB on disk |
| 11 | `Tilesets/soul_tile.png` | 3200x3200 | 2048, compressed | 4.2 MB |
| 12 | `UI/StudioIntro/studio_logo.png` | 2160x2160 | 2048, compressed | 4.2 MB |
| 13 | `Music/ingame-battle.wav` | 15 s stereo | Decompress On Load | about 2.7 MB |
| 14 | `UI/MainMenu/menu_logo.png` | 1370x454 | uncompressed | 2.5 MB |
| 15 | `Animations/Spawn/spawn_*.png` (25) | 300x720 | uncompressed | 0.84 MB each, 21.6 MB total |

Largest on disk: rock diffuse PNGs (up to 4.12 MB), element icons (1.9 MB each), `main-menu-bgm.wav` 19.4 MB, `ascension-music.wav` 9.5 MB. Card fronts are 0.5 to 1.2 MB each.

### Import-setting violations (counts)

| Category | Count | Notes |
|---|---|---|
| Sprite Mode Multiple | 81 | 22 card fronts, 30 rock textures, about 20 other 1-sprite files, 9 real strips (AS-10) |
| Filter not Point | 108 (88 bilinear, 20 trilinear) | cards (22) are fine; the rest need review (AS-09) |
| Uncompressed textures | 301 | 193 are tiny avatar frames at Max Size 64 (fine). Concerning: HUD (4), menu (2), icons (3), Spawn (25) |
| Missing Android block | 11 | AS-04 |
| Android overrides in use | 0 of 369 | AS-04 |
| Downscaled by Max Size | 42 | 22 cards, 6 portraits, 6 TurnIcons, 4 elements, 2 HUD, card back, soul tile, studio logo |
| Max Size above source (harmless) | 64 | misleading only |
| Mipmaps on | 23 | 20 cards, 3 app icons |
| Read/Write enabled | 0 | good |
| NPOT, compressed, 512 px or larger | 40 | AS-15 |
| Audio clips on Decompress On Load | 286 of 286 with a block (plus 154 defaults) | AS-01, AS-03, AS-17 |
| Stereo narrator clips | 278 | AS-01 |
| Stub audio metas | 152 | AS-16 |
| Audio .m4a files | 0 | good |

## 5. Quick wins

1. HUD icons: set Max Size 256 or resize the sources (AS-02). About 40 MB RAM in minutes.
2. Narrator: Force To Mono plus Compressed In Memory (AS-01, AS-17). 100+ MB RAM.
3. Music to Streaming (AS-03). About 29 MB RAM.
4. Compress `menu_background.png`, `menu_logo.png` and TurnIcons (AS-05).
5. Add `UI-Exports/`, `output/` and `tmp/` to `.gitignore` (AS-25).
6. Delete the 15 rock normals, the 5 unused fonts, `menu-bg.png`, `menu_button.png`, `menu_panel.png` and `placeholder_main_menu.wav` (AS-07, AS-21, AS-22).
7. Clear or re-assign the 3 broken `CardArtLibrary` icon slots (AS-06).
8. Add Android overrides (ASTC 6x6) for the large groups (AS-04).
9. Rock diffuse: Default texture type, mips on, Max Size 512 (AS-08).
