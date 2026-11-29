using SoulBind.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// The How to Play scenes as short looping demonstrations. Every page is a pure function of one clock
    /// (ApplyPage): the same time always gives the same picture, so a tab that is opened again simply starts
    /// the clock at 0, and the "still" version for reduced motion is the same code at a rest time (-1).
    /// The clock runs on unscaled time, so the popup keeps playing while the match is paused behind it.
    /// The pieces (real hex tiles, Apostle frames, cards and effect clips) are built in HelpPopupScenes.cs;
    /// this file only moves them and picks their frames.
    /// </summary>
    public sealed partial class HelpPopup
    {
        // Seconds per loop, the last half second of each is a fade out and back in. Tune a page's speed here,
        // or all of them at once with MotionStyle.Speed.
        private static readonly float[] LoopSeconds = { 6.4f, 7.0f, 7.0f, 7.0f, 7.0f, 6.0f };

        private const int ElementSlots = 4;
        private const float ElementCycle = 1.75f;  // seconds per element on the Elements page

        // Counters and floating numbers (built by HelpPopupScenes.cs).
        private readonly RectTransform[] _statIcons = new RectTransform[3];
        private readonly Graphic[] _statGraphics = new Graphic[3];
        private readonly Color[] _statBase = new Color[3];
        private TMP_Text _vesselValue, _corruptionValue, _damagePop;
        // Elements.
        private readonly Sprite[] _elemSprites = new Sprite[ElementSlots];
        private readonly Color[] _elemColors = new Color[ElementSlots];
        private readonly float[] _elemX = new float[ElementSlots];
        private readonly RectTransform[] _elemMedals = new RectTransform[ElementSlots];
        private readonly TMP_Text[] _elemLines = new TMP_Text[ElementSlots];
        private TMP_Text _elemCombo;

        // The clock, and what was last written (so text is only rebuilt when a number really changes).
        private float _t;
        private bool _animate;
        private int _goalShown = -1, _vesselShown = -1, _corruptionShown = -1, _soulsShown = -1;

        // Called by ShowPage: start the page's loop from its first frame, or show the still picture.
        private void RestartAnimation()
        {
            // Low graphics hold still, like the other glows (GraphicsQuality.AnimateUi).
            _animate = SoulBind.Managers.GraphicsQuality.AnimateUi;
            _t = 0f;
            _goalShown = _vesselShown = _corruptionShown = _soulsShown = -1;
            _popShown = -1;
            ApplyPage(_page, _animate ? 0f : -1f);
        }

        // Runs only while the popup is active, so closing it stops everything.
        private void Update()
        {
            if (!_animate)
                return;
            float length = LoopSeconds[_page];
            _t += Time.unscaledDeltaTime * MotionStyle.Speed;
            if (_t >= length)
                _t %= length;
            ApplyPage(_page, _t);
        }

        // t < 0 means the still picture.
        private void ApplyPage(int page, float t)
        {
            bool rest = t < 0f;
            // The whole scene fades in at the start and out at the end, hiding the jump back to the first frame.
            CanvasGroup group = _groups[page];
            if (group != null)
            {
                float length = LoopSeconds[page];
                group.alpha = rest ? 1f : Seg(t, 0f, 0.2f) * (1f - Seg(t, length - 0.35f, length));
            }
            switch (page)
            {
                case 0: ApplyGoal(t, rest); break;
                case 1: ApplyTurn(t, rest); break;
                case 2: ApplyStats(t, rest); break;
                case 3: ApplyTiles(t, rest); break;
                case 4: ApplyElements(t, rest); break;
                default: ApplyCards(t, rest); break;
            }
        }

        // ---------- Small helpers ----------

        // 0 before a, 1 after b, a straight ramp between.
        private static float Seg(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));

        // 0 to 1 and back to 0 over a segment: a pop.
        private static float Bump(float t, float a, float b) => Mathf.Sin(Mathf.PI * Seg(t, a, b));

        private static void SetAlpha(Graphic g, float a)
        {
            if (g == null)
                return;
            Color c = g.color;
            c.a = Mathf.Clamp01(a);
            g.color = c;
        }

        private static void SetScale(RectTransform rect, float s)
        {
            if (rect != null)
                rect.localScale = new Vector3(s, s, 1f);
        }

        private static void SetPos(RectTransform rect, float x, float y)
        {
            if (rect != null)
                rect.anchoredPosition = new Vector2(x, y);
        }

        // Only rewrites the text when the number changed (no garbage every frame).
        private static void SetNumber(TMP_Text text, ref int shown, int value)
        {
            if (text == null || shown == value)
                return;
            shown = value;
            text.text = value.ToString();
        }

        // ---------- Goal: count to 20, awaken, then walk to the Ascension hex ----------

        private void ApplyGoal(float t, bool rest)
        {
            const float countA = 0.3f;
            const float countB = 1.6f;
            const float auraAt = 1.7f;
            const float walkA = 2.4f;
            const float walkB = 4.6f;
            const float flashB = 5.6f;
            float feet = GoalRowY + FeetOffset;

            int souls = rest ? GameConstants.SoulsToAwaken
                : Mathf.RoundToInt(GameConstants.SoulsToAwaken * MotionStyle.Out(Seg(t, countA, countB)));
            SetNumber(_goalNumber, ref _goalShown, souls);
            float pop = rest ? 0f : Bump(t, countB - 0.1f, countB + 0.3f);
            SetScale(_goalNumber != null ? _goalNumber.rectTransform : null, 1f + 0.12f * pop);
            SetScale(_goalCounterIcon, 1f + 0.15f * pop);

            // The Apostle walks the whole row in one glide with the walk frames playing.
            float walk = rest ? 0f : MotionStyle.InOut(Seg(t, walkA, walkB));
            float x = Mathf.Lerp(GoalLeft, GoalRight, walk);
            if (!rest && t >= walkA && t < walkB)
                _goalHero.Walk(0, t - walkA);
            else
                _goalHero.Idle(0, true, rest ? 0f : t);
            _goalHero.Apply(0);
            _goalHero.Place(x, feet);
            _goalAura.Show(rest ? -1f : t - auraAt, x, feet + ActorHeight * 0.5f);

            // Dots the Apostle has passed turn bright; the rest wait dim.
            for (int i = 0; i < _goalTrail.Length; i++)
            {
                float dotX = Mathf.Lerp(GoalLeft, GoalRight, i / (float)(_goalTrail.Length - 1));
                bool passed = x >= dotX - 4f;
                _goalTrail[i].color = rest ? UiKit.Gold
                    : passed ? UiKit.GoldBright : new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.3f);
            }

            // The Ascension hex glows all the time and flashes twice when the Apostle arrives.
            float flash = rest ? 0f : Mathf.Abs(Mathf.Sin(Seg(t, walkB, flashB) * Mathf.PI * 2f));
            float breathe = rest ? 0.3f : 0.3f + 0.1f * Mathf.Sin(t * 3f);
            if (_goalGlow != null)
                _goalGlow.color = new Color(UiKit.GoldBright.r, UiKit.GoldBright.g, UiKit.GoldBright.b, Mathf.Clamp01(breathe + 0.5f * flash));
            if (_goalAscension != null)
            {
                _goalAscension.Flash(0.7f * flash);
                SetScale(_goalAscension.Root, 1f + 0.08f * flash);
            }
        }

        // ---------- Turn: step, queue a card, strike; the pips drain as it goes ----------

        private static readonly float[] HandX = { -400f, -325f, TurnHandX };
        private static readonly float[] HandY = { TurnHandY - 3f, TurnHandY, TurnHandY - 3f };
        private static readonly float[] HandAngle = { 7f, 0f, -7f };

        private void ApplyTurn(float t, bool rest)
        {
            const float walkA = 0.3f;
            const float walkB = 1.1f;
            const float liftAt = 1.4f;
            const float flyA = 1.6f;
            const float flyB = 2.2f;
            const float strikeAt = 2.7f;
            const float hitAt = 3.0f;
            const float soulA = 3.3f;
            const float soulB = 4.1f;
            const float refillA = 5.2f;
            const float refillB = 5.8f;
            float feet = TurnRowY + FeetOffset;
            float chest = ActorHeight * 0.55f;
            float head = ActorHeight + 10f;
            float foeBase = TileGap;

            // Capacity: the step costs MoveCapacityCost, the card its CAP, then it refills for the next turn.
            int count = _pips.Length;
            int lit = LitPips;
            if (!rest)
            {
                int spent = Mathf.RoundToInt(GameConstants.MoveCapacityCost * Seg(t, walkB - 0.3f, walkB))
                    + Mathf.RoundToInt(_turnCardCap * Seg(t, flyB - 0.2f, flyB));
                int all = GameConstants.MoveCapacityCost + _turnCardCap;
                lit = Mathf.Max(0, count - spent);
                if (t >= refillA)
                    lit = Mathf.RoundToInt(Mathf.Lerp(count - all, count, Seg(t, refillA, refillB)));
            }
            for (int i = 0; i < count; i++)
            {
                bool on = i < lit;
                Sprite sprite = on ? _pipLit : _pipSpent;
                _pips[i].sprite = sprite;
                _pips[i].color = sprite != null ? Color.white : on ? UiKit.Gold : UiKit.Raised;
            }
            FloatText(_turnCostMove, rest ? 0f : Seg(t, walkB - 0.3f, walkB + 0.9f), 300f, TurnPipY + 5f, 24f);
            FloatText(_turnCostCard, rest ? 0f : Seg(t, flyB - 0.2f, flyB + 0.9f), 300f, TurnPipY + 5f, 24f);

            // You step onto the middle hex.
            float walk = rest ? 1f : MotionStyle.InOut(Seg(t, walkA, walkB));
            float heroX = Mathf.Lerp(-TileGap, 0f, walk);
            bool walking = !rest && t >= walkA && t < walkB;
            bool striking = !rest && t >= strikeAt && t < strikeAt + 0.7f;
            if (walking)
                _turnHero.Walk(0, t - walkA);
            else if (striking)
                _turnHero.Attack(0, t - strikeAt);
            else
                _turnHero.Idle(0, true, rest ? 0f : t);
            _turnHero.Apply(0);
            _turnHero.Place(heroX, feet);
            SetScale(_turnTiles[1].Root, rest ? 1f : 1f + 0.05f * Bump(t, walkB - 0.15f, walkB + 0.3f));

            // The enemy on the next hex takes the hit and rocks back a little.
            bool hurt = !rest && t >= hitAt && t < hitAt + 0.7f;
            if (hurt)
                _turnFoe.Damaged(0, false, t - hitAt);
            else
                _turnFoe.Idle(0, false, rest ? 0f : t);
            _turnFoe.Apply(0);
            _turnFoe.Place(foeBase + (rest ? 0f : 8f * Bump(t, hitAt, hitAt + 0.3f)), feet);
            FloatText(_turnDamage, rest ? 0f : Seg(t, hitAt + 0.05f, hitAt + 1.2f), foeBase, feet + head, 40f);

            // A Soul is stolen: it flies from the enemy to you.
            float sp = rest ? 0f : Seg(t, soulA, soulB);
            float e = MotionStyle.InOut(sp);
            if (_turnSoulGraphic != null)
                _turnSoulGraphic.enabled = sp > 0f && sp < 1f;
            SetPos(_turnSoul, Mathf.Lerp(foeBase, heroX, e), feet + chest + 60f * Mathf.Sin(Mathf.PI * e));
            FloatText(_turnSoulText, rest ? 0f : Seg(t, soulB, soulB + 1.0f), heroX, feet + head, 30f);

            // The hand, and the played card flying to the queue slot.
            for (int i = 0; i < 2; i++)
            {
                _turnHand[i].SetFace(true);
                _turnHand[i].Place(HandX[i], HandY[i], HandAngle[i]);
            }
            float p = rest ? 1f : MotionStyle.InOut(Seg(t, flyA, flyB));
            float lift = rest ? 0f : Seg(t, liftAt, flyA) * (1f - p);
            CardPiece played = _turnHand[2];
            played.SetFace(true);
            played.Place(Mathf.Lerp(HandX[2], TurnSlotX, p),
                Mathf.Lerp(HandY[2], TurnHandY, p) + 100f * Mathf.Sin(Mathf.PI * p) + 18f * lift,
                Mathf.Lerp(HandAngle[2], 0f, p),
                Mathf.Lerp(1f, 1.1f, p) + 0.3f * Mathf.Sin(Mathf.PI * p));
            if (_turnSlotImage != null)
                _turnSlotImage.color = Color.Lerp(UiKit.Inset, UiKit.PlayFill, rest ? 0f : 0.5f * Bump(t, flyB, flyB + 0.5f));
        }

        // ---------- Stats: corruption climbs to 5 then 10, and each step changes the Apostle and hurts ----------

        private void ApplyStats(float t, bool rest)
        {
            const float climbA = 0.3f;
            const float climbB = 1.4f;
            const float hit1 = 2.0f;
            const float climb2A = 3.0f;
            const float climb2B = 4.0f;
            const float hit2 = 4.5f;
            int level1 = GameConstants.CorruptionThreshold;
            int level2 = GameConstants.SevereCorruptionThreshold;
            float feet = StatsRowY + FeetOffset;

            // The corruption count and the form it gives the Apostle (normal, Corrupted, severe).
            int corruption = 0;
            if (!rest)
                corruption = t < climb2A
                    ? Mathf.RoundToInt(level1 * MotionStyle.Out(Seg(t, climbA, climbB)))
                    : Mathf.RoundToInt(Mathf.Lerp(level1, level2, MotionStyle.Out(Seg(t, climb2A, climb2B))));
            int form = corruption >= level2 ? 2 : corruption >= level1 ? 1 : 0;
            int vessel = rest ? GameConstants.StartingVessel
                : GameConstants.StartingVessel - (t >= hit1 ? GameConstants.CorruptedDamage : 0)
                    - (t >= hit2 ? GameConstants.SevereCorruptionDamage : 0);
            SetNumber(_vesselValue, ref _vesselShown, vessel);
            SetNumber(_corruptionValue, ref _corruptionShown, corruption);
            SetNumber(_soulsValue, ref _soulsShown, GameConstants.GetStartingSouls(GameConstants.MinPlayers));

            // The Apostle: idle in its current form, or flinching as the damage lands.
            bool hurt1 = !rest && t >= hit1 && t < hit1 + 0.7f;
            bool hurt2 = !rest && t >= hit2 && t < hit2 + 0.7f;
            if (hurt1)
                _statHero.Damaged(form, false, t - hit1);
            else if (hurt2)
                _statHero.Damaged(form, false, t - hit2);
            else
                _statHero.Idle(form, true, rest ? 0f : t);
            _statHero.Apply(form);
            _statHero.Place(0f, feet);
            _statAura.Show(form >= 1 ? Mathf.Max(0f, t - climbA) : -1f, 0f, feet + ActorHeight * 0.5f);

            // The corruption flame grows and wobbles while the count rises, and flushes red as it gets worse.
            bool ticking = !rest && ((t > climbA && t < climbB) || (t > climb2A && t < climb2B));
            float wobble = ticking ? 0.05f * Mathf.Sin(t * 14f) : 0f;
            SetScale(_statIcons[2], 1f + 0.03f * corruption + wobble);
            TintStat(2, Color.Lerp(_statBase[2], UiKit.SevereCorruption, Mathf.Clamp01(corruption / (float)level2) * 0.6f));
            SetScale(_corruptionValue != null ? _corruptionValue.rectTransform : null, ticking ? 1.1f : 1f);

            // The heart pulses and flashes red as the damage lands. Souls just breathe.
            float hit = rest ? 0f : Mathf.Max(Bump(t, hit1, hit1 + 0.6f), Bump(t, hit2, hit2 + 0.6f));
            SetScale(_statIcons[0], 1f + 0.25f * hit);
            TintStat(0, Color.Lerp(_statBase[0], UiKit.SevereCorruption, hit * 0.7f));
            SetScale(_statIcons[1], rest ? 1f : 1f + 0.05f * Mathf.Sin(t * 3f));

            // "-2", then "-4", floats off the heart.
            int popValue = t >= hit2 ? GameConstants.SevereCorruptionDamage : GameConstants.CorruptedDamage;
            if (_damagePop != null && _popShown != popValue)
            {
                _popShown = popValue;
                _damagePop.text = "-" + popValue;
            }
            float k = rest ? 0f : t >= hit2 ? Seg(t, hit2, hit2 + 1.2f) : Seg(t, hit1, hit1 + 1.2f);
            FloatText(_damagePop, k, -340f, 140f, 36f);
        }

        private void TintStat(int index, Color color)
        {
            if (_statGraphics[index] != null)
                _statGraphics[index].color = color;
        }

        // ---------- Tiles: the Apostle steps onto each special hex and its effect plays ----------

        private static readonly float[] TileArrive = { 0.8f, 2.9f, 5.0f };  // when it lands on Heal, Purify, Soul
        private static readonly float[] TileWalk = { 0.5f, 1.0f, 1.0f };     // how long each walk takes

        private void ApplyTiles(float t, bool rest)
        {
            float feet = TilesRowY + FeetOffset;

            // Where the Apostle is in the row (in hex slots): it glides from one special hex to the next.
            float slot = 0f;
            bool walking = false;
            if (!rest)
            {
                for (int i = 0; i < TileArrive.Length; i++)
                {
                    float start = TileArrive[i] - TileWalk[i];
                    if (t < start)
                        break;
                    int from = i == 0 ? 0 : TileSlots[i - 1];
                    float f = Seg(t, start, TileArrive[i]);
                    slot = Mathf.Lerp(from, TileSlots[i], MotionStyle.InOut(f));
                    walking = f < 1f;
                }
            }
            float x = TileX(0) + slot * (TileX(1) - TileX(0));
            if (walking)
                _tileHero.Walk(0, t);
            else
                _tileHero.Idle(0, true, rest ? 0f : t);
            _tileHero.Apply(0);
            _tileHero.Place(x, feet);

            for (int i = 0; i < 3; i++)
            {
                float local = rest ? -1f : t - TileArrive[i];
                float tileX = TileX(TileSlots[i]);
                SetScale(_tileSpecial[i].Root, rest ? 1f : 1f + 0.08f * Bump(local, 0f, 0.5f));
                _tileSpecial[i].Flash(rest ? 0f : 0.5f * Bump(local, 0f, 0.6f));
                // Heal and Purify play over the Apostle; the Soul pickup plays on the hex.
                float fxY = i == 2 ? TilesRowY + 20f : feet + ActorHeight * 0.5f;
                _tileFx[i].Show(local, tileX, fxY);
                FloatText(_tileFloats[i], rest ? 0f : Seg(local, 0.1f, 1.4f), tileX, feet + ActorHeight + 12f, 30f);
            }
        }

        // ---------- Elements: two cards of an element meet, the effect plays and its combo line lights ----------

        private const float ElementCardY = 105f;

        private void ApplyElements(float t, bool rest)
        {
            int active = rest ? -1 : Mathf.Min(ElementSlots - 1, (int)(t / ElementCycle));
            float c = rest ? 0f : t - active * ElementCycle;

            for (int e = 0; e < ElementSlots; e++)
            {
                bool on = e == active;
                // The element on stage slides its pair together; the others wait dim (or stay lit once they have had their turn).
                float slide = rest || !on ? 1f : MotionStyle.InOut(Seg(c, 0.1f, 0.6f));
                float off = 46f + 110f * (1f - slide);
                float angle = 10f * (1f - slide);
                float dim = rest ? 1f : on ? Mathf.Lerp(0.55f, 1f, Seg(c, 0.05f, 0.3f)) : e < active ? 0.8f : 0.55f;
                CardPiece a = _elCards[e * 2];
                CardPiece b = _elCards[e * 2 + 1];
                a.SetFace(true);
                b.SetFace(true);
                a.Place(_elemX[e] - off, ElementCardY, angle);
                b.Place(_elemX[e] + off, ElementCardY, -angle);
                a.Dim(dim);
                b.Dim(dim);

                // The medallion pops and the effect line glows in the element's colour from the meeting until the next turn.
                SetScale(_elemMedals[e], on ? 1f + 0.25f * Bump(c, 0.65f, 1.15f) : 1f);
                float h = on ? Seg(c, 0.65f, 0.85f) * (1f - Seg(c, 1.6f, 1.75f)) : 0f;
                _elemLines[e].color = Color.Lerp(UiKit.Soft, _elemColors[e], h);
                SetScale(_elemLines[e].rectTransform, 1f + 0.12f * h);

                // The element's effect clip starts as the cards meet and may run on into the next element's turn.
                _elFx[e].Show(rest ? -1f : t - (e * ElementCycle + 0.65f), _elemX[e], ElementCardY);
            }
            SetScale(_elemCombo != null ? _elemCombo.rectTransform : null, active >= 0 ? 1f + 0.1f * Bump(c, 0.65f, 1.05f) : 1f);

            // Without an effect clip for this element, a ring bursts in its colour instead.
            if (_elRing != null)
            {
                float burst = active >= 0 && !_elFx[active].HasClip ? Seg(c, 0.65f, 1.35f) : 0f;
                if (burst <= 0f || burst >= 1f)
                {
                    SetAlpha(_elRing, 0f);
                }
                else
                {
                    Color col = _elemColors[active];
                    col.a = 0.9f * (1f - burst);
                    _elRing.color = col;
                    SetPos(_elRing.rectTransform, _elemX[active], ElementCardY);
                    float size = 130f * (0.6f + 1.8f * MotionStyle.Out(burst));
                    _elRing.rectTransform.sizeDelta = new Vector2(size, size);
                }
            }
        }

        // ---------- Cards: the deck fans out and turns face up, then The Fool lifts and flips ----------

        private void ApplyCards(float t, bool rest)
        {
            float undo = rest ? 0f : MotionStyle.InOut(Seg(t, 5.0f, 5.6f)); // the loop folds shut again
            float spread = rest ? 1f : MotionStyle.InOut(Seg(t, 0.3f, 1.2f)) * (1f - undo);

            for (int i = 0; i < _deck.Length; i++)
            {
                if (_deck[i] == null)
                    continue;
                float p;
                float lift = 0f;
                float scale = 1f;
                if (i == FoolSlot)
                {
                    // The Fool stays face down until it is the only card left to turn.
                    p = rest ? 1f : MotionStyle.InOut(Seg(t, 2.2f, 3.0f)) * (1f - undo);
                    lift = 40f * Mathf.Sin(Mathf.PI * p);
                    scale = 1f + 0.12f * Mathf.Sin(Mathf.PI * p);
                }
                else
                {
                    p = rest ? 1f : MotionStyle.InOut(Seg(t, 1.0f + 0.12f * i, 1.5f + 0.12f * i)) * (1f - undo);
                }
                // Folded, all five lie in one pile.
                _deck[i].Place(DeckX[i] * spread, Mathf.Lerp(DeckStartY, DeckY[i], spread) + lift, DeckAngle[i] * spread, scale);
                _deck[i].Flip(p);
            }
        }
    }
}
