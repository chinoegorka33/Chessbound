using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ClassicChess
{
    internal sealed class ProgressNotice
    {
        public readonly int Tokens;
        public readonly Achievement[] Achievements;
        public ProgressNotice(int tokens, Achievement[] achievements) { Tokens = tokens; Achievements = achievements; }
    }

    internal sealed class ProfileProgress
    {
        private readonly string path;
        private HashSet<string> unlocked = new HashSet<string>();
        private Dictionary<Guid, int> paid = new Dictionary<Guid, int>();
        private Dictionary<Guid, int> forgeVisits = new Dictionary<Guid, int>();
        public int Checkers { get; private set; }
        public int ForgeRanks { get; private set; }
        public PermanentUpgrade Upgrades { get; private set; }
        public HeroPath Hero { get; private set; }
        public int HeroLevel { get; private set; }
        private int heroSpent;
        public int HeroRefund { get { return heroSpent * 3 / 4; } }
        public bool Available { get; private set; }
        public int UnlockedDifficulty { get; private set; }
        internal Journal Discoveries { get; private set; }
        private Guid unlockRun;

        public ProfileProgress(string profileFolder)
        {
            path = Path.Combine(profileFolder, "progress.txt");
            UnlockedDifficulty = 1;
            try
            {
                Available = !File.Exists(path) || Read();
            }
            catch (Exception error) { if (!GameSave.IsFileError(error)) throw; }
        }

        private bool Read()
        {
            using (var reader = new StreamReader(path))
            {
                string version = reader.ReadLine();
                bool legacy = version == "chess-progress:1";
                bool tracksJournal = version == "chess-progress:7";
                bool current = tracksJournal || version == "chess-progress:6";
                bool tracksForge = current || version == "chess-progress:5";
                bool tracksDifficulty = version == "chess-progress:4" || tracksForge;
                bool tracksSpending = version == "chess-progress:3" || tracksDifficulty;
                if (!legacy && !tracksSpending && version != "chess-progress:2") return false;
                var header = (reader.ReadLine() ?? "").Split(' ');
                int checkers, flags, hero = 0, level = 0;
                if (header.Length != (legacy ? 2 : tracksForge ? 8 : tracksDifficulty ? 7 : tracksSpending ? 5 : 4) || !int.TryParse(header[0], out checkers) || checkers < 0 ||
                    !int.TryParse(header[1], out flags) || flags < 0 || flags > Progression.UpgradeMask) return false;
                if (!legacy && (!int.TryParse(header[2], out hero) || !int.TryParse(header[3], out level) ||
                    !Heroism.Valid(hero, level))) return false;
                int spent = Heroism.TotalPrice(level);
                if (tracksSpending && (!int.TryParse(header[4], out spent) || spent < 0 || spent > Heroism.TotalPrice(level))) return false;
                int tier = 1;
                Guid unlockedBy = Guid.Empty;
                if (tracksDifficulty && (!int.TryParse(header[5], out tier) || tier < 1 || tier > RogueDifficulty.MaxLevel ||
                    !Guid.TryParseExact(header[6], "N", out unlockedBy) || (tier == 1) != (unlockedBy == Guid.Empty))) return false;
                var done = new HashSet<string>(StringComparer.Ordinal);
                var rewards = new Dictionary<Guid, int>();
                int ranks = 0;
                if (tracksForge && (!int.TryParse(header[7], out ranks) || !ForgeTraining.Valid(ranks))) return false;
                var visits = new Dictionary<Guid, int>();
                Journal? journal = null;
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var fields = line.Split(' ');
                    if (fields.Length == 2 && fields[0] == "A" && Progression.Achievements.Any(a => a.Id == fields[1]))
                        done.Add(fields[1]);
                    else if (tracksJournal && fields[0] == "J")
                    {
                        if (journal.HasValue || !Journal.TryRead(fields, out var saved)) return false;
                        journal = saved;
                    }
                    else if (tracksForge && fields.Length == 3 && fields[0] == "F")
                    {
                        Guid run;
                        int battle;
                        if (!Guid.TryParseExact(fields[1], "N", out run) || !int.TryParse(fields[2], out battle) ||
                            battle > 100000 || !RogueRun.IsForgeBattle(battle) || visits.ContainsKey(run)) return false;
                        visits.Add(run, battle);
                    }
                    else
                    {
                        Guid run;
                        int milestone;
                        if (fields.Length != 3 || fields[0] != (legacy ? "R" : "B") || !Guid.TryParseExact(fields[1], "N", out run) ||
                            !int.TryParse(fields[2], out milestone) || milestone < 1 || milestone > 25000 || rewards.ContainsKey(run)) return false;
                        rewards.Add(run, milestone);
                    }
                }
                if (tracksJournal && !journal.HasValue) return false;
                Discoveries = journal ?? default;
                Checkers = checkers; Upgrades = current ? (PermanentUpgrade)flags : Progression.Migrate((PermanentUpgrade)flags, level, ranks); unlocked = done;
                Hero = (HeroPath)hero; HeroLevel = level; heroSpent = spent;
                UnlockedDifficulty = tier; unlockRun = unlockedBy;
                ForgeRanks = ranks; forgeVisits = visits;
                if (!legacy) paid = rewards;
                return true;
            }
        }

        public bool Unlocked(Achievement a) { return unlocked.Contains(a.Id); }
        public bool Has(PermanentUpgrade item) { return (Upgrades & item) == item; }

        public bool UsedForge(RogueRun run)
        {
            int battle;
            return forgeVisits.TryGetValue(run.Id, out battle) && battle >= run.Round;
        }

        public bool BuyTraining(RogueRun run, Kind kind)
        {
            if (!Available || !Has(PermanentUpgrade.Forge) || !run.UsesForgeTraining || !run.PendingForge ||
                run.UsedDeveloperMode || UsedForge(run) || !ForgeTraining.CanTrain(kind)) return false;
            int level = ForgeTraining.Level(ForgeRanks, kind);
            int price = ForgeTraining.Price(kind, level + 1);
            if (level >= ForgeTraining.MaxLevel || Checkers < price) return false;
            var visits = new Dictionary<Guid, int>(forgeVisits);
            visits[run.Id] = run.Round;
            return Commit(Checkers - price, Upgrades, unlocked, paid, Hero, HeroLevel, heroSpent,
                ranks: ForgeTraining.Improve(ForgeRanks, kind), visits: visits);
        }
        public bool CanBuy(UpgradeNode node, bool developerMode = false)
        { return Available && !Has(node.Id) && Has(node.Requires) &&
            (developerMode || UnlockedDifficulty >= node.MinimumDifficulty && Checkers >= node.Price); }

        public Achievement Buy(UpgradeNode node, out bool bought, bool developerMode = false)
        {
            bought = false;
            if (!CanBuy(node, developerMode)) return null;
            var done = new HashSet<string>(unlocked);
            Achievement unlockedNow = node.Major && done.Add("major") ? Progression.Achievements.First(a => a.Id == "major") : null;
            bought = Commit(Checkers - (developerMode ? 0 : node.Price), Upgrades | node.Id, done, paid, Hero, HeroLevel, heroSpent);
            return bought ? unlockedNow : null;
        }

        public bool CanBuyHero(HeroPath path, bool developerMode = false)
        {
            return Available && (developerMode || Has(PermanentUpgrade.Heroism)) && path >= HeroPath.Defense && (int)path <= Heroism.Count && (Hero == HeroPath.None || Hero == path) &&
                HeroLevel < Heroism.MaxLevel && (developerMode || Checkers >= Heroism.Price(HeroLevel + 1));
        }

        public bool BuyHero(HeroPath path, bool developerMode = false)
        {
            int debit = developerMode ? 0 : Heroism.Price(HeroLevel + 1);
            return CanBuyHero(path, developerMode) && Commit(Checkers - debit,
                Upgrades, unlocked, paid, path, HeroLevel + 1, heroSpent + debit);
        }

        public bool ResetHero()
        {
            return Available && Hero != HeroPath.None && Commit(
                (int)Math.Min(int.MaxValue, (long)Checkers + HeroRefund), Upgrades, unlocked, paid, HeroPath.None, 0, 0);
        }

        public bool OwesBossReward(RogueRun run)
        {
            int previous;
            paid.TryGetValue(run.Id, out previous);
            return Available && !run.DeveloperLoadout && !run.Game.DeveloperWin && run.WonRound && run.BossNumber > previous;
        }

        public bool OffersDifficulty(RogueRun run)
        {
            return Available && run != null && run.Id == unlockRun && run.Difficulty + 1 == UnlockedDifficulty &&
                run.BossNumber == RogueDifficulty.RequiredBossForNext(run.Difficulty) && run.WonRound;
        }

        private static bool MovedDuck(Game game)
        {
            DuckAction action;
            for (int i = 0; i < game.Moves.Count; i++)
                if (game.BeforeMoves[i].Side == 1 && game.DuckActionAt(i + 1, out action) && action.From >= 0) return true;
            return false;
        }

        private Journal ObserveRun(Game game, RogueRun run, HashSet<string> done)
        {
            if (run.UsedDeveloperMode) return Discoveries;
            bool won = run.Outcome == RoundOutcome.Win;
            bool boss = won && run.IsBoss;
            int challenges = RunMutatorRule.Catalog.Count(rule => rule.Challenge && run.HasMutator(rule.Id));
            if (run.HasMutator(RunMutator.SecondDuck)) challenges++;
            bool lostPiece = game.ScoreHistory.Any(score => score.Side == -1 && score.Reason == ScoreReason.Capture);
            if ((run.SharedChallenges ? run.ChosenMutators : run.Mutators) != RunMutator.None && run.Played > 0) done.Add("rules");
            bool movedDuck = MovedDuck(game);
            if (movedDuck) done.Add("duckmove");
            if (run.Played > 0 && run.Strategies.Any()) done.Add("strategy");
            if (run.TotalCoins >= 50) done.Add("hoard");
            if (won) done.Add("victory");
            if (won && run.Played <= 5) done.Add("fast");
            if (won && run.Remaining == 1) done.Add("lastmove");
            if (won && !lostPiece) done.Add("flawless");
            if (won && run.HasMutator(RunMutator.Fog)) done.Add("fogwin");
            if (won && run.HasMutator(RunMutator.Disguise)) done.Add("maskwin");
            if (won && run.HasMutator(RunMutator.Stones)) done.Add("stoneswin");
            if (won && run.HasMutator(RunMutator.SecondDuck)) done.Add("duckwin");
            if (won && run.HasMutator(RunMutator.ShortClock)) done.Add("clockwin");
            if (won && run.HasMutator(RunMutator.EnemyPawns)) done.Add("wallwin");
            if (won && run.HasMutator(RunMutator.CostlyLoss) && !lostPiece) done.Add("pricewin");
            if (won && run.HasMutator(RunMutator.WinTax)) done.Add("taxwin");
            if (won && run.HasMutator(RunMutator.OneLife)) done.Add("riskwin");
            if (won && challenges >= 3) done.Add("threehard");
            if (won && challenges >= 5) done.Add("fivehard");
            if (won && run.HasMutator(RunMutator.Fog) && run.HasMutator(RunMutator.Disguise)) done.Add("blind");
            if (won && run.Opponent >= RogueAi.Professional) done.Add("captain");
            if (won && run.Opponent == RogueAi.Grandmaster) done.Add("general");
            if (won && run.ScoreMultiplier >= 5m) done.Add("scorefive");
            if (boss && run.Difficulty == 2) done.Add("boss2");
            if (boss && run.Difficulty == 3) done.Add("boss3");
            if (boss && run.Difficulty == 4) done.Add("boss4");
            if (boss && run.Difficulty == 5) done.Add("boss5");
            if (boss && run.HasMutator(RunMutator.EnemyKnight)) done.Add("twins");
            if (boss && run.HasMutator(RunMutator.OneLife)) done.Add("iron");
            if (boss && run.HasMutator(RunMutator.Fog)) done.Add("fogboss");
            if (boss && run.Opponent == RogueAi.Grandmaster && challenges >= 3) done.Add("royal");
            return Exploration.Run(Discoveries, game, run, done, won, boss, lostPiece, challenges, movedDuck);
        }

        public ProgressNotice Observe(Game game, RogueRun run, int humanSide)
        {
            if (!Available || game == null || game.DeveloperWin || (run != null && run.DeveloperLoadout)) return null;
            var done = new HashSet<string>(unlocked);
            int tokens = 0;
            int tier = UnlockedDifficulty;
            Guid unlockedBy = unlockRun;
            var rewards = paid;
            if (game.ScoreHistory.Any(s => s.Reason == ScoreReason.Capture && (humanSide == 0 || s.Side == humanSide))) done.Add("capture");
            Journal next;
            if (run == null) next = Exploration.Classic(Discoveries, game, humanSide, done);
            else
            {
                next = ObserveRun(game, run, done);
                int rooms = run.Room - 1 + (run.DraftRoute && run.Outcome != RoundOutcome.None && !run.Finished ? 1 : 0);
                if (OwesBossReward(run))
                {
                    tokens = run.BossNumber;
                    rewards = new Dictionary<Guid, int>(paid);
                    rewards[run.Id] = run.BossNumber;
                    done.Add("five");
                    if (run.BossNumber == 1) done.Add("marshal");
                }
                if (run.Difficulty == tier && run.IsBoss && run.BossNumber == RogueDifficulty.RequiredBossForNext(tier) && run.WonRound)
                {
                    tier++;
                    unlockedBy = run.Id;
                }
                if (rooms >= 25) done.Add("room25");
                if (rooms >= 50) done.Add("room50");
                if (rooms >= 100) done.Add("room100");
                if (rooms == 50 && run.Lives == RogueRun.MaxLives) done.Add("perfect50");
                if (!run.InShop && run.Has(ShopItem.Rest) && game.Resigned && game.Moves.Count == 0) done.Add("nap");
            }
            next.CompleteCollections(done);
            var newAchievements = Progression.Achievements.Where(a => done.Contains(a.Id) && !unlocked.Contains(a.Id)).ToArray();
            bool notify = tokens != 0 || newAchievements.Length > 0 || tier != UnlockedDifficulty;
            if (!notify && next == Discoveries) return null;
            return Commit((int)Math.Min(int.MaxValue, (long)Checkers + tokens), Upgrades, done, rewards, Hero, HeroLevel, heroSpent, tier, unlockedBy, journal:next) && notify
                ? new ProgressNotice(tokens, newAchievements) : null;
        }

        private bool Commit(int balance, PermanentUpgrade upgrades, HashSet<string> done, Dictionary<Guid, int> rewards,
            HeroPath hero, int level, int spent, int tier = 0, Guid unlockedBy = default(Guid),
            int? ranks = null, Dictionary<Guid, int> visits = null, Journal? journal = null)
        {
            if (tier == 0) { tier = UnlockedDifficulty; unlockedBy = unlockRun; }
            int trained = ranks ?? ForgeRanks;
            visits = visits ?? forgeVisits;
            var updatedJournal = journal ?? Discoveries;
            var lines = new[] { "chess-progress:7", string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5} {6:N} {7}",
                    balance, (int)upgrades, (int)hero, level, spent, tier, unlockedBy, trained), updatedJournal.Encode() }
                .Concat(done.OrderBy(id => id).Select(id => "A " + id))
                .Concat(rewards.OrderBy(p => p.Key).Select(p => p.Key.ToString("N") + " " + p.Value.ToString(CultureInfo.InvariantCulture)).Select(s => "B " + s))
                .Concat(visits.OrderBy(p => p.Key).Select(p => string.Format(CultureInfo.InvariantCulture, "F {0:N} {1}", p.Key, p.Value)));
            if (!PlayerProfiles.WriteFile(path, lines)) return false;
            Discoveries = updatedJournal;
            Checkers = balance; Upgrades = upgrades; unlocked = done; paid = rewards; Hero = hero; HeroLevel = level; heroSpent = spent;
            UnlockedDifficulty = tier; unlockRun = unlockedBy;
            ForgeRanks = trained; forgeVisits = visits;
            return true;
        }
    }
}
