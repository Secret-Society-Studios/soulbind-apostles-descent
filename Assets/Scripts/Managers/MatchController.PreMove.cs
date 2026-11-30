using System.Collections.Generic;
using SoulBind.Core;
using UnityEngine;

namespace SoulBind.Managers
{
    /// <summary>
    /// Pre-moves: while an opponent plays, the local player can stage hand cards in the play queue, so their
    /// own turn starts with the attack already lined up. This is input staging only. The match, the rules and
    /// the online protocol never see a staged card until it is played for real, one card at a time, exactly as if
    /// the player had tapped it (ClickCard). See Docs/Features/pre-move.md.
    /// </summary>
    public sealed partial class MatchController
    {
        // How long an online player waits for the host to answer one committed card before moving on.
        private const float PreMoveCommitTimeout = 3f;

        private readonly List<ArcanaId> _preMoves = new List<ArcanaId>(8);
        private readonly List<ArcanaId> _visibleHand = new List<ArcanaId>(8);
        private readonly List<ArcanaId> _preMoveScratch = new List<ArcanaId>(8);
        private Match _preMoveMatch;
        private bool _committing;          // the Strike button was pressed: staged cards are being played in order
        private bool _commitSelecting;     // the card being committed is waiting for the player to pick a target
        private ArcanaId _commitCard;
        private int _commitCardCount;      // copies of _commitCard in hand when it was sent
        private float _commitWaitUntil;    // online: do not send the next card before this time (unless the hand shows it)

        /// <summary>The staged cards, in the order they will be played. Empty whenever pre-moves are off.</summary>
        public IReadOnlyList<ArcanaId> PreMoves => _preMoves;

        public bool HasPreMoves => _preMoves.Count > 0;

        /// <summary>
        /// Capacity the staged cards will use, so the hand's Capacity bar can show it taken off your next turn's
        /// Capacity while you wait, just as playing a card does on your turn.
        /// </summary>
        public int PreMoveCapacity
        {
            get
            {
                int cap = 0;
                for (int i = 0; i < _preMoves.Count; i++)
                    cap += CardCatalog.Get(_preMoves[i]).Cap;
                return cap;
            }
        }

        // Pre-move needs exactly one human on this screen: with hot-seat (bots off) the hands swap between turns,
        // so a staged card would be shown to the next player. It is also off in the tutorial, which scripts every step.
        private bool PreMoveAllowed
        {
            get
            {
                if (!botsPlayOthers || IsTutorial || CurrentMatch == null || CurrentMatch.IsOver)
                    return false;
                IReadOnlyList<ApostleState> apostles = CurrentMatch.Battlefield.Apostles;
                for (int i = 0; i < apostles.Count; i++)
                {
                    if (apostles[i].Id == localApostleId)
                        return !apostles[i].IsEliminated;
                }
                return false;
            }
        }

        // True while someone else is playing, so staging is possible.
        private bool IsPreMoveWindow => PreMoveAllowed && CanAct && !OpeningHandsDealing && !IsLocalTurn
            && CurrentMatch.CurrentApostle.Id != localApostleId;

        /// <summary>
        /// The row in the play queue where the staged cards start: after the real queued cards on your own
        /// turn, at the top otherwise (an opponent's queue is hidden while you have cards staged).
        /// </summary>
        internal int PreMoveRowOffset =>
            CurrentMatch != null && CurrentMatch.CurrentApostle != null && CurrentMatch.CurrentApostle.Id == localApostleId
                ? CurrentMatch.AttackCards.Count : 0;

        /// <summary>
        /// The local hand without the staged cards, which look like they already left it. The hand fan reads
        /// this instead of the match hand. Other Apostles' hands are returned as they are.
        /// </summary>
        public IReadOnlyList<ArcanaId> VisibleHand(int apostleId)
        {
            IReadOnlyList<ArcanaId> hand = CurrentMatch.GetHand(apostleId);
            if (_preMoves.Count == 0 || apostleId != localApostleId)
                return hand;

            _preMoveScratch.Clear();
            _preMoveScratch.AddRange(_preMoves);
            _visibleHand.Clear();
            for (int i = 0; i < hand.Count; i++)
            {
                int staged = _preMoveScratch.IndexOf(hand[i]);
                if (staged >= 0)
                    _preMoveScratch.RemoveAt(staged); // one staged copy hides one card, so duplicates stay right
                else
                    _visibleHand.Add(hand[i]);
            }
            return _visibleHand;
        }

        // Why this card cannot be staged right now, or null if it can. The hand uses it to dim cards.
        private string PreMoveReason(ArcanaId card)
        {
            if (!IsPreMoveWindow)
                return "Not your turn";

            IReadOnlyList<ArcanaId> hand = CurrentMatch.GetHand(localApostleId);
            if (CountOf(hand, card) <= CountOf(_preMoves, card))
                return "Already staged";

            // A soft limit only: the Capacity is really checked when the card is played on your turn. This just
            // stops staging far more than a turn could ever hold.
            // Measured against the Capacity your next turn will have (the same preview the Capacity bar shows,
            // including timed effects such as The Hermit or The Tower), so the bar never shows less than zero.
            int cap = CardCatalog.Get(card).Cap + PreMoveCapacity;
            if (cap > CurrentMatch.GetCapacityPreview(localApostleId))
                return "More than a turn's Capacity";
            return null;
        }

