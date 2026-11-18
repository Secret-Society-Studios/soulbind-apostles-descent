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

        private void BuildTelemetry()
        {
            _telemetry = UiKit.Box(transform, "ApostleTelemetry", UiKit.Inset, UiKit.GoldLine, 18f, 1f);
            _telemetry.anchorMin = _telemetry.anchorMax = _telemetry.pivot = new Vector2(0.5f, 1f);
            _telemetry.anchoredPosition = new Vector2(0f, -104f);
            _telemetry.sizeDelta = new Vector2(900f, 184f);
            _telemetry.GetComponent<Image>().raycastTarget = false;
            var heading = UiKit.Label(_telemetry, "Heading", "ALL APOSTLES", 17f, UiKit.InterBold, UiKit.Gold);
            UiKit.At(heading.rectTransform, 20f, 10f, 300f, 26f);
            var hint = UiKit.Label(_telemetry, "TargetHint", "Select an enemy on the board to target", 15f, UiKit.InterSemiBold, UiKit.Muted, TextAlignmentOptions.Right);
            UiKit.At(hint.rectTransform, 330f, 10f, 550f, 26f);
            for (int i = 0; i < 6; i++)
            {
                var card = UiKit.Box(_telemetry, "Apostle" + i, UiKit.Panel, UiKit.Line, 10f, 1f);
                card.GetComponent<Image>().raycastTarget = false;
                _statsCards[i] = card;
                _statsNames[i] = UiKit.Label(card, "Name", "", 17f, UiKit.InterBold, UiKit.Text);
                for (int stat = 0; stat < 3; stat++)
                {
                    _statsValues[i, stat] = UiKit.Label(card, "Value" + stat, "", 14f, UiKit.InterSemiBold, UiKit.Soft);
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
                UiKit.At(roundText.rectTransform, 20f, 158f, 860f, 22f);
                roundText.fontSize = 14f;
            }
            if (turnText != null) turnText.transform.parent.gameObject.SetActive(false);
            UiKit.OnTop(_telemetry.gameObject, 100);
        }

        private void RefreshTelemetry(Match match)
        {
            if (_telemetry == null) return;
            var apostles = match.Battlefield.Apostles;
            float width = (860f - 12f * (apostles.Count - 1)) / Mathf.Max(1, apostles.Count);
            for (int i = 0; i < 6; i++)
            {
                _statsCards[i].gameObject.SetActive(i < apostles.Count);
                if (i >= apostles.Count) continue;
                var a = apostles[i];
                UiKit.At(_statsCards[i], 20f + i * (width + 12f), 42f, width, 112f);
                UiKit.At(_statsNames[i].rectTransform, 10f, 5f, width - 20f, 24f);
                _statsNames[i].fontSize = apostles.Count > 4 ? 14f : 17f;
                _statsNames[i].text = a.IsEliminated ? PlayerNames.Get(a.Id) + " (out)" : PlayerNames.Get(a.Id);
                _statsNames[i].color = ApostleColors.Get(a.Id);
                for (int stat = 0; stat < 3; stat++)
                {
                    int value = stat == 0 ? a.Vessel : stat == 1 ? a.Souls : a.Corruption;
                    int maximum = stat == 0 ? GameConstants.MaxVessel : stat == 1 ? GameConstants.SoulsToAwaken : 10;
                    string label = stat == 0 ? "HP" : stat == 1 ? "Soul" : "Corrupt";
                    _statsValues[i, stat].text = label + "  " + value + (stat < 2 ? "/" + maximum : "") + (stat == 0 ? "   DEF " + a.Defense : "");
                    UiKit.At(_statsValues[i, stat].rectTransform, 10f, 30f + stat * 25f, width - 20f, 18f);
                    UiKit.At((RectTransform)_statsFills[i, stat].parent, 10f, 49f + stat * 25f, width - 20f, 4f);
                    var fill = _statsFills[i, stat];
                    fill.anchorMin = Vector2.zero;
                    fill.anchorMax = new Vector2(Mathf.Clamp01((float)value / maximum), 1f);
                    fill.offsetMin = fill.offsetMax = Vector2.zero;
                }
            }
        }
    }
}
