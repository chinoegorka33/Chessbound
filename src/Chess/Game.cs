using System.Collections.Generic;
using System.Linq;

namespace ClassicChess
{
    internal enum ScoreReason { Capture, Mate, Remaining, Shop, UnusedMoves, NearIdeal }

    internal sealed class ScoreEntry
    {
        public readonly int Side;
        public readonly Kind Piece;
        public readonly ScoreReason Reason;
        public int Points { get { return Game.PiecePoints(Piece) / (Reason == ScoreReason.Remaining ? 2 : 1); } }

        public ScoreEntry(int side, Kind piece, ScoreReason reason)
        {
            Side = side;
            Piece = piece;
            Reason = reason;
        }
    }

    internal sealed class Game
    {
        private readonly Dictionary<string, int> repetitions = new Dictionary<string, int>();
        private readonly bool computerCheats;
        public readonly List<string> History = new List<string>();
        public readonly List<Move> Moves = new List<Move>();
        public readonly List<Kind> MovedKinds = new List<Kind>();
        public readonly List<bool> CapturingMoves = new List<bool>();
        public readonly List<Position> BeforeMoves = new List<Position>();
        public readonly List<ScoreEntry> ScoreHistory = new List<ScoreEntry>();
        private readonly Dictionary<int, DuckAction> ducks = new Dictionary<int, DuckAction>();
        private int duckTurn;
        public readonly Position InitialPosition;
        public int WhiteTurns { get; private set; }
        public int HeroActionPly { get; private set; }
        public int HeroActionTarget { get; private set; }
        public int BonusSkipPly { get; private set; }
        public Position Position { get; private set; }
        public List<Move> Legal { get; private set; }
        public Move? LastMove { get; private set; }
        public string Result { get; private set; }
        public bool Check { get; private set; }
        public int WhitePoints { get; private set; }
        public int BlackPoints { get; private set; }
        public bool Finished { get { return Result != null; } }
        public int DuckTurn { get { return Finished ? 0 : duckTurn; } }
        private bool noMoves;
        public bool Checkmate { get { return duckTurn == 0 && Check && noMoves; } }
        public bool Stalemate { get { return duckTurn == 0 && !Check && noMoves; } }
        public bool Resigned { get; private set; }
        public bool TimedOut { get; private set; }
        public int Winner { get; private set; }
        public bool CheaterWon { get; private set; }
        public bool DeveloperWin { get; private set; }
        public int ResignedSide { get; private set; }

        public void Flag()
        {
            if (Finished) return;
            TimedOut = true;
            int winner = -Position.Side;
            for (int square = 0; square < Position.SquareCount; square++)
            {
                int piece = Position[square];
                if (System.Math.Sign(piece) != winner || Position.PieceKind(piece) == Kind.King) continue;
                Result = Lang.Get("Время истекло.\n") + ColorName(winner) + Lang.Get(" победили.");
                Winner = winner;
                return;
            }
            Result = Lang.Get("Время истекло.\nНичья: король не может поставить мат.");
        }

        public void Resign(int side = 0)
        {
            if (Finished) return;
            Resigned = true;
            int loser = side == 0 ? Position.Side : side;
            ResignedSide = loser;
            Winner = -loser;
            Result = ColorName(loser) + Lang.Get(" сдались.");
        }

        public void WinForTesting()
        {
            if (Finished) return;
            DeveloperWin = true;
            Winner = 1;
            Result = Lang.Get("Победа в режиме разработчика");
        }

        public Game() : this(Position.Start()) { }

        internal Game(Position position, bool computerCheats = false)
        {
            this.computerCheats = computerCheats;
            HeroActionPly = HeroActionTarget = BonusSkipPly = -1;
            InitialPosition = position;
            Position = position;
            heroTargets = null;
            Legal = position.LegalMoves();
            repetitions[position.RepetitionKey(Legal)] = 1;
            Evaluate(1);
        }

        public static string ColorName(int side) { return side == 1 ? Lang.Get("Белые") : Lang.Get("Чёрные"); }

