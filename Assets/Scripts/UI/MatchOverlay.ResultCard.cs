using System.Collections.Generic;
using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UiImage = UnityEngine.UI.Image;

namespace SoulBind.UI
{
    /// <summary>
    /// The result card shown over the board when a match ends: a medallion, the title, the winner, four stat
    /// tiles, the standings, the profile strip and the buttons. Built once on the 1280x720 design frame (like the
    /// main menu) and refilled by ShowEndScreen. Display only: it reads the match, it never changes it.
    /// </summary>
    public sealed partial class MatchOverlay
    {
        // The card, in design pixels (top-left origin, on the 1280x720 frame).
        private const float CardX = 350f, CardY = 52f, CardW = 580f, CardH = 636f;
        private const float InnerX = 36f, InnerW = 508f;      // the 36 px side padding
        private const float ContentTop = 64f;                 // under the medallion
        private const float ButtonsY = 556f, ButtonH = 52f;   // 28 px bottom padding
        private const float ButtonW = 160f, ButtonGap = 14f;
        private const float StackGap = 11f;
        private const float WinnerRowH = 100f, TileH = 56f, TileGap = 8f, StandingPitch = 25f, StandingH = 23f;
        private const float IntroSeconds = 0.35f, IntroRise = 24f;
        // Seconds to wait before the card appears. The future Ascension cinematic plays in this gap (see
        // PlayEndCardIntro); 0 until it exists.
        private const float EndCardCinematicDelay = 0f;

        // Colours only this card uses; the reviewer can move them to UiKit.
        private static readonly Color WinGreen = UiKit.Hex(0x8FD18A);
        private static readonly Color LossRed = UiKit.Hex(0xB0555E);
        private static readonly Color MedalGlowColor = new Color(0.949f, 0.780f, 0.400f, 0.22f); // UiKit.Title, faint
        private static readonly Color DimMedal = UiKit.Hex(0x6E655A);

        private enum MedalKind { None, Ascension, LastStanding }

        private RectTransform _card;
        private CanvasGroup _cardGroup;
        private float _introWait = -1f;   // counts down the cinematic gap; -1 = idle
        private float _introTime = -1f;   // 0 to 1 while the card slides in; -1 = idle, 1 = done

        private TMP_Text _titleShadow;
        private UiImage _medalRing, _medalGlow, _medalArt;
        private PixelGlyph _medalGlyph;

        private RectTransform _winnerRow;
        private UiImage _winnerRing, _winnerFace;
        private TMP_Text _winnerSeat, _winnerName, _winnerSub, _winnerSouls;

        private readonly RectTransform[] _tiles = new RectTransform[4];
        private readonly TMP_Text[] _tileValues = new TMP_Text[4];

        private readonly RectTransform[] _rowRoot = new RectTransform[GameConstants.MaxPlayers];
        private readonly UiImage[] _rowBorder = new UiImage[GameConstants.MaxPlayers];
        private readonly UiImage[] _rowFill = new UiImage[GameConstants.MaxPlayers];
        private readonly UiImage[] _rowSeat = new UiImage[GameConstants.MaxPlayers];
        private readonly TMP_Text[] _rowRank = new TMP_Text[GameConstants.MaxPlayers];
        private readonly TMP_Text[] _rowName = new TMP_Text[GameConstants.MaxPlayers];
        private readonly TMP_Text[] _rowStatus = new TMP_Text[GameConstants.MaxPlayers];
        private readonly TMP_Text[] _rowSouls = new TMP_Text[GameConstants.MaxPlayers];

        private GameObject _viewBoardButton;

        // 14-wide pixel pictures for the medallion. X is a lit block.
        private static readonly string[] AscensionRows =
        {
            "......XX......",
            "....XXXXXX....",
            "..XXX....XXX..",
            "XXX...XX...XXX",
            "XX...XXXX...XX",
            "XX..XXXXXX..XX",
            "XX....XX....XX",
            "XX....XX....XX",
            "XX....XX....XX",
            "XX..........XX",
            "XXX........XXX",
            "..XXX....XXX..",
            "....XXXXXX....",
            "......XX......"
        };

