using System;
using System.Collections.Generic;
using System.Text;

namespace ClassicChess
{
    internal enum Kind { None, Pawn, Knight, Bishop, Rook, Queen, King, DecoyKing }
    internal enum Special { Normal, EnPassant, CastleShort, CastleLong, HeroAttack }
    internal enum Obstacle : byte { None, StoneAcross, StoneAlong, Duck, NeutralPawn }

    [Flags]
    internal enum Castling
    {
        None = 0, WhiteShort = 1, WhiteLong = 2, BlackShort = 4, BlackLong = 8, All = 15
    }

    internal struct Move
    {
        public readonly int From, To;
        public readonly Kind Promotion;
        public readonly Special Special;

        public Move(int from, int to, Kind promotion = Kind.None, Special special = Special.Normal)
        {
            From = from;
            To = to;
            Promotion = promotion;
            Special = special;
        }
    }

    internal sealed partial class Position
    {
        private static readonly int[,] Diagonals = { { 1, 1 }, { 1, -1 }, { -1, 1 }, { -1, -1 } };
        private static readonly int[,] Straights = { { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 } };
        private static readonly int[,] Knights = { { 1, 2 }, { 2, 1 }, { -1, 2 }, { -2, 1 },
                                                  { 1, -2 }, { 2, -1 }, { -1, -2 }, { -2, -1 } };
        private static readonly Kind[] Promotions = { Kind.Queen, Kind.Rook, Kind.Bishop, Kind.Knight };
        private readonly int[] board;
        private readonly Obstacle[] obstacles;
        private readonly Castling rights;
        private readonly int enPassant;
        private readonly int blackQueenLimit;
        private readonly int armyLimit;
        internal readonly int Training;
        public readonly int Side, QuietPly;
        public readonly HeroPath Hero;
        public readonly int HeroLevel, HeroTarget, BonusSquare;
        public readonly bool HeroReady, LegacyHero;

        public const int ClassicSize = 8, RogueSize = 10, BattleSize = 13;
        public int Size { get; private set; }
        public int RankCount => RankCountFor(Size);
        public static int RankCountFor(int files) => files == BattleSize ? 10 : files;
        public static int SquareCountFor(int files) => files * RankCountFor(files);
        public int SquareCount { get { return board.Length; } }

        // Positive pieces are white. Squares are indexed from a1, rank by rank.
        internal Position(int[] board, int side, Castling rights, int enPassant, int quietPly,
            HeroPath hero = HeroPath.None, int heroLevel = 0, bool heroReady = false, int heroTarget = -1, int bonusSquare = -1,
            int blackQueenLimit = int.MaxValue, Obstacle[] obstacles = null, int training = ForgeTraining.Legacy, Temper[] forms=null, int armyLimit=0, bool legacyHero=false, FieldRules rules=default)
        {
            this.board = board;
            Size = board.Length == SquareCountFor(BattleSize) ? BattleSize : board.Length == SquareCountFor(RogueSize) ? RogueSize : ClassicSize;
            Side = side;
            this.rights = rights;
            this.enPassant = enPassant;
            QuietPly = quietPly;
            Hero = hero;
            HeroLevel = heroLevel;
            HeroReady = heroReady;
            LegacyHero = legacyHero;
            HeroTarget = heroTarget;
            BonusSquare = bonusSquare;
            this.blackQueenLimit = blackQueenLimit;
            this.armyLimit = armyLimit;
            Rules = rules;
            this.obstacles = obstacles;
            Training = training; this.forms=forms;
        }

        public Position WithHero(HeroPath path, int level, int queenLimit = int.MaxValue, bool limitArmy = false, int capacity = ArmyDraft.Limit, bool legacyHero = false)
        { return new Position(board, Side, rights, enPassant, QuietPly, path, level, path != HeroPath.None, blackQueenLimit: queenLimit, obstacles: obstacles, training: Training, forms: forms, armyLimit: limitArmy ? capacity : armyLimit, legacyHero: legacyHero, rules: Rules); }

        public Position WithTraining(int ranks)
        { return new Position(board, Side, rights, enPassant, QuietPly, Hero, HeroLevel, HeroReady, HeroTarget, BonusSquare, blackQueenLimit, obstacles, ranks, forms, armyLimit, LegacyHero, Rules); }

