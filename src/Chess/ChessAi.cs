using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace ClassicChess
{
    internal enum AiLevel { None, Easy, Normal, Hard, Pro, Cheater }

    internal sealed class ChessAi
    {
        private const int Mate = 100000;
        private readonly Stopwatch time = Stopwatch.StartNew();
        private readonly CancellationToken cancel;
        private readonly int limit;
        private readonly int skill;

        private static readonly string[] Names = { "", "Лёгкий", "Средний", "Сложный", "Профи", "Читер" };
        public static string Name(AiLevel level) { return Lang.Get(Names[(int)level]); }

        private ChessAi(int limit, CancellationToken cancel, int skill = 0) { this.skill = skill; this.limit = limit; this.cancel = cancel; }

        public static Move Choose(Position position, AiLevel level, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            var legal = position.LegalMoves();
            if (level == AiLevel.Easy) return legal[new Random().Next(legal.Count)];
            int target = level == AiLevel.Normal ? 2 : level == AiLevel.Hard ? 3 : 4;
            return new ChessAi(level == AiLevel.Normal ? 150 : level == AiLevel.Hard ? 350 : 850, cancel)
                .Choose(position, legal, target);
        }


        public static Move ChooseRogue(Position position, RogueAi opponent, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            var (depth, budget, mistakePercent) = RogueDifficulty.AiElo(opponent) switch
            {
                200 => (1, 50, 80),
                500 => (1, 90, 40),
                800 => (2, 185, 15),
                1200 => (3, 380, 5),
                2000 => (5, 950, 0),
                3000 => (7, 2100, 0),
                _ => (2, 150, 0)
            };
            var moves = position.LegalMoves();
            if (Random.Shared.Next(100) < mistakePercent)
            {
                var active = moves.Where(m => position.Form(m.From) != null).ToList();
                if (active.Count > 0 && Random.Shared.Next(100) < 15 * (int)opponent) moves = active;
                return moves[Random.Shared.Next(moves.Count)];
            }
            return new ChessAi(budget, cancel, (int)opponent).Choose(position, moves, depth);
        }

        public static bool CheaterThreshold(Position position)
        {
            int white = 0, black = 0;
            for (int square = 0; square < position.SquareCount; square++)
            {
                if (position[square] > 0) white++;
                else if (position[square] < 0) black++;
            }
            return black * 2 <= white;
        }

        private Move Choose(Position position, List<Move> legal, int target)
        {
            var ordered = Order(position, legal).ToList();
            Move best = ordered[0];
            try
            {
                for (int depth = 1; depth <= target; depth++)
                {
                    int bestScore = -Mate - 1;
                    Move candidate = best;
                    foreach (var move in ordered)
                    {
                        var next = position.Apply(move);
                        int initiative = position.Form(move.From) != null && position.Landing(move) >= 0 ? skill : 0;
                        int alpha = bestScore - initiative;
                        int value = next.Side == position.Side
                            ? Search(next, depth, alpha, Mate + 1, 1)
                            : -Search(next, depth - 1, -Mate - 1, -alpha, 1);
                        if (Math.Abs(value) < Mate - 100) value += initiative;
                        if (value > bestScore) { bestScore = value; candidate = move; }
                    }
                    best = candidate;
                    if (Math.Abs(bestScore) >= Mate - 20) break;
                    ordered.Remove(best);
                    ordered.Insert(0, best);
                }
            }
            catch (OperationCanceledException) { cancel.ThrowIfCancellationRequested(); }
            return best;
        }

        private int Search(Position position, int depth, int alpha, int beta, int ply)
        {
            cancel.ThrowIfCancellationRequested();
            if (time.ElapsedMilliseconds >= limit) throw new OperationCanceledException();
            var legal = position.LegalMoves();
            if (legal.Count == 0 && position.CanRescueWithLeap(legal)) return Evaluate(position);
            if (legal.Count == 0) return position.InCheck(position.Side) ? -Mate + ply : 0;
            if (position.BonusSquare < 0 && position.InsufficientMaterial()) return 0;
            if (depth == 0) return Evaluate(position);
            if (position.BonusSquare >= 0)
            {
                int skip = -Search(position.EndBonus(), depth - 1, -beta, -alpha, ply + 1);
                if (skip >= beta) return skip;
                alpha = Math.Max(alpha, skip);
            }
            foreach (var move in Order(position, legal))
            {
                var next = position.Apply(move);
                int score = next.Side == position.Side ? Search(next, depth, alpha, beta, ply + 1)
                    : -Search(next, depth - 1, -beta, -alpha, ply + 1);
                if (score >= beta) return score;
                alpha = Math.Max(alpha, score);
            }
            return alpha;
        }

        private static IEnumerable<Move> Order(Position board, List<Move> legal)
        {
            return legal.OrderByDescending(move =>
            {
                int victim = Game.PiecePoints(board.CapturedKind(move));
                int priority = board.Form(move.From) == null ? 0 : 20;
                if (board.Form(move.To)?.Id == 8 && victim != 0) priority -= Game.PiecePoints(Position.PieceKind(board[move.From])) * 10;
                return priority + (victim == 0 ? 0 : victim * 10 - Game.PiecePoints(Position.PieceKind(board[move.From]))) +
                    Game.PiecePoints(move.Promotion) * 10;
            });
        }

        private int Evaluate(Position position)
        {
            int score = 0;
            for (int square = 0; square < position.SquareCount; square++)
            {
                int piece = position[square];
                if (piece == 0) continue;
                Kind kind = Position.PieceKind(piece);
                int edge = position.Size - 1;
                int rankEdge = position.RankCount - 1;
                int center = edge + rankEdge - Math.Abs(rankEdge - 2 * (square / position.Size)) - Math.Abs(edge - 2 * (square % position.Size));
                int bonus = 0;
                if (position.Form(square) is Temper form)
                {
                    bonus = 12 + form.Takes * 6 + form.Moves * 2;
                    if (form.Passenger != Kind.None) bonus += Game.PiecePoints(form.Passenger) + 10;
                    if (skill > 0)
                    {
                        int best = 0, second = 0;
                        for (int target = 0; target < position.SquareCount; target++)
                        {
                            if (position[target] * piece >= 0 || !position.Reach(square, target, true)) continue;
                            int threat = Math.Min(18, Game.PiecePoints(Position.PieceKind(position[target])) / 20 + 3);
                            if (threat > best) { second = best; best = threat; }
                            else second = Math.Max(second, threat);
                        }
                        bonus += (best + second * 2) * skill / 4;
                    }
                }
                score += Math.Sign(piece) * (bonus + Game.PiecePoints(kind) + (kind == Kind.King ? -center : center));
            }
            return score * position.Side;
        }
    }
}
