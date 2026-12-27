namespace ClassicChess
{
    internal static class ForgeTraining
    {
        public const int Legacy = -1, MaxLevel = 3;
        public static readonly Kind[] Pieces = { Kind.Bishop, Kind.Rook, Kind.Queen };

        private static int Offset(Kind kind) { return 2 * ((int)kind - (int)Kind.Bishop); }

        public static bool Valid(int ranks)
        { return ranks >= 0 && ranks < 64 && (ranks & 3) < 3 && ((ranks >> 2) & 3) < 3; }

        public static bool CanTrain(Kind kind) { return kind >= Kind.Bishop && kind <= Kind.Queen; }

        public static int Level(int ranks, Kind kind)
        {
            if (ranks == Legacy || !CanTrain(kind)) return 1;
            return ((ranks >> Offset(kind)) & 3) + (kind == Kind.Queen ? 0 : 1);
        }

        public static int Improve(int ranks, Kind kind) { return ranks + (1 << Offset(kind)); }

        public static int Price(Kind kind, int nextLevel)
        { return kind == Kind.Queen ? 4 * nextLevel + 2 : 3 * nextLevel - 2; }

        public static bool QueenUnlocked(int ranks) { return Level(ranks, Kind.Queen) > 0; }

        public static int Range(int ranks, Kind kind, int side, int boardRange)
        {
            if (ranks == Legacy) return boardRange;
            int level = side == 1 ? Level(ranks, kind) : 1;
            return level == MaxLevel ? boardRange : System.Math.Min(boardRange, level == 2 ? 6 : 4);
        }

        public static string Describe(Kind kind, int level)
        {
            if (!CanTrain(kind)) return Lang.Get("Стандартные ходы.");
            if (level == 0) return Lang.Get("Открывается в закалочной.");
            return level == MaxLevel ? Lang.Get("Полная дальность по свободной линии.") :
                Lang.Format("До {0} клеток по свободной линии.", level == 2 ? 6 : 4);
        }
    }
}
