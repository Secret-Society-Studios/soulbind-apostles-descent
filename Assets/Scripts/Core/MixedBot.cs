using System;

namespace SoulBind.Core
{
    /// <summary>
    /// Plays some turns like SmartBot and the rest like SimpleBot, so a Normal opponent is sometimes
    /// sharp and sometimes careless. The choice is rolled once per turn, not per action, because
    /// SmartBot keeps its plan (for example "one card, then Strike") between the steps of a turn.
    /// Pure rules code: no Unity types.
    /// </summary>
    public sealed class MixedBot : IBot
    {
        private readonly SimpleBot _simple = new SimpleBot();
        private readonly SmartBot _smart = new SmartBot();
        private readonly Random _random;
        private readonly double _smartShare;
        private int _turnKey = TurnTimer.NoTurn;
        private bool _useSmart;

        /// <param name="smartShare">Chance (0 to 1) that a turn is played by SmartBot.</param>
        public MixedBot(double smartShare, int seed)
        {
            _smartShare = smartShare;
            _random = new Random(seed);
        }

        public string Name => "MixedBot";

        public BotAction Decide(Match match)
        {
            if (match == null)
                throw new ArgumentNullException(nameof(match));

            int key = TurnTimer.GetTurnKey(match);
            if (key != _turnKey)
            {
                _turnKey = key;
                _useSmart = _random.NextDouble() < _smartShare;
            }
            return _useSmart ? _smart.Decide(match) : _simple.Decide(match);
        }
    }
}
