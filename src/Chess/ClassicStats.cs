using System;
using System.Globalization;

namespace ClassicChess
{
    internal struct ClassicStats
    {
        public int FirstWins, SecondWins, Draws, Plies;
        public long FirstPoints, SecondPoints, Milliseconds;
        public int Rounds { get { return FirstWins + SecondWins + Draws; } }

        public ClassicStats Add(Game game, int firstSide, long elapsed)
        {
            if (!game.Finished) return this;
            var total = this;
            if (game.Winner == 0) total.Draws++;
            else if (game.Winner == firstSide) total.FirstWins++;
            else total.SecondWins++;
            total.FirstPoints += firstSide == 1 ? game.WhitePoints : game.BlackPoints;
            total.SecondPoints += firstSide == 1 ? game.BlackPoints : game.WhitePoints;
            total.Plies += game.Moves.Count;
            total.Milliseconds += elapsed;
            return total;
        }

        public string Serialize()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5} {6}",
                FirstWins, SecondWins, Draws, FirstPoints, SecondPoints, Plies, Milliseconds);
        }

        public static bool Read(string line, out ClassicStats result)
        {
            result = new ClassicStats();
            if (line == null) return false;
            string[] values = line.Split(' ');
            return values.Length == 7 &&
                ReadInt(values[0], 100000, out result.FirstWins) && ReadInt(values[1], 100000, out result.SecondWins) &&
                ReadInt(values[2], 100000, out result.Draws) && result.Rounds <= 100000 &&
                ReadLong(values[3], out result.FirstPoints) && ReadLong(values[4], out result.SecondPoints) &&
                ReadInt(values[5], 1800000000, out result.Plies) && ReadLong(values[6], out result.Milliseconds);
        }

        private static bool ReadInt(string text, int max, out int value)
        {
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= max;
        }

        private static bool ReadLong(string text, out long value)
        {
            return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= 100000000000000L;
        }

        public string Duration
        {
            get
            {
                long seconds = Milliseconds / 1000;
                return string.Format("{0:00}:{1:00}:{2:00}", seconds / 3600, seconds / 60 % 60, seconds % 60);
            }
        }
    }
}
