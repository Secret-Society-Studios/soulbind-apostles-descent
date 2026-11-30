using System;
using System.Collections.Generic;

namespace SoulBind.Core
{
    /// <summary>
    /// A bot that thinks one play ahead. On a free turn it lists every play it could make (each step,
    /// each affordable card on each target, ending the turn), tries each one on a copy of the match,
    /// lets SimpleBot finish the rest of the turn on that copy, and scores where it ends up.
    /// The best score wins. While an attack is under way, or between Phases, it plays like SimpleBot.
    /// The copy sees the whole match (as the host does), but it only plays to the end of this turn,
    /// so nothing it learns about other hands or the draw pile is used.
    /// Pure rules code: no Unity types.
    /// </summary>
    public sealed class SmartBot : IBot
    {
        // ---------- How it scores a position ----------

        private const int WinScore = 1000000;     // winning or losing beats everything else
        private const int SoulValue = 40;         // per Soul of its own (up to 20)
        private const int AwakenedValue = 4000;   // being Awakened: worth rushing (the old 800 made bots shy away from 20 Souls)
        private const int AscensionStep = 120;    // per tile still between the Awakened bot and the Ascension tile
        private const int VesselValue = 3;        // per Vessel point of its own
        private const int DefenseValue = 2;       // per point of DEF it is holding
        private const int CorruptionCost = 25;    // per Corruption point
        private const int SoullockedCost = 400;   // Soullocked: it can no longer gain Souls
        private const int HandCardValue = 8;      // a card kept for later is worth something
        private const int FoeSoulCost = 30;       // per Soul an opponent holds
        private const int FoeVesselCost = 2;      // per Vessel point an opponent holds
        private const int FoeAwakenedCost = 1500; // an opponent who is Awakened
        private const int FoeGoneValue = 600;     // an opponent who is eliminated
        private const int ChaseDuel = 4;          // per tile to the one opponent left
        private const int ChaseGroup = 4;         // per tile to the nearest of several opponents
        private const int ExposureCost = 10;       // crowding: per opponent, times how far inside ExposureRadius it stands (one Strike hits all)
        private const int ExposureRadius = 4;
        private const int HuntAwoken = 40;      // per tile to an Awakened rival (or to the Ascension tile, if it gets there first)

        // ---------- Playbook tactics (Docs/Features/bot-playbook.md; the tactics that did not win more were left out) ----------

        // Awakening timing: while Awakened, each opponent that can reach the bot next turn costs this much, and the
        // DEF it holds (up to AwakenedRiskDefRelief) takes that cost away. A bot at 17 to 19 Souls therefore waits
        // for a safe moment, and an Awakened bot keeps its DEF up while it walks.
        private const int AwakenedRisk = 800;
        private const int AwakenedRiskDefRelief = 6;
        private const int AwakenedDefenseValue = 40; // per DEF point held while Awakened (up to 10), on top of DefenseValue

        // One turn never needs this many actions. It stops a broken rollout from looping.
        private const int MaxRolloutActions = 120;

        private readonly SimpleBot _simple = new SimpleBot();
        private readonly List<BotAction> _candidates = new List<BotAction>(48);
        private readonly List<HexCoord> _destinations = new List<HexCoord>(6);
        private readonly List<HexCoord> _reachable = new List<HexCoord>(64);
        private readonly List<HexCoord> _path = new List<HexCoord>(16);
        private readonly List<ApostleState> _targets = new List<ApostleState>(6);
        private bool _singleCard;  // the play chosen last was "one card, then Strike" (kept for the turns' next steps)
        private Match _scratch;    // the copy plays are tried on
        private Match _scratchFor; // the match that copy was made from

        public string Name => "SmartBot";

