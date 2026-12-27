using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess
{
    internal sealed partial class RogueRun
    {
        private Game loggedGame;
        private RogueBattleLog log;
        private readonly Dictionary<int, ShopRarity> deployedRecruits = new Dictionary<int, ShopRarity>();
        private readonly List<int> forgedFigures = new List<int>();
        public bool UsesPreviousShopRules { get; private set; }
        public int MaxHealth { get { return Math.Max(1, (HasMutator(RunMutator.OneLife) ? 1 : MaxLives) - Equipment.HeartLimitLoss); } }
        public bool ExtraHeart
        {
            get
            {
                if (!ModernShop || InShop) return Equipment.ExtraHeart;
                bool heart;
                ResolveHealth(out heart);
                return heart;
            }
        }
        private bool ModernShop { get { return Difficulty > 0 && !UsesPreviousShopRules; } }
        private RogueBattleLog BattleLog
        {
            get
            {
                if (loggedGame != Game || log.Actions.Length != Game.Moves.Count)
                {
                    loggedGame = Game;
                    log = new RogueBattleLog(Game);
                }
                return log;
            }
        }

        private int Tier(ShopItem item)
        {
            if (!Has(item) || Shop == null) return -1;
            var offer = Shop.Stock.FirstOrDefault(entry => entry.Item == item);
            return offer != null && offer.Tiered ? (int)offer.Rarity : -1;
        }

        private string ItemSummary(ShopItem item)
        {
            var offer = Shop.Stock.First(entry => entry.Item == item);
            return offer.Name + " · " + offer.Effect.Split('\n')[0];
        }

        private bool SprintMet(int tier)
        {
            return tier > 0 && BattleLog.Captures.Count(move => move.Turn <= ShopTiers.SprintWindow[tier]) >= ShopTiers.SprintCaptures[tier];
        }

        private int ShopExtraMoves()
        {
            if (InShop) return 0;
            int tier = Tier(ShopItem.Bounty);
            int bonus = 0;
            if (tier >= 0)
            {
                var hits = BattleLog.Captures.Where(move => move.Figure == Equipment.Bounty).Take(ShopTiers.BountyCaptures[tier]).ToArray();
                bonus = hits.Length;
                if (tier == 3 && hits.Length == 2 && hits[1].Turn <= 5) bonus++;
            }
            foreach (var recruit in deployedRecruits)
                if (recruit.Value == ShopRarity.Legendary && BattleLog.Captures.Any(move => move.Figure == recruit.Key)) bonus++;
            return bonus;
        }

        private int ResolveHealth(out bool extraHeart)
        {
            extraHeart = Equipment.ExtraHeart;
            if (DeveloperMode || InShop) return LivesBeforeRound;
            var outcome = Outcome;
            bool lost = outcome == RoundOutcome.Loss;
            int health = LivesBeforeRound;
            bool insured = HasMutator(RunMutator.Insurance) && PreviousLosses == 0 && !IsBoss;
            if ((lost && !insured && Tier(ShopItem.Rest) != 3) || outcome == RoundOutcome.Stalemate && StalemateBeforeRound) health--;
            if (lost)
            {
                int contract = Tier(ShopItem.Dividend);
                if (contract == 2) health--;
                if (contract == 3 && BattleLog.Captures.Length < 3) health = 0;
                if (contract == 4) health = IsBoss ? 1 : 0;
            }
            if (health <= 0 && extraHeart)
            {
                extraHeart = false;
                return 1;
            }
            return Math.Max(0, health);
        }

        private bool ForgeSuccess()
        {
            return WonRound && forgedFigures.Count != 0 &&
                forgedFigures.All(square => BattleLog.Survived(square) && BattleLog.Captures.Any(move => move.Figure == square));
        }

        private int TieredCoins()
        {
            var outcome = Outcome;
            if (outcome == RoundOutcome.None) return 0;
            bool won = outcome == RoundOutcome.Win;
            int coins = Reward(outcome);
            if (won) coins += (IsBoss ? 15 + (HasPermanent(PermanentUpgrade.BossBounty) ? 1 : 0) : 0) + (HasPermanent(PermanentUpgrade.Coin) ? 1 : 0) +
                (HasPermanent(PermanentUpgrade.CoinMore) ? 2 : 0);
            if (won && Tier(ShopItem.Command)>=2 && RoyalAction) coins+=3;
            if (won && Tier(ShopItem.RuneCircle)>=2 && usedDice.Count>=2) coins+=4;
            int contract = Tier(ShopItem.Dividend);
            if (contract >= 0 && won)
            {
                coins += ShopTiers.ContractCoins[contract];
                if (contract == 0 && IsBoss) coins += 5;
                if (contract == 1 && BattleLog.Losses.Length <= 1) coins += 10;
                if (contract == 2 && Played <= 8) coins += 15;
            }
            if (contract == 4 && IsBoss && outcome == RoundOutcome.Loss) coins -= 25;

            int hourglass = Tier(ShopItem.Hourglass);
            if (hourglass >= 2 && won && Played <= 5)
                coins += (hourglass == 2 ? 5 : 10) * (hourglass == 4 && IsBoss ? 2 : 1);
            if (hourglass == 4 && outcome == RoundOutcome.Loss) coins -= IsBoss ? 20 : 10;
            if (IsBoss && Tier(ShopItem.Crest) == 4 && RoundPoints > 5000) coins += 20;
            if (won && IsBoss && Tier(ShopItem.CaptureSeal) == 4 &&
                BattleLog.Captures.Select(move => move.Captured).Distinct().Count() >= 4) coins += 15;
            if (won && Tier(ShopItem.Shield) == 4 && BattleLog.Losses.Length == 0) coins += 10;
            if (won && IsBoss && Tier(ShopItem.Sprint) == 4 && SprintMet(4)) coins += 10;
            if (won && Game.Checkmate && Tier(ShopItem.Bounty) == 4 && BattleLog.LastMoveBy(Equipment.Bounty)) coins += 15;
            if (Tier(ShopItem.Reinforce) == 4 && ForgeSuccess()) coins += 10;
            if (won)
                foreach (var recruit in deployedRecruits)
                {
                    if (recruit.Value == ShopRarity.Epic && BattleLog.Survived(recruit.Key) &&
                        BattleLog.Captures.Any(move => move.Figure == recruit.Key)) coins += 3;
                    if (recruit.Value == ShopRarity.Legendary && Game.Checkmate && BattleLog.LastMoveBy(recruit.Key)) coins += IsBoss ? 10 : 5;
                }
            return Math.Max(-Coins, coins);
        }

        private IEnumerable<RoundScore> TieredScores()
        {
            var outcome = Outcome;
            bool ended = outcome != RoundOutcome.None;
            bool won = outcome == RoundOutcome.Win;
            int stake = Tier(ShopItem.DoubleStake);
            bool discardGains = stake == 4 && outcome == RoundOutcome.Loss;
            var scores = BaseScores(false).Concat(TierBonuses(ended, won)).Where(score => !discardGains || score.Points < 0).ToArray();
            foreach (var score in scores) yield return score;
            if (stake < 0 || discardGains) yield break;

            decimal factor = ShopTiers.StakeFactor[stake];
            if (stake >= 2 && outcome == RoundOutcome.Loss || stake >= 3 && outcome == RoundOutcome.Stalemate) factor = 1.05m;
            if (stake == 4 && won && BattleLog.Losses.Length == 0) factor = 3;
            decimal net = scores.Sum(score => score.Points);
            if (net > 0) yield return ShopScore(Kind.Queen, net * (factor - 1), "Двойная ставка");
        }

        private IEnumerable<RoundScore> TierBonuses(bool ended, bool won)
        {
            int command=Tier(ShopItem.Command), runes=Tier(ShopItem.RuneCircle);
            if (command>=0 && RoyalAction)
                yield return ShopScore(Kind.King,ShopTiers.CommandPoints[command],"Королевский приказ");
            if (runes>=0 && usedDice.Count>0)
                yield return ShopScore(Kind.Queen,usedDice.Count*ShopTiers.RunePoints[runes],"Рунный круг");
            int crest = Tier(ShopItem.Crest);
            if (crest >= 0)
            {
                var actions = BattleLog.White;
                var chosen = crest >= 3 ? actions : actions.Where(move => move.Figure == Equipment.Crest).ToArray();
                decimal points = chosen.Length * ShopTiers.CrestPoints[crest];
                if (crest == 1) points += chosen.Count(move => move.Captured != Kind.None) * 10;
                if (ended && crest >= 2)
                {
                    int variety = actions.Select(move => move.Figure).Distinct().Count();
                    if (crest == 2 && variety < 3 || crest == 4 && variety > 4) points *= 1.35m;
                    else if (crest == 3 && variety > 3) points *= 1.25m;
                }
                if (points > 0) yield return ShopScore(Kind.Knight, points, "Личный герб");
            }
            int seal = Tier(ShopItem.CaptureSeal);
            if (seal >= 0)
            {
                var captures = BattleLog.Captures;
                decimal points = 0;
                for (int i = 0; i < captures.Length; i++)
                {
                    decimal boost = seal == 0 ? (i == 0 ? .50m : 0) : seal == 1 ? (i == 0 ? .75m : .25m) : seal == 4 ? .75m : .50m;
                    points += CaptureValue(captures[i].Captured, 1) * boost;
                }
                if (seal == 2 && captures.Length >= 3) points += 100;
                if (seal >= 3) points += captures.Select(move => move.Captured).Distinct().Count() * (seal == 3 ? 100 : 150);
                if (points > 0) yield return ShopScore(Kind.Rook, points, "Печать взятия");
            }
            int shield = Tier(ShopItem.Shield);
            if (shield >= 0)
            {
                var losses = BattleLog.Losses;
                decimal points = shield == 4 ? losses.Count(AnsweredLoss) * 50 : 0;
                if (won && shield == 2 && losses.Length <= 1) points += 100;
                if (won && shield == 4 && losses.Length == 0) points += 250;
                if (points > 0) yield return ShopScore(Kind.Bishop, points, "Оберег");
            }
            int bounty = Tier(ShopItem.Bounty);
            if (bounty >= 0)
            {
                int hits = Math.Min(ShopTiers.BountyCaptures[bounty], BattleLog.Captures.Count(move => move.Figure == Equipment.Bounty));
                if (hits > 0) yield return ShopScore(Kind.Knight, hits * ShopTiers.BountyPoints[bounty], "Награда за взятие");
            }
            int forge = Tier(ShopItem.Reinforce);
            if (forge >= 0 && ShopTiers.ForgePoints[forge] > 0)
            {
                int hits = forgedFigures.Count(square => BattleLog.Captures.Any(move => move.Figure == square));
                if (hits > 0) yield return ShopScore(Kind.Rook, hits * ShopTiers.ForgePoints[forge], "Кузница");
            }
            if (forge == 4 && ForgeSuccess()) yield return ShopScore(Kind.Rook, 200, "Кузница");
            if (deployedRecruits.Count > 0)
            {
                int points = deployedRecruits.Where(recruit => (recruit.Value != ShopRarity.Uncommon ||
                    Game.InitialPosition[recruit.Key] == (int)Kind.Pawn) && BattleLog.Captures.Any(move => move.Figure == recruit.Key))
                    .Sum(recruit => ShopTiers.RecruitPoints[(int)recruit.Value]);
                if (points > 0) yield return ShopScore(Kind.Pawn, points, "Подкрепление");
            }
            if (Equipment.RestScore) yield return ShopScore(Kind.King, 500, "Отдых");

            int sprint = Tier(ShopItem.Sprint);
            if (ended && sprint > 0)
            {
                int points = SprintMet(sprint) ? ShopTiers.SprintPoints[sprint] : -ShopTiers.SprintCost[sprint] * Remaining;
                if (points != 0) yield return ShopScore(Kind.Bishop, points, "Форсаж");
            }
            int hourglass = Tier(ShopItem.Hourglass);
            if (ended && hourglass >= 0 && Remaining > 0)
            {
                decimal points = (decimal)ShopTiers.HourglassPoints[hourglass] * Remaining;
                if (hourglass == 4 && IsBoss) points *= 2;
                if (hourglass >= 3 && Outcome == RoundOutcome.Loss) points = -points;
                yield return ShopScore(Kind.Pawn, points, "Песочные часы");
            }
            if (won && Has(ShopItem.Finisher) && Remaining > 0) yield return ShopScore(Kind.King, 25m * Remaining, "Точный мат");
        }

        private static RoundScore ShopScore(Kind icon, decimal points, string name)
        { return new RoundScore(icon, points, Lang.Get(name)); }

        private bool AnsweredLoss(RogueBattleLog.Entry loss)
        { return BattleLog.Captures.Any(move => move.Turn == loss.Turn + 1); }

        private decimal LossPenalty(RogueBattleLog.Entry entry,int index,int tier)
        {
            decimal cut=tier switch
            {
                -1=>0,0=>index==0?.50m:0,1=>index==0?.60m:.30m,2=>.50m,3=>.60m,_=>.75m
            };
            return tier>=3 && AnsweredLoss(entry)?0m:CaptureValue(entry.Captured,-1)*(1-cut);
        }

        private IEnumerable<RoundScore> ShieldedLosses(int tier)
        {
            return BattleLog.Losses.Select((entry, index) =>
                new { entry.Captured, Penalty=LossPenalty(entry,index,tier) }).Where(entry => entry.Penalty > 0).GroupBy(entry => entry.Captured)
                .Select(group => new RoundScore(ScoreReason.Capture, group.Count(), -group.Sum(entry => entry.Penalty), group.Key));
        }

        private void AddContractReserves(int tier)
        {
            if (tier < 0) return;
            var random = new Random(unchecked(Seed * 29 + Round * 541));
            int count = tier == 4 ? 3 : 2;
            for (int i = 0; i < count; i++)
            {
                int enemies = Enumerable.Range(0, encounter.Position.SquareCount).Count(square => encounter.Position[square] < 0);
                bool elite = tier == 4 && i == 0;
                if (enemies >= RogueDifficulty.MaxEnemies)
                {
                    if (!elite) break;
                    MarkExistingElite();
                    continue;
                }
                Kind kind = elite ? Kind.Queen : random.Next(100) < ShopTiers.ContractPawns[tier] ? Kind.Pawn : (Kind)random.Next(2, 6);
                if (kind == Kind.Queen && Enumerable.Range(0, encounter.Position.SquareCount).Count(square => encounter.Position[square] == -(int)Kind.Queen) >= RogueDifficulty.MaxEnemyQueens)
                    kind = Kind.Rook;
                int placed = encounter.Place(kind, -1, random.Next(encounter.Position.Size), elite ? RogueMark.Elite : RogueMark.Enemy);
                if (elite && placed < 0) placed = encounter.Place(Kind.Rook, -1, random.Next(encounter.Position.Size), RogueMark.Elite);
                if (elite && placed < 0) MarkExistingElite();
            }
        }

        private void MarkExistingElite()
        {
            int square = Enumerable.Range(0, encounter.Position.SquareCount).Where(index => encounter.Position[index] < 0 &&
                Position.PieceKind(encounter.Position[index]) != Kind.King)
                .OrderBy(index => encounter.Position[index]).DefaultIfEmpty(-1).First();
            if (square < 0) return;
            if (encounter.Position[square] > -(int)Kind.Rook) UpgradeContractReserve(square);
            encounter.Marks[square] = RogueMark.Elite;
        }

        private void UpgradeContractReserve(int square)
        {
            var board = Enumerable.Range(0, encounter.Position.SquareCount).Select(index => encounter.Position[index]).ToArray();
            board[square] = -(int)Kind.Rook;
            var position = new Position(board, 1, Castling.None, -1, 0);
            if (position.InCheck(1) || position.InCheck(-1) || position.LegalMoves().Count == 0) return;
            encounter.Replace(position);
        }
    }
}
