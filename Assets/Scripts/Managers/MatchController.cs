using System.Collections;
using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Entities;
using SoulBind.UI;
using SoulBind.Utility;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace SoulBind.Managers
{
    /// <summary>
    /// Starts a Match, shows its Apostles and passes player input to it.
    /// The Match owns every rule; this script only creates it, forwards actions and displays the result.
    /// The screen belongs to one Apostle (the local player): only their hand is shown face-up and only
    /// they can act on their turn. Every seat that is not a person (the local player or an online human) is played by a bot.
    ///
    /// Online (started from the menu's Host / Join): the host runs the real Match, plays the bots and
    /// applies the commands other players send; after every change NetworkMatch sends each player a
    /// snapshot of what they may see. A player who joined keeps a copy built from those snapshots and
    /// sends every action to the host as a MatchCommand instead of applying it. All local actions go
    /// through Submit, so the same buttons work in every mode.
    /// </summary>
    public sealed partial class MatchController : MonoBehaviour
    {
        [SerializeField] private BoardView boardView;
        [SerializeField] private GameObject apostlePrefab;
        [Tooltip("Optional. Clicks on this panel are not treated as board clicks.")]
        [SerializeField] private DevTurnHud hud;
        [SerializeField, Range(2, 6)] private int playerCount = 4;
        [Tooltip("0: a different match every time (the seed used is printed in the Console). Any other number: the same match every time, for repeating a bug.")]
        [SerializeField] private int seed;
        [SerializeField] private float apostleDiameter = 0.6f;

        [Tooltip("On: before the first turn, each Apostle picks a starting edge tile (bots pick at random). Off: tiles are spread out automatically.")]
        [SerializeField] private bool chooseSpawns = true;

        [Header("Players")]
        [Tooltip("The Apostle this screen belongs to.")]
        [SerializeField, Range(1, 6)] private int localApostleId = 1;
        [Tooltip("Bots try each play one step ahead before choosing (SmartBot). Off = the simpler SimpleBot.")]
        [SerializeField] private bool smartBots = true;
        [Tooltip("Seconds between a bot's actions, so you can follow what it does.")]
        [SerializeField] private float botActionDelay = 0.6f;
        [Tooltip("Extra pause before a bot's first action of a turn.")]
        [SerializeField] private float botTurnStartDelay = 0.6f;

        // The Game Speed setting shortens bot waits; scaled here so the serialized values stay the "normal" pace.
        private float BotActionDelay => botActionDelay * MotionStyle.BotDelayScale;
        private float BotTurnStartDelay => botTurnStartDelay * MotionStyle.BotDelayScale;

        [Header("Turn timer")]
        [Tooltip("On: each turn has a time limit, and the turn ends by itself when it runs out (online too).")]
        [SerializeField] private bool useTurnTimer = true;
        [Tooltip("Seconds per turn (and for choosing the next Phase's direction).")]
        [SerializeField, Range(TurnTimer.MinSeconds, TurnTimer.MaxSeconds)]
        private float turnSeconds = TurnTimer.DefaultSeconds;

        [Header("Animation")]
        [Tooltip("Speed of every animation: 1 = normal, 2 = twice as fast, 0.5 = half speed.")]
        [SerializeField, Range(0.5f, 2f)] private float animationSpeed = 1f;
        [Tooltip("A short, subtle camera shake when a Strike lands.")]
        [SerializeField] private bool screenShake = true;
        [Tooltip("The glow under an Apostle's piece while it has DEF (the same blue as its hand's glow).")]
        [SerializeField] private Color defenseGlowColor = new Color(0.45f, 0.70f, 1f, 1f);
        [Tooltip("How fast pieces glide from tile to tile, in world units per second (before easing in and out).")]
        [SerializeField] private float discMoveSpeed = 7f;
        [Tooltip("How far an attacker's piece lunges toward its target when it Strikes.")]
        [SerializeField] private float lungeDistance = 0.4f;
        [Tooltip("Length of the Strike's quickest part. The whole Strike (wind-up, strike, recovery) takes about three times this.")]
        [SerializeField] private float lungeTime = 0.3f;
        [Tooltip("Rising numbers above Apostles for damage, healing, Souls and Corruption.")]
        [SerializeField] private bool showStatPopups = true;
        [SerializeField] private float popupFontSize = 5f;
        [Tooltip("Moving takes two taps on the same tile: the first marks it, the second goes. Stops misclicks.")]
        [SerializeField] private bool tapTwiceToMove = true;

        private readonly List<ApostleView> _views = new List<ApostleView>(GameConstants.MaxPlayers);
        private readonly List<HexCoord> _legalDestinations = new List<HexCoord>(6);
        private readonly List<HexCoord> _reachTiles = new List<HexCoord>(64); // every tile in walking range
        private HexCoord _moveTarget;  // the tile a first tap marked
        private bool _hasMoveTarget;
        private readonly List<ApostleState> _attackTargets = new List<ApostleState>(6);
        private ArcanaId? _draggedAttackCard;
        private readonly List<HexCoord> _pickTiles = new List<HexCoord>(64);
        private readonly List<HexCoord> _attackTiles = new List<HexCoord>(6);

        /// <summary>Raised after anything that changes what the player should see.</summary>
        public event System.Action StateChanged;

        /// <summary>Offline and on the host: raised after the match itself changed (NetworkMatch sends snapshots then).</summary>
        public event System.Action MatchChanged;

        /// <summary>On a player who joined online: an action to send to the host.</summary>
        public event System.Action<MatchCommand> CommandSubmitted;

        /// <summary>Host: a starting tile was picked (NetworkMatch tells the players).</summary>
        public event System.Action DraftChanged;

        /// <summary>
        /// Host or offline: a person's turn timer ran out. Arguments: the Apostle, and whether queued cards
        /// or an attack were resolved for them by the timeout.
        /// </summary>
        public event System.Action<int, bool> TurnTimedOut;

        /// <summary>A player's seat was taken over by a bot because they left. Argument: the seat.</summary>
        public event System.Action<int> SeatTakenByBot;

        /// <summary>This screen's player ran out of time picking a starting tile, and one was picked for them.</summary>
        public event System.Action SpawnPickTimedOut;

        /// <summary>On a player who joined online: their starting tile, to send to the host.</summary>
        public event System.Action<HexCoord> SpawnSubmitted;

        private enum OnlineRole { Offline, Waiting, Host, Client }
        private OnlineRole _online = OnlineRole.Offline;
        private readonly bool[] _remoteSeat = new bool[GameConstants.MaxPlayers + 1];
        // Host: turn timeouts in a row per online seat. A player who lets two run out is away, and a bot
        // takes the seat so one idle phone doesn't slow every round for the others.
        private readonly int[] _timeoutStreak = new int[GameConstants.MaxPlayers + 1];
        private const int TimeoutsBeforeBot = 2;
        private int _lastSequence = -1;

        // Messages from the host that arrived before Start ran (kept until then).
        private int _pendingSeat;
        private int _pendingSeats;
        private byte[] _pendingSnapshot;
        private int[] _pendingDraft;

        /// <summary>True in an online match (as host or as a player who joined).</summary>
        public bool IsOnline => _online != OnlineRole.Offline;

        /// <summary>True on a player who joined online: their match is a copy and the host decides everything.</summary>
        public bool IsOnlineClient => _online == OnlineRole.Client;

        /// <summary>True on the host until NetworkMatch has seated everyone and started the match.</summary>
        public bool IsWaitingForOnlineStart => _online == OnlineRole.Waiting;
        internal int LastReceivedSnapshotSequence => _lastSequence;

        public Match CurrentMatch { get; private set; }

        public BoardView BoardView => boardView;

        /// <summary>This Apostle's piece on the board, or null (name plates follow it).</summary>
        public ApostleView GetPieceView(int apostleId)
        {
            for (int i = 0; i < _views.Count; i++)
            {
                if (_views[i].ApostleId == apostleId)
                    return _views[i];
            }
            return null;
        }

        // ---------- Turn timer (read by the HUD) ----------

        private TurnTimer _turnTimer;
        private int _hostTimerKey;
        private float _hostTimerLimit;
        private float _hostTimerRemaining;
        private double _hostTimerSample = double.NegativeInfinity;
        private bool _hostTimerAdvancing;
        internal PhaseRotationView PhaseRotation { get; set; }
        private bool IsShowingPhaseRotation => PhaseRotation != null && PhaseRotation.IsRevealing;
        internal bool IsTimerAdvancing => !IsPaused && !StrikeDisplay.Active && !IsShowingPhaseRotation && !MatchCutscene.Active
            && !MatchCamera.IsIntroPlaying && !OpeningHandsDealing;
        internal bool CanPlayTimerCues => IsTimerAdvancing && (_online != OnlineRole.Client || _hostTimerAdvancing);

        /// <summary>True while the turn timer counts down for whoever acts now.</summary>
        public bool IsTurnTimerRunning
        {
            get
            {
                int key = TurnTimer.GetTurnKey(CurrentMatch);
                return key != TurnTimer.NoTurn && (_online == OnlineRole.Client
                    ? _hostTimerKey == key : _turnTimer != null && _turnTimer.IsRunning && _turnTimer.TurnKey == key);
            }
        }

        /// <summary>Seconds left for whoever acts now (online players see their own copy of the count).</summary>
        public float TurnSecondsLeft
        {
            get
            {
                if (_online != OnlineRole.Client)
                    return _turnTimer != null ? _turnTimer.Remaining : 0f;
                NetworkManager network = NetworkManager.Singleton;
                double elapsed = _hostTimerAdvancing && network != null
                    ? System.Math.Max(0d, network.ServerTime.Time - _hostTimerSample) : 0d;
                return Mathf.Max(0f, _hostTimerRemaining - (float)elapsed);
            }
        }

        /// <summary>The seconds each turn gets.</summary>
        public float TurnSecondsLimit => _online == OnlineRole.Client
            ? _hostTimerLimit : _turnTimer != null ? _turnTimer.Limit : 0f;

        internal void ReceiveHostTimer(int key, float limit, float remaining, double sampledAt, bool advancing)
        {
            if (sampledAt < _hostTimerSample)
                return;
            _hostTimerKey = key;
            _hostTimerLimit = limit;
            _hostTimerRemaining = remaining;
            _hostTimerSample = sampledAt;
            _hostTimerAdvancing = advancing;
        }

        /// <summary>True in the tutorial: one guided match, a bot that only passes, no turn timer.</summary>
        public bool IsTutorial => MatchSettings.IsSet && MatchSettings.IsTutorial;

        /// <summary>The Soul tile the tutorial asks the player to walk to first.</summary>
        public HexCoord TutorialTarget { get; private set; }

        // ---------- Tutorial (set by TutorialGuide) ----------

        private TutorialActions _tutorialAllowed = TutorialActions.All;

        /// <summary>Raised when the tutorial refused an action, so the coach can point at its step.</summary>
        public event System.Action TutorialActionBlocked;

        /// <summary>In the tutorial: only these actions work until the coach moves on. All by default.</summary>
        public void SetTutorialActions(TutorialActions allowed) => _tutorialAllowed = allowed;

        private bool _hasMoveGoal;
        private HexCoord _moveGoal;

        /// <summary>
        /// In the tutorial: while set, a step only works if it brings the Apostle closer to goal, so the
        /// player cannot spend the turn's Capacity walking somewhere else and get stuck.
        /// </summary>
        public void SetTutorialMoveGoal(bool hasGoal, HexCoord goal)
        {
            _hasMoveGoal = hasGoal;
            _moveGoal = goal;
        }

        // ---------- Walking to a tile further away ----------

        private const float WalkStepTimeout = 3f; // online: give up if the host has not shown a step by then
        private readonly List<HexCoord> _walkPath = new List<HexCoord>(16);
        private readonly List<HexCoord> _costPath = new List<HexCoord>(16); // measures a marked tile's cost
        private int _moveTargetCost;

        /// <summary>
        /// The Capacity a walk to the tile marked by a first tap would spend, or 0 with nothing marked. The hand's
        /// Capacity bar pulses that many pips, the same way it does for a card being dragged.
        /// </summary>
        internal int MoveTargetCost => _hasMoveTarget ? _moveTargetCost : 0;
        private int _walkIndex;      // the next step to send
        private int _walkTurnKey;    // the turn the walk belongs to
        private float _walkWait;
        private HexCoord? _pendingOnlineMove;
        private float _pendingOnlineMoveUntil;

        /// <summary>True while the piece walks, one tile at a time, toward a tile further away.</summary>
        public bool IsWalking => _walkPath.Count > 0;

        // ---------- Hand play state (read by the HUD) ----------

        /// <summary>True while an ATK card is selected and waiting for a target click.</summary>
        public bool HasSelectedCard { get; private set; }

        /// <summary>The selected card. Only meaningful while HasSelectedCard is true.</summary>
        public ArcanaId SelectedCard { get; private set; }

        /// <summary>True while a played card waits for the player to pick an opponent.</summary>
        public bool IsChoosingComboTarget { get; private set; }

        /// <summary>The card waiting for its pick while IsChoosingComboTarget (Wheel of Fortune, or a Nocturne card).</summary>
        public ArcanaId ChoosingTargetFor => _comboCard;

        /// <summary>True while the player must pick who the Nocturne combo hits.</summary>
        public bool IsChoosingNocturneTarget => IsChoosingComboTarget && _comboCard != ArcanaId.WheelOfFortune;

        internal Color ComboTargetColor => IsChoosingNocturneTarget
            ? BoardView.ComboRingColor(new Color(0.78f, 0.52f, 1f))
            : new Color(1f, 0.82f, 0.4f);

        internal bool CanChooseComboTarget(ApostleState apostle) =>
            IsChoosingComboTarget && IsLocalTurn && IsComboOpponent(apostle);

        private bool IsComboOpponent(ApostleState apostle) =>
            apostle != null && apostle != CurrentMatch.CurrentApostle && !apostle.IsEliminated;

        /// <summary>A one-line instruction for the player (empty when there is nothing special to do).</summary>
        public string Hint { get; private set; } = string.Empty;

        private ArcanaId _comboCard;
        private int _comboAttackTarget; // the attack target that card was dropped on, kept while the player picks

        private IBot _bot; // made on first use, from smartBots
        private float _botWait;
        private int _botTurnOwner = -1;
        private int _botActionsThisTurn;
        private const int MaxBotActionsPerTurn = 60;
        private string _lastBotAction = string.Empty;

        // Picking starting tiles, before the match exists.
        private System.Random _random;
        private System.Random _botRandom;
        private SpawnDraft _draft;
        private int[] _seatOrder;
        private Sprite _disc;

        // Each pick has 30 seconds, online and in offline matches that have a turn timer.
        private const float SpawnPickSeconds = 30f;
        private float _spawnClock = SpawnPickSeconds;
        private int _spawnClockPicker;
        private bool _spawnSubmitted;

        private bool SpawnPickLimited => _online != OnlineRole.Offline || _turnTimer != null;

        /// <summary>Seconds left for the current starting-tile pick, or -1 when picks have no time limit.</summary>
        public float SpawnSecondsLeft =>
            _draft != null && SpawnPickLimited && _spawnClockPicker == _draft.CurrentPickerId
                ? Mathf.Max(0f, _spawnClock) : -1f;

        /// <summary>True while the Apostles are picking their starting tiles (before the first turn).</summary>
        public bool IsChoosingSpawns => _draft != null;

        /// <summary>Who picks a starting tile now (0 when nobody is picking).</summary>
        public int SpawnPickerId => _draft != null ? _draft.CurrentPickerId : 0;

        /// <summary>True when the Apostle picking a starting tile now is played on this screen.</summary>
        public bool IsLocalSpawnPick => _draft != null && _draft.CurrentPickerId != 0
                                        && _draft.CurrentPickerId == localApostleId;

        // Disc animation: each disc slides toward its tile; a Striking disc lunges at its target.
        private readonly List<Vector3> _discTargets = new List<Vector3>(GameConstants.MaxPlayers);
        private readonly List<Vector3> _discPositions = new List<Vector3>(GameConstants.MaxPlayers);
        private int _lungeIndex = -1;
        private Vector3 _lungeDirection;
        private float _lungeElapsed;
        private float _lungeDuration;
        private bool _impactDone;
        private bool _lungeWaiting; // the Strike waits for the queued cards to finish playing
        private TableHandsView _hands;
        private bool _handsSearched;
        private readonly List<int> _impactViews = new List<int>(GameConstants.MaxPlayers); // each hit's piece

        // Gliding pieces: each move eases in and out.
        private readonly Vector3[] _moveFrom = new Vector3[GameConstants.MaxPlayers];
        private readonly Vector3[] _moveTo = new Vector3[GameConstants.MaxPlayers];
        private readonly float[] _moveElapsed = new float[GameConstants.MaxPlayers];
        private readonly float[] _moveDuration = new float[GameConstants.MaxPlayers];
        private TableEffects _effects;
        private FrameFx _frameFx;
        private TimeStopEffect _timeStop;
        private CardCinematic _cinematic;
        private MatchCutscene _cutscene;
        private int _seenLegendaryPlays;
        private int _seenEffects;
        private MatchHud _matchHud;
        private const int MaxEffectBacklog = 8; // more than this behind (joining late): skip them
        private const float AvatarFramePixels = 64f; // one avatar frame's height, the scale of the effect art
        private int _auraIndex = -1;
        private int _lastTurnId;
        private bool _wasAwakened;
        private readonly bool[] _defended = new bool[GameConstants.MaxPlayers];

        // A Strike, as shares of its time: wind-up (pull back), strike (impact at the end), recovery.
        private const float WindUpEnd = 0.22f;
        private const float ImpactAt = 0.42f;
        private float StrikeDesignedSeconds => Mathf.Max(0.15f, lungeTime) * 2.4f;
        private bool _hadQueuedCards;
        private int _engagedAttackerId;

        // Stat popups: the numbers as they were last shown.
        private readonly int[] _lastVessel = new int[GameConstants.MaxPlayers];
        private readonly int[] _lastSouls = new int[GameConstants.MaxPlayers];
        private readonly int[] _lastCorruption = new int[GameConstants.MaxPlayers];
        private bool _statsTaken;
        private FloatingNumbers _numbers;

        // ---------- Whose screen this is ----------

        /// <summary>
        /// The Apostle whose hand and portrait this screen shows: always the local seat.
        /// </summary>
        public int ViewerId => localApostleId;

        /// <summary>
        /// True when it is this screen's player's turn, so cards, moves and buttons work. Everything
        /// waits while a Strike or special-card cutscene plays.
        /// </summary>
        public bool IsLocalTurn => CanAct && !OpeningHandsDealing && !StrikeDisplay.Active && !MatchCutscene.Active && !IsShowingPhaseRotation
            && CurrentMatch.CurrentApostle.Id == localApostleId;

        /// <summary>True when this screen's player must choose the turn direction for the next Phase.</summary>
        public bool IsLocalPhaseChooser =>
            !IsPaused && CurrentMatch != null && !CurrentMatch.IsOver && CurrentMatch.IsAwaitingPhaseStart
            && !StrikeDisplay.Active && !MatchCutscene.Active && CurrentMatch.GetNextPhaseChooserId() == localApostleId;

        // True while someone's turn is active and the match is still running.
        private bool CanAct => !IsPaused && CurrentMatch != null && !CurrentMatch.IsOver && CurrentMatch.CurrentApostle != null;

        public bool IsPaused { get; private set; }
        public bool IsMenuOpen { get; private set; }
        private float _timeScaleBeforePause = 1f;
        private float _pauseStartedAt;

        /// <summary>The local menu can pause offline play; a network match always keeps running.</summary>
        public void SetMenuPaused(bool paused)
        {
            if (IsMenuOpen != paused)
                CancelBoardPress();
            IsMenuOpen = paused;
            if (paused && IsOnline) return;
            if (IsPaused == paused) return;
            IsPaused = paused;
            if (paused)
            {
                HitStop.Cancel(); // otherwise the slowed 0.05 would be saved here and come back after the menu
                _timeScaleBeforePause = Time.timeScale;
                _pauseStartedAt = Time.unscaledTime;
                Time.timeScale = 0f;
            }
            else
            {
                // Strike playback uses a real-time watchdog, which must exclude time in the menu.
                if (StrikeDisplay.Active) _strikeDeadline += Time.unscaledTime - _pauseStartedAt;
                Time.timeScale = _timeScaleBeforePause;
            }
        }

        private void OnEnable() => EnhancedTouchSupport.Enable();

        // A match is watched for long stretches without touching, so the phone must not dim and lock mid-game.
        private void OnDestroy() => Screen.sleepTimeout = SleepTimeout.SystemSetting;

        private void OnDisable()
        {
            if (_cutscene != null)
                _cutscene.ForceOff(); // never leave the screen letterboxed
            if (_cinematic != null)
                _cinematic.Cancel();
            _legendaryStage = LegendaryStage.None;
            _legendaryWorldHeld = false; // the time-stop wave must not stay held
            SetMenuPaused(false);
            CancelBoardPress();
            EnhancedTouchSupport.Disable();
        }

        // The HUD is saved in the scene with the old empty-pile text ("Drag a card here to play it"), but the
        // pile is no longer a drop target. Fixed here so the scene does not need rebuilding.
        private static void FixDiscardPlaceholder()
        {
            TMPro.TMP_Text[] texts = FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include);
            for (int i = 0; i < texts.Length; i++)
                if (texts[i].name == "EmptyText" && texts[i].text.Contains("Drag a card here"))
                    texts[i].text = "Discard pile";
        }

        private void Start()
        {
            if (boardView == null || apostlePrefab == null)
            {
                Debug.LogError("MatchController: assign the Board View and the Apostle prefab in the Inspector.", this);
                return;
            }
            if (boardView.Board == null)
            {
                Debug.LogError("MatchController: the BoardView has not built the board.", this);
                return;
            }

            // Started from the main menu: its choices replace the Inspector values.
            if (MatchSettings.IsSet)
            {
                playerCount = MatchSettings.PlayerCount;
                localApostleId = MatchSettings.LocalApostleId;
                chooseSpawns = MatchSettings.ChooseSpawns;
            }
            bool online = MatchSettings.IsSet && MatchSettings.IsOnline;
            Screen.sleepTimeout = SleepTimeout.NeverSleep; // put back in OnDestroy when the scene is left
            Narrator.BeginMatch();
            FixDiscardPlaceholder();
            GameAudio.PlayMusic(SoundLibrary.Current != null ? SoundLibrary.Current.MatchMusic : null, 1.25f);

            // The tutorial is for learning, so nobody is rushed there.
            // Offline matches from the menu use the Match Setup choice (0 = no timer).
            if (!IsTutorial)
            {
                if (online)
                    _turnTimer = new TurnTimer(MatchSettings.OnlineTurnSeconds);
                else if (MatchSettings.IsSet)
                {
                    if (MatchSettings.TurnSeconds > 0)
                        _turnTimer = new TurnTimer(MatchSettings.TurnSeconds);
                }
                else if (useTurnTimer)
                    _turnTimer = new TurnTimer(turnSeconds);
            }

            localApostleId = Mathf.Clamp(localApostleId, 1, playerCount);

            // Offline: your typed name and picked colour go on your own seat.
            // (Online, NetworkMatch sets everyone's names and colours.)
            if (!online)
            {
                PlayerNames.Clear();
                PlayerNames.Set(localApostleId, PlayerNames.LocalName);
                ApostleColors.AssignOffline(localApostleId);
            }

            // Seed 0 means a new match every time. The seed actually used is logged, so an interesting match
            // can be played again by typing that number into Seed.
            int usedSeed = seed != 0 ? seed : (System.Environment.TickCount & int.MaxValue) | 1;
            _random = new System.Random(usedSeed);
            _botRandom = new System.Random(usedSeed + 1);
            Debug.Log(seed != 0
                ? $"MatchController: fixed Seed {usedSeed}, so this match is the same every time. Set Seed to 0 for a new match each time."
                : $"MatchController: seed {usedSeed}. To replay this exact match, type it into Seed on MatchController.");
            _disc = DiscSpriteFactory.Create(apostleDiameter);
            MotionStyle.Speed = animationSpeed;
            MotionStyle.ScreenShake = screenShake;
            _effects = TableEffects.Create(transform);
            MatchNarration.Create(transform, this);
            StrikeDisplay.End(); // in case a match was left mid-Strike
            _frameFx = FrameFx.Create(transform);
            _cinematic = CardCinematic.Create(transform, _effects, _frameFx);
            _timeStop = TimeStopEffect.Create(transform, _frameFx, _cinematic);
            _cutscene = MatchCutscene.Create(transform);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // The debug panel lives only in the cloned DebugScene, never in the real match.
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "DebugScene")
                gameObject.AddComponent<DebugToolsView>().Init(this);
#endif
            if (showStatPopups)
                _numbers = FloatingNumbers.Create(transform, 1.3f, 0.9f, popupFontSize);

            if (online)
            {
                // NetworkMatch seats everyone, then calls StartOnlineHost or StartOnlineClient.
                _online = OnlineRole.Waiting;
                ShowOnlineMessage("Waiting for every player to arrive...");
                if (_pendingSeat > 0)
                    StartOnlineClient(_pendingSeat, _pendingSeats);
                if (_pendingDraft != null)
                    ReceiveDraft(_pendingDraft);
                _pendingDraft = null;
                if (_pendingSnapshot != null)
                    ReceiveSnapshot(_pendingSnapshot);
                _pendingSnapshot = null;
                return;
            }

            CreateViews();
            if (IsTutorial)
            {
                StartTutorial();
                return;
            }
            if (chooseSpawns)
            {
                // The turn order is drawn first (as before), and the Apostles pick their tiles in that order.
                _seatOrder = TurnTracker.CreateRandomSeatOrder(playerCount, _random);
                _draft = new SpawnDraft(boardView.Board, _seatOrder);
                _spawnClockPicker = 0; _spawnSubmitted = false;
                _botWait = BotTurnStartDelay + BotActionDelay;
                AfterDraftChange();
            }
            else
            {
                StartMatch(SpawnPlanner.PickSpread(boardView.Board, playerCount), null);
            }
        }

        // One disc per Apostle, hidden until its starting tile is known.
        private void CreateViews()
        {
            Vector3 center = boardView.transform.position;
            for (int id = 1; id <= playerCount; id++)
            {
                GameObject instance = Instantiate(apostlePrefab, center, Quaternion.identity, transform);
                instance.name = $"Apostle {id}";
                var view = instance.GetComponent<ApostleView>();
                if (view == null)
                    view = instance.AddComponent<ApostleView>();
                view.Initialize(id, _disc, ApostleColors.Get(id));
                instance.SetActive(false);
                _views.Add(view);
                _discTargets.Add(center);
                _discPositions.Add(center);
                _moveTo[id - 1] = center;
            }
        }

        // Creates the match from the chosen spawns (and seat order, online) and shows it.
        private void StartMatch(List<HexCoord> spawns, int[] seatOrder)
        {
            _draft = null;
            CurrentMatch = seatOrder == null
                ? Match.Create(playerCount, boardView.Board, spawns, _random)
                : Match.Create(playerCount, boardView.Board, spawns, seatOrder, _random);

            Debug.Log($"MatchController: {playerCount} players. Apostle {CurrentMatch.CurrentApostle.Id} " +
                      $"plays first with {CurrentMatch.CurrentCapacity.Remaining} Capacity.");
            AfterMatchChange();
        }

        // The tutorial: the match starts from its set-up (see TutorialMatch), and you go first.
        private void StartTutorial()
        {
            TutorialMatch.Setup setup = TutorialMatch.Create(boardView.Board, _random);
            CurrentMatch = setup.Match;
            TutorialTarget = setup.SoulTile;
            Debug.Log("MatchController: tutorial match.");
            AfterMatchChange();
        }

        // ---------- Online (called by NetworkMatch) ----------

        /// <summary>
        /// Host: starts the match. This screen is Apostle 1; remoteSeats are the players who joined;
        /// bots play every other seat.
        /// </summary>
        public void StartOnlineHost(int seats, IReadOnlyList<int> remoteSeats)
        {
            if (_online != OnlineRole.Waiting)
                return;

            _online = OnlineRole.Host;
            playerCount = Mathf.Clamp(seats, 2, GameConstants.MaxPlayers);
            localApostleId = 1;
            System.Array.Clear(_remoteSeat, 0, _remoteSeat.Length);
            System.Array.Clear(_timeoutStreak, 0, _timeoutStreak.Length);
            for (int i = 0; i < remoteSeats.Count; i++)
                _remoteSeat[remoteSeats[i]] = true;

            Debug.Log($"MatchController: hosting online. {remoteSeats.Count + 1} players and " + $"{playerCount - remoteSeats.Count - 1} bots.");
            CreateViews();
            if (!chooseSpawns)
            {
                StartMatch(SpawnPlanner.PickSpread(boardView.Board, playerCount), null);
                return;
            }

            // Everyone picks a starting tile in turn order, as offline.
            _seatOrder = TurnTracker.CreateRandomSeatOrder(playerCount, _random);
            _draft = new SpawnDraft(boardView.Board, _seatOrder);
            _spawnClockPicker = 0; _spawnSubmitted = false;
            _botWait = BotTurnStartDelay + BotActionDelay;
            AfterDraftChange();
            DraftChanged?.Invoke();
        }

        /// <summary>Player who joined: this screen is Apostle seat. The match arrives with the host's first snapshot.</summary>
        public void StartOnlineClient(int seat, int seats)
        {
            if (_online == OnlineRole.Offline)
            {
                _pendingSeat = seat; // Start hasn't run yet
                _pendingSeats = seats;
                return;
            }
            if (_online != OnlineRole.Waiting)
                return;

            _online = OnlineRole.Client;
            _turnTimer = null;
            playerCount = Mathf.Clamp(seats, 2, GameConstants.MaxPlayers);
            localApostleId = Mathf.Clamp(seat, 1, playerCount);
            Debug.Log($"MatchController: joined online as Apostle {localApostleId} of {playerCount}.");
            CreateViews();
            ShowOnlineMessage("Waiting for the host...");
        }

        /// <summary>Player who joined: loads the host's latest snapshot. Older or damaged ones are ignored.</summary>
        public void ReceiveSnapshot(byte[] bytes)
        {
            if (_online != OnlineRole.Client)
            {
                if (_online == OnlineRole.Offline)
                    _pendingSnapshot = bytes; // Start hasn't run yet
                return;
            }

            MatchSnapshot snapshot = MatchSnapshot.FromBytes(bytes);
            if (snapshot == null)
            {
                Debug.LogWarning("MatchController: a snapshot from the host could not be read.");
                return;
            }
            if (snapshot.Sequence <= _lastSequence)
                return;
            _lastSequence = snapshot.Sequence;
            NetLag.SnapshotApplied(snapshot.Sequence);

            // The match has started, so the tile is over.
            _draft = null;
            if (CurrentMatch == null)
                CurrentMatch = Match.FromSnapshot(boardView.Board, snapshot);
            else
                CurrentMatch.ApplySnapshot(snapshot);

            // A choice in progress ends when the turn moved on or the card left the hand.
            if (!IsLocalTurn || (HasSelectedCard && !HandContains(SelectedCard))
                || (IsChoosingComboTarget && !HandContains(_comboCard)))
            {
                HasSelectedCard = false;
                IsChoosingComboTarget = false;
            }
            AfterStateChange();
        }

        /// <summary>Host: applies an action sent by the player in this seat (the seat comes from the connection, never from the message).</summary>
        public CommandResult ApplyRemoteCommand(int seat, byte[] bytes)
        {
            if (_online != OnlineRole.Host || CurrentMatch == null || OpeningHandsDealing)
                return CommandResult.Refused;
            if (!MatchCommand.TryDecode(bytes, 0, out MatchCommand command))
                return CommandResult.Malformed;
            // A seat a bot took over is the bot's now; the old player can't fight it for the turn.
            if (seat <= 0 || seat >= _remoteSeat.Length || !_remoteSeat[seat])
                return CommandResult.Refused;

            CommandResult result = MatchCommands.Apply(CurrentMatch, seat, command);
            if (result == CommandResult.Applied)
            {
                _timeoutStreak[seat] = 0; // acting proves they are there
                Debug.Log($"MatchController: Apostle {seat} (online): {command}.");
                LogIfOver();
                AfterMatchChange();
            }
            return result;
        }

        /// <summary>Host: the player in this seat left, so a bot plays it from now on.</summary>
        public void ReleaseSeat(int seat)
        {
            if (seat <= 0 || seat >= _remoteSeat.Length || !_remoteSeat[seat])
                return;
            _remoteSeat[seat] = false;
            _timeoutStreak[seat] = 0;
            _botTurnOwner = -1;
            Debug.Log($"MatchController: Apostle {seat}'s player left. A bot plays that seat now.");
            SeatTakenByBot?.Invoke(seat);
        }

        /// <summary>Client: the host says this seat now has a bot (its player left). Shows the same notice.</summary>
        internal void NoteSeatTakenByBot(int seat)
        {
            if (seat > 0 && seat != localApostleId)
                SeatTakenByBot?.Invoke(seat);
        }

        /// <summary>Host: the pick as numbers to send: pick order, then Q and R of each pick so far.</summary>
        public int[] GetDraftData()
        {
            if (_draft == null || _seatOrder == null)
                return null;
            int count = _seatOrder.Length;
            var data = new List<int>(count * 3);
            for (int i = 0; i < count; i++)
                data.Add(_seatOrder[i]);
            for (int i = 0; i < count; i ++)
            {
                if (!_draft.TryGetPick(_seatOrder[i], out HexCoord tile))
                    break;
                data.Add(tile.Q);
                data.Add(tile.R);
            }
            return data.ToArray();
        }
        /// <summary>Player who joined: rebuilds the host's pick from its order and the picks so far.</summary>
        public void ReceiveDraft(int[] data)
        {
            if (_online != OnlineRole.Client)
            {
                if (_online == OnlineRole.Offline)
                    _pendingDraft = data;
                return;
            }
            // Once the match exists, snapshots take over.
            if (CurrentMatch != null || data == null || data.Length < playerCount)
                return;

            _seatOrder = new int[playerCount];
            System.Array.Copy(data, _seatOrder, playerCount);
            _draft = new SpawnDraft(boardView.Board, _seatOrder);
            for (int i = playerCount; i + 1 < data.Length; i += 2)
            {
                int picker = _draft.CurrentPickerId;
                var tile = new HexCoord(data[i], data[i + 1]);
                if (!_draft.TryPick(tile))
                    return;
                PlaceDisc(picker, tile);
            }

            if (_draft.IsComplete)
            {
                // The host's first snapshot starts the match.
                _draft = null;
                boardView.ClearHighlights();
                ShowOnlineMessage("Starting...");
                return;
            }
            AfterDraftChange();
        }

        /// <summary>Host: a starting tile sent by the player in this seat. False if it is not their pick or not allowed.</summary>
        public bool ApplyRemoteSpawn(int seat, HexCoord tile)
        {
            if (_online != OnlineRole.Host || _draft == null)
                return false;
            if (_draft.CurrentPickerId != seat || !_draft.CanPick(tile))
                return false;
            PickSpawn(tile);
            return true;
        }

        /// <summary>Online client: shows or clears the "host went quiet" notice in the hint area.</summary>
        internal void SetHostStalled(bool stalled)
        {
            if (stalled)
                Hint = "Waiting for the host...";
            else if (CurrentMatch != null)
                Hint = BuildHint();
            else
                return;
            StateChanged?.Invoke();
        }

        /// <summary>Shows a line in the hint area while there is no match to describe.</summary>
        public void ShowOnlineMessage(string message)
        {
            Hint = message;
            StateChanged?.Invoke();
        }

        // True when a remote player, not this machine, sits in the seat (host only).
        private bool IsRemoteSeat(int apostleId) =>
            _online == OnlineRole.Host && apostleId > 0 && apostleId < _remoteSeat.Length && _remoteSeat[apostleId];

        // True when the local Apostle holds the card.
        private bool HandContains(ArcanaId card)
        {
            IReadOnlyList<ArcanaId> hand = CurrentMatch.GetHand(localApostleId);
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i] == card)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Every action of this screen's player goes through here. Offline and on the host it is applied
        /// at once; on a player who joined it is sent to the host, and the next snapshot shows the result.
        /// </summary>
        private CommandResult Submit(MatchCommand command)
        {
            if (IsPaused) return CommandResult.Refused;
            if (IsTutorial && !IsAllowedInTutorial(command))
            {
                StopWalk();
                TutorialActionBlocked?.Invoke();
                return CommandResult.Refused;
            }

            PrepareProfileNote(command);
            if (_online == OnlineRole.Client)
            {
                CommandSubmitted?.Invoke(command);
                NetLag.ActionSent(command.Kind.ToString(), _lastSequence); // times the answer for the stats label
                CommitProfileNote();
                return CommandResult.Applied;
            }

            CommandResult result = MatchCommands.Apply(CurrentMatch, MatchCommands.GetActorId(CurrentMatch), command);
            if (result == CommandResult.Applied)
            {
                CommitProfileNote();
                LogIfOver();
                AfterMatchChange();
            }
            return result;
        }

        // Changing the speed or shake in the Inspector during Play takes effect straight away.
        private void OnValidate()
        {
            MotionStyle.Speed = animationSpeed;
            MotionStyle.ScreenShake = screenShake;
        }

        private void Update()
        {
            if (IsPaused) return;
            AnimateDiscs();
            if (_timeStop != null)
                _timeStop.Hold = (CardsPlaying && !(StrikeDisplay.Active && _strikeWorldLanded)) || IsWorldWaveHeld;
            if (_cinematic != null)
                _cinematic.Hold = CardsPlaying && !StrikeDisplay.Active;
            if (!CardsPlaying && !StrikeDisplay.Active && !HoldEffectsForCutscene)
                PlayNewEffects(); // the card lands first, then its effect shows (after any special card's cutscene)
            UpdateLegendaryCutscene();
            if (MatchCamera.IsIntroPlaying || OpeningHandsDealing)
            {
                CancelBoardPress();
                return; // nobody acts, and no timer runs, until the opening sweep is done
            }
            if (_draft != null)
            {
                UpdateSpawnDraft();
                return;
            }
            if (IsShowingPhaseRotation || MatchCutscene.Active)
            {
                // Nobody acts, and no timer or bot runs, while a special card's cutscene plays.
                CancelBoardPress();
                return;
            }
            UpdateTurnTimer();
            UpdatePendingOnlineMove();
            UpdateWalk();
            UpdatePreMoveCommit();
            RunBots();
            // While the discard list is open, taps on it must not reach the board behind it.
            if (!IsLocalTurn || IsMenuOpen || DiscardViewer.IsAnyOpen)
            {
                CancelBoardPress();
                return;
            }

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            // Right-click cancels card selection. Escape belongs to the pause menu.
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            {
                if (HasSelectedCard || IsChoosingComboTarget)
                    CancelSelection();
            }

            if (keyboard != null && !Application.isMobilePlatform && !HasSelectedCard && !IsChoosingComboTarget)
                for (int direction = 0; direction < HexCoord.DirectionCount; direction++)
                {
                    if (!PcControls.Pressed(keyboard, (PcControls.Action)direction))
                        continue;
                    HexCoord origin = CurrentMatch.CurrentApostle.Position;
                    HexCoord neighbor = PcControls.MoveFromScreen(origin, direction, boardView, Camera.main);
                    if (_legalDestinations.Contains(neighbor))
                    {
                        ClearMoveTarget();
                        TryMove(neighbor);
                    }
                    return;
                }

            if (!TryGetPress(out Vector2 screenPoint))
                return;

            if (!PickTile(screenPoint, out HexCoord tile))
                return;

            ApostleState clicked = CurrentMatch.Battlefield.GetApostleAt(tile);

            // A selected ATK card: clicking a red-ringed Apostle attacks it. Other clicks do nothing.
            if (HasSelectedCard)
            {
                if (clicked != null && IsAttackTarget(clicked))
                    PlayFromHand(SelectedCard, clicked.Id, 0);
                return;
            }

            // Clicking an opponent's disc works for either effect that needs a pick.
            if (IsChoosingComboTarget)
            {
                if (IsComboOpponent(clicked))
                    ChooseComboTarget(clicked.Id);
                return;
            }

            TapTile(tile);
        }

        // The first tap on a tile in reach marks it; a second tap on the same tile moves there.
        // A tap anywhere else picks that tile instead, or (out of reach) clears the mark.
        private void TapTile(HexCoord tile)
        {
            if (_pendingOnlineMove.HasValue)
                return;
            bool inReach = _reachTiles.Contains(tile) || _legalDestinations.Contains(tile);
            if (!inReach)
            {
                // Nothing marked and no Apostle there: the player tried to go somewhere out of reach.
                if (!_hasMoveTarget && CurrentMatch.Battlefield.GetApostleAt(tile) == null)
                    UiSounds.NotAllowed();
                ClearMoveTarget();
                return;
            }
            if (!tapTwiceToMove || (_hasMoveTarget && _moveTarget == tile))
            {
                ClearMoveTarget();
                TryMove(tile);
                return;
            }

            _moveTarget = tile;
            _hasMoveTarget = true;
            // Each step is its own Move; the rules' own shortest path gives the steps.
            _moveTargetCost = CurrentMatch.TryGetPath(tile, _costPath)
                ? _costPath.Count * GameConstants.MoveCapacityCost : 0;
            RedrawMoveMarks();
            StateChanged?.Invoke(); // the Capacity bar shows the cost
            if (_numbers != null)
                _numbers.Show(boardView.GetWorldPosition(tile) + Vector3.up * 0.3f,
                    "Tap again to move", new Color(1f, 1f, 1f, 0.6f), fontScale: 0.72f);
        }

        // Forgets the first tap of a two-tap move.
        private void ClearMoveTarget()
        {
            if (!_hasMoveTarget)
                return;
            _hasMoveTarget = false;
            _moveTargetCost = 0;
            RedrawMoveMarks();
            StateChanged?.Invoke(); // the Capacity bar stops showing the cost
        }

        // The same order as AfterStateChange, so no board layer paints over another.
        private void RedrawMoveMarks()
        {
            boardView.ClearAttackMarks();
            RefreshHighlights();
            RefreshAttackMarks();
        }

        // ---------- Playing cards from the hand (the real UI) ----------

        /// <summary>
        /// Why this card cannot be played right now, or null if it can. Shown when hovering a dimmed card.
        /// </summary>
        public string GetUnplayableReason(ArcanaId card)
        {
            // While someone else plays, a card that can be staged as a pre-move counts as usable (the hand
            // lifts its dimming and lets it be dragged to the queue); ClickCard stages it instead of playing.
            if (!IsLocalTurn)
                return PreMoveReason(card);
            if (IsTutorial && _tutorialAllowed != TutorialActions.All && !IsTutorialCardAvailable(card))
                return "Follow the tutorial step";
            if (CurrentMatch.Engagement == EngagementState.Disengaged)
                return "No more cards after Strike";
            int cap = CardCatalog.Get(card).Cap;
            if (cap > CurrentMatch.CurrentCapacity.Remaining)
                return $"Needs {cap} Capacity";
            return null;
        }

        /// <summary>
        /// A card in the hand was clicked. ATK cards with enemies in reach are selected first, so the
        /// player can click a target; everything else is played straight away.
        /// </summary>
        public void ClickCard(ArcanaId card)
        {
            if (!IsLocalTurn)
            {
                TryStagePreMove(card); // not your turn: a pre-move, played when you press Strike on your turn
                return;
            }
            if (IsChoosingComboTarget)
                return;

            string reason = GetUnplayableReason(card);
            if (reason != null)
            {
                Debug.Log($"MatchController: {CardCatalog.Get(card).Name} can't be played: {reason}.");
                UiSounds.NotAllowed();
                return;
            }

            // Clicking the selected card again deselects it.
            if (HasSelectedCard && SelectedCard == card)
            {
                CancelSelection();
                return;
            }

            CardDefinition definition = CardCatalog.Get(card);
            if (CurrentMatch.Engagement == EngagementState.Engaged || CardAttack.Of(card) == 0)
            {
                PlayFromHand(card, 0, 0);
                return;
            }

            CurrentMatch.GetAttackTargets(_attackTargets);
            if (_attackTargets.Count == 0)
            {
                PlayFromHand(card, 0, 0);
                return;
            }

            // Only one enemy in reach: there is nothing to choose, so attack it straight away.
            if (_attackTargets.Count == 1)
            {
                PlayFromHand(card, _attackTargets[0].Id, 0);
                return;
            }

            HasSelectedCard = true;
            SelectedCard = card;
            AfterStateChange();
        }

        /// <summary>
        /// A card dropped on the play queue is played like a tap on it (ClickCard): an ATK card attacks the only
        /// enemy in reach, or is selected so a red-ringed enemy can be picked when there are several. Other cards,
        /// or an ATK card with no one in reach, go in the queue without attacking.
        /// The queue used to always play with no target, which dropped every card's ATK. Attacks only worked
        /// through a drop anywhere else on the table, which went through ClickCard; that path was removed when the
        /// queue became the only drop target (Docs/Features/drop-target-cue.md).
        /// </summary>
        internal void DropCardOnQueue(ArcanaId card)
        {
            // Dropping the already-selected card must not deselect it (ClickCard toggles on a second tap).
            if (HasSelectedCard && SelectedCard == card)
                return;
            ClickCard(card);
        }

        internal void SetDraggedAttackCard(ArcanaId? card) => _draggedAttackCard = card;

        internal bool IsDraggingAttackCard =>
            _draggedAttackCard.HasValue && CanDropCardOnEnemy(_draggedAttackCard.Value);

        internal static Color AttackTargetColor => BoardView.AttackRingColor(new Color(1f, 0.32f, 0.24f));

        private bool CanDropCardOnEnemy(ArcanaId card) =>
            IsLocalTurn && !IsChoosingComboTarget && GetUnplayableReason(card) == null
            && (CurrentMatch.Engagement == EngagementState.Engaged || CardAttack.Of(card) > 0);

        /// <summary>
        /// A card was dropped over the board. An ATK card dropped on a red-ringed Apostle attacks it
        /// (it becomes the primary target); while Engaged, any card dropped on a target joins the attack.
        /// Returns false if the drop means nothing, so the card goes back to the hand and nothing is spent.
        /// </summary>
        public bool TryDropCardOnBoard(ArcanaId card, Vector2 screenPoint)
        {
            if (!CanDropCardOnEnemy(card))
                return false;
            CurrentMatch.GetAttackTargets(_attackTargets);
            _pickTiles.Clear();
            for (int i = 0; i < _attackTargets.Count; i++)
                _pickTiles.Add(_attackTargets[i].Position);
            if (!boardView.TryPickTile(screenPoint, _pickTiles, out HexCoord tile))
                return false;

            ApostleState apostle = CurrentMatch.Battlefield.GetApostleAt(tile);
            if (apostle == null || !IsAttackTarget(apostle))
                return false;

            if (CurrentMatch.Engagement == EngagementState.Engaged)
            {
                PlayFromHand(card, 0, 0);
                return true;
            }

            PlayFromHand(card, apostle.Id, 0);
            return true;
        }

        /// <summary>Queues the selected card without starting an attack.</summary>
        public void PlaySelectedWithoutAttacking()
        {
            if (HasSelectedCard)
                PlayFromHand(SelectedCard, Match.SupportOnlyTargetId, 0);
        }

        /// <summary>Cancels a selected card or a pending combo target. Nothing is spent.</summary>
        public void CancelSelection()
        {
            HasSelectedCard = false;
            IsChoosingComboTarget = false;
            // Backing out of a target pick stops a pre-move commit; the rest stay staged.
            _committing = false;
            _commitSelecting = false;
            if (CurrentMatch != null)
                AfterStateChange();
        }

        /// <summary>Finishes playing the card waiting for an opponent to be picked.</summary>
        public void ChooseComboTarget(int apostleId)
        {
            if (!IsChoosingComboTarget || !IsLocalTurn)
                return;
            foreach (ApostleState apostle in CurrentMatch.Battlefield.Apostles)
            {
                if (apostle.Id != apostleId || !IsComboOpponent(apostle))
                    continue;
                PlayFromHand(_comboCard, _comboAttackTarget, apostleId);
                return;
            }
        }

        // The tile a tap on the board means, forgiving for fingers (see FillPickableTiles).
        private bool PickTile(Vector2 screenPoint, out HexCoord tile)
        {
            FillPickableTiles();

            // Moving: a tap right on an Apostle's disc means that disc (no move goes there),
            // so it is never pulled onto a move tile next to it.
            if (!HasSelectedCard && !IsChoosingComboTarget && boardView.TryGetTileAtScreen(screenPoint, out tile) && CurrentMatch.Battlefield.GetApostleAt(tile) != null)
                return true;

            return boardView.TryPickTile(screenPoint, _pickTiles, out tile);
        }

        // The tiles a tap can pick right now, so a tap near one of them picks it (see BoardView.TryPickTile):
        // the Apostles in reach while an ATK card is selected, the opponents while picking a combo target,
        // and otherwise the highlighted move tiles.
        private void FillPickableTiles()
        {
            _pickTiles.Clear();
            if (HasSelectedCard)
            {
                CurrentMatch.GetAttackTargets(_attackTargets);
                for (int i = 0; i < _attackTargets.Count; i++)
                    _pickTiles.Add(_attackTargets[i].Position);
            }
            else if (IsChoosingComboTarget)
            {
                IReadOnlyList<ApostleState> apostles = CurrentMatch.Battlefield.Apostles;
                for (int i = 0; i < apostles.Count; i++)
                {
                    if (IsComboOpponent(apostles[i]))
                        _pickTiles.Add(apostles[i].Position);
                }
            }
            else
            {
                // Every tile in reach can be tapped: the far ones start a walk.
                _pickTiles.AddRange(_reachTiles);
            }
        }

        // True when the Apostle is in reach of an attack this turn.
        private bool IsAttackTarget(ApostleState apostle)
        {
            CurrentMatch.GetAttackTargets(_attackTargets);
            return _attackTargets.Contains(apostle);
        }

        // Plays a card from the hand, asking for a combo target first when the card needs one.
        private void PlayFromHand(ArcanaId card, int targetId, int comboTargetId)
        {
            int playerId = CurrentMatch.CurrentApostle.Id;

            if (comboTargetId == 0 && CurrentMatch.NeedsComboTarget(card, targetId))
            {
                // Ask the player who the Nocturne combo should hit, then play the card.
                HasSelectedCard = false;
                IsChoosingComboTarget = true;
                _comboCard = card;
                _comboAttackTarget = targetId;
                AfterStateChange();
                return;
            }

            HasSelectedCard = false;
            IsChoosingComboTarget = false;

            CommandResult result = Submit(MatchCommand.PlayCard(card, targetId, comboTargetId));
            if (result != CommandResult.Applied)
            {
                Debug.Log($"MatchController: {CardCatalog.Get(card).Name} rejected ({result}).");
                if (!IsPaused)
                    UiSounds.NotAllowed();
                AfterStateChange();
                return;
            }

            if (IsOnlineClient)
                AfterStateChange(); // the selection marks go now; the card moves when the host answers
            else
                Debug.Log($"MatchController: Apostle {playerId} played {CardCatalog.Get(card).Name}.");
        }

        // Walks the local Apostle to a tile on its turn.
        public void TryMove(HexCoord destination)
        {
            if (!IsLocalTurn || _pendingOnlineMove.HasValue)
                return;

            // A new tap replaces a walk in progress.
            StopWalk();

            // A tile further away: walk there along the shortest path, one tile at a time.
            if (!_legalDestinations.Contains(destination))
            {
                StartWalk(destination);
                return;
            }

            CommandResult result = Submit(MatchCommand.Move(destination));
            if (result != CommandResult.Applied)
            {
                Debug.Log($"MatchController: move to {destination} rejected ({result}).");
                if (!IsPaused)
                    UiSounds.NotAllowed();
            }
            else
                MarkOnlineMovePending(destination);
        }

        private void MarkOnlineMovePending(HexCoord tile)
        {
            if (!IsOnlineClient)
                return;
            _pendingOnlineMove = tile;
            _pendingOnlineMoveUntil = Time.unscaledTime + WalkStepTimeout;
            boardView.SetMoveTarget(tile, pending: true);
        }

        private void UpdatePendingOnlineMove()
        {
            if (!_pendingOnlineMove.HasValue)
                return;
            if (IsLocalTurn && CurrentMatch.CurrentApostle.Position != _pendingOnlineMove.Value
                && CurrentMatch.Engagement != EngagementState.Engaged && Time.unscaledTime < _pendingOnlineMoveUntil)
                return;
            _pendingOnlineMove = null;
            RedrawMoveMarks();
        }

        // ---------- Walking ----------

        // Plans the walk and takes its first step. Tiles out of reach do nothing (so a copy sends nothing).
        private void StartWalk(HexCoord destination)
        {
            if (!_reachTiles.Contains(destination))
                return;
            if (!CurrentMatch.TryGetPath(destination, _walkPath))
                return;

            _walkIndex = 0;
            _walkTurnKey = TurnTimer.GetTurnKey(CurrentMatch);
            SendWalkStep();
        }

        // Sends the next step as an ordinary Move, so every step costs Capacity and follows the rules.
        private void SendWalkStep()
        {
            HexCoord next = _walkPath[_walkIndex];
            if (Submit(MatchCommand.Move(next)) != CommandResult.Applied)
            {
                Debug.Log($"MatchController: walk step to {next} rejected.");
                StopWalk();
                return;
            }
            _walkIndex++;
            _walkWait = WalkStepTimeout;
            MarkOnlineMovePending(next);
        }

        // Takes the next step once the piece has arrived on the last one. The walk stops if the
        // turn changes, an attack starts, or (online) the host never shows the step.
        private void UpdateWalk()
        {
            if (!IsWalking)
                return;
            if (!IsLocalTurn || TurnTimer.GetTurnKey(CurrentMatch) != _walkTurnKey
                || CurrentMatch.Engagement == EngagementState.Engaged)
            {
                StopWalk();
                return;
            }

            HexCoord arrived = _walkPath[_walkIndex - 1];
            if (CurrentMatch.CurrentApostle.Position != arrived)
            {
                _walkWait -= Time.deltaTime;
                if (_walkWait <= 0f)
                    StopWalk();
                return;
            }
            if (IsPieceGliding(CurrentMatch.CurrentApostle))
                return;

            if (_walkIndex >= _walkPath.Count)
                StopWalk(); // arrived
            else
                SendWalkStep();
        }

        // Stops the step-by-step walk.
        private void StopWalk()
        {
            _walkPath.Clear();
            _walkIndex = 0;
        }

        // True while this Apostle's piece is still sliding to its tile.
        private bool IsPieceGliding(ApostleState apostle)
        {
            IReadOnlyList<ApostleState> apostles = CurrentMatch.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count && i < _views.Count; i++)
            {
                if (apostles[i] == apostle)
                    return _discTargets[i] != _moveTo[i] || _moveElapsed[i] < _moveDuration[i];
            }
            return false;
        }

        // ---------- Tutorial ----------

        // True when this step is one tile closer to the tutorial's move goal.
        private bool IsStepTowardGoal(HexCoord destination)
        {
            HexCoord from = CurrentMatch.CurrentApostle.Position;
            return HexCoord.Distance(destination, _moveGoal) == HexCoord.Distance(from, _moveGoal) - 1;
        }

        private bool IsTutorialCardAvailable(ArcanaId card)
        {
            bool attack = (_tutorialAllowed & TutorialActions.Attack) != 0;
            return (attack || (_tutorialAllowed & TutorialActions.Cards) != 0)
                && TutorialMatch.CanQueueCard(attack, CurrentMatch.AttackCards.Count, card);
        }

        private bool IsAllowedInTutorial(MatchCommand command)
        {
            if (_tutorialAllowed == TutorialActions.All)
                return true;
            switch (command.Kind)
            {
                case CommandKind.Move:
                    if ((_tutorialAllowed & TutorialActions.Move) == 0)
                        return false;
                    return !_hasMoveGoal || IsStepTowardGoal(command.Destination);
                case CommandKind.PlayCard:
                    bool attacking = CurrentMatch.Engagement == EngagementState.Engaged
                        || (command.TargetId != 0 && command.TargetId != Match.SupportOnlyTargetId);
                    return IsTutorialCardAvailable(command.Card)
                        && (_tutorialAllowed & (attacking ? TutorialActions.Attack : TutorialActions.Cards)) != 0;
                case CommandKind.ReturnCard:
                case CommandKind.ReorderQueue:
                    return false;
                case CommandKind.PlayQueued:
                    return (_tutorialAllowed & TutorialActions.ResolveCombo) != 0;
                case CommandKind.Strike:
                    return (_tutorialAllowed & TutorialActions.Attack) != 0 && CurrentMatch.AttackCards.Count == 2;
                case CommandKind.EndTurn:
                    return (_tutorialAllowed & TutorialActions.EndTurn) != 0;
                default:
                    return true;
            }
        }

        /// <summary>
        /// Plays a card from the current Apostle's hand. If attack is true and the card has ATK,
        /// it attacks: the engaged target while Engaged, otherwise the adjacent Apostle with the
        /// lowest Id. comboTargetId is who the Nocturne combo hits if this card triggers it (0 = no pick).
        /// Temporary targeting until the real UI lets the player pick targets.
        /// </summary>
        public void PlayCard(ArcanaId card, bool attack, int comboTargetId)
        {
            if (!IsLocalTurn)
                return;

            int targetId = attack ? 0 : Match.SupportOnlyTargetId;
            if (attack && CardAttack.Of(card) > 0)
            {
                CurrentMatch.GetAttackTargets(_attackTargets);
                if (_attackTargets.Count > 0)
                    targetId = _attackTargets[0].Id;
            }

            // Read before playing: some cards (Temperance) end the turn, so CurrentApostle changes.
            int playerId = CurrentMatch.CurrentApostle.Id;
            CommandResult result = Submit(MatchCommand.PlayCard(card, targetId, comboTargetId));
            if (result != CommandResult.Applied)
            {
                Debug.Log($"MatchController: {CardCatalog.Get(card).Name} rejected ({result}).");
                return;
            }

            if (!IsOnlineClient)
                Debug.Log($"MatchController: Apostle {playerId} played {CardCatalog.Get(card).Name}. " +
                          $"State {CurrentMatch.Engagement}, pending ATK {CurrentMatch.PendingAttack}.");
        }

        /// <summary>Resolves the built-up attack and disengages.</summary>
        public void Strike()
        {
            if (!IsLocalTurn)
                return;
            if (!CurrentMatch.CanStrike)
            {
                Debug.Log("MatchController: there is nothing to strike.");
                return;
            }

            ApostleState attacker = CurrentMatch.CurrentApostle;
            int corruptionBefore = attacker.Corruption;
            if (Submit(MatchCommand.Strike()) != CommandResult.Applied || IsOnlineClient)
                return;

            foreach (StrikeHit hit in CurrentMatch.LastStrikeHits)
            {
                if (hit.BrokeDefense)
                    Debug.Log($"MatchController: Apostle {attacker.Id} hit Apostle {hit.TargetId} with {hit.Attack} ATK " +
                              $"for {hit.Damage} damage (stole {hit.SoulsStolen} Soul).");
                else
                    Debug.Log($"MatchController: {hit.Attack} ATK failed to break Apostle {hit.TargetId}'s DEF.");
            }
            Debug.Log($"MatchController: Apostle {attacker.Id} gained {attacker.Corruption - corruptionBefore} Corruption from the attack.");
        }

        /// <summary>Takes queued card number index back into the hand (a tap on the play queue).</summary>
        public void ReorderQueuedCard(int from, int to)
        {
            if (TryReorderPreMove(from, to)) return;
            if (!IsLocalTurn) return;
            Submit(MatchCommand.ReorderQueue(from, to));
            if (IsOnlineClient) AfterStateChange();
        }

        public void ReturnQueuedCard(int index)
        {
            ReturnQueuedCard(index, null);
        }

        internal void ReturnQueuedCard(int index, RectTransform source)
        {
            if (TryReturnPreMove(index, source))
                return;
            if (!IsLocalTurn || index < 0 || index >= CurrentMatch.AttackCards.Count)
                return;

            if (source != null && Hands != null)
                Hands.TrackQueueReturn(source, CurrentMatch.AttackCards[index], CurrentMatch.AttackCards.Count);
            if (Submit(MatchCommand.ReturnCard(index)) != CommandResult.Applied && Hands != null)
                Hands.ClearQueueReturn();
            if (IsOnlineClient)
                AfterStateChange();
        }

        internal void TryReturnQueueCardToHand(int index, RectTransform source, Vector2 point, Camera camera)
        {
            if (Hands != null && Hands.IsOverYourHand(point, camera))
                ReturnQueuedCard(index, source);
        }

        /// <summary>Resolves the queue using the current position, once movement is settled.</summary>
        public void ResolveQueuedCards()
        {
            if (!IsLocalTurn)
                return;
            if (IsWalking || _pendingOnlineMove.HasValue)
            {
                UiSounds.NotAllowed();
                return;
            }

            if (CurrentMatch.Engagement == EngagementState.Engaged
                || (CurrentMatch.CanStrike && IsAllowedInTutorial(MatchCommand.Strike())))
            {
                Strike();
                return;
            }

            Submit(MatchCommand.PlayQueued());
            if (IsOnlineClient)
                AfterStateChange();
        }

        // Ends the local Apostle's turn.
        public void EndTurn()
        {
            if (!IsLocalTurn)
                return;

            HasSelectedCard = false;
            IsChoosingComboTarget = false;
            Submit(MatchCommand.EndTurn());
            if (IsOnlineClient)
                AfterStateChange();
        }

        // Starts the next Phase in the chosen direction, for the Apostle whose pick it is.
        public void BeginNextPhase(TurnDirection direction)
        {
            if (!IsLocalPhaseChooser)
                return;

            HasSelectedCard = false;
            IsChoosingComboTarget = false;
            Submit(MatchCommand.ChooseDirection(direction));
            if (IsOnlineClient)
                AfterStateChange();
        }

        internal void RefreshAfterPhaseRotation()
        {
            if (CurrentMatch == null)
                return;
            RefreshHighlights();
            RefreshAttackMarks();
            Hint = BuildHint();
            StateChanged?.Invoke();
        }