        private static int CountOf(IReadOnlyList<ArcanaId> cards, ArcanaId card)
        {
            int count = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] == card)
                    count++;
            }
            return count;
        }

        /// <summary>Stages a hand card for your next turn. Returns false (with a sound) when it cannot be.</summary>
        internal bool TryStagePreMove(ArcanaId card)
        {
            if (PreMoveReason(card) != null)
            {
                UiSounds.NotAllowed();
                return false;
            }
            _preMoveMatch = CurrentMatch;
            _preMoves.Add(card);
            StateChanged?.Invoke();
            return true;
        }

        // A staged row was tapped or dragged back to the hand. index counts rows from the top of the queue.
        private bool TryReturnPreMove(int index, RectTransform source = null)
        {
            int staged = index - PreMoveRowOffset;
            if (staged < 0 || staged >= _preMoves.Count)
                return false;
            // The hand slides the card back from the row it was dragged or tapped from. The count is one above
            // the real queue's so the hand's "a card left the queue" check accepts it (a staged card never was in it).
            if (source != null && Hands != null)
                Hands.TrackQueueReturn(source, _preMoves[staged], CurrentMatch.AttackCards.Count + 1);
            _preMoves.RemoveAt(staged);
            StateChanged?.Invoke();
            return true;
        }

        // Reorders staged rows. Returns true when either row is a staged one (a move between a real queued
        // card and a staged one is ignored: the real queue is the rules' order).
        private bool TryReorderPreMove(int from, int to)
        {
            int offset = PreMoveRowOffset;
            int a = from - offset;
            int b = to - offset;
            bool aStaged = a >= 0 && a < _preMoves.Count;
            bool bStaged = b >= 0 && b < _preMoves.Count;
            if (!aStaged && !bStaged)
                return false;
            if (aStaged && bStaged && a != b)
            {
                ArcanaId card = _preMoves[a];
                _preMoves.RemoveAt(a);
                _preMoves.Insert(b, card);
                StateChanged?.Invoke();
            }
            return true;
        }

        /// <summary>Drops every staged card.</summary>
        public void ClearPreMoves()
        {
            _committing = false;
            _commitSelecting = false;
            if (_preMoves.Count == 0)
                return;
            _preMoves.Clear();
            StateChanged?.Invoke();
        }

        /// <summary>
        /// The Strike button on your turn with cards staged: plays them in order. It does not Strike by itself,
        /// so you can still add cards first.
        /// </summary>
        public void CommitPreMoves()
        {
            if (!IsLocalTurn || _preMoves.Count == 0 || !PreMoveAllowed)
                return;
            _committing = true;
            _commitSelecting = false;
            _commitWaitUntil = 0f;
        }

        // Called at the start of every state change: forget staged cards that can no longer be played.
        private void PrunePreMoves()
        {
            if (_preMoves.Count == 0)
            {
                _committing = false;
                return;
            }
            if (!PreMoveAllowed || CurrentMatch != _preMoveMatch)
            {
                ClearPreMoves();
                return;
            }

            // A staged card that left the hand (stolen, swapped, discarded by an effect) is dropped.
            IReadOnlyList<ArcanaId> hand = CurrentMatch.GetHand(localApostleId);
            for (int i = _preMoves.Count - 1; i >= 0; i--)
            {
                int staged = 0;
                for (int j = 0; j <= i; j++)
                {
                    if (_preMoves[j] == _preMoves[i])
                        staged++;
                }
                if (staged > CountOf(hand, _preMoves[i]))
                    _preMoves.RemoveAt(i);
            }
        }

        // Plays the staged cards one at a time. Each goes through ClickCard, so a target pick or a combo
        // target pick pauses the commit until the player has chosen; the next card follows automatically.
        private void UpdatePreMoveCommit()
        {
            if (!_committing)
                return;
            if (_preMoves.Count == 0 || !IsLocalTurn || !PreMoveAllowed)
            {
                _committing = false;
                _commitSelecting = false;
                return;
            }
            if (HasSelectedCard || IsChoosingComboTarget || _pendingOnlineMove.HasValue)
                return; // the player is choosing a target

            if (_commitSelecting)
            {
                // The target was chosen and the card sent. Online, wait for the host to answer before the next.
                _commitSelecting = false;
                if (IsOnlineClient)
                    _commitWaitUntil = Time.unscaledTime + PreMoveCommitTimeout;
            }
            // Online, Submit returns before the host answers: hold the next card until the last one left the hand,
            // or the timeout passes so a refused card cannot hang the commit.
            if (IsOnlineClient && Time.unscaledTime < _commitWaitUntil
                && CountOf(CurrentMatch.GetHand(localApostleId), _commitCard) >= _commitCardCount)
                return;

            ArcanaId card = _preMoves[0];
            _preMoves.RemoveAt(0);
            if (!HandContains(card) || GetUnplayableReason(card) != null)
            {
                UiSounds.NotAllowed(); // no longer playable: skip it and carry on
                StateChanged?.Invoke();
                return;
            }

            _commitCard = card;
            _commitCardCount = CountOf(CurrentMatch.GetHand(localApostleId), card);
            _commitWaitUntil = 0f;
            ClickCard(card);
            if (HasSelectedCard || IsChoosingComboTarget)
                _commitSelecting = true;
            else if (IsOnlineClient)
                _commitWaitUntil = Time.unscaledTime + PreMoveCommitTimeout;
            StateChanged?.Invoke(); // the card left the staged rows
        }
    }
}