        private static readonly string[] SkullRows =
        {
            "...XXXXXXXX...",
            "..XXXXXXXXXX..",
            ".XXXXXXXXXXXX.",
            ".XXXXXXXXXXXX.",
            ".XX..XXXX..XX.",
            ".XX..XXXX..XX.",
            ".XXXXX..XXXXX.",
            "..XXXXXXXXXX..",
            "...XXXXXXXX...",
            "...X.X..X.X...",
            "...X.X..X.X...",
            "....XXXXXX...."
        };

        // Two crossed blades with a guard each, drawn from a formula so the picture stays symmetric.
        private static readonly string[] BladeRows = MakeBladeRows();

        private static string[] MakeBladeRows()
        {
            var rows = new string[14];
            for (int y = 0; y < 14; y++)
            {
                var chars = new char[14];
                for (int x = 0; x < 14; x++)
                {
                    int down = x - y;           // the "\" blade
                    int up = x + y - 13;        // the "/" blade
                    bool blade = down == 0 || down == 1 || up == 0 || up == -1;
                    int guardA = x + y;         // the guard across the "\" blade, near its hilt
                    int guardB = y - x;         // the guard across the "/" blade
                    bool guard = (guardA >= 17 && guardA <= 18 && Mathf.Abs(down) <= 4)
                        || (guardB >= 4 && guardB <= 5 && Mathf.Abs(up) <= 4);
                    chars[x] = blade || guard ? 'X' : '.';
                }
                rows[y] = new string(chars);
            }
            return rows;
        }

        // Where a drawn medallion picture would come from once UiSkin has slots for it. Null today, so the
        // pixel blocks below are used. (Slots wanted: ascension, last-standing, no-survivors medallion.)
        private static Sprite MedalArt(MedalKind kind) => null;

        // ---------- Building (once) ----------

        // Builds the card inside the dimmed end screen. The fields the rest of the file uses (_titleText,
        // _subtitleText, _tableText = the profile strip, _playAgainButton, _mainMenuButton) are set here.
        private void BuildResultCard(RectTransform end)
        {
            RectTransform frame = UiKit.CreateFrame(end, "ResultFrame");
            _card = UiKit.At(UiKit.CreateRect("ResultCard", frame), CardX, CardY, CardW, CardH);
            _cardGroup = _card.gameObject.AddComponent<CanvasGroup>();

            // Bronze outer line, a dark gap, the gold border, then the panel face.
            Plate(_card, "OuterLine", UiKit.BronzeLine, 0f, 0f, CardW, CardH);
            Plate(_card, "Gap", UiKit.Background, 2f, 2f, CardW - 4f, CardH - 4f);
            Plate(_card, "GoldBorder", UiKit.GoldLine, 4f, 4f, CardW - 8f, CardH - 8f);
            Plate(_card, "Face", UiKit.Panel, 6f, 6f, CardW - 12f, CardH - 12f);

            // Small gold L-shaped brackets in the corners.
            const float inset = 10f, arm = 14f, thick = 2f;
            for (int cx = 0; cx < 2; cx++)
            {
                for (int cy = 0; cy < 2; cy++)
                {
                    float left = cx == 0 ? inset : CardW - inset - arm;
                    float top = cy == 0 ? inset : CardH - inset - thick;
                    Plate(_card, "BracketH", UiKit.Gold, left, top, arm, thick);
                    float vLeft = cx == 0 ? inset : CardW - inset - thick;
                    float vTop = cy == 0 ? inset : CardH - inset - arm;
                    Plate(_card, "BracketV", UiKit.Gold, vLeft, vTop, thick, arm);
                }
            }

            BuildMedallion();

            _titleShadow = ResultText(_card, "TitleShadow", 46f, UiKit.DisplayHeavy, UiKit.BronzeLine,
                TextAlignmentOptions.Center, InnerX + 3f, ContentTop + 3f, InnerW, 50f, 24f);
            _titleText = ResultText(_card, "Title", 46f, UiKit.DisplayHeavy, UiKit.Title,
                TextAlignmentOptions.Center, InnerX, ContentTop, InnerW, 50f, 24f);
            _subtitleText = ResultText(_card, "Subtitle", 15f, UiKit.Inter, UiKit.Soft,
                TextAlignmentOptions.Center, InnerX, ContentTop + 60f, InnerW, 38f, 0f, true);

            BuildWinnerRow();
            BuildTiles();
            BuildStandings();

            _tableText = ResultText(_card, "ProfileStrip", 14f, UiKit.Inter, UiKit.Soft,
                TextAlignmentOptions.Center, InnerX, 500f, InnerW, 22f, 0f);

            _playAgainButton = ResultButton("PlayAgainButton", "Play Again", true, PlayAgain);
            _viewBoardButton = ResultButton("ViewBoardButton", "View Board", false, ViewBoard);
            _mainMenuButton = ResultButton("MainMenuButton", "Main Menu", false, MainMenu);
        }

