using SoulBind.Core;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    // Inside the namespace, so it wins over the old SoulBind.Element in Card.cs.
    using Element = SoulBind.Core.Element;

    /// <summary>
    /// The How to Play pictures as small game scenes: the map's own hex tiles as a floor, the real Apostle frames,
    /// the real cards and the real effect animations. This file builds the pieces; HelpPopupAnimations.cs plays them.
    /// Every piece falls back on its own when its art is missing (a drawn hex, a block for the Apostle, a drawn
    /// card, a soft glow for an effect), so a page is never blank and one missing slot does not spoil the rest.
    /// </summary>
    public sealed partial class HelpPopup
    {
        // ---------- Sizes shared by the scenes (canvas pixels, from the page's middle, y up) ----------

        private const float TileW = 124f;                       // a pointy hex: as wide as its row spacing
        private const float TileGap = 128f;                     // centre to centre in a row (a thin seam shows the grid)
        private const float TileDepth = 12f;                    // the drawn hex's dark edge
        private const float TileFaceH = TileW * 1.1547f;        // 2 / sqrt(3), the height of a pointy hex face
        private const float TileH = TileFaceH + TileDepth;
        private const float ActorHeight = 120f;                 // the Apostle is drawn about this tall (whole sprite pixels)
        private const float FeetOffset = 0f;                    // feet stand on the middle of the hex's root (its face centre is a few pixels higher)
        private const float CardW = 84f;
        private const float CardH = 118f;                       // 5:7, like the card art

        // A dark red glow rising from the floor, derived from UiKit's red so no new colour is introduced here.
        private static readonly Color LavaTint = new Color(UiKit.SevereCorruption.r, UiKit.SevereCorruption.g,
            UiKit.SevereCorruption.b, 0.22f);

        // Text sizes: 20 px on desktop and 26 px on phones are the least that stays readable.
        private static float MinText => Application.isMobilePlatform ? 26f : 20f;
        private static float Txt(float size) => Mathf.Max(size, MinText);

        private static Color MySeat => ApostleColors.Palette(ApostleColors.LocalChoice);
        private static Color RivalSeat => ApostleColors.Palette((ApostleColors.LocalChoice + 1) % SeatColors.Count);

        private BoardView _boardCache;
        private bool _boardLooked;

        // The sprites live on the BoardView, which may not exist (the main menu has none).
        private BoardView FindBoard()
        {
            if (!_boardLooked || _boardCache == null)
            {
                _boardLooked = true;
                _boardCache = FindAnyObjectByType<BoardView>();
            }
            return _boardCache;
        }

        // ---------- Small helpers ----------

        // Whole-number zoom for pixel art when the sprite is smaller than the target, a plain fit when it is bigger.
        private static float PixelScale(float sourceHeight, float targetHeight)
        {
            if (sourceHeight <= 0f)
                return 1f;
            float k = targetHeight / sourceHeight;
            return k >= 1f ? Mathf.Max(1f, Mathf.Round(k)) : k;
        }

        private static bool Has(Sprite[] frames) => frames != null && frames.Length > 0;

        private static Sprite[] OrFrames(Sprite[] preferred, Sprite[] fallback) => Has(preferred) ? preferred : fallback;

        // The frame for a clock reading: loops, or holds the last frame.
        private static Sprite FrameAt(Sprite[] frames, float fps, float clock, bool loop)
        {
            if (!Has(frames))
                return null;
            int index = (int)(Mathf.Max(0f, clock) * Mathf.Max(1f, fps));
            return frames[loop ? index % frames.Length : Mathf.Min(index, frames.Length - 1)];
        }

        // A soft red glow under the floor and a faint haze, so the scene reads as the island over lava.
        private static void SceneBackdrop(RectTransform page)
        {
            RectTransform rect = UiKit.CreateRect("Lava", page);
            Put(rect, 0f, -170f, 1100f, 300f);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = MotionStyle.Glow;
            image.color = LavaTint;
            image.raycastTarget = false;
        }

        // Text that floats up and fades. k runs 0 to 1; outside that it is hidden.
        private static void FloatText(TMP_Text text, float k, float x, float y, float rise)
        {
            if (text == null)
                return;
            bool on = k > 0f && k < 1f;
            SetAlpha(text, on ? 1f - MotionStyle.InOut(Seg(k, 0.55f, 1f)) : 0f);
            SetPos(text.rectTransform, x, y + rise * MotionStyle.Out(k));
            SetScale(text.rectTransform, 0.7f + 0.3f * MotionStyle.Out(Seg(k, 0f, 0.2f)));
        }

        private TMP_Text MakeFloat(RectTransform page, string name, string text, float size, Color color)
        {
            TMP_Text label = Text(page, name, text, Txt(size), color, 0f, 0f, 320f, 70f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            SetAlpha(label, 0f);
            return label;
        }

        // ---------- The Apostle ----------

        /// <summary>
        /// One Apostle made of the real AvatarSkin frames, flipped by the clock. Its feet are at the rect's pivot.
        /// form: 0 normal, 1 Corrupted (5+), 2 severe (10+). Empty clips fall back the way the board does.
        /// </summary>
        private sealed class Actor
        {
            public RectTransform Rect;
            public Image Image;
            public AvatarSkin Skin;
            public float K = 1f;      // screen pixels per sprite pixel
            public bool HasArt;
            public bool Mirror;       // the severe art is sometimes the other side's frames, turned round
            private Sprite _shown;
            private Color _seat = Color.white;
            private Color _tint = Color.white;
            private Color _lightTint = Color.white;

            public void SetSeat(Color seat)
            {
                _seat = seat;
                // The board uses a shader that tints grey pixels fully and painted ones lightly. A plain UI Image
                // can only do one tint, so the Corrupted and severe forms get the lighter one.
                _tint = Skin != null ? Skin.Tinted(seat) : seat;
                _lightTint = Skin != null ? Color.Lerp(Color.white, _tint, Skin.PaintedTintFraction) : seat;
            }

            public void Apply(int form)
            {
                Image.color = !HasArt ? _seat : form == 0 ? _tint : _lightTint;
            }

            public void Show(Sprite sprite)
            {
                if (sprite == null || sprite == _shown)
                    return;
                _shown = sprite;
                Image.sprite = sprite;
                Rect.sizeDelta = sprite.rect.size * K;
            }

            public void Place(float x, float y, float scale = 1f)
            {
                Rect.anchoredPosition = new Vector2(x, y);
                Rect.localScale = new Vector3(Mirror ? -scale : scale, scale, 1f);
            }

            private static Sprite[] Look(Sprite[] normal, Sprite[] corrupted, Sprite[] severe, int form)
            {
                if (form >= 2 && Has(severe))
                    return severe;
                if (form >= 1 && Has(corrupted))
                    return corrupted;
                return normal;
            }

            public void Idle(int form, bool faceRight, float clock)
            {
                if (!HasArt)
                    return;
                Mirror = false;
                Sprite[] frames = Skin.Idle;
                if (form >= 2)
                {
                    if (faceRight && Skin.MirrorSevereIdleLeft && Has(Skin.SevereIdleLeft))
                    {
                        frames = Skin.SevereIdleLeft; // the right-facing severe idle still has the grey hood
                        Mirror = true;
                    }
                    else
                    {
                        frames = OrFrames(faceRight ? Skin.SevereIdleRight : Skin.SevereIdleLeft,
                            OrFrames(faceRight ? Skin.CorruptedIdleRight : Skin.CorruptedIdleLeft, Skin.Idle));
                    }
                }
                else if (form == 1)
                {
                    frames = OrFrames(faceRight ? Skin.CorruptedIdleRight : Skin.CorruptedIdleLeft, Skin.Idle);
                }
                Show(FrameAt(frames, Skin.IdleFps, clock, true));
            }

            // Walking to the right (all the scenes walk that way).
            public void Walk(int form, float clock)
            {
                if (!HasArt)
                    return;
                Mirror = false;
                Sprite[] frames = Look(Skin.WalkRight, Skin.CorruptedWalkRight, Skin.SevereWalkRight, form);
                if (Has(frames))
                    Show(FrameAt(frames, Skin.WalkFps, clock, true));
                else
                    Idle(form, true, clock);
            }

            // A strike to the right, played once. The Corrupted form has no attack art, so (like the board) it borrows its walk.
            public void Attack(int form, float clock)
            {
                if (!HasArt)
                    return;
                Mirror = false;
                Sprite[] frames = Look(Skin.AttackRight, Skin.CorruptedWalkRight, Skin.SevereAttackRight, form);
                if (Has(frames))
                    Show(FrameAt(frames, Skin.AttackFps, clock, false));
                else
                    Idle(form, true, clock);
            }

            // Hit from the left or the right, played once.
            public void Damaged(int form, bool attackerRight, float clock)
            {
                if (!HasArt)
                    return;
                Mirror = false;
                Sprite[] frames;
                if (form >= 2 && attackerRight && !Has(Skin.SevereDamagedRight) && Has(Skin.SevereDamagedLeft))
                {
                    frames = Skin.SevereDamagedLeft;
                    Mirror = true;
                }
                else
                {
                    frames = attackerRight
                        ? Look(Skin.DamagedRight, Skin.CorruptedDamagedRight, Skin.SevereDamagedRight, form)
                        : Look(Skin.DamagedLeft, Skin.CorruptedDamagedLeft, Skin.SevereDamagedLeft, form);
                }
                if (Has(frames))
                    Show(FrameAt(frames, Skin.DamagedFps, clock, false));
                else
                    Idle(form, true, clock);
            }
        }

        // The feet sit at the Image's bottom middle, so a position is where the Apostle stands.
        private static Actor MakeActor(RectTransform page, string name, Color seat)
        {
            RectTransform rect = UiKit.CreateRect(name, page);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0f);
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;

            AvatarSkin skin = AvatarSkin.Current;
            var actor = new Actor { Rect = rect, Image = image, Skin = skin };
            Sprite first = skin != null && skin.HasFrames ? skin.Idle[0] : null;
            actor.HasArt = first != null;
            if (first != null)
            {
                actor.K = PixelScale(first.rect.height, ActorHeight);
                actor.Show(first);
            }
            else
            {
                rect.sizeDelta = new Vector2(34f, 60f); // a plain block stands in
            }
            actor.SetSeat(seat);
            actor.Apply(0);
            return actor;
        }

        // ---------- Effect animations (FxLibrary clips) ----------

        /// <summary>
        /// One FxLibrary clip played as a UI image. A clip with no frames shows a soft coloured glow instead,
        /// so the moment still has something to look at.
        /// </summary>
        private sealed class Fx
        {
            public RectTransform Rect;
            public Image Image;
            public FrameClip Clip;
            public float Target;          // how tall the effect is drawn
            public float K = 1f;
            public Color Fallback;
            public bool FallbackLoops;
            public float Window = 0.9f;   // how long the glow lasts when the clip is missing
            private Sprite _shown;

            public bool HasClip => Clip.HasFrames;

            // local: seconds since the effect started (below 0 hides it). x, y: its middle.
            public void Show(float local, float x, float y, float fade = 1f)
            {
                if (Image == null)
                    return;
                if (local < 0f || fade <= 0f)
                {
                    Image.enabled = false;
                    return;
                }

                if (HasClip)
                {
                    float fps = Clip.Fps > 0f ? Clip.Fps : 12f;
                    int count = Clip.Frames.Length;
                    int index = (int)(local * fps);
                    if (!Clip.Loop && index >= count)
                    {
                        Image.enabled = false;
                        return;
                    }
                    Sprite sprite = Clip.Frames[Clip.Loop ? index % count : index];
                    if (sprite == null)
                    {
                        Image.enabled = false;
                        return;
                    }
                    if (sprite != _shown)
                    {
                        _shown = sprite;
                        Image.sprite = sprite;
                        Rect.sizeDelta = sprite.rect.size * K;
                    }
                    Image.color = new Color(1f, 1f, 1f, fade);
                }
                else
                {
                    if (!FallbackLoops && local > Window)
                    {
                        Image.enabled = false;
                        return;
                    }
                    float p = FallbackLoops ? 0.7f + 0.3f * Mathf.Sin(local * 6f) : Mathf.Sin(Mathf.PI * Mathf.Clamp01(local / Window));
                    float size = Target * (0.9f + 0.3f * p);
                    Rect.sizeDelta = new Vector2(size, size);
                    Color c = Fallback;
                    c.a = 0.6f * p * fade;
                    Image.color = c;
                }
                Rect.anchoredPosition = new Vector2(x, y);
                Image.enabled = true;
            }
        }

        private static Fx MakeFx(RectTransform page, string name, FrameClip clip, float target, Color fallback,
            bool fallbackLoops = false)
        {
            RectTransform rect = UiKit.CreateRect(name, page);
            Put(rect, 0f, 0f, target, target);
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.enabled = false;
            var fx = new Fx { Rect = rect, Image = image, Clip = clip, Target = target, Fallback = fallback, FallbackLoops = fallbackLoops };
            if (clip.HasFrames)
            {
                Sprite first = null;
                for (int i = 0; i < clip.Frames.Length && first == null; i++)
                    first = clip.Frames[i];
                if (first != null)
                    fx.K = PixelScale(first.rect.height, target);
                else
                    fx.Clip = default(FrameClip); // all slots empty: treat as missing
            }
            if (!fx.HasClip)
                image.sprite = MotionStyle.Glow;
            return fx;
        }

        // ---------- Hex tiles ----------

        // A map tile: the board's plain art (or a drawn hex in the board's tile colour), optionally tinted, with the
        // floating special-tile icon over it, like the real map (BoardView.floatSpecialTiles).
        private sealed class TilePiece
        {
            public RectTransform Root;
            public Graphic Base;
            public Color BaseColor;

            public void Flash(float k)
            {
                if (Base != null)
                    Base.color = Color.Lerp(BaseColor, Color.white, Mathf.Clamp01(k));
            }
        }

        private TilePiece MakeTile(RectTransform page, string name, float x, float y, bool tinted, Color tint,
            Sprite specialArt, int fallbackKind)
        {
            BoardView board = FindBoard();
            Sprite plainArt = board != null ? board.PlainTileArt : null;
            Color plain = board != null ? board.PlainTileColor : StoneColor;

            var piece = new TilePiece();
            if (plainArt != null)
            {
                piece.BaseColor = tinted ? tint : Color.white;
                RectTransform rect = Pic(page, name, plainArt, piece.BaseColor, x, y, TileW, TileH);
                piece.Root = rect;
                piece.Base = rect.GetComponent<Image>();
            }
            else
            {
                piece.BaseColor = tinted ? tint : plain;
                Color side = new Color(piece.BaseColor.r * 0.5f, piece.BaseColor.g * 0.5f, piece.BaseColor.b * 0.5f, 1f);
                HexShape hex = Hex(page, name, piece.BaseColor, side, x, y, TileW, TileH, TileDepth);
                piece.Root = hex.rectTransform;
                piece.Base = hex;
            }

            if (fallbackKind >= 0)
            {
                if (specialArt != null)
                    Pic(piece.Root, "Art", specialArt, Color.white, 0f, TileDepth * 0.5f, TileW * 0.78f, TileW * 0.78f);
                else
                    DrawTileIcon(piece.Root, fallbackKind, 0f, TileDepth * 0.5f, 0.5f);
            }
            return piece;
        }

        // A dotted line of small squares between two x positions at one height.
        private static Image[] MakeDots(RectTransform page, string name, float x0, float x1, float y, int count)
        {
            var dots = new Image[count];
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(x0, x1, count > 1 ? i / (float)(count - 1) : 0f);
                dots[i] = Block(page, name + i, UiKit.Gold, x, y, 10f, 10f).GetComponent<Image>();
            }
            return dots;
        }

        // ---------- Cards ----------

        private sealed class CardPiece
        {
            public RectTransform Rect;
            public Image Image;
            public Sprite Front, Back;
            public GameObject Label;      // only a drawn card has one
            public bool HasArt;
            private int _face = -1;

            public void SetFace(bool up)
            {
                int face = up ? 1 : 0;
                if (face == _face)
                    return;
                _face = face;
                if (Front != null && Image != null)
                    Image.sprite = up || Back == null ? Front : Back;
                else if (Label != null)
                    Label.SetActive(up); // a drawn card has no back art: its name just disappears while it is face down
            }

            // Width squashed to nothing and back, with the face swapped at the thin point. p: 0 face down, 1 face up.
            public void Flip(float p)
            {
                float width = Mathf.Abs(Mathf.Cos(p * Mathf.PI));
                SetFace(p > 0.5f);
                Rect.localScale = new Vector3(Mathf.Max(0.02f, width) * _scale, _scale, 1f);
            }

            private float _scale = 1f;

            public void Place(float x, float y, float angle, float scale = 1f)
            {
                _scale = scale;
                Rect.anchoredPosition = new Vector2(x, y);
                Rect.localRotation = Quaternion.Euler(0f, 0f, angle);
                Rect.localScale = new Vector3(scale, scale, 1f);
            }

            // 0 dark, 1 as drawn. A drawn card keeps its look (its colour is its fill).
            public void Dim(float v)
            {
                if (HasArt && Image != null)
                {
                    float g = Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(v));
                    Image.color = new Color(g, g, g, 1f);
                }
            }
        }

        private static CardPiece MakeCard(RectTransform page, string name, ArcanaId id, float w, float h)
        {
            CardArtLibrary art = CardArtLibrary.Current;
            Sprite front = art != null ? art.GetFront(id) : null;
            Sprite back = art != null ? art.Back : null;
            RectTransform rect = front != null
                ? Pic(page, name, front, Color.white, 0f, 0f, w, h)
                : DrawnCard(page, name, 0f, 0f, w, h, CardCatalog.Get(id).Name.ToUpperInvariant());
            Transform label = rect.Find("Label");
            return new CardPiece
            {
                Rect = rect,
                Image = rect.GetComponent<Image>(),
                Front = front,
                Back = back,
                Label = label != null ? label.gameObject : null,
                HasArt = front != null,
            };
        }

        // ================= Page 1: Goal =================

        private TMP_Text _goalNumber;
        private RectTransform _goalCounterIcon;
        private Actor _goalHero;
        private Fx _goalAura;
        private TilePiece _goalAscension;
        private Image _goalGlow;
        private Image[] _goalTrail;
        private const float GoalRowY = -62f;
        private const float GoalLeft = -2f * TileGap;
        private const float GoalRight = 2f * TileGap;

        private void BuildGoal(RectTransform page)
        {
            SceneBackdrop(page);
            FxLibrary fx = FxLibrary.Current;

            // The big counter at the top.
            Sprite soul = UiSkin.Current != null ? UiSkin.Current.ApostleHudSoulIcon : null;
            _goalNumber = Text(page, "Souls", $"{GameConstants.SoulsToAwaken}", 120f, UiKit.GoldBright, 40f, 128f, 340f, 150f);
            _goalNumber.textWrappingMode = TextWrappingModes.NoWrap;
            _goalCounterIcon = Icon(page, "SoulIcon", soul, UiKit.Gold, -150f, 128f, 100f);
            Text(page, "SoulsLabel", "SOULS", Txt(30f), UiKit.Soft, 215f, 118f, 200f, 50f);

            // The floor: five plain hexes, the last one gold (the Ascension hex) with a glow under it.
            RectTransform glow = UiKit.CreateRect("AscensionGlow", page);
            Put(glow, GoalRight, GoalRowY, 300f, 300f);
            _goalGlow = glow.gameObject.AddComponent<Image>();
            _goalGlow.sprite = MotionStyle.Glow;
            _goalGlow.raycastTarget = false;
            for (int i = 0; i < 5; i++)
            {
                bool end = i == 4;
                TilePiece tile = MakeTile(page, "GoalTile" + i, (i - 2) * TileGap, GoalRowY, end, UiKit.GoldBright, null, -1);
                if (end)
                    _goalAscension = tile;
            }

            // The dotted route between the first and last hex.
            _goalTrail = MakeDots(page, "Trail", GoalLeft, GoalRight, GoalRowY + TileDepth * 0.5f, 13);

            // The awakened aura sits behind the Apostle.
            _goalAura = MakeFx(page, "AwakenedAura", fx != null ? fx.AwakenedAura : default(FrameClip), 170f, UiKit.GoldBright, true);
            _goalHero = MakeActor(page, "Apostle", MySeat);

            Text(page, "StartLabel", "START", Txt(22f), UiKit.Soft, GoalLeft, -168f, 260f, 34f);
            Text(page, "AscensionLabel", "ASCENSION HEX", Txt(22f), UiKit.GoldBright, GoalRight, -168f, 320f, 34f);
        }

        // ================= Page 2: Turn =================

        private Image[] _pips;
        private Sprite _pipLit, _pipSpent;
        private Actor _turnHero, _turnFoe;
        private readonly TilePiece[] _turnTiles = new TilePiece[3];
        private readonly CardPiece[] _turnHand = new CardPiece[3];
        private RectTransform _turnSlot;
        private Image _turnSlotImage;
        private RectTransform _turnSoul;
        private Graphic _turnSoulGraphic;
        private TMP_Text _turnCostMove, _turnCostCard, _turnDamage, _turnSoulText;
        private int _turnCardCap;
        private int _turnCardAttack;
        private const float TurnRowY = -15f;
        private const float TurnPipY = 158f;
        private const float TurnHandY = -140f;
        private const float TurnHandX = -250f;     // where the played card starts
        private const float TurnSlotX = 330f;

        private void BuildTurn(RectTransform page)
        {
            SceneBackdrop(page);
            UiSkin skin = UiSkin.Current;
            CardDefinition played = CardCatalog.Get(ArcanaId.Magician);
            _turnCardCap = played.Cap;
            _turnCardAttack = played.Attack;

            // Capacity pips along the top.
            Sprite lit = skin != null ? skin.CapacityPipLit : null;
            Sprite spent = skin != null ? skin.CapacityPipSpent : null;
            const float pip = 52f;
            const float gap = 16f;
            int count = GameConstants.Phase1Capacity;
            float left = -(count * pip + (count - 1) * gap) / 2f + pip / 2f;
            _pips = new Image[count];
            _pipLit = lit;
            _pipSpent = spent;
            for (int i = 0; i < count; i++)
            {
                bool on = i < LitPips;
                Sprite sprite = on ? lit : spent;
                float x = left + i * (pip + gap);
                RectTransform pipRect = sprite != null
                    ? Pic(page, "Pip" + i, sprite, Color.white, x, TurnPipY, pip, pip)
                    : Block(page, "Pip" + i, on ? UiKit.Gold : UiKit.Raised, x, TurnPipY, pip * 0.8f, pip * 0.8f);
                _pips[i] = pipRect.GetComponent<Image>();
            }
            Text(page, "CapacityLabel", "CAPACITY", Txt(22f), UiKit.Soft, -400f, TurnPipY, 220f, 36f);

            // Three hexes: you, the empty one you step onto, the enemy.
            for (int i = 0; i < 3; i++)
                _turnTiles[i] = MakeTile(page, "TurnTile" + i, (i - 1) * TileGap, TurnRowY, false, Color.white, null, -1);

            // Your hand and the queue slot at the bottom.
            Text(page, "HandLabel", "HAND", Txt(22f), UiKit.Soft, -325f, -75f, 160f, 34f);
            Text(page, "QueueLabel", "QUEUE", Txt(22f), UiKit.Soft, TurnSlotX, -75f, 160f, 34f);
            _turnSlot = UiKit.Box(page, "QueueSlot", UiKit.Inset, UiKit.GoldLine, 6f, 2f);
            Put(_turnSlot, TurnSlotX, TurnHandY, 76f, 104f);
            _turnSlotImage = _turnSlot.GetComponent<Image>();

            // The two Apostles stand on the floor; the hand is made after them so the flying card passes over.
            _turnHero = MakeActor(page, "Apostle", MySeat);
            _turnFoe = MakeActor(page, "Rival", RivalSeat);
            ArcanaId[] hand = { ArcanaId.HighPriestess, ArcanaId.Empress, ArcanaId.Magician };
            for (int i = 0; i < hand.Length; i++)
                _turnHand[i] = MakeCard(page, "Hand" + i, hand[i], 68f, 95f);

            // The soul that is stolen flies from the enemy to you.
            Sprite soul = skin != null ? skin.ApostleHudSoulIcon : null;
            _turnSoul = Icon(page, "StolenSoul", soul, UiKit.Gold, 0f, 0f, 56f);
            _turnSoulGraphic = _turnSoul.GetComponent<Graphic>();

            _turnCostMove = MakeFloat(page, "CostMove", $"-{GameConstants.MoveCapacityCost}", 40f, UiKit.GoldBright);
            _turnCostCard = MakeFloat(page, "CostCard", $"-{_turnCardCap}", 40f, UiKit.GoldBright);
            _turnDamage = MakeFloat(page, "Damage", $"-{_turnCardAttack}", 52f, UiKit.SevereCorruption);
            _turnSoulText = MakeFloat(page, "SoulGain", $"+{GameConstants.SoulsStolenPerAttack}", 40f, UiKit.GoldBright);
        }

        // ================= Page 3: Stats =================

        private Actor _statHero;
        private Fx _statAura;
        private int _popShown = -1;
        private TMP_Text _soulsValue;
        private const float StatsRowY = -100f;

        private void BuildStats(RectTransform page)
        {
            SceneBackdrop(page);
            UiSkin skin = UiSkin.Current;
            FxLibrary fx = FxLibrary.Current;

            // Three counters above the Apostle: icon and number, then its name and a line of rule.
            Counter(page, 0, -340f, skin != null ? skin.ApostleHudHeart : null, UiKit.Vessel,
                "VESSEL", $"{GameConstants.StartingVessel} AT START");
            Counter(page, 1, 0f, skin != null ? skin.ApostleHudSoulIcon : null, UiKit.Gold,
                "SOULS", $"{GameConstants.SoulsToAwaken} TO AWAKEN");
            Counter(page, 2, 340f, skin != null ? skin.ApostleHudCorruptionIcon : null, UiKit.Corruption,
                "CORRUPTION", $"{GameConstants.CorruptionThreshold} AND {GameConstants.SevereCorruptionThreshold} CHANGE YOU");

            _vesselValue = Text(page, "VesselValue", "", Txt(56f), UiKit.Vessel, -270f, 148f, 150f, 70f);
            _soulsValue = Text(page, "SoulsValue", "", Txt(56f), UiKit.Gold, 70f, 148f, 150f, 70f);
            _corruptionValue = Text(page, "CorruptionValue", "", Txt(56f), UiKit.Corruption, 410f, 148f, 150f, 70f);
            _damagePop = MakeFloat(page, "DamagePop", $"-{GameConstants.CorruptedDamage}", 56f, UiKit.SevereCorruption);
            _vesselValue.textWrappingMode = TextWrappingModes.NoWrap;
            _soulsValue.textWrappingMode = TextWrappingModes.NoWrap;
            _corruptionValue.textWrappingMode = TextWrappingModes.NoWrap;

            MakeTile(page, "StatsTile", 0f, StatsRowY, false, Color.white, null, -1);
            _statAura = MakeFx(page, "CorruptionAura", fx != null ? fx.CorruptionAura : default(FrameClip), 170f, UiKit.Corruption, true);
            _statHero = MakeActor(page, "Apostle", MySeat);
        }

        // One stat: a big icon (or a coloured dot when the slot is empty), a bold name and a soft line of rule.
        private void Counter(RectTransform page, int index, float x, Sprite icon, Color color, string name, string line)
        {
            RectTransform rect = Icon(page, "StatIcon" + index, icon, color, x - 70f, 148f, 76f);
            _statIcons[index] = rect;
            Graphic g = rect.GetComponent<Graphic>();
            _statGraphics[index] = g;
            _statBase[index] = g != null ? g.color : Color.white;
            Text(page, "StatName" + index, name, Txt(30f), UiKit.Text, x, 98f, 320f, 44f);
            TMP_Text hint = Text(page, "StatLine" + index, line, Txt(22f), UiKit.Soft, x, 58f, 330f, 64f);
            hint.enableAutoSizing = true;
            hint.fontSizeMin = MinText;
            hint.fontSizeMax = Txt(22f);
        }

        // ================= Page 4: Tiles =================

        private const float TilesRowY = -5f;
        private const float TilesHeadY = 140f;
        private readonly TilePiece[] _tileSpecial = new TilePiece[3];
        private Actor _tileHero;
        private readonly Fx[] _tileFx = new Fx[3];
        private readonly TMP_Text[] _tileFloats = new TMP_Text[3];
        private static readonly int[] TileSlots = { 1, 3, 5 };       // which of the 7 hexes holds Heal, Purify, Soul
        private static float TileX(int slot) => (slot - 3) * 126f;   // the row of 7 hexes, centred

        private void BuildTiles(RectTransform page)
        {
            SceneBackdrop(page);
            BoardView board = FindBoard();
            FxLibrary fx = FxLibrary.Current;
            SpecialTileType[] types = { SpecialTileType.Heal, SpecialTileType.Purify, SpecialTileType.Soul };
            Color[] colors = { HealColor, PurifyColor, SoulColor };
            string[] names = { "HEAL", "PURIFY", "SOUL" };
            string[] lines =
            {
                $"+{GameConstants.HealTileAmount} VESSEL",
                $"-{GameConstants.PurifyTileAmount} CORRUPTION",
                $"+{GameConstants.SoulTileAmount} SOULS",
            };
            string[] floats =
            {
                $"+{GameConstants.HealTileAmount}",
                $"-{GameConstants.PurifyTileAmount} COR",
                $"+{GameConstants.SoulTileAmount} SOULS",
            };

            // Seven hexes in a row: plain ones with the three special ones between them.
            for (int slot = 0; slot < 7; slot++)
            {
                int kind = System.Array.IndexOf(TileSlots, slot);
                if (kind < 0)
                {
                    MakeTile(page, "TilesPlain" + slot, TileX(slot), TilesRowY, false, Color.white, null, -1);
                    continue;
                }
                Sprite art = board != null ? board.SpecialArt(types[kind]) : null;
                _tileSpecial[kind] = MakeTile(page, "Tile" + names[kind], TileX(slot), TilesRowY, true, colors[kind], art, kind);
                Text(page, "TileName" + kind, names[kind], Txt(30f), UiKit.Text, TileX(slot), -108f, 260f, 44f);
                Text(page, "TileLine" + kind, lines[kind], Txt(22f), UiKit.Soft, TileX(slot), -143f, 270f, 36f);
            }
            Text(page, "TileReturn", "RETURN EVERY PHASE", Txt(22f), UiKit.Gold, 0f, -175f, 600f, 34f);

            // Effects stand behind the Apostle; the floating amounts go over everything.
            _tileFx[0] = MakeFx(page, "HealFx", fx != null ? fx.HealAura : default(FrameClip), 170f, colors[0]);
            _tileFx[1] = MakeFx(page, "PurifyFx", fx != null ? fx.PurifyAura : default(FrameClip), 170f, colors[1]);
            _tileFx[2] = MakeFx(page, "SoulFx", fx != null ? fx.SoulPick : default(FrameClip), 150f, colors[2]);
            _tileHero = MakeActor(page, "Apostle", MySeat);
            for (int i = 0; i < 3; i++)
                _tileFloats[i] = MakeFloat(page, "TileFloat" + i, floats[i], 34f, Color.Lerp(colors[i], Color.white, 0.55f));
        }

        // ================= Page 5: Elements =================

        private readonly CardPiece[] _elCards = new CardPiece[ElementSlots * 2];
        private readonly Fx[] _elFx = new Fx[ElementSlots];
        private Image _elRing;

        private void BuildElements(RectTransform page)
        {
            SceneBackdrop(page);
            FxLibrary fx = FxLibrary.Current;
            string[] lines =
            {
                $"SHIELD +{ElementCombo.RadianceShield} DEF",
                $"CLEANSE -{ElementCombo.CelesteCorruptionReduction}",
                $"SHARPEN +{ElementCombo.CrimsonAttack} ATK",
                $"CURSE +{ElementCombo.NocturneCorruption}",
            };
            CardArtLibrary art = CardArtLibrary.Current;
            const float step = 260f;
            for (int i = 0; i < ElementSlots && i < ElementCombo.ElementCount; i++)
            {
                var element = (Element)i;
                float x = (i - 1.5f) * step;
                Color color = CardView.GetElementColor(element);
                Sprite medal = art != null ? art.GetElement(element) : null;
                _elemSprites[i] = medal;
                _elemColors[i] = color;
                _elemX[i] = x;

                // The first two cards of this element in the catalog.
                ArcanaId first = ArcanaId.Fool, second = ArcanaId.Magician;
                int found = 0;
                for (int c = 0; c < CardCatalog.All.Count && found < 2; c++)
                {
                    if (CardCatalog.All[c].Element != element)
                        continue;
                    if (found == 0)
                        first = CardCatalog.All[c].Id;
                    else
                        second = CardCatalog.All[c].Id;
                    found++;
                }
                if (found == 1)
                    second = first;
                _elCards[i * 2] = MakeCard(page, "ElemCardA" + i, first, CardW, CardH);
                _elCards[i * 2 + 1] = MakeCard(page, "ElemCardB" + i, second, CardW, CardH);

                if (medal != null)
                {
                    _elemMedals[i] = Pic(page, "Medal" + i, medal, Color.white, x, 10f, 72f, 72f);
                }
                else
                {
                    RectTransform dot = UiKit.Circle(page, "Medal" + i, 64f, color, UiKit.Gold, 3f);
                    Put(dot, x, 10f, 64f, 64f);
                    _elemMedals[i] = dot;
                }
                Text(page, "ElementName" + i, ElementNames[i], Txt(26f), color, x, -48f, step - 10f, 44f);
                _elemLines[i] = Text(page, "ElementLine" + i, lines[i], Txt(22f), UiKit.Soft, x, -96f, step - 10f, 60f);

                _elFx[i] = MakeFx(page, "ElementFx" + i, fx != null ? fx.GetCardElement(element) : default(FrameClip), 170f, color);
            }
            _elemCombo = Text(page, "Combo", $"{ElementCombo.CardsNeeded} OF A KIND = COMBO", Txt(30f), UiKit.GoldBright, 0f, -158f, 900f, 50f);

            // The ring that bursts when the cards meet, used only where an element has no effect animation.
            RectTransform ring = UiKit.CreateRect("ComboBurst", page);
            Put(ring, 0f, 105f, 130f, 130f);
            _elRing = ring.gameObject.AddComponent<Image>();
            _elRing.sprite = MotionStyle.Ring;
            _elRing.raycastTarget = false;
        }

        // ================= Page 6: Cards =================

        private readonly CardPiece[] _deck = new CardPiece[5];
        private static readonly ArcanaId[] DeckCards =
            { ArcanaId.Magician, ArcanaId.HighPriestess, ArcanaId.Fool, ArcanaId.Emperor, ArcanaId.Sun };
        private const int FoolSlot = 2;
        private static readonly float[] DeckX = { -300f, -150f, 0f, 150f, 300f };
        private static readonly float[] DeckY = { -75f, -62f, -58f, -62f, -75f };
        private static readonly float[] DeckAngle = { 12f, 6f, 0f, -6f, -12f };
        private const float DeckStartY = -58f;

        private void BuildCards(RectTransform page)
        {
            SceneBackdrop(page);
            // Counted from the catalog so a new card never leaves this number stale.
            Text(page, "Count", $"{CardCatalog.All.Count} ARCANA", 76f, UiKit.GoldBright, 0f, 138f, 800f, 100f);

            // The Fool is made last, so it lies on top when it lifts.
            int[] order = { 0, 1, 3, 4, FoolSlot };
            for (int n = 0; n < order.Length; n++)
            {
                int i = order[n];
                _deck[i] = MakeCard(page, "Deck" + i, DeckCards[i], 130f, 182f);
            }
        }
    }
}