        public Obstacle ObstacleAt(int square) { return obstacles == null ? Obstacle.None : obstacles[square]; }
        public bool IsEmpty(int square) { return board[square] == 0 && ObstacleAt(square) == Obstacle.None; }
        public bool HasDucks { get { return obstacles != null && Array.IndexOf(obstacles, Obstacle.Duck) >= 0; } }

        public Position WithObstacles(Obstacle[] layout)
        {
            return new Position(board, Side, rights, enPassant, QuietPly, Hero, HeroLevel, HeroReady, HeroTarget, BonusSquare,
                blackQueenLimit, layout, Training, forms, armyLimit, LegacyHero, Rules);
        }

        public Position MoveDuck(int from, int to)
        {
            if (from < 0 || from >= SquareCount || to < 0 || to >= SquareCount ||
                ObstacleAt(from) != Obstacle.Duck || !IsEmpty(to)) return null;
            var layout = (Obstacle[])obstacles.Clone();
            layout[from] = Obstacle.None;
            layout[to] = Obstacle.Duck;
            var next = WithObstacles(layout);
            return next.InCheck(-Side) ? null : next;
        }

        public bool[] WhiteVisibility(List<Move> legal)
        {
            var visible = new bool[SquareCount];
            for (int i = 0; i < SquareCount; i++)
                visible[i] = board[i] > 0 || ObstacleAt(i) != Obstacle.None;
            if (Side != 1)
                legal = new Position(board, 1, rights, -1, QuietPly, Hero, HeroLevel, HeroReady, HeroTarget,
                    blackQueenLimit: blackQueenLimit, obstacles: obstacles, training: Training, forms: forms, armyLimit: armyLimit, legacyHero: LegacyHero, rules: Rules).LegalMoves();
            foreach (var move in legal)
            {
                visible[move.To] = true;
                if (move.Special == Special.EnPassant) visible[move.To - Size] = true;
            }
            int enemyKing = KingSquare(-1);
            visible[enemyKing] = InCheck(-1);
            return visible;
        }

        // A ready leap can be the only escape even if no ordinary move exists.
        internal bool CanRescueWithLeap(List<Move> legal)
        {
            if (Hero != HeroPath.Marshal || !HeroReady || Side != 1 || legal.Count != 0) return false;
            for (int i = 0; i < SquareCount; i++)
                if (CanTargetHero(i, legal)) return true;
            return false;
        }

        public bool CanTargetHero(int square, List<Move> legal)
        {
            if (QuietStep || Side != 1 || !HeroReady || square < 0 || square >= SquareCount || board[square] <= 0) return false;
            bool king = KingSquare(1) == square;
            if (Hero == HeroPath.Marshal)
            {
                if (king || Form(square) != null || PieceKind(board[square]) is not (Kind.Pawn or Kind.Rook or Kind.Bishop or Kind.Queen)) return false;
                return ActivateHero(square).LegalMoves().Count > 0;
            }
            if (Hero == HeroPath.Support)
            {
                if (LegacyHero && (InCheck(1) || InCheck(-1))) return false;
                return (!king || !LegacyHero && HeroLevel >= 3) && legal.Exists(move => move.From == square);
            }
            if (Hero != HeroPath.Defense || king) return false;
            int center = KingSquare(1);
            return !LegacyHero || Math.Max(Math.Abs(center % Size - square % Size), Math.Abs(center / Size - square / Size)) <= HeroLevel;
        }

        public Position ActivateHero(int square)
        {
            return SpendsHeroTurn
                ? new Position(board, -1, rights, -1, QuietPly + 1, Hero, HeroLevel, false, square, blackQueenLimit: blackQueenLimit, obstacles: obstacles, training: Training, forms: forms, armyLimit: armyLimit, legacyHero: LegacyHero, rules: Rules)
                : new Position(board, Side, rights, enPassant, QuietPly, Hero, HeroLevel, false, square, blackQueenLimit: blackQueenLimit, obstacles: obstacles, training: Training, forms: forms, armyLimit: armyLimit, legacyHero: LegacyHero, rules: Rules);
        }

        public Position EndBonus()
        { return new Position(board, -1, rights, enPassant, QuietPly, Hero, HeroLevel, blackQueenLimit: blackQueenLimit, obstacles: obstacles, training: Training, forms: forms, armyLimit: armyLimit, legacyHero: LegacyHero, rules: Rules); }

