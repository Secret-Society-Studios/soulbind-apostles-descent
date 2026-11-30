using System.Collections.Generic;
using System.Text;
using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Online;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace SoulBind.UI
{
    /// <summary>
    /// Announcements over the table and the end-of-match screen.
    /// Banners (top-center, a few seconds each): an Apostle is eliminated, an Apostle is Awakened
    /// (the Ascension tile appears), an Apostle loses Awakened status.
    /// End screen: who won and how, every Apostle's final Vessel, Souls and Corruption, and
    /// Play Again / View Board buttons.
    /// During the match: a Menu button in the top-right corner with Resume, Settings, How to Play
    /// and Leave Match. Leaving asks first.
    /// MatchHud creates it at runtime on its Canvas, so it needs no setup. Display only.
    /// </summary>
    public sealed partial class MatchOverlay : MonoBehaviour
    {
        private const float BannerTime = 3.6f;  // at normal animation speed
        private const float BandOpenTime = 0.45f;
        private const float LetterSettleTime = 0.9f;
        private const float FadeTime = 0.6f;
        private const float WideSpacing = 40f;   // the gold letters start spread out and draw together
        private const float RestSpacing = 6f;
        private const float EndScreenDelay = 1.2f;   // lets the last animations finish first

        private static readonly Color PanelColor = UiKit.Panel;
        private static readonly Color DimColor = UiKit.Scrim;
        private static readonly Color GoldColor = UiKit.Soft;
        private static readonly Color ButtonColor = UiKit.Inset;

        private MatchController _controller;
        private PhaseBanner _phaseBanner;

        // Banners
        private CanvasGroup _bannerGroup;
        private TMP_Text _bannerText;
        private RectTransform _bannerBand;
        private float _bannerLength;

        // The guide shown while Apostles pick their starting tiles.
        private CanvasGroup _guideGroup;
        private TMP_Text _guideTitle;
        private TMP_Text _guideText;
        private float _guideTime;
        private bool _guideWanted;
        private int _lastLocalGuidePicker;
        private readonly Queue<string> _bannerQueue = new Queue<string>();
        private readonly Queue<string> _deathBannerQueue = new Queue<string>();
        private bool _bannerIsDeath;
        private bool _bannerIsTurn;
        private string _turnBanner;
        private bool _corruptionBanner;
        private float _bannerTimer;

        // End screen
        private GameObject _endScreen;
        private TMP_Text _titleText;
        private TMP_Text _subtitleText;
        private TMP_Text _tableText;
        private GameObject _showResultButton;
        private GameObject _mainMenuButton;
        private GameObject _playAgainButton;
        private float _endScreenTimer = -1f;
        // The Menu button and its "Leave the match?" box.
        private const float QuitButtonTop = 124f;
        private GameObject _quitButton;   // the Menu button
        private GameObject _menu;
        private GameObject _outPanel;     // "You are out": Spectate / Leave Match
        private float _showOutAt = -1f;
        private GameObject _leaveButton;
        private GameObject _quitConfirm;
        private TMP_Text _quitText;
        private bool _endShown;

        // What was last seen, to notice changes.
        private readonly bool[] _wasEliminated = new bool[GameConstants.MaxPlayers + 1];
        private readonly HexCoord[] _lastPosition = new HexCoord[GameConstants.MaxPlayers + 1]; // by Apostle Id
        private int _lastAwakenedId;
        private int _lastDrawCount;
        private int _lastDiscardCount;
        private int _lastSwapNumber;
        private Match _seenMatch;
        private int _lastTurnKey;
        private bool _viewerWasCorrupted;

        // Creates the overlay on the match canvas.
        public static MatchOverlay Create(Canvas canvas, MatchController controller)
        {
            var go = new GameObject("MatchOverlay", typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas.transform, false);
            Stretch(rect);
            rect.SetAsLastSibling();

            MatchOverlay overlay = go.AddComponent<MatchOverlay>();
            overlay._controller = controller;
            overlay.Build(rect);
            // Built last, so it draws over the banners but under the menus (which have their own canvases).
            overlay._phaseBanner = PhaseBanner.Create(rect, controller);
            UiKit.OnTop(go, 110);
            controller.StateChanged += overlay.Refresh;
            controller.TurnTimedOut += overlay.OnTurnTimedOut;
            controller.SeatTakenByBot += overlay.OnSeatTakenByBot;
            controller.SpawnPickTimedOut += overlay.OnSpawnPickTimedOut;
            overlay.Refresh();
            return overlay;
        }

        private void OnDestroy()
        {
            if (_controller != null)
            {
                _controller.SetMenuPaused(false);
                _controller.StateChanged -= Refresh;
                _controller.TurnTimedOut -= OnTurnTimedOut;
                _controller.SeatTakenByBot -= OnSeatTakenByBot;
                _controller.SpawnPickTimedOut -= OnSpawnPickTimedOut;
            }
        }

        // ---------- Timeouts and bot takeovers ----------

        // A person's turn timer ran out: say so, or the auto-played cards look like a bug. Only the local
        // player and, on the host, remote players raise this; the banner names whose turn it was.
        private void OnTurnTimedOut(int apostleId, bool cardsResolved)
        {
            bool you = _controller != null && apostleId == _controller.ViewerId;
            string text = you
                ? (cardsResolved ? "Time's up! Your cards were played." : "Time's up!")
                : (cardsResolved ? $"{Name(apostleId)} ran out of time. Their cards were played." : $"{Name(apostleId)} ran out of time.");
            QueueBanner(text);
        }

        private void OnSeatTakenByBot(int seat) => QueueBanner($"{Name(seat)} left. A bot plays their seat.");

        private void OnSpawnPickTimedOut() => QueueBanner("Time's up: a tile was picked for you.");

        // ---------- Noticing what happened ----------

        // Checks the match for news worth a banner and shows the out or end screens.
        private void Refresh()
        {
            RefreshGuide();
            Match match = _controller != null ? _controller.CurrentMatch : null;
            if (match == null)
                return;

            int viewer = _controller.ViewerId;
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;

            if (match != _seenMatch)
            {
                // A new match: remember its starting state without announcing anything.
                _seenMatch = match;
                _bannerQueue.Clear();
                _deathBannerQueue.Clear();
                _bannerIsDeath = false;
                _bannerIsTurn = false;
                _turnBanner = null;
                _corruptionBanner = false;
                _bannerTimer = 0f;
                _showOutAt = -1f;
                _viewerWasCorrupted = false;
                for (int i = 0; i < apostles.Count; i++)
                {
                    _wasEliminated[apostles[i].Id] = apostles[i].IsEliminated;
                    _lastPosition[apostles[i].Id] = apostles[i].Position;
                    if (apostles[i].Id == viewer)
                        _viewerWasCorrupted = apostles[i].IsCorrupted;
                }
                _lastAwakenedId = match.Ascension.AwakenedId;
                _lastDrawCount = match.Deck.DrawCount;
                _lastDiscardCount = match.Deck.DiscardCount;
                _lastSwapNumber = match.LastSwap.Number;
                _endShown = false;
                _lastTurnKey = TurnTimer.NoTurn; // so the first turn gets a banner too
                _endScreenTimer = -1f;
                _introWait = -1f;
                _introTime = -1f;
                _endScreen.SetActive(false);
                _showResultButton.SetActive(false);
                _outPanel.SetActive(false);
                RefreshQuit(match);
                return;
            }

            int key = TurnTimer.GetTurnKey(match);
            bool newTurn = key != _lastTurnKey;
            if (newTurn)
            {
                _turnBanner = null;
                if (_bannerIsTurn)
                {
                    _bannerIsTurn = false;
                    _bannerTimer = 0f;
                    _bannerGroup.alpha = 0f;
                }
            }

            // Eliminations and their banners wait for the last card of a Strike.
            if (StrikeDisplay.Active)
                return;

            int deaths = 0;
            for (int i = 0; i < apostles.Count; i++)
            {
                ApostleState apostle = apostles[i];
                if (apostle.IsEliminated && !_wasEliminated[apostle.Id])
                {
                    if (deaths++ == 0)
                    {
                        // Elimination news must not wait behind old turn and tile announcements.
                        _bannerQueue.Clear();
                        if (!_bannerIsDeath)
                            _bannerTimer = 0f;
                    }
                    _deathBannerQueue.Enqueue(apostle.Id == viewer ? "You have been eliminated" : $"{Name(apostle.Id)} has been eliminated");
                    if (apostle.Id == viewer && !match.IsOver)
                    {
                        FxLibrary fx = FxLibrary.Current;
                        FrameClip death = fx != null ? fx.Death : default;
                        if (death.HasFrames && death.Frames[0] != null && death.Fps > 0f)
                            _showOutAt = Time.time + death.Frames.Length / death.Fps;
                        else
                            ShowOutPanel();
                    }
                }
                if (apostle.Id == viewer)
                {
                    if (apostle.IsCorrupted && !_viewerWasCorrupted && !apostle.IsEliminated && !match.IsOver)
                    {
                        _corruptionBanner = true;
                        if (!_bannerIsDeath)
                            _bannerTimer = 0f;
                    }
                    _viewerWasCorrupted = apostle.IsCorrupted;
                }
                _wasEliminated[apostle.Id] = apostle.IsEliminated;
                CheckSoulTile(match, apostle, viewer);
            }

            int awakened = match.Ascension.AwakenedId;
            if (awakened != _lastAwakenedId && !match.IsOver)
            {
                if (_lastAwakenedId != 0 && !_wasEliminated[_lastAwakenedId])
                    QueueBanner($"{Possessive(_lastAwakenedId, viewer)} Awakening fades: below {GameConstants.SoulsToAwaken} Souls");
                if (awakened != 0)
                    QueueBanner(awakened == viewer
                        ? "You are Awakened! Reach the Ascension tile to win"
                        : $"{Name(awakened)} is Awakened! The Ascension tile has appeared");
            }
            _lastAwakenedId = awakened;

            // Only a reshuffle (the draw pile ran out) ever grows the draw pile or shrinks the discard pile.
            // Watching the counts works the same for online clients, who only see snapshots.
            int drawCount = match.Deck.DrawCount;
            int discardCount = match.Deck.DiscardCount;
            if ((drawCount > _lastDrawCount || discardCount < _lastDiscardCount) && !match.IsOver)
                QueueBanner("Draw pile empty: the discard pile is shuffled into a new draw pile");
            _lastDrawCount = drawCount;
            _lastDiscardCount = discardCount;
            // Wheel of Fortune: say what changed hands (the cards only to the two Apostles involved).
            CardSwap swap = match.LastSwap;
            if (swap.Number != _lastSwapNumber)
            {
                _lastSwapNumber = swap.Number;
                if (swap.Number > 0)
                    QueueBanner(SwapText(swap, viewer));
            }

            // A new turn: say whose it is.
            if (key > 0 && newTurn)
            {
                int turnId = match.CurrentApostle.Id;
                _turnBanner = turnId == viewer ? "Your turn" : $"{Name(turnId)}'s turn";
                // Cards staged during the others' turns are still waiting; say so, or the player may not notice
                // they carried over. It follows "Your turn" in the banner queue.
                int staged = turnId == viewer ? _controller.PreMoves.Count : 0;
                if (staged > 0)
                    QueueBanner(staged == 1 ? "1 card staged" : $"{staged} cards staged");
                if (!_bannerIsDeath)
                    _bannerTimer = 0f;
            }
            _lastTurnKey = key;
            if (match.IsOver && !_endShown && _endScreenTimer < 0f)
                _endScreenTimer = Mathf.Max(EndScreenDelay,
                    (_bannerIsDeath ? Mathf.Max(0f, _bannerTimer) : 0f)
                    + MotionStyle.Seconds(BannerTime * _deathBannerQueue.Count) + 0.2f);

            RefreshQuit(match);
        }

        // Stepping onto a Soul tile that gives nothing (the tile stays) needs saying, or it looks broken.
        private void CheckSoulTile(Match match, ApostleState apostle, int viewer)
        {
            HexCoord position = apostle.Position;
            if (position == _lastPosition[apostle.Id])
                return;
            _lastPosition[apostle.Id] = position;
            if (apostle.IsEliminated || match.IsOver)
                return;
            if (!match.Battlefield.Specials.Active.TryGetValue(position, out SpecialTileType type))
                return;

            bool you = apostle.Id == viewer;
            if (type == SpecialTileType.Heal)
            {
                if (apostle.HasFullVessel)
                    QueueBanner(you ? "Your Vessel is full" : $"{Name(apostle.Id)}'s Vessel is full");
            }
            else if (type == SpecialTileType.Purify)
            {
                if (apostle.Corruption <= 0)
                    QueueBanner(you ? "You have no Corruption" : $"{Name(apostle.Id)} has no Corruption");
            }
            else if (apostle.IsSoullocked)
            {
                if (you)
                    Narrator.Say(NarratorLine.SoulsHeld);
                QueueBanner(you
                    ? $"Soullocked! No Souls until your Corruption is below {GameConstants.CorruptionThreshold}"
                    : $"{Name(apostle.Id)} is Soullocked and can't take the Soul tile");
            }
            else if (apostle.HasMaxSouls)
                QueueBanner(you ? "Your Souls are full" : $"{Name(apostle.Id)}'s Souls are full");
        }

        // ---------- Quit ----------

        // Menu is there while the match runs; at the end the result screen has its own Main Menu button.
        // Leave Match, like that button, needs the menu scene to be first in the Build Settings.
        private void RefreshQuit(Match match)
        {
            bool running = !match.IsOver;
            _quitButton.SetActive(running);
            _leaveButton.SetActive(true);
            if (!running)
            {
                _menu.SetActive(false);
                _quitConfirm.SetActive(false);
            }
        }

        // Opens the in-match Menu on top of the HUD.
        private void OpenMenu()
        {
            if (_controller != null) _controller.SetMenuPaused(true);
            if (!_menu.activeSelf) UiSounds.PopupOpen();
            _menu.transform.SetAsLastSibling();
            _menu.SetActive(true);
        }

        // Closes the in-match Menu.
        private void CloseMenu()
        {
            if (_menu.activeSelf) UiSounds.PopupClose();
            _menu.SetActive(false);
            if (_controller != null) _controller.SetMenuPaused(false);
        }

        // Asks "Leave the match?", with a different warning online.
        private void AskToQuit()
        {
            // Remove the menu's full-screen raycast blocker without releasing its pause.
            _menu.SetActive(false);
            string leaving = _controller != null && _controller.IsOnline
                ? "You will leave the online match and go back to the main menu."
                : "This match will end and you will go back to the main menu.";
            // Leaving is recorded as a loss in the profile, so say so before the player confirms.
            if (_controller != null && _controller.MatchCountsForProfile)
                leaving += " This counts as a loss.";
            _quitText.text = leaving;
            _quitConfirm.transform.SetAsLastSibling();
            _quitConfirm.SetActive(true);
        }

        // Closes the leave box without leaving.
        private void CancelQuit()
        {
            _quitConfirm.SetActive(false);
            OpenMenu();
        }

        // Out of the match: watch the rest, or leave now (online, the others play on).
        private void ShowOutPanel()
        {
            _menu.SetActive(false);
            _outPanel.transform.SetAsLastSibling();
            _outPanel.SetActive(true);
        }

        // Hides the "You are out" box so the player can spectate.
        private void KeepWatching() => _outPanel.SetActive(false);

        private void Update()
        {
            ReadPauseKey();
            UpdateBanner(Time.unscaledDeltaTime);
            UpdateGuide(Time.unscaledDeltaTime);
            UpdateEndCardIntro(Time.unscaledDeltaTime);

            if (_showOutAt >= 0f && Time.time >= _showOutAt)
            {
                _showOutAt = -1f;
                if (_controller.CurrentMatch != null && !_controller.CurrentMatch.IsOver)
                    ShowOutPanel();
            }

            if (_endScreenTimer >= 0f)
            {
                _endScreenTimer -= Time.unscaledDeltaTime;
                if (_endScreenTimer < 0f)
                    ShowEndScreen();
            }
        }

        private void ReadPauseKey()
        {
            Keyboard keyboard = Keyboard.current;
            // The discard list closes itself on Esc; don't also open the pause menu in the same press.
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame || DiscardViewer.OwnsEscape)
                return;
            Transform settings = transform.Find("SettingsPopup");
            if (settings != null && settings.gameObject.activeSelf)
            {
                SettingsPanel panel = settings.GetComponentInChildren<SettingsPanel>();
                if (panel == null || !panel.CancelBindingWithEscape())
                {
                    UiSounds.PopupClose();
                    settings.gameObject.SetActive(false);
                }
                return;
            }
            Transform help = transform.Find("HelpPopup");
            if (help != null && help.gameObject.activeSelf)
            {
                UiSounds.PopupClose();
                help.gameObject.SetActive(false);
                return;
            }
            if (_quitConfirm.activeSelf)
                CancelQuit();
            else if (_menu.activeSelf)
                CloseMenu();
            else if (_quitButton.activeSelf && !_outPanel.activeSelf && !_endScreen.activeSelf)
                OpenMenu();
        }

        // ---------- Starting tile guide ----------

        // Before the first turn: tells the player to pick an edge tile, or who is picking now.
        private void RefreshGuide()
        {
            if (_controller == null || _guideGroup == null)
                return;
            if (_controller.IsWaitingForOnlineStart)
            {
                _guideWanted = true;
                _guideTitle.text = _controller.Hint;
                _guideText.text = string.Empty;
                return;
            }
            // Picking starting tiles shows no panel (removed on request, 2026-11-30): the highlighted
            // edge tiles and the narrator's "choose your ground" line carry it.
            _guideWanted = false;
        }

        // Fades the online "waiting" panel in and out. Also says "choose your ground" when it is your pick,
        // now that the pick itself shows no panel.
        private void UpdateGuide(float delta)
        {
            if (_guideGroup == null)
                return;
            bool introDone = !GameAudio.MusicFadingIn && !MatchCamera.IsIntroPlaying;
            int picker = _controller.SpawnPickerId;
            if (introDone && _controller.IsChoosingSpawns && _controller.IsLocalSpawnPick && picker != _lastLocalGuidePicker)
            {
                _lastLocalGuidePicker = picker;
                Narrator.Say(NarratorLine.ChooseGround);
            }
            bool show = _guideWanted && (_controller.IsWaitingForOnlineStart || introDone);
            float target = show ? 1f : 0f;
            float speed = delta / MotionStyle.Seconds(0.4f);
            _guideGroup.alpha = Mathf.MoveTowards(_guideGroup.alpha, target, speed);
            _guideGroup.gameObject.SetActive(_guideGroup.alpha > 0f || show);
            if (!show)
                return;
            _guideTime += delta * Mathf.Max(0.1f, MotionStyle.Speed);
            float entrance = MotionStyle.Out(Mathf.Clamp01(_guideTime / 0.5f));
            _guideGroup.transform.localScale = new Vector3(Mathf.Lerp(0.85f, 1f, entrance), 1f, 1f);
            _guideTitle.characterSpacing = Mathf.Lerp(20f, RestSpacing, entrance);
            float wave = (Mathf.Sin(_guideTime * Mathf.PI * 2f / 2.4f) + 1f) / 2f;
            _guideTitle.alpha = Mathf.Lerp(0.75f, 1f, wave);
        }

        // ---------- Banners ----------

        // Adds a banner line to show after the current one.
        private void QueueBanner(string text)
        {
            _bannerQueue.Enqueue(text);
        }

        // Fades the current banner in and out, then moves on to the next one.
        private void UpdateBanner(float delta)
        {
            if (_bannerTimer <= 0f)
            {
                // The Phase banner goes first; "Your turn" and the rest wait until it has faded out.
                if (_phaseBanner != null && _phaseBanner.IsBusy)
                {
                    _bannerGroup.alpha = 0f;
                    return;
                }
                if (_bannerQueue.Count == 0 && _deathBannerQueue.Count == 0 && _turnBanner == null && !_corruptionBanner)
                {
                    _bannerIsDeath = false;
                    _bannerGroup.alpha = 0f;
                    return;
                }
                _bannerIsDeath = _deathBannerQueue.Count > 0;
                _bannerIsTurn = !_bannerIsDeath && !_corruptionBanner && _turnBanner != null;
                if (_bannerIsDeath)
                    _bannerText.text = _deathBannerQueue.Dequeue();
                else if (_corruptionBanner)
                {
                    _bannerText.text = "You Are Corrupted";
                    _corruptionBanner = false;
                }
                else if (_bannerIsTurn)
                {
                    _bannerText.text = _turnBanner;
                    _turnBanner = null;
                }
                else
                    _bannerText.text = _bannerQueue.Dequeue();
                _bannerLength = MotionStyle.Seconds(BannerTime);
                _bannerTimer = _bannerLength;
            }

            _bannerTimer -= delta;
            float speed = Mathf.Max(0.1f, MotionStyle.Speed);
            float shown = (_bannerLength - _bannerTimer) * speed;   // in seconds at normal speed
            float left = Mathf.Max(0f, _bannerTimer) * speed;

            // Reveal the lettering after the artwork opens so it stays within the painted frame.
            float open = MotionStyle.Out(shown / BandOpenTime);
            _bannerBand.localScale = new Vector3(open, 1f, 1f);
            _bannerText.characterSpacing = Mathf.Lerp(WideSpacing, RestSpacing, MotionStyle.Out(shown / LetterSettleTime));
            float textIn = Mathf.Clamp01((shown - BandOpenTime) / BandOpenTime);
            _bannerText.alpha = textIn;
            _bannerGroup.alpha = left < FadeTime ? MotionStyle.InOut(left / FadeTime) : 1f;
        }

        // ---------- End screen ----------

        // Shows the result screen once the match is over.
        private void ShowEndScreen()
        {
            _outPanel.SetActive(false);
            Match match = _controller.CurrentMatch;
            if (match == null || !match.IsOver)
                return;

            _endShown = true;
            // The Ascension track also plays over the result (the user's choice, 2026-11-29); the result slot is
            // only a fallback. If it is already playing from an Awakening, PlayMusic keeps it going without a restart.
            SoundLibrary sounds = SoundLibrary.Current;
            AudioClip endMusic = sounds == null ? null
                : sounds.AscensionMusic != null ? sounds.AscensionMusic : sounds.ResultMusic;
            GameAudio.PlayMusic(endMusic, 1.5f);
            int viewer = _controller.ViewerId;
            int winner = match.WinnerId;
            bool youWon = winner != 0 && winner == viewer;
            if (sounds != null)
                GameAudio.PlaySfx(winner != 0 && winner == viewer ? sounds.Victory : sounds.Defeat);

            string title, subtitle;
            switch (match.EndReason)
            {
                case MatchEndReason.Ascension:
                    title = youWon ? "You Ascended" : $"{Name(winner)} Ascends!";
                    subtitle = youWon
                        ? "You reached the Ascension tile while Awakened."
                        : $"{Name(winner)} reached the Ascension tile while Awakened.";
                    break;
                case MatchEndReason.LastApostleStanding:
                    title = youWon ? "Victory" : $"{Name(winner)} Wins!";
                    subtitle = youWon
                        ? "You are the last Apostle standing."
                        : $"{Name(winner)} is the last Apostle standing.";
                    break;
                default:
                    title = "No Survivors";
                    subtitle = "The last Apostles fell together. Nobody wins.";
                    break;
            }
            if (!youWon && winner != 0)
                subtitle += "  You were defeated.";

            // The profile was saved on the state change that ended the match, so the card reads the new totals.
            FillResultCard(match, viewer, winner, youWon, title, subtitle);
            // Main Menu only makes sense when the menu scene is in the build, before this one.
            _mainMenuButton.SetActive(SceneManager.GetActiveScene().buildIndex > 0);
            // Online, a new match starts from the room screen instead.
            _playAgainButton.SetActive(!_controller.IsOnline);
            // After the tutorial a rematch would only repeat the lesson, so the button starts a real bot match.
            Transform againLabel = _playAgainButton.transform.Find("Fill/Label");
            TMP_Text againText = againLabel != null ? againLabel.GetComponent<TMP_Text>() : null;
            if (againText != null)
                againText.text = MatchSettings.IsTutorial ? "Play vs Bots" : "Play Again";
            LayoutResultButtons();
            PlayEndCardIntro();
        }

        // Reloads the match scene for a rematch.
        private void PlayAgain()
        {
            if (MatchSettings.IsTutorial)
                UseSavedBotSetup();
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0)
            {
                SceneManager.LoadScene(scene.buildIndex);
                return;
            }
#if UNITY_EDITOR
            // A scene that is not in the Build Settings can still be reloaded in the Editor.
            EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Debug.LogError("MatchOverlay: add this scene to File > Build Settings so Play Again can reload it.");
#endif
        }

        // Loads the player's Match Setup choices (the same PlayerPrefs and defaults as the main menu's popup),
        // so a normal bot match follows the tutorial. Bad values fall back to the defaults, like the popup does.
        private static void UseSavedBotSetup()
        {
            int bots = PlayerPrefs.GetInt("setupBots", 3);
            if (bots < 1 || bots > GameConstants.MaxPlayers - 1)
                bots = 3;
            int difficultyValue = PlayerPrefs.GetInt("setupDifficulty", (int)BotDifficulty.Normal);
            BotDifficulty difficulty = System.Enum.IsDefined(typeof(BotDifficulty), difficultyValue)
                ? (BotDifficulty)difficultyValue : BotDifficulty.Normal;
            int seconds = PlayerPrefs.GetInt("setupTurnSeconds", 45);
            if (seconds != 0 && seconds != 30 && seconds != 45 && seconds != 60)
                seconds = 45;
            MatchSettings.Set(bots + 1, true, difficulty, seconds);
        }

        // The main menu is the first scene in the Build Settings.
        private void MainMenu()
        {
            if (_controller != null)
            {
                _controller.RecordAbandon(); // no-op once the match is over, so the result screen's button is safe
                _controller.SetMenuPaused(false);
            }
            OnlineSession.LeaveIfActive();
            SceneManager.LoadScene("MainMenu");
        }

        // Hides the result so the player can look at the final board.
        private void ViewBoard()
        {
            _endScreen.SetActive(false);
            _showResultButton.SetActive(true);
        }

        // Brings the result screen back.
        private void ShowResultAgain()
        {
            SnapCardIntro(); // no second entrance
            _endScreen.SetActive(true);
            _showResultButton.SetActive(false);
        }

        // The Apostle's player name.
        private static string Name(int id) => PlayerNames.Get(id);

        // The banner line for a Wheel of Fortune swap; card names only for the two players in it.
        private static string SwapText(CardSwap swap, int viewer)
        {
            bool known = swap.CardsKnown && (viewer == swap.PlayerId || viewer == swap.TargetId);
            if (viewer == swap.PlayerId)
                return known ? $"Wheel of Fortune: gave {CardName(swap.Given)}, got {CardName(swap.Received)}" : $"Wheel of Fortune: you swapped a card with {Name(swap.TargetId)}";
            if (viewer == swap.TargetId)
                return known ? $"{Name(swap.PlayerId)} took {CardName(swap.Received)}, gave you {CardName(swap.Given)}" : $"{Name(swap.PlayerId)} swapped a card with you";
            return $"{Name(swap.PlayerId)} swapped a card with {Name(swap.TargetId)}";
        }

        // The card's display name.
        private static string CardName(ArcanaId card) => CardCatalog.Get(card).Name;
        // "Your" for the viewer, otherwise the name with 's.
        private static string Possessive(int id, int viewer) => id == viewer ? "Your" : Name(id) + "'s";

        // ---------- Building the UI (once, at runtime) ----------

        // Builds the banner, the guide, the out box and the result screen once.
        private void Build(RectTransform root)
        {
            // Banner: top-center, below the portraits. Never catches the mouse.
            RectTransform banner = CreateRect("Banner", root);
            banner.anchorMin = banner.anchorMax = new Vector2(0.5f, 1f);
            banner.pivot = new Vector2(0.5f, 1f);
            // The tutorial's coach card takes the top of the screen, so the banners start below it.
            float commonTop = _controller != null && _controller.IsTutorial ? TutorialGuide.BannerTop : 116f;
            banner.anchoredPosition = new Vector2(0f, -commonTop);
            banner.sizeDelta = new Vector2(531.25f, 106.25f);
            _bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            _bannerGroup.alpha = 0f;
            _bannerGroup.blocksRaycasts = false;

            // Keep the artwork's 5:1 proportions; a short strip would shrink it behind the text.
            _bannerBand = CreateRect("Band", banner);
            Stretch(_bannerBand);
            AddImage(_bannerBand, UiKit.Inset, false);
            Sprite bannerArt = UiSkin.Current != null ? UiSkin.Current.GameBanner : null;
            if (bannerArt != null)
            {
                Image art = _bannerBand.GetComponent<Image>();
                art.sprite = bannerArt;
                art.color = Color.white;
                art.preserveAspect = true;
            }
            for (int lineIndex = 0; bannerArt == null && lineIndex < 2; lineIndex++)
            {
                RectTransform line = CreateRect(lineIndex == 0 ? "TopLine" : "BottomLine", _bannerBand);
                line.anchorMin = new Vector2(0f, lineIndex == 0 ? 1f : 0f);
                line.anchorMax = new Vector2(1f, lineIndex == 0 ? 1f : 0f);
                line.pivot = new Vector2(0.5f, lineIndex == 0 ? 1f : 0f);
                line.sizeDelta = new Vector2(0f, 2f);
                line.anchoredPosition = Vector2.zero;
                AddImage(line, new Color(GoldColor.r, GoldColor.g, GoldColor.b, 0.7f), false);
            }

            const float bannerFontSize = 27.5f;
            _bannerText = CreateText("Text", _bannerBand, bannerFontSize, FontStyles.Bold | FontStyles.UpperCase);
            Stretch(_bannerText.rectTransform);
            _bannerText.rectTransform.offsetMin = new Vector2(43.75f, 18.75f);
            _bannerText.rectTransform.offsetMax = new Vector2(-43.75f, -18.75f);
            _bannerText.enableAutoSizing = true;
            _bannerText.fontSizeMin = 13.75f;
            _bannerText.fontSizeMax = bannerFontSize;
            _bannerText.textWrappingMode = TextWrappingModes.Normal;
            _bannerText.overflowMode = TextOverflowModes.Ellipsis;
            _bannerText.color = GoldColor;

            // The starting tile guide uses the announcement artwork at its full 5:1 proportions.
            RectTransform guide = CreateRect("SpawnGuide", root);
            guide.anchorMin = guide.anchorMax = new Vector2(0.5f, 1f);
            guide.pivot = new Vector2(0.5f, 1f);
            // Leave room for the compact turn strip.
            guide.anchoredPosition = new Vector2(0f, -commonTop);
            guide.sizeDelta = new Vector2(700f, 140f);
            AddImage(guide, UiKit.Inset, false);
            Sprite guideArt = UiSkin.Current != null ? UiSkin.Current.GameBanner : null;
            if (guideArt != null)
            {
                Image art = guide.GetComponent<Image>();
                art.sprite = guideArt;
                art.color = Color.white;
                art.preserveAspect = true;
            }
            for (int lineIndex = 0; guideArt == null && lineIndex < 2; lineIndex++)
            {
                RectTransform line = CreateRect(lineIndex == 0 ? "TopLine" : "BottomLine", guide);
                line.anchorMin = new Vector2(0f, lineIndex == 0 ? 1f : 0f);
                line.anchorMax = new Vector2(1f, lineIndex == 0 ? 1f : 0f);
                line.pivot = new Vector2(0.5f, lineIndex == 0 ? 1f : 0f);
                line.sizeDelta = new Vector2(0f, 2f);
                line.anchoredPosition = Vector2.zero;
                AddImage(line, new Color(GoldColor.r, GoldColor.g, GoldColor.b, 0.7f), false);
            }
            _guideGroup = guide.gameObject.AddComponent<CanvasGroup>();
            _guideGroup.alpha = 0f;
            _guideGroup.blocksRaycasts = false;
            _guideTitle = CreateText("Title", guide, 25f, FontStyles.Bold | FontStyles.UpperCase);
            _guideTitle.rectTransform.anchorMin = new Vector2(0f, 0.42f);
            _guideTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            _guideTitle.rectTransform.offsetMin = new Vector2(45f, 0f);
            _guideTitle.rectTransform.offsetMax = new Vector2(-45f, -12f);
            _guideTitle.color = GoldColor;
            _guideTitle.characterSpacing = RestSpacing;
            _guideText = CreateText("Help", guide, 16f, FontStyles.Normal);
            _guideText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _guideText.rectTransform.anchorMax = new Vector2(1f, 0.45f);
            _guideText.rectTransform.offsetMin = new Vector2(45f, 15f);
            _guideText.rectTransform.offsetMax = new Vector2(-45f, 0f);
            _guideText.color = UiKit.Text;
            guide.gameObject.SetActive(false);

            // End screen: dims everything and blocks clicks.
            RectTransform end = CreateRect("EndScreen", root);
            Stretch(end);
            AddImage(end, DimColor, true);
            _endScreen = end.gameObject;
            UiKit.OnTop(_endScreen);

            // The result card (MatchOverlay.ResultCard.cs) sets _titleText, _subtitleText, _tableText (now the
            // profile strip) and the three buttons.
            BuildResultCard(end);
            _endScreen.SetActive(false);

            // After View Board: a small button to bring the result back.
            RectTransform again = CreateRect("ShowResult", root);
            // Where Quit sat (Quit hides once the match is over).
            again.anchorMin = again.anchorMax = new Vector2(1f, 1f);
            again.pivot = new Vector2(1f, 1f);
            again.anchoredPosition = new Vector2(-20f, -QuitButtonTop);
            again.sizeDelta = new Vector2(200f, 56f);
            _showResultButton = again.gameObject;
            AddImage(again, ButtonColor, true);
            Button againButton = again.gameObject.AddComponent<Button>();
            againButton.onClick.AddListener(ShowResultAgain);
            GothicTheme.StyleButton(againButton);
            TMP_Text label = CreateText("Label", again, 24f, FontStyles.Bold);
            Stretch(label.rectTransform);
            label.text = "Show Result";
            _showResultButton.SetActive(false);

            BuildQuit(root);
        }

        // Builds the Menu button, the Menu box and the leave box.
        private void BuildQuit(RectTransform root)
        {
            bool phone = Application.isMobilePlatform;
            // The small Menu button, top-right, under the turn info box.
            RectTransform quit = CreateRect("MenuButton", root);
            quit.anchorMin = quit.anchorMax = quit.pivot = Vector2.one;
            quit.anchoredPosition = new Vector2(-20f, -20f);
            quit.sizeDelta = phone ? new Vector2(96f, 96f) : new Vector2(76f, 76f);
            AddImage(quit, ButtonColor, true);
            Button quitButton = quit.gameObject.AddComponent<Button>();
            quitButton.onClick.AddListener(OpenMenu);
            UiSounds.Mute(quitButton); // OpenMenu plays the popup sound
            // The art stays 96 px on phones; the tap area grows to the 7 mm minimum (audit UI-01).
            UiKit.EnsureHitArea(quitButton, UiKit.HudTouchMin, UiKit.HudTouchMin);
            TMP_Text quitLabel = CreateText("Label", quit, phone ? 30f : 28f, FontStyles.Bold);
            Stretch(quitLabel.rectTransform);
            quitLabel.text = "Menu";
            if (UiSkin.Current != null) UiKit.AddButtonIcon(quitLabel, UiSkin.Current.GameMenuIcon, true, framed: true);
            GothicTheme.StyleButton(quitButton);
            _quitButton = quit.gameObject;
            UiKit.OnTop(_quitButton, 120);

            BuildMenu(root);

            // "Leave the match?": dims everything and blocks clicks. Tapping outside the box means Stay.
            RectTransform confirm = CreateRect("QuitConfirm", root);
            Stretch(confirm);
            AddImage(confirm, DimColor, true);
            Button outside = confirm.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(CancelQuit);
            _quitConfirm = confirm.gameObject;
            UiKit.OnTop(_quitConfirm, 520);

            RectTransform box = CreateRect("Box", confirm);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(640f, 300f);
            AddImage(box, PanelColor, true); // catches taps, so they don't reach the dim behind it
            GothicTheme.AddThemeFrame(box, UiKit.Line);

            TMP_Text title = CreateText("Title", box, 40f, FontStyles.Bold);
            Row(title.rectTransform, 24f, 56f);
            title.text = "Leave the match?";
            title.color = GoldColor;
            _quitText = CreateText("Text", box, 24f, FontStyles.Normal);
            Row(_quitText.rectTransform, 90f, 80f);
            _quitText.enableAutoSizing = true; // the loss warning can make it a third line
            _quitText.fontSizeMin = 16f;
            _quitText.fontSizeMax = 24f;

            // The version, small in the corner, so testers can say which APK they are playing.
            TMP_Text version = CreateText("Version", box, UiKit.HudReadable(18f), FontStyles.Normal);
            version.rectTransform.anchorMin = version.rectTransform.anchorMax = version.rectTransform.pivot = new Vector2(1f, 1f);
            version.rectTransform.anchoredPosition = new Vector2(-12f, -8f);
            version.rectTransform.sizeDelta = new Vector2(220f, 30f);
            version.alignment = TextAlignmentOptions.TopRight;
            version.color = UiKit.Muted;
            version.text = "v" + Application.version;

            CreateButton("StayButton", box, "Stay", new Vector2(-125f, 0f), CancelQuit);
            CreateButton("LeaveButton", box, "Leave", new Vector2(125f, 0f), MainMenu);
            _quitConfirm.SetActive(false);

            BuildOutPanel(root);
        }

        // "You are out": shown once when this screen's Apostle is eliminated. Tapping outside means watch.
        private void BuildOutPanel(RectTransform root)
        {
            RectTransform panel = CreateRect("OutPanel", root);
            Stretch(panel);
            AddImage(panel, DimColor, true);
            Button outside = panel.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(KeepWatching);
            _outPanel = panel.gameObject;
            UiKit.OnTop(_outPanel);

            RectTransform box = CreateRect("Box", panel);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(640f, 300f);
            AddImage(box, PanelColor, true);
            GothicTheme.AddThemeFrame(box, UiKit.Line);

            TMP_Text title = CreateText("Title", box, 40f, FontStyles.Bold);
            Row(title.rectTransform, 24f, 56f);
            title.text = "You are out";
            title.color = GoldColor;
            TMP_Text text = CreateText("Text", box, 24f, FontStyles.Normal);
            Row(text.rectTransform, 90f, 80f);
            text.text = "Spectate the rest of the match (the camera follows whoever's turn it is), or leave now.";

            CreateButton("SpectateButton", box, "Spectate", new Vector2(-125f, 0f), KeepWatching);
            CreateButton("LeaveButton", box, "Leave Match", new Vector2(125f, 0f), MainMenu);
            _outPanel.SetActive(false);
        }

        // The Menu: dims everything; tapping outside the box means Resume.
        private void BuildMenu(RectTransform root)
        {
            RectTransform menu = CreateRect("Menu", root);
            Stretch(menu);
            AddImage(menu, DimColor, true);
            Button outside = menu.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(CloseMenu);
            _menu = menu.gameObject;
            UiKit.OnTop(_menu); // over the hand, the piles and a card being played, which have their own layers

            RectTransform box = CreateRect("Box", menu);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(500f, 464f);
            GothicTheme.StylePanel(AddImage(box, PanelColor, true), true);

            TMP_Text title = CreateText("Title", box, 40f, FontStyles.Bold);
            Row(title.rectTransform, 24f, 56f);
            title.text = "Match Menu";
            title.color = GoldColor;

            // These three each play a popup sound of their own, so they skip the click sound.
            UiSounds.Mute(MenuButton(box, "ResumeButton", "Resume", 100f, CloseMenu, UiKit.ButtonStyle.Primary)
                .GetComponent<Button>());
            UiSounds.Mute(MenuButton(box, "SettingsButton", "Settings", 182f, OpenSettings).GetComponent<Button>());
            UiSounds.Mute(MenuButton(box, "HowToPlayButton", "How to Play", 264f, () => HelpPopup.Open(transform))
                .GetComponent<Button>());
            _leaveButton = MenuButton(box, "LeaveButton", "Leave Match", 346f, AskToQuit);

            _menu.SetActive(false);
        }

        // Graphics, Music and Sounds, over the match.
        private void OpenSettings()
        {
            // Keep Menu underneath Settings so closing it returns to the menu.
            SettingsPopup.Open(transform);
        }

        // Builds one row button inside the Menu box.
        private GameObject MenuButton(RectTransform box, string name, string label, float top,
            UnityEngine.Events.UnityAction onClick, UiKit.ButtonStyle style = UiKit.ButtonStyle.Secondary)
        {
            RectTransform rect = CreateRect(name, box);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -top);
            rect.sizeDelta = new Vector2(380f, 68f);
            AddImage(rect, ButtonColor, true);
            Button button = rect.gameObject.AddComponent<Button>();
            button.onClick.AddListener(onClick);
            TMP_Text text = CreateText("Label", rect, 28f, FontStyles.Bold);
            Stretch(text.rectTransform);
            text.text = label;
            UiKit.StyleButton(button, style, useMainMenuArt: true);
            return rect.gameObject;
        }

        // Builds a gothic button with a label at a position.
        private GameObject CreateButton(string name, RectTransform parent, string label, Vector2 position,
            UnityEngine.Events.UnityAction onClick)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(position.x, 30f);
            rect.sizeDelta = new Vector2(220f, 60f);
            AddImage(rect, ButtonColor, true);
            rect.gameObject.AddComponent<Button>().onClick.AddListener(onClick);
            TMP_Text text = CreateText("Label", rect, 26f, FontStyles.Bold);
            Stretch(text.rectTransform);
            text.text = label;
            GothicTheme.StyleButton(rect.GetComponent<Button>(), name == "PlayAgainButton"
                ? UiKit.ButtonStyle.Primary : UiKit.ButtonStyle.Secondary);
            return rect.gameObject;
        }

        // Creates a child RectTransform on the parent's layer.
        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        // Stretches a rect to fill its parent.
        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // A full-width row a given distance below the panel's top.
        private static void Row(RectTransform rect, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(30f, -top - height);
            rect.offsetMax = new Vector2(-30f, -top);
        }

        // Adds an Image that may or may not block taps.
        private static Image AddImage(RectTransform rect, Color color, bool catchesClicks)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = catchesClicks;
            return image;
        }

        // Creates a TextMeshPro label.
        private static TMP_Text CreateText(string name, RectTransform parent, float size, FontStyles style)
        {
            RectTransform rect = CreateRect(name, parent);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.fontStyle = style;
            UiKit.ApplyTypography(text, name == "Title" || name == "Text");
            text.alignment = TextAlignmentOptions.Center;
            text.color = UiKit.Text;
            text.raycastTarget = false;
            return text;
        }
    }
}
