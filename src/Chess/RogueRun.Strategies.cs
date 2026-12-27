using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClassicChess
{
    internal sealed partial class RogueRun
    {
        private readonly RogueStrategy[] strategies = new RogueStrategy[RogueStrategy.Milestones.Length];
        private readonly Dictionary<int, RogueStrategy> strategicRecruits = new Dictionary<int, RogueStrategy>();
        private RogueStrategy[] strategyOffers;
        public int StrategyStartRound { get; private set; }
        public ShopRarity StrategyCap { get { return UsesProfileUnlocks ? Progression.StrategyCap(Upgrades).GetValueOrDefault() : ShopRarity.Legendary; } }
        public IEnumerable<RogueStrategy> Strategies { get { return strategies.Where(card => card != null); } }
        public RogueStrategy StrategyAt(int stage) { return strategies[stage]; }

        public int[] StrategyRounds => DraftRoute ? RogueStrategy.DraftMilestones : RogueStrategy.Milestones;
        private int StrategyStage => Array.IndexOf(StrategyRounds, Round);
        public bool PendingStrategy
        {
            get
            {
                int stage = StrategyStage;
                return StrategyStartRound > 0 && Round >= StrategyStartRound && stage >= 0 && strategies[stage] == null;
            }
        }

        public IList<RogueStrategy> StrategyOffers
        {
            get
            {
                if (!PendingStrategy) return Array.AsReadOnly(new RogueStrategy[0]);
                return Array.AsReadOnly(strategyOffers ?? (strategyOffers = RogueStrategy.Draft(Seed, StrategyStage, Strategies, StrategyCap, NewCourt)));
            }
        }

        public bool ChooseStrategy(RogueStrategy card, Func<bool> save)
        {
            if (!PendingStrategy || !StrategyOffers.Contains(card) || Purchased != ShopItem.None ||
                Equipment.ShopRefreshes != 0 || Game.Moves.Count != 0 || Game.DeveloperWin || Game.Resigned || Game.HeroActionPly >= 0)
                return false;
            int stage = StrategyStage, oldCoins = Coins, oldHealth = LivesBeforeRound;
            var oldShop = Shop;
            strategies[stage] = card;
            Coins = Math.Min(MaxCoins, Coins + card.Coins + (DraftRoute && HasPermanent(PermanentUpgrade.CommonStrategy) ? 2 : 0));
            LivesBeforeRound = Math.Min(MaxHealth, LivesBeforeRound + card.Heal);
            Shop = null;
            SetRound();
            if (save()) return true;
            strategies[stage] = null;
            Coins = oldCoins;
            LivesBeforeRound = oldHealth;
            Shop = oldShop;
            SetRound();
            return false;
        }

        public string WriteStrategies()
        {
            return StrategyStartRound.ToString(CultureInfo.InvariantCulture) + ":" +
                string.Join(",", strategies.Select(card => (card == null ? 0 : card.Id).ToString(CultureInfo.InvariantCulture)));
        }

        public static bool ReadStrategies(string text, int seed, int round, out int first, out RogueStrategy[] selected,
            ShopRarity cap = ShopRarity.Legendary, bool draftRoute = false, bool expanded = true)
        {
            first = 0;
            selected = new RogueStrategy[RogueStrategy.Milestones.Length];
            var milestones = draftRoute ? RogueStrategy.DraftMilestones : RogueStrategy.Milestones;
            var fields = text.Split(':');
            if (fields.Length != 2 || !int.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out first) ||
                !milestones.Contains(first)) return false;
            var ids = fields[1].Split(',');
            if (ids.Length != selected.Length) return false;
            for (int i = 0; i < ids.Length; i++)
            {
                int id;
                if (!int.TryParse(ids[i], NumberStyles.None, CultureInfo.InvariantCulture, out id)) return false;
                int milestone = milestones[i];
                if (milestone < first || milestone > round)
                {
                    if (id != 0) return false;
                    continue;
                }
                if (id == 0 && milestone == round) continue;
                var card = RogueStrategy.Find(id);
                if (card == null || !RogueStrategy.Draft(seed, i, selected.Take(i), cap, expanded).Contains(card)) return false;
                selected[i] = card;
            }
            return true;
        }

        private void ApplyStrategyFormation()
        {
            strategicRecruits.Clear();
            int offset = Seed % BoardSize;
            foreach (var card in Strategies)
            {
                int removals = UpcomingBossNumber > 0 ? card.RemoveBoss : card.RemoveEnemy;
                for (int i = 0; i < removals; i++)
                    if (!encounter.EditEnemy(card.Strongest, Kind.None)) break;
                foreach (Kind kind in new[] { card.Ally, card.SecondAlly }.Where(kind => kind != Kind.None))
                {
                    if (Enumerable.Range(0, encounter.Position.SquareCount).Count(cell => encounter.Position[cell] > 0) >= 16) break;
                    Kind ally = kind == Kind.Queen && !ForgeTraining.QueenUnlocked(ForgeStartRanks) ? Kind.Rook : kind;
                    int square = PlaceAlly(ally, (offset + card.Id) % BoardSize);
                    if (square >= 0) strategicRecruits.Add(square, card);
                }
                foreach (Kind kind in new[] { card.Enemy, card.SecondEnemy }.Where(kind => kind != Kind.None))
                {
                    var squares = Enumerable.Range(0, encounter.Position.SquareCount);
                    Kind enemy = kind == Kind.Queen &&
                        squares.Count(square => encounter.Position[square] == -(int)Kind.Queen) >= RogueDifficulty.MaxEnemyQueens ? Kind.Rook : kind;
                    if (squares.Count(square => encounter.Position[square] < 0) >= RogueDifficulty.MaxEnemies ||
                        encounter.Place(enemy, -1, (offset + card.Id) % BoardSize, RogueMark.Enemy) < 0)
                        encounter.EditEnemy(false, enemy);
                }
            }
        }

        private int StrategyCoins()
        {
            if (!Strategies.Any()) return 0;
            var outcome = Outcome;
            if (outcome == RoundOutcome.None) return 0;
            if (outcome != RoundOutcome.Win) return Strategies.Sum(card => card.FallbackCoins);
            bool clean = BattleLog.Losses.Length == 0;
            return (gambits.Count>0 && Strategies.Any(card=>card.Id==39) ? 3 : 0) + Strategies.Sum(card => card.WinCoins + (IsBoss ? card.BossCoins : 0) +
                (clean ? card.CleanCoins : 0) + (Played <= 12 ? card.FastCoins : 0) +
                (card.IdealCoins > 0 && NearIdealVictory ? card.IdealCoins : 0));
        }

        private IEnumerable<RoundScore> StrategyScores()
        {
            if (!Strategies.Any() || Tier(ShopItem.DoubleStake) == 4 && Outcome == RoundOutcome.Loss) yield break;
            var captures = BattleLog.Captures;
            var losses = BattleLog.Losses;
            int pawnCaptures = captures.Count(action => action.Captured == Kind.Pawn);
            bool won = WonRound;
            decimal penalty = 0;
            if (losses.Length > 0 && Strategies.Any(card => card.LossShield > 0))
                penalty = -BaseScores(!ModernShop).Where(score => score.IsLoss && score.Reason == ScoreReason.Capture)
                    .Sum(score => score.Points);
            foreach (var card in Strategies)
            {
                int shield = Math.Min((int)Math.Max(0, penalty), losses.Length * card.LossShield);
                penalty -= shield;
                int points = captures.Length * card.CapturePoints + pawnCaptures * card.PawnPoints + shield;
                if (captures.Length > 0) points += card.FirstCapture;
                if (captures.Length >= 3) points += card.ThirdCapture;
                if (won) points += card.WinPoints + Remaining * card.UnusedPoints +
                    (IsBoss ? card.BossPoints : 0) + (losses.Length <= 1 ? card.SafeWin : 0) +
                    (losses.Length == 0 ? card.CleanPoints : 0) +
                    (card.IdealPoints > 0 && NearIdealVictory ? card.IdealPoints : 0);
                points += card.Id switch
                {
                    37 when usedDice.Count>0 => 60,
                    38 when RoyalAction => 100,
                    40 when MovesFrom().Where(GivesCheck).Take(3).Count()==3 => 180,
                    _ => 0
                };
                if (points > 0) yield return new RoundScore(Kind.None, points, card.Name);
            }
        }
    }
}