        public bool SpendsHeroTurn => Hero == HeroPath.Support && LegacyHero;
        public bool BonusCanCapture => !LegacyHero && Hero == HeroPath.Support && HeroLevel >= 2;
        public bool OrderedMove => !LegacyHero && HeroTarget >= 0 && Hero is HeroPath.Marshal or HeroPath.Support;

        public bool HasPawnGuard
        {
            get
            {
                int count = 0;
                foreach (int piece in board)
                    if (piece == (int)Kind.Pawn && ++count >= 3) return true;
                return false;
            }
        }
        public bool MountedKing => Hero == HeroPath.Marshal && HeroLevel >= 3 && HasPawnGuard;

        public bool ProtectedByHero(int square)
        {
            int center = ShieldSquare;
            if (center < 0 || square < 0 || board[square] <= 0 || board[square] == (int)Kind.King) return false;
            if (square == center) return true;
            if (LegacyHero || HeroLevel < 2 || Form(square)?.Passenger == Kind.King) return false;
            int x = Math.Abs(center % Size - square % Size), y = Math.Abs(center / Size - square / Size);
            return HeroLevel == 2 ? x + y == 1 : Math.Max(x, y) <= 1;
        }

        public int ShieldSquare { get { return Hero == HeroPath.Defense ? HeroTarget : -1; } }

        public int this[int square] { get { return board[square]; } }
        public static Kind PieceKind(int piece) { return (Kind)Math.Abs(piece); }
        public static string Name(int square, int size = ClassicSize)
        { return "" + (char)('a' + square % size) + (square / size + 1).ToString(System.Globalization.CultureInfo.InvariantCulture); }

        public static Position Start()
        {
            int[] board = new int[64];
            Kind[] back = { Kind.Rook, Kind.Knight, Kind.Bishop, Kind.Queen, Kind.King, Kind.Bishop, Kind.Knight, Kind.Rook };
            for (int file = 0; file < 8; file++)
            {
                board[file] = (int)back[file];
                board[8 + file] = (int)Kind.Pawn;
                board[48 + file] = -(int)Kind.Pawn;
                board[56 + file] = -(int)back[file];
            }
            return new Position(board, 1, Castling.All, -1, 0);
        }

        private int Square(int file, int rank)
        {
            return file >= 0 && file < Size && rank >= 0 && rank < RankCount ? rank * Size + file : -1;
        }

        private bool Attacked(int target, int attacker)
        {
            if (forms!=null) for(int i=0;i<SquareCount;i++) if(forms[i]!=null && Math.Sign(board[i])==attacker && Reach(i,target,true)) return true;
            int file = target % Size, rank = target / Size;
            for (int offset = -1; offset <= 1; offset += 2)
            {
                int pawn = Square(file + offset, rank - attacker);
                if (pawn >= 0 && Form(pawn)==null && board[pawn] == attacker * (int)Kind.Pawn)
                    return true;
            }
            for (int i = 0; i < Knights.GetLength(0); i++)
            {
                int knight = Square(file + Knights[i, 0], rank + Knights[i, 1]);
                if (knight >= 0 && Form(knight)==null && (board[knight] == attacker * (int)Kind.Knight
                    || attacker == 1 && board[knight] == (int)Kind.King && MountedKing))
                    return true;
            }
            return RayAttacked(file, rank, attacker, Diagonals, Kind.Bishop)
                || RayAttacked(file, rank, attacker, Straights, Kind.Rook);
        }

        private bool RayAttacked(int file, int rank, int attacker, int[,] directions, Kind slider)
        {
            for (int i = 0; i < directions.GetLength(0); i++)
            {
                for (int distance = 1; distance < Size; distance++)
                {
                    int square = Square(file + distance * directions[i, 0], rank + distance * directions[i, 1]);
                    if (square < 0 || ObstacleAt(square) != Obstacle.None) break;
                    int piece = board[square];
                    if (piece == 0) continue;
                    Kind kind = PieceKind(piece);
                    if (Form(square)==null && Math.Sign(piece) == attacker
                        && ((kind == slider || kind == Kind.Queen) && distance <= SlidingRange(kind, attacker)
                            || distance == 1 && (kind == Kind.King || kind == Kind.DecoyKing)))
                        return true;
                    break;
                }
            }
            return false;
        }