        private bool?[] heroTargets;
        public bool CanTargetHero(int square)
        {
            if (Finished || DuckTurn != 0 || !Position.HeroReady || square < 0 || square >= Position.SquareCount) return false;
            // Rendering the highlighted targets should not re-run the legal jump search on each frame.
            heroTargets ??= new bool?[Position.SquareCount];
            return heroTargets[square] ??= Position.CanTargetHero(square, Legal);
        }

        public bool ActivateHero(int square)
        {
            if (!CanTargetHero(square)) return false;
            HeroActionPly = Moves.Count;
            HeroActionTarget = square;
            if (Position.SpendsHeroTurn) WhiteTurns++;
            SetPosition(Position.ActivateHero(square));
            return true;
        }

        public bool SkipBonus()
        {
            if (Finished || Position.BonusSquare < 0) return false;
            BonusSkipPly = Moves.Count;
            CloseMove(Position.EndBonus(), 1);
            if (DuckTurn == 0) RecordSettledMove();
            return true;
        }

        // Item effects update the current turn without consuming a ply or claiming repetition.
        internal void ChangeField(Position position)
        {
            Position = position;
            heroTargets = null;
            Legal = position.LegalMoves();
            Check = position.InCheck(position.Side);
        }

        public void Play(Move move)
        {
            if (Finished || DuckTurn != 0 || !Legal.Contains(move)) return;
            string notation = Notation(move);
            MovedKinds.Add(Position.PieceKind(Position[move.From]));
            Kind captured = Position.CapturedKind(move);
            CapturingMoves.Add(captured != Kind.None);
            if (captured != Kind.None && Position.Form(move.To)?.Id==8) AddScore(-Position.Side,Position.PieceKind(Position[move.From]),ScoreReason.Capture);
            if (captured != Kind.None) AddScore(Position.Side, captured, ScoreReason.Capture);
            BeforeMoves.Add(Position);
            if (Position.Side == 1 && Position.BonusSquare < 0 && !Position.QuietStep) WhiteTurns++;
            int mover = Position.Side;
            CloseMove(Position.Apply(move), mover);
            LastMove = move;
            if (computerCheats && ChessAi.CheaterThreshold(Position))
            {
                CheaterWon = true;
                Winner = -1;
                Result = Lang.Get("Читер выиграл.\nУ него вдвое меньше фигур.");
            }
            Moves.Add(move);
            History.Add(notation);
            if (DuckTurn == 0) RecordSettledMove();
        }

        private void CloseMove(Position next, int mover)
        {
            if (next.HasDucks && next.Side != mover)
            {
                Position = next;
                Legal = new List<Move>();
                Check = false;
                duckTurn = mover;
            }
            else SetPosition(next);
        }

        public bool TryDuckAction(int from, int to)
        {
            if (DuckTurn == 0) return false;
            var next = from == -1 && to == -1 ? Position : Position.MoveDuck(from, to);
            if (next == null) return false;
            ducks.Add(Moves.Count, new DuckAction(from, to));
            duckTurn = 0;
            SetPosition(next);
            RecordSettledMove();
            return true;
        }

        public bool DuckActionAt(int ply, out DuckAction action) { return ducks.TryGetValue(ply, out action); }

        private void RecordSettledMove()
        {
            if (Checkmate && !CheaterWon)
            {
                AddScore(-Position.Side, Kind.King, ScoreReason.Mate);
                for (int square = 0; square < Position.SquareCount; square++)
                {
                    Kind remaining = Position.PieceKind(Position[square]);
                    if (remaining != Kind.King && System.Math.Sign(Position[square]) == Position.Side)
                        AddScore(-Position.Side, remaining, ScoreReason.Remaining);
                }
            }
            if (History.Count > 0 && Check) History[History.Count - 1] += Checkmate ? "#" : "+";
        }

        private void SetPosition(Position position)
        {
            Position = position;
            heroTargets = null;
            Legal = position.LegalMoves();
            string key = position.RepetitionKey(Legal);
            int count = Count(key) + 1;
            repetitions[key] = count;
            Evaluate(count);
        }

