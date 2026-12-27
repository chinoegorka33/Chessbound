using System;
using System.IO;
using System.Linq;
using System.Security;
using System.Globalization;

namespace ClassicChess
{
    internal sealed class GameSave
    {
        private const string Version = "chess-2.0:1";
        private const string ClassicVersion = "chess-2.0:2";
        private const string SeriesVersion = "chess-2.0:3";
        private const string ProfileRunVersion = "chess-rogue:24";
        private const string WideProfileRunVersion = "chess-rogue:25";
        private const string TrainingRunVersion = "chess-rogue:26";
        private const string WideTrainingRunVersion = "chess-rogue:27";
        private const string WideMutatorRunVersion = "chess-rogue:23";
        private const string MutatorRunVersion = "chess-rogue:22";
        private const string PreviousWideMutatorRunVersion = "chess-rogue:21";
        private const string PreviousMutatorRunVersion = "chess-rogue:20";
        private const string WideStrategyRunVersion = "chess-rogue:19";
        private const string StrategyRunVersion = "chess-rogue:18";
        private const string WideRunVersion = "chess-rogue:17";
        private const string RunVersion = "chess-rogue:16";
        private const string FormationRunVersion = "chess-rogue:15";
        private const string ShopRefreshRunVersion = "chess-rogue:14";
        private const string TieredShopRunVersion = "chess-rogue:13";
        private const string RoundRulesRunVersion = "chess-rogue:12";
        private const string DeveloperRunVersion = "chess-rogue:11";
        private const string BossHistoryRunVersion = "chess-rogue:10";
        private const string DifficultyRunVersion = "chess-rogue:9";
        private const string HeroRunVersion = "chess-rogue:8";
        private const string PermanentRunVersion = "chess-rogue:7";
        private const string EquipmentRunVersion = "chess-rogue:6";
        private const string BasicShopRunVersion = "chess-rogue:5";
        private const string LivesRunVersion = "chess-rogue:4";
        private const string ResignationRunVersion = "chess-rogue:3";
        private const string PreviousRunVersion = "chess-rogue:2";
        private const string LegacyRunVersion = "chess-rogue:1";
        private readonly string path;
        private readonly bool keepCompleted;
        public bool Exists { get { return File.Exists(path); } }
        public bool Failed { get; private set; }

        public GameSave(string path, bool keepCompleted = false)
        {
            this.path = path;
            this.keepCompleted = keepCompleted;
        }

        public static GameSave ForPlayer()
        {
            return new GameSave(Path.Combine(GameFiles.Saves, "game.txt"));
        }

        public GameSave ForRun()
        {
            return new GameSave(Path.Combine(Path.GetDirectoryName(path), "rogue-" + Path.GetFileName(path)));
        }

        public GameSave ForSlot(int index)
        {
            return new GameSave(path + ".slot" + index, true);
        }

        public MatchArchive Archive() { return new MatchArchive(path + ".archive"); }

        // Retain the empty slot marker so migration cannot import the old save again.
        public void MarkSlotEmpty() { WriteLines(new[] { "chess-slot:empty" }); }

        public Game Load()
        {
            var match = LoadClassic();
            return match == null ? null : match.Game;
        }

        public ClassicMatch LoadClassic()
        {
            return Read(ReadClassic);
        }