        // The 96 px medallion centred on the card's top edge: soft glow, dark disc, gold ring, a picture.
        private void BuildMedallion()
        {
            _medalGlow = Plate(_card, "MedalGlow", MedalGlowColor, CardW / 2f - 80f, -80f, 160f, 160f);
            _medalGlow.sprite = MotionStyle.Glow;

            RectTransform medal = UiKit.At(UiKit.Circle(_card, "Medallion", 96f, UiKit.Field, UiKit.Title, 3f),
                CardW / 2f - 48f, -48f, 96f, 96f);
            Transform ring = medal.Find("Border");
            _medalRing = ring != null ? ring.GetComponent<UiImage>() : null;

            RectTransform glyph = UiKit.Stretch(UiKit.CreateRect("Glyph", medal));
            _medalGlyph = glyph.gameObject.AddComponent<PixelGlyph>();
            _medalGlyph.raycastTarget = false;

            RectTransform art = UiKit.Stretch(UiKit.CreateRect("Art", medal), 12f);
            _medalArt = art.gameObject.AddComponent<UiImage>();
            _medalArt.preserveAspect = true;
            _medalArt.raycastTarget = false;
            _medalArt.gameObject.SetActive(false);
        }

        // The winner's portrait, seat badge, name, sub line and Souls.
        private void BuildWinnerRow()
        {
            _winnerRow = UiKit.At(UiKit.CreateRect("WinnerRow", _card), InnerX, 0f, InnerW, WinnerRowH);
            Plate(_winnerRow, "Border", UiKit.Line, 0f, 0f, InnerW, WinnerRowH);
            Plate(_winnerRow, "Fill", UiKit.Inset, 1f, 1f, InnerW - 2f, WinnerRowH - 2f);

            // The portrait is clipped to a disc, with the seat-coloured ring drawn over its edge.
            RectTransform mask = UiKit.At(UiKit.Circle(_winnerRow, "PortraitMask", 66f, UiKit.Field, Color.clear),
                21f, 17f, 66f, 66f);
            UnityEngine.UI.Mask clip = mask.gameObject.AddComponent<UnityEngine.UI.Mask>();
            clip.showMaskGraphic = true;
            RectTransform face = UiKit.Stretch(UiKit.CreateRect("Face", mask));
            _winnerFace = face.gameObject.AddComponent<UiImage>();
            _winnerFace.preserveAspect = true;
            _winnerFace.raycastTarget = false;

            RectTransform ring = UiKit.At(UiKit.Circle(_winnerRow, "PortraitRing", 76f, Color.clear, UiKit.SevereCorruption, 5f),
                16f, 12f, 76f, 76f);
            Transform ringBorder = ring.Find("Border");
            _winnerRing = ringBorder != null ? ringBorder.GetComponent<UiImage>() : null;

            RectTransform badge = UiKit.At(UiKit.Box(_winnerRow, "SeatBadge", UiKit.Inset, UiKit.Gold, 6f, 2f),
                8f, 6f, 28f, 28f);
            _winnerSeat = ResultText(badge, "Number", 14f, UiKit.Display, UiKit.Title,
                TextAlignmentOptions.Center, 0f, 0f, 28f, 28f, 0f);

            _winnerName = ResultText(_winnerRow, "Name", 22f, UiKit.Display, UiKit.Text,
                TextAlignmentOptions.Left, 108f, 20f, 262f, 30f, 0f);
            _winnerSub = ResultText(_winnerRow, "Sub", 14f, UiKit.Inter, UiKit.Muted,
                TextAlignmentOptions.Left, 108f, 54f, 262f, 24f, 0f);
            _winnerSouls = ResultText(_winnerRow, "Souls", 34f, UiKit.Display, UiKit.Title,
                TextAlignmentOptions.Right, 380f, 16f, 112f, 40f, 0f);
            ResultText(_winnerRow, "SoulsLabel", 12f, UiKit.Inter, UiKit.Muted,
                TextAlignmentOptions.Right, 380f, 58f, 112f, 20f, 0f).text = "SOULS";
        }

