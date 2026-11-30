using System;
using SoulBind.Core;
using SoulBind.Utility;

namespace SoulBind.Managers
{
    // Profile stats: counts what this screen's player does in a match and saves it to their
    // profile (PlayerProfile) when the match ends. The tutorial and pass-and-play don't count.
    public sealed partial class MatchController
    {
        // ---------- Profile stats ----------

        private readonly int[] _myCardUses = new int[PlayerProfile.CardCount]; // index = ArcanaId
        private int _myCombos;
        private bool _profileSaved;
        private Match _profileMatch; // the match these counts belong to

        // What the command being submitted adds, kept until the rules accept it.
        private int _noteCard = -1; // -1 = no card
        private int _noteDelta;     // +1 played, -1 taken back
        private int _noteCombo;     // +1 triggers a combo, -1 undoes one

        // Only this player's own seat counts, outside the tutorial, with one player per screen.
        private bool CountsForProfile =>
            CurrentMatch != null
            && !IsTutorial
            && (botsPlayOthers || IsOnline)
            && !CurrentMatch.IsOver
            && MatchCommands.GetActorId(CurrentMatch) == localApostleId;

        /// <summary>
        /// True when this match is recorded in the profile (not the tutorial, not pass-and-play). The result card
        /// only shows the win/streak strip then, since otherwise nothing was saved.
        /// </summary>
        public bool MatchCountsForProfile =>
            CurrentMatch != null && !IsTutorial && (botsPlayOthers || IsOnline);

        /// <summary>
        /// Cards this screen's player played in the current match (plays taken back are not counted). Read-only,
        /// for the result card; 0 when the counts belong to an older match.
        /// </summary>
        public int MyCardsPlayed
        {
            get
            {
                if (_profileMatch != CurrentMatch)
                    return 0;
                int total = 0;
                for (int i = 0; i < _myCardUses.Length; i++)
                    total += _myCardUses[i];
                return total;
            }
        }

        // Called by Submit before the command is applied: works out what it would add.
        private void PrepareProfileNote(MatchCommand command)
        {
            _noteCard = -1;
            _noteDelta = 0;
            _noteCombo = 0;
            if (!CountsForProfile)
                return;
            SyncProfileMatch();

            switch (command.Kind)
            {
                case CommandKind.PlayCard:
                    NoteCard(command.Card, 1);
                    break;
                case CommandKind.ReturnCard:
                    int index = command.TargetId; // the queue slot rides in TargetId
                    if (index >= 0 && index < CurrentMatch.AttackCards.Count)
                        NoteCard(CurrentMatch.AttackCards[index], -1);
                    break;
            }
        }

        // Remembers the last card that changed hands so the profile can count element plays.
        private void NoteCard(ArcanaId card, int delta)
        {
            _noteCard = (int)card;
            _noteDelta = delta;
            SoulBind.Core.Element element = CardCatalog.Get(card).Element;
            int played = CurrentMatch.GetElementsPlayedThisTurn(element);
            // Playing the second card of an element triggers its combo; taking it back undoes it.
            if (delta > 0 && played == ElementCombo.CardsNeeded - 1)
                _noteCombo = 1;
            else if (delta < 0 && played == ElementCombo.CardsNeeded)
                _noteCombo = -1;
        }

        // Called by Submit once the rules accepted it (online: once it was sent to the host).
        private void CommitProfileNote()
        {
            if (_noteCard < 0 || _noteCard >= _myCardUses.Length)
                return;
            _myCardUses[_noteCard] = Math.Max(0, _myCardUses[_noteCard] + _noteDelta);
            _myCombos = Math.Max(0, _myCombos + _noteCombo);
            _noteCard = -1;
        }

        // Called on every state change: saves the match to the profile once, when it ends.
        private void SaveProfileIfOver()
        {
            if (CurrentMatch == null || IsTutorial || !(botsPlayOthers || IsOnline))
                return;
            if (!CurrentMatch.IsOver)
            {
                // A live counted match is flagged on disk, so a swipe-away that skips OnApplicationQuit still
                // counts as a loss next launch. PlayerProfile.RecordMatch clears the flag.
                SyncProfileMatch();
                if (!_profileSaved)
                    PlayerProfile.MarkMatchInProgress();
                return;
            }
            SyncProfileMatch();
            if (_profileSaved)
                return;
            _profileSaved = true;

            bool won = CurrentMatch.WinnerId == localApostleId;
            bool ascended = won && CurrentMatch.EndReason == MatchEndReason.Ascension;
            PlayerProfile.RecordMatch(won, ascended, _myCardUses, _myCombos);
        }

        // Leaving a live match (Leave Match, or closing the app) counts as a loss, so quitting a losing game
        // can't dodge the record. Sharing _profileSaved with SaveProfileIfOver means a match is never counted
        // twice, whichever of the two happens first. The tutorial and pass-and-play still don't count.
        public void RecordAbandon()
        {
            if (CurrentMatch == null || CurrentMatch.IsOver || IsTutorial || !(botsPlayOthers || IsOnline))
                return;
            SyncProfileMatch();
            if (_profileSaved)
                return;
            _profileSaved = true;
            PlayerProfile.RecordMatch(false, false, _myCardUses, _myCombos);
        }

        // Closing the app mid-match is the same as leaving it. (Android often skips this when the app is
        // swiped away, so that case is best effort.)
        private void OnApplicationQuit() => RecordAbandon();

        // A new match starts its counts from zero.
        private void SyncProfileMatch()
        {
            if (_profileMatch == CurrentMatch)
                return;
            _profileMatch = CurrentMatch;
            Array.Clear(_myCardUses, 0, _myCardUses.Length);
            _myCombos = 0;
            _profileSaved = false;
        }
    }
}