        private void AddScore(int side, Kind piece, ScoreReason reason)
        {
            var entry = new ScoreEntry(side, piece, reason);
            ScoreHistory.Add(entry);
            if (side == 1) WhitePoints += entry.Points;
            else BlackPoints += entry.Points;
        }

        public static int PiecePoints(Kind kind)
        {
            switch (kind)
            {
                case Kind.Pawn: return 50;
                case Kind.Knight:
                case Kind.Bishop: return 150;
                case Kind.Rook: return 250;
                case Kind.Queen: return 450;
                case Kind.King:
                case Kind.DecoyKing: return 1000;
                default: return 0;
            }
        }

        private void Evaluate(int count)
        {
            Check = Position.InCheck(Position.Side);
            noMoves = Legal.Count == 0 && !Position.CanRescueWithLeap(Legal);
            if (Position.BonusSquare >= 0) return;
            if (noMoves)
            {
                if (Check) Winner = -Position.Side;
                Result = Check ? Lang.Get("Мат. ") + ColorName(-Position.Side) + Lang.Get(" победили.") : Lang.Get("Ничья. Пат.");
            }
            else if (Position.InsufficientMaterial())
                Result = Lang.Get("Ничья. Недостаточно материала.");
            else if (count >= 5)
                Result = Lang.Get("Ничья. Пятикратное повторение.");
            else if (Position.QuietPly >= 150)
                Result = Lang.Get("Ничья. Правило 75 ходов.");
        }

        private int Count(string key)
        {
            int count;
            return repetitions.TryGetValue(key, out count) ? count : 0;
        }

        private static string DrawReason(Position position, int repetitions)
        {
            if (repetitions >= 3) return Lang.Get("Ничья. Троекратное повторение.");
            if (position.QuietPly >= 100) return Lang.Get("Ничья. Правило 50 ходов.");
            return null;
        }

        public string CurrentClaim()
        {
            return Finished || DuckTurn != 0 ? null : DrawReason(Position, Count(Position.RepetitionKey(Legal)));
        }

        public string MoveClaim(Move move)
        {
            Position next = Position.Apply(move);
            return DrawReason(next, Count(next.RepetitionKey(next.LegalMoves())) + 1);
        }

        public List<Move> ClaimMoves()
        {
            if (Finished || (Position.QuietPly < 99 && !repetitions.Values.Any(count => count >= 2)))
                return new List<Move>();
            return Legal.FindAll(move => MoveClaim(move) != null);
        }

        public void Claim(Move? intended = null)
        {
            if (Finished) return;
            if (!intended.HasValue) Result = CurrentClaim();
            else if (Legal.Contains(intended.Value)) Result = MoveClaim(intended.Value);
        }

        public void AgreeDraw()
        {
            if (!Finished) Result = Lang.Get("Ничья по соглашению.");
        }

        private string Notation(Move move)
        {
            if (move.Special == Special.CastleShort) return "O-O";
            if (move.Special == Special.CastleLong) return "O-O-O";
            Kind kind = Position.PieceKind(Position[move.From]);
            const string letters = "  NBRQKK";
            bool capture = Position.IsCapture(move);
            string name = Position.Name(move.From, Position.Size);
            string prefix = kind == Kind.Pawn ? (capture ? name.Substring(0, 1) : "") : letters[(int)kind].ToString();
            if (kind != Kind.Pawn)
            {
                var alternatives = Legal.FindAll(other => other.From != move.From && other.To == move.To
                    && Position[other.From] == Position[move.From]);
                if (alternatives.Count > 0)
                {
                    if (!alternatives.Exists(other => other.From % Position.Size == move.From % Position.Size)) prefix += name[0];
                    else if (!alternatives.Exists(other => other.From / Position.Size == move.From / Position.Size)) prefix += name.Substring(1);
                    else prefix += name;
                }
            }
            string promotion = move.Promotion == Kind.None ? "" : "=" + letters[(int)move.Promotion];
            return prefix + (capture ? "x" : "") + Position.Name(move.To, Position.Size) + promotion;
        }
    }

    internal struct DuckAction
    {
        public readonly int From, To;
        public DuckAction(int from, int to) { From = from; To = to; }
    }
}
