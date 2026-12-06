#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Managers;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SoulBind.UI
{
    /// <summary>
    /// The debug scene's tool window (IMGUI, like DevTurnHud): give cards, change stats, play every
    /// animation and sound. F1 or the "Debug" button opens it. It bypasses the rules, so it is only
    /// compiled into the Editor and development builds, and MatchController adds it only in DebugScene.
    /// Presses are queued and run in Update, because changing the match between IMGUI's layout and
    /// repaint passes causes errors.
    /// </summary>
    public sealed class DebugToolsView : MonoBehaviour
    {
        private const float DesignHeight = 720f;
        private const float PanelWidth = 380f;
        private const float Margin = 8f;
        private const int LogLines = 6;
        private const int Columns = 2;

        private static readonly string[] TabNames = { "Cards", "Stats", "Animations", "Match", "Sounds" };

        private MatchController _match;
        private bool _open;
        private bool _togglePressed;
        private int _tab;
        private Vector2 _scroll;
        private Func<string> _pending;
        private readonly List<string> _log = new List<string>(LogLines + 1);
        private ArcanaId _fillCard = ArcanaId.Fool;

        private static float UiScale => Mathf.Max(1f, Screen.height / DesignHeight);

        /// <summary>Called by MatchController right after it adds this component.</summary>
        public void Init(MatchController match)
        {
            _match = match;
            Log("Debug tools ready. F1 toggles this panel.");
        }

        private void Log(string line)
        {
            _log.Add(line);
            while (_log.Count > LogLines)
                _log.RemoveAt(0);
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (_togglePressed || (keyboard != null && keyboard.f1Key.wasPressedThisFrame))
                _open = !_open;
            _togglePressed = false;

            if (_pending != null)
            {
                Func<string> run = _pending;
                _pending = null;
                try
                {
                    Log(run());
                }
                catch (Exception ex)
                {
                    Log("Error: " + ex.Message);
                    Debug.LogException(ex);
                }
            }
        }

        // Queues an action for Update. A button calls this from OnGUI.
        private void Queue(Func<string> action) => _pending = action;

        private void OnGUI()
        {
            if (_match == null)
                return;

            float scale = UiScale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float screenW = Screen.width / scale;
            float screenH = Screen.height / scale;

            // Always-visible toggle, top right, so a phone can open the panel too.
            var toggle = new Rect(screenW - 90f - Margin, Margin, 90f, 28f);
            if (GUI.Button(toggle, _open ? "Close" : "Debug"))
                _togglePressed = true;
            if (!_open)
                return;

            var panel = new Rect(screenW - PanelWidth - Margin, Margin + 32f, PanelWidth, screenH - Margin * 2f - 32f);
            GUI.Box(panel, GUIContent.none);
            GUILayout.BeginArea(new Rect(panel.x + 6f, panel.y + 6f, panel.width - 12f, panel.height - 12f));

            _tab = GUILayout.Toolbar(_tab, TabNames);
            _scroll = GUILayout.BeginScrollView(_scroll);
            switch (_tab)
            {
                case 0: DrawCards(); break;
                case 1: DrawStats(); break;
                case 2: DrawActions(_match.DebugAnimations); break;
                case 3: DrawMatch(); break;
                default: DrawActions(_match.DebugSounds); break;
            }
            GUILayout.EndScrollView();

            GUILayout.Label("Log");
            for (int i = 0; i < _log.Count; i++)
                GUILayout.Label(_log[i]);
            GUILayout.EndArea();
        }

        // A button that queues an action; the grid helpers below use it.
        private void Button(string label, Func<string> action)
        {
            if (GUILayout.Button(label))
                Queue(action);
        }

        private bool OfflineGate()
        {
            if (_match.CurrentMatch == null)
            {
                GUILayout.Label("No match yet.");
                return false;
            }
            if (_match.IsOnline)
            {
                GUILayout.Label("Disabled online: the host owns the match, and these tools would desync it.");
                return false;
            }
            return true;
        }

        private void DrawCards()
        {
            if (!OfflineGate())
                return;

            GUILayout.Label($"Give a card to A{_match.ViewerId}'s hand:");
            IReadOnlyList<CardDefinition> cards = CardCatalog.All;
            for (int i = 0; i < cards.Count; i += Columns)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < i + Columns && j < cards.Count; j++)
                {
                    ArcanaId id = cards[j].Id;
                    Button(cards[j].Name, () => _match.DebugGiveCard(id));
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<"))
                _fillCard = (ArcanaId)(((int)_fillCard + cards.Count - 1) % cards.Count);
            GUILayout.Label($"Fill with: {CardCatalog.Get(_fillCard).Name}");
            if (GUILayout.Button(">"))
                _fillCard = (ArcanaId)(((int)_fillCard + 1) % cards.Count);
            GUILayout.EndHorizontal();
            ArcanaId fill = _fillCard;
            Button("Fill hand to 7", () => _match.DebugFillHand(fill));
            Button("Clear hand", () => _match.DebugClearHand());
            Button("Draw 1", () => _match.DebugDrawOne());
        }

        private void DrawStats()
        {
            if (!OfflineGate())
                return;

            GUILayout.Label($"Viewer: A{_match.ViewerId}");
            GUILayout.BeginHorizontal();
            Button("Vessel -5", () => _match.DebugChangeVessel(-5));
            Button("Vessel +5", () => _match.DebugChangeVessel(5));
            Button("Vessel full", () => _match.DebugSetVesselFull());
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            Button("Souls -5", () => _match.DebugChangeSouls(-5));
            Button("Souls +5", () => _match.DebugChangeSouls(5));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            Button("Souls = 19", () => _match.DebugSetSouls(GameConstants.SoulsToAwaken - 1));
            Button("Souls = 20 (Awaken)", () => _match.DebugSetSouls(GameConstants.SoulsToAwaken));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            Button("Corruption -1", () => _match.DebugChangeCorruption(-1));
            Button("Corruption +1", () => _match.DebugChangeCorruption(1));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            Button("Corruption = 0", () => _match.DebugSetCorruption(0));
            Button("= 5 (Corrupted)", () => _match.DebugSetCorruption(GameConstants.CorruptionThreshold));
            Button("= 10 (severe)", () => _match.DebugSetCorruption(GameConstants.SevereCorruptionThreshold));
            GUILayout.EndHorizontal();

            Button("Shield +5", () => _match.DebugAddShield(5));
            Button("Refill Capacity", () => _match.DebugRefillCapacity());
        }

        private void DrawActions(IReadOnlyList<DebugAction> actions)
        {
            for (int i = 0; i < actions.Count; i += Columns)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < i + Columns && j < actions.Count; j++)
                    Button(actions[j].Label, actions[j].Run);
                GUILayout.EndHorizontal();
            }
        }

        private void DrawMatch()
        {
            Button("End turn", () =>
            {
                _match.EndTurn();
                return "End turn requested (only works on the viewer's own turn).";
            });

            // Faster bot turns, to get through a match while testing. Saved in PlayerPrefs like the setting.
            Button($"Game speed: {MotionStyle.GameSpeedNames[MotionStyle.GameSpeed]} (cycle)", () =>
            {
                MotionStyle.GameSpeed = (MotionStyle.GameSpeed + 1) % MotionStyle.GameSpeedNames.Length;
                return $"Game speed is {MotionStyle.GameSpeedNames[MotionStyle.GameSpeed]}.";
            });

#if UNITY_EDITOR
            Button($"You are A{_match.ViewerId}: switch seat", () =>
            {
                _match.DevCycleLocalApostle();
                return $"You are now A{_match.ViewerId}.";
            });
#endif

            Button("Toggle the dev turn panel (DevTurnHud)", () =>
            {
                DevTurnHud hud = FindFirstObjectByType<DevTurnHud>(FindObjectsInactive.Include);
                if (hud == null)
                    return "No DevTurnHud in this scene.";
                hud.enabled = !hud.enabled;
                return $"DevTurnHud {(hud.enabled ? "on" : "off")}.";
            });

            Button("Restart scene", () =>
            {
                Time.timeScale = 1f; // a pause or a hit freeze must not carry over
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return "Restarting...";
            });
        }
    }
}
#endif