        public RogueRun LoadRun()
        {
            return Read(file =>
            {
                var version = file.ReadLine();
                bool march=version?.EndsWith("+march1",StringComparison.Ordinal)==true;
                if(march) version=version[..^7];
                bool royal=version?.EndsWith("+royal1",StringComparison.Ordinal)==true;
                if(royal) version=version[..^7];
                bool spin = version?.EndsWith("+spin",StringComparison.Ordinal)==true;
                if (spin) version=version[..^5];
                bool court = version?.EndsWith("+court",StringComparison.Ordinal)==true;
                if (court) version=version[..^6];
                bool market = version?.EndsWith("+bazaar",StringComparison.Ordinal)==true;
                if (market) version=version[..^7];
                bool graduated = version?.EndsWith("+tiers", StringComparison.Ordinal) == true;
                if (graduated) version = version[..^6];
                bool crowns = version?.EndsWith("+crowns", StringComparison.Ordinal) == true;
                if (crowns) version = version[..^7];
                bool council = version?.EndsWith("+council", StringComparison.Ordinal) == true;
                if (council) version = version[..^8];
                bool draft = version?.EndsWith("+draft", StringComparison.Ordinal) == true;
                if (council && !draft || graduated && !council) return null;
                if (draft) version = version[..^6];
                bool enemyForms = version?.EndsWith("+temper", StringComparison.Ordinal) == true;
                if (enemyForms) version = version[..^7];
                const string rectangularSuffix = "+13x10";
                bool rectangular = version?.EndsWith(rectangularSuffix,StringComparison.Ordinal) == true;
                if (rectangular) version = version.Substring(0,version.Length-rectangularSuffix.Length);
                bool tracksTraining = version == TrainingRunVersion || version == WideTrainingRunVersion;
                bool profileUnlocks = tracksTraining || version == ProfileRunVersion || version == WideProfileRunVersion;
                bool previousMutatorRules = version == PreviousMutatorRunVersion || version == PreviousWideMutatorRunVersion;
                bool hasMutators = profileUnlocks || previousMutatorRules || version == MutatorRunVersion || version == WideMutatorRunVersion;
                bool hasStrategies = hasMutators || version == StrategyRunVersion || version == WideStrategyRunVersion;
                int size = version == WideRunVersion || version == WideStrategyRunVersion || version == WideMutatorRunVersion ||
                    version == PreviousWideMutatorRunVersion || version == WideProfileRunVersion || version == WideTrainingRunVersion ?
                    (rectangular ? Position.BattleSize : Position.RogueSize) : Position.ClassicSize;
                if (rectangular && size != Position.BattleSize) return null;
                bool tracksTutorial = hasStrategies || version == RunVersion || version == WideRunVersion;
                bool spreadFormation = tracksTutorial || version == FormationRunVersion;
                bool hasShopRefresh = spreadFormation || version == ShopRefreshRunVersion;
                bool tieredShop = hasShopRefresh || version == TieredShopRunVersion;
                bool newRoundRules = tieredShop || version == RoundRulesRunVersion;
                bool hasDeveloperLoadout = newRoundRules || version == DeveloperRunVersion;
                bool hasBossMoveHistory = hasDeveloperLoadout || version == BossHistoryRunVersion;
                bool hasDifficulty = hasBossMoveHistory || version == DifficultyRunVersion;
                bool hasHero = hasDifficulty || version == HeroRunVersion;
                bool hasPermanent = hasHero || version == PermanentRunVersion;
                bool hasEquipment = hasPermanent || version == EquipmentRunVersion;
                bool hasShop = hasEquipment || version == BasicShopRunVersion;
                bool hasLives = hasShop || version == LivesRunVersion;
                bool hasResignation = hasLives || version == ResignationRunVersion;
                if (!hasResignation && version != PreviousRunVersion && version != LegacyRunVersion) return null;
                bool legacy = version == LegacyRunVersion;
                string header = file.ReadLine();
                string[] fields = header == null ? new string[0] : header.Split(' ');
                int seed, round, moves;
                decimal points;
                int visits = 0;
                if (draft && (!tracksTraining || !rectangular || fields.Length != (council ? 42 : 41) ||
                    !int.TryParse(fields[40], out visits) || visits < 0 || visits > 3)) return null;
                if (fields.Length != (council ? 42 : draft ? 41 : tracksTraining ? 40 : profileUnlocks ? 38 : hasMutators ? 37 : hasStrategies ? 36 : tracksTutorial ? 35 : hasShopRefresh ? 33 : tieredShop ? 32 : hasDeveloperLoadout ? 31 : hasBossMoveHistory ? 30 : hasDifficulty ? 28 : hasHero ? 25 : hasPermanent ? 22 : hasEquipment ? 21 : hasShop ? 15 : hasLives ? 13 : legacy ? 4 : 7) || !int.TryParse(fields[0], out seed) || seed < 0 ||
                    !int.TryParse(fields[1], out round) || round < 1 || round > 100000 ||
                    !decimal.TryParse(fields[2], NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture, out points) || points < -300000000 || points > 300000000 ||
                    (!tieredShop && points * 2 != decimal.Truncate(points * 2)) ||
                    !int.TryParse(fields[3], out moves) || moves < 0 || moves > 10000000) return null;
                int wins = round - 1, coins = 0, outcome = 0;
                if (!legacy && (!int.TryParse(fields[4], out wins) || wins < 0 || wins >= round ||
                    !int.TryParse(fields[5], out coins) || coins < 0 || coins > RogueRun.MaxCoins ||
                    !int.TryParse(fields[6], out outcome) || outcome < 0 || outcome > 3)) return null;
                int lives = RogueRun.MaxLives, stalemates = round > 1 && outcome == (int)RoundOutcome.Stalemate ? 1 : 0;
                int losses = round > 1 && outcome == (int)RoundOutcome.Loss ? 1 : 0;
                bool pendingStalemate = false, incomplete = wins + stalemates + losses < round - 1;
                Guid id = Guid.Empty;
                if (hasLives)
                {
                    if (!int.TryParse(fields[7], out lives) || lives < 1 || lives > RogueRun.MaxLives ||
                        (fields[8] != "0" && fields[8] != "1") ||
                        !int.TryParse(fields[9], out stalemates) || stalemates < 0 || stalemates >= round ||
                        !int.TryParse(fields[10], out losses) || losses < 0 || losses >= round || wins + stalemates + losses >= round ||
                        !Guid.TryParseExact(fields[11], "N", out id) || id == Guid.Empty ||
                        (fields[12] != "0" && fields[12] != "1")) return null;
                    pendingStalemate = fields[8] == "1";
                    incomplete = fields[12] == "1";
                }
                int purchases = 0;
                bool shopping = hasShop && fields[13] == "1";
                bool legacyEncounter = !hasEquipment || fields[15] == "1";
                if (hasShop && ((fields[13] != "0" && fields[13] != "1") ||
                    !int.TryParse(fields[14], out purchases) || purchases < 0 || purchases > (int)RogueShop.AllItems ||
                    ((shopping || purchases != 0) && (draft ? visits == 0 || round <= 1 : !RogueRun.ShopPrecedes(round, legacyEncounter, tieredShop))))) return null;
                if (!hasEquipment && shopping && purchases == 0 && RogueRun.ShopPrecedes(round)) legacyEncounter = false;
                var equipment = new RogueEquipment();
                int lastReward = int.MinValue;
                if (hasEquipment)
                {
                    if ((fields[15] != "0" && fields[15] != "1") || !ReadSquare(fields[16], size, out equipment.Forge) ||
                        !ReadSquare(fields[17], size, out equipment.Crest) || !ReadSquare(fields[18], size, out equipment.Bounty) ||
                        !ReadRecruits(fields[19], equipment, tieredShop ? 15 : RogueShop.MaxRecruits, council) ||
                        ((purchases & (int)ShopItem.Recruit) != 0 && equipment.Recruits.Count == 0) ||
                        !int.TryParse(fields[20], out lastReward) || lastReward < (tieredShop ? -45 : 0) ||
                        lastReward > (tieredShop ? 50400 : 40)) return null;
                }
                int upgrades = 0;
                if (hasPermanent && (!int.TryParse(fields[21], out upgrades) || upgrades < 0 || upgrades > Progression.UpgradeMask)) return null;
                int hero = 0, heroLevel = 0, bossStartRound = round + 1;
                if (hasHero && (!int.TryParse(fields[22], out hero) || !int.TryParse(fields[23], out heroLevel) ||
                    !Heroism.Valid(hero, heroLevel) || !crowns && hero == (int)HeroPath.Marshal || !int.TryParse(fields[24], out bossStartRound) ||
                    bossStartRound < 0 || bossStartRound > round + 1)) return null;
                int difficulty = 0, ai = 0;
                string reserves = "-";
                if (hasDeveloperLoadout && fields[30] != "0" && fields[30] != "1") return null;
                bool developerLoadout = hasDeveloperLoadout && fields[30] == "1";
                if (hasDifficulty)
                {
                    if (!int.TryParse(fields[25], out difficulty) || difficulty < 0 || difficulty > RogueDifficulty.MaxLevel ||
                        !int.TryParse(fields[26], out ai) || ai < 0 || ai > (int)RogueAi.Grandmaster ||
                        (difficulty == 0) != (ai == 0) || (!developerLoadout && !draft && heroLevel > RogueDifficulty.HeroCap(difficulty)) ||
                        (difficulty > 0 && legacyEncounter)) return null;
                    reserves = fields[27];
                    if (reserves != "-" && (difficulty < 2 || reserves.Length == 0 ||
                        reserves.Length > RogueDifficulty.MaxEnemies - 1 ||
                        reserves.Any(c => c < '1' || c > '5' || (difficulty == 2 && c != '1')))) return null;
                }
                int bossMoves = 0, bossWins = 0;
                if (hasBossMoveHistory && (!int.TryParse(fields[28], out bossMoves) || bossMoves < 0 || bossMoves > moves ||
                    !int.TryParse(fields[29], out bossWins) || bossWins < 0 || bossWins > wins ||
                    (!draft && bossWins > Math.Max(0, (round - 2) / 8)) || bossMoves < bossWins || (bossWins == 0 && bossMoves != 0))) return null;
                bool modern = tieredShop && difficulty > 0;
                if (draft && (!modern || round == 1 && visits != 0 || visits >= round)) return null;
                int tutorial = 0;
                if (tracksTutorial && (!int.TryParse(fields[33], out tutorial) || tutorial < 0 || tutorial > RogueTutorial.Completed ||
                    tutorial != 0 && (difficulty != 1 || ai != (int)RogueAi.Beginner || developerLoadout) ||
                    (fields[34] != "0" && fields[34] != "1"))) return null;
                if (tieredShop && (!ReadTieredEquipment(fields[31], equipment, size) || lives > RogueRun.MaxLives - equipment.HeartLimitLoss)) return null;
                if (hasShopRefresh && (!ReadShopRefresh(fields[32], equipment, purchases) ||
                    equipment.ShopRefreshes != 0 && !modern ||
                    equipment.PinnedOffers.Count > (developerLoadout ? RogueDifficulty.MaxLevel : difficulty) + 1)) return null;
                if (hasEquipment && !legacyEncounter && !modern &&
                    (!TargetMatches(equipment.Forge, purchases, ShopItem.Reinforce) || !TargetMatches(equipment.Crest, purchases, ShopItem.Crest) ||
                    !TargetMatches(equipment.Bounty, purchases, ShopItem.Bounty))) return null;
                int strategyStart = tracksTutorial && difficulty > 0 ? RogueStrategy.Milestones.FirstOrDefault(stage => stage > round) : 0;
                RogueStrategy[] strategies = null;
                int mutatorBits = 0;
                string forgeData=null;
                if(profileUnlocks && fields[37].Contains("~")){var parts=fields[37].Split('~'); if(parts.Length!=2)return null;fields[37]=parts[0];forgeData=parts[1];}
                bool forgeVisited = profileUnlocks && fields[37] == "1";
                if(tracksTraining && fields[39].Contains("~")){var parts=fields[39].Split('~'); if(parts.Length!=2)return null;fields[39]=parts[0];forgeData=parts[1];}
                int ranks = ForgeTraining.Legacy, startRanks = ForgeTraining.Legacy;
                if (tracksTraining && (!int.TryParse(fields[38], out ranks) || !ForgeTraining.Valid(ranks) ||
                    !int.TryParse(fields[39], out startRanks) || !ForgeTraining.Valid(startRanks) ||
                    (!forgeVisited && ranks != startRanks) || ForgeTraining.Pieces.Any(kind =>
                        ForgeTraining.Level(ranks, kind) < ForgeTraining.Level(startRanks, kind)))) return null;
                // Before the skill tree all drafted runs had access to common strategies and the forge.
                bool originalDraft = draft && (!council || fields[41].Split(':').Length == 5);
                if (originalDraft)
                {
                    upgrades |= (int)(PermanentUpgrade.CommonStrategy | PermanentUpgrade.Forge);
                    if (heroLevel > 0) upgrades |= (int)PermanentUpgrade.Heroism;
                    visits = Math.Min(visits, 1);
                }
                bool forgeRoom = draft ||
                    RogueRun.IsForgeBattle(round) && ((PermanentUpgrade)upgrades & PermanentUpgrade.Forge) != 0;
                if (profileUnlocks && (fields[37] != "0" && !forgeVisited || forgeVisited && (shopping || !forgeRoom))) return null;
                ShopRarity? cap = profileUnlocks ? Progression.StrategyCap((PermanentUpgrade)upgrades) : ShopRarity.Legendary;
                int rolledBits=0, rerolls=0;
                if (spin)
                {
                    if(!court || !graduated || !hasMutators) return null;
                    var parts=fields[36].Split('~');
                    if(parts.Length!=3 || !int.TryParse(parts[1],NumberStyles.None,CultureInfo.InvariantCulture,out rolledBits) ||
                        !int.TryParse(parts[2],NumberStyles.None,CultureInfo.InvariantCulture,out rerolls) || rerolls>5) return null;
                    fields[36]=parts[0];
                }
                if (hasMutators && (!int.TryParse(fields[36], NumberStyles.None, CultureInfo.InvariantCulture, out mutatorBits) ||
                    !RunMutatorRule.Valid((RunMutator)mutatorBits, difficulty) ||
                    ((RunMutator)mutatorBits & RunMutator.OneLife) != 0 && lives != 1)) return null;
                if (!court && graduated && ((RunMutator)mutatorBits & RogueDifficulty.RequiredRules(difficulty)) != RogueDifficulty.RequiredRules(difficulty)) return null;
                if ((rolledBits & mutatorBits)!=rolledBits || !RunMutatorRule.Valid((RunMutator)(mutatorBits & ~rolledBits),difficulty)) return null;
                if (hasMutators && fields[35] == "-") strategyStart = 0;
                else if (hasStrategies && (!cap.HasValue || !RogueRun.ReadStrategies(fields[35], seed, round, out strategyStart, out strategies,
                    cap.Value, draft, court))) return null;
                if (profileUnlocks && strategyStart != (cap.HasValue ? (draft ? 2 : 1) : 0)) return null;
                string stock = market ? file.ReadLine() : null;
                string state=royal?file.ReadLine():null;
                string campaign=march?file.ReadLine():null;
                if(march && (!royal || campaign==null)) return null;
                if(royal && (!spin || !market || state==null)) return null;
                if (market && (!draft || stock==null)) return null;
                var run = new RogueRun(seed, round, points, moves, wins, coins, (RoundOutcome)outcome,
                    lives, pendingStalemate, stalemates, losses, id, incomplete, shopping, (ShopItem)purchases, legacyEncounter, equipment,
                    lastReward, (PermanentUpgrade)upgrades, (HeroPath)hero, heroLevel, bossStartRound, difficulty, (RogueAi)ai,
                    reserves == "-" ? null : reserves.Select(c => (Kind)(c - '0')), bossMoves, bossWins,
                    version == DifficultyRunVersion && difficulty > 0 && !shopping, developerLoadout,
                    usesPreviousRoundRules: !newRoundRules && !shopping, usesPreviousShopRules: !tieredShop,
                    usesPreviousFormation: !spreadFormation, tutorialLesson: tutorial, usedDeveloperMode: tracksTutorial && fields[34] == "1",
                    boardSize: size, strategyStartRound: strategyStart, selectedStrategies: strategies, mutators: (RunMutator)(mutatorBits & ~rolledBits),
                    previousMutatorRules: previousMutatorRules, usesProfileUnlocks: profileUnlocks, forgeVisited: forgeVisited,
                    forgeRanks: ranks, forgeStartRanks: startRanks, forgeData:forgeData, legacyEnemyRoom: !enemyForms && bossWins > 0 && !shopping,
                    draftRoute: draft, shopVisits: visits, councilData: council ? fields[41] : null, oldDraft: draft && !council,
                    replayForgeForms: file.Peek() >= 0, legacyHero: !crowns && file.Peek() >= 0, graduatedDifficulty: graduated,
                    newCourt: court, legacyPromotion: market ? stock.StartsWith("market 0 ",StringComparison.Ordinal) : file.Peek()>=0,
                    sharedChallenges:spin, draftRollsUsed:rerolls,crownData:state);
                if(spin && (int)run.MandatoryRules!=rolledBits) return null;
                if (market && !run.ReadMarket(stock)) return null;
                if(march && !run.ReadMarch(campaign)) return null;
                if (draft && (visits > run.VisitLimit || bossWins > run.PossibleBossWins || forgeVisited && (!run.ForgeDue || !run.ForgeUnlocked))) return null;
                if (draft && (run.DeploymentCost > run.ArmyLimit || ArmyDraft.Load(run.Game.InitialPosition) > run.ArmyLimit))
                    return null;
                if (run.PendingStrategy)
                    return !forgeVisited && purchases == 0 && equipment.ShopRefreshes == 0 && file.ReadLine() == null ? run : null;
                if (purchases != 0 && (run.Shop == null || (purchases & ~run.Shop.Stock.Sum(offer => (int)offer.Item)) != 0)) return null;
                if (equipment.ShopRefreshes > 0 && (run.Shop == null ||
                    equipment.PinnedOffers.Any(pin => !run.Shop.Stock.Any(offer => offer.Item == pin.Key && offer.Rarity == pin.Value)))) return null;
                if (modern && !ValidTieredTargets(run)) return null;
                if (!modern && run.Shop != null &&
                    (equipment.Forge >= 0 && !IsTarget(run.Shop, ShopItem.Reinforce, equipment.Forge) ||
                    equipment.Crest >= 0 && !IsTarget(run.Shop, ShopItem.Crest, equipment.Crest) ||
                    equipment.Bounty >= 0 && !IsTarget(run.Shop, ShopItem.Bounty, equipment.Bounty))) return null;
                if (shopping || run.PendingForge || run.PendingCouncil) return file.ReadLine() == null ? run : null;
                while (run.Outcome == RoundOutcome.None)
                {
                    string moveId = file.ReadLine();
                    if (moveId == null) return run;
                    if (moveId == "dev-win" && hasDifficulty)
                    {
                        run.Game.WinForTesting();
                        return file.ReadLine() == null ? run : null;
                    }
                    if (moveId == "resign" && hasResignation)
                    {
                        run.Game.Resign(1);
                        return file.ReadLine() == null ? run : null;
                    }
                    if (march && moveId.StartsWith("rally ",StringComparison.Ordinal))
                    {
                        if(!ReadSquare(moveId[6..],size,out int square) || !run.Rally(square,()=>true)) return null;
                        continue;
                    }
                    if (market && moveId.StartsWith("die ",StringComparison.Ordinal))
                    {
                        string[] action=moveId[4..].Split(' ');
                        int target=-1;
                        if (action.Length>2 || !int.TryParse(action[0],NumberStyles.None,CultureInfo.InvariantCulture,out int idDie) ||
                            action.Length==2 && (!ReadSquare(action[1],size,out target) || target<0) ||
                            !run.Roll(idDie,()=>true,target)) return null;
                        continue;
                    }
                    if (hasHero && moveId.StartsWith("hero ", StringComparison.Ordinal))
                    {
                        int target;
                        if (!ReadSquare(moveId.Substring(5), size, out target) || !run.Game.ActivateHero(target)) return null;
                        continue;
                    }
                    if (hasHero && moveId == "skip")
                    {
                        if (!run.Game.SkipBonus()) return null;
                        continue;
                    }
                    if (hasMutators && moveId.StartsWith("duck ", StringComparison.Ordinal))
                    {
                        var action = moveId.Split(' ');
                        int from, to;
                        if (action.Length != 3 || !ReadSquare(action[1], size, out from) || !ReadSquare(action[2], size, out to) ||
                            !run.Game.TryDuckAction(from, to)) return null;
                        continue;
                    }
                    if (!PlaySavedMove(run.Game, moveId)) return null;
                }
                return file.ReadLine() == null ? run : null;
            });
        }