        // ROUNDS, PHASE, VESSEL and CARDS.
        private void BuildTiles()
        {
            string[] names = { "ROUNDS", "PHASE", "VESSEL", "CARDS" };
            float width = (InnerW - TileGap * 3f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                RectTransform tile = UiKit.At(UiKit.CreateRect("Tile" + names[i], _card), InnerX + i * (width + TileGap),
                    0f, width, TileH);
                Plate(tile, "Border", UiKit.Line, 0f, 0f, width, TileH);
                Plate(tile, "Fill", UiKit.Inset, 1f, 1f, width - 2f, TileH - 2f);
                ResultText(tile, "Label", 12f, UiKit.Inter, UiKit.Muted, TextAlignmentOptions.Center,
                    4f, 6f, width - 8f, 18f, 0f).text = names[i];
                _tileValues[i] = ResultText(tile, "Value", 22f, UiKit.Display, UiKit.Text,
                    TextAlignmentOptions.Center, 4f, 24f, width - 8f, 28f, 0f);
                _tiles[i] = tile;
            }
        }

        // One pooled row per possible Apostle; FillResultCard shows as many as the match has.
        private void BuildStandings()
        {
            for (int i = 0; i < GameConstants.MaxPlayers; i++)
            {
                RectTransform row = UiKit.At(UiKit.CreateRect("Standing" + (i + 1), _card), InnerX, 0f, InnerW, StandingH);
                _rowBorder[i] = Plate(row, "Border", UiKit.GoldLine, 0f, 0f, InnerW, StandingH);
                _rowFill[i] = Plate(row, "Fill", Color.clear, 1f, 1f, InnerW - 2f, StandingH - 2f);
                _rowRank[i] = ResultText(row, "Rank", 14f, UiKit.Inter, UiKit.Muted, TextAlignmentOptions.Left,
                    10f, 0f, 22f, StandingH, 0f);
                _rowSeat[i] = Plate(row, "Seat", Color.white, 36f, (StandingH - 12f) / 2f, 12f, 12f);
                _rowName[i] = ResultText(row, "Name", 15f, UiKit.Inter, UiKit.Text, TextAlignmentOptions.Left,
                    58f, 0f, 224f, StandingH, 0f);
                // Fixed right-aligned columns (status, then souls) so every row lines up whatever the text.
                _rowStatus[i] = ResultText(row, "Status", 14f, UiKit.Inter, UiKit.Soft, TextAlignmentOptions.Right,
                    290f, 0f, 112f, StandingH, 0f);
                _rowSouls[i] = ResultText(row, "Souls", 14f, UiKit.Inter, UiKit.Soft, TextAlignmentOptions.Right,
                    406f, 0f, 92f, StandingH, 0f);
                _rowRoot[i] = row;
                row.gameObject.SetActive(false);
            }
        }

        // ---------- Filling (each time a match ends) ----------


