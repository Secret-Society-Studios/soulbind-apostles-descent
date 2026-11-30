using SoulBind.Core;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    public sealed partial class MatchHud
    {
        private RectTransform _telemetry;
        private readonly TMP_Text[] _statsNames = new TMP_Text[6];
        private readonly TMP_Text[,] _statsValues = new TMP_Text[6, 3];
        private readonly RectTransform[,] _statsFills = new RectTransform[6, 3];
        private readonly RectTransform[] _statsCards = new RectTransform[6];

        // The panel sits straight on the 1920x1080 canvas, so its font size is the effective size. These are the
        // readable minimums from Docs/Features/readable-text.md (26 on phones, 20 on desktop). The panel is wide
        // because six names and "HP 50/50 DEF 3" rows no longer fit the old 900 px at that size.
        private const float TelemetryWidth = 1500f;
        private const float CardTop = 56f;
        private float TelemetryFont => IsPhone ? 26f : 20f;
        // Name row, three stat rows (text plus a thin bar) and padding.
        private static float CardHeight(float line) => 4f * line + 30f;

        private void BuildTelemetry()
        {
            _telemetry = UiKit.Box(transform, "ApostleTelemetry", UiKit.Inset, UiKit.GoldLine, 18f, 1f);
            _telemetry.anchorMin = _telemetry.anchorMax = _telemetry.pivot = new Vector2(0.5f, 1f);
            _telemetry.anchoredPosition = new Vector2(0f, -104f);
            float f = TelemetryFont; // canvas px, no extra scale above this panel
            float line = f + 8f;
            _telemetry.sizeDelta = new Vector2(TelemetryWidth, CardTop + CardHeight(line) + 8f + line + 10f);
            _telemetry.GetComponent<Image>().raycastTarget = false;
            var heading = UiKit.Label(_telemetry, "Heading", "ALL APOSTLES", f, UiKit.InterBold, UiKit.Gold);
            UiKit.At(heading.rectTransform, 20f, 10f, 400f, line);
            var hint = UiKit.Label(_telemetry, "TargetHint", "Select an enemy on the board to target", f, UiKit.InterSemiBold, UiKit.Muted, TextAlignmentOptions.Right);
            hint.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.At(hint.rectTransform, 440f, 10f, TelemetryWidth - 460f, line);
            for (int i = 0; i < 6; i++)
            {
                var card = UiKit.Box(_telemetry, "Apostle" + i, UiKit.Panel, UiKit.Line, 10f, 1f);
                card.GetComponent<Image>().raycastTarget = false;
                _statsCards[i] = card;
                _statsNames[i] = UiKit.Label(card, "Name", "", f, UiKit.InterBold, UiKit.Text);
                for (int stat = 0; stat < 3; stat++)
                {
                    _statsValues[i, stat] = UiKit.Label(card, "Value" + stat, "", f, UiKit.InterSemiBold, UiKit.Soft);
                    var track = UiKit.Box(card, "Track" + stat, UiKit.Background, Color.clear, 2f, 0f);
                    track.GetComponent<Image>().raycastTarget = false;
                    var fill = UiKit.CreateRect("Fill", track);
                    var graphic = fill.gameObject.AddComponent<Image>();
                    graphic.raycastTarget = false;
                    graphic.color = stat == 0 ? UiKit.Vessel : stat == 1 ? UiKit.GoldBright : UiKit.Corruption;
                    _statsFills[i, stat] = fill;
                }
            }
            // The round label remains available without the old large corner panel.
            if (roundText != null)
            {
                roundText.transform.SetParent(_telemetry, false);
                UiKit.At(roundText.rectTransform, 20f, CardTop + CardHeight(line) + 8f, TelemetryWidth - 40f, line);
                roundText.fontSize = f;
            }
            if (turnText != null) turnText.transform.parent.gameObject.SetActive(false);
            UiKit.OnTop(_telemetry.gameObject, 100);
        }

        private void RefreshTelemetry(Match match)
        {
            if (_telemetry == null) return;
            var apostles = match.Battlefield.Apostles;
            float f = TelemetryFont;
            float line = f + 8f;
            float width = (TelemetryWidth - 40f - 12f * (apostles.Count - 1)) / Mathf.Max(1, apostles.Count);
            for (int i = 0; i < 6; i++)
            {
                _statsCards[i].gameObject.SetActive(i < apostles.Count);
                if (i >= apostles.Count) continue;
                var a = apostles[i];
                UiKit.At(_statsCards[i], 20f + i * (width + 12f), CardTop, width, CardHeight(line));
                UiKit.At(_statsNames[i].rectTransform, 10f, 4f, width - 20f, line);
                _statsNames[i].fontSize = f;
                _statsNames[i].overflowMode = TextOverflowModes.Ellipsis;
                _statsNames[i].textWrappingMode = TextWrappingModes.NoWrap;
                _statsNames[i].text = a.IsEliminated ? PlayerNames.Get(a.Id) + " (out)" : PlayerNames.Get(a.Id);
                _statsNames[i].color = ApostleColors.Get(a.Id);
                for (int stat = 0; stat < 3; stat++)
                {
                    int value = stat == 0 ? a.Vessel : stat == 1 ? a.Souls : a.Corruption;
                    int maximum = stat == 0 ? GameConstants.MaxVessel : stat == 1 ? GameConstants.SoulsToAwaken : 10;
                    string label = stat == 0 ? "HP" : stat == 1 ? "Soul" : "Corrupt";
                    _statsValues[i, stat].text = label + "  " + value + (stat < 2 ? "/" + maximum : "") + (stat == 0 ? " DEF " + a.Defense : "");
                    _statsValues[i, stat].fontSize = f;
                    _statsValues[i, stat].overflowMode = TextOverflowModes.Ellipsis;
                    _statsValues[i, stat].textWrappingMode = TextWrappingModes.NoWrap;
                    float rowY = 4f + line + stat * (line + 6f);
                    UiKit.At(_statsValues[i, stat].rectTransform, 10f, rowY, width - 20f, line - 4f);
                    UiKit.At((RectTransform)_statsFills[i, stat].parent, 10f, rowY + line - 3f, width - 20f, 4f);
                    var fill = _statsFills[i, stat];
                    fill.anchorMin = Vector2.zero;
                    fill.anchorMax = new Vector2(Mathf.Clamp01((float)value / maximum), 1f);
                    fill.offsetMin = fill.offsetMax = Vector2.zero;
                }
            }
        }
    }
}