        public int KingSquare(int side)
        {
            int king = Array.IndexOf(board,side*(int)Kind.King);
            if (king < 0 && forms != null)
                for (int i=0;i<SquareCount;i++)
                    if (forms[i]?.Passenger == Kind.King && Math.Sign(board[i]) == side) return i;
            return king;
        }
        public bool InCheck(int side) { int king=KingSquare(side); return Form(king)?.Passenger!=Kind.King && Attacked(king,-side); }

        private int SlidingRange(Kind kind, int side) { return Size - 1; }

        public List<Move> LegalMoves()
        {
            var legal = new List<Move>();
            var candidates = new List<Move>();
            bool hasCitadel = forms != null && Array.Exists(forms, f => f is { Id:8, Passenger:Kind.None });
            for (int from = 0; from < SquareCount; from++)
            {
                if (Math.Sign(board[from]) != Side || (BonusSquare >= 0 && from != BonusSquare)) continue;
                if (OrderedMove && from != HeroTarget) continue;
                if (Hero == HeroPath.Marshal && HeroTarget == from)
                {
                    MarshalLeaps(from, candidates);
                    continue;
                }
                if (forms!=null && (forms[from]!=null || hasCitadel))
                {
                    for(int to=0;to<SquareCount;to++) {
                        if (to==from) continue;
                        if(board[to]==Side*(int)Kind.Rook && Form(to)?.Id==8 && Form(to).Passenger==Kind.None && Form(from)?.Id!=8 && Reach(from,to,false))
                            candidates.Add(new Move(from,to));
                        else if(Form(from)!=null && (IsEmpty(to)||board[to]*Side<0 && PieceKind(board[to])!=Kind.King || ObstacleAt(to)==Obstacle.NeutralPawn) && Reach(from,to,!IsEmpty(to)))
                        {
                            // A Reaper returns on a capture. Only an actual landing can promote.
                            if (Rules.Promotions && PieceKind(board[from])==Kind.Pawn && (Form(from).Id!=2 || IsEmpty(to)) && Form(to)?.Id!=8)
                                AddPawnMove(from,to,candidates);
                            else candidates.Add(new Move(from,to));
                        }
                    }
                    if(Form(from)!=null) continue;
                }
                switch (PieceKind(board[from]))
                {
                    case Kind.Pawn: PawnMoves(from, candidates); break;
                    case Kind.Knight: PieceMoves(from, candidates, Knights, 1); break;
                    case Kind.Bishop: PieceMoves(from, candidates, Diagonals, SlidingRange(Kind.Bishop, Side)); break;
                    case Kind.Rook: PieceMoves(from, candidates, Straights, SlidingRange(Kind.Rook, Side)); break;
                    case Kind.Queen:
                        int range = SlidingRange(Kind.Queen, Side);
                        PieceMoves(from, candidates, Diagonals, range);
                        PieceMoves(from, candidates, Straights, range);
                        break;
                    case Kind.King:
                        PieceMoves(from, candidates, Diagonals, 1);
                        PieceMoves(from, candidates, Straights, 1);
                        CastleMoves(from, candidates);
                        if (Side == 1 && MountedKing) PieceMoves(from, candidates, Knights, 1);
                        if (Side == 1 && Hero == HeroPath.Attack && HeroReady)
                        {
                            int reach = HeroLevel >= (LegacyHero ? 3 : 2) ? 3 : 2;
                            HeroAttacks(from, candidates, Diagonals, reach);
                            if (!LegacyHero || HeroLevel >= 2) HeroAttacks(from, candidates, Straights, LegacyHero ? 2 : reach);
                        }
                        break;
                    case Kind.DecoyKing:
                        PieceMoves(from, candidates, Diagonals, 1);
                        PieceMoves(from, candidates, Straights, 1);
                        break;
                }
            }
            foreach (Move move in candidates)
            {
                if (BonusSquare >= 0 && !BonusCanCapture && IsCapture(move)) continue;
                int captureSquare = move.Special == Special.EnPassant ? move.To - Size * Side : move.To;
                if (Side == -1 && ProtectedByHero(captureSquare)) continue;
                if (PieceKind(board[move.From])==Kind.King && IsCapture(move) && Form(move.To)?.Id==8) continue;
                if (QuietStep && (IsCapture(move) || move.Special==Special.HeroAttack)) continue;
                var after = ApplyCore(move);
                if (after.InCheck(Side)) continue;
                if (QuietStep && (after.InCheck(-1) || after.LegalMoves().Count==0)) continue;
                legal.Add(move);
            }
            // Do not turn a forced capture into an artificial mate or stalemate.
            if (Side<0 && Rules.Edict!=0 && legal.Exists(m=>!Restricted(m))) legal.RemoveAll(Restricted);
            return legal;
        }