        private static bool ReadSquare(string value, int size, out int square) { return int.TryParse(value, out square) && square >= -1 && square < Position.SquareCountFor(size); }

        private static bool TargetMatches(int square, int purchases, ShopItem item) { return (square >= 0) == ((purchases & (int)item) != 0); }

        private static bool IsTarget(RogueShop shop, ShopItem item, int square)
        {
            var offer = shop.Stock.FirstOrDefault(entry => entry.Item == item);
            return offer != null && shop.Choices(offer).Any(choice => choice.Value == square);
        }

        private static bool ValidTieredTargets(RogueRun run)
        {
            var gear = run.Equipment;
            if (gear.Forge != -1) return false;
            var offers = run.Shop == null ? new ShopOffer[0] : run.Shop.Stock;
            var crest = offers.FirstOrDefault(offer => offer.Item == ShopItem.Crest);
            bool chooseCrest = run.Has(ShopItem.Crest) && crest != null && crest.RequiresChoice;
            if ((gear.Crest >= 0) != chooseCrest ||
                !TargetMatches(gear.Bounty, (int)run.Purchased, ShopItem.Bounty) ||
                !TargetMatches(gear.ForgePlan, (int)run.Purchased, ShopItem.Reinforce)) return false;
            if (gear.Crest >= 0 && !IsTarget(run.Shop, ShopItem.Crest, gear.Crest) ||
                gear.Bounty >= 0 && !IsTarget(run.Shop, ShopItem.Bounty, gear.Bounty) ||
                gear.ForgePlan >= 0 && !IsTarget(run.Shop, ShopItem.Reinforce, gear.ForgePlan)) return false;
            var recruit = offers.FirstOrDefault(offer => offer.Item == ShopItem.Recruit);
            if (run.Has(ShopItem.Recruit) && (recruit == null || gear.RecruitTiers.Last() != recruit.Rarity ||
                !IsTarget(run.Shop, ShopItem.Recruit, (int)gear.Recruits.Last()))) return false;
            return !gear.RestScore || run.Has(ShopItem.Rest) && offers.Any(offer => offer.Item == ShopItem.Rest && offer.Rarity == ShopRarity.Uncommon);
        }