#if UNITY_EDITOR
        // DEV ONLY. These bypass the rule that the UI never changes Apostle numbers, so they only
        // exist in the Editor, and they will be removed together with DevTurnHud.

        /// <summary>DEV ONLY: changes the current Apostle's Souls to test Awakening.</summary>
        public void DevChangeCurrentSouls(int delta)
        {
            if (!CanAct || IsOnlineClient)
                return;

            ApostleState apostle = CurrentMatch.CurrentApostle;
            if (delta > 0)
                apostle.AddSouls(delta);
            else if (delta < 0)
                apostle.LoseSouls(-delta);

            CurrentMatch.RefreshGameState();
            AfterMatchChange();
        }

        /// <summary>DEV ONLY: gives the current Apostle extra shield.</summary>
        public void DevAddShieldToCurrent(int amount)
        {
            if (!CanAct || IsOnlineClient)
                return;

            CurrentMatch.CurrentApostle.AddShield(amount);
            AfterMatchChange();
        }
#endif

        // ---------- Picking starting tiles ----------

        // Whoever picks now: a person clicks a highlighted edge tile; a bot picks a random one after a pause.
        private void UpdateSpawnDraft()
        {
            if (GameAudio.MusicFadingIn)
                return;
            int picker = _draft.CurrentPickerId;
            if (picker == 0)
                return;

            // The same clock runs on every screen so all can show it; only the host (or an offline game)
            // acts on it. Without it one idle phone would hold up everybody at the start.
            if (_spawnClockPicker != picker)
            {
                // A player who joined sees the picker change without having sent a tile: their time ran out.
                if (_online == OnlineRole.Client && _spawnClockPicker == localApostleId && !_spawnSubmitted)
                    SpawnPickTimedOut?.Invoke();
                _spawnClockPicker = picker;
                _spawnSubmitted = false;
                _spawnClock = SpawnPickSeconds;
            }
            _spawnClock -= Time.deltaTime;
            bool personPicking = _online == OnlineRole.Client
                || picker == localApostleId || IsRemoteSeat(picker);
            if (SpawnPickLimited && personPicking && _spawnClock <= 0f && _online != OnlineRole.Client)
            {
                bool local = picker == localApostleId;
                PickSpawn(_draft.ChooseRandomTile(_botRandom));
                if (local)
                    SpawnPickTimedOut?.Invoke();
                return;
            }

            if (picker != localApostleId)
            {
                // Online, people pick for themselves: wait for them.
                if (_online == OnlineRole.Client || IsRemoteSeat(picker))
                    return;
                _botWait -= Time.deltaTime;
                if (_botWait > 0f)
                    return;
                _botWait = BotActionDelay;
                PickSpawn(_draft.ChooseRandomTile(_botRandom));
                return;
            }

            if (IsMenuOpen || !TryGetPress(out Vector2 screenPoint))
                return;
            if (!boardView.TryPickTile(screenPoint, _legalDestinations, out HexCoord tile))
                return;
            if (!_draft.CanPick(tile))
                return;
            if (_online == OnlineRole.Client)
            {
                _spawnSubmitted = true;
                SpawnSubmitted?.Invoke(tile);
            }
            else
                PickSpawn(tile);
        }

        private Vector2 _tapStart;
        private bool _tapArmed;
        private Finger _boardFinger;
        private int _boardTouchId;
        private double _boardTouchStarted;
        private PointerEventData _boardPointerEvent;
        private EventSystem _boardEventSystem;
        private readonly List<RaycastResult> _boardUiHits = new List<RaycastResult>();

        private void CancelBoardPress()
        {
            _tapArmed = false;
            _boardFinger = null;
        }

        // A board tap fires when the finger lifts without having swiped, so swiping to pan or turn
        // the camera never picks a tile by accident.
        private bool TryGetPress(out Vector2 screenPoint)
        {
            var touches = Touch.activeTouches;
            if (touches.Count != 0 || Application.isMobilePlatform)
            {
                _tapArmed = false;
                return TryGetTouchPress(touches, out screenPoint);
            }

            _boardFinger = null;
            screenPoint = default;
            Pointer pointer = Pointer.current;
            if (pointer == null)
                return false;
            if (pointer.press.wasPressedThisFrame)
            {
                _tapStart = pointer.position.ReadValue();
                _tapArmed = true;
            }
            if (MatchCamera.IsDragging)
                _tapArmed = false;
            if (!_tapArmed || !pointer.press.wasReleasedThisFrame)
                return false;

            _tapArmed = false;
            screenPoint = pointer.position.ReadValue();
            float slop = MatchCamera.TapSlop();
            return (screenPoint - _tapStart).sqrMagnitude <= slop * slop
                && (hud == null || !hud.ContainsScreenPoint(screenPoint))
                && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());
        }

        private bool TryGetTouchPress(UnityEngine.InputSystem.Utilities.ReadOnlyArray<Touch> touches, out Vector2 screenPoint)
        {
            screenPoint = default;
            bool tapped = false;
            bool tracking = false;
            float slop = MatchCamera.TapSlop();
            for (int i = 0; i < touches.Count; i++)
            {
                Touch touch = touches[i];
                if (touch.finger != _boardFinger || touch.touchId != _boardTouchId || touch.startTime != _boardTouchStarted)
                    continue;
                tracking = true;
                if (touch.phase == TouchPhase.Canceled || OverlapsAnotherTouch(touch, touches)
                    || (touch.screenPosition - touch.startScreenPosition).sqrMagnitude > slop * slop)
                    _boardFinger = null;
                else if (touch.phase == TouchPhase.Ended)
                {
                    _boardFinger = null;
                    screenPoint = touch.screenPosition;
                    tapped = !IsTouchOverUi(screenPoint);
                }
                break;
            }
            if (!tracking)
                _boardFinger = null;
            if (_boardFinger != null)
                return tapped;

            foreach (Touch touch in touches)
            {
                if (!touch.began || OverlapsAnotherTouch(touch, touches) || IsTouchOverUi(touch.startScreenPosition))
                    continue;
                _boardFinger = touch.finger;
                _boardTouchId = touch.touchId;
                _boardTouchStarted = touch.startTime;
                break;
            }
            return tapped;
        }

        private static bool OverlapsAnotherTouch(Touch touch, UnityEngine.InputSystem.Utilities.ReadOnlyArray<Touch> touches)
        {
            double end = touch.inProgress ? double.PositiveInfinity : touch.time;
            foreach (Touch other in touches)
                if ((other.finger != touch.finger || other.touchId != touch.touchId || other.startTime != touch.startTime)
                    && other.startTime < end && touch.startTime < (other.inProgress ? double.PositiveInfinity : other.time))
                    return true;
            return false;
        }

        // A cached pointer-over flag can belong to an earlier touch or to a mouse. Test this point directly.
        internal bool IsTouchOverUi(Vector2 point)
        {
            if (hud != null && hud.ContainsScreenPoint(point))
                return true;
            EventSystem events = EventSystem.current;
            if (events == null)
                return false;
            if (_boardPointerEvent == null || _boardEventSystem != events)
            {
                _boardPointerEvent = new PointerEventData(events);
                _boardEventSystem = events;
            }
            _boardPointerEvent.position = point;
            events.RaycastAll(_boardPointerEvent, _boardUiHits);
            foreach (RaycastResult hit in _boardUiHits)
                if (hit.module is UnityEngine.UI.GraphicRaycaster)
                    return true;
            return false;
        }

        // Takes a spawn pick during the draft and moves on to the next picker.
        private void PickSpawn(HexCoord tile)
        {
            int picker = _draft.CurrentPickerId;
            if (!_draft.TryPick(tile))
                return;

            PlaceDisc(picker, tile);
            DraftChanged?.Invoke();

            if (_draft.IsComplete)
            {
                boardView.ClearHighlights();
                // The discs are already in place: the match starts from the same tiles.
                for (int i = 0; i < _views.Count; i++)
                    _views[i].gameObject.SetActive(false);
                StartMatch(_draft.GetSpawnTiles(), _seatOrder);
                return;
            }
            _botWait = BotActionDelay;
            AfterDraftChange();
        }

        // The disc appears on its tile straight away.
        private void PlaceDisc(int picker, HexCoord tile)
        {
            int index = picker - 1;
            Vector3 position = boardView.GetWorldPosition(tile);
            _discTargets[index] = position;
            _discPositions[index] = position;
            _views[index].transform.position = position;
            _views[index].gameObject.SetActive(true);

            FxLibrary fx = FxLibrary.Current;
            if (fx != null && _frameFx != null)
                _frameFx.Play(fx.SpawnFall, position, fx.SpawnFallHeight);
            FrameClip fall = fx != null ? fx.SpawnFall : default;
            StartCoroutine(PlaySpawnLand(fall.HasFrames && fall.Fps > 0f ? fall.Frames.Length / fall.Fps : 0f));

            Debug.Log($"MatchController: Apostle {picker} starts at ({tile.Q}, {tile.R}).");
        }

        // The sound of landing, once the fall has played.
        private static IEnumerator PlaySpawnLand(float delay)
        {
            yield return new WaitForSeconds(delay);
            GameAudio.PlaySfx(Sounds != null ? Sounds.SpawnLand : null);
        }

        // Highlights the tiles the person picking may choose, and says whose pick it is.
        private void AfterDraftChange()
        {
            int picker = _draft.CurrentPickerId;
            bool person = picker == localApostleId;

            if (person)
            {
                _draft.GetLegalTiles(_legalDestinations);
                boardView.SetHighlights(_legalDestinations);
                Hint = $"Choose your starting tile: {PointerVerb} a highlighted tile on the edge of the board.";
            }
            else
            {
                boardView.ClearHighlights();
                Hint = PlayerNames.Get(picker) + " is choosing a starting tile...";
            }
            StateChanged?.Invoke();
        }

        // ---------- Turn timer ----------

        // Counts down whoever acts now. Offline and on the host, running out ends the turn (or keeps
        // the current direction between Phases). A player who joined only shows the count: the host
        // decides, and its next snapshot shows the new turn.
        private void UpdateTurnTimer()
        {
            if (_online == OnlineRole.Client || _turnTimer == null || CurrentMatch == null || StrikeDisplay.Active)
                return;

            int key = TurnTimer.GetTurnKey(CurrentMatch);
            if (!_turnTimer.Tick(key, Time.deltaTime))
                return;

            int actorId = MatchCommands.GetActorId(CurrentMatch);
            MatchCommand command = CurrentMatch.IsAwaitingPhaseStart
                ? MatchCommand.ChooseDirection(CurrentMatch.Turns.Direction)
                : MatchCommand.EndTurn();
            if (actorId == localApostleId)
            {
                HasSelectedCard = false;
                IsChoosingComboTarget = false;
            }

            // Ending the turn resolves queued cards and an engaged attack, so the player is told when it did.
            bool resolved = !CurrentMatch.IsAwaitingPhaseStart
                && (CurrentMatch.AttackCards.Count > 0 || CurrentMatch.Engagement == EngagementState.Engaged);
            if (MatchCommands.Apply(CurrentMatch, actorId, command) != CommandResult.Applied)
                return;
            Debug.Log($"MatchController: Apostle {actorId} ran out of time. {command}.");
            // Only a person's expiry is news; a bot acts long before its clock runs out.
            if (actorId == localApostleId || IsRemoteSeat(actorId))
                TurnTimedOut?.Invoke(actorId, resolved);
            // Online only: the host hands an idle remote seat to a bot after repeated timeouts.
            if (_online == OnlineRole.Host && IsRemoteSeat(actorId) && ++_timeoutStreak[actorId] >= TimeoutsBeforeBot)
                ReleaseSeat(actorId);
            _botTurnOwner = -1;
            LogIfOver();
            AfterMatchChange();
        }

        // ---------- Bots ----------

        // Lets the bot whose turn it is (or who chooses the next Phase's direction) take one action
        // every botActionDelay seconds. If the rules refuse an action, the bot's turn ends, so a bot
        // can never get stuck.
        private void RunBots()
        {
            // Only the host (or an offline game) runs bots; a player who joined just shows the host's snapshots.
            if (CurrentMatch == null || CurrentMatch.IsOver || _online == OnlineRole.Client)
                return;

            int actorId = CurrentMatch.IsAwaitingPhaseStart
                ? CurrentMatch.GetNextPhaseChooserId()
                : CurrentMatch.CurrentApostle != null ? CurrentMatch.CurrentApostle.Id : 0;
            if (actorId == 0)
                return;

            // A new turn: the last bot's action is no longer news, and a bot starts with a longer pause.
            int turnKey = CurrentMatch.IsAwaitingPhaseStart ? -actorId : actorId;
            if (turnKey != _botTurnOwner)
            {
                _botTurnOwner = turnKey;
                _botActionsThisTurn = 0;
                _lastBotAction = string.Empty;
                _botWait = BotTurnStartDelay + BotActionDelay;
            }

            // People play their own seats: this screen's player, and online, the players who joined.
            if (actorId == localApostleId || IsRemoteSeat(actorId))
                return;

            // A bot lets its queued cards finish playing before it does anything else.
            if (CardsPlaying || StrikeDisplay.Active || MatchCutscene.Active)
                return;

            _botWait -= Time.deltaTime;
            if (_botWait > 0f)
                return;
            _botWait = BotActionDelay;

            // In the tutorial the bot only passes (it still picks a direction between Phases),
            // so nothing gets in the way of what is being learned.
            bool lessonPass = IsTutorial && !CurrentMatch.IsAwaitingPhaseStart;
            bool passOnly = lessonPass || ++_botActionsThisTurn > MaxBotActionsPerTurn;
            // Offline matches from the menu use the chosen difficulty; the online host keeps SmartBot.
            _bot ??= MatchSettings.IsSet && !MatchSettings.IsOnline
                ? BotFactory.Create(MatchSettings.Difficulty, System.Environment.TickCount)
                : smartBots ? new SmartBot() : (IBot)new SimpleBot();
            BotAction action = passOnly ? BotAction.EndTurn : _bot.Decide(CurrentMatch);
            if (action.Kind == BotActionKind.None)
                return;

            if (SimpleBot.Apply(CurrentMatch, action))
            {
                _lastBotAction = Describe(action);
                Debug.Log($"MatchController: bot A{actorId}: {action}.");
            }
            else
            {
                Debug.LogWarning($"MatchController: bot A{actorId} tried '{action}' but the rules refused it. Ending its turn.");
                if (CurrentMatch.CurrentApostle != null && !CurrentMatch.IsOver)
                    CurrentMatch.EndTurn();
            }

            // Turns that end on their own (Temperance, The World) mean a new turn: reset the pause.
            if (CurrentMatch.CurrentApostle == null || CurrentMatch.CurrentApostle.Id != actorId)
                _botTurnOwner = -1;

            LogIfOver();
            AfterMatchChange();
        }