        private void MarshalLeaps(int from, List<Move> moves)
        {
            for (int i = 0; i < Knights.GetLength(0); i++)
            {
                int to = Square(from % Size + Knights[i, 0], from / Size + Knights[i, 1]);
                if (to < 0 || board[to] > 0 || board[to] == -(int)Kind.King) continue;
                if (!IsEmpty(to) && (HeroLevel < 2 || board[to] == 0 && ObstacleAt(to) != Obstacle.NeutralPawn)) continue;
                if (board[from] == (int)Kind.Pawn)
                {
                    if (to / Size != 0) AddPawnMove(from, to, moves);
                }
                else moves.Add(new Move(from, to));
            }
        }

        private void HeroAttacks(int from, List<Move> moves, int[,] directions, int range)
        {
            for (int i = 0; i < directions.GetLength(0); i++)
            for (int distance = 1; distance <= range; distance++)
            {
                int to = Square(from % Size + distance * directions[i, 0], from / Size + distance * directions[i, 1]);
                if (to < 0 || ObstacleAt(to) != Obstacle.None) break;
                if (board[to] == 0) continue;
                if (distance > 1 && board[to] < 0 && PieceKind(board[to]) != Kind.King)
                    moves.Add(new Move(from, to, special: Special.HeroAttack));
                break;
            }
        }

        private void PieceMoves(int from, List<Move> moves, int[,] directions, int range)
        {
            for (int i = 0; i < directions.GetLength(0); i++)
            {
                for (int distance = 1; distance <= range; distance++)
                {
                    int to = Square(from % Size + distance * directions[i, 0], from / Size + distance * directions[i, 1]);
                    if (to < 0 || Math.Sign(board[to]) == Side || PieceKind(board[to]) == Kind.King) break;
                    var obstacle = ObstacleAt(to);
                    if (obstacle != Obstacle.None && obstacle != Obstacle.NeutralPawn) break;
                    moves.Add(new Move(from, to));
                    if (board[to] != 0 || obstacle == Obstacle.NeutralPawn) break;
                }
            }
        }

        private void PawnMoves(int from, List<Move> moves)
        {
            int file = from % Size, rank = from / Size;
            int forward = Square(file, rank + Side);
            if (forward >= 0 && IsEmpty(forward))
            {
                AddPawnMove(from, forward, moves);
                int doubleStep = forward + Size * Side;
                if (rank == (Side == 1 ? 1 : RankCount - 2) && IsEmpty(doubleStep))
                    moves.Add(new Move(from, doubleStep));
            }
            for (int offset = -1; offset <= 1; offset += 2)
            {
                if (Side == 1 && Hero == HeroPath.Marshal && HeroLevel >= 2)
                {
                    int lateral = Square(file + offset, rank);
                    if (lateral >= 0 && IsEmpty(lateral)) moves.Add(new Move(from, lateral));
                }
                int to = Square(file + offset, rank + Side);
                if (to < 0) continue;
                var obstacle = ObstacleAt(to);
                if (obstacle == Obstacle.NeutralPawn || Math.Sign(board[to]) == -Side && PieceKind(board[to]) != Kind.King)
                    AddPawnMove(from, to, moves);
                else if (obstacle == Obstacle.None && to == enPassant && board[to - Size * Side] == -Side * (int)Kind.Pawn)
                    moves.Add(new Move(from, to, special: Special.EnPassant));
            }
        }

