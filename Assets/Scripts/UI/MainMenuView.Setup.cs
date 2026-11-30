using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    /// <summary>The Match Setup popup that PLAY opens: how many bots, how hard, and the turn timer.</summary>
    public sealed partial class MainMenuView
    {
        private const string SetupBotsKey = "setupBots";
        private const string SetupDifficultyKey = "setupDifficulty";
        private const string SetupTurnKey = "setupTurnSeconds";

        // A first-time player gets the shortest match; the pick is remembered after the first Start.
        private const int DefaultBots = 1;
        private const int MinBots = 1;
        private const int DefaultTurnSeconds = 45;

        private static readonly BotDifficulty[] SetupDifficulties = { BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard };
        private static readonly string[] SetupDifficultyNames = { "Easy", "Normal", "Hard" };
        private static readonly string[] SetupDifficultyHints =
        {
            "Bots play simply. Good for learning.",
            "Bots mix careful and careless turns.",
            "Bots plan every turn.",
        };
        private static readonly int[] SetupTurnOptions = { 30, 45, 60, 0 }; // 0 = no timer
        private static readonly string[] SetupTurnNames = { "30s", "45s", "60s", "No timer" };

        private bool _setupLoaded;
        private int _setupBots = DefaultBots;
        private BotDifficulty _setupDifficulty = BotDifficulty.Normal;
        private int _setupTurnSeconds = DefaultTurnSeconds;
        private TMP_Text _setupBotsCount;
        private TMP_Text _setupBotsLine;
        private TMP_Text _setupLengthLine;
        private TMP_Text _setupDifficultyLine;
        private readonly TMP_Text[] _setupDifficultyChoices = new TMP_Text[3];
        private readonly TMP_Text[] _setupTurnChoices = new TMP_Text[4];

        // Opens the popup. Choices are read from PlayerPrefs only once per session (when it is built), so an
        // outside tap that closes the popup keeps what the player had picked instead of undoing it.
        private void OpenSetup()
        {
            if (!_setupLoaded)
                LoadSetup();
            ShowSetup();
            _setupPopup.transform.SetAsLastSibling();
            _setupPopup.SetActive(true);
        }

        private void CancelSetup() => _setupPopup.SetActive(false);

        // Start: remember the choices and play. The tutorial offer already came before this popup.
        private void StartSetup()
        {
            SaveSetup();
            PlayWithSetup();
        }

        // Starts the match with the popup's choices: you plus the bots fill the seats.
        private void PlayWithSetup()
        {
            MatchSettings.Set(_setupBots + 1, true, _setupDifficulty, _setupTurnSeconds);
            SceneManager.LoadScene(gameSceneName);
        }

        // Bad stored values (an old build, edited prefs) fall back to the defaults.
        private void LoadSetup()
        {
            _setupLoaded = true;

            int bots = PlayerPrefs.GetInt(SetupBotsKey, DefaultBots);
            _setupBots = bots >= MinBots && bots <= GameConstants.MaxPlayers - 1 ? bots : DefaultBots;

            int difficulty = PlayerPrefs.GetInt(SetupDifficultyKey, (int)BotDifficulty.Normal);
            _setupDifficulty = System.Enum.IsDefined(typeof(BotDifficulty), difficulty)
                ? (BotDifficulty)difficulty : BotDifficulty.Normal;

            int seconds = PlayerPrefs.GetInt(SetupTurnKey, DefaultTurnSeconds);
            _setupTurnSeconds = System.Array.IndexOf(SetupTurnOptions, seconds) >= 0 ? seconds : DefaultTurnSeconds;
        }

        private void SaveSetup()
        {
            PlayerPrefs.SetInt(SetupBotsKey, _setupBots);
            PlayerPrefs.SetInt(SetupDifficultyKey, (int)_setupDifficulty);
            PlayerPrefs.SetInt(SetupTurnKey, _setupTurnSeconds);
            PlayerPrefs.Save();
        }

        private void ChangeSetupBots(int delta)
        {
            _setupBots = Mathf.Clamp(_setupBots + delta, MinBots, GameConstants.MaxPlayers - 1);
            ShowSetup();
        }

        // Updates the title, count, summary line and which toggle buttons look picked.
        private void ShowSetup()
        {
            if (_setupBotsCount == null)
                return;
            _setupBotsCount.text = _setupBots.ToString();
            _setupBotsLine.text = $"You and {_setupBots} {(_setupBots == 1 ? "bot" : "bots")} · {_setupBots + 1} Apostles";
            // More bots means more turns between yours, so the count maps to a plain-words length.
            _setupLengthLine.text = _setupBots == 1 ? "Short match" : _setupBots <= 3 ? "Medium match" : "Long match";
            for (int i = 0; i < SetupDifficulties.Length; i++)
            {
                bool picked = SetupDifficulties[i] == _setupDifficulty;
                StyleSetupChoice(_setupDifficultyChoices[i], picked);
                if (picked)
                    _setupDifficultyLine.text = SetupDifficultyHints[i];
            }
            for (int i = 0; i < SetupTurnOptions.Length; i++)
                StyleSetupChoice(_setupTurnChoices[i], SetupTurnOptions[i] == _setupTurnSeconds);
        }

        // Picked = gold Primary, otherwise Secondary (same look as the lobby's timer picker).
        private static void StyleSetupChoice(TMP_Text choice, bool picked)
        {
            Kit.StyleButton(choice.transform.parent.GetComponent<Button>(),
                picked ? Kit.ButtonStyle.Primary : Kit.ButtonStyle.Secondary, distinguishMenuStyles: true);
            choice.color = picked ? Kit.GoldBright : Kit.Text;
        }

        // A dimmed cover (tap outside = cancel) with a panel on it, from the shared popup builder.
        private void BuildSetupPopup()
        {
            // Rows are 72 tall (about 7 mm on a phone at 1.5 screen px per design px). Content spans
            // x 40 to 600 so every row ends on the same right edge.
            PopupKit.Popup popup = PopupKit.Create(_root, "SetupPopup", "Match Setup", new Vector2(640f, 526f), CancelSetup);
            _setupPopup = popup.Cover;
            RectTransform panel = popup.Panel;

            // Bots: a count stepper with a plain-words line under it.
            SetupRowLabel(panel, "Bots", 76f);
            _setupBotsCount = BuildStepper(panel, 424f, 82f, ChangeSetupBots); // 176 wide, ends at x 600
            _setupBotsLine = Kit.Label(panel, "BotsLine", "", Kit.Readable(18f), Kit.Inter, Kit.Muted, TextAlignmentOptions.Right);
            Kit.At(_setupBotsLine.rectTransform, 40f, 148f, 560f, 32f);
            _setupLengthLine = Kit.Label(panel, "LengthLine", "", Kit.Readable(15f), Kit.Inter, Kit.Muted, TextAlignmentOptions.Right);
            Kit.At(_setupLengthLine.rectTransform, 40f, 180f, 560f, 24f);

            SetupRowLabel(panel, "Difficulty", 214f);
            for (int i = 0; i < SetupDifficulties.Length; i++)
            {
                BotDifficulty difficulty = SetupDifficulties[i];
                TMP_Text choice = Kit.Button(panel, "Difficulty" + SetupDifficultyNames[i], SetupDifficultyNames[i],
                    Kit.ButtonStyle.Secondary, () => { _setupDifficulty = difficulty; ShowSetup(); }, Kit.Readable(18f),
                    distinguishMenuStyles: true);
                // Three 120 wide buttons and two 8 px gaps end at x 600.
                Kit.At((RectTransform)choice.transform.parent, 216f + 128f * i, 214f, 120f, 72f);
                _setupDifficultyChoices[i] = choice;
            }

            _setupDifficultyLine = Kit.Label(panel, "DifficultyLine", "", Kit.Readable(15f), Kit.Inter, Kit.Muted, TextAlignmentOptions.Right);
            Kit.At(_setupDifficultyLine.rectTransform, 40f, 290f, 560f, 24f);

            SetupRowLabel(panel, "Turn timer", 326f);
            for (int i = 0; i < SetupTurnOptions.Length; i++)
            {
                int seconds = SetupTurnOptions[i];
                TMP_Text choice = Kit.Button(panel, "Timer" + SetupTurnNames[i], SetupTurnNames[i],
                    Kit.ButtonStyle.Secondary, () => { _setupTurnSeconds = seconds; ShowSetup(); }, Kit.Readable(18f),
                    distinguishMenuStyles: true);
                // 80 + 80 + 80 + 120 plus three 8 px gaps = 384, so the row ends at x 600 like the others.
                bool last = i == SetupTurnOptions.Length - 1;
                Kit.At((RectTransform)choice.transform.parent, 216f + 88f * i, 326f, last ? 120f : 80f, 72f);
                _setupTurnChoices[i] = choice;
            }

            TMP_Text cancel = Kit.Button(panel, "Cancel", "Cancel", Kit.ButtonStyle.Ghost, CancelSetup, Kit.Readable(18f));
            Kit.At((RectTransform)cancel.transform.parent, 40f, 422f, 270f, 72f);
            TMP_Text start = Kit.Button(panel, "Start", "Start Match", Kit.ButtonStyle.Primary, StartSetup, 22f);
            Kit.At((RectTransform)start.transform.parent, 330f, 422f, 270f, 72f);

            LoadSetup();
            ShowSetup();
            _setupPopup.SetActive(false);
        }

        // Row labels sit vertically centred on the 72 px rows beside them.
        private static TMP_Text SetupRowLabel(RectTransform panel, string text, float y)
        {
            TMP_Text label = Kit.Label(panel, text + "Label", text, Kit.Readable(18f), Kit.Inter, Kit.Soft, TextAlignmentOptions.Left);
            Kit.At(label.rectTransform, 40f, y, 170f, 72f);
            return label;
        }
    }
}
