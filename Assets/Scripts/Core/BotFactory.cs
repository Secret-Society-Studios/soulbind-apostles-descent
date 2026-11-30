namespace SoulBind.Core
{
    /// <summary>Makes the bot brain for a difficulty.</summary>
    public static class BotFactory
    {
        /// <summary>Easy plays like SimpleBot, Hard like SmartBot, Normal mixes the two turn by turn.</summary>
        public static IBot Create(BotDifficulty difficulty, int seed)
        {
            switch (difficulty)
            {
                case BotDifficulty.Easy:
                    return new SimpleBot();
                case BotDifficulty.Hard:
                    return new SmartBot();
                default:
                    return new MixedBot(0.5, seed);
            }
        }
    }
}