        private void AddPawnMove(int from, int to, List<Move> moves)
        {
            if (to / Size == 0 || to / Size == RankCount - 1)
            {
                if (Rules.Promotions)
                {
                    for (Kind kind = Kind.Knight; kind<=Kind.Rook; kind++) moves.Add(new Move(from,to,kind));
                    return;
                }
                bool queenAllowed = Side == 1 || blackQueenLimit == int.MaxValue;
                if (Side == -1 && !queenAllowed)
                {
                    int queens = 0;
                    foreach (int piece in board) if (piece == -(int)Kind.Queen) queens++;
                    queenAllowed = queens < blackQueenLimit;
                }
                int budget = armyLimit > 0 && Side > 0 ? armyLimit - ArmyDraft.Load(this) + ArmyDraft.Price(Kind.Pawn) : int.MaxValue;
                foreach (Kind kind in Promotions)
                    if ((queenAllowed || kind != Kind.Queen) && ArmyDraft.Price(kind) <= budget)
                        moves.Add(new Move(from, to, kind));
            }
            else moves.Add(new Move(from, to));
        }

        private void CastleMoves(int from, List<Move> moves)
        {
            if (from != (Side == 1 ? 0 : (RankCount - 1) * Size) + (Size - ClassicSize) / 2 + 4 || rights == Castling.None || Attacked(from, -Side)) return;
            Castling shortRight = Side == 1 ? Castling.WhiteShort : Castling.BlackShort;
            Castling longRight = Side == 1 ? Castling.WhiteLong : Castling.BlackLong;
            if ((rights & shortRight) != 0 && Form(from+3)==null && board[from + 3] == Side * (int)Kind.Rook
                && IsEmpty(from + 1) && IsEmpty(from + 2) && !Attacked(from + 1, -Side))
                moves.Add(new Move(from, from + 2, special: Special.CastleShort));
            if ((rights & longRight) != 0 && Form(from-4)==null && board[from - 4] == Side * (int)Kind.Rook
                && IsEmpty(from - 1) && IsEmpty(from - 2) && IsEmpty(from - 3) && !Attacked(from - 1, -Side))
                moves.Add(new Move(from, from - 2, special: Special.CastleLong));
        }

        private Castling RookRight(int square)
        {
            int file = square % Size - (Size - ClassicSize) / 2;
            if (file < 0 || file >= ClassicSize) return Castling.None;
            int rank = square / Size;
            if (rank != 0 && rank != RankCount - 1) return Castling.None;
            switch ((rank == 0 ? 0 : 56) + file)
            {
                case 0: return Castling.WhiteLong;
                case 7: return Castling.WhiteShort;
                case 56: return Castling.BlackLong;
                case 63: return Castling.BlackShort;
                default: return Castling.None;
            }
        }

        public Kind CapturedKind(Move move)
        {
            if(board[move.To]*Side>0) return Kind.None;
            return move.Special == Special.EnPassant || ObstacleAt(move.To) == Obstacle.NeutralPawn ? Kind.Pawn : PieceKind(board[move.To]);
        }

        public bool IsCapture(Move move) { return CapturedKind(move) != Kind.None; }

        public Position Apply(Move move)
        {
            var next = ApplyCore(move);
            bool echo = Hero == HeroPath.Support && HeroTarget == move.From;
            bool retreat = !LegacyHero && move.Special == Special.HeroAttack && HeroLevel >= 3;
            if (Side != 1 || !(echo || retreat) || Landing(move) < 0) return next;
            if (next.InCheck(-1) && next.LegalMoves().Count == 0) return next;
            var bonus = new Position(next.board, 1, next.rights, next.enPassant, next.QuietPly, Hero, HeroLevel,
                false, bonusSquare: Landing(move), blackQueenLimit: blackQueenLimit, obstacles: next.obstacles, training: Training, forms: next.forms, armyLimit: armyLimit, legacyHero: LegacyHero, rules: Rules);
            return bonus.LegalMoves().Count > 0 ? bonus : next;
        }