        // Puts this match's result on the card and lays it out. Title and subtitle come from ShowEndScreen so the
        // wording rules stay in one place.
        private void FillResultCard(Match match, int viewer, int winner, bool youWon, string title, string subtitle)
        {
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            ApostleState winnerState = null;
            for (int i = 0; i < apostles.Count; i++)
                if (apostles[i].Id == winner && winner != 0)
                    winnerState = apostles[i];

            bool ascension = match.EndReason == MatchEndReason.Ascension;
            MedalKind medal = winnerState == null ? MedalKind.None
                : (ascension ? MedalKind.Ascension : MedalKind.LastStanding);
            ShowMedal(medal);

            string shown = title.ToUpperInvariant();
            _titleText.text = shown;
            _titleShadow.text = shown;
            _titleText.color = youWon ? UiKit.Title : UiKit.Text;
            _subtitleText.text = subtitle;

            string phase = PhaseBanner.ToRoman(match.Turns.Phase);
            if (winnerState != null)
            {
                ShowWinnerPortrait(winnerState.Id);
                _winnerSeat.text = winnerState.Id.ToString();
                _winnerName.text = Name(winnerState.Id) + (winnerState.Id == viewer ? " (you)" : string.Empty);
                int beaten = apostles.Count - 1;
                _winnerSub.text = ascension ? $"Ascended in Phase {phase}"
                    : (beaten == 1 ? "Outlasted 1 Apostle" : $"Outlasted {beaten} Apostles");
                _winnerSouls.text = winnerState.Souls.ToString();
            }

            _tileValues[0].text = match.Turns.RoundNumber.ToString();
            _tileValues[1].text = phase;
            _tileValues[2].text = winnerState != null ? $"{winnerState.Vessel}/{GameConstants.MaxVessel}" : "-";
            _tileValues[2].color = winnerState != null ? UiKit.Vessel : UiKit.Muted;
            // CARDS counts this player's plays, which only exist when the match was recorded.
            bool counted = _controller.MatchCountsForProfile;
            _tileValues[3].text = counted ? _controller.MyCardsPlayed.ToString() : "-";
            _tileValues[3].color = counted ? UiKit.Text : UiKit.Muted;

            int rows = FillStandings(match, apostles, viewer, winner, ascension);

            bool hasProfile = counted && FillProfileStrip(winner != 0 && winner == viewer);
            _tableText.gameObject.SetActive(hasProfile);

            LayoutResultCard(winnerState != null, rows, hasProfile);
        }

        // The medallion's picture and ring: gold for a winner, dim and empty for no survivors.
        private void ShowMedal(MedalKind kind)
        {
            bool win = kind != MedalKind.None;
            if (_medalRing != null)
                _medalRing.color = win ? UiKit.Title : UiKit.Line;
            _medalGlow.gameObject.SetActive(win);

            Sprite art = MedalArt(kind);
            _medalArt.gameObject.SetActive(art != null);
            _medalArt.sprite = art;
            _medalGlyph.gameObject.SetActive(art == null);
            string[] rows = kind == MedalKind.Ascension ? AscensionRows
                : (kind == MedalKind.LastStanding ? BladeRows : SkullRows);
            _medalGlyph.Set(rows, 4f, win ? UiKit.Title : DimMedal);
        }

        // The colour portrait if the skin has one, else the board avatar's head, tinted in the seat colour.
        private void ShowWinnerPortrait(int id)
        {
            Color seat = ApostleColors.Get(id);
            if (_winnerRing != null)
                _winnerRing.color = seat;
            UiSkin skin = UiSkin.Current;
            Sprite art = skin != null ? skin.GetApostlePortrait(ApostleColors.GetPaletteIndex(id)) : null;
            if (art != null)
            {
                _winnerFace.sprite = art;
                _winnerFace.color = Color.white;
                _winnerFace.enabled = true;
                return;
            }
            AvatarSkin avatar = AvatarSkin.Current;
            Sprite head = avatar != null && avatar.HasFrames ? avatar.Idle[0] : null;
            _winnerFace.sprite = head;
            _winnerFace.color = head != null ? avatar.Tinted(seat) : Color.white;
            _winnerFace.enabled = head != null;
        }

