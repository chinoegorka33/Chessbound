using System;
using System.Linq;

namespace ClassicChess
{
    internal static class RogueFormation
    {
        private const int Attempts = 36;

        public static RogueEncounter Spread(RogueEncounter source, Random random)
        {
            var start = source.Position;
            int whiteKing = start.KingSquare(1), blackKing = start.KingSquare(-1);
            var whites = Enumerable.Range(0, start.SquareCount).Where(square => start[square] > 0 && square != whiteKing).ToArray();
            var blacks = Enumerable.Range(0, start.SquareCount).Where(square => start[square] < 0 && square != blackKing).ToArray();
            int bestScore = int.MaxValue;
            RogueEncounter best = source;
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                var board = new int[start.SquareCount];
                var destinations = new int[start.SquareCount];
                board[whiteKing] = (int)Kind.King;
                board[blackKing] = -(int)Kind.King;
                destinations[whiteKing] = whiteKing;
                destinations[blackKing] = blackKing;
                Deploy(start, board, destinations, whites, 1, random);
                Deploy(start, board, destinations, blacks, -1, random);
                var white = new Position(board, 1, Castling.None, -1, 0);
                if (white.InCheck(1) || white.InCheck(-1)) continue;
                int whiteGain = BestOpeningCapture(white);
                if (whiteGain < 0) continue;
                int blackGain = BestOpeningCapture(new Position(board, -1, Castling.None, -1, 0));
                if (blackGain < 0) continue;

                int score = Math.Max(whiteGain, blackGain) * 2 + Math.Abs(whiteGain - blackGain);
                if (score >= bestScore) continue;
                bestScore = score;
                best = new RogueEncounter(white);
                foreach (var mark in source.Marks)
                    best.Marks[destinations[mark.Key]] = mark.Value;
                if (score == 0) break;
            }
            return best;
        }

        private static void Deploy(Position source, int[] board, int[] destinations, int[] pieces, int side, Random random)
        {
            var shuffled = (int[])pieces.Clone();
            for (int i = shuffled.Length - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                int value = shuffled[i]; shuffled[i] = shuffled[other]; shuffled[other] = value;
            }
            for (int i = 0; i < shuffled.Length; i++)
            {
                int homeRank = i == 0 ? 2 : i == 1 && shuffled.Length >= 4 ? 3 :
                    i == 2 ? 1 : random.Next(5) < 3 ? 1 : random.Next(2, 4);
                int square = VacantSquare(board, source.Size, homeRank, random.Next(source.Size), side);
                board[square] = source[shuffled[i]];
                destinations[shuffled[i]] = square;
            }
        }

        private static int VacantSquare(int[] board, int size, int homeRank, int file, int side)
        {
            for (int rankOffset = 0; rankOffset < 3; rankOffset++)
            {
                int rank = 1 + (homeRank - 1 + rankOffset) % 3;
                if (side == -1) rank = Position.RankCountFor(size) - 1 - rank;
                for (int step = 0; step < size; step++)
                {
                    int square = rank * size + (file + step) % size;
                    if (board[square] == 0) return square;
                }
            }
            throw new InvalidOperationException("The formation has more pieces than available squares.");
        }

        internal static int BestOpeningCapture(Position position)
        {
            var moves = position.LegalMoves();
            if (moves.Count < 4) return -1;
            int gain = 0;
            foreach (var move in moves)
            {
                var next = position.Apply(move);
                bool check = next.InCheck(next.Side);
                var victim = Position.PieceKind(position[move.To]);
                int value = Game.PiecePoints(victim);
                if (!check && value <= gain) continue;
                var replies = next.LegalMoves();
                if (check && replies.Count == 0) return -1;
                if (value <= gain) continue;
                if (replies.Any(reply => reply.To == move.To))
                    value -= Game.PiecePoints(Position.PieceKind(position[move.From]));
                gain = Math.Max(gain, value);
            }
            return gain;
        }
    }
}
