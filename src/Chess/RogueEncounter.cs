using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess
{
    internal enum RogueMark { None, Enhanced, Recruit, Enemy, Boss, Elite }

    internal sealed class RogueEquipment
    {
        public int Forge = -1, Crest = -1, Bounty = -1;
        public readonly List<Kind> Recruits = new List<Kind>();
        public readonly List<ShopRarity> RecruitTiers = new List<ShopRarity>();
        public int ForgePlan = -1, HeartLimitLoss;
        public bool ExtraHeart, RestScore;
        public int ShopRefreshes;
        public readonly Dictionary<ShopItem, ShopRarity> PinnedOffers = new Dictionary<ShopItem, ShopRarity>();

        public RogueEquipment Copy()
        {
            var copy = new RogueEquipment { Forge = Forge, Crest = Crest, Bounty = Bounty, ForgePlan = ForgePlan,
                HeartLimitLoss = HeartLimitLoss, ExtraHeart = ExtraHeart, RestScore = RestScore, ShopRefreshes = ShopRefreshes };
            copy.Recruits.AddRange(Recruits);
            copy.RecruitTiers.AddRange(RecruitTiers);
            foreach (var offer in PinnedOffers) copy.PinnedOffers.Add(offer.Key, offer.Value);
            return copy;
        }
    }

    internal sealed class RogueEncounter
    {
        public Position Position { get; private set; }
        public readonly Dictionary<int, RogueMark> Marks = new Dictionary<int, RogueMark>();
        public readonly HashSet<int> Recruits = new HashSet<int>();

        public RogueEncounter(Position start) { Position = start; }
        public void Replace(Position position) { Position = position; }

        public int Place(Kind kind, int side, int rotation, RogueMark mark)
        {
            int size = Position.Size;
            var squares = Enumerable.Range(0, Position.SquareCount).Where(s => Position[s] == 0 &&
                (kind != Kind.Pawn || s / size > 0 && s / size < Position.RankCount - 1))
                .OrderBy(s => Math.Abs(s / size - (side == 1 ? 1 : Position.RankCount - 2)))
                .ThenBy(s => (s % size + rotation) % size);
            var board = Enumerable.Range(0, Position.SquareCount).Select(square => Position[square]).ToArray();
            bool whiteChecked = Position.InCheck(1);
            foreach (int square in squares)
            {
                board[square] = (int)kind * side;
                var candidate = new Position((int[])board.Clone(), 1, Castling.None, -1, 0);
                if (!candidate.InCheck(-1) && (whiteChecked || !candidate.InCheck(1)) && candidate.LegalMoves().Count > 0)
                {
                    Position = candidate;
                    Marks[square] = mark;
                    if (mark == RogueMark.Recruit) Recruits.Add(square);
                    return square;
                }
                board[square] = 0;
            }
            return -1;
        }

        public bool EditEnemy(bool strongest, Kind replacement)
        {
            var board = Enumerable.Range(0, Position.SquareCount).Select(square => Position[square]).ToArray();
            var candidates = Enumerable.Range(0, board.Length).Where(square => board[square] < 0 &&
                board[square] != -(int)Kind.King && board[square] != -(int)Kind.DecoyKing &&
                (replacement == Kind.None || -board[square] < (int)replacement))
                .OrderBy(square => strongest ? board[square] : -board[square]).ToArray();
            bool whiteChecked = Position.InCheck(1);
            foreach (int square in candidates)
            {
                int original = board[square];
                board[square] = -(int)replacement;
                var candidate = new Position((int[])board.Clone(), 1, Castling.None, -1, 0);
                var enemyTurn = new Position(board, -1, Castling.None, -1, 0);
                if (!candidate.InCheck(-1) && (whiteChecked || !candidate.InCheck(1)) &&
                    candidate.LegalMoves().Count > 0 && enemyTurn.LegalMoves().Count > 0)
                {
                    Position = candidate;
                    if (replacement == Kind.None) Marks.Remove(square);
                    else Marks[square] = replacement == Kind.DecoyKing ? RogueMark.Elite : RogueMark.Enemy;
                    return true;
                }
                board[square] = original;
            }
            return false;
        }

        public static int Follow(int square, Move move, Position before)
        {
            if (square == move.From) return before.Landing(move);
            if(square==move.To && !before.IsCapture(move) && before.Form(square)?.Id==8)return square;
            if (square == move.To || move.Special == Special.EnPassant && square == move.To - before.Side * before.Size) return -1;
            if (move.Special == Special.CastleShort && square == move.From + 3) return move.From + 1;
            if (move.Special == Special.CastleLong && square == move.From - 4) return move.From - 1;
            return square;
        }
    }
}
