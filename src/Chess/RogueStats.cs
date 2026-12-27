using System.Globalization;

namespace ClassicChess
{
    internal struct RogueStats
    {
        public readonly int Rounds, Wins, Stalemates, Losses, Coins;
        public readonly decimal Points;

        public RogueStats(int rounds, int wins, int stalemates, int losses, decimal points, int coins)
        {
            Rounds = rounds; Wins = wins; Stalemates = stalemates; Losses = losses; Points = points; Coins = coins;
        }

        public string Serialize()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5}", Rounds, Wins, Stalemates, Losses, Points, Coins);
        }

        public static bool Read(string line, out RogueStats stats)
        {
            stats = new RogueStats();
            var fields = (line ?? "").Split(' ');
            int rounds, wins, stalemates, losses, coins;
            decimal points;
            decimal scoreLimit = 400000000m * RogueDifficulty.TotalMultiplier(RogueDifficulty.MaxLevel, RogueAi.Grandmaster);
            if (fields.Length != 6 || !ReadInt(fields[0], 100000, out rounds) || rounds == 0 ||
                !ReadInt(fields[1], rounds, out wins) || !ReadInt(fields[2], rounds, out stalemates) ||
                !ReadInt(fields[3], rounds, out losses) || wins + stalemates + losses > rounds ||
                !decimal.TryParse(fields[4], NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out points) || points < -scoreLimit || points > scoreLimit ||
                !ReadInt(fields[5], 1100000, out coins)) return false;
            stats = new RogueStats(rounds, wins, stalemates, losses, points, coins);
            return true;
        }

        private static bool ReadInt(string text, int max, out int value)
        {
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= max;
        }
    }
}