        private Position ApplyCore(Move move)
        {
            int[] next = (int[])board.Clone();
            Kind kind = PieceKind(board[move.From]);
            next[move.To] = move.Promotion == Kind.None ? next[move.From] : Side * (int)move.Promotion;
            next[move.From] = 0;
            int nextEnPassant = -1;
            if (move.Special == Special.EnPassant) next[move.To - Size * Side] = 0;
            if (!QuietStep && move.Promotion==Kind.None && kind == Kind.Pawn && Math.Abs(move.To - move.From) == 2 * Size)
                nextEnPassant = (move.From + move.To) / 2;
            if (move.Special == Special.CastleShort)
            {
                next[move.From + 1] = next[move.From + 3];
                next[move.From + 3] = 0;
            }
            if (move.Special == Special.CastleLong)
            {
                next[move.From - 1] = next[move.From - 4];
                next[move.From - 4] = 0;
            }
            Castling nextRights = rights;
            if (kind == Kind.King)
                nextRights &= ~(Side == 1 ? Castling.WhiteShort | Castling.WhiteLong : Castling.BlackShort | Castling.BlackLong);
            if (kind == Kind.Rook) nextRights &= ~RookRight(move.From);
            if (PieceKind(board[move.To]) == Kind.Rook) nextRights &= ~RookRight(move.To);
            int nextQuiet = kind == Kind.Pawn || IsCapture(move) ? 0 : QuietPly + 1;
            if (BonusSquare >= 0 && enPassant >= 0 && move.From != enPassant + Size && nextEnPassant < 0)
                nextEnPassant = enPassant;
            int target = -1;
            if (Side == 1 && ShieldSquare >= 0)
            {
                target = ShieldSquare == move.From ? Landing(move) : ShieldSquare;
                if (move.Special == Special.CastleShort && target == move.From + 3) target = move.From + 1;
                if (move.Special == Special.CastleLong && target == move.From - 4) target = move.From - 1;
            }
            if (Side == -1 && Hero == HeroPath.Support && HeroTarget != move.To) target = HeroTarget;
            var nextObstacles = obstacles;
            if (ObstacleAt(move.To) == Obstacle.NeutralPawn)
            {
                nextObstacles = (Obstacle[])obstacles.Clone();
                nextObstacles[move.To] = Obstacle.None;
            }
            var changed=UpdateForms(move,next);
            return new Position(next, QuietStep ? 1 : -Side, nextRights, nextEnPassant, nextQuiet, Hero, HeroLevel,
                HeroReady && move.Special != Special.HeroAttack, target, blackQueenLimit: blackQueenLimit, obstacles: nextObstacles, training: Training, forms: changed, armyLimit: armyLimit, legacyHero: LegacyHero,
                rules: Side<0 || QuietStep ? new FieldRules(Rules.Promotions) : Rules);
        }

        public string RepetitionKey(List<Move> legal)
        {
            var key = new StringBuilder(SquareCount + 4);
            foreach (int piece in board) key.Append((char)('g' + piece));
            key.Append(Side == 1 ? 'w' : 'b').Append((int)rights);
            if (enPassant >= 0 && legal.Exists(move => move.Special == Special.EnPassant))
                key.Append(Name(enPassant, Size));
            if (Hero != HeroPath.None)
                key.Append('/').Append(HeroReady ? 1 : 0).Append('/').Append(HeroTarget).Append('/').Append(BonusSquare);
            if (obstacles != null)
                for (int square = 0; square < obstacles.Length; square++)
                    if (obstacles[square] != Obstacle.None)
                        key.Append('/').Append(square).Append((char)('a' + (int)obstacles[square]));
            if (Rules.Edict!=0) key.Append("/D").Append(Rules.Edict);
            if(forms!=null) for(int i=0;i<SquareCount;i++) if(forms[i]!=null) key.Append("/T").Append(i).Append(forms[i]);
            return key.ToString();
        }

        public bool InsufficientMaterial()
        {
            if(forms!=null && Array.Exists(forms,t=>t!=null)) return false;
            int knights = 0, bishops = 0, bishopColor = -1;
            for (int square = 0; square < SquareCount; square++)
            {
                switch (PieceKind(board[square]))
                {
                    case Kind.Pawn:
                    case Kind.Rook:
                    case Kind.Queen:
                    case Kind.DecoyKing: return false;
                    case Kind.Knight: knights++; break;
                    case Kind.Bishop:
                        int color = (square % Size + square / Size) % 2;
                        if (bishopColor >= 0 && bishopColor != color) return false;
                        bishopColor = color;
                        bishops++;
                        break;
                }
            }
            return obstacles != null ? knights == 0 && bishops == 0 : knights == 0 || (knights == 1 && bishops == 0);
        }
    }
}