        // One row per Apostle: the winner first, then the living by Vessel, then the fallen. Returns the count.
        private int FillStandings(Match match, IReadOnlyList<ApostleState> apostles, int viewer, int winner, bool ascension)
        {
            var order = new List<ApostleState>(apostles);
            order.Sort((a, b) =>
            {
                int groupA = a.Id == winner ? 0 : (a.IsEliminated ? 2 : 1);
                int groupB = b.Id == winner ? 0 : (b.IsEliminated ? 2 : 1);
                if (groupA != groupB)
                    return groupA.CompareTo(groupB);
                if (groupA == 1 && a.Vessel != b.Vessel)
                    return b.Vessel.CompareTo(a.Vessel);
                if (groupA == 1 && a.Souls != b.Souls)
                    return b.Souls.CompareTo(a.Souls);
                return a.Id.CompareTo(b.Id); // a total order, since List.Sort is not stable
            });

            Color highlight = Color.Lerp(UiKit.Panel, UiKit.Title, 0.12f); // "gold at 12%", without see-through
            int count = Mathf.Min(order.Count, _rowRoot.Length);
            for (int i = 0; i < _rowRoot.Length; i++)
            {
                _rowRoot[i].gameObject.SetActive(i < count);
                if (i >= count)
                    continue;
                ApostleState apostle = order[i];
                bool isWinner = apostle.Id == winner && winner != 0;
                _rowBorder[i].enabled = isWinner;
                _rowFill[i].color = isWinner ? highlight : Color.clear;
                _rowRank[i].text = (i + 1).ToString();
                _rowSeat[i].color = ApostleColors.Get(apostle.Id);
                _rowName[i].text = Name(apostle.Id) + (apostle.Id == viewer ? " (you)" : string.Empty);
                if (isWinner)
                {
                    _rowStatus[i].text = ascension ? "ASCENDED" : "WINNER";
                    _rowStatus[i].color = UiKit.Title;
                }
                else if (apostle.IsEliminated)
                {
                    _rowStatus[i].text = "OUT";
                    _rowStatus[i].color = UiKit.Muted;
                }
                else
                {
                    _rowStatus[i].text = $"{apostle.Vessel} HP";
                    _rowStatus[i].color = UiKit.Soft;
                }
                _rowSouls[i].text = $"{apostle.Souls} SOULS";
                _rowSouls[i].color = apostle.IsEliminated && !isWinner ? UiKit.Muted : UiKit.Soft;
            }
            return count;
        }

        // "+1 WIN   STREAK n   BEST RUN m". The match was saved before this runs (MatchController saves on the
        // state change that ends it, and the card appears after EndScreenDelay), so Load() already includes it.
        private bool FillProfileStrip(bool won)
        {
            PlayerProfile.Stats stats = PlayerProfile.Load();
            string head = won
                ? $"<color=#{ColorUtility.ToHtmlStringRGB(WinGreen)}>+1 WIN</color>"
                : $"<color=#{ColorUtility.ToHtmlStringRGB(LossRed)}>LOSS</color>";
            _tableText.text = $"{head}   STREAK {stats.Streak}   BEST RUN {stats.BestStreak}";
            return true;
        }

        // ---------- Layout ----------

