using SoulBind.Core;
using SoulBind.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    /// <summary>What a tutorial step wants the player to touch. TutorialGuide picks one per step.</summary>
    public enum TutorialHint
    {
        None, SoulTile, EndTurn, ComboCards, ComboUse, WalkToEnemy, AttackCard, StrikeCards, AscensionTile
    }

    /// <summary>
    /// The pointer for the tutorial: a bobbing gold pixel arrow, a pulsing ring around the thing to touch
    /// and a short callout ("Tap the Soul tile"). TutorialGuide drives it every frame. When the target
    /// cannot be found (a card is being dragged, the Apostle is walking, a Strike is playing, it is the
    /// bot's turn) the hint fades out instead of pointing at the wrong thing. Display only: it never
    /// catches taps and never changes the match.
    /// </summary>
    public sealed class TutorialHints : MonoBehaviour
    {
        // The coach card sorts at 200 (TutorialGuide). The hints sit between the HUD (100 to 120, the
        // overlay banners at 110) and the coach card, and well under the pause and settings menus (500+).
        private const int SortOrder = 190;

        // Sizes in canvas pixels (1920 x 1080).
        private const float Unit = 7f;          // one "pixel" of the arrow art
        private const float ArrowGap = 10f;     // between the arrow tip and the ring
        private const float RingPad = 10f;
        private const float BobDistance = 14f;
        private const float BobSpeed = 4.2f;
        private const float FadeSpeed = 7f;
        private const float NudgeScale = 1.35f;
        private const float CalloutHeight = 52f;
        private const float CalloutPad = 18f;
        private const float EdgeMargin = 12f;
        private const float CardGap = 14f;       // clear space kept under the coach card
        private const float RightLane = 420f;     // a target this close to the right edge is pointed at from the left

        // The arrow body (pointing down, tip at the bottom): rows from the tip upward, as widths in units.
        private static readonly int[] ArrowRows = { 1, 3, 5, 7, 3, 3, 3 };

        private MatchController _controller;
        private TableHandsView _hands;
        private ActionBar _actionBar;
        private RectTransform _root;
        private CanvasGroup _group;
        private RectTransform _arrow;
        private Image[] _arrowParts;
        private RectTransform _ring;
        private Image _ringLine;
        private RectTransform _callout;
        private TMP_Text _calloutText;
        private Image _calloutLine;

        private TutorialHint _hint;
        private bool _nudge;
        private float _shown;   // 0 to 1, eased toward whether a target exists
        private float _clock;

        /// <summary>Creates the hint layer over the HUD. It stays under the coach card (sorting order 190).</summary>
        public static TutorialHints Create(RectTransform hudRoot, MatchController controller)
        {
            RectTransform rect = Kit.Stretch(Kit.CreateRect("TutorialHints", hudRoot));
            Canvas canvas = rect.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortOrder; // no GraphicRaycaster on purpose: hints never take taps
            TutorialHints hints = rect.gameObject.AddComponent<TutorialHints>();
            hints._controller = controller;
            hints._hands = FindAnyObjectByType<TableHandsView>();
            hints._actionBar = FindAnyObjectByType<ActionBar>();
            hints._root = rect;
            hints.Build();
            return hints;
        }

        /// <summary>The step's target kind, and whether the player has been stuck long enough to nudge.</summary>
        public void Set(TutorialHint hint, bool nudge)
        {
            _hint = hint;
            _nudge = nudge;
        }

        // ---------- Building ----------

        private void Build()
        {
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _ring = Kit.Box(_root, "Ring", Color.clear, Kit.GoldBright, 18f, 4f);
            Transform line = _ring.Find("Border");
            _ringLine = line != null ? line.GetComponent<Image>() : null;

            // The arrow: a dark shadow copy first, then the gold copy, so it reads on any background.
            _arrow = Kit.CreateRect("Arrow", _root);
            // Anchored at the layer's centre like the ring and callout, so all three share one coordinate space
            // (anchoring it at the bottom put the arrow half a screen below its target). The pivot stays at the
            // tip, so anchoredPosition is where the arrow points.
            _arrow.anchorMin = _arrow.anchorMax = new Vector2(0.5f, 0.5f);
            _arrow.pivot = new Vector2(0.5f, 0f);
            _arrow.sizeDelta = Vector2.zero;
            _arrowParts = new Image[ArrowRows.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int row = 0; row < ArrowRows.Length; row++)
                {
                    RectTransform part = Kit.CreateRect(pass == 0 ? "Shadow" : "Row", _arrow);
                    part.anchorMin = part.anchorMax = part.pivot = new Vector2(0.5f, 0f);
                    part.sizeDelta = new Vector2(ArrowRows[row] * Unit, Unit);
                    float shift = pass == 0 ? -Unit * 0.5f : 0f;
                    part.anchoredPosition = new Vector2(shift, row * Unit + shift);
                    Image image = part.gameObject.AddComponent<Image>();
                    image.color = pass == 0 ? new Color(Kit.Background.r, Kit.Background.g, Kit.Background.b, 0.85f) : Kit.Gold; // arrow shadow
                    if (pass == 1)
                        _arrowParts[row] = image;
                }
            }

            _callout = Kit.Box(_root, "Callout", Kit.Background, Kit.Gold, 8f, 2f);
            Transform calloutBorder = _callout.Find("Border");
            _calloutLine = calloutBorder != null ? calloutBorder.GetComponent<Image>() : null;
            _calloutText = Kit.Label(_callout, "Text", "", Kit.HudReadable(22f, Kit.HudScale), Kit.Display, Kit.GoldBright, TextAlignmentOptions.Center);
            _calloutText.textWrappingMode = TextWrappingModes.NoWrap;
            Kit.Stretch(_calloutText.rectTransform);

            // Nothing here may take a tap.
            foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
        }

        // ---------- Following the target ----------

        private void LateUpdate()
        {
            _clock += Time.unscaledDeltaTime * Mathf.Max(0.1f, MotionStyle.Speed);
            bool found = TryResolve(out Rect target, out string label, out bool circle);
            _shown = Mathf.MoveTowards(_shown, found ? 1f : 0f, Time.unscaledDeltaTime * FadeSpeed);
            _group.alpha = _shown;
            if (!found)
                return;
            Place(target, label, circle);
        }

        // Finds this step's target as a rectangle in the hint layer's own space. False hides the hint.
        private bool TryResolve(out Rect target, out string label, out bool circle)
        {
            target = default;
            label = "";
            circle = false;
            Match match = _controller != null ? _controller.CurrentMatch : null;
            if (match == null || match.IsOver || _hint == TutorialHint.None)
                return false;
            // Not while the world is busy: the bot's turn, a walk, a Strike playing or a card in the air.
            if (!_controller.IsLocalTurn || _controller.IsWalking || StrikeDisplay.Active
                || (_hands != null && _hands.IsDraggingCard))
                return false;

            int you = _controller.ViewerId;
            ApostleState me = Find(match, you);
            ApostleState enemy = Find(match, TutorialMatch.EnemyId);
            switch (_hint)
            {
                case TutorialHint.SoulTile:
                    if (me == null || me.Position == _controller.TutorialTarget)
                        return false;
                    label = "Tap the Soul tile";
                    return TileTarget(_controller.TutorialTarget, out target, out circle);
                case TutorialHint.EndTurn:
                    label = "Press End Turn";
                    return UiTarget(_actionBar != null ? _actionBar.EndTurnRect : null, out target);
                case TutorialHint.ComboCards:
                    label = "Drag to the queue";
                    if (!IsQueued(match, ArcanaId.Magician))
                        return CardTarget(ArcanaId.Magician, out target);
                    return CardTarget(ArcanaId.Lovers, out target);
                case TutorialHint.ComboUse:
                    label = "Press ATK / DEF";
                    return UiTarget(_actionBar != null ? _actionBar.QueueButton : null, out target);
                case TutorialHint.WalkToEnemy:
                    if (me == null || enemy == null)
                        return false;
                    if (!HexCoord.AreAdjacent(me.Position, enemy.Position))
                    {
                        label = "Walk next to the enemy";
                        return TileTarget(enemy.Position, out target, out circle);
                    }
                    label = "Drag onto the enemy";
                    return CardTarget(ArcanaId.Chariot, out target);
                case TutorialHint.AttackCard:
                    label = "Drag onto the enemy";
                    return CardTarget(ArcanaId.Chariot, out target);
                case TutorialHint.StrikeCards:
                    if (!IsQueued(match, ArcanaId.Magician))
                    {
                        label = "Drag onto the enemy";
                        return CardTarget(ArcanaId.Magician, out target);
                    }
                    label = "Press Strike";
                    return UiTarget(_actionBar != null ? _actionBar.QueueButton : null, out target);
                case TutorialHint.AscensionTile:
                    if (!match.Ascension.HasAwakened)
                        return false;
                    label = "Walk onto the gold tile";
                    return TileTarget(match.Ascension.Tile, out target, out circle);
                default:
                    return false;
            }
        }

        private static bool IsQueued(Match match, ArcanaId card)
        {
            for (int i = 0; i < match.AttackCards.Count; i++)
            {
                if (match.AttackCards[i] == card)
                    return true;
            }
            return false;
        }

        private static ApostleState Find(Match match, int id)
        {
            var apostles = match.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                if (apostles[i].Id == id)
                    return apostles[i];
            }
            return null;
        }

        // A board tile, found through the board camera. The ring is sized from the gap to a neighbour tile.
        private bool TileTarget(HexCoord tile, out Rect target, out bool circle)
        {
            target = default;
            circle = true;
            BoardView board = _controller.BoardView;
            Camera cam = Camera.main;
            if (board == null || cam == null)
                return false;
            Vector3 world = board.GetWorldPosition(tile);
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (screen.z <= 0f)
                return false;
            Vector3 next = cam.WorldToScreenPoint(board.GetWorldPosition(new HexCoord(tile.Q + 1, tile.R)));
            float radius = Mathf.Max(24f, Vector2.Distance(screen, next) * 0.5f);
            if (!ToLocal(screen, out Vector2 center) || !ToLocal(screen + Vector3.right * radius, out Vector2 edge))
                return false;
            float size = Mathf.Max(60f, Mathf.Abs(edge.x - center.x) * 2f);
            target = new Rect(center - Vector2.one * size / 2f, Vector2.one * size);
            return true;
        }

        // A button or card on the HUD canvas, from its four corners.
        private bool UiTarget(RectTransform rect, out Rect target)
        {
            target = default;
            if (rect == null || !rect.gameObject.activeInHierarchy)
                return false;
            Canvas canvas = rect.GetComponentInParent<Canvas>();
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            Camera cam = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
                if (!ToLocal(screen, out Vector2 local))
                    return false;
                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }
            target = new Rect(min, max - min);
            return true;
        }

        private bool CardTarget(ArcanaId id, out Rect target)
        {
            target = default;
            return _hands != null && _hands.TryGetYourCard(id, out RectTransform card) && UiTarget(card, out target);
        }

        // A screen point in the hint layer's local space (origin at its centre).
        private bool ToLocal(Vector2 screen, out Vector2 local)
        {
            Canvas canvas = _root.GetComponentInParent<Canvas>();
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            Camera cam = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, cam, out local);
        }

        // ---------- Drawing ----------

        private void Place(Rect target, string label, bool circle)
        {
            float scale = Kit.HudScale;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_clock * BobSpeed);
            float nudge = _nudge ? NudgeScale : 1f;

            // Ring: pulses in size and brightness. A nudge makes it bigger and brighter.
            float pad = RingPad + pulse * (_nudge ? 12f : 6f);
            Vector2 ringSize = target.size + Vector2.one * pad * 2f;
            _ring.anchorMin = _ring.anchorMax = _ring.pivot = new Vector2(0.5f, 0.5f);
            _ring.anchoredPosition = target.center;
            _ring.sizeDelta = ringSize;
            if (_ringLine != null)
            {
                Color bright = _nudge ? Color.white : Kit.GoldBright;
                _ringLine.color = Color.Lerp(Kit.Gold, bright, 0.35f + 0.65f * pulse);
            }

            // Which side the arrow comes from: from above, unless the target is near the top (the coach
            // card and banners live there) or at the right edge (End Turn, where the column is full above).
            Rect bounds = _root.rect;
            // Nothing of the hint may sit under the coach card, so its lower edge is the top limit.
            float coach = TutorialGuide.CoveredHeight;
            float topLimit = bounds.yMax - (coach > 0f ? coach + CardGap : EdgeMargin);
            float arrowLength0 = ArrowRows.Length * Unit * scale * nudge;
            // Room an arrow from above needs: ring, gap, arrow and callout stacked over the target.
            float roomAbove = ringSize.y / 2f + ArrowGap + BobDistance + arrowLength0 + 4f + CalloutHeight * scale;
            Vector2 back;      // from the tip, toward the arrow's tail
            float angle;
            Vector2 tip;
            if (target.center.y + roomAbove > topLimit)
            {
                back = Vector2.down; angle = 180f;
                tip = new Vector2(target.center.x, target.center.y - ringSize.y / 2f - ArrowGap);
            }
            else if (target.center.x > bounds.xMax - RightLane)
            {
                back = Vector2.left; angle = 90f;
                tip = new Vector2(target.center.x - ringSize.x / 2f - ArrowGap, target.center.y);
            }
            else
            {
                back = Vector2.up; angle = 0f;
                tip = new Vector2(target.center.x, target.center.y + ringSize.y / 2f + ArrowGap);
            }

            // Bob toward the target and back.
            float bob = pulse * BobDistance * (_nudge ? 1.4f : 1f);
            Vector2 position = tip + back * bob;
            _arrow.anchoredPosition = position;
            _arrow.localRotation = Quaternion.Euler(0f, 0f, angle);
            _arrow.localScale = Vector3.one * (scale * nudge);
            Color arrowColor = _nudge ? Color.Lerp(Kit.GoldBright, Color.white, pulse) : Kit.Gold;
            for (int i = 0; i < _arrowParts.Length; i++)
                _arrowParts[i].color = arrowColor;

            // Callout: past the arrow's tail, edge against it.
            float arrowLength = ArrowRows.Length * Unit * scale * nudge;
            _calloutText.text = label;
            _calloutText.ForceMeshUpdate();
            float width = _calloutText.preferredWidth + CalloutPad * 2f;
            Vector2 size = new Vector2(width, CalloutHeight);
            _callout.anchorMin = _callout.anchorMax = new Vector2(0.5f, 0.5f);
            _callout.pivot = new Vector2(0.5f - back.x * 0.5f, 0.5f - back.y * 0.5f);
            _callout.sizeDelta = size;
            Vector2 anchor = position + back * (arrowLength + 4f);
            // Keep it on screen sideways, so a target near an edge still shows its words.
            // The callout is drawn at `scale`, so its real size is bigger than sizeDelta.
            Vector2 real = size * scale;
            float minX = bounds.xMin + EdgeMargin + (_callout.pivot.x * real.x);
            float maxX = bounds.xMax - EdgeMargin - ((1f - _callout.pivot.x) * real.x);
            anchor.x = Mathf.Clamp(anchor.x, minX, Mathf.Max(minX, maxX));
            // And up and down: under the coach card at the top, above the screen edge at the bottom.
            float minY = bounds.yMin + EdgeMargin + (_callout.pivot.y * real.y);
            float maxY = topLimit - ((1f - _callout.pivot.y) * real.y);
            anchor.y = Mathf.Clamp(anchor.y, minY, Mathf.Max(minY, maxY));
            _callout.anchoredPosition = anchor;
            _callout.localScale = Vector3.one * scale;
            if (_calloutLine != null)
                _calloutLine.color = _nudge ? Color.Lerp(Kit.Gold, Kit.GoldBright, pulse) : Kit.Gold;
        }
    }
}