        // Tries the simple bot's choice and a few others on a scratch copy, then keeps the best.
        public BotAction Decide(Match match)
        {
            if (match == null)
                throw new ArgumentNullException(nameof(match));

            if (!match.IsOver && !match.IsAwaitingPhaseStart && match.CurrentApostle != null)
            {
                // While an attack is being built: one card only if that was the plan, else like SimpleBot.
                if (match.Engagement == EngagementState.Engaged)
                    return DecideEngaged(match, _singleCard);
                // After the Strike the bot may still walk: step out of its victims' reach.
                if (match.Engagement == EngagementState.Disengaged)
                    return TryRetreatStep(match, match.CurrentApostle.Id, out HexCoord retreat)
                        ? BotAction.Move(retreat)
                        : BotAction.EndTurn;
            }

            BotAction simple = _simple.Decide(match);
            if (!CanLookAhead(match))
                return simple;

            int me = match.CurrentApostle.Id;
            BuildCandidates(match, simple);

            MatchSnapshot start = match.CaptureSnapshot(0);
            Match scratch = GetScratch(match, start);
            BotAction best = simple;
            bool bestSingle = false;
            int bestScore = int.MinValue;
            for (int i = 0; i < _candidates.Count; i++)
            {
                BotAction candidate = _candidates[i];
                bool isMove = candidate.Kind == BotActionKind.Move;
                bool isAttack = (candidate.Kind == BotActionKind.PlayCard && candidate.TargetId != 0) || candidate.Kind == BotActionKind.QueueCard;
                // An attack play is tried twice: the full attack, and "this one card, then Strike".
                for (int version = 0; version < (isAttack ? 2 : 1); version++)
                {
                    bool single = version == 1;
                    scratch.ApplySnapshot(start);
                    if (!SimpleBot.Apply(scratch, candidate))
                        break;
                    FinishTurn(scratch, me, single);
                    int score = Evaluate(scratch, me);
                    // A step may be best as the last one (SimpleBot would walk on and undo a step away from a crowd).
                    if (isMove)
                    {
                        scratch.ApplySnapshot(start);
                        SimpleBot.Apply(scratch, candidate);
                        if (!scratch.IsOver && !scratch.IsAwaitingPhaseStart && scratch.CurrentApostle != null && scratch.CurrentApostle.Id == me)
                            scratch.EndTurn();
                        score = Math.Max(score, Evaluate(scratch, me));
                    }
                    // Strictly better only, so a tie keeps the earlier choice (SimpleBot's comes first).
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = candidate;
                        bestSingle = single;
                    }
                }
            }
            _singleCard = bestSingle;
            return best;
        }

        // Only a free turn with nothing queued is copied exactly by a snapshot, so only then it looks ahead.
        private static bool CanLookAhead(Match match) =>
            !match.IsOver
            && !match.IsAwaitingPhaseStart
            && match.CurrentApostle != null
            && match.Engagement == EngagementState.Free
            && match.AttackCards.Count == 0;

        // ---------- What it could do ----------

        // Fills the list of actions worth trying this step.
        private void BuildCandidates(Match match, BotAction simple)
        {
            _candidates.Clear();
            _candidates.Add(simple);
            _candidates.Add(BotAction.EndTurn);

            match.GetLegalDestinations(_destinations);
            for (int i = 0; i < _destinations.Count; i++)
                _candidates.Add(BotAction.Move(_destinations[i]));

            ApostleState me = match.CurrentApostle;
            match.GetAttackTargets(_targets);
            int remaining = match.CurrentCapacity.Remaining;
            IReadOnlyList<ArcanaId> hand = match.GetHand(me.Id);
            for (int i = 0; i < hand.Count; i++)
            {
                ArcanaId card = hand[i];
                if (IsEarlierInHand(hand, i) || CardCatalog.Get(card).Cap > remaining)
                    continue;

                // Wait in the queue and join the attack that follows (queued cards count in it). It goes
                // before the plain attack plays so that, on equal scores, stacking the queue is preferred.
                if (_targets.Count > 0 && !match.NeedsComboTarget(card, 0) && CanStillAttackAfter(hand, i, remaining))
                    _candidates.Add(BotAction.QueueCard(card, 0));

                // On each opponent in reach. A card without ATK is refused here and simply skipped.
                for (int t = 0; t < _targets.Count; t++)
                    _candidates.Add(BotAction.PlayCard(card, _targets[t].Id, 0));

                // Outside an attack, for its DEF and effect. Some cards need an opponent picked first.
                if (match.NeedsComboTarget(card, 0))
                    AddPerOpponent(match, card);
                else
                    _candidates.Add(BotAction.PlayCard(card, 0, 0));
            }
        }

        // True if, once the card at queuedIndex is queued, another card with ATK can still be paid for.
        // That card starts the attack the queued one joins; without it the queued card's ATK would be lost.
        private static bool CanStillAttackAfter(IReadOnlyList<ArcanaId> hand, int queuedIndex, int remaining)
        {
            int left = remaining - CardCatalog.Get(hand[queuedIndex]).Cap;
            for (int i = 0; i < hand.Count; i++)
            {
                if (i == queuedIndex)
                    continue;
                CardDefinition other = CardCatalog.Get(hand[i]);
                if (other.Attack > 0 && other.Cap <= left)
                    return true;
            }
            return false;
        }