        // Stacks the visible parts from the top with even gaps; any room left over is shared out (up to 8 px each)
        // so a 2-player card does not leave a hole above the buttons.
        private void LayoutResultCard(bool hasWinner, int rows, bool hasProfile)
        {
            float standingsH = rows * StandingPitch;
            const float titleH = 50f, profileH = 22f;
            float subtitleH = 38f;
            float total = titleH + subtitleH + (hasWinner ? WinnerRowH : 0f) + TileH + standingsH
                + (hasProfile ? profileH : 0f);
            int items = 4 + (hasWinner ? 1 : 0) + (hasProfile ? 1 : 0);
            float limit = ButtonsY - 14f;
            float spare = limit - ContentTop - total - (items - 1) * StackGap;
            float gap = StackGap + Mathf.Clamp(spare / (items - 1), 0f, 8f);

            float y = ContentTop;
            UiKit.At(_titleText.rectTransform, InnerX, y, InnerW, titleH);
            UiKit.At(_titleShadow.rectTransform, InnerX + 3f, y + 3f, InnerW, titleH);
            y += titleH + gap;
            UiKit.At(_subtitleText.rectTransform, InnerX, y, InnerW, subtitleH);
            y += subtitleH + gap;

            _winnerRow.gameObject.SetActive(hasWinner);
            if (hasWinner)
            {
                UiKit.At(_winnerRow, InnerX, y, InnerW, WinnerRowH);
                y += WinnerRowH + gap;
            }

            float tileWidth = (InnerW - TileGap * 3f) / 4f;
            for (int i = 0; i < _tiles.Length; i++)
                UiKit.At(_tiles[i], InnerX + i * (tileWidth + TileGap), y, tileWidth, TileH);
            y += TileH + gap;

            for (int i = 0; i < rows; i++)
                UiKit.At(_rowRoot[i], InnerX, y + i * StandingPitch, InnerW, StandingH);
            y += standingsH + gap;

            if (hasProfile)
                UiKit.At(_tableText.rectTransform, InnerX, y, InnerW, profileH);
        }

        // The visible buttons share the bottom row, centred.
        private void LayoutResultButtons()
        {
            var shown = new List<GameObject>(3);
            if (_playAgainButton.activeSelf) shown.Add(_playAgainButton);
            shown.Add(_viewBoardButton);
            if (_mainMenuButton.activeSelf) shown.Add(_mainMenuButton);
            float total = shown.Count * ButtonW + (shown.Count - 1) * ButtonGap;
            float x = InnerX + (InnerW - total) / 2f;
            for (int i = 0; i < shown.Count; i++)
                UiKit.At((RectTransform)shown[i].transform, x + i * (ButtonW + ButtonGap), ButtonsY, ButtonW, ButtonH);
        }

        // ---------- Entrance ----------

        // The card fades and slides up after the delay. This is the spot where the Ascension cinematic will run
        // first: raise EndCardCinematicDelay (or wait for the cinematic to finish) and the dimmed end screen only
        // appears once it is over.
        private void PlayEndCardIntro()
        {
            _introWait = EndCardCinematicDelay;
            _introTime = -1f;
            if (_introWait <= 0f)
                StartCardIntro();
        }

        private void StartCardIntro()
        {
            _introWait = -1f;
            _introTime = 0f;
            ApplyCardIntro(0f);
            _endScreen.SetActive(true);
            _showResultButton.SetActive(false);
        }

        // Called from Update on real time, so the slide still plays if the game is paused.
        private void UpdateEndCardIntro(float delta)
        {
            if (_introWait > 0f)
            {
                _introWait -= delta;
                if (_introWait <= 0f)
                    StartCardIntro();
                return;
            }
            if (_introTime < 0f || _introTime >= 1f)
                return;
            _introTime = Mathf.Min(1f, _introTime + delta / MotionStyle.Seconds(IntroSeconds));
            ApplyCardIntro(_introTime);
        }

        // t 0 = hidden and low, 1 = in place.
        private void ApplyCardIntro(float t)
        {
            float eased = MotionStyle.Out(t);
            _cardGroup.alpha = eased;
            _card.anchoredPosition = new Vector2(CardX, -CardY - IntroRise * (1f - eased));
        }

        // Shows the finished card at once (Show Result after View Board).
        private void SnapCardIntro()
        {
            _introWait = -1f;
            _introTime = 1f;
            ApplyCardIntro(1f);
        }

        // ---------- Small builders ----------