#if UNITY_EDITOR
        /// <summary>DEV ONLY: makes this screen belong to the next Apostle.</summary>
        public void DevCycleLocalApostle()
        {
            if (CurrentMatch == null || IsOnline)
                return; // online, each screen keeps its own seat
            int count = CurrentMatch.Battlefield.Apostles.Count;
            localApostleId = localApostleId % count + 1;
            _botTurnOwner = -1;
            CancelSelection();
        }
#endif

        // ---------- Animation ----------

        // A short sentence for the hint line, so you can follow what a bot just did.
        private static string Describe(BotAction action)
        {
            switch (action.Kind)
            {
                case BotActionKind.ChooseDirection:
                    return $"chose the {action.Direction} direction";
                case BotActionKind.Move:
                    return "moved";
                case BotActionKind.PlayCard:
                    string name = CardCatalog.Get(action.Card).Name;
                    return action.TargetId != 0 ? $"played {name} on Apostle {action.TargetId}" : $"played {name}";
                case BotActionKind.QueueCard:
                    // Held back so it joins the attack that follows.
                    return $"queued {CardCatalog.Get(action.Card).Name}";
                case BotActionKind.Strike:
                    return "struck!";
                case BotActionKind.EndTurn:
                    return "ended the turn";
                default:
                    return string.Empty;
            }
        }

        // Glides each piece to its tile, plays the attacker's Strike,
        // and keeps the aura under the Apostle whose turn it is.
        private void AnimateDiscs()
        {
            if (_views.Count == 0)
                return;

            float delta = Time.deltaTime;
            float lunge = 0f;
            AdvanceStrikeSteps();
            if (_lungeIndex >= 0 && !_lungeWaiting)
            {
                _lungeElapsed += delta;
                float t = _lungeElapsed / _lungeDuration;
                if (!_impactDone && t >= ImpactAt)
                {
                    _impactDone = true;
                    Impact();
                }
                if (t >= 1f)
                    EndSwing();
                else
                    lunge = StrikeOffset(t);
            }

            for (int i = 0; i < _views.Count; i++)
            {
                // A new destination: start a move from wherever the piece is now.
                if (_discTargets[i] != _moveTo[i])
                {
                    _moveTo[i] = _discTargets[i];
                    _moveFrom[i] = _discPositions[i];
                    _moveElapsed[i] = 0f;
                    Vector3 travel = _moveTo[i] - _moveFrom[i];
                    float distance = travel.magnitude;
                    _moveDuration[i] = distance < 0.001f ? 0f
                        : MotionStyle.Seconds(Mathf.Clamp(distance / Mathf.Max(0.1f, discMoveSpeed) * 1.6f, 0.35f, 1.1f));
                    if (distance >= 0.001f)
                    {
                        GameAudio.PlaySfx(Sounds != null ? Sounds.Move : null, 0.45f);
                        if (_effects != null && _views[i].gameObject.activeSelf)
                            _effects.MoveDust(_moveFrom[i], travel / distance, apostleDiameter);
                    }
                }

                if (_moveElapsed[i] < _moveDuration[i])
                {
                    _moveElapsed[i] += delta;
                    float u = Mathf.Clamp01(_moveElapsed[i] / _moveDuration[i]);
                    _discPositions[i] = Vector3.Lerp(_moveFrom[i], _moveTo[i], MotionStyle.InOut(u));
                }
                else
                {
                    _discPositions[i] = _discTargets[i];
                }

                Vector3 position = _discPositions[i];
                if (i == _lungeIndex)
                    position += _lungeDirection * lunge;
                _views[i].transform.position = position;
            }

            if (_effects != null)
            {
                IReadOnlyList<ApostleState> apostles = CurrentMatch != null ? CurrentMatch.Battlefield.Apostles : null;
                bool showDragTargets = IsDraggingAttackCard;
                bool showStrikeTargets = IsLocalTurn && CurrentMatch.Engagement == EngagementState.Engaged;
                if (showDragTargets || showStrikeTargets)
                    CurrentMatch.GetAttackTargets(_attackTargets);
                for (int i = 0; i < _views.Count; i++)
                {
                    ApostleState apostle = apostles != null && i < apostles.Count ? apostles[i] : null;
                    bool glow = _defended[i] && _views[i].gameObject.activeSelf;
                    _effects.SetDefenseGlow(i, glow, _views[i].transform.position, BoardView.DefenseRingColor(defenseGlowColor), apostleDiameter * 2.4f);

                    // While picking an opponent, everyone who can be picked gets a pulsing ring:
                    // violet for the Nocturne combo, gold for Wheel of Fortune.
                    bool pickable = _views[i].gameObject.activeSelf && CanChooseComboTarget(apostle);
                    Color pickColor = pickable ? ComboTargetColor : AttackTargetColor;
                    bool attackTarget = (showDragTargets || showStrikeTargets) && _views[i].gameObject.activeSelf
                        && apostle != null && _attackTargets.Contains(apostle);
                    _views[i].SetAttackTargetGlow(showDragTargets && attackTarget ? AttackTargetColor : Color.clear);
                    bool primaryTarget = showStrikeTargets && apostle != null && CurrentMatch.EngagedTargetId == apostle.Id;
                    _effects.SetPickRing(i, pickable || attackTarget, _views[i].transform.position, pickColor,
                        apostleDiameter * (primaryTarget && !pickable ? 3.05f : attackTarget ? 2.65f : 2.2f));
                }

                bool aura = _auraIndex >= 0 && _auraIndex < _views.Count && _views[_auraIndex].gameObject.activeSelf;
                _effects.SetAura(aura, aura ? _views[_auraIndex].transform.position : Vector3.zero,
                    aura ? ApostleColors.Get(_auraIndex + 1) : Color.clear, apostleDiameter * 2f);
            }
        }

        // The attacker's offset along the line of attack: it draws back, holds for a breath, strikes fast,
        // then returns slowly. No bounce.
        private float StrikeOffset(float t)
        {
            if (t < WindUpEnd)
                return -0.35f * lungeDistance * MotionStyle.Out(t / WindUpEnd);
            if (t < ImpactAt)
                return Mathf.Lerp(-0.35f * lungeDistance, lungeDistance, MotionStyle.In((t - WindUpEnd) / (ImpactAt - WindUpEnd)));
            return lungeDistance * (1f - MotionStyle.InOut((t - ImpactAt) / (1f - ImpactAt)));
        }

        // A Strike just happened (by a button, a bot, or automatically at End Turn): the attacker lunges.
        private void DetectStrike()
        {
            bool hasQueuedCards = CurrentMatch.AttackCards.Count > 0;
            IReadOnlyList<StrikeHit> hits = CurrentMatch.LastStrikeHits;
            if (_hadQueuedCards && !hasQueuedCards && hits.Count > 0)
            {
                int attacker = IndexOfApostle(_engagedAttackerId);
                int target = IndexOfApostle(hits[0].TargetId);
                if (attacker >= 0 && target >= 0)
                {
                    Vector3 direction = _discTargets[target] - _discTargets[attacker];
                    _lungeDirection = direction.sqrMagnitude > 0f ? direction.normalized : Vector3.zero;
                    _lungeIndex = attacker;
                    _lungeElapsed = 0f;
                    _impactDone = false;
                    _impactViews.Clear();
                    for (int h = 0; h < hits.Count; h++)
                    {
                        int hit = IndexOfApostle(hits[h].TargetId);
                        _impactViews.Add(hit < _views.Count ? hit : -1);
                    }
                    _lungeWaiting = true; // AdvanceStrikeSteps swings as each card lands
                    BeginStrikeSteps(hits);
                }
            }

            _hadQueuedCards = hasQueuedCards;
            if (hasQueuedCards)
            {
                _engagedAttackerId = CurrentMatch.CurrentApostle.Id;
                _engagedCards.Clear();
                _engagedCards.AddRange(CurrentMatch.AttackCards);
            }
        }

        // Position of an Apostle in the battlefield list, or -1.
        private int IndexOfApostle(int id)
        {
            IReadOnlyList<ApostleState> apostles = CurrentMatch.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                if (apostles[i].Id == id)
                    return i;
            }
            return -1;
        }

        // Rising numbers for whatever changed since the last update: crimson damage, green healing,
        // gold Souls and violet Corruption. After a Strike they wait for its impact.
        private void ShowStatChanges()
        {
            if (StrikeDisplay.Active)
                return; // FinishStrike shows what is left
            float delay = Hands != null ? Hands.PlaySecondsLeft : 0f;
            IReadOnlyList<ApostleState> apostles = CurrentMatch.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count && i < _lastVessel.Length; i++)
            {
                ApostleState apostle = apostles[i];
                int vessel = apostle.Vessel - _lastVessel[i];
                int corruption = apostle.Corruption - _lastCorruption[i];
                if (_statsTaken && !apostle.IsEliminated)
                {
                    if (vessel > 0)
                        PlayArcanaOnPiece(ArcanaEffect.Heal, _views[i], delay: delay);
                    if (corruption < 0)
                        PlayArcanaOnPiece(ArcanaEffect.Purify, _views[i], delay: delay + (vessel > 0 ? 0.2f : 0f));
                }
                if (_statsTaken && _numbers != null)
                {
                    Vector3 above = _discTargets[i] + new Vector3(0f, 0.45f, -2f); // in front of the standing pieces
                    int line = 0;
                    if (vessel != 0)
                        _numbers.Show(above + Vector3.up * (0.4f * line++), vessel > 0 ? $"+{vessel}" : vessel.ToString(),
                            vessel > 0 ? new Color(0.50f, 0.85f, 0.60f) : new Color(0.90f, 0.14f, 0.18f), delay);
                    int souls = apostle.Souls - _lastSouls[i];
                    if (souls != 0)
                        _numbers.Show(above + Vector3.up * (0.4f * line++), souls > 0 ? $"+{souls} Soul" : $"{souls} Soul",
                            new Color(0.95f, 0.78f, 0.35f), delay);
                    if (corruption != 0)
                        _numbers.Show(above + Vector3.up * (0.4f * line), corruption > 0 ? $"+{corruption} Corr" : $"{corruption} Corr",
                            new Color(0.68f, 0.42f, 0.95f), delay);
                }
                _lastVessel[i] = apostle.Vessel;
                _lastSouls[i] = apostle.Souls;
                _lastCorruption[i] = apostle.Corruption;
            }
            _statsTaken = true;
        }

        // Logs the winner once, so a finished match shows up in the Console.
        private void LogIfOver()
        {
            if (CurrentMatch.IsOver)
                Debug.Log($"MatchController: match over. Winner {CurrentMatch.WinnerId} ({CurrentMatch.EndReason}).");
        }

        // The match itself changed: online, the host sends everyone a snapshot; then the screen updates.
        private void AfterMatchChange()
        {
            MatchChanged?.Invoke();
            AfterStateChange();
        }

        // The order matters: clear the attack marks first and set them last,
        // so no board layer paints over another.
        private void AfterStateChange()
        {
            PrunePreMoves(); // first, so the hands and the queue never show a staged card that is gone
            boardView.ClearAttackMarks();
            DetectStrike(); // first: a Strike holds its eliminations back from SyncViews
            SyncViews();
            boardView.ShowSpecialTiles(CurrentMatch.Battlefield.Specials.Active);
            if (!StrikeDisplay.Active)
                boardView.ShowAscensionTile(CurrentMatch.Ascension.HasAwakened, CurrentMatch.Ascension.Tile);
            RefreshHighlights();
            RefreshAttackMarks();
            SaveProfileIfOver();
            Hint = BuildHint();
            StateChanged?.Invoke();
            ShowStatChanges(); // after the hands, which have just lined up any cards to play
        }

        // The hands on the table (found once: they are made with the scene).
        private TableHandsView Hands
        {
            get
            {
                if (_hands == null && !_handsSearched)
                {
                    _hands = FindAnyObjectByType<TableHandsView>();
                    _handsSearched = true;
                }
                return _hands;
            }
        }

        private bool OpeningHandsDealing => Hands != null && Hands.IsDealingOpeningHand;

        // True while queued cards are still being shown one by one.
        private bool CardsPlaying => Hands != null && Hands.IsPlayingCards;

        // The one-line hint under the HUD telling the player what to do next.
        private string BuildHint()
        {
            Match match = CurrentMatch;
            if (match.IsOver)
                return string.Empty;
            if (match.IsAwaitingPhaseStart)
                return IsLocalPhaseChooser
                    ? "Phase over: you choose the turn direction."
                    : $"Phase over: Apostle {match.GetNextPhaseChooserId()} chooses the turn direction.";
            if (!IsLocalTurn)
            {
                if (match.CurrentApostle == null)
                    return string.Empty;
                string who = PlayerNames.Get(match.CurrentApostle.Id);
                return _lastBotAction.Length > 0 ? $"{who} {_lastBotAction}" : $"{who} is playing...";
            }
            if (IsChoosingComboTarget)
                return _comboCard == ArcanaId.WheelOfFortune
                    ? $"Wheel of Fortune: choose any opponent to swap a random card with ({PointerVerb} their portrait or piece). {CancelWords}."
                    : $"Nocturne combo! Choose an opponent to gain +1 Corruption ({PointerVerb} their portrait or piece). {CancelWords}.";
            if (HasSelectedCard)
                return (Application.isMobilePlatform ? "Tap" : "Click") + " a marked Apostle to attack (everyone adjacent is hit), or play it without attacking.";
            if (match.Engagement == EngagementState.Engaged)
                return "Engaged: add cards, or Strike. The ATK is divided between everyone adjacent.";
            if (match.Engagement == EngagementState.Disengaged)
                return "Attack done: you can still move, or end your turn.";
            // The discard pile is no longer a drop target: cards go onto the play queue.
            return "Drag a card onto the play queue, or onto a marked enemy to attack.";
        }

        // Phones have no mouse, so the hints say tap and Cancel there.
        private static string PointerVerb => Application.isMobilePlatform ? "tap" : "click";
        private static string CancelWords => Application.isMobilePlatform ? "Tap Cancel to stop" : "Right-click to cancel";

        // Copies the match state onto the pieces, panels and marks on screen.
        private void SyncViews()
        {
            _auraIndex = -1;
            AscensionTracker ascension = CurrentMatch.Ascension;
            IReadOnlyList<ApostleState> apostles = CurrentMatch.Battlefield.Apostles;
            int timeStopper = CurrentMatch.IsOver ? 0 : CurrentMatch.TimeStopOwnerId;
            Vector3 timeStopCenter = Vector3.zero;
            for (int i = 0; i < apostles.Count; i++)
            {
                ApostleState apostle = apostles[i];
                ApostleView view = _views[i];

                // Discs slide to their tile (see AnimateDiscs); one coming back into view just appears there.
                bool wasShown = view.gameObject.activeSelf;
                // A Strike can delay a visible Apostle's death, but must never revive an earlier casualty.
                bool gone = apostle.IsEliminated && (!StrikeDisplay.Active || !wasShown);
                if (wasShown && gone)
                {
                    PlayOnBoard(FxLibrary.Current != null ? FxLibrary.Current.Death : default, view.transform.position, null,
                        AvatarTint(apostle.Id));
                    GameAudio.PlaySfx(Sounds != null ? Sounds.Death : null);
                }
                view.gameObject.SetActive(!gone);
                _discTargets[i] = boardView.GetWorldPosition(apostle.Position);
                if (!wasShown)
                {
                    _discPositions[i] = _discTargets[i];
                    view.transform.position = _discTargets[i];
                }
                if (i < _defended.Length)
                {
                    bool defended = !gone && StrikeDisplay.ShownDefense(apostle) > 0
                        && (!CurrentMatch.IsOver || StrikeDisplay.Active);
                    if (!StrikeDisplay.Active && _defended[i] && !defended && !apostle.IsEliminated && !CurrentMatch.IsOver)
                        GameAudio.PlaySfx(Sounds != null ? Sounds.ShieldBreak : null);
                    _defended[i] = defended;
                }

                // No size pop for the Apostle whose turn it is: a slow aura under its piece instead.
                view.SetActiveTurn(false);
                view.SetCorruption(StrikeDisplay.ShownCorruption(apostle));
                view.SetFrozen(timeStopper != 0 && apostle.Id != timeStopper);
                if (apostle.Id == timeStopper)
                    timeStopCenter = _discTargets[i];
                if (apostle == CurrentMatch.CurrentApostle && !CurrentMatch.IsOver)
                    _auraIndex = i;
                view.SetAwakened(ascension.HasAwakened && apostle.Id == ascension.AwakenedId);
            }
            if (_timeStop != null)
                _timeStop.Set(timeStopper != 0, timeStopCenter);
            PlayNewLegendary(apostles);
            PlayTurnSounds(ascension);
        }

        private static SoundLibrary Sounds => SoundLibrary.Current;

        // The moments only noticed by comparing with the last look: someone Awakens, your turn starts.
        private void PlayTurnSounds(AscensionTracker ascension)
        {
            if (StrikeDisplay.Active)
                return; // FinishStrike looks again once the last card has landed
            if (ascension.HasAwakened && !_wasAwakened)
                GameAudio.PlaySfx(Sounds != null ? Sounds.Awaken : null);
            // The race for the Ascension tile gets its own track; losing the Awakening (Souls drop below 20)
            // returns to the match music. Not once the match is over: the result screen owns the music then.
            if (ascension.HasAwakened != _wasAwakened && Sounds != null && !CurrentMatch.IsOver)
                GameAudio.PlayMusic(ascension.HasAwakened && Sounds.AscensionMusic != null
                    ? Sounds.AscensionMusic : Sounds.MatchMusic, 1.5f);
            _wasAwakened = ascension.HasAwakened;

            int turnId = CanAct ? CurrentMatch.CurrentApostle.Id : 0;
            if (turnId != _lastTurnId && IsLocalTurn)
            {
                GameAudio.PlaySfx(Sounds != null ? Sounds.TurnStart : null);
                Haptics.Pulse(25); // once per turn: _lastTurnId only changes when the turn does
            }
            _lastTurnId = turnId;
        }

        // Plays what has happened to the Apostles since the last look, on each of them.
        private void PlayNewEffects(int limit = int.MaxValue)
        {
            if (CurrentMatch == null)
                return;
            int count = CurrentMatch.EffectCount;
            IReadOnlyList<MatchEffect> recent = CurrentMatch.RecentEffects;
            if (count < _seenEffects || count - _seenEffects > MaxEffectBacklog)
                _seenEffects = count;

            int played = 0;
            for (int i = recent.Count - (count - _seenEffects); i < recent.Count && played < limit; i++, played++)
            {
                MatchEffect effect = recent[i];
                int index = IndexOfApostle(effect.ApostleId);
                if (index >= 0 && index < _views.Count)
                {
                    PlayRecordedEffect(effect.Kind, _views[index]);
                    switch (effect.Kind)
                    {
                        case MatchEffectKind.HealTile: FlyStat(index, effect.ApostleId, SpecialTileType.Heal, effect.Amount); break;
                        case MatchEffectKind.SoulTile: FlyStat(index, effect.ApostleId, SpecialTileType.Soul, effect.Amount); break;
                        case MatchEffectKind.PurifyTile: FlyStat(index, effect.ApostleId, SpecialTileType.Purify, effect.Amount); break;
                    }
                }
                GameAudio.PlaySfx(SoundFor(effect.Kind));
                if (effect.ApostleId == ViewerId)
                    MatchNarration.TileUsed(effect.Kind);
            }
            _seenEffects += played;
        }

        private void FlyStat(int sourceIndex, int recipientId, SpecialTileType type, int amount,
            int firstChip = 0, float delay = 0f)
        {
            if (_matchHud == null)
                _matchHud = FindAnyObjectByType<MatchHud>();
            if (_matchHud != null)
                _matchHud.FlyStat(_discTargets[sourceIndex] + Vector3.back * 0.45f, recipientId, type, amount, firstChip, delay);
        }

        private void PlayRecordedEffect(MatchEffectKind kind, ApostleView piece)
        {
            FxLibrary fx = FxLibrary.Current;
            FrameClip fallback = default;
            switch (kind)
            {
                case MatchEffectKind.Buff:
                    if (!PlayArcanaOnPiece(ArcanaEffect.Buff, piece) && fx != null)
                        fallback = fx.BuffEffect;
                    break;
                case MatchEffectKind.Debuff:
                case MatchEffectKind.Corrupt:
                    if (!PlayArcanaOnPiece(ArcanaEffect.Debuff, piece) && fx != null)
                        fallback = kind == MatchEffectKind.Corrupt ? fx.CorruptionAura : fx.DebuffEffect;
                    break;
                // Both tiles and cards use the actual change in Vessel or Corruption.
                case MatchEffectKind.HealTile:
                case MatchEffectKind.PurifyTile:
                    if ((_frameFx == null || !_frameFx.HasArcanaEffects) && fx != null)
                        fallback = kind == MatchEffectKind.HealTile ? fx.HealAura : fx.PurifyAura;
                    break;
                default:
                    if (fx != null)
                        fallback = fx.SoulPick;
                    break;
            }
            PlayOnBoard(fallback, piece.transform.position, piece.transform, Color.white);
        }

        private static AudioClip SoundFor(MatchEffectKind kind)
        {
            SoundLibrary sounds = Sounds;
            if (sounds == null)
                return null;
            switch (kind)
            {
                case MatchEffectKind.Buff: return sounds.Buff;
                case MatchEffectKind.Debuff: return sounds.Debuff;
                case MatchEffectKind.Corrupt: return sounds.Corrupt;
                case MatchEffectKind.HealTile: return sounds.Heal;
                case MatchEffectKind.PurifyTile: return sounds.Purify;
                default: return sounds.SoulGained;
            }
        }

        // Aura colours shown behind your piece while a card is dragged over the play queue.
        private static readonly Color AuraSlash = new Color(0.95f, 0.3f, 0.3f);    // attacks: red
        private static readonly Color AuraHeal = new Color(0.4f, 0.95f, 0.5f);     // healing: green
        private static readonly Color AuraPurify = new Color(0.75f, 0.9f, 1f);     // cleansing: pale blue-white
        private static readonly Color AuraBuff = UiKit.GoldBright;                 // boosts: gold
        private static readonly Color AuraDebuff = new Color(0.7f, 0.35f, 0.95f);  // curses: purple

        /// <summary>
        /// Plays the card's effect animation once on your piece in its preview form (shorter, see-through), so
        /// hovering or dragging a card shows what it will do. TableHandsView repeats it while the card is held.
        /// </summary>
        internal void PlayCardPreviewOnAvatar(ArcanaId card)
        {
            if (StrikeDisplay.Active)
                return; // a Strike is playing on the board; a preview would muddle its hits
            ApostleView piece = GetPieceView(ViewerId);
            if (piece == null || !piece.gameObject.activeInHierarchy)
                return;
            PlayArcanaOnPiece(EffectOf(card), piece, preview: true);
        }

        // Tints your piece with the card's colour while it is dragged over the queue; null clears it.
        internal void ShowCardAuraOnAvatar(ArcanaId? card)
        {
            ApostleView piece = GetPieceView(ViewerId);
            if (piece == null)
                return;
            if (!card.HasValue)
            {
                piece.SetPreviewAura(null, ArcanaEffect.Slash);
                return;
            }
            if (!piece.gameObject.activeInHierarchy)
                return;

            ArcanaEffect effect = EffectOf(card.Value);
            switch (effect)
            {
                case ArcanaEffect.Slash: piece.SetPreviewAura(AuraSlash, effect); break;
                case ArcanaEffect.Heal: piece.SetPreviewAura(AuraHeal, effect); break;
                case ArcanaEffect.Purify: piece.SetPreviewAura(AuraPurify, effect); break;
                case ArcanaEffect.Debuff: piece.SetPreviewAura(AuraDebuff, effect); break;
                default: piece.SetPreviewAura(AuraBuff, effect); break;
            }
        }

        private static ArcanaEffect EffectOf(ArcanaId card)
        {
            switch (card)
            {
                case ArcanaId.Empress:
                case ArcanaId.Star:
                case ArcanaId.Sun:
                case ArcanaId.Judgement:
                    return ArcanaEffect.Heal;
                case ArcanaId.Fool:
                case ArcanaId.Strength:
                    return ArcanaEffect.Purify;
                case ArcanaId.Justice:
                case ArcanaId.Devil:
                case ArcanaId.Tower:
                case ArcanaId.Moon:
                    return ArcanaEffect.Debuff;
                case ArcanaId.World: // an attack card, so it previews as one
                case ArcanaId.Magician:
                case ArcanaId.Chariot:
                case ArcanaId.Emperor:
                case ArcanaId.Lovers:
                case ArcanaId.Death:
                    return ArcanaEffect.Slash;
                default:
                    return ArcanaEffect.Buff;
            }
        }

        private bool PlayArcanaOnPiece(ArcanaEffect effect, ApostleView piece, bool preview = false,
            bool flip = false, float delay = 0f)
        {
            if (_frameFx == null || !piece.gameObject.activeInHierarchy)
                return false;

            AvatarSkin skin = AvatarSkin.Current;
            float height = skin != null ? skin.Height : 1.1f;
            Transform anchor = piece.transform;
            if (effect == ArcanaEffect.Clock)
            {
                Camera cam = Camera.main;
                Vector3 up = cam != null ? cam.transform.up : Vector3.up;
                return _frameFx.PlayArcana(effect, anchor.position + up * (height * 0.55f), height * 1.45f,
                    preview: preview);
            }
            return _frameFx.PlayArcana(effect, anchor.position, height * 1.6f, anchor, preview, flip, delay);
        }

        // Effect art is drawn at the avatar's pixel size, so a frame scales with the avatar.
        private void PlayOnBoard(FrameClip clip, Vector3 position, Transform follow, Color tint)
        {
            if (_frameFx == null || !clip.HasFrames)
                return;
            AvatarSkin skin = AvatarSkin.Current;
            float avatarHeight = skin != null ? skin.Height : 1.1f;
            float height = clip.Frames[0].rect.height / AvatarFramePixels * avatarHeight;
            _frameFx.Play(clip, position, height, tint, FrameFx.OverPieces, follow);
        }

        // Grey avatar art tinted the way this Apostle's piece is.
        private static Color AvatarTint(int apostleId)
        {
            AvatarSkin skin = AvatarSkin.Current;
            return skin != null ? skin.Tinted(ApostleColors.Get(apostleId)) : Color.white;
        }

        // A legendary card has resolved since the last look: its moment plays from whoever played it.
        private void PlayNewLegendary(IReadOnlyList<ApostleState> apostles)
        {
            int plays = CurrentMatch.LegendaryPlayCount;
            if (plays > _seenLegendaryPlays && _cinematic != null
                && !(StrikeDisplay.Active && _engagedCards.Contains(CurrentMatch.LastLegendaryCard)))
            {
                for (int i = 0; i < apostles.Count; i++)
                {
                    if (apostles[i].Id != CurrentMatch.LastLegendaryPlayerId)
                        continue;
                    // If the screen is busy, the World's wave still follows the match state on its own.
                    if (!BeginLegendaryCutscene(CurrentMatch.LastLegendaryCard, apostles[i].Id, _discTargets[i])
                        && CurrentMatch.LastLegendaryCard != ArcanaId.World)
                        _cinematic.Play(CurrentMatch.LastLegendaryCard, _discTargets[i]);
                }
            }
            _seenLegendaryPlays = plays;
        }

        // Moves and attack marks are only shown to the player whose turn it is on this screen.
        // The faint tint is everywhere the Apostle can still walk this turn; the bright one is the next step.
        private void RefreshHighlights()
        {
            if (IsLocalTurn)
            {
                CurrentMatch.GetLegalDestinations(_legalDestinations);
                CurrentMatch.GetReachableTiles(_reachTiles);
            }
            else
            {
                _legalDestinations.Clear();
                _reachTiles.Clear();
            }

            // Highlights go first, so the reach tint starts from each tile's own look.
            boardView.ClearHighlights();
            boardView.SetReach(_reachTiles);
            if (_legalDestinations.Count > 0)
                boardView.SetHighlights(_legalDestinations);

            // A marked tile that is no longer in reach (moved, or the turn ended) loses its mark.
            if (_hasMoveTarget && !_reachTiles.Contains(_moveTarget) && !_legalDestinations.Contains(_moveTarget))
                _hasMoveTarget = false;
            if (_hasMoveTarget)
                boardView.SetMoveTarget(_moveTarget);
            else if (IsLocalTurn && _pendingOnlineMove.HasValue
                && CurrentMatch.CurrentApostle.Position != _pendingOnlineMove.Value)
                boardView.SetMoveTarget(_pendingOnlineMove.Value, pending: true);
        }

        // Redraws the red marks under Apostles the local player can attack.
        private void RefreshAttackMarks()
        {
            if (IsLocalTurn)
                CurrentMatch.GetAttackTargets(_attackTargets);
            else
                _attackTargets.Clear();
            _attackTiles.Clear();
            for (int i = 0; i < _attackTargets.Count; i++)
                _attackTiles.Add(_attackTargets[i].Position);
            boardView.SetAttackMarks(_attackTiles);
        }
    }
}