        private static bool ReadTieredEquipment(string value, RogueEquipment equipment, int size)
        {
            string[] parts = value.Split(':');
            if (parts.Length != 5 || !int.TryParse(parts[0], out equipment.HeartLimitLoss) ||
                equipment.HeartLimitLoss < 0 || equipment.HeartLimitLoss > 2 ||
                (parts[1] != "0" && parts[1] != "1") || (parts[2] != "0" && parts[2] != "1") ||
                !int.TryParse(parts[3], out equipment.ForgePlan) || equipment.ForgePlan < -1 || equipment.ForgePlan >= (1 << (size == Position.BattleSize ? 20 : size == Position.RogueSize ? 18 : 17))) return false;
            equipment.ExtraHeart = parts[1] == "1";
            equipment.RestScore = parts[2] == "1";
            if (parts[4] == "-") return equipment.Recruits.Count == 0;
            if (parts[4].Length != equipment.Recruits.Count || parts[4].Any(c => c < '0' || c > '4')) return false;
            foreach (char c in parts[4]) equipment.RecruitTiers.Add((ShopRarity)(c - '0'));
            return true;
        }

        private static bool ReadShopRefresh(string value, RogueEquipment equipment, int purchases)
        {
            string[] parts = value.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out equipment.ShopRefreshes)) return false;
            if (parts[1] == "-") return true;
            if (equipment.ShopRefreshes == 0 || parts[1].Length is not (12 or 14)) return false;
            // A refresh can retain one unpurchased offer in addition to all purchases.
            bool reserved = false;
            for (int i = 0; i < parts[1].Length; i++)
            {
                char code = parts[1][i];
                if (code == '-') continue;
                if (code < '0' || code > '4') return false;
                if ((purchases & (1 << i)) == 0)
                {
                    if (reserved) return false;
                    reserved = true;
                }
                equipment.PinnedOffers.Add((ShopItem)(1 << i), (ShopRarity)(code - '0'));
            }
            return true;
        }

        private static string WriteShopRefresh(RogueEquipment equipment)
        {
            string pinned = equipment.PinnedOffers.Count == 0 ? "-" : new string(Enumerable.Range(0, ShopCatalog.Items.Count()).Select(i =>
            {
                ShopRarity rarity;
                return equipment.PinnedOffers.TryGetValue((ShopItem)(1 << i), out rarity) ? (char)('0' + (int)rarity) : '-';
            }).ToArray());
            return equipment.ShopRefreshes.ToString(CultureInfo.InvariantCulture) + ":" + pinned;
        }

        private static bool ReadRecruits(string value, RogueEquipment equipment, int max, bool council)
        {
            if (value == "-") return true;
            if (value.Length == 0 || value.Length > max || value.Any(c => c < '1' || c > (council ? '5' : '4'))) return false;
            foreach (char c in value) equipment.Recruits.Add((Kind)(c - '0'));
            return true;
        }

        private T Read<T>(Func<StreamReader, T> read) where T : class
        {
            try
            {
                if (!File.Exists(path)) return null;
                using (var file = new StreamReader(path)) return read(file);
            }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
            catch (Exception error)
            {
                if (!IsFileError(error)) throw;
                Failed = true;
                return null;
            }
        }

        private ClassicMatch ReadClassic(StreamReader file)
        {
            string version = file.ReadLine();
            bool series = version == SeriesVersion;
            if (version != Version && version != ClassicVersion && !series) return null;
            var match = new ClassicMatch(historyIncomplete: true);
            if (version == ClassicVersion || series)
            {
                string header = file.ReadLine();
                string[] fields = header == null ? new string[0] : header.Split(' ');
                int round, minutes;
                long white, black;
                if (fields.Length != (series ? 8 : 4) || !int.TryParse(fields[0], out round) || round < 1 || round > 100000 ||
                    !int.TryParse(fields[1], out minutes) || !ClassicMatch.TimeControls.Contains(minutes) ||
                    !long.TryParse(fields[2], out white) || white < 0 || white > minutes * 60000L ||
                    !long.TryParse(fields[3], out black) || black < 0 || black > minutes * 60000L) return null;
                int level = 0;
                Guid matchId = Guid.Empty;
                long elapsed = 2 * minutes * 60000L - white - black;
                ClassicStats previous = new ClassicStats();
                if (series && (!int.TryParse(fields[4], out level) || level < 0 || level > (int)AiLevel.Cheater ||
                    !Guid.TryParseExact(fields[5], "N", out matchId) || matchId == Guid.Empty ||
                    !long.TryParse(fields[6], out elapsed) || elapsed < 0 || elapsed > 100000000000000L ||
                    (fields[7] != "0" && fields[7] != "1") ||
                    !ClassicStats.Read(file.ReadLine(), out previous) || previous.Rounds >= round)) return null;
                match = new ClassicMatch(minutes, round, white: white, black: black, level: (AiLevel)level,
                    previous: previous, id: matchId, elapsed: elapsed,
                    historyIncomplete: series ? fields[7] == "1" : round > 1 || minutes == 0);
            }
            Game game = match.Game;
            string id;
            while ((id = file.ReadLine()) != null)
            {
                if (id == "dev-win" && series && keepCompleted && !game.Finished)
                {
                    game.WinForTesting();
                    return file.ReadLine() == null ? match : null;
                }
                if ((id == "resign" || (series && (id == "resign 1" || id == "resign -1"))) && keepCompleted && !game.Finished)
                {
                    game.Resign(id == "resign 1" ? 1 : id == "resign -1" ? -1 : 0);
                    return file.ReadLine() == null ? match : null;
                }
                if (id == "timeout" && keepCompleted && match.Timed && !game.Finished &&
                    (game.Position.Side == 1 ? match.WhiteTime : match.BlackTime) == 0)
                {
                    game.Flag();
                    return file.ReadLine() == null ? match : null;
                }
                if (game.Finished || game.Moves.Count >= 18000 || !PlaySavedMove(game, id)) return null;
            }
            return game.Finished && !keepCompleted ? null : match;
        }

        private static bool PlaySavedMove(Game game, string id)
        {
            int index = game.Legal.FindIndex(candidate => Id(candidate, game.Position.Size) == id);
            if (index < 0) return false;
            game.Play(game.Legal[index]);
            return true;
        }

        public void Write(Game game)
        {
            WriteLines(game == null || (game.Finished && !keepCompleted) ? null
                : new[] { Version }.Concat(game.Moves.Select(move => Id(move, Position.ClassicSize))).Concat(game.Resigned ? new[] { "resign" } : Enumerable.Empty<string>()));
        }

        public void WriteClassic(ClassicMatch match)
        {
            if (match == null)
            {
                WriteLines(null);
                return;
            }
            var game = match.Game;
            WriteLines(new[]
            {
                SeriesVersion, string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5:N} {6} {7}",
                    match.Round, match.Minutes, match.WhiteTime, match.BlackTime, (int)match.Level, match.Id, match.Elapsed,
                    match.HistoryIncomplete ? 1 : 0),
                match.Previous.Serialize()
            }.Concat(game.Moves.Select(move => Id(move, Position.ClassicSize))).Concat(game.DeveloperWin ? new[] { "dev-win" } : game.Resigned ? new[] { "resign " + game.ResignedSide }
                : game.TimedOut ? new[] { "timeout" } : Enumerable.Empty<string>()));
        }

        public void WriteRun(RogueRun run)
        {
            bool market = run?.DraftRoute==true && (run.GraduatedDifficulty || run.Gambits.Count+run.Bag.Count+run.UsedDice.Count>0 ||
                run.FieldPromotion && run.Game.Moves.Count>0);
            // Keep the old version while replaying a room that started with its original limit.
            WriteLines(run == null ? null : new[]
            {
                (run.UsesForgeTraining ? (run.BoardSize != Position.ClassicSize ? WideTrainingRunVersion : TrainingRunVersion) :
                run.UsesProfileUnlocks ? (run.BoardSize != Position.ClassicSize ? WideProfileRunVersion : ProfileRunVersion) :
                run.Mutators != RunMutator.None ? (run.PreviousMutatorRules ?
                    (run.BoardSize != Position.ClassicSize ? PreviousWideMutatorRunVersion : PreviousMutatorRunVersion) :
                    (run.BoardSize != Position.ClassicSize ? WideMutatorRunVersion : MutatorRunVersion)) :
                    run.StrategyStartRound > 0 ? (run.BoardSize != Position.ClassicSize ? WideStrategyRunVersion : StrategyRunVersion) :
                    run.BoardSize != Position.ClassicSize ? WideRunVersion : run.UsesPreviousMoveBudget ? DifficultyRunVersion : run.UsesPreviousRoundRules ? DeveloperRunVersion :
                    run.UsesPreviousShopRules ? RoundRulesRunVersion : run.UsesPreviousFormation ? ShopRefreshRunVersion : RunVersion) + (run.BoardSize == Position.BattleSize ? "+13x10" : "") +
                    (run.BossWins > 0 && !run.LegacyEnemyRoom ? "+temper" : "") + (run.DraftRoute ? "+draft+council" : "") +
                    (run.LegacyHero ? "" : "+crowns") + (run.GraduatedDifficulty ? "+tiers" : "") + (market ? "+bazaar" : "") +
                    (run.NewCourt ? "+court" : "") + (run.SharedChallenges ? "+spin" : "") + (run.CrownActive ? "+royal1" : "") + (run.OnMarch?"+march1":""),
                string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5} {6} {7} {8} {9} {10} {11:N} {12} {13} {14} {15} {16} {17} {18} {19} {20} {21} {22} {23} {24} {25} {26} {27}",
                    run.Seed, run.Round, run.PreviousPoints, run.PreviousMoves, run.Wins, run.Coins, (int)run.LastOutcome,
                    run.LivesBeforeRound, run.StalemateBeforeRound ? 1 : 0, run.PreviousStalemates, run.PreviousLosses,
                    run.Id, run.HistoryIncomplete ? 1 : 0, run.InShop ? 1 : 0, (int)run.Purchased,
                    run.LegacyEncounter ? 1 : 0, run.Equipment.Forge, run.Equipment.Crest, run.Equipment.Bounty,
                    run.Equipment.Recruits.Count == 0 ? "-" : string.Concat(run.Equipment.Recruits.Select(kind => ((int)kind).ToString(CultureInfo.InvariantCulture))),
                    run.LastReward, (int)run.Upgrades, (int)run.Hero, run.HeroLevel, run.BossStartRound, run.Difficulty, (int)run.Opponent,
                    run.EnemyReserves.Count == 0 ? "-" : string.Concat(run.EnemyReserves.Select(kind => ((int)kind).ToString(CultureInfo.InvariantCulture)))) +
                    (run.UsesPreviousMoveBudget ? "" : string.Format(CultureInfo.InvariantCulture, " {0} {1} {2}",
                        run.PreviousBossMoves, run.BossWins, run.DeveloperLoadout ? 1 : 0)) +
                    (run.UsesPreviousRoundRules || run.UsesPreviousShopRules ? "" : string.Format(CultureInfo.InvariantCulture, " {0}:{1}:{2}:{3}:{4}",
                        run.Equipment.HeartLimitLoss, run.Equipment.ExtraHeart ? 1 : 0, run.Equipment.RestScore ? 1 : 0,
                        run.Equipment.ForgePlan, run.Equipment.RecruitTiers.Count == 0 ? "-" : string.Concat(
                            run.Equipment.RecruitTiers.Select(tier => ((int)tier).ToString(CultureInfo.InvariantCulture)))) +
                        " " + WriteShopRefresh(run.Equipment)) +
                    (run.UsesPreviousFormation ? "" : string.Format(CultureInfo.InvariantCulture, " {0} {1}",
                        run.TutorialLesson, run.UsedDeveloperMode ? 1 : 0)) +
                    (run.StrategyStartRound > 0 ? " " + run.WriteStrategies() : run.Mutators != RunMutator.None || run.UsesProfileUnlocks ? " -" : "") +
                    (run.Mutators != RunMutator.None || run.UsesProfileUnlocks ? " " + ((int)run.Mutators).ToString(CultureInfo.InvariantCulture) : "") +
                    (run.SharedChallenges ? FormattableString.Invariant($"~{(int)run.MandatoryRules}~{run.DraftRollsUsed}") : "") +
                    (run.UsesProfileUnlocks ? (run.ForgeVisited ? " 1" : " 0") + (run.UsesForgeTraining || run.ForgeData=="0" ? "" : "~"+run.ForgeData) : "") +
                    (run.UsesForgeTraining ? string.Format(CultureInfo.InvariantCulture, " {0} {1}", run.ForgeRanks, run.ForgeStartRanks)+"~"+run.ForgeData : "") +
                    (run.DraftRoute ? " " + run.ShopVisits.ToString(CultureInfo.InvariantCulture) + " " + run.CouncilData : "")
            }.Concat(market ? new[]{run.MarketData} : Array.Empty<string>()).Concat(run.CrownActive ? new[]{run.CrownData} : Array.Empty<string>()).Concat(run.OnMarch?new[]{run.MarchData}:Array.Empty<string>()).Concat(RunActions(run)));
        }

        private static System.Collections.Generic.IEnumerable<string> RunActions(RogueRun run)
        {
            var game = run.Game;
            for (int i = 0; i <= game.Moves.Count; i++)
            {
                if (game.BonusSkipPly == i) yield return "skip";
                DuckAction duck;
                if (game.DuckActionAt(i, out duck)) yield return string.Format(CultureInfo.InvariantCulture, "duck {0} {1}", duck.From, duck.To);
                if (run.ReservePly==i) yield return "rally "+run.ReserveSquare.ToString(CultureInfo.InvariantCulture);
                foreach (var d in run.UsedDice)
                    if (d.Ply==i) yield return "die "+d.Id.ToString(CultureInfo.InvariantCulture)+
                        (d.Target<0 ? "" : " "+d.Target.ToString(CultureInfo.InvariantCulture));
                if (game.HeroActionPly == i) yield return "hero " + game.HeroActionTarget.ToString(CultureInfo.InvariantCulture);
                if (i < game.Moves.Count) yield return Id(game.Moves[i], game.InitialPosition.Size);
            }
            if (game.DeveloperWin) yield return "dev-win";
            else if (game.Resigned) yield return "resign";
        }

        private void WriteLines(System.Collections.Generic.IEnumerable<string> lines)
        {
            string temp = null;
            try
            {
                if (lines == null)
                {
                    File.Delete(path);
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    File.WriteAllLines(temp, lines);
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                    temp = null;
                }
                Failed = false;
            }
            catch (Exception error)
            {
                if (!IsFileError(error)) throw;
                Failed = true;
            }
            finally
            {
                if (temp != null)
                {
                    try { File.Delete(temp); }
                    catch (Exception error) { if (!IsFileError(error)) throw; }
                }
            }
        }

        internal static bool IsFileError(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException || error is SecurityException;
        }

        private static string Id(Move move, int size)
        {
            return Position.Name(move.From, size) + Position.Name(move.To, size) +
                (move.Promotion == Kind.None ? "" : ((int)move.Promotion).ToString());
        }
    }
}
