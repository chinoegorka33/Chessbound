using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess
{
    internal enum RogueAi { Automatic, Beginner, Amateur, Skilled, Professional, Expert, Grandmaster }

    internal static class RogueDifficulty
    {
        public const int MaxLevel = 5, MaxEnemies = 16, MaxEnemyQueens = 5;
        private static readonly decimal[] Multipliers = { 1m, .25m, .75m, 1m, 1.5m, 3m };
        private static readonly decimal[] AiMultipliers = { 1m, .75m, 1m, 1.5m, 2m, 3m, 5m };
        private static readonly Kind[][] WhiteArmies =
        {
            null,
            new[] { Kind.Queen, Kind.Rook, Kind.Bishop, Kind.Knight },
            new[] { Kind.Queen, Kind.Rook, Kind.Knight, Kind.Pawn },
            new[] { Kind.Queen, Kind.Rook, Kind.Bishop, Kind.Knight, Kind.Pawn },
            new[] { Kind.Queen, Kind.Rook, Kind.Bishop, Kind.Knight, Kind.Pawn, Kind.Pawn },
            new[] { Kind.Queen, Kind.Rook, Kind.Bishop, Kind.Knight, Kind.Pawn, Kind.Pawn }
        };
        private static readonly Kind[][] BlackArmies =
        {
            null,
            new[] { Kind.Rook },
            new[] { Kind.Rook, Kind.Pawn },
            new[] { Kind.Queen, Kind.Rook, Kind.Knight, Kind.Pawn, Kind.Pawn },
            WhiteArmies[4],
            new[] { Kind.Queen, Kind.Queen, Kind.Rook, Kind.Bishop, Kind.Knight, Kind.Pawn }
        };
        private static readonly string[] Names = { "", "Базовый", "Продвинутый", "Сложный", "Испытание", "Бесконечный" };
        private static readonly string[] Opponents =
            { "", "Паж", "Страж", "Рыцарь", "Капитан", "Воевода", "Полководец" };

        public static string Name(int level) { return Lang.Get(Names[level]); }
        public static int RequiredBossForNext(int level) { return level > 0 && level < MaxLevel ? level : 0; }
        private static readonly int[] Elo = { 0, 200, 500, 800, 1200, 2000, 3000 };
        public static int AiElo(RogueAi ai) => Elo[(int)ai];
        public static string AiTitle(RogueAi ai) => Lang.Get(Opponents[(int)ai]);
        public static string AiName(RogueAi ai) => AiTitle(ai) +
            (ai == RogueAi.Automatic ? "" : " · " + AiElo(ai));
        public static decimal ScoreMultiplier(int level) { return Multipliers[level]; }
        public static decimal AiMultiplier(RogueAi ai) { return AiMultipliers[(int)ai]; }
        public static decimal TotalMultiplier(int level, RogueAi ai) { return ScoreMultiplier(level) * AiMultiplier(ai); }
        public static RogueAi CapOpponent(int level, RogueAi ai)
        {
            if (level == 1) return (RogueAi)Math.Min((int)ai, (int)RogueAi.Amateur);
            if (level == 2) return (RogueAi)Math.Min((int)ai, (int)RogueAi.Professional);
            return ai;
        }
        public static int HeroCap(int level) { return level == 0 ? Heroism.MaxLevel : Math.Max(0, level - 2); }
        public static int StartingArmySize(int level, int side)
        { return (side == 1 ? WhiteArmies[level] : BlackArmies[level]).Length + 1; }
        // Keep old save files on their original formation, prices and score multipliers.
        internal static RunMutator RequiredRules(int level) => level switch
        {
            3 => RunMutator.CostlyLoss,
            4 => RunMutator.CostlyLoss | RunMutator.EnemyKnight,
            5 => RunMutator.CostlyLoss | RunMutator.EnemyKnight | RunMutator.WinTax,
            _ => RunMutator.None
        };

        internal static Kind BlackGuard(int level) => level switch
        {
            4 => Kind.Knight, 5 => Kind.Rook, _ => Kind.None
        };

        private static (int Numerator, int Denominator) PriceRatio(int level, bool graduated) => level switch
        {
            1 => (1, 2), 2 => (2, 3), 4 when graduated => (5, 4), 5 when graduated => (3, 2), _ => (1, 1)
        };

        public static int Price(int basePrice, int level, bool graduated = false)
        {
            var (num, den) = PriceRatio(level, graduated);
            return (basePrice * num + den - 1) / den;
        }

        internal static string PriceFactor(int level)
        {
            var (num, den) = PriceRatio(level, true);
            return den == 3 ? "2/3" : ((decimal)num / den).ToString("0.##", Lang.Culture);
        }

        public static int StartingMoveEstimate(int level, bool boss)
        { return (boss ? 42 : 26) + level * 5; }

        public static int MoveBudget(int level, int expectedMoves)
        {
            decimal factor = level == 1 ? 1.5m : level == 2 ? 1.2m : 1m;
            return (int)Math.Ceiling(expectedMoves * factor);
        }

        public static RogueEncounter Create(int level, int seed, int round, int boss, IList<Kind> reserves, int whiteExtras,
            bool spread = true, int size = Position.ClassicSize, bool whiteQueen = true, ArmyDraft draft = null)
        {
            var random = new Random(unchecked((seed * 397) ^ (round * 486187739)));
            int[] board = new int[Position.SquareCountFor(size)];
            board[1 + random.Next(size - 2)] = (int)Kind.King;
            board[(Position.RankCountFor(size) - 1) * size + 1 + random.Next(size - 2)] = -(int)Kind.King;
            var encounter = new RogueEncounter(new Position(board, 1, Castling.None, -1, 0));
            var army = draft?.Pieces ?? WhiteArmies[level];
            foreach (Kind piece in army.OrderBy(kind => kind == Kind.Pawn ? 0 : 1))
                encounter.Place(draft == null && !whiteQueen && piece == Kind.Queen ? Kind.Rook : piece, 1, random.Next(size), RogueMark.None);
            foreach (Kind piece in BlackArmies[level].OrderBy(kind => kind == Kind.Pawn ? 0 : 1))
                encounter.Place(piece, -1, random.Next(size), RogueMark.None);
            if (boss > 0)
            {
                int baseCount = BlackArmies[level].Length + 1;
                int target = level == 1 ? 3 : level == 2 ? 4 : army.Count + 1 + whiteExtras + level - 2;
                for (int i = baseCount; i < target && i < MaxEnemies; i++)
                    PlaceEnemy(encounter, i == baseCount ? Kind.Rook : Kind.Knight, random.Next(size));
            }
            foreach (Kind piece in reserves) PlaceEnemy(encounter, piece, random.Next(size));
            return spread ? RogueFormation.Spread(encounter, random) : encounter;
        }

        private static void PlaceEnemy(RogueEncounter encounter, Kind piece, int rotation)
        {
            var squares = Enumerable.Range(0, encounter.Position.SquareCount);
            if (squares.Count(square => encounter.Position[square] < 0) >= MaxEnemies) return;
            if (piece == Kind.Queen && squares.Count(square => encounter.Position[square] == -(int)Kind.Queen) >= MaxEnemyQueens)
                piece = Kind.Rook;
            encounter.Place(piece, -1, rotation, RogueMark.Enemy);
        }

        public static Kind RollReserve(int level, int seed, int boss, IList<Kind> reserves)
        {
            var random = new Random(unchecked(seed ^ (boss * 104729) ^ (level * 8191)));
            int pawns = level == 3 ? 75 : level == 4 ? 40 : 15;
            if (random.Next(100) < pawns) return Kind.Pawn;
            int queens = BlackArmies[level].Count(kind => kind == Kind.Queen) + reserves.Count(kind => kind == Kind.Queen);
            return (Kind)random.Next((int)Kind.Knight, queens >= MaxEnemyQueens ? (int)Kind.Queen : (int)Kind.King);
        }
    }
}
