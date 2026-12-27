using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace ClassicChess
{
    internal enum RoundOutcome { None, Win, Stalemate, Loss }

    internal sealed class RoundScore
    {
        public readonly ScoreReason Reason;
        public readonly Kind Piece;
        public readonly bool IsLoss;
        public readonly int Count;
        public readonly decimal Points;

        public RoundScore(ScoreEntry entry, int count, decimal factor = 1, int adjustment = 0)
        {
            Reason = entry.Reason;
            Piece = entry.Piece;
            IsLoss = entry.Side == -1;
            Count = count;
            Points = Math.Max(0, entry.Points / 2m + adjustment) * count * (IsLoss ? -1 : 1) * factor;
        }

        public RoundScore(Kind piece, int moves, int multiplier)
        {
            Reason = ScoreReason.Shop; Piece = piece; Count = moves; Points = 15 * moves * multiplier;
        }

        public RoundScore(Kind piece, decimal points, string shopLabel)
        { Reason = ScoreReason.Shop; Piece = piece; Count = 1; Points = points; IsLoss = points < 0; ShopLabel = shopLabel; }

        public RoundScore(ScoreReason reason, int count, decimal points, Kind piece = Kind.None)
        { Reason = reason; Count = count; Points = points; Piece = piece; IsLoss = points < 0; }

        public readonly string ShopLabel;
    }

    internal sealed partial class RogueRun
    {
        public const int MaxLives = 3;
        public const int ShopRefreshCost = 2;
        public const int PointsPerUnusedMove = 50, NearIdealPoints = 1000, IdealTolerance = 1;
        private sealed class Layout
        {
            public readonly int Target;
            private readonly int[] board = new int[64];

            public Layout(string entry)
            {
                Target = entry[0] - '0';
                int rank = 7, file = 0;
                foreach (char token in entry.Substring(2))
                {
                    if (token == '/') { rank--; file = 0; }
                    else if (char.IsDigit(token)) file += token - '0';
                    else
                    {
                        int kind = " pnbrqk".IndexOf(char.ToLowerInvariant(token));
                        board[rank * 8 + file++] = char.IsUpper(token) ? kind : -kind;
                    }
                }
            }

            public Position Position(bool mirror, int size)
            {
                int[] copy = (int[])board.Clone();
                if (mirror)
                    for (int rank = 0; rank < 8; rank++) Array.Reverse(copy, rank * 8, 8);
                if (size != ClassicChess.Position.ClassicSize)
                {
                    var expanded = new int[ClassicChess.Position.SquareCountFor(size)];
                    for (int rank = 0; rank < 8; rank++)
                        Array.Copy(copy, rank * 8, expanded, (rank + 1) * size + (size - 8) / 2, 8);
                    copy = expanded;
                }
                return new Position(copy, 1, Castling.None, -1, 0);
            }
        }

        private static readonly Layout[] Layouts = LoadLayouts();
        private static readonly string[] PieceNames = { "", "Пешка", "Конь", "Слон", "Ладья", "Ферзь", "Король", "Король-двойник" };
        public readonly int Seed, BoardSize;
        public readonly Guid Id;
        public readonly bool HistoryIncomplete;
        public readonly PermanentUpgrade Upgrades;
        public readonly HeroPath Hero;
        public bool LegacyHero { get; private set; }
        public readonly int HeroLevel, BossStartRound;
        public readonly int Difficulty;
        public readonly RogueAi Opponent;
        public readonly bool DeveloperLoadout;
        private readonly List<Kind> enemyReserves;
        public IList<Kind> EnemyReserves { get { return enemyReserves.AsReadOnly(); } }
        public decimal ScoreMultiplier { get { return RogueDifficulty.TotalMultiplier(Difficulty, Opponent) * MutatorMultiplier; } }
        public int Round { get; private set; }
        public int VisitPrice => HasPermanent(PermanentUpgrade.TravelDiscount) ? 5 : 10;
        public int VisitLimit => HasPermanent(PermanentUpgrade.VisitMore) ? 3 : HasPermanent(PermanentUpgrade.Visit) ? 2 : 1;
        public int RefreshPrice => DeveloperMode || Equipment.ShopRefreshes == 0 && HasPermanent(PermanentUpgrade.ShopRoll) ? 0 : ShopRefreshCost;
        public int DraftRolls => HasPermanent(PermanentUpgrade.DraftRollMax) ? 5 : HasPermanent(PermanentUpgrade.DraftRollMore) ? 3 : HasPermanent(PermanentUpgrade.DraftRoll) ? 1 : 0;
        internal bool RerollDraft(Func<bool> save)
        {
            if (!DraftRoute || Round != 1 || RollsLeft<=0 || InShop || Game.Moves.Count != 0 ||
                Game.HeroActionPly >= 0 || Outcome != RoundOutcome.None) return false;
            var original = Draft;
            int lives=LivesBeforeRound, rolls=DraftRollsUsed;
            SetChallenges(rolls+1);
            if(SharedChallenges) LivesBeforeRound=HasMutator(RunMutator.OneLife) ? 1 : MaxLives;
            Draft = new ArmyDraft(unchecked(Seed + DraftRollsUsed * 104729), Upgrades);
            SetRound();
            if (save()) return true;
            SetChallenges(rolls);
            LivesBeforeRound=lives;
            Draft = original;
            SetRound();
            return false;
        }
        public ArmyDraft Draft { get; private set; }
        public bool DraftRoute => Draft != null;
        internal bool GraduatedDifficulty { get; }
        public int ShopVisits { get; private set; }
        public int VisitsAvailable => IsBoss && WonRound ? VisitLimit : Math.Max(0, VisitLimit - ShopVisits);
        public bool CanVisitShop => DraftRoute && Outcome != RoundOutcome.None && !Finished &&
            VisitsAvailable > 0 && TotalCoins >= VisitPrice;
        public int Room => DraftRoute ? Round : BattleRoom - (InShop && UpcomingBossNumber == 0 ? 1 : 0);
        private int BattleRoom { get { return DraftRoute ? Round : RoomForBattle(Round, LegacyEncounter); } }
        private static int RoomForBattle(int round, bool legacy)
        { return legacy || round < 9 ? round + (round - 1) / 4 : round == 9 ? 10 : round + 1 + (round - 10) / 4; }
        public bool LegacyEncounter { get; private set; }
        private int UpcomingBossNumber => DraftRoute && Round > LegacyThrough
            ? IsBossLevel(Round) ? Round / BossInterval : 0
            : !LegacyEncounter && IsLegacyBossRound(Round, BossStartRound) ? (Round - 9) / 8 + 1 : 0;
        public int BossNumber { get { return InShop ? 0 : UpcomingBossNumber; } }
        public bool BossShop { get { return InShop && UpcomingBossNumber > 0; } }
        public bool ShopBeforeNextRound { get { return !DraftRoute && (ShopPrecedes(Round + 1) || Difficulty > 0 && IsLegacyBossRound(Round + 1, BossStartRound)); } }
        public bool IsBoss { get { return BossNumber > 0; } }
        public int Threat { get { return LegacyEncounter ? 0 : (BattleRoom - 1) / 5; } }
        public int LossFee { get { return IsBoss ? 25 : Math.Min(8, Math.Max(0, Threat - 1)) * 5; } }
        public bool InShop { get; private set; }
        public ShopItem Purchased { get; private set; }
        public RogueShop Shop { get; private set; }
        public RogueEquipment Equipment { get; private set; }
        private RogueEncounter encounter;
        private int reservePawn, forgedSquare;
        private Kind forgedFrom, forgedTo;
        public decimal PreviousPoints { get; private set; }
        public int PreviousMoves { get; private set; }
        public int Wins { get; private set; }
        public int PreviousBossMoves { get; private set; }
        internal bool LegacyEnemyRoom { get; private set; }
        public int BossWins { get; private set; }
        public bool UsesPreviousMoveBudget { get; private set; }
        public bool UsesPreviousRoundRules { get; private set; }
        public bool UsesPreviousFormation { get; private set; }
        public int Coins { get; private set; }
        private bool developerMode;
        public bool UsedDeveloperMode { get; private set; }
        public bool DeveloperMode
        {
            get { return developerMode; }
            set { developerMode = value; UsedDeveloperMode |= value; }
        }
        public int TutorialLesson { get; set; }
        public RoundOutcome LastOutcome { get; private set; }
        public int LastReward { get; private set; }
        public int LivesBeforeRound { get; private set; }
        public bool StalemateBeforeRound { get; private set; }
        public int PreviousStalemates { get; private set; }
        public int PreviousLosses { get; private set; }
        private int baseMoveLimit;
        private Position idealPosition;
        private int idealMoves;
        public int MoveLimit { get { return Math.Max(1,baseMoveLimit + CrownMoves() + MarchTime() + (RagnarCapture ? 2 : 0) + BazaarMoves() + (ModernShop ? ShopExtraMoves() : BountyEarned() ? 1 : 0)); } }
        public int ExpectedMoves { get; private set; }
        public Game Game { get; private set; }
        public int Played { get { return Game.WhiteTurns; } }
        public int Remaining { get { return Math.Max(0, MoveLimit - Played); } }
        public decimal RoundPoints { get { return RoundScores().Sum(entry => entry.Points); } }
        public decimal Points { get { return (PreviousPoints + RoundPoints) * ScoreMultiplier; } }
        public decimal TotalPoints { get { return Outcome == RoundOutcome.None ? PreviousPoints * ScoreMultiplier : Points; } }
        internal int SavingsIncome => HasPermanent(PermanentUpgrade.Savings) && Outcome != RoundOutcome.None ? Math.Clamp(Coins / 20,0,NewCourt && GraduatedDifficulty ? 8 : MaxCoins) : 0;
        internal const int MaxCoins = 1000000;
        public int RoundReward { get { return Math.Clamp(CrownCoins() + SavingsIncome + BazaarCoins() + MutatorReward((ModernShop ? TieredCoins() : Reward(Outcome) + (Outcome == RoundOutcome.Win ?
            (IsBoss ? 15 : 0) + (Has(ShopItem.Dividend) ? 12 : 0) + (HasPermanent(PermanentUpgrade.Coin) ? 1 : 0) +
            (HasPermanent(PermanentUpgrade.CoinMore) ? 2 : 0) +
            (IsBoss && HasPermanent(PermanentUpgrade.BossBounty) ? 1 : 0) : 0)) + StrategyCoins()), -Coins,MaxCoins-Coins); } }
        public int TotalCoins { get { return Coins + RoundReward; } }
        public bool OutOfMoves { get { return !UsesPreviousRoundRules && !Game.DeveloperWin && Remaining == 0; } }
        public bool WonRound { get { return Game.DeveloperWin || !OutOfMoves && Game.Checkmate && Game.Position.Side == -1; } }
        public int IdealMoves
        {
            get
            {
                if (idealPosition != Game.InitialPosition)
                {
                    idealMoves = RogueMateSearch.Estimate(Game.InitialPosition, ExpectedMoves);
                    idealPosition = Game.InitialPosition;
                }
                return idealMoves;
            }
        }
        public bool NearIdealVictory { get { return !UsesPreviousRoundRules && !Game.DeveloperWin &&
            WonRound && Played <= IdealMoves + IdealTolerance; } }
        public RoundOutcome Outcome { get { return InShop || PendingStrategy || PendingForge || PendingCouncil ? RoundOutcome.None : OutOfMoves ? RoundOutcome.Loss :
            WonRound ? RoundOutcome.Win : Game.Stalemate ? RoundOutcome.Stalemate
            : Game.Finished || (Remaining == 0 && Game.Position.BonusSquare < 0) ? RoundOutcome.Loss : RoundOutcome.None; } }
        public int Lives
        {
            get
            {
                bool heart;
                if (ModernShop) return ResolveHealth(out heart);
                return LivesBeforeRound - (!DeveloperMode && (Outcome == RoundOutcome.Loss ||
                    (Outcome == RoundOutcome.Stalemate && StalemateBeforeRound)) ? 1 : 0);
            }
        }
        public bool PendingStalemate
        {
            get { return Outcome == RoundOutcome.None ? StalemateBeforeRound : Outcome == RoundOutcome.Stalemate && !StalemateBeforeRound; }
        }
        public bool Finished { get { return Lives == 0; } }
        public RogueStats Results
        {
            get { return new RogueStats(Round - (Outcome == RoundOutcome.None ? 1 : 0), Wins + (Outcome == RoundOutcome.Win ? 1 : 0),
                PreviousStalemates + (Outcome == RoundOutcome.Stalemate ? 1 : 0),
                PreviousLosses + (Outcome == RoundOutcome.Loss ? 1 : 0), TotalPoints, TotalCoins); }
        }
        public bool ComputerTurn { get { return !InShop && !PendingStrategy && !PendingForge && !PendingCouncil && Outcome == RoundOutcome.None &&
            (Game.DuckTurn != 0 ? Game.DuckTurn == -1 : Game.Position.Side == -1); } }

        public IEnumerable<RoundScore> RoundScores()
        {
            if (InShop || PendingStrategy || PendingForge || PendingCouncil) yield break;
            if (DraftRoute && Hero != HeroPath.None && Outcome == RoundOutcome.Win)
            {
                bool earned = Hero switch
                {
                    HeroPath.Defense => LegacyHero ? BattleLog.Losses.Length == 0 :
                        !Game.ScoreHistory.Any(entry => entry.Side == -1 && entry.Reason == ScoreReason.Capture),
                    HeroPath.Attack => BattleLog.Captures.Any(move => move.Figure == Game.InitialPosition.KingSquare(1)),
                    HeroPath.Support => Game.BeforeMoves.Any(p => p.BonusSquare >= 0),
                    HeroPath.Marshal => Game.Position.HasPawnGuard,
                    _ => false
                };
                if (earned) yield return new RoundScore(Kind.King, 30 * HeroLevel, Heroism.Ability(Hero));
            }
            if (Tier(ShopItem.DoubleStake) != 4 || Outcome != RoundOutcome.Loss)
            {
                foreach (var bonus in CourtScores()) yield return bonus;
                foreach (var bonus in MarchScores()) yield return bonus;
                foreach (var bonus in BazaarBonuses())
                    if (bonus.Points!=0) yield return new RoundScore(bonus.Ware.Icon,bonus.Points,bonus.Ware.Name);
                if (HasPermanent(PermanentUpgrade.Resonance) && gambits.Count>0 && usedDice.Count>0)
                    yield return ShopScore(Kind.Knight,75,"Резонанс");
            }
            foreach (var score in StrategyScores()) yield return score;
            if (ModernShop)
            {
                foreach (var score in TieredScores()) yield return score;
                yield break;
            }
            foreach (var score in BaseScores(true)) yield return score;
            if (Has(ShopItem.Crest))
            {
                int moves = Equipment.Crest < 0 ? Game.MovedKinds.Where((kind, index) => Game.BeforeMoves[index].Side == 1 && kind == Shop.Featured).Count()
                    : FigureMoves(Equipment.Crest, false);
                if (moves > 0) yield return new RoundScore(Equipment.Crest < 0 ? Shop.Featured : Position.PieceKind(encounter.Position[Equipment.Crest]),
                    moves, Has(ShopItem.DoubleStake) ? 2 : 1);
            }
            if (Has(ShopItem.Bounty)) yield return new RoundScore(Kind.Knight, -25, Lang.Get("Награда"));
            if (Has(ShopItem.Sprint)) yield return new RoundScore(Kind.Bishop, -40, Lang.Get("Форсаж"));
            if (Has(ShopItem.Finisher) && WonRound && Remaining > 0)
                yield return new RoundScore(Kind.King, Remaining * (Has(ShopItem.DoubleStake) ? 50 : 25), Lang.Get("Точный мат"));
        }

        private int CaptureAdjustment(int side)
        {
            return side == 1 ? (HasPermanent(PermanentUpgrade.Capture) ? 5 : 0) + (HasPermanent(PermanentUpgrade.CaptureMore) ? 5 : 0) +
                (HasMutator(RunMutator.CaptureBonus) ? 30 : 0) - (HasRival(Rival.Armor) ? 15 : 0) + (!LegacyHero && Hero == HeroPath.Attack && HeroLevel >= 2 ? 10 : 0)
                : LossFee - (HasPermanent(PermanentUpgrade.Guard) ? 5 : 0) - (HasPermanent(PermanentUpgrade.GuardMore) ? 5 : 0) +
                (HasMutator(RunMutator.CostlyLoss) ? 25 : 0) + (HasRival(Rival.Mourning) ? 20 : 0) - (!LegacyHero && Hero == HeroPath.Defense && HeroLevel >= 2 ? 10 : 0);
        }

        private decimal CaptureValue(Kind piece, int side)
        { return Math.Max(0, Game.PiecePoints(piece) / 2m + CaptureAdjustment(side)); }

        private IEnumerable<RoundScore> BaseScores(bool legacy)
        {
            bool outOfMoves = OutOfMoves;
            int shield = legacy ? -1 : Tier(ShopItem.Shield);
            foreach (var group in Game.ScoreHistory.Where(entry => entry.Reason == ScoreReason.Remaining
                ? entry.Side == 1 && !outOfMoves : entry.Reason != ScoreReason.Mate || entry.Side != 1 || !outOfMoves)
                .GroupBy(entry => new { entry.Side, entry.Reason, entry.Piece }))
            {
                if (shield >= 0 && group.Key.Side == -1 && group.Key.Reason == ScoreReason.Capture) continue;
                decimal factor = !legacy ? 1 : group.Key.Side == 1 ? (Has(ShopItem.DoubleStake) ? 2 : 1) : (Has(ShopItem.Shield) ? .5m : 1);
                if (legacy && group.Key.Side == 1 && group.Key.Reason == ScoreReason.Capture && Has(ShopItem.CaptureSeal)) factor *= 1.5m;
                int adjust = group.Key.Reason == ScoreReason.Capture ? CaptureAdjustment(group.Key.Side) : 0;
                yield return new RoundScore(group.First(), group.Count(), factor, adjust);
            }
            if (shield >= 0)
                foreach (var score in ShieldedLosses(shield)) yield return score;
            if (!UsesPreviousRoundRules && !Game.DeveloperWin && Outcome != RoundOutcome.None)
            {
                int remaining = Remaining;
                int factor = legacy && Has(ShopItem.DoubleStake) ? 2 : 1;
                if (remaining > 0)
                    yield return new RoundScore(ScoreReason.UnusedMoves, remaining, (decimal)remaining * PointsPerUnusedMove * factor);
                if (NearIdealVictory)
                    yield return new RoundScore(ScoreReason.NearIdeal, 1, NearIdealPoints * factor);
            }
        }

        private bool BountyEarned() { return Has(ShopItem.Bounty) && FigureMoves(Equipment.Bounty, true) > 0; }

        private int FigureMoves(int square, bool capturesOnly)
        {
            int count = 0;
            for (int i = 0; square >= 0 && i < Game.Moves.Count; i++)
            {
                Move move = Game.Moves[i];
                int side = Game.BeforeMoves[i].Side;
                if (side == 1 && move.From == square && (!capturesOnly || Game.CapturingMoves[i])) count++;
                square = RogueEncounter.Follow(square, move, Game.BeforeMoves[i]);
            }
            return count;
        }

        public RogueMark[] PieceMarks(int plies)
        {
            var marks = new RogueMark[Position.SquareCountFor(BoardSize)];
            foreach (var mark in encounter.Marks)
            {
                int square = FollowPiece(mark.Key, 0, plies);
                if (square >= 0) marks[square] = mark.Value;
            }
            return marks;
        }

        public int FollowPiece(int square, int fromPly, int toPly)
        {
            for (int i = fromPly; square >= 0 && i < toPly; i++)
                square = RogueEncounter.Follow(square, Game.Moves[i], Game.BeforeMoves[i]);
            return square;
        }

        public IEnumerable<string> PieceEffects(int square)
        {
            var position = Game.Position;
            if (square < 0 || square >= position.SquareCount || position[square] == 0) yield break;
            int plies = Game.Moves.Count;
            Kind kind = Position.PieceKind(position[square]);
            if(position.Form(square) is Temper form) yield return Lang.Get(Temper.Lore[form.Id]);
            if(position.Form(square)?.Passenger is Kind guest && guest!=Kind.None)yield return Lang.Get("Гарнизон")+" · "+PieceName(guest);
            var mark = PieceMarks(plies)[square];
            if (mark == RogueMark.Boss) yield return Lang.Get("Чёрный маршал. Потеря вашей фигуры стоит ещё 25 очков.");
            if (kind == Kind.DecoyKing) yield return Lang.Get("Этого короля можно взять. Мат нужно поставить маршалу.");
            else if (mark == RogueMark.Elite) yield return Lang.Get("Элитное подкрепление по контракту.");
            else if (mark == RogueMark.Enemy) yield return Lang.Get("Резервная фигура противника.");
            if (FollowPiece(reservePawn, 0, plies) == square)
                yield return Progression.Tree.First(node => node.Id == PermanentUpgrade.Pawn).Effect;
            else
            {
                var recruit = strategicRecruits.FirstOrDefault(entry => FollowPiece(entry.Key, 0, plies) == square);
                if (recruit.Value != null) yield return recruit.Value.Name + " · " + recruit.Value.Detail;
                else if (encounter.Recruits.Any(start => FollowPiece(start, 0, plies) == square))
                    yield return Lang.Get("Наёмник возвращается в каждом следующем бою забега.");
            }
            if (FollowPiece(forgedSquare, 0, plies) == square)
                yield return Lang.Format("Кузница: {0} -> {1} на этот бой.", PieceName(forgedFrom), PieceName(forgedTo));
            if (ModernShop && position[square] > 0)
            {
                if (Tier(ShopItem.Crest) >= 3 || Tier(ShopItem.Crest) >= 0 && FollowPiece(Equipment.Crest, 0, plies) == square)
                    yield return ItemSummary(ShopItem.Crest);
                if (Tier(ShopItem.Bounty) >= 0 && FollowPiece(Equipment.Bounty, 0, plies) == square)
                    yield return ItemSummary(ShopItem.Bounty);
                if (forgedFigures.Any(start => FollowPiece(start, 0, plies) == square))
                    yield return ItemSummary(ShopItem.Reinforce);
                if (Has(ShopItem.CaptureSeal)) yield return ItemSummary(ShopItem.CaptureSeal);
                if (Has(ShopItem.Shield)) yield return ItemSummary(ShopItem.Shield);
                foreach (var recruit in deployedRecruits)
                    if (FollowPiece(recruit.Key, 0, plies) == square && ShopTiers.RecruitPoints[(int)recruit.Value] > 0 &&
                        (recruit.Value != ShopRarity.Uncommon || Game.InitialPosition[recruit.Key] == (int)Kind.Pawn))
                        yield return Lang.Format("Первое взятие бойца в каждом бою даёт +{0} очков.", ShopTiers.RecruitPoints[(int)recruit.Value]);
            }
            if (!ModernShop && position[square] > 0 && Has(ShopItem.Crest) && (Equipment.Crest < 0
                ? kind == Shop.Featured : FollowPiece(Equipment.Crest, 0, plies) == square))
                yield return Lang.Format("Личный герб: +{0} очков за ход этой фигурой.", Has(ShopItem.DoubleStake) ? 30 : 15);
            if (!ModernShop && Has(ShopItem.Bounty) && FollowPiece(Equipment.Bounty, 0, plies) == square)
                yield return BountyEarned() ? Lang.Get("Награда за взятие уже вернула один ход.") :
                    Lang.Get("Первое взятие этой фигурой вернёт один ход.");
            if (!ModernShop && position[square] > 0 && Has(ShopItem.CaptureSeal))
                yield return Lang.Get("Печать взятия: +50% очков за взятия.");
            if (!ModernShop && position[square] > 0 && Has(ShopItem.Shield))
                yield return Lang.Get("Оберег: вдвое меньше штрафа за потерю фигуры.");
            if (position[square] > 0 && kind == Kind.King && Hero != HeroPath.None)
            {
                yield return Heroism.Ability(Hero) + " · " + (position.HeroReady ? Lang.Get("Доступно") : Lang.Get("Потрачено"));
                for (int level = 1; level <= HeroLevel; level++) yield return Heroism.Effect(Hero, level, LegacyHero, NewCourt && GraduatedDifficulty);
                if (position.MountedKing) yield return Lang.Get("Король может прыгать как конь.");
                if (DraftRoute) yield return Heroism.Specialty(Hero);
            }
            if (position[square] == (int)Kind.Pawn && position.Form(square) == null && Hero == HeroPath.Marshal && HeroLevel >= 2)
                yield return Lang.Get("Пешка может шагнуть вбок без взятия.");
            if (position.ProtectedByHero(square))
                yield return Lang.Get("Под щитом до конца хода чёрных.");
            if (position.BonusSquare == square)
                yield return Lang.Get(position.BonusCanCapture ? "Дополнительный ход со взятием или без него." : "Доступен дополнительный ход без взятия.");
            else if (position.OrderedMove && position.HeroTarget == square)
                yield return Lang.Get(Hero == HeroPath.Marshal ? "Прыгните отмеченной фигурой как конём." : "Ходите отмеченной фигурой дважды подряд.");
            else if (Hero == HeroPath.Support && position.HeroTarget == square)
                yield return Lang.Get("После обычного хода доступен дополнительный ход без взятия.");
        }

        public static string PieceName(Kind kind)
        {
            return Lang.Get(PieceNames[(int)kind]);
        }

        public RogueRun(int seed, int round = 1, decimal previousPoints = 0, int previousMoves = 0,
            int wins = 0, int coins = 0, RoundOutcome lastOutcome = RoundOutcome.None,
            int lives = MaxLives, bool pendingStalemate = false, int previousStalemates = 0, int previousLosses = 0,
            Guid id = default(Guid), bool historyIncomplete = false, bool inShop = false, ShopItem purchased = ShopItem.None,
            bool legacyEncounter = false, RogueEquipment equipment = null, int lastReward = int.MinValue, PermanentUpgrade upgrades = 0,
            HeroPath hero = HeroPath.None, int heroLevel = 0, int bossStartRound = 0,
            int difficulty = 0, RogueAi opponent = RogueAi.Automatic, IEnumerable<Kind> reserves = null,
            int previousBossMoves = 0, int bossWins = 0, bool usesPreviousMoveBudget = false, bool developerLoadout = false,
            bool usesPreviousRoundRules = false, bool usesPreviousShopRules = false, bool usesPreviousFormation = false,
            int tutorialLesson = 0, bool usedDeveloperMode = false, int boardSize = Position.ClassicSize,
            int strategyStartRound = 0, RogueStrategy[] selectedStrategies = null, RunMutator mutators = RunMutator.None,
            bool previousMutatorRules = false, bool usesProfileUnlocks = false, bool forgeVisited = false,
            int forgeRanks = ForgeTraining.Legacy, int? forgeStartRanks = null, string forgeData=null, bool legacyEnemyRoom=false,
            bool draftRoute = false, int shopVisits = 0, string councilData = null, bool oldDraft = false,
            bool replayForgeForms = false, bool legacyHero = false, bool graduatedDifficulty = false, bool legacyPromotion = false, bool newCourt = true,
            bool sharedChallenges = true, int draftRollsUsed = 0, string crownData = null, bool enableCrown = false)
        {
            Seed = seed;
            LegacyHero = legacyHero;
            Draft = draftRoute ? new ArmyDraft(seed, upgrades, oldDraft) : null;
            ShopVisits = shopVisits;
            BoardSize = boardSize;
            Id = id == Guid.Empty ? Guid.NewGuid() : id;
            HistoryIncomplete = historyIncomplete;
            Upgrades = upgrades;
            if (draftRoute) ArmyLimit = ArmyDraft.StartingLimit(upgrades);
            Difficulty = difficulty;
            GraduatedDifficulty = graduatedDifficulty && DraftRoute;
            FieldPromotion = DraftRoute && !legacyPromotion;
            NewCourt = newCourt;
            SharedChallenges = NewCourt && GraduatedDifficulty && sharedChallenges;
            Rivals = NewCourt && GraduatedDifficulty && !SharedChallenges ? RivalRule.Draw(seed,difficulty,mutators) : [];
            if (draftRollsUsed < 0 || draftRollsUsed > DraftRolls) throw new FormatException();
            MandatoryRules = GraduatedDifficulty && !NewCourt ? RogueDifficulty.RequiredRules(Difficulty) : RunMutator.None;
            ChosenMutators = mutators & ~MandatoryRules;
            if (!RunMutatorRule.Valid(mutators, difficulty)) throw new ArgumentOutOfRangeException("mutators");
            SetChallenges(draftRollsUsed);
            PreviousMutatorRules = previousMutatorRules;
            MutatorMultiplier = RunMutatorRule.Multiplier(ChosenMutators, previousMutatorRules);
            DeveloperLoadout = developerLoadout;
            UsedDeveloperMode = developerLoadout || usedDeveloperMode;
            TutorialLesson = tutorialLesson;
            Opponent = difficulty > 0 && opponent == RogueAi.Automatic ? RogueAi.Beginner : opponent;
            enemyReserves = reserves == null ? new List<Kind>() : new List<Kind>(reserves);
            HeroLevel = draftRoute && !HasPermanent(PermanentUpgrade.Heroism) ? 0 : Math.Min(heroLevel, developerLoadout || draftRoute ? Heroism.MaxLevel : RogueDifficulty.HeroCap(difficulty));
            Hero = HeroLevel == 0 ? HeroPath.None : hero;
            BossStartRound = bossStartRound;
            Round = round;
            if(crownData!=null) court=CourtState.Read(crownData,round,Hero);
            else if(enableCrown) { StartCourt(); if(CrownActive) march=new(); }
            PreviousPoints = previousPoints;
            PreviousMoves = previousMoves;
            Wins = wins;
            PreviousBossMoves = previousBossMoves;
            BossWins = bossWins;
            LegacyEnemyRoom = legacyEnemyRoom;
            UsesPreviousMoveBudget = usesPreviousMoveBudget;
            UsesPreviousRoundRules = usesPreviousRoundRules || usesPreviousMoveBudget;
            UsesPreviousShopRules = usesPreviousShopRules || UsesPreviousRoundRules;
            UsesPreviousFormation = usesPreviousFormation || UsesPreviousShopRules;
            Coins = coins;
            LastOutcome = lastOutcome;
            LastReward = lastReward == int.MinValue ? Reward(lastOutcome) : lastReward;
            LivesBeforeRound = HasMutator(RunMutator.OneLife) ? Math.Min(lives, 1) : lives;
            StalemateBeforeRound = pendingStalemate;
            PreviousStalemates = previousStalemates;
            PreviousLosses = previousLosses;
            InShop = inShop;
            Purchased = purchased;
            LegacyEncounter = legacyEncounter;
            Equipment = equipment ?? new RogueEquipment();
            while (Equipment.RecruitTiers.Count < Equipment.Recruits.Count) Equipment.RecruitTiers.Add(ShopRarity.Common);
            UsesProfileUnlocks = usesProfileUnlocks;
            ReadForgeData(forgeData);
            if (!replayForgeForms) LimitTemperedRoster();
            if (DraftRoute)
            {
                ReadCouncilData(councilData, oldDraft);
                // Honour the permanent roster from an older save even when its rooks became heavier.
                if (oldDraft || councilData?.Split(':').Length == 5)
                {
                    ArmyLimit = Math.Max(ArmyLimit, CouncilRoster().Sum(piece => piece.Cost));
                    if (ArmyLimit > 15) Upgrades |= PermanentUpgrade.ArmyLimit;
                }
            }
            ForgeVisited = forgeVisited;
            ForgeRanks = forgeRanks;
            ForgeStartRanks = forgeStartRanks ?? forgeRanks;
            StrategyStartRound = DraftRoute || usesProfileUnlocks
                ? Progression.StrategyCap(upgrades).HasValue ? (DraftRoute ? 2 : 1) : 0
                : strategyStartRound;
            if (selectedStrategies != null) Array.Copy(selectedStrategies, strategies, strategies.Length);
            SetRound();
        }

        public static string OutcomeLabel(RoundOutcome outcome)
        {
            return outcome == RoundOutcome.Win ? Lang.Get("Победа") : outcome == RoundOutcome.Stalemate ? Lang.Get("Пат") : Lang.Get("Поражение");
        }

        public void Advance(bool visitShop = false)
        {
            if (visitShop && !CanVisitShop) return;
            RoundOutcome outcome = Outcome;
            if (outcome == RoundOutcome.None || Finished) return;
            int reward = RoundReward;
            bool heart = ExtraHeart;
            LivesBeforeRound = Lives;
            StalemateBeforeRound = PendingStalemate;
            Equipment.ExtraHeart = heart;
            PreviousPoints += RoundPoints;
            SettleCourt();
            if (IsBoss && enemyReserves.Count < RogueDifficulty.MaxEnemies - 1)
            {
                if (Difficulty == 2) enemyReserves.Add(Kind.Pawn);
                else if (Difficulty >= 3 && outcome == RoundOutcome.Win)
                    enemyReserves.Add(RogueDifficulty.RollReserve(Difficulty, Seed, BossNumber, enemyReserves));
            }
            if (outcome == RoundOutcome.Win)
            {
                int moves = Game.DeveloperWin ? ExpectedMoves : Played;
                PreviousMoves += moves;
                Wins++;
                if (IsBoss)
                {
                    PreviousBossMoves += moves;
                    BossWins++;
                    if (DraftRoute) ShopVisits = 0;
                }
            }
            else if (outcome == RoundOutcome.Stalemate) PreviousStalemates++;
            else PreviousLosses++;
            Coins += reward;
            LastReward = reward;
            LastOutcome = outcome;
            int lastRoom = Room;
            KeepProgress();
            EndMarketRound();
            StartCourt();
            EndMarch(outcome==RoundOutcome.Win);
            LegacyEnemyRoom = false;
            LegacyHero = false;
            Round++;
            CouncilVisited = CouncilAttempted = DemotionAttempted = false;
            formationHistory.Clear();
            ForgeVisited = false;
            ForgeStartRanks = ForgeRanks;
            strategyOffers = null;
            LegacyEncounter = false;
            UsesPreviousMoveBudget = false;
            UsesPreviousRoundRules = false;
            UsesPreviousShopRules = false;
            UsesPreviousFormation = false;
            InShop = DraftRoute ? visitShop :
                ModernShop && UpcomingBossNumber > 0 || ShopPrecedes(Round) && (lastRoom == 10 || BattleRoom - 1 > lastRoom);
            if (visitShop)
            {
                Coins -= VisitPrice;
                ShopVisits++;
            }
            Purchased = ShopItem.None;
            Equipment.Forge = Equipment.Crest = Equipment.Bounty = -1;
            Equipment.ForgePlan = -1;
            Equipment.RestScore = false;
            Equipment.ShopRefreshes = 0;
            Equipment.PinnedOffers.Clear();
            Shop = null;
            SetRound();
        }

        public static bool ShopPrecedes(int round, bool legacy = false, bool includeBoss = false)
        {
            if (includeBoss && !legacy && IsLegacyBossRound(round, 0)) return true;
            return legacy || round < 9 ? round > 1 && round % 4 == 1 : (round - 10) % 4 == 0;
        }

        // Preserve the encounter already in progress when loading a pre-council save.
        private static bool IsLegacyBossRound(int round, int first) =>
            round >= 9 && (round == 9 || round >= first) && (round - 9) % 8 == 0;
        private const int BossInterval = 10;
        public static bool IsBossLevel(int round) => round > 0 && round % BossInterval == 0;
        public static int FightForBoss(int number) => number * BossInterval;

        public bool Has(ShopItem item) { return (Purchased & item) != 0; }
        private bool HasPermanent(PermanentUpgrade item) { return (Upgrades & item) != 0; }

        public bool CanAfford(int price) { return DeveloperMode || Coins >= price; }

        public bool CanRefreshShop
        {
            get { return InShop && !PendingStrategy && !PendingCouncil && ModernShop && Shop != null && Equipment.ShopRefreshes < int.MaxValue &&
                (DraftRoute || Shop.Stock.Any(offer => !Has(offer.Item))) && CanAfford(RefreshPrice); }
        }

        public bool RefreshShop(Func<bool> save, ShopOffer reserved = null)
        {
            if (!CanRefreshShop || reserved != null && (!Shop.Stock.Contains(reserved) || Has(reserved.Item) ||
                !Shop.Stock.Any(o => o != reserved && !Has(o.Item)))) return false;
            var oldEquipment = Equipment;
            var oldShop = Shop;
            Equipment = oldEquipment.Copy();
            Equipment.PinnedOffers.Clear();
            foreach (var offer in oldShop.Stock.Where(offer => Has(offer.Item) || offer == reserved)) Equipment.PinnedOffers.Add(offer.Item, offer.Rarity);
            int existing = Equipment.Recruits.Count - (Has(ShopItem.Recruit) ? 1 : 0);
            int debit = RefreshPrice;
            Equipment.ShopRefreshes++;
            Shop = CreateShop(oldShop.Preview, existing);
            Coins -= debit;
            if (save()) return true;
            Coins += debit;
            Shop = oldShop;
            Equipment = oldEquipment;
            return false;
        }

        // Reserve permanent units first. Temporary shop upgrades cannot fund a permanent hire.
        private int rosterLoad;
        private int PlaceAlly(Kind kind, int offset)
        {
            int cost = ArmyDraft.Price(kind);
            if (DraftRoute && (rosterLoad + cost > ArmyLimit || CouncilHires > 0 &&
                Draft.Pieces.Count + Equipment.Recruits.Count + QueensBought + bonusCounts.Sum() >= 15)) return -1;
            int square = encounter.Place(kind, 1, offset, RogueMark.Recruit);
            if (square >= 0) rosterLoad += cost;
            MapBonus(square,kind);
            return square;
        }

        private int UpgradeCost(int plan)
        {
            if (plan < 0 || Shop == null) return 0;
            var changed = RogueShop.ApplyForge(Shop.Preview, plan);
            return changed == null ? ArmyLimit + 1 :
                Math.Max(0, ArmyDraft.Load(changed) - ArmyDraft.Load(Shop.Preview));
        }

        private int HiredCost => Has(ShopItem.Recruit) ? ArmyDraft.Price(Equipment.Recruits.Last()) : 0;
        internal int DeploymentCost => rosterLoad + HiredCost + UpgradeCost(Equipment.ForgePlan);

        public bool CanBuy(ShopOffer offer)
        {
            return InShop && !PendingStrategy && !PendingCouncil && Shop.Stock.Contains(offer) && !Has(offer.Item) && CanAfford(offer.Price) &&
                (offer.Item != ShopItem.Rest || LivesBeforeRound < MaxHealth || offer.Tiered && (int)offer.Rarity >= 3) &&
                (!offer.RequiresChoice || ShopChoices(offer).Any());
        }

        public IEnumerable<ShopChoice> ShopChoices(ShopOffer offer)
        {
            if (offer.Item == ShopItem.Recruit && !offer.Tiered && Equipment.Recruits.Count >= RogueShop.MaxRecruits)
                return Enumerable.Empty<ShopChoice>();
            if (offer.Item == ShopItem.Recruit && offer.Tiered)
            {
                var board = Equipment.ForgePlan < 0 ? Shop.Preview : RogueShop.ApplyForge(Shop.Preview, Equipment.ForgePlan);
                return Shop.Choices(offer).Where(choice =>
                    (!DraftRoute || DeploymentCost + ArmyDraft.Price((Kind)choice.Value) <= ArmyLimit) &&
                    RecruitFits(board, (Kind)choice.Value, Equipment.Recruits.Count));
            }
            if (offer.Item == ShopItem.Reinforce && offer.Tiered)
                return Shop.Choices(offer).Where(choice =>
                    (!DraftRoute || rosterLoad + HiredCost + UpgradeCost(choice.Value) <= ArmyLimit) &&
                    (!Has(ShopItem.Recruit) || RecruitFits(RogueShop.ApplyForge(Shop.Preview, choice.Value),
                        Equipment.Recruits.Last(), Equipment.Recruits.Count - 1)));
            return Shop.Choices(offer);
        }

        private bool RecruitFits(Position position, Kind kind, int index)
        {
            return position != null && Enumerable.Range(0, Position.SquareCountFor(BoardSize)).Count(square => position[square] > 0) < 16 &&
                new RogueEncounter(position).Place(kind, 1, (Seed % BoardSize + index * 3) % BoardSize, RogueMark.Recruit) >= 0;
        }

        public bool Buy(ShopOffer offer, Func<bool> save, int choice = -1)
        {
            if (!CanBuy(offer)) return false;
            int price = offer.Price;
            var before = Equipment.Copy();
            int previousHealth = LivesBeforeRound;
            if (offer.RequiresChoice)
            {
                var selection = ShopChoices(offer).FirstOrDefault(option => option.Value == choice);
                if (selection == null || !CanAfford(selection.Price)) return false;
                price = selection.Price;
                if (offer.Item == ShopItem.Recruit)
                {
                    Equipment.Recruits.Add((Kind)choice);
                    Equipment.RecruitTiers.Add(offer.Tiered ? offer.Rarity : ShopRarity.Common);
                }
                else if (offer.Item == ShopItem.Reinforce)
                {
                    if (offer.Tiered) Equipment.ForgePlan = choice;
                    else Equipment.Forge = choice;
                }
                else if (offer.Item == ShopItem.Crest) Equipment.Crest = choice;
                else Equipment.Bounty = choice;
            }
            int debit = DeveloperMode ? 0 : price;
            Coins -= debit;
            Purchased |= offer.Item;
            if (offer.Item == ShopItem.Rest)
            {
                int tier = offer.Tiered ? (int)offer.Rarity : -1;
                int heal = (tier == 2 || tier == 3) && LivesBeforeRound == 1 ? 2 : 1;
                LivesBeforeRound = tier == 4 ? MaxHealth : Math.Min(MaxHealth, LivesBeforeRound + heal);
                if (tier == 1 && previousHealth == 2 && LivesBeforeRound == 3) Equipment.RestScore = true;
                if (tier == 4) Equipment.ExtraHeart = true;
            }
            if (offer.Item == ShopItem.DoubleStake && offer.Tiered && offer.Rarity == ShopRarity.Legendary)
            {
                Equipment.HeartLimitLoss = Math.Min(2, Equipment.HeartLimitLoss + 1);
                LivesBeforeRound = Math.Min(LivesBeforeRound, MaxHealth);
            }
            if (save()) return true;
            LivesBeforeRound = previousHealth;
            Purchased &= ~offer.Item;
            Coins += debit;
            Equipment = before;
            return false;
        }

        public bool LeaveShop(Func<bool> save)
        {
            if (!InShop || PendingStrategy || PendingCouncil) return false;
            InShop = false;
            SetRound();
            if (save()) return true;
            InShop = true;
            SetRound();
            return false;
        }

        private void SetRound()
        {
            int existing = Equipment.Recruits.Count - (Has(ShopItem.Recruit) ? 1 : 0);
            rosterLoad = DraftRoute ? Draft.Cost + TemperLoad + QueensBought * ArmyDraft.Price(Kind.Queen)
                + Equipment.Recruits.Take(existing).Sum(k => ArmyDraft.Price(k)) : 0;
            bool extraPawn = (!DraftRoute || Round > 1 && rosterLoad < ArmyLimit) &&
                (DeveloperLoadout || Difficulty == 0 || Difficulty >= 3) && HasPermanent(PermanentUpgrade.Pawn);
            int targetMoves;
            if (Difficulty == 0)
                targetMoves = SetLegacyBoard();
            else
            {
                encounter = RogueDifficulty.Create(Difficulty, Seed, Round, UpcomingBossNumber, enemyReserves,
                    existing + (extraPawn ? 1 : 0), !UsesPreviousFormation, BoardSize, ForgeTraining.QueenUnlocked(ForgeStartRanks), Draft);
                targetMoves = RogueDifficulty.StartingMoveEstimate(Difficulty, IsBoss);
            }
            if (IsBoss) encounter.Marks[encounter.Position.KingSquare(-1)] = RogueMark.Boss;
            MapStartingCards();
            reservePawn = extraPawn ? PlaceAlly(Kind.Pawn, Seed % BoardSize) : -1;
            forgedSquare = -1;
            forgedFigures.Clear();
            deployedRecruits.Clear();
            ApplyMutatorFormation();
            RoyalArmy();
            ApplyStrategyFormation();
            if (BossWins > 0 && Difficulty > 0 && !LegacyEnemyRoom)
                PrepareEnemyArmy();
            for (int i = 0; i < existing; i++) AddRecruit(i);
            ApplyCouncilFormation();
            var position = encounter.Position.WithTraining(ForgeStartRanks);
            bool shopRound = DraftRoute ? InShop || Purchased != ShopItem.None || Equipment.ShopRefreshes > 0 :
                ShopPrecedes(Round, LegacyEncounter) || ModernShop && UpcomingBossNumber > 0;
            if (shopRound && Shop == null)
                Shop = CreateShop(position, existing);
            if (!InShop)
            {
                if (Has(ShopItem.Reinforce) && Shop != null && ModernShop)
                {
                    var upgraded = RogueShop.ApplyForge(position, Equipment.ForgePlan);
                    if (upgraded != null)
                    {
                        encounter.Replace(upgraded);
                        forgedFigures.Add(RogueShop.FirstForgeSquare(Equipment.ForgePlan));
                        int second = RogueShop.SecondForgeSquare(Equipment.ForgePlan);
                        if (second >= 0) forgedFigures.Add(second);
                        foreach (int square in forgedFigures)
                        {
                            encounter.Marks[square] = RogueMark.Enhanced;
                        }
                    }
                }
                else if (Has(ShopItem.Reinforce) && Shop != null)
                {
                    Kind changed;
                    var upgraded = Equipment.Forge < 0 ? Shop.Upgraded : RogueShop.Upgrade(position, Equipment.Forge, out changed);
                    if (upgraded != null)
                    {
                        forgedSquare = Equipment.Forge >= 0 ? Equipment.Forge :
                            Enumerable.Range(0, Position.SquareCountFor(BoardSize)).FirstOrDefault(square => position[square] != upgraded[square]);
                        forgedFrom = Position.PieceKind(position[forgedSquare]);
                        forgedTo = Position.PieceKind(upgraded[forgedSquare]);
                        encounter.Replace(upgraded);
                        encounter.Marks[forgedSquare] = RogueMark.Enhanced;
                    }
                }
                if (Has(ShopItem.Recruit) && Equipment.Recruits.Count > 0) AddRecruit(Equipment.Recruits.Count - 1);
                foreach (int square in new[] { Equipment.Forge, Equipment.Crest, Equipment.Bounty }.Where(s => s >= 0))
                    if (!encounter.Recruits.Contains(square)) encounter.Marks[square] = RogueMark.Enhanced;
                if (ModernShop) AddContractReserves(Tier(ShopItem.Dividend));
            }
            if (!DraftRoute && !ForgeTraining.QueenUnlocked(ForgeStartRanks) && ForgeTraining.QueenUnlocked(ForgeRanks))
                encounter.Place(Kind.Queen, 1, Seed % BoardSize, RogueMark.Enhanced);
            boughtQueenSquares.Clear();
            for(int i=0;i<QueensBought;i++) boughtQueenSquares.Add(encounter.Place(Kind.Queen,1,(Seed%BoardSize+i)%BoardSize,RogueMark.Recruit));
            Game = new Game(DeployForms(AddObstacles(encounter.Position.WithTraining(ForgeRanks)).WithHero(Hero, HeroLevel,
                Difficulty > 0 ? RogueDifficulty.MaxEnemyQueens : int.MaxValue, limitArmy: DraftRoute, capacity: ArmyLimit, legacyHero: LegacyHero)).Field(new FieldRules(FieldPromotion)));
            if (Difficulty == 0 || UsesPreviousMoveBudget)
            {
                ExpectedMoves = Math.Max(targetMoves, EstimateMoves(targetMoves, PreviousMoves, Wins));
                baseMoveLimit = ExpectedMoves + Math.Max(1, 4 - (Round - 1) / 2) + (IsBoss ? 3 : Math.Min(2, Threat));
            }
            else
            {
                int sampleMoves = IsBoss ? PreviousBossMoves : PreviousMoves - PreviousBossMoves;
                int sampleWins = IsBoss ? BossWins : Wins - BossWins;
                ExpectedMoves = EstimateMoves(targetMoves, sampleMoves, sampleWins);
                baseMoveLimit = RogueDifficulty.MoveBudget(Difficulty, ExpectedMoves);
            }
            if (HasPermanent(PermanentUpgrade.Move)) baseMoveLimit++;
            if (!IsBoss && HasPermanent(PermanentUpgrade.SafeOpening)) baseMoveLimit++;
            if (IsBoss && HasPermanent(PermanentUpgrade.BossTempo)) baseMoveLimit++;
            if (Hero == HeroPath.Support) baseMoveLimit += HeroLevel - 1;
            baseMoveLimit += Strategies.Sum(card => card.Moves);
            if (HasRival(Rival.Deadline)) baseMoveLimit -= 3;
            if (HasMutator(RunMutator.ShortClock)) baseMoveLimit -= PreviousMutatorRules ? 6 : 20;
            if (HasMutator(RunMutator.LongClock)) baseMoveLimit += PreviousMutatorRules ? 6 : 10;
            if (!InShop)
            {
                if (ModernShop)
                {
                    int sprint = Tier(ShopItem.Sprint), stake = Tier(ShopItem.DoubleStake);
                    if (sprint >= 0) baseMoveLimit += ShopTiers.SprintMoves[sprint];
                    if (stake >= 0) baseMoveLimit -= ShopTiers.StakeCost[stake];
                }
                else
                {
                    if (Has(ShopItem.Hourglass)) baseMoveLimit++;
                    if (Has(ShopItem.Sprint)) baseMoveLimit += 2;
                    if (Has(ShopItem.Reinforce)) baseMoveLimit--;
                    if (Has(ShopItem.DoubleStake) || Has(ShopItem.Dividend)) baseMoveLimit--;
                }
            }
            baseMoveLimit = Math.Max(1, baseMoveLimit);
        }

        private static int EstimateMoves(int startingEstimate, int moves, int wins)
        {
            // Give the starting estimate the weight of two wins so one fight cannot set the next room's limit.
            return Math.Max(1, (int)Math.Ceiling((2m * startingEstimate + moves) / (wins + 2m)));
        }

        private int SetLegacyBoard()
        {
            int tier = Math.Min(Round, 3);
            var pool = Layouts.Where(layout => layout.Target == tier).ToArray();
            Layout choice = pool[(Seed % pool.Length + (Round - 1) % pool.Length) % pool.Length];
            if (IsBoss) choice = new Layout("4 6rk/4p2p/5K2/8/1R6/2Q5/8/8");
            encounter = new RogueEncounter(choice.Position((Seed + (long)Round) % 2 == 0, BoardSize));
            int reserves = IsBoss ? 1 : Math.Min(3, Threat);
            for (int i = 0; i < reserves; i++)
                encounter.Place(IsBoss ? Kind.Rook : i == 0 && Threat < 3 ? Kind.Pawn : i == 1 ? Kind.Bishop : Kind.Knight,
                    -1, (Seed % BoardSize + i * 3) % BoardSize, RogueMark.Enemy);
            return choice.Target;
        }

        private void AddRecruit(int index)
        {
            if (ModernShop && Enumerable.Range(0, Position.SquareCountFor(BoardSize)).Count(indexOnBoard => encounter.Position[indexOnBoard] > 0) >= 16) return;
            int square = encounter.Place(Equipment.Recruits[index], 1, (Seed % BoardSize + index * 3) % BoardSize, RogueMark.Recruit);
            MapRecruit(square,index);
            if (square >= 0 && ModernShop) deployedRecruits[square] = Equipment.RecruitTiers[index];
        }

        private RogueShop CreateShop(Position position, int existing)
        {
            return new RogueShop(Seed, BattleRoom - 1, position, LegacyEncounter, existing, Difficulty, DeveloperLoadout,
                ModernShop, Equipment.ShopRefreshes, Equipment.PinnedOffers,
                Strategies.Sum(card => card.ShopTier) + (HasMutator(RunMutator.BetterShop) ? 1 : 0),
                Strategies.Sum(card => card.HighWeight) + (HasMutator(RunMutator.BetterShop) ? 2 : 0),
                Strategies.Sum(card => card.EpicWeight), Strategies.Sum(card => card.LegendaryWeight), graduatedDifficulty: GraduatedDifficulty, expanded: NewCourt && GraduatedDifficulty);
        }

        public static int Reward(RoundOutcome outcome)
        {
            return outcome == RoundOutcome.Win ? 10 : outcome == RoundOutcome.Stalemate ? 5 : 0;
        }

        public Move ChooseDefense()
        {
            IList<Move> legal = Game.Legal;
            Move best = legal[0];
            int bestScore = int.MinValue;
            foreach (Move move in legal)
            {
                Position next = Game.Position.Apply(move);
                var replies = next.LegalMoves();
                int score = replies.Count == 0 && next.InCheck(1) ? 100000 : 0;
                if (replies.Count > 0)
                {
                    score = int.MaxValue;
                    foreach (Move reply in replies)
                    {
                        Position after = next.Apply(reply);
                        int evaluation = DefenseValue(after);
                        score = Math.Min(score, evaluation);
                        if (score < bestScore) break;
                    }
                }
                if (score <= bestScore) continue;
                best = move;
                bestScore = score;
            }
            return best;
        }

        private static int DefenseValue(Position position)
        {
            if (position.BonusSquare >= 0)
                return position.LegalMoves().Select(move => DefenseValue(position.Apply(move)))
                    .Concat(new[] { DefenseValue(position.EndBonus()) }).Min();
            var choices = position.LegalMoves();
            bool check = position.InCheck(-1);
            if (choices.Count == 0) return check ? -100000 : 0;
            if (position.InsufficientMaterial()) return 0;
            int balance = 0;
            for (int square = 0; square < position.SquareCount; square++)
            {
                int piece = position[square];
                Kind kind = Position.PieceKind(piece);
                if (kind == Kind.King) continue;
                balance -= Math.Sign(piece) * Game.PiecePoints(kind);
            }
            return balance * 4 + choices.Count * 3 - (check ? 18 : 0);
        }

        private static Layout[] LoadLayouts()
        {
            using (var input = GameFiles.Open("Roguelike/rounds.txt"))
            using (var reader = new StreamReader(input))
                return reader.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(entry => new Layout(entry)).ToArray();
        }
    }
}