        // Adds one candidate per living opponent for a targeted card.
        private void AddPerOpponent(Match match, ArcanaId card)
        {
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                ApostleState other = apostles[i];
                if (other != match.CurrentApostle && !other.IsEliminated)
                    _candidates.Add(BotAction.PlayCard(card, 0, other.Id));
            }
        }

        // Two copies of a card play the same, so only the first is tried.
        private static bool IsEarlierInHand(IReadOnlyList<ArcanaId> hand, int index)
        {
            for (int i = 0; i < index; i++)
            {
                if (hand[i] == hand[index])
                    return true;
            }
            return false;
        }

        // ---------- Trying a play ----------

        // Reuses one scratch match per real match so trying moves does not allocate.
        private Match GetScratch(Match match, MatchSnapshot start)
        {
            if (_scratch == null || _scratchFor != match)
            {
                _scratch = Match.FromSnapshot(match.Battlefield.Board, start);
                _scratchFor = match;
            }
            return _scratch;
        }

        // The bot plays the rest of this Apostle's turn on the copy: SimpleBot while free, and its own
        // attack and retreat rules once engaged or after the Strike.
        private void FinishTurn(Match scratch, int me, bool singleCard)
        {
            for (int i = 0; i < MaxRolloutActions; i++)
            {
                if (scratch.IsOver || scratch.IsAwaitingPhaseStart)
                    return;
                ApostleState current = scratch.CurrentApostle;
                if (current == null || current.Id != me)
                    return;
                BotAction action;
                if (scratch.Engagement == EngagementState.Engaged)
                    action = DecideEngaged(scratch, singleCard);
                else if (scratch.Engagement == EngagementState.Disengaged)
                    action = TryRetreatStep(scratch, me, out HexCoord step) ? BotAction.Move(step) : BotAction.EndTurn;
                else
                    action = _simple.Decide(scratch);
                if (!SimpleBot.Apply(scratch, action))
                    scratch.EndTurn();
            }
        }

        // ---------- Attacking and walking away ----------

        // Like SimpleBot while engaged (add the strongest card until the hit is lethal), except that a bot that
        // planned a single-card Strike goes straight to it. Cards left in the hand stay there, and the spare
        // Capacity pays for the walk out.
        private static BotAction DecideEngaged(Match match, bool singleCard)
        {
            if (singleCard)
                return BotAction.Strike;
            ApostleState target = Find(match, match.EngagedTargetId);
            bool lethal = target != null && match.PendingAttack - target.Defense >= target.Vessel;
            if (!lethal)
            {
                int remaining = match.CurrentCapacity.Remaining;
                IReadOnlyList<ArcanaId> hand = match.GetHand(match.CurrentApostle.Id);
                int bestAttack = 0;
                ArcanaId bestCard = default;
                for (int i = 0; i < hand.Count; i++)
                {
                    CardDefinition card = CardCatalog.Get(hand[i]);
                    if (card.Cap > remaining || card.Attack <= bestAttack)
                        continue;
                    bestAttack = card.Attack;
                    bestCard = card.Id;
                }
                if (bestAttack > 0)
                    return BotAction.PlayCard(bestCard, 0, 0);
            }
            return BotAction.Strike;
        }

        // After a Strike: the first step of the walk to the reachable tile where the bot is least exposed.
        // Cards are locked now, so spare Capacity is free to spend on walking. False if staying is best.
        private bool TryRetreatStep(Match match, int me, out HexCoord step)
        {
            step = default;
            ApostleState self = Find(match, me);
            if (self == null || !match.CurrentCapacity.CanSpend(GameConstants.MoveCapacityCost))
                return false;

            match.GetReachableTiles(_reachable);
            int bestCost = PositionCost(match, self, self.Position);
            HexCoord goal = self.Position;
            for (int i = 0; i < _reachable.Count; i++)
            {
                int cost = PositionCost(match, self, _reachable[i]);
                if (cost < bestCost)
                {
                    bestCost = cost;
                    goal = _reachable[i];
                }
            }
            if (goal == self.Position || !match.TryGetPath(goal, _path) || _path.Count == 0)
                return false;
            step = _path[0];
            return true;
        }

        // How bad standing on a tile is, for choosing where to retreat: exposure, plus a small pull toward
        // the nearest opponent so the bot stays in the fight, minus what a special tile there would give.
        private static int PositionCost(Match match, ApostleState self, HexCoord tile)
        {
            int cost = ExposureAt(match, self.Id, tile, out int nearest, out int foes) * ExposureCost;
            if (nearest > 0)
                cost += nearest * (foes == 1 ? ChaseDuel : ChaseGroup);
            if (match.Battlefield.Specials.Active.TryGetValue(tile, out SpecialTileType type))
            {
                if (type == SpecialTileType.Soul && !self.IsSoullocked && !self.HasMaxSouls)
                    cost -= SoulValue * GameConstants.SoulTileAmount;
                else if (type == SpecialTileType.Heal && self.Vessel < GameConstants.MaxVessel)
                    cost -= VesselValue * Math.Min(GameConstants.HealTileAmount, GameConstants.MaxVessel - self.Vessel);
                else if (type == SpecialTileType.Purify && self.Corruption > 0)
                    cost -= CorruptionCost;
            }
            return cost;
        }

        // ---------- Scoring ----------

        // Adds up how exposed a tile is: per opponent within ExposureRadius, more the closer it stands.
        // Also reports the distance to the nearest opponent and how many opponents there are.
        private static int ExposureAt(Match match, int me, HexCoord tile, out int nearest, out int foes)
        {
            int exposed = 0;
            nearest = -1; // -1 = no opponent left
            foes = 0;
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                ApostleState other = apostles[i];
                if (other.Id == me || other.IsEliminated)
                    continue;
                int distance = HexCoord.Distance(tile, other.Position);
                foes++;
                if (distance <= ExposureRadius)
                    exposed += ExposureRadius + 1 - distance;
                if (nearest < 0 || distance < nearest)
                    nearest = distance;
            }
            return exposed;
        }

        // How many opponents are within ExposureRadius of the tile, so could strike it next turn.
        private static int ReachersAt(Match match, int me, HexCoord tile)
        {
            int count = 0;
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                ApostleState other = apostles[i];
                if (other.Id != me && !other.IsEliminated && HexCoord.Distance(tile, other.Position) <= ExposureRadius)
                    count++;
            }
            return count;
        }

        // How good this position is for Apostle me. Higher is better.
        private static int Evaluate(Match match, int me)
        {
            if (match.IsOver)
                return match.WinnerId == me ? WinScore : -WinScore;
            ApostleState self = Find(match, me);
            if (self == null || self.IsEliminated)
                return -WinScore;

            int score = Math.Min(self.Souls, GameConstants.SoulsToAwaken) * SoulValue;
            score += self.Vessel * VesselValue + self.Defense * DefenseValue;
            score -= self.Corruption * CorruptionCost;
            score += match.GetHand(me).Count * HandCardValue;
            if (self.IsSoullocked)
                score -= SoullockedCost;

            AscensionTracker ascension = match.Ascension;
            bool iAmAwakened = ascension.HasAwakened && ascension.AwakenedId == me;
            if (iAmAwakened)
            {
                score += AwakenedValue - HexCoord.Distance(self.Position, ascension.Tile) * AscensionStep;
                score += Math.Min(self.Defense, 10) * AwakenedDefenseValue;
                // Standing in an opponent's reach is only safe behind enough DEF to hold the Awakening.
                int risk = AwakenedRisk * ReachersAt(match, me, self.Position);
                score -= risk * (AwakenedRiskDefRelief - Math.Min(self.Defense, AwakenedRiskDefRelief)) / AwakenedRiskDefRelief;
            }

            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                ApostleState other = apostles[i];
                if (other.Id == me)
                    continue;
                if (other.IsEliminated)
                {
                    score += FoeGoneValue;
                    continue;
                }
                score -= other.Souls * FoeSoulCost + other.Vessel * FoeVesselCost;
                if (ascension.HasAwakened && ascension.AwakenedId == other.Id)
                    score -= FoeAwakenedCost;
            }
            int exposed = ExposureAt(match, me, self.Position, out int nearest, out int foes);
            if (!iAmAwakened && ascension.HasAwakened)
            {
                ApostleState awoken = Find(match, ascension.AwakenedId);
                if (awoken != null && !awoken.IsEliminated)
                {
                    int toRival = HexCoord.Distance(self.Position, awoken.Position);
                    int toTile = HexCoord.Distance(self.Position, ascension.Tile);
                    bool tileFirst = toTile < HexCoord.Distance(awoken.Position, ascension.Tile);
                    score -= (tileFirst ? toTile : toRival) * HuntAwoken;
                }
            }
            if (!iAmAwakened && nearest > 0)
                score -= nearest * (foes == 1 ? ChaseDuel : ChaseGroup);
            score -= exposed * ExposureCost;
            return score;
        }

        // Looks up an Apostle by id, or null when it is missing.
        private static ApostleState Find(Match match, int id)
        {
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            for (int i = 0; i < apostles.Count; i++)
            {
                if (apostles[i].Id == id)
                    return apostles[i];
            }
            return null;
        }
    }
}