        // A flat coloured block at x, y (top-left, design px). Never takes taps.
        private static UiImage Plate(Transform parent, string name, Color color, float x, float y, float w, float h)
        {
            RectTransform rect = UiKit.At(UiKit.CreateRect(name, parent), x, y, w, h);
            UiImage image = rect.gameObject.AddComponent<UiImage>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // A label at x, y that shrinks to fit rather than spilling out. Small text is lifted to the readable
        // minimum for phones (UiKit.Readable); minSize 0 means "the readable minimum".
        private static TMP_Text ResultText(Transform parent, string name, float size, TMP_FontAsset font, Color color,
            TextAlignmentOptions align, float x, float y, float w, float h, float minSize, bool wrap = false)
        {
            float max = UiKit.Readable(size);
            TMP_Text label = UiKit.Label(parent, name, string.Empty, max, font, color, align);
            UiKit.At(label.rectTransform, x, y, w, h);
            label.enableAutoSizing = true;
            label.fontSizeMax = max;
            label.fontSizeMin = Mathf.Min(minSize > 0f ? minSize : UiKit.MinText, max);
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        // A flat button: a 2 px border with a fill inside, Playfair label. Play Again is the gold primary.
        private GameObject ResultButton(string name, string text, bool primary, UnityEngine.Events.UnityAction onClick)
        {
            RectTransform outer = UiKit.At(UiKit.CreateRect(name, _card), InnerX, ButtonsY, ButtonW, ButtonH);
            UiImage border = outer.gameObject.AddComponent<UiImage>();
            border.color = primary ? UiKit.GoldBright : UiKit.GoldLine;
            border.raycastTarget = true;

            UiImage fill = Plate(outer, "Fill", primary ? UiKit.PlayFill : UiKit.Raised, 2f, 2f, ButtonW - 4f, ButtonH - 4f);
            UiKit.Stretch(fill.rectTransform, 2f);

            UnityEngine.UI.Button button = outer.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = fill;
            button.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.fadeDuration = 0.15f;
            button.colors = colors;
            button.onClick.AddListener(onClick);
            UiSounds.ButtonSound.Attach(button);

            TMP_Text label = UiKit.Label(fill.transform, "Label", text, UiKit.Readable(20f), UiKit.ButtonFont,
                primary ? UiKit.PlayText : UiKit.Text);
            UiKit.Stretch(label.rectTransform, 4f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMax = UiKit.Readable(20f);
            label.fontSizeMin = Mathf.Min(UiKit.MinText, label.fontSizeMax);
            return outer.gameObject;
        }

        // Draws a small picture from rows of text, one square block per X. Used for the medallion, since the art
        // slot is empty; a sprite replaces it when MedalArt returns one.
        [RequireComponent(typeof(CanvasRenderer))]
        private sealed class PixelGlyph : UnityEngine.UI.Graphic
        {
            private string[] _rows = System.Array.Empty<string>();
            private float _cell = 4f;

            public void Set(string[] rows, float cell, Color tint)
            {
                _rows = rows != null ? rows : System.Array.Empty<string>();
                _cell = cell;
                color = tint;
                SetVerticesDirty();
            }

            protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vh)
            {
                vh.Clear();
                if (_rows.Length == 0)
                    return;
                int columns = 0;
                for (int i = 0; i < _rows.Length; i++)
                    columns = Mathf.Max(columns, _rows[i].Length);
                Vector2 center = rectTransform.rect.center;
                float left = center.x - columns * _cell / 2f;
                float top = center.y + _rows.Length * _cell / 2f;
                Color32 tint = color;
                for (int y = 0; y < _rows.Length; y++)
                {
                    for (int x = 0; x < _rows[y].Length; x++)
                    {
                        if (_rows[y][x] != 'X')
                            continue;
                        float x0 = left + x * _cell;
                        float y1 = top - y * _cell;
                        int index = vh.currentVertCount;
                        vh.AddVert(new Vector3(x0, y1 - _cell), tint, Vector2.zero);
                        vh.AddVert(new Vector3(x0, y1), tint, Vector2.zero);
                        vh.AddVert(new Vector3(x0 + _cell, y1), tint, Vector2.zero);
                        vh.AddVert(new Vector3(x0 + _cell, y1 - _cell), tint, Vector2.zero);
                        vh.AddTriangle(index, index + 1, index + 2);
                        vh.AddTriangle(index + 2, index + 3, index);
                    }
                }
            }
        }
    }
}
