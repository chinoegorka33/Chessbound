using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace ClassicChess
{
    internal static class ChessTests
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Contains("--march-ui")) { Application.Initialize(false); MarchTests.Run(true); return; }
            if (args.Contains("--march-motion")) { Application.Initialize(false); CrownTests.Motion(true); return; }
            if (args.Contains("--crown-motion")) { Application.Initialize(false); CrownTests.Motion(); return; }
            if (args.Contains("--crown-ui")) { Application.Initialize(false); CrownTests.Run(true); return; }
            if (args.Contains("--court-ui")) { Application.Initialize(false); DifficultyTests.Run(); CourtTests.Run(); CourtTests.Preview(); return; }
            if (args.Contains("--late")) { LateTrials.Run(args.Contains("--native"),args.Contains("--extras"),args.Contains("--targeted")); return; }
            if (args.Contains("--balance")) { BalanceRuns.Run(args.Contains("--native")); return; }
            if (args.Contains("--bazaar-ui")) { Application.Initialize(false); BazaarTests.Run(); BazaarTests.Preview(); return; }
            if (args.Contains("--classic-ui")) { Application.Initialize(false); ClassicPreview.Run(); return; }
            if (args.Contains("--motion-ui")) { Application.Initialize(false); MotionPreview.Run(args.Contains("--frames")); return; }
            if (args.Contains("--menu-ui")) { Application.Initialize(false); MenuPreview.Run(); return; }
            if (args.Contains("--run-ui")) { Application.Initialize(false); RunPreview.Run(); return; }
            if (args.Contains("--progress-ui")) { Application.Initialize(false); ProgressPreview.Run(); return; }
            if (args.Contains("--royal-dialogs")) { Application.Initialize(false); DialogPreview.Run(); return; }
            if (args.Contains("--royal-ui")) { Application.Initialize(false); RoyalPreview.Run(); return; }
            if (args.Contains("--battle-ui")) { Application.Initialize(false); BattlePreview.Run(); return; }
            if (args.Contains("--raylib")) { RaylibSmoke.Run(); return; }
            if (args.Contains("--shop-ui")) { RaylibSmoke.Shop(); return; }
            Application.Initialize(false);
            Require(Perft(Position.Start(), 4) == 197281, "Starting position perft");
            var castling = Parse("r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R", 1, Castling.All);
            Require(Perft(castling, 3) == 97862, "Castling position perft");
            var mixed = Parse("8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8");
            Require(Perft(mixed, 4) == 43238, "Endgame perft");
            var promotion = Parse("r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1", 1,
                Castling.BlackShort | Castling.BlackLong);
            Require(Perft(promotion, 3) == 9467, "Promotion position perft");

            var mate = new Game();
            Play(mate, "f2f3", "e7e5", "g2g4", "d8h4");
            Require(mate.Finished && mate.Check && mate.History.Last() == "Qh4#", "Checkmate and notation");
            var stalemate = new Game(Parse("k7/8/1QK5/8/8/8/8/8", -1));
            Require(stalemate.Finished && !stalemate.Check, "Stalemate");

            var ep = new Game();
            Play(ep, "e2e4", "a7a6", "e4e5", "d7d5", "e5d6");
            Require(ep.Position[Square("d5")] == 0 && ep.History.Last() == "exd6", "En passant capture");
            Require(ep.WhitePoints == 50 && ep.BlackPoints == 0, "En passant uses the full pawn value");
            var pinned = Parse("k3r3/8/8/3pP3/8/8/8/4K3", 1, Castling.None, Square("d6"));
            Require(!pinned.LegalMoves().Exists(move => move.Special == Special.EnPassant), "Pinned en passant");
            var noEp = Parse("k3r3/8/8/3pP3/8/8/8/4K3");
            Require(pinned.RepetitionKey(pinned.LegalMoves()) == noEp.RepetitionKey(noEp.LegalMoves()),
                "Unavailable en passant does not affect repetition");

            var castle = new Game(Parse("r3k2r/8/8/2b5/8/8/8/R3K2R", 1, Castling.All));
            Require(!castle.Legal.Exists(move => move.Special == Special.CastleShort), "Castling through check");
            Play(castle, "e1c1");
            Require(castle.Position[Square("d1")] == (int)Kind.Rook && castle.History.Last() == "O-O-O", "Castling moves rook");

            var underpromotion = new Game(Parse("7k/P7/8/8/8/8/8/7K"));
            Require(underpromotion.Legal.Count(move => move.From == Square("a7")) == 4, "All promotion choices");
            underpromotion.Play(underpromotion.Legal.Single(move => move.Promotion == Kind.Knight));
            Require(underpromotion.Finished && underpromotion.History.Last() == "a8=N", "Underpromotion and insufficient material");

            string[] cycle = { "g1f3", "g8f6", "f3g1", "f6g8" };
            var repetition = new Game();
            Play(repetition, cycle);
            Play(repetition, cycle.Take(3).ToArray());
            Require(repetition.CurrentClaim() == null && repetition.ClaimMoves().Count == 1, "Intended repetition claim");
            repetition.Claim(repetition.ClaimMoves()[0]);
            Require(repetition.Finished && repetition.History.Count == 7, "Claim ends game before intended move");

            repetition = new Game();
            for (int i = 0; i < 2; i++) Play(repetition, cycle);
            Require(!repetition.Finished && repetition.CurrentClaim() != null, "Threefold is claimable");
            for (int i = 0; i < 2; i++) Play(repetition, cycle);
            Require(repetition.Finished, "Fivefold is automatic");

            var fifty = new Game(Parse("7k/8/8/8/8/8/8/R6K", quiet: 99));
            Require(fifty.CurrentClaim() == null && fifty.ClaimMoves().Count > 0, "Intended 50-move claim");
            Play(fifty, "a1a2");
            Require(!fifty.Finished && fifty.CurrentClaim() != null, "50-move claim");
            fifty.Claim();
            Require(fifty.Finished, "50-move claim accepted");
            var seventyFive = new Game(Parse("7k/8/8/8/8/8/8/R6K", quiet: 149));
            Play(seventyFive, "a1a2");
            Require(seventyFive.Finished, "75-move automatic draw");
            var mateBeforeDraw = new Game(Parse("7k/5Q2/6K1/8/8/8/8/8", quiet: 149));
            Play(mateBeforeDraw, "f7g7");
            Require(mateBeforeDraw.Result.StartsWith("Мат"), "Checkmate takes precedence over 75 moves");
            CheckClock();
            CheckAi();
            CheckAudio();
            CheckMatchAuthority();

            string path = Path.Combine(Path.GetTempPath(), "Chess2-test-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                CheckDraftRoute(path + ".draft");
                CheckUpgradeRoutes(path + ".tree");
                CheckCouncil(path + ".council");
                DifficultyTests.Run();
                CourtTests.Run();
                CrownTests.Run();
                MarchTests.Run();
                BazaarTests.Run();
                ExplorationTests.Run();
                CouncilFormationTests.Run(path + ".formation");
                CheckTraderEyes();
                CheckStrategicAugments(path);
                CheckForgeAndUnlocks(path + ".forge");
                CheckRunMutators(path + ".mutators");
                CheckRebalancedMutators(path + ".balance");
                CheckBoardInspection(path + ".inspection");
                CheckRunFeatures();
                CheckWindow(path);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
                for (int slot = 1; slot <= PlayerProfiles.SaveSlots; slot++) new GameSave(path).ForSlot(slot).Write(null);
            }
            Console.WriteLine("Chess rules, AI, archive, LAN and window tests passed.");
        }



        private static void CheckDraftRoute(string path)
        {
            var store = new GameSave(path);
            try
            {
                var hands = Enumerable.Range(0,2000).Select(i => new ArmyDraft(i)).ToArray();
                Require(hands.Select(h=>h.Name).Distinct().Count()==11 && hands.All(h=>h.Cost<=10 &&
                    h.Pieces.Count==4 && !h.Pieces.Contains(Kind.Queen)), "All hands fit the budget");
                Require(new[]{Kind.Pawn,Kind.Knight,Kind.Rook,Kind.Bishop,Kind.Queen,Kind.King}
                    .Select(k => ArmyDraft.Price(k)).SequenceEqual(new[]{1,2,4,3,6,0}),"Piece price list");
                foreach (var k in new[]{Kind.Pawn,Kind.Knight,Kind.Rook,Kind.Bishop,Kind.Queen})
                    Require(ArmyDraft.Price(k,true)==ArmyDraft.Price(k)+(k==Kind.Queen ? 0 : 1),"Tempering surcharge");
                RogueRun Forge(int cost) => new RogueRun(Array.FindIndex(hands,h=>h.Cost==cost),
                    round:11, difficulty:1, boardSize:Position.BattleSize, coins:30, usesProfileUnlocks:true,
                    bossWins:1, lastOutcome:RoundOutcome.Win,forgeRanks:0,draftRoute:true,upgrades:PermanentUpgrade.Forge);
                var full = Forge(10);
                int FirstUnit(RogueRun r) => Enumerable.Range(0,r.BoardSize*10).First(i=>r.Game.Position[i] is >0 and <6);
                int unit = FirstUnit(full);
                Require(!full.ForgeCheckout(unit,2*full.Game.Position[unit]-1,()=>true) &&
                    full.Coins==30, "Reject excess tempering before committing");
                var spare = Forge(9);
                unit=FirstUnit(spare);
                Require(spare.ForgeCheckout(unit,2*spare.Game.Position[unit]-1,()=>spare.LeaveForge(()=>true)) &&
                    ArmyDraft.Load(spare.Game.Position)==10,"Tempering fits exactly");
                var pawns = Forge(4);
                Require(!pawns.ForgeCheckout(-1,9,()=>true) && pawns.QueensBought == 0 &&
                    pawns.Coins == 30,"The forge cannot create or temper a missing queen");
                var promotion = Parse("7k/P7/8/8/8/8/8/R2B3K").WithHero(HeroPath.None,0,limitArmy:true);
                Require(promotion.LegalMoves().Where(m=>m.Promotion!=Kind.None).Select(m=>m.Promotion)
                    .OrderBy(k=>k).SequenceEqual(new[]{Kind.Knight,Kind.Bishop}),"Only affordable promotions");
                var heavy = new RogueRun(full.Seed,round:3,difficulty:3,boardSize:Position.BattleSize,
                    draftRoute:true,forgeRanks:0,upgrades:PermanentUpgrade.Pawn,
                    mutators:RunMutator.AllyRook|RunMutator.AllyPawn|RunMutator.AllyKnight,
                    selectedStrategies:new[]{RogueStrategy.Find(2),null,null});
                Require(ArmyDraft.Load(heavy.Game.Position)==10,"No free reserve or strategy can overflow the army");
                for (int level=1; level<=5; level++)
                {
                    var opening = new SaveSlot(store,null,null);
                    opening.Start(true, difficulty:level, upgrades:PermanentUpgrade.Pawn,
                        mutators:level >= 3 ? RunMutator.AllyRook : RunMutator.None);
                    var run = opening.Run;
                    var board = run.Game.InitialPosition;
                    var actual = Enumerable.Range(0,board.SquareCount).Select(s=>board[s])
                        .Where(p=>p>0 && p!=(int)Kind.King).Select(p=>(Kind)p).OrderBy(p=>p);
                    Require(run.Draft.Pieces.Count == 4 && run.Draft.Pieces.All(k=>k>=Kind.Pawn && k<=Kind.Rook) &&
                        actual.SequenceEqual(run.Draft.Pieces.OrderBy(p=>p)) && !run.PendingStrategy && !run.CanVisitShop,
                        "The opening has the exact four pieces shown on the reels, even with reserves");
                    run.Game.Resign(1);
                    run.Advance(true);
                    Require(run.Round==1 && run.Coins==0 && !run.InShop,"Cannot enter without the fee");
                }

                var slot = new SaveSlot(store,null,null);
                slot.Run = new RogueRun(Array.FindIndex(hands,h=>h.Cost==7), difficulty:1, opponent:RogueAi.Beginner,
                    draftRoute:true,usesProfileUnlocks:true,forgeRanks:0,boardSize:Position.BattleSize,
                    upgrades:PermanentUpgrade.Visit | PermanentUpgrade.Forge | PermanentUpgrade.CommonStrategy);
                var army = slot.Run.Draft.Pieces.ToArray();
                for(int round=1;round<=36;round++)
                {
                    var run = slot.Run;
                    Require(run.Room==round && run.Round==round && !run.ShopBeforeNextRound, "Route contains battles only");
                    Require(run.PendingStrategy == (round is 2 or 16 or 31),"Strategy timing");
                    if(run.PendingStrategy)
                    {
                        Require(run.StrategyOffers.Count==3 && run.ChooseStrategy(run.StrategyOffers[0],slot.Save),
                            "Choose from three strategies, including on the way to a paid shop");
                    }
                    Require(run.PendingCouncil == (round is 5 or 15 or 25 or 35), "Council timing");
                    if (run.PendingCouncil)
                    {
                        Require(store.LoadRun().PendingCouncil && !run.CouncilAttempted &&
                            run.LeaveCouncil(slot.Save) && !store.LoadRun().PendingCouncil,"Council resumes only until checkout");
                    }
                    if(run.InShop)
                    {
                        int coins=run.Coins;
                        Require(!slot.VisitShop() && run.Coins==coins, "Cannot enter twice from the same result");
                        if (round == 11)
                        {
                            var item=run.Shop.Stock.First(run.CanBuy);
                            int choice = item.RequiresChoice ? run.ShopChoices(item).First().Value : -1;
                            Require(run.Buy(item,slot.Save,choice) && store.LoadRun().Has(item.Item),"Purchase on a non-market round");
                        }
                        Require(run.LeaveShop(slot.Save),"Shop checkout");
                    }
                    Require(run.IsBoss == (round is 10 or 20 or 30) &&
                        run.BossNumber == (round%10 == 0 ? round/10 : 0),"Boss schedule and numbering");
                    Require(run.PendingForge == (round is 11 or 31), "Only a defeated boss grants a forge visit");
                    if(run.PendingForge)
                    {
                        Require(store.LoadRun().PendingForge && run.LeaveForge(slot.Save) && !store.LoadRun().PendingForge,
                            "One forge per won boss, including after shopping");
                    }
                    if(round==20) run.Game.Resign(1);
                    else run.Game.WinForTesting();
                    if(round==3 || round==20)
                    {
                        int balance=run.Coins;
                        Require(!slot.VisitShop() && run.Coins==balance && run.VisitsAvailable==0, "Exhaustion and boss loss do not restore visits");
                    }
                    if(round==10 || round==30) Require(run.VisitsAvailable==2,"Boss victory replenishes both visits");
                    if(round is 1 or 2 or 10 or 15)
                    {
                        int balance = run.TotalCoins;
                        Require(slot.VisitShop() && slot.Run.InShop && slot.Run.Coins==balance-10,
                            "Paid entry uses the new reward and costs exactly 10");
                    }
                    else run.Advance();
                    Require(slot.Save(), "Save each route transition");
                    var restored = store.LoadRun();
                    Require(restored!=null && restored.InShop==slot.Run.InShop && restored.ShopVisits==slot.Run.ShopVisits &&
                        restored.Draft.Pieces.SequenceEqual(army) && restored.Coins==slot.Run.Coins &&
                        ArmyDraft.Load(restored.Game.Position)<=10 && restored.DeploymentCost<=10 &&
                        restored.Strategies.SequenceEqual(slot.Run.Strategies), "Resume route after round " + round);
                    slot.Run=restored;
                }
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        private static void CheckUpgradeRoutes(string path)
        {
            var file = new GameSave(path);
            try
            {
                var flags = (PermanentUpgrade)Progression.UpgradeMask;
                Require(Progression.Tree.Concat(Progression.Unlocks).Aggregate(PermanentUpgrade.None, (all,n)=>all|n.Id)==flags, "Every upgrade has a node");
                int queens = Enumerable.Range(0,10000).Count(i => new ArmyDraft(i,flags).Pieces.Contains(Kind.Queen));
                Require(queens is > 1350 and < 1650, "Queen probability is per hand");
                Require(ArmyDraft.Price(Kind.Rook, new Temper(8))==7 && ArmyDraft.Price(Kind.Queen,new Temper(9))==6, "Special temper weights");
                var run = new RogueRun(22,difficulty:1,boardSize:Position.BattleSize,usesProfileUnlocks:true,forgeRanks:0,draftRoute:true,
                    hero:HeroPath.Defense,heroLevel:2,upgrades:flags);
                bool Save() { file.WriteRun(run); return !file.Failed; }
                var draft = run.Draft;
                Require(!run.RerollDraft(()=>false) && run.Draft == draft, "Reroll rollback");
                for (int i=0;i<5;i++)
                    Require(run.RerollDraft(Save) && file.LoadRun().Draft.Pieces.SequenceEqual(run.Draft.Pieces), "Reroll saves the selected roster");
                Require(!run.RerollDraft(Save) && run.ArmyLimit == 15 && run.MaxArmyLimit == 30 && run.HeroLevel == 2, "Expanded draft and hero");
                run.Game.WinForTesting();
                Require(run.RoundScores().Any(s => s.Points == 60), "Defense rewards a clean victory");
                run = new RogueRun(33,difficulty:1,boardSize:Position.BattleSize,usesProfileUnlocks:true,forgeRanks:0,draftRoute:true,coins:40);
                Require(run.VisitLimit==1 && run.VisitPrice==10 && !run.ForgeUnlocked, "Base shop and forge rules");
                run.Game.WinForTesting();
                int baseReward = run.RoundReward;
                run.Advance(true);
                Require(run.InShop && run.VisitsAvailable==0 && !run.PendingStrategy && run.LeaveShop(Save), "One visit by default");
                run.Game.WinForTesting();
                Require(!run.CanVisitShop,"A normal win does not restore visits");
                run = new RogueRun(33,difficulty:1,boardSize:Position.BattleSize,usesProfileUnlocks:true,forgeRanks:0,draftRoute:true,coins:40,
                    upgrades:PermanentUpgrade.VisitMore|PermanentUpgrade.TravelDiscount|PermanentUpgrade.ShopRoll|PermanentUpgrade.Savings);
                run.Game.WinForTesting();
                Require(run.RoundReward == baseReward+2 && run.VisitLimit==3 && run.VisitPrice==5, "Savings use the pre-reward wallet");
                run.Advance(true);
                int balance = run.Coins;
                Require(balance==40+baseReward+2-5 && run.RefreshPrice==0 && !run.RefreshShop(()=>false) && run.RefreshPrice==0 &&
                    run.RefreshShop(Save) && run.Coins==balance && file.LoadRun().RefreshPrice==2, "One free shop roll, including rollback");
                ForgeTests.Run(file);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        private static void CheckTraderEyes()
        {
            var area = new Rectangle(0,0,Royal.Trader.Width*3,Royal.Trader.Height*3);
            Bitmap Draw(long ms, float look)
            {
                var bitmap = new Bitmap(area.Width,area.Height);
                using var g = Graphics.FromImage(bitmap);
                RoyalScenes.Draw(g,area,Royal.Trader,ms,attention:look);
                return bitmap;
            }
            using var normal = Draw(1360,0);
            using var blink = Draw(4020,1);
            using var glance = Draw(2430,0);
            int changed = 0;
            for (int y=0;y<area.Height;y++)
            for (int x=0;x<area.Width;x++)
            {
                int pixel = normal.GetPixel(x,y).ToArgb();
                if (pixel == blink.GetPixel(x,y).ToArgb() && pixel == glance.GetPixel(x,y).ToArgb()) continue;
                Require(x/3 >= 46 && x/3 < 70 && y/3 >= 31 && y/3 < 42,"Merchant background shifted");
                changed++;
            }
            Require(changed > 0,"Merchant still blinks and looks around");
        }

        private static void CheckCouncil(string path)
        {
            var file = new GameSave(path);
            RogueRun Visit(int seed, string hand = "1111", int coins = 250, bool shop = false,
                RogueEquipment equipment = null, string forms = null)
            {
                var strategy = RogueStrategy.Draft(seed,0,Array.Empty<RogueStrategy>(),ShopRarity.Common)
                    .First(card => card.Ally == Kind.None && card.SecondAlly == Kind.None);
                return new RogueRun(seed,round:5,previousMoves:16,wins:4,coins:coins,lastOutcome:RoundOutcome.Win,
                    difficulty:1,boardSize:Position.BattleSize,usesProfileUnlocks:true,forgeRanks:0,draftRoute:true,
                    upgrades:PermanentUpgrade.CommonStrategy, selectedStrategies:new[]{strategy,null,null}, councilData:"0:10:0:0:"+hand, equipment:equipment,
                    forgeData:forms, inShop:shop, shopVisits:shop ? 1 : 0);
            }
            try
            {
                for (int level=1;level<=1000;level++)
                {
                    Require(RogueRun.IsCouncilLevel(level)==(level%10==5) &&
                        RogueRun.IsBossLevel(level)==(level%10==0) &&
                        (level%10!=0 || RogueRun.FightForBoss(level/10)==level),"Every tenth level");
                }
                Require(new[]{Kind.Pawn,Kind.Knight,Kind.Rook,Kind.Bishop,Kind.Queen,Kind.King}
                    .Select(RogueRun.NextRank).SequenceEqual(new[]{Kind.Knight,Kind.Bishop,Kind.Queen,Kind.Rook,Kind.None,Kind.None}),
                    "Council promotion ranks");
                var run = Visit(12,"1333",shop:true);
                bool Save() { file.WriteRun(run); return !file.Failed; }
                Require(run.PendingCouncil && !run.CanRefreshShop && !run.Shop.Stock.Any(run.CanBuy) &&
                    !run.LeaveShop(Save) && !run.ComputerTurn && run.Outcome==RoundOutcome.None,"Council before paid shop");
                Require(run.DeploymentCost==10 && !run.CanPromote(0) && run.TryPromote(0,Save)==CouncilResult.Blocked &&
                    !run.CouncilAttempted && run.Coins==250,"Overweight attempts do not count");
                Require(!run.BuyArmyLimit(()=>false) && run.ArmyLimit==10 && run.Coins==250 &&
                    !run.Dismiss(0,()=>false) && run.DeploymentCost==10 && run.Coins==250,"Council transactions roll back");
                int limit = 10, balance = 250;
                foreach (int cost in new[]{30,35,40,45,50})
                {
                    Require(run.LimitPrice==cost && run.BuyArmyLimit(Save),"Limit step price");
                    balance -= cost;
                    limit++;
                    run = file.LoadRun();
                    Require(run!=null && run.InShop && run.PendingCouncil && run.Coins==balance && run.ArmyLimit==limit &&
                        run.ShopVisits==1 && run.CanPromote(0),"Save the limit while visiting the Council");
                }
                Require(!run.BuyArmyLimit(Save) && run.Coins==50 && run.ArmyLimit==15,"Hard cap at fifteen");
                Require(!run.Dismiss(-1,Save) && !run.Dismiss(4,Save) && run.Dismiss(0,Save) && run.Coins==35 &&
                    run.Draft.Pieces.Count==3 && run.DeploymentCost==9,"Dismiss only the selected piece");
                Require(!run.LeaveCouncil(()=>false) && run.PendingCouncil && run.LeaveCouncil(Save) && run.InShop &&
                    !run.PendingCouncil && !run.LeaveCouncil(Save) && run.LeaveShop(Save),"Council checkout and queued shop");
                run = file.LoadRun();
                Require(run!=null && !run.PendingCouncil && !run.InShop && !run.Dismiss(0,Save) &&
                    run.Draft.Pieces.Count==3 && ArmyDraft.Load(run.Game.Position)==9,"No re-entry or deferred dismissal");
                run.Game.WinForTesting();
                run.Advance();
                Require(Save() && file.LoadRun().ArmyLimit==15 && file.LoadRun().Draft.Pieces.Count==3,"Changes persist into battle six");
                var poor = Visit(12,coins:14);
                Require(!poor.BuyArmyLimit(()=>true) && !poor.Dismiss(0,()=>true) && poor.Coins==14,"No overdraft");
                var exact = Visit(12,"31",coins:15);
                Require(exact.Dismiss(1,()=>true) && exact.Coins==0 && exact.CanPromote(0),"Promotion is free even with no money");

                bool won = false, missed = false;
                for (int seed=0;seed<128 && (!won || !missed);seed++)
                {
                    run = Visit(seed,"311",coins:0);
                    var hand = run.Draft.Pieces.ToArray();
                    Require(run.TryPromote(0,()=>false)==CouncilResult.SaveFailed && !run.CouncilAttempted &&
                        hand.SequenceEqual(run.Draft.Pieces),"A write failure cannot spend the attempt or change the deck");
                    var result = run.TryPromote(0,Save);
                    Require(result is CouncilResult.Promoted or CouncilResult.Missed,"Valid attempt");
                    won |= result==CouncilResult.Promoted;
                    missed |= result==CouncilResult.Missed;
                    run = file.LoadRun();
                    Kind expected = result==CouncilResult.Promoted ? Kind.Rook : Kind.Bishop;
                    Require(run!=null && run.CouncilAttempted && run.Coins==0 && run.Draft.Pieces[0]==expected &&
                        Enumerable.Range(0,run.Game.Position.SquareCount).Any(i=>run.Game.Position[i]==(int)expected) &&
                        run.TryPromote(1,Save)==CouncilResult.Blocked && run.LeaveCouncil(Save),"A single free attempt even after reload");
                }
                Require(won && missed && RogueRun.PromotionChance==25,"Promotion success and failure are both reachable");
                won = missed = false;
                for (int seed = 0; seed < 256 && (!won || !missed); seed++)
                {
                    run = Visit(seed, "11", coins:0, forms:"1;590,9,1,1");
                    Require(!run.CanDemote(0) && run.TryDemote(2,()=>false)==CouncilResult.SaveFailed &&
                        !run.DemotionAttempted && run.QueensBought==1, "Demotion rollback preserves hired queen");
                    var result = run.TryDemote(2, Save);
                    won |= result == CouncilResult.Demoted;
                    missed |= result == CouncilResult.Missed;
                    run = file.LoadRun();
                    Require(run != null && run.DemotionAttempted && !run.CouncilAttempted && run.Coins == 0 &&
                        run.TryDemote(2,Save)==CouncilResult.Blocked && run.CanPromote(0) &&
                        run.CouncilRoster()[2].Form.Id == (result == CouncilResult.Demoted ? 7 : 9),
                        "One independent demotion per visit, including after reload");
                }
                Require(won && missed && RogueRun.DemotionChance == 90, "Both demotion outcomes are reachable");
                run = Visit(14,"111",forms:"0;101,2,0,0");
                Require(run.Dismiss(0,Save) && file.LoadRun().CouncilRoster()[0].Form?.Id==2 &&
                    run.Dismiss(0,Save) && run.ForgeData=="0","Tempered duplicates retain their own form until dismissed");
                var gear = new RogueEquipment();
                gear.Recruits.Add(Kind.Queen);
                gear.RecruitTiers.Add(ShopRarity.Rare);
                run = Visit(17,"11",equipment:gear);
                Require(!run.CanPromote(2) && Save() && file.LoadRun().Equipment.Recruits.Single()==Kind.Queen &&
                    run.Dismiss(2,Save) && !run.Equipment.RecruitTiers.Any(),"Promoted recruits round-trip with their rarity");
                run = Visit(8,"11",forms:"1;590,9,1,1");
                Require(run.Dismiss(2,Save) && run.QueensBought==0 && run.ForgeData=="0","Remove a hired tempered queen");
                var raised = Parse("7k/P7/8/8/8/8/8/R2B3K").WithHero(HeroPath.None,0,limitArmy:true,capacity:15);
                Require(raised.LegalMoves().Any(m=>m.Promotion==Kind.Queen),"In-battle promotion uses purchased capacity");

                foreach (var size in new[]{new Size(700,470),new Size(1280,720)})
                {
                    run = Visit(31,"1241");
                    using var room = new CouncilWindow(run,size,Save)
                        { StartPosition=FormStartPosition.Manual, Location=new Point(-15000,-15000) };
                    room.Show();
                    var buttons = room.Controls.OfType<PixelButton>().Where(b=>b.Visible).ToArray();
                    Require(buttons.All(b=>room.ClientRectangle.Contains(b.Bounds)), "All Council buttons fit");
                    using var image = new Bitmap(room.Width,room.Height);
                    room.DrawToBitmap(image,room.ClientRectangle);
                    using var png = image.Pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png,100);
                    File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory,"council-"+size.Width+".png"),png.ToArray());
                    buttons.Single(b=>b.Text==Lang.Format("Лимит +1 за {0} монет",30)).PerformClick();
                    Require(run.ArmyLimit==11 && run.Coins==220,"Council UI buys one step");
                    buttons.Single(b=>b.Text==Lang.Format("Повысить ранг · {0}%",25)).PerformClick();
                    Require(run.CouncilAttempted && run.Coins==220,"Free UI attempt");
                    var dismiss = buttons.Single(b=>b.Text==Lang.Format("Удалить за {0} монет",15));
                    dismiss.PerformClick();
                    Require(run.Coins==220 && run.Draft.Pieces.Count==4,"Confirmation before removing a piece");
                    dismiss.PerformClick();
                    Require(run.Coins==205 && run.Draft.Pieces.Count==3,"Confirm the selected dismissal");
                    buttons.Single(b=>b.Text==Lang.Get("К бою")).PerformClick();
                    Require(room.DialogResult==DialogResult.OK && !file.LoadRun().PendingCouncil,"Council UI saved before battle");
                }

                run = Visit(15);
                Require(Save(),"Write council fixture");
                string[] lines = File.ReadAllLines(path);
                string header = lines[1];
                lines[1] = header.Replace("0:10:0:0:1111","0:16:0:0:1111");
                File.WriteAllLines(path,lines);
                Require(file.LoadRun()==null,"Reject an invalid army limit");
                lines[0] = lines[0].Replace("+council","");
                lines[1] = header[..header.LastIndexOf(' ')];
                File.WriteAllLines(path,lines);
                run = file.LoadRun();
                Require(run!=null && !run.PendingCouncil && run.Draft.Pieces.SequenceEqual(new ArmyDraft(15,legacy:true).Pieces),
                    "Resume an old battle without inserting a Council mid-turn");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        private static void CheckStrategicAugments(string path)
        {
            var catalog = RogueStrategy.Catalog;
            Require(catalog.Count == 40 && catalog.Select(card => card.Id).Distinct().Count() == 40 &&
                catalog.Select(card => card.Rarity).Distinct().Count() == 5, "The strategy catalog has 40 cards over five rarities");
            Require(catalog.Select(card => string.Join("/", StrategyCard.Emblem(card))).Distinct().Count() == 40,
                "Each strategy has its own icon");
            var seeds = new Dictionary<int, int>();
            for (int seed = 0; seed < 2048 && seeds.Count < catalog.Count; seed++)
                foreach (var card in RogueStrategy.Draft(seed, 0, new RogueStrategy[0]))
                    if (!seeds.ContainsKey(card.Id)) seeds.Add(card.Id, seed);
            Require(seeds.Count == catalog.Count, "All five rarities and all 40 cards are available from the first draw");
            var storage = new GameSave(path);
            foreach (var card in catalog)
            {
                var run = new RogueRun(seeds[card.Id], coins: 5, lives: 1, difficulty: 1,
                    boardSize: Position.RogueSize, strategyStartRound: 1);
                var initial = run.Game.InitialPosition;
                int limit = run.MoveLimit;
                int white = Enumerable.Range(0, initial.SquareCount).Count(square => initial[square] > 0);
                int black = Enumerable.Range(0, initial.SquareCount).Count(square => initial[square] < 0);
                storage.WriteRun(run);
                var loaded = storage.LoadRun();
                Require(loaded != null && loaded.PendingStrategy && loaded.StrategyOffers.SequenceEqual(run.StrategyOffers),
                    "A pending choice restores the same offers");
                Require(!run.ChooseStrategy(card, () => false) && run.PendingStrategy && run.Coins == 5 &&
                    run.LivesBeforeRound == 1 && run.Game.InitialPosition.RepetitionKey(run.Game.Legal) == initial.RepetitionKey(initial.LegalMoves()),
                    "A failed save rolls back the card, currency, lives and board");
                Require(run.ChooseStrategy(card, () => { storage.WriteRun(run); return !storage.Failed; }) &&
                    !run.PendingStrategy && run.Coins == 5 + card.Coins && run.LivesBeforeRound == 1 + card.Heal &&
                    run.MoveLimit == limit + card.Moves, "A strategic choice applies immediately and only once");
                var formed = run.Game.InitialPosition;
                Require(Enumerable.Range(0, formed.SquareCount).Count(square => formed[square] > 0) ==
                    white + (card.Ally == Kind.None ? 0 : 1) + (card.SecondAlly == Kind.None ? 0 : 1), "Strategy allies enter the first fight");
                int count = Enumerable.Range(0, formed.SquareCount).Count(square => formed[square] < 0);
                if (card.RemoveEnemy > 0) Require(count < black, "Enemy removal weakens the formation");
                if (card.Enemy != Kind.None) Require(count > black, "A risk strategy adds enemies");
                loaded = storage.LoadRun();
                Require(loaded != null && loaded.Strategies.SequenceEqual(new[] { card }) &&
                    loaded.Game.InitialPosition.RepetitionKey(loaded.Game.Legal) == formed.RepetitionKey(formed.LegalMoves()),
                    "Selected strategies reload with their exact formation");
                run.Game.WinForTesting();
                Require(run.RoundReward >= card.WinCoins && run.RoundScores().Where(score => score.ShopLabel == card.Name)
                    .Sum(score => score.Points) >= card.WinPoints, "Strategy victory rewards are visible in the battle journal and coin payout");
            }

            var full = new RogueRun(17, difficulty: 1, boardSize: Position.RogueSize, strategyStartRound: 1);
            for (int round = 1; round <= 38; round++)
            {
                Require(full.Round == round && full.PendingStrategy == RogueStrategy.Milestones.Contains(round),
                    "Strategies are offered only before fights 1, 15 and 30");
                if (full.PendingStrategy)
                {
                    if (full.InShop) Require(!full.LeaveShop(() => true) && !full.CanRefreshShop, "A pending strategy blocks shop actions");
                    Require(full.StrategyOffers.Count == 3 && full.StrategyOffers.Select(card => card.Family).Distinct().Count() == 3 &&
                        !full.StrategyOffers.Intersect(full.Strategies).Any(), "Drafts have three distinct options and exclude active cards");
                    Require(full.ChooseStrategy(full.StrategyOffers[0], () => true), "All milestones permit a choice");
                }
                if (full.InShop) Require(full.LeaveShop(() => true), "A shop can be left after the strategy choice");
                storage.WriteRun(full);
                var restored = storage.LoadRun();
                Require(restored != null && restored.Round == round && restored.Strategies.SequenceEqual(full.Strategies),
                    "A late-run save retains earlier strategies");
                full.Game.WinForTesting();
                full.Advance();
            }
            Require(full.Strategies.Count() == 3, "The run retains at most three strategies");

            var marketCard = catalog.Single(card => card.LegendaryWeight == 10);
            var market = new RogueRun(seeds[marketCard.Id], difficulty: 1, strategyStartRound: 1);
            Require(market.ChooseStrategy(marketCard, () => true), "Choose the legendary shop card");
            while (!market.InShop) { market.Game.WinForTesting(); market.Advance(); }
            Require(market.Shop.RarityOdds(ShopItem.None)[(int)ShopRarity.Legendary] > 0.1,
                "The strategy unlocks and visibly increases legendary stock at the first difficulty");
            storage.WriteRun(market);
            Require(storage.LoadRun().Shop.Stock.Select(offer => offer.Rarity).SequenceEqual(market.Shop.Stock.Select(offer => offer.Rarity)),
                "The enhanced shop stock is deterministic across saves");
        }

        private static void CheckForgeAndUnlocks(string path)
        {
            var milestones = new ShopRarity?[] { null, ShopRarity.Common, ShopRarity.Rare, ShopRarity.Epic, ShopRarity.Legendary };
            for (int count = 0; count <= 12; count++)
            {
                var upgrades = Progression.Tree.Where(n => (int)n.Id <= 65536).Take(count).Aggregate(PermanentUpgrade.Forge, (flags, node) => flags | node.Id);
                Require(Progression.StrategyCap(Progression.Migrate(upgrades, 0, 0)) == milestones[count / 3],
                    "Every three permanent improvements unlock a strategy tier; the forge does not count");
            }
            string folder = path + ".profile";
            Directory.CreateDirectory(folder);
            string progressPath = Path.Combine(folder, "progress.txt");
            try
            {
                string profileId = Guid.NewGuid().ToString("N");
                File.WriteAllLines(progressPath, new[] { "chess-progress:4", "100 0 0 0 0 2 " + profileId });
                var profile = new ProfileProgress(folder);
                Require(Progression.Unlocks.All(node => profile.CanBuy(node) == (node.Requires == 0)), "Only root upgrades can be purchased first");
                File.WriteAllLines(progressPath, new[] { "chess-progress:4", "100 0 0 0 0 5 " + profileId });
                profile = new ProfileProgress(folder);
                Require(!profile.CanBuy(Progression.Unlocks[0]), "Strategies require the first two levels");
                for (int i = 0; i < Progression.Levels.Length; i++)
                foreach (var node in Progression.Levels[i])
                {
                    Require(profile.CanBuy(node) && (node.Major ? node.Price >= 3 : node.Price is 1 or 2), "Price tier and eligibility");
                    if (i + 1 < Progression.Levels.Length)
                        Require(!Progression.Levels[i+1].Any(n=>profile.CanBuy(n)), "Every previous node is required");
                    bool bought;
                    profile.Buy(node, out bought);
                    Require(bought && new ProfileProgress(folder).Has(node.Id), "The sequential unlock persists in the profile");
                }
                Require(profile.Checkers == 100 - Progression.Levels.SelectMany(row => row).Sum(n => n.Price), "Each opening costs its advertised checkers");
            }
            finally { File.Delete(progressPath); Directory.Delete(folder); }

            var store = new GameSave(path);
            var slot = new SaveSlot(store, null, null);
            slot.Start(true, difficulty: 3);
            Require(slot.Save(), "Save a run with both features locked");
            var locked = store.LoadRun();
            Require(locked != null && locked.UsesProfileUnlocks && locked.DraftRoute && !locked.PendingStrategy && !locked.ForgeUnlocked && locked.StrategyStartRound == 0,
                "A fresh profile starts without strategies or forge access");
            var caps = new[] { PermanentUpgrade.CommonStrategy, PermanentUpgrade.RareStrategy,
                PermanentUpgrade.EpicStrategy, PermanentUpgrade.LegendaryStrategy };
            foreach (var unlock in caps)
            {
                var cap = Progression.StrategyCap(unlock).Value;
                var pool = Enumerable.Range(1, 150).SelectMany(seed => RogueStrategy.Draft(seed, 0, new RogueStrategy[0], cap)).ToArray();
                Require(pool.All(card => card.Rarity <= cap) && pool.Any(card => card.Rarity == cap), "New drafts respect their rarity cap");
            }
            var run = new RogueRun(27, difficulty: 3, boardSize: Position.RogueSize, usesProfileUnlocks: true,
                upgrades: PermanentUpgrade.Forge | PermanentUpgrade.CommonStrategy);
            for (int round = 1; round <= 31; round++)
            {
                Require(run.Round == round, "Forge visits do not change the battle number");
                if (run.PendingStrategy)
                {
                    Require(run.StrategyOffers.Count == 3 && run.StrategyOffers.All(card => card.Rarity == ShopRarity.Common),
                        "Common offers remain in force across all three decisions");
                    Require(run.ChooseStrategy(run.StrategyOffers[0], () => true), "Choose a profile-limited strategy");
                }
                if (run.InShop)
                {
                    Require(!run.PendingForge, "The shop comes before the forge");
                    Require(run.LeaveShop(() => true), "The shop closes before the next stop");
                }
                Require(run.PendingForge == (round % 6 == 0) && RogueRun.IsForgeRoom(run.Room) == run.PendingForge,
                    "Every sixth fight uses the matching forge marker");
                if (run.PendingForge)
                {
                    store.WriteRun(run);
                    var pending = store.LoadRun();
                    Require(pending != null && pending.PendingForge && !run.LeaveForge(() => false) && run.PendingForge,
                        "Pending visits survive save and failed checkout");
                    Require(run.LeaveForge(() => { store.WriteRun(run); return !store.Failed; }), "Leaving the forge persists the checkout");
                    Require(!run.LeaveForge(() => true) && store.LoadRun().ForgeVisited, "A visit cannot reopen in the same battle after checkout");
                }
                run.Game.WinForTesting();
                run.Advance();
            }

            var preview = new RogueRun(29, round: 6, coins: 30, difficulty: 3, boardSize: Position.RogueSize,
                upgrades: PermanentUpgrade.Forge, usesProfileUnlocks: true, forgeRanks: 0);
            Require(!Enumerable.Range(0, preview.Game.Position.SquareCount).Any(square => preview.Game.Position[square] == (int)Kind.Queen),
                "The white queen is locked when a new run begins");
            Directory.CreateDirectory(folder);
            File.WriteAllLines(progressPath, new[] { "chess-progress:4",
                "100 512 0 0 0 3 " + Guid.NewGuid().ToString("N") });
            try
            {
                var profile = new ProfileProgress(folder);
                using (var forge = new ForgeWindow(preview, new Size(700, 470),
                    purchasedRanks => preview.LeaveForge(() => { store.WriteRun(preview); return !store.Failed; }, purchasedRanks), profile)
                { StartPosition = FormStartPosition.Manual, Location = new Point(-15000, -15000) })
                {
                    forge.Show();
                    var figures = SetupControls(forge).OfType<ArmyPicker.FloatingPiece>().Where(f=>f.Visible).ToArray();
                    using(var view=new Bitmap(forge.Width,forge.Height)){forge.DrawToBitmap(view,forge.ClientRectangle);using var png=view.Pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png,100);File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory,"forge-preview.png"),png.ToArray());}
                    Require(figures.Length == CountSide(preview.Game.InitialPosition, 1) - 1 && figures.All(figure => figure.Original != Kind.King),
                        "The tempering room excludes the king");
                    var buttons = SetupControls(forge).OfType<PixelButton>().ToArray();
                    Require(forge.Text == "Закалочная", "The room has its own title");
                    figures.First(f => f.Original == Kind.Knight).PerformClick();
                    forge.Controls.OfType<Button>().Single(b => b.Text == "Иноходец").PerformClick();
                    buttons.Single(b => b.Text == "Пробуждение").PerformClick();
                    Require(buttons.Any(b => b.Text == "Исходная форма") && figures.All(f => f.Temper == null),
                        "Awakening only previews the upgraded movement");
                    figures.First(f => f.Original == Kind.Rook).PerformClick();
                    forge.Controls.OfType<Button>().Single(b => b.Text == "Цитадель").PerformClick();
                    using (var compact = new Bitmap(forge.Width,forge.Height))
                    {
                        forge.DrawToBitmap(compact,forge.ClientRectangle);
                        using var frame = compact.Pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png,100);
                        File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory,"temper-compact.png"),frame.ToArray());
                    }
                    figures.First(f => f.Original == Kind.Pawn).PerformClick();
                    forge.Controls.OfType<Button>().Single(b => b.Text == "Жнец").PerformClick();
                    buttons.Single(b => b.Text == "Закалить").PerformClick();
                    Require(figures.Any(f => f.Temper?.Name == "Жнец"), "The selected temper appears on its piece");
                    buttons.Single(b => b.Text == "Отменить закалку").PerformClick();
                    Require(figures.All(f => f.Temper == null), "Undo restores the untempered piece");
                    Require(!buttons.Any(b => b.Text.Contains("ферзя") || b.Text == "Вторая закалка"),
                        "The forge has no hiring or purchasable second temper");
                    forge.Controls.OfType<Button>().Single(b => b.Text == "Жнец").PerformClick();
                    buttons.Single(button => button.Text == "Закалить").PerformClick();
                    buttons.Single(button => button.Text == "К бою").PerformClick();
                    Require(forge.DialogResult == DialogResult.OK && preview.ForgeVisited, "Continue releases the prepared battle");
                }
                foreach (var size in new[] { new Size(1280,720), new Size(1920,1080) })
                {
                    var oldRoster = new RogueRun(29,round:6,difficulty:3,boardSize:Position.RogueSize,
                        upgrades:PermanentUpgrade.Forge,usesProfileUnlocks:true,forgeRanks:0,forgeData:"1,3");
                    using var room = new ForgeWindow(oldRoster,size,_ => false);
                    room.Show();
                    void CaptureTemper(string name)
                    {
                        using var image = new Bitmap(room.Width,room.Height);
                        room.DrawToBitmap(image,room.ClientRectangle);
                        using var png = image.Pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png,100);
                        File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory,$"{name}-{size.Width}.png"),png.ToArray());
                    }
                    void PickForm(Kind kind,string name)
                    {
                        room.Controls.OfType<ArmyPicker.FloatingPiece>().First(f => f.Original == kind).PerformClick();
                        room.Controls.OfType<Button>().Single(b => b.Text == name).PerformClick();
                    }
                    PickForm(Kind.Pawn,"Жнец");
                    CaptureTemper("temper");
                    PickForm(Kind.Knight,"Комета");
                    CaptureTemper("comet");
                    PickForm(Kind.Knight,"Иноходец");
                    room.Controls.OfType<Button>().Single(b => b.Text == "Пробуждение").PerformClick();
                    CaptureTemper("awaken");
                    PickForm(Kind.Queen,"Наследница");
                    room.Controls.OfType<Button>().Single(b => b.Text == "Пробуждение").PerformClick();
                    room.Controls.OfType<Button>().Single(b => b.Text == "Императрица").PerformClick();
                    CaptureTemper("empress");
                }
                var loaded = store.LoadRun();
                Require(loaded != null && loaded.ForgeVisited && loaded.QueensBought == 0 && loaded.Coins == 30 &&
                    Enumerable.Range(0,loaded.Game.Position.SquareCount).Any(i=>loaded.Game.Position.Form(i)?.Id==2),
                    "A free temper survives replay without changing the wallet or hiring a queen");
            }
            finally { File.Delete(progressPath); Directory.Delete(folder); }
            store.WriteRun(null);

            CheckTemperMoves();
            CheckEnemyTempers();
            var cells = new int[100];
            cells[1] = (int)Kind.King;
            cells[0] = (int)Kind.Queen;
            cells[90] = -(int)Kind.King;
            var classic = new Position(cells, 1, Castling.None, -1, 0);
            int ranks = 0;
            for (int level = 1; level <= 3; level++)
            {
                ranks = ForgeTraining.Improve(ranks, Kind.Queen);
                var trained = classic.WithTraining(ranks);
                int farthest = 80;
                Require(trained.LegalMoves().Where(move => move.From == 0 && move.To % 10 == 0).Max(move => move.To / 10) == farthest / 10,
                    "The queen reaches the expected number of squares at each rank");
                var testBoard = (int[])cells.Clone();
                testBoard[90] = 0;
                testBoard[farthest + 10] = -(int)Kind.King;
                Require(new Position(testBoard, 1, Castling.None, -1, 0).WithTraining(ranks).InCheck(-1),
                    "Check detection uses the same range as queen moves");
            }
        }

        private static void CheckEnemyTempers()
        {
            foreach (int side in new[] { 1, -1 })
            {
                var cells = new int[Position.SquareCountFor(Position.BattleSize)];
                cells[0] = 6;
                cells[^1] = -6;
                var layout = new Temper[cells.Length];
                int step = side * Position.BattleSize;
                int edge = side == 1 ? cells.Length - 7 : 6;
                int from = edge - 3 * step;
                cells[from] = 4 * side;
                layout[from] = new Temper(7);
                Position TestBoard() => new Position((int[])cells.Clone(),side,Castling.None,-1,0,forms:layout);
                cells[edge] = -2 * side;
                Require(!TestBoard().LegalMoves().Any(m=>m.From==from && m.To==edge),
                    "A vault capture needs a landing square beyond the target");
                cells[edge-step] = -2 * side;
                Require(!TestBoard().LegalMoves().Any(m=>m.From==from && m.To==edge-step),
                    "A vault capture cannot overwrite another piece");
                cells[edge] = 0;
                var test = TestBoard();
                var jump = test.LegalMoves().Single(m=>m.From==from && m.To==edge-step);
                Require(test.Landing(jump)==edge && test.Apply(jump).Form(edge)?.Id==7,
                    "Both colors land on the square checked by move generation");
            }
            for (int difficulty = 1; difficulty <= 5; difficulty++)
            for (int wins = 0; wins <= 3; wins++)
            {
                var run = new RogueRun(171, round: 3 + wins * 8, difficulty: difficulty, bossWins: wins, wins: wins, previousBossMoves: wins, previousMoves: wins,
                    reserves: difficulty == 2 ? Enumerable.Repeat(Kind.Pawn, wins) : null);
                var p = run.Game.Position;
                var squares = Enumerable.Range(0,p.SquareCount).Where(i => p.Form(i) != null).ToArray();
                Require(squares.Length == wins && squares.All(i => p[i] < 0 && -p[i] <= difficulty &&
                    -p[i] == (p.Form(i).Id + 1) / 2), "Each boss unlocks one eligible enemy temper");
            }
            var board = new int[100];
            board[0] = 6; board[99] = -6; board[55] = -1; board[44] = 5;
            var forms = new Temper[100];
            forms[55] = new Temper(2);
            var position = new Position(board,-1,Castling.None,-1,0).WithForms(forms);
            Require(position.Reach(55,35,false) && !position.Reach(55,65,false) && !position.InCheck(1),
                "Enemy reaper moves down the board");
            var hit = ChessAi.ChooseRogue(position,RogueAi.Grandmaster,default);
            var after = position.Apply(hit);
            Require(hit.From == 55 && hit.To == 44 && after[55] == -1 && after[44] == 0 && after.Form(55)?.Id == 2,
                "AI uses a returning strike against the queen");
            board[55] = -4; board[44] = 0; board[67] = -2; board[58] = 4;
            forms[55] = new Temper(8);
            var castle = new Position(board,-1,Castling.None,-1,0).WithForms(forms);
            var enter = castle.LegalMoves().Single(m => m.From == 67 && m.To == 55);
            var siege = castle.Apply(enter);
            Require(!castle.IsCapture(enter) && siege[55] == -4 && siege.Form(55).Passenger == Kind.Knight &&
                siege.Apply(siege.LegalMoves().Single(m => m.From == 58 && m.To == 55))[55] == -2,
                "Black citadel accepts and releases a black garrison");
        }

        private static void CheckTemperMoves()
        {
            Position Sample(int id,int target=0,int piece=0,Temper state=null){
                var board=new int[100];board[0]=6;board[99]=-6;board[44]=(id+1)/2;
                if(target!=0)board[target]=piece;
                var forms=new Temper[100];forms[44]=state??new Temper(id);
                return new Position(board,1,Castling.None,-1,0).WithForms(forms);
            }
            bool Can(Position p,int to)=>p.LegalMoves().Any(m=>m.From==44 && m.To==to);
            Move Step(int from,int to)=>new Move(from,to);
            Require(Can(Sample(1),45) && !Can(Sample(1),54) && Can(Sample(1,54,-1),54),"Pike separates walking and attack");
            foreach (int id in new[] {1,2,3})
            {
                var moves = id == 1 ? new[] {43,45,53,55} : id == 2 ? new[] {43,45,54,64} : new[] {2,6,20,28,60,68,82,86};
                var captures = id == 1 ? new[] {54} : id == 2 ? new[] {53,55} : new[] {13,15,31,37,51,57,73,75};
                var empty = Sample(id);
                foreach (int to in Enumerable.Range(0,100).Except(new[]{0,44,99}))
                    Require(Can(empty,to) == moves.Contains(to) && Can(Sample(id,to,-1),to) == captures.Contains(to),
                        $"Temper {id} movement and capture at {to}");
            }
            var reaper=Sample(2,55,-1);
            Require(Can(reaper,64) && reaper.Apply(Step(44,55))[44]==1 && reaper.Apply(Step(44,55))[55]==0,"Reaper returns after capturing");
            Require(Can(Sample(3),86) && !Can(Sample(3),65),"Comet uses doubled knight offsets");
            var mule=Sample(4,46,-1,new Temper(4,Takes:1)).Apply(Step(44,46));
            Require(mule.Form(46).Takes==2 && mule.Reach(46,78,true),"Mule unlocks its long jump");
            Require(Can(Sample(5),54) && Can(Sample(5),77) && Can(Sample(6),76),"Both bishop tempers");
            var vault=Sample(7,47,-1);Require(Can(vault,47) && vault.Apply(Step(44,47))[48]==4,"Vault lands beyond the victim");
            var keep=Sample(8,45,2);var entered=keep.Apply(Step(45,44));
            Require(keep.LegalMoves().Any(m=>m.From==45 && m.To==44)==false,"A knight needs its own movement to enter");
            var fortress=Sample(8,56,2);entered=fortress.Apply(Step(56,44));
            Require(fortress.LegalMoves().Any(m=>m.From==56 && m.To==44) && entered.Form(44).Passenger==Kind.Knight && entered.Reach(44,56,true),"Garrison grants its own moves");
            // Apply uses the active side. Test an actual black reply after the garrison enters.
            var board2=new int[100];board2[44]=4;board2[45]=6;board2[47]=-4;board2[99]=-6;
            var forms2=new Temper[100];forms2[44]=new Temper(8);
            var siege=new Position(board2,1,Castling.None,-1,0).WithForms(forms2).Apply(Step(45,44));
            Require(siege.LegalMoves().Any(m=>m.From==47 && m.To==44) && siege.Apply(Step(47,44))[44]==6,"Royal garrison survives the exchange");
            var crowned=Sample(9,0,0,new Temper(9,Moves:6)).Apply(Step(44,45));
            Require(crowned.Form(45).Moves==7 && crowned.Reach(45,95,true),"Seventh move crowns the princess");
            var empress=Sample(9,45,-1,new Temper(9,7,3)).Apply(Step(44,45));
            Require(empress.Form(45).Takes==4 && empress.Reach(45,66,true),"Fourth crowned capture unlocks knight jumps");
        }

        private static void CheckRunMutators(string path)
        {
            var catalog = RunMutatorRule.Catalog;
            Require(catalog.Count(rule => rule.Challenge) == 10 && catalog.Count(rule => !rule.Challenge) == 10 &&
                catalog.Select(rule => rule.Id).Distinct().Count() == 20, "There are ten different challenges and ten player aids");
            Require(!RunMutatorRule.Valid(RunMutator.Fog, 2) && !RunMutatorRule.Valid(RunMutator.SecondDuck, 3) &&
                RunMutatorRule.Valid(RunMutator.Fog, 3), "Mutators require Hard and a second duck requires the first");
            var mask = RunMutator.Fog | RunMutator.Disguise | RunMutator.Stones | RunMutator.Duck | RunMutator.SecondDuck |
                RunMutator.ShortClock | RunMutator.VictoryMoney | RunMutator.AllyKnight;
            var run = new RogueRun(23, difficulty: 3, boardSize: Position.RogueSize, mutators: mask);
            var plain = new RogueRun(23, difficulty: 3, boardSize: Position.RogueSize);
            Require(run.MoveLimit == plain.MoveLimit - 20 && CountSide(run.Game.InitialPosition, 1) == CountSide(plain.Game.InitialPosition, 1) + 1 &&
                run.ScoreMultiplier == plain.ScoreMultiplier * 1.25m * 1.15m * 1.20m * 1.20m * 2.50m * .75m * .65m * 1.15m,
                "The formation, move budget and multiplied score receive the configured modifiers");
            var slot = new SaveSlot(new GameSave(path), null, null);
            slot.Start(true, difficulty: 3, mutators: RunMutator.OneLife | RunMutator.StartingMoney | RunMutator.Insurance);
            Require(slot.Run.Coins == 15 && slot.Run.Lives == 1 && slot.Run.MaxHealth == 1, "Starting currency and health apply once");
            Require(!slot.Run.PendingStrategy, "A fresh profile has no strategic offers");
            slot.Run.Game.Resign(1);
            Require(!slot.Run.Finished && slot.Run.Lives == 1, "Insurance prevents the first regular life loss");
            slot.Run.Advance();
            Require(!slot.Run.PendingStrategy && slot.Run.StrategyOffers.Count == 0, "A fresh profile skips the draft before battle two");
            slot.Run.Game.Resign(1);
            Require(slot.Run.Finished, "Insurance does not prevent a later loss");

            var rays = Parse("k7/8/8/8/8/8/8/R3K3", 1);
            var stone = new Obstacle[rays.SquareCount];
            stone[Square("a4")] = Obstacle.StoneAcross;
            rays = rays.WithObstacles(stone);
            Require(rays.LegalMoves().Any(move => move.From == Square("a1") && move.To == Square("a3")) &&
                !rays.LegalMoves().Any(move => move.From == Square("a1") && move.To >= Square("a4") && move.To % 8 == 0) &&
                !rays.InCheck(-1), "Stone squares stop rook movement and attack rays");
            var pins = Parse("k3r3/8/8/8/8/8/8/4K3", -1);
            var shield = new Obstacle[pins.SquareCount];
            shield[Square("e4")] = Obstacle.Duck;
            pins = pins.WithObstacles(shield);
            Require(pins.MoveDuck(Square("e4"), Square("a4")) == null && pins.MoveDuck(Square("e4"), Square("e3")) != null,
                "A duck can move along the ray while keeping its mover's king safe");
            var fog = Parse("k6q/8/8/8/8/8/8/R3K3", 1);
            var sight = fog.WhiteVisibility(fog.LegalMoves());
            Require(sight[Square("a1")] && sight[Square("a3")] && sight[Square("a8")] && !sight[Square("h8")] &&
                BoardView.IsDisguised(-(int)Kind.Rook) && !BoardView.IsDisguised(-(int)Kind.Queen),
                "Fog reveals reachable squares and a checked king while disguise exempts the king and queen");

            var game = run.Game;
            int[] ducks = Enumerable.Range(0, game.Position.SquareCount).Where(square => game.Position.ObstacleAt(square) == Obstacle.Duck).ToArray();
            Require(ducks.Length == 2 && Enumerable.Range(0, game.Position.SquareCount).Count(square =>
                game.Position.ObstacleAt(square) == Obstacle.StoneAcross || game.Position.ObstacleAt(square) == Obstacle.StoneAlong) == 4,
                "Both ducks and four stones deploy in the same game");
            game.Play(game.Legal[0]);
            Require(game.DuckTurn == 1 && !run.ComputerTurn && game.Legal.Count == 0, "The white duck step precedes the black turn");
            var storage = new GameSave(path);
            storage.WriteRun(run);
            var restored = storage.LoadRun();
            Require(restored != null && restored.Mutators == mask && restored.Game.DuckTurn == 1, "A pending duck action survives reload");
            game = restored.Game;
            int target = Enumerable.Range(0, game.Position.SquareCount).First(square => game.Position.MoveDuck(ducks[1], square) != null);
            Require(!game.TryDuckAction(ducks[0], ducks[1]) &&
                game.TryDuckAction(ducks[1], target) && !game.TryDuckAction(-1, -1) && restored.ComputerTurn && game.WhiteTurns == 1,
                "White may move either duck once without losing another chess move");
            storage.WriteRun(restored);
            var replay = storage.LoadRun();
            Require(replay != null && replay.Game.Position.ObstacleAt(target) == Obstacle.Duck && replay.Game.DuckTurn == 0,
                "A moved duck is restored from the action log");
            var uiStorage = storage.ForSlot(1);
            uiStorage.WriteRun(replay);
            using (var window = new ChessWindow(storage, path + ".mutator-settings")
                { StartPosition = FormStartPosition.Manual, Location = new Point(-15000, -15000) })
            {
                window.Show();
                typeof(ChessWindow).GetMethod("OpenSlot", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(window, new object[] { 0, null, 0, AiLevel.None });
                bool handOff = SpinWait.SpinUntil(() =>
                {
                    Application.DoEvents();
                    var completed = uiStorage.LoadRun();
                    DuckAction reply;
                    return completed != null && completed.Game.Moves.Count == 2 && completed.Game.DuckActionAt(2, out reply) &&
                        completed.Game.DuckTurn == 0 && !completed.ComputerTurn;
                }, 10000);
                var live = (RogueRun)typeof(ChessWindow).GetField("run", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                Require(handOff, "The desktop AI completes its duck action before White moves. " + (live == null ? "No run loaded." :
                    string.Format("Moves: {0}. Duck: {1}. Computer: {2}. Outcome: {3}.",
                        live.Game.Moves.Count, live.Game.DuckTurn, live.ComputerTurn, live.Outcome)));
            }
            uiStorage.WriteRun(null);
            storage.WriteRun(null);

            using (var guide = new GuideWindow(false, new Size(700, 470)))
            {
                var pane = guide.Controls.OfType<StrategyReferencePanel>().Single();
                var list = SetupControls(pane).OfType<ListBox>().Single();
                Require(list.Items.Count == 40, "All 40 strategies are in the guide's own category");
                list.SelectedIndex = 35;
                Require(pane.Controls.OfType<StrategyCard>().Single().AccessibleName == list.Items[35].ToString(),
                    "Selecting a strategy shows its own rarity and detail card");
            }
            using (var setup = new RogueSetupWindow(new SaveSlot[0], 3, new Size(770, 570)))
            {
                setup.Location = new Point(-15000, -15000);
                setup.Show();
                var tab = setup.Controls.OfType<PixelButton>().Single(button => button.Text == "Модификаторы");
                Require(!tab.Enabled && tab.Tip.Contains("Сложный"), "The base setup explains why the modifier page is locked");
                SetupControls(setup).OfType<PixelButton>().Single(button => button.AccessibleName == "Сложный").PerformClick();
                Require(tab.Enabled && tab.Text == "Модификаторы", "The modifier tab becomes available on Hard");
                tab.PerformClick();
                var options = SetupControls(setup).OfType<RogueMutatorsPane>().Single();
                var checks = SetupControls(options).OfType<CheckBox>().ToDictionary(check => check.Text);
                Require(options.Visible && checks.Count == 21 && !checks["Вторая утка"].Enabled, "Both modifier columns allow one or two ducks");
                checks["Утки"].Checked = true;
                checks["Вторая утка"].Checked = true;
                checks["Запас ходов"].Checked = true;
                Require(setup.Mutators == (RunMutator.Duck | RunMutator.SecondDuck | RunMutator.LongClock), "Checkboxes configure the actual run mask");
                checks["Утки"].Checked = false;
                Require(setup.Mutators == RunMutator.LongClock && !checks["Вторая утка"].Checked, "Turning off ducks clears both levels");
            }
        }

        private static void CheckRebalancedMutators(string path)
        {
            Require(RunMutatorRule.Catalog.Where(rule => rule.Challenge).All(rule => rule.Factor >= 1.15m && rule.Factor <= 2.50m) &&
                RunMutatorRule.Catalog.Where(rule => !rule.Challenge).All(rule => rule.Factor >= .40m && rule.Factor <= .80m),
                "The modifier coefficients are in the requested ranges");
            var easier = new RogueRun(27, difficulty: 3, mutators: RunMutator.LongClock);
            var regular = new RogueRun(27, difficulty: 3);
            Require(easier.MoveLimit == regular.MoveLimit + 10 && easier.MutatorMultiplier == .70m, "Extra Time gives ten moves at ×0.70");
            var boss = new RogueRun(27, round: 9, difficulty: 3, mutators: RunMutator.EnemyKnight);
            var opening = new RogueRun(27, difficulty: 3, mutators: RunMutator.EnemyKnight);
            Require(boss.Game.Position.KingSquare(-1) >= 0 && Enumerable.Range(0, boss.Game.Position.SquareCount)
                .Count(square => boss.Game.Position[square] == -(int)Kind.DecoyKing) == 1 &&
                !Enumerable.Range(0, opening.Game.Position.SquareCount).Any(square => opening.Game.Position[square] == -(int)Kind.DecoyKing),
                "Only bosses have the second king");
            var board = new int[64];
            board[Square("h1")] = (int)Kind.King;
            board[Square("a1")] = (int)Kind.Rook;
            board[Square("h8")] = -(int)Kind.King;
            board[Square("a4")] = -(int)Kind.DecoyKing;
            var duel = new Game(new Position(board, 1, Castling.None, -1, 0));
            Play(duel, "a1a4");
            Require(!duel.Finished && duel.Position.KingSquare(-1) == Square("h8") &&
                duel.ScoreHistory.Single().Piece == Kind.DecoyKing, "Taking the decoy scores a capture and leaves the boss fight running");

            var neutral = new Obstacle[64];
            neutral[Square("a4")] = neutral[Square("d5")] = Obstacle.NeutralPawn;
            var barricade = new Game(Parse("3r3k/8/8/8/8/8/8/R6K", 1).WithObstacles(neutral));
            Require(barricade.Legal.All(move => move.From != Square("a4")) &&
                !barricade.Legal.Any(move => move.From == Square("a1") && move.To == Square("a5")), "Neutral pawns stay put and obstruct rays");
            Play(barricade, "a1a4", "d8d5");
            Require(barricade.Position.ObstacleAt(Square("a4")) == Obstacle.None &&
                barricade.Position.ObstacleAt(Square("d5")) == Obstacle.None && barricade.ScoreHistory.Count == 2 &&
                barricade.ScoreHistory[0].Side == 1 && barricade.ScoreHistory[1].Side == -1 &&
                barricade.ScoreHistory.All(entry => entry.Reason == ScoreReason.Capture && entry.Piece == Kind.Pawn),
                "Both sides can capture neutral pawns for their own side");
            var mate = new Game(Parse("7k/5Q2/6K1/8/8/8/8/8", 1).WithObstacles(neutral));
            Play(mate, "f7g7");
            Require(mate.Checkmate && mate.ScoreHistory.All(entry => entry.Piece != Kind.Pawn),
                "Uncaptured neutral pawns give no points when the match ends");
            var storage = new GameSave(path);
            var updated = new RogueRun(27, round: 9, difficulty: 3, mutators: RunMutator.EnemyKnight | RunMutator.EnemyPawns);
            storage.WriteRun(updated);
            Require(storage.LoadRun().Game.Position.RepetitionKey(updated.Game.Legal) == updated.Game.Position.RepetitionKey(updated.Game.Legal),
                "New boss and neutral placements reproduce on reload");
            var previous = new RogueRun(27, difficulty: 3, mutators: RunMutator.ShortClock | RunMutator.AllyKnight | RunMutator.EnemyPawns,
                previousMutatorRules: true);
            storage.WriteRun(previous);
            var loaded = storage.LoadRun();
            Require(loaded != null && loaded.PreviousMutatorRules && loaded.MoveLimit == regular.MoveLimit - 6 &&
                loaded.Game.Position.RepetitionKey(loaded.Game.Legal) == previous.Game.Position.RepetitionKey(previous.Game.Legal),
                "Previously saved runs retain their recorded move limit and formation");
            storage.WriteRun(null);
        }

        private static void CheckBoardInspection(string path)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var run = new RogueRun(23, difficulty: 3, boardSize: Position.RogueSize, strategyStartRound: 1,
                mutators: RunMutator.Stones | RunMutator.EnemyPawns | RunMutator.Duck | RunMutator.Fog | RunMutator.Disguise);
            Require(run.ChooseStrategy(run.StrategyOffers[0], () => true), "The inspector test starts with one chosen strategy");
            var storage = new GameSave(path);
            var slot = storage.ForSlot(1);
            slot.WriteRun(run);
            using (var window = new ChessWindow(storage, path + ".settings")
                { StartPosition = FormStartPosition.Manual, Location = new Point(-15000, -15000) })
            {
                window.Show();
                typeof(ChessWindow).GetMethod("OpenSlot", hidden).Invoke(window, new object[] { 0, null, 0, AiLevel.None });
                var board = window.Controls.OfType<BoardView>().Single();
                var preview = SetupControls(window).OfType<PiecePreview>().Single();
                var position = run.Game.Position;
                var visible = position.WhiteVisibility(run.Game.Legal);
                var squares = Enumerable.Range(0, position.SquareCount).ToArray();
                foreach (var item in new[] { Obstacle.StoneAlong, Obstacle.StoneAcross, Obstacle.Duck, Obstacle.NeutralPawn })
                {
                    int square = squares.First(cell => position.ObstacleAt(cell) == item);
                    ClickInspectedSquare(board, square);
                    string title = item == Obstacle.Duck ? "Утка" : item == Obstacle.NeutralPawn ? "Нейтральная пешка" : "Камень";
                    Require(preview.Visible && preview.AccessibleDescription.StartsWith(title) &&
                        preview.AccessibleDescription.Contains(Position.Name(square, position.Size)),
                        "Neutral objects open the shared inspector");
                }
                int clear = squares.First(square => visible[square] && position.IsEmpty(square));
                ClickInspectedSquare(board, clear);
                Require(preview.AccessibleDescription.StartsWith("Пустая клетка") &&
                    preview.AccessibleDescription.Contains(BoardView.IsLightSquare(clear, position.Size) ? "Светлая клетка" : "Тёмная клетка") &&
                    preview.AccessibleDescription.Contains("нет активных эффектов"), "An empty square describes its original color and effects");
                var location = preview.Controls.OfType<Label>().Single(label => label.Text.Contains(Position.Name(clear, position.Size)));
                Require(preview.Controls.OfType<PixelCaption>().Where(label => label.Visible).All(label => !label.Bounds.IntersectsWith(location.Bounds)),
                    "The subtitle is clear of the title controls");
                foreach (int square in new[] { squares.First(cell => !visible[cell] && position[cell] < 0),
                    squares.First(cell => !visible[cell] && position.IsEmpty(cell)) })
                {
                    ClickInspectedSquare(board, square);
                    Require(preview.AccessibleDescription.StartsWith("Клетка под туманом") &&
                        preview.AccessibleDescription.Contains("Туман войны скрывает содержимое"),
                        "Both occupied and empty fogged squares conceal their contents");
                }
                var strip = window.Controls.OfType<StrategyStrip>().Single();
                var icons = strip.Controls.OfType<PixelButton>().OrderBy(button => button.Left).ToArray();
                Require(icons.Length == 3 && icons.All(button => button.Visible && button.Text.Length == 0) &&
                    icons[0].CenteredGlyph != null && icons.Skip(1).All(button => !button.Enabled && button.CenteredGlyph == null),
                    "The route displays a strategy icon and two empty slots with fixed positions");
                bool selectedTab = false;
                using (var close = new Timer { Interval = 25 })
                {
                    close.Tick += delegate
                    {
                        var popup = window.OwnedForms.OfType<PixelDialog>().FirstOrDefault(dialog => dialog.Visible);
                        if (popup == null) return;
                        var buffs = popup as BuffsWindow;
                        selectedTab = buffs != null && buffs.Controls.OfType<StrategyCard>().Any(card =>
                            card.Visible && card.Emphasized && card.AccessibleName == run.StrategyAt(0).Name);
                        popup.DialogResult = DialogResult.OK;
                    };
                    close.Start();
                    icons[0].PerformClick();
                }
                Require(selectedTab, "The route icon opens the shared Buffs dialog at the chosen strategy");
                var activeRun = (RogueRun)typeof(ChessWindow).GetField("run", hidden).GetValue(window);
                typeof(ChessWindow).GetMethod("PlayMove", hidden).Invoke(window, new object[] { activeRun.Game.Legal[0] });
                var hint = (Label)typeof(ChessWindow).GetField("hint", hidden).GetValue(window);
                Require(activeRun.Game.DuckTurn == 1 && !hint.Visible && hint.Text.Length == 0,
                    "Duck placement does not show messages below the roguelike move limit");
            }
            slot.WriteRun(null);
        }

        private static void CheckRunFeatures()
        {
            var run = Enumerable.Range(1, 200).Select(seed => new RogueRun(seed, round: 25, coins: 90, lives: 2,
                difficulty: 4, inShop: true, equipment: new RogueEquipment { HeartLimitLoss = 1 },
                reserves: new[] { Kind.Pawn }, pendingStalemate: true,
                mutators: RunMutator.ShortClock | RunMutator.AllyKnight | RunMutator.Duck | RunMutator.SecondDuck,
                previousMutatorRules: true))
                .First(candidate => candidate.Shop.Stock.Any(offer => !offer.RequiresChoice && offer.Item != ShopItem.Rest &&
                    !string.IsNullOrEmpty(offer.CostText) && candidate.CanBuy(offer)));
            var bought = run.Shop.Stock.First(offer => !offer.RequiresChoice && offer.Item != ShopItem.Rest &&
                !string.IsNullOrEmpty(offer.CostText) && run.CanBuy(offer));
            Require(run.Buy(bought, () => true), "The feature dialog test has an active shop trade-off");
            using (var dialog = new BuffsWindow(run, new Size(700, 470))
                { StartPosition = FormStartPosition.Manual, Location = new Point(-15000, -15000) })
            {
                dialog.Show();
                var tabs = dialog.Controls.OfType<PixelButton>().ToArray();
                Require(dialog.Text == "Особенности" && tabs.Any(button => button.Text == "Усиления"), "The run feature menu has the new names");
                tabs.Single(button => button.Text == "Усложнения").PerformClick();
                var text = SetupControls(dialog).OfType<Label>().Where(label => label.Visible).Select(label => label.Text).ToArray();
                Require(new[] { "Постоянные", "Временные", "Модификаторы", "Резерв противника", "Первый пат", "Чёрный маршал",
                    "Короткий срок", "Слон в резерве", "Вторая утка", "Множитель очков ×1,15", "Множитель очков ×0,85" }
                    .All(text.Contains) && text.Contains(bought.CostText) && text.Contains(bought.Effect),
                    "Current complications show the price and reward, and saved modifiers use their original effects");
            }
        }

        private static void ClickInspectedSquare(BoardView board, int square)
        {
            Rectangle bounds = board.SquareBounds(square);
            typeof(BoardView).GetMethod("OnMouseClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(board,
                new object[] { new MouseEventArgs(MouseButtons.Left, 1, bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2, 0) });
        }

        private static void CheckWideRogueBoard(string path)
        {
            var storage = new GameSave(path);
            var slot = new SaveSlot(storage, null, null);
            slot.Start(true, difficulty: 1, opponent: RogueAi.Beginner);
            Require(slot.Run.Game.Position.Size == 13 && slot.Run.Game.Position.RankCount == 10 && slot.Run.Game.InitialPosition.KingSquare(-1) >= 117,
                "New roguelike slot starts on 13×10 with the black king on rank ten");
            var wide = slot.Run;
            wide.Game.Play(wide.Game.Legal[0]);
            wide.Game.Play(wide.Game.Legal[0]);
            storage.WriteRun(wide);
            var wideRestored = storage.LoadRun();
            Require(wideRestored != null && wideRestored.BoardSize == 13 && wideRestored.Game.Position.SquareCount == 130 &&
                wideRestored.Game.History.SequenceEqual(wide.Game.History), "13×10 save replay preserves the real board and moves");
            int extendedPlan = RogueShop.EncodeForgePlan(128,1,129,2);
            Require(RogueShop.FirstForgeSquare(extendedPlan)==128 && RogueShop.SecondForgeSquare(extendedPlan)==129 &&
                RogueShop.ForgeStepsAt(extendedPlan,129)==2, "Forge choices preserve indices above 127");
            var run = new RogueRun(7, difficulty: 1, boardSize: Position.RogueSize);
            run.Game.Play(run.Game.Legal[0]);
            var backRank = run.Game.Legal.First(move => move.From >= 90);
            run.Game.Play(backRank);
            storage.WriteRun(run);
            var restored = storage.LoadRun();
            Require(restored != null && restored.BoardSize == 10 && restored.Game.History.SequenceEqual(run.Game.History),
                "Wide run replays moves from a two-digit rank");
            var boss = new RogueRun(7, round: 9, difficulty: 3, boardSize: Position.RogueSize);
            Require(boss.Game.Position.Size == 10 && boss.PieceMarks(0)[boss.Game.Position.KingSquare(-1)] == RogueMark.Boss,
                "Wide boss room marks the king on rank ten");
            var shop = new RogueRun(7, round: 5, difficulty: 1, inShop: true, boardSize: Position.RogueSize);
            storage.WriteRun(shop);
            var restoredShop = storage.LoadRun();
            Require(restoredShop != null && restoredShop.InShop && restoredShop.Shop.Preview.Size == 10 &&
                restoredShop.LeaveShop(() => true) && restoredShop.Game.Position.Size == 10,
                "A saved wide shop keeps its preview and next battle on 10×10");
            var legacy = new RogueRun(7, difficulty: 1);
            legacy.Game.Play(legacy.Game.Legal[0]);
            storage.WriteRun(legacy);
            restored = storage.LoadRun();
            Require(restored != null && restored.BoardSize == 8 && restored.Game.History.SequenceEqual(legacy.Game.History),
                "Existing 8×8 roguelike saves retain their move history");
            storage.WriteRun(null);

            var pieces = new int[100];
            pieces[0] = (int)Kind.King;
            pieces[99] = -(int)Kind.King;
            pieces[10] = (int)Kind.Rook;
            pieces[69] = (int)Kind.Pawn;
            pieces[88] = -(int)Kind.Pawn;
            pieces[81] = (int)Kind.Pawn;
            var position = new Position(pieces, -1, Castling.None, -1, 0);
            var advance = position.LegalMoves().Single(move => move.From == 88 && move.To == 68);
            position = position.Apply(advance);
            var capture = position.LegalMoves().Single(move => move.Special == Special.EnPassant);
            Require(position.Apply(capture)[68] == 0 && RogueEncounter.Follow(68, capture, position) == -1,
                "Wide board en passant captures and tracks the correct square");
            Require(position.LegalMoves().Count(move => move.To == 91 && move.Promotion != Kind.None) == 4 &&
                position.LegalMoves().Any(move => move.From == 10 && move.To == 19),
                "Wide board supports rank-ten promotion and nine-square rook moves");

            using (var board = new BoardView { Size = new Size(420, 420) })
            {
                board.ShowPosition(run.Game, -1, new List<Move>());
                int clicked = -1;
                board.SquareClicked += square => clicked = square;
                var click = typeof(BoardView).GetMethod("OnMouseClick", BindingFlags.Instance | BindingFlags.NonPublic);
                click.Invoke(board, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 419, 0, 0) });
                Require(clicked == 99 && board.SquareBounds(99) == new Rectangle(378, 0, 42, 42),
                    "The rendered top-right square and pointer hit agree");
                board.SetOrientation(true);
                click.Invoke(board, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 419, 0, 0) });
                Require(clicked == 0, "Wide board hit testing follows orientation");
                board.ShowPosition(wide.Game,-1,new List<Move>());
                board.Size = new Size(546,420);
                foreach (bool flipped in new[] { false, true })
                {
                    board.SetOrientation(flipped);
                    for (int square = 0; square < 130; square++)
                    {
                        Rectangle bounds = board.SquareBounds(square);
                        click.Invoke(board,new object[] { new MouseEventArgs(MouseButtons.Left,1,bounds.Right-1,bounds.Bottom-1,0) });
                        Require(clicked == square && bounds.Size == new Size(42,42), "All 130 square cells match pointer hits in both orientations");
                    }
                }
                using (var bitmap = new Bitmap(546,420))
                    board.DrawToBitmap(bitmap, new Rectangle(0,0,546,420));
            }

            using (var window = new ChessWindow(new GameSave(path + ".wide-ui"))
                { StartPosition = FormStartPosition.Manual, Location = new Point(-15000, -15000) })
            {
                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                window.Show();
                typeof(ChessWindow).GetMethod("StartRogueSlot", hidden).Invoke(window, new object[] { 0, 1, RogueAi.Beginner });
                var board = window.Controls.OfType<BoardView>().Single();
                foreach (Size size in new[] { window.MinimumSize, new Size(1480, 850) })
                {
                    window.Size = size;
                    var corner = board.SquareBounds(129);
                    Require(board.Visible && corner.Right == board.Width && corner.Top == 0 &&
                        board.Width == corner.Width * 13 && board.Height == corner.Height * 10 && corner.Width == corner.Height,
                        "The wide board fits with square cells");
                    using (var bitmap = new Bitmap(window.ClientSize.Width, window.ClientSize.Height))
                        window.DrawToBitmap(bitmap, window.ClientRectangle);
                }
                typeof(ChessWindow).GetMethod("OpenSlot", hidden).Invoke(window, new object[] { 1, true, 0, AiLevel.None });
                Require(board.Width == board.SquareBounds(129).Width * 13, "The alternate roguelike start opens a wide board");
                typeof(ChessWindow).GetMethod("OpenSlot", hidden).Invoke(window, new object[] { 1, false, 0, AiLevel.None });
                Require(board.Width == board.Height && board.Width == board.SquareBounds(63).Width * 8, "Switching from roguelike redraws a square 8×8 classic board");
            }
            new GameSave(path + ".wide-ui").ForSlot(1).WriteRun(null);
            new GameSave(path + ".wide-ui").ForSlot(2).Write(null);

            slot.Start(false);
            Require(slot.Classic.Game.Position.Size == 8, "Classic slot remains on 8×8");
        }

        private static void CheckMatchAuthority()
        {
            var authority = new MatchAuthority(5);
            authority.Start(100);
            var e4 = new MatchPacket(MatchMessage.MoveRequest, 0, Square("e2"), Square("e4"));
            MatchPacket? reply;
            Require(!authority.Accept(-1, e4, out reply) && authority.Game.Moves.Count == 0,
                "Authority rejects the wrong side");
            Require(!authority.Accept(1, new MatchPacket(MatchMessage.MoveRequest, 0, Square("e2"), Square("e5")), out reply),
                "Authority rejects illegal moves");
            authority.Tick(1100);
            Require(authority.Accept(1, e4, out reply) && reply.HasValue && reply.Value.Ply == 1 && reply.Value.White == 299000,
                "Authority confirms moves with its current clock");
            Require(!authority.Accept(-1, e4, out reply) && authority.Game.Moves.Count == 1,
                "Authority rejects a stale move number");
            reply = authority.Tick(301100);
            Require(reply.HasValue && reply.Value.Type == MatchMessage.TimedOut && reply.Value.Black == 0 && authority.Game.TimedOut,
                "Authority flags the active color and publishes the result");
        }

        private static void ClickBoard(BoardView board, int file, int row)
        {
            int cell = board.Width / 8, inset = (board.Width % 8) / 2;
            typeof(BoardView).GetMethod("OnMouseClick", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(board, new object[] { new MouseEventArgs(MouseButtons.Left, 1,
                    inset + file * cell + cell / 2, inset + row * cell + cell / 2, 0) });
        }

        private static void CheckLan(string path)
        {
            var settings = new LanSettings("Клубная партия", 5, 2);
            CheckLanDiscovery(settings);
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var deadline = new CancellationTokenSource(4000))
                {
                    var hostTask = LanConnection.HostAsync(listener, settings, deadline.Token);
                    var guestTask = LanConnection.JoinAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port, deadline.Token);
                    Require(Task.WaitAll(new Task[] { hostTask, guestTask }, 5000), "Two LAN peers complete their handshake");
                    using (var hostSeat = hostTask.Result)
                    using (var guestSeat = guestTask.Result)
                    using (var hostWindow = new ChessWindow(new GameSave(path + ".host")))
                    using (var guestWindow = new ChessWindow(new GameSave(path + ".guest")))
                    {
                        Require(guestSeat.Settings.Name == settings.Name && guestSeat.Settings.Minutes == 5 && guestSeat.Settings.Rounds == 2,
                            "The guest receives the host's lobby settings");
                        Require(!guestSeat.BeginCountdown(0) && guestSeat.Tick(0, text => { }) == null,
                            "The guest cannot start the game");
                        hostSeat.SelectColor(1);
                        guestSeat.SelectColor(-1);
                        Require(guestSeat.SendChat("Привет!"), "The guest sends a UTF-8 lobby message");
                        string chat = null;
                        Require(SpinWait.SpinUntil(() =>
                        {
                            hostSeat.Tick(0, text => chat = text);
                            guestSeat.Tick(0, text => { });
                            return chat != null && hostSeat.PeerPreference == -1 && guestSeat.PeerPreference == 1;
                        }, 2000) && chat == "Привет!", "Chat and both color choices arrive in the lobby");
                        Require(hostSeat.BeginCountdown(0) && !hostSeat.BeginCountdown(0), "Only the host starts one countdown");
                        Require(SpinWait.SpinUntil(() => { guestSeat.Tick(0, text => { }); return guestSeat.Counting; }, 2000),
                            "The countdown reaches the guest");
                        for (int i = 0; i < 5; i++)
                        {
                            long elapsed = i * 1000;
                            Require(hostSeat.Seconds(elapsed) == 5 - i && guestSeat.Seconds(elapsed) == 5 - i &&
                                hostSeat.Tick(elapsed, text => { }) == null && guestSeat.Tick(elapsed, text => { }) == null,
                                "The game does not start before the countdown ends");
                        }
                        NetworkMatch guestMatch = null;
                        using (var host = hostSeat.Tick(5000, text => { }))
                        {
                            Require(host != null && SpinWait.SpinUntil(() =>
                            {
                                guestMatch = guestSeat.Tick(5000, text => { });
                                return guestMatch != null;
                            }, 2000), "Both clients start after the countdown");
                            using (var guest = guestMatch) CheckLanBoards(path, host, guest, hostWindow, guestWindow);
                        }
                    }
                }
            }
            finally { listener.Stop(); }

            var waiting = new TcpListener(IPAddress.Loopback, 0);
            waiting.Start();
            using (var cancel = new CancellationTokenSource())
            {
                var accept = LanConnection.HostAsync(waiting, settings, cancel.Token);
                cancel.Cancel();
                Require(SpinWait.SpinUntil(() => accept.IsCompleted, 2000) && accept.IsCanceled,
                    "Closing the host window interrupts its pending accept");
            }
        }

        private static void CheckLanBoards(string path, NetworkMatch host, NetworkMatch guest, ChessWindow hostWindow, ChessWindow guestWindow)
        {
            hostWindow.StartNetworkMatch(host);
            guestWindow.StartNetworkMatch(guest);
            Require(host.CanMove && !guest.CanMove && host.Minutes == 5 && guest.Minutes == 5,
                "Host is white, guest is black and both use the host's clock setting");
            var hostBoard = hostWindow.Controls.OfType<BoardView>().Single();
            var guestBoard = guestWindow.Controls.OfType<BoardView>().Single();
            var update = typeof(ChessWindow).GetMethod("UpdateClock", BindingFlags.Instance | BindingFlags.NonPublic);
            Action pump = delegate { update.Invoke(hostWindow, null); update.Invoke(guestWindow, null); };
            ClickBoard(guestBoard, 3, 6);
            ClickBoard(guestBoard, 3, 4);
            Require(guest.Game.Moves.Count == 0, "Guest cannot play on white's turn");
            ClickBoard(hostBoard, 4, 6);
            ClickBoard(hostBoard, 4, 4);
                    Require(SpinWait.SpinUntil(() => { pump(); return guest.WaitingForConfirmation || guest.Game.Moves.Count == 2; }, 2000),
                        "Guest premove is sent automatically after e4");
            Require(SpinWait.SpinUntil(() => { pump(); return guest.Game.Moves.Count == 2; }, 2000), "Black's move is confirmed over TCP");
            Require(host.Game.History.SequenceEqual(new[] { "e4", "e5" }) && guest.Game.History.SequenceEqual(host.Game.History),
                "Both native boards and move histories agree, including the flipped black orientation");
            typeof(ChessWindow).GetMethod("UpdateNetwork", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(guestWindow, new object[] { null, true });
            Require(SpinWait.SpinUntil(() => { pump(); return guest.Game.Resigned; }, 2000) && host.Game.Result == guest.Game.Result,
                "Resignation by the guest is confirmed on both sides");
            Require(host.HostScore == 1 && guest.HostScore == 1 && host.MoreRounds && guest.MoreRounds,
                "The result of the first round is tallied on both clients");
            typeof(ChessWindow).GetMethod("StartNextRound", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(hostWindow, null);
            Require(SpinWait.SpinUntil(() => { pump(); return guest.Round == 2; }, 2000) && host.Round == 2 &&
                guest.CanMove && !host.CanMove && guest.Game.Moves.Count == 0 && guest.HostScore == 1,
                "The host advances the series, both boards reset and colors swap");
            typeof(ChessWindow).GetMethod("UpdateNetwork", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(hostWindow, new object[] { null, true });
            Require(SpinWait.SpinUntil(() => { pump(); return guest.Game.Resigned; }, 2000) &&
                guest.GuestScore == 1 && !host.MoreRounds && !guest.MoreRounds, "The series ends at the selected limit");
            host.Dispose();
            Require(SpinWait.SpinUntil(() => { pump(); return !guest.Connected; }, 2000) && !guest.CanMove && guest.HostScore == 1,
                "Disconnect keeps the completed series score");
            Require(!File.Exists(path + ".host.slot1") && !File.Exists(path + ".guest.slot1"), "LAN games leave save slots untouched");
        }

        private static void CheckLanDiscovery(LanSettings settings)
        {
            int port;
            using (var probe = new UdpClient(0)) port = ((IPEndPoint)probe.Client.LocalEndPoint).Port;
            using (var host = new LanDiscovery(settings, port))
            using (var browser = new LanDiscovery(port: port, addresses: new[] { IPAddress.Loopback }))
            {
                var elapsed = System.Diagnostics.Stopwatch.StartNew();
                Require(SpinWait.SpinUntil(() =>
                {
                    long now = elapsed.ElapsedMilliseconds;
                    browser.Tick(now); host.Tick(now, 1); browser.Tick(now);
                    return browser.Listings.Any();
                }, 4500), "Browser discovers a LAN lobby over UDP");
                var listing = browser.Listings.Single();
                Require(listing.Players == 1 && listing.Settings.Name == settings.Name && listing.Settings.Rounds == 2,
                    "Discovery carries room settings and an available seat");
                Require(SpinWait.SpinUntil(() =>
                {
                    long now = elapsed.ElapsedMilliseconds;
                    browser.Tick(now); host.Tick(now, 2); browser.Tick(now);
                    return browser.Listings.Single().Players == 2;
                }, 4500), "Discovery updates a full lobby");
                browser.Tick(elapsed.ElapsedMilliseconds + 5100);
                Require(!browser.Listings.Any(), "Discovery removes stale lobbies");
            }
        }

        private static void CheckWindow(string path)
        {
            CheckWideRogueBoard(path);
            CheckClassicPresentation();
            CheckClassicSetup(path);
            CheckSetupVisualBounds(path);
            CheckMusicWindow(path);
            CheckPauseMenu();
            CheckArchiveBrowser(path);
            CheckTutorialRendering();
            CheckRoundMilestone();
            CheckLan(path);
            CheckAiAndArchive(path);
            CheckRunArchive(path);
            CheckRogueShop(path);
            CheckTieredShop(path);
            CheckShopRefresh(path);
            CheckRogueDifficulty(path);
            CheckRoguePresentation(path);
            CheckMentorAndLeaderboard(path);
            CheckProfiles(path);
            CheckProgression(path);
            CheckLocalization(path);
            CheckDeveloperMode(path);
            CheckQuickMute(path);
            CheckGraphics(path);
            CheckLoading(path);
            using (var dialog = new DialogProbe())
            {
                var close = (PixelButton)dialog.CancelButton;
                using (var image = new Bitmap(close.Width, close.Height))
                {
                    close.DrawToBitmap(image, close.ClientRectangle);
                    Rectangle cross = FindPixels(image, Color.FromArgb(255, 242, 212).ToArgb());
                    Require(cross.Width == 10 && cross.Height == 10 &&
                        (cross.Left + cross.Right) / 2 == close.Width / 2 &&
                        Math.Abs(close.Top + (cross.Top + cross.Bottom) / 2 - 26) <= 1 &&
                        dialog.ClientSize.Width - close.Right == 12 && close.DialogResult == DialogResult.Cancel,
                        "The pixel cross is centered in the dialog header and cancels the action");
                }
            }
            var save = new GameSave(path);
            Require(save.Load() == null, "Continue is unavailable before the first game");
            CheckRun(save.ForRun());
            string optionsPath = path + ".settings";
            try
            {
                var defaults = ViewOptions.Load(optionsPath);
                Require(defaults.Display == DisplayMode.Windowed && defaults.Falling && defaults.Coordinates && defaults.MoveHints,
                    "Missing settings fall back to defaults");
                var customized = new ViewOptions
                {
                    Display = DisplayMode.Fullscreen, Falling = false, Coordinates = false, MoveHints = false,
                    Audio = new AudioLevels(80, 0, 42, 91, true)
                };
                Require(customized.Save(optionsPath), "Settings save succeeds");
                var restored = ViewOptions.Load(optionsPath);
                Require(restored.Display == DisplayMode.Fullscreen && !restored.Falling && !restored.Coordinates && !restored.MoveHints,
                    "Screen and appearance settings persist");
                Require(restored.Audio.Master == 80 && restored.Audio.Music == 0 && restored.Audio.Effects == 42 &&
                    restored.Audio.Buttons == 91 && restored.Audio.Muted, "Each audio control persists independently");
                Require(defaults.Save(optionsPath) && ViewOptions.Load(optionsPath).Display == DisplayMode.Windowed,
                    "Existing settings can be replaced");
                File.WriteAllText(optionsPath, "14");
                Require(ViewOptions.Load(optionsPath).Audio.Music == AudioLevels.Defaults.Music,
                    "Old settings use the default audio levels");
            }
            finally { if (File.Exists(optionsPath)) File.Delete(optionsPath); }
            using (var window = new ChessWindow(save))
            {
                var menu = window.Controls.OfType<MenuView>().Single();
                var buttons = menu.Controls.OfType<PixelButton>().ToDictionary(button => button.Text);
                var rogue = buttons["Рогалик"];
                var classic = buttons["Классика"];
                var exit = buttons["Выход"];
                Require(window.Text == "Chessbound" && rogue.Top == classic.Top && rogue.Width == classic.Width &&
                    Math.Abs(rogue.Left + classic.Right - menu.Width) <= 1 &&
                    menu.Controls.OfType<RunLeaderboard>().Single().Left <= 24 &&
                    rogue.Right < classic.Left && classic.Right == exit.Right && rogue.Left == buttons["Справочник"].Left,
                    "Both modes span the menu above the utility row");
                foreach (string key in new[] { "Профиль", "Настройки", "Справочник" })
                    Require(buttons[key].CenteredGlyph != null && buttons[key].Tip == key &&
                        buttons[key].Top == exit.Top && buttons[key].Width == buttons[key].Height,
                        "Menu tools are square icons with translated tooltips");
                window.StartPosition = FormStartPosition.Manual;
                var originalBounds = window.Bounds;
                window.SetDisplay(DisplayMode.Fullscreen);
                Require(window.Display == DisplayMode.Fullscreen && window.Bounds == Screen.FromControl(window).Bounds,
                    "Fullscreen covers the monitor");
                window.SetDisplay(DisplayMode.Windowed);
                Require(window.Display == DisplayMode.Windowed && window.Bounds == originalBounds,
                    "Exiting fullscreen restores the window size and location: " + originalBounds + " -> " + window.Bounds);
                using (var menuImage = new Bitmap(window.Width, window.Height))
                    window.DrawToBitmap(menuImage, new Rectangle(Point.Empty, menuImage.Size));
                window.NewGame();
                window.Size = window.MinimumSize;
                var board = window.Controls.OfType<BoardView>().Single();
                var click = typeof(BoardView).GetMethod("OnMouseClick", BindingFlags.Instance | BindingFlags.NonPublic);
                int size = board.Width / 8, inset = (board.Width % 8) / 2;
                foreach (int row in new[] { 6, 4 })
                    click.Invoke(board, new object[] { new MouseEventArgs(MouseButtons.Left, 1,
                        inset + 4 * size + size / 2, inset + row * size + size / 2, 0) });
                var panel = window.Controls.OfType<Panel>().Single(control =>
                    control.Controls.OfType<Label>().Any(label => label.Text == "Чёрные ходят"));
                var gear = window.Controls.OfType<PixelButton>().Single(button => button.Text == "Меню партии (Esc)");
                var book = window.Controls.OfType<PixelButton>().Single(button => button.Text == "Справочник");
                Require(panel.Right < board.Left && gear.Top < board.Top && gear.Right == window.ClientSize.Width - 20,
                    "Statistics are left of the board and the menu gear is at the top-right");
                Require(book.Right < gear.Left && book.Top == gear.Top &&
                    menu.Controls.OfType<PixelButton>().Any(button => button.Text == "Справочник"),
                    "The guide is available on the main screen and next to the game gear");
                Require(panel.Controls.OfType<Label>().Any(label => label.Text == "Чёрные ходят"),
                    "Board clicks update the side to move in the statistics panel");
                var historyView = window.Controls.OfType<MoveHistoryView>().Single();
                var moveList = historyView.Controls.OfType<ListBox>().Single();
                Require(moveList.Items.Count == 1 && moveList.Items[0].ToString().Contains("e4"),
                    "Classic move history displays legal moves");
                using (var agreement = new PixelButton("Ничья по соглашению", Color.Purple) { Size = new Size(228, 48) })
                    CheckButtonDrawing(agreement);
                using (var preview = new Bitmap(window.Width, window.Height))
                {
                    window.DrawToBitmap(preview, new Rectangle(Point.Empty, preview.Size));
                    var emptySquare = new Rectangle(inset + 3 * size, inset + 3 * size, size, size);
                    using (var renderedBoard = new Bitmap(board.Width, board.Height))
                    {
                        board.DrawToBitmap(renderedBoard, board.ClientRectangle);
                        var boardColor = renderedBoard.GetPixel(emptySquare.X + size / 2, emptySquare.Y + size / 2);
                        var pieceColor = renderedBoard.GetPixel(inset + 4 * size + size / 2, inset + 7 * size + size / 2);
                        Require(boardColor != pieceColor, "Board renders square and piece colors");
                    }
                }
                foreach (Size layoutSize in new[] { window.MinimumSize, new Size(1480, 850) })
                {
                    window.Size = layoutSize;
                var frame = window.BoardFrameBounds;
                Require(panel.Left == window.ClientSize.Width - historyView.Right && panel.Width == historyView.Width &&
                    panel.Top == frame.Top && historyView.Top == frame.Top && panel.Bottom == frame.Bottom &&
                    historyView.Bottom == frame.Bottom && panel.Right < frame.Left && historyView.Left > frame.Right &&
                    frame.Contains(board.Bounds) && board.Width == board.Height && board.Width % 8 == 0,
                    "Symmetric classic panels bracket a framed 8x8 board with square cells");
                }
                var longGame = new Game();
                for (int i = 0; i < 80; i++) longGame.History.Add(i % 2 == 0 ? "Nf3" : "Nc6");
                historyView.UpdateHistory(longGame);
                Require(moveList.Items.Count == 40 && moveList.TopIndex > 0 &&
                    moveList.Items[39].ToString() == "40. Nf3 Nc6", "Classic history pairs both moves and scrolls to the latest");
                window.Location = new Point(-15000, -15000);
                window.Show();
                CheckRunLayout(window);
            }
            save.ForSlot(3).WriteRun(null);
            var slot1 = save.ForSlot(1);
            var resumed = slot1.Load();
            Require(resumed != null && resumed.History.SequenceEqual(new[] { "e4" }) && resumed.Position.Side == -1,
                "Saved native game restores move and side after closing");
            resumed.Resign();
            slot1.Write(resumed);
            Require(slot1.Load().Resigned && save.ForSlot(2).Load() == null && save.ForSlot(3).LoadRun() == null,
                "Classic resignation is recorded independently of the other slots");
            var legacy = new Game();
            Play(legacy, "d2d4");
            var migrated = new SaveSlot(save.ForSlot(3), new ClassicMatch(game: legacy), null);
            Require(migrated.Occupied && save.ForSlot(3).Load().History.Last() == "d4", "Legacy session can be migrated");
            var timed = new ClassicMatch(5, 2);
            timed.Resume(1000);
            timed.Pause(3400);
            save.ForSlot(2).WriteClassic(timed);
            var restoredClock = save.ForSlot(2).LoadClassic();
            Require(restoredClock.Round == 2 && restoredClock.Minutes == 5 && restoredClock.WhiteTime == 297600 &&
                restoredClock.BlackTime == 300000 && !restoredClock.Running, "A saved timed rematch restores the clock and round");
            restoredClock.Resume(5000);
            restoredClock.Update(302600);
            save.ForSlot(2).WriteClassic(restoredClock);
            Require(save.ForSlot(2).LoadClassic().Game.TimedOut, "A finished timed game restores its result");
        }

        private static void CheckLocalization(string path)
        {
            string settings = path + ".locale";
            var save = new GameSave(path + ".locale-game");
            try
            {
                File.WriteAllLines(settings, new[] { "6", "80 50 40 20 0" });
                Require(ViewOptions.Load(settings).Language == "ru", "Existing settings default to Russian");
                using (var window = new ChessWindow(save, settings))
                using (var picker = new Timer { Interval = 30 })
                {
                    window.Show();
                    var menu = window.Controls.OfType<MenuView>().Single();
                    var selector = menu.Controls.OfType<PixelButton>().Single(button => button.Text == "RU");
                    Require(selector.Right <= menu.ClientSize.Width && menu.ClientSize.Width - selector.Right < 25 &&
                        selector.Bottom <= menu.ClientSize.Height && menu.ClientSize.Height - selector.Bottom < 25,
                        "The language button is inside the lower right corner");
                    bool choicesVisible = false;
                    picker.Tick += delegate
                    {
                        var dialog = Application.OpenForms.OfType<ActionWindow>().FirstOrDefault();
                        if (dialog == null) return;
                        picker.Stop();
                        var choices = dialog.Controls.OfType<PixelButton>().Where(button => button != dialog.CancelButton).ToArray();
                        choicesVisible = choices.Select(button => button.Text).SequenceEqual(Lang.Names);
                        var english = choices.FirstOrDefault(button => button.Text == "English");
                        if (english == null) dialog.Close();
                        else english.PerformClick();
                    };
                    picker.Start();
                    selector.PerformClick();
                    Require(choicesVisible && window.NextLanguage == "en" && window.IsDisposed,
                        "The selector offers Russian and English and applies a new language without an exit prompt");
                }
                var restored = ViewOptions.Load(settings);
                Require(restored.Language == "en" && restored.Audio.Master == 80 && !restored.MoveHints,
                    "Changing language preserves other settings");
                restored.Language = "de";
                Require(restored.Save(settings) && ViewOptions.Load(settings).Language == "ru",
                    "Settings for a removed language fall back to Russian");
                string[] kingNames = { "Король", "King" };
                for (int i = 0; i < Lang.Codes.Length; i++)
                {
                    Lang.Select(Lang.Codes[i]);
                    using (var window = new ChessWindow(save, settings))
                    {
                        var game = new Game();
                        game.Resign(1);
                        Require(window.Text == "Chessbound" && RogueRun.PieceName(Kind.King) == kingNames[i] &&
                            game.Result == Game.ColorName(1) + Lang.Get(" сдались."),
                            "Switching languages updates the window, cached piece names and game results");
                    }
                    using (var setup = new RogueSetupWindow(new SaveSlot[0], 3, new Size(770, 570)))
                    {
                        var preview = setup.Controls.OfType<DialogArtPanel>().Single();
                        Require(preview.Controls.Cast<Control>().All(control => preview.ClientRectangle.Contains(control.Bounds)) &&
                            SetupControls(setup).OfType<PixelButton>().Where(b => b.Parent is DialogArtPanel)
                                .All(b => b.Parent.ClientRectangle.Contains(b.Bounds)),
                            "The compact run setup leaves enough space for every localized description");
                    }
                }
            }
            finally
            {
                Lang.Select(Lang.Default);
                File.Delete(settings);
            }
        }

        private static void CheckQuickMute(string path)
        {
            string settings = path + ".mute-settings";
            var audio = GameAudio.Levels;
            try
            {
                using (var window = new ChessWindow(new GameSave(path + ".mute"), settings))
                using (var outer = new DialogProbe())
                {
                    window.Opacity = 0;
                    window.Show();
                Require(!window.Controls.OfType<MenuView>().Single().Controls.OfType<SoundButton>().Any(), "No quick mute in menu");
                    outer.Shown += delegate
                    {
                        using (var inner = new DialogProbe())
                        {
                            inner.Shown += delegate
                            {
                            Require(!inner.Controls.OfType<SoundButton>().Any(), "No quick mute on dialogs");
                                inner.DialogResult = DialogResult.Cancel;
                            };
                            inner.ShowDialog(outer);
                        }
                        outer.DialogResult = DialogResult.Cancel;
                    };
                    outer.ShowDialog(window);
                }
            }
            finally
            {
                GameAudio.SetLevels(audio);
                File.Delete(settings);
            }
        }

        private static void CheckDeveloperMode(string path)
        {
            string folder = path + ".developer";
            Directory.CreateDirectory(folder);
            try
            {
                string settings = Path.Combine(folder, "settings.txt");
                var options = ViewOptions.Load(settings);
                Require(!options.DeveloperMode, "Developer mode defaults to off");
                options.DeveloperMode = true;
                Require(options.Save(settings) && ViewOptions.Load(settings).DeveloperMode, "Developer mode persists");

                var profile = new ProfileProgress(folder);
                bool bought;
                profile.Buy(Progression.Tree[0], out bought, developerMode: true);
                Require(bought && profile.Checkers == 0 &&
                    profile.BuyHero(HeroPath.Attack, developerMode: true) &&
                    !profile.BuyHero(HeroPath.Defense, developerMode: true),
                    "Developer mode bypasses prices while still enforcing the chosen hero path");
                profile = new ProfileProgress(folder);
                Require(profile.HeroRefund == 0 && profile.ResetHero() && profile.Checkers == 0,
                    "Resetting a free hero upgrade does not create checkers");
                File.WriteAllLines(Path.Combine(folder, "progress.txt"), new[] { "chess-progress:2", "5 0 2 1" });
                profile = new ProfileProgress(folder);
                Require(profile.BuyHero(HeroPath.Attack, developerMode: true) && profile.HeroRefund == 3,
                    "A free follow-up level does not increase the refund for a paid level");

                var shop = new RogueRun(7, round: 5, inShop: true) { DeveloperMode = true };
                var recruit = shop.Shop.Stock.Single(offer => offer.Item == ShopItem.Recruit);
                int target = shop.Shop.Choices(recruit).First().Value;
                Require(!shop.Buy(recruit, () => false, target) && !shop.Has(recruit.Item) && shop.Equipment.Recruits.Count == 0,
                    "A failed free purchase rolls back the selected recruit");
                Require(shop.Buy(recruit, () => true, target) && shop.Coins == 0 && shop.Equipment.Recruits.Count == 1,
                    "The shop accepts a choice-based purchase at zero coins");
                var item = shop.Shop.Stock.First(offer => !RogueShop.NeedsChoice(offer.Item) && offer.Item != ShopItem.Rest);
                shop.DeveloperMode = false;
                Require(!shop.CanBuy(item), "Disabling developer mode restores prices");

                var run = new RogueRun(0, lives: 1) { DeveloperMode = true };
                for (int round = 1; round <= 3; round++)
                {
                    run.Game.Resign(1);
                    Require(run.Outcome == RoundOutcome.Loss && !run.Finished && run.Lives == 1,
                        "A developer-mode loss ends the battle without consuming a life");
                    run.Advance();
                }
                run.DeveloperMode = false;
                run.Game.Resign(1);
                Require(run.Finished && run.Lives == 0, "Disabling developer mode restores life loss");
                var save = new GameSave(Path.Combine(folder, "game.txt"));
                var slot = save.ForSlot(1);
                using (var window = new ChessWindow(save, settings))
                {
                    const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                    window.Opacity = 0;
                    window.Show();
                    typeof(ChessWindow).GetMethod("StartRogueSlot", hidden)
                        .Invoke(window, new object[] { 0, 1, RogueAi.Grandmaster });
                    run = (RogueRun)typeof(ChessWindow).GetField("run", hidden).GetValue(window);
                    Require(run.Opponent == RogueAi.Grandmaster && run.DeveloperLoadout && run.HeroLevel == Heroism.MaxLevel &&
                        run.Upgrades == (PermanentUpgrade)Progression.UpgradeMask, "A developer run has all permanent upgrades and unrestricted AI");
                    Require(run.Draft != null && !run.PendingStrategy, "Developer runs also start with four reels");
                    var shortcut = window.Controls.OfType<PixelButton>().Single(button => button.Text == Lang.Get("Автопобеда"));
                    Require(shortcut.Visible, "The developer shortcut is visible during an offline battle");
                    shortcut.PerformClick();
                    var reloaded = slot.LoadRun();
                    Require(run.WonRound && reloaded != null && reloaded.Game.DeveloperWin &&
                        reloaded.DeveloperLoadout && reloaded.HeroLevel == Heroism.MaxLevel &&
                        reloaded.Outcome == RoundOutcome.Win && !shortcut.Visible &&
                        window.Controls.OfType<ResultBanner>().Single().AccessibleName.StartsWith(Lang.Get("Победа")),
                        "Auto-win completes a battle, displays the result and survives reload");
                    reloaded.Advance();
                    Require(reloaded.Round == 2 && reloaded.Outcome == RoundOutcome.None, "A developer win allows the next round");
                    window.NewGame();
                    shortcut.PerformClick();
                    var classic = slot.LoadClassic();
                    Require(classic != null && classic.Game.DeveloperWin && classic.Game.Winner == 1,
                        "The offline classic shortcut awards the white side and survives reload");
                }
                var rarity = Enumerable.Range(0, 64).SelectMany(seed =>
                    new RogueRun(seed, round: 5, difficulty: 1, inShop: true, developerLoadout: true).Shop.Stock);
                Require(rarity.Any(offer => offer.Rarity == ShopRarity.Legendary), "All item tiers can appear in a developer run");
                var boss = new RogueRun(7, round: 9, difficulty: 1);
                boss.Game.WinForTesting();
                Require(!profile.OwesBossReward(boss) && profile.Observe(boss.Game, boss, 1) == null &&
                    profile.UnlockedDifficulty == 1, "Developer shortcuts do not grant permanent boss rewards or unlocks");
            }
            finally { Directory.Delete(folder, true); }
        }

        private static void CheckProgression(string path)
        {
            string folder = path + ".progression";
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllLines(Path.Combine(folder, "progress.txt"), new[] { "chess-progress:1", "30 0" });
                var profile = new ProfileProgress(folder);
                var id = Guid.NewGuid();
                var shop = new RogueRun(7, round: 5, inShop: true, id: id);
                Require(shop.Room == 5 && profile.Observe(shop.Game, shop, 1) == null, "The shop does not award checkers");
                Require(shop.LeaveShop(() => true), "Room five shop can be completed");
                Require(profile.Observe(shop.Game, shop, 1) == null && profile.Checkers == 30, "Room five no longer pays and old balances survive");
                var first = new RogueRun(7, round: 9, id: id);
                Require(profile.Observe(first.Game, first, 1) == null, "Reaching a boss does not award checkers");
                WinBoss(first);
                var notice = profile.Observe(first.Game, first, 1);
                Require(notice.Tokens == 1 && notice.Achievements.Any(a => a.Id == "five"), "The first boss pays one checker");
                profile = new ProfileProgress(folder);
                Require(profile.Observe(first.Game, first, 1) == null && profile.Checkers == 31, "Reloading the same boss victory cannot pay twice");
                var second = new RogueRun(7, round: 17, id: id);
                second.Game.Resign(1);
                Require(profile.Observe(second.Game, second, 1) == null && profile.Checkers == 31, "A lost boss battle does not pay");
                var third = new RogueRun(7, round: 25, id: id);
                WinBoss(third);
                Require(profile.Observe(third.Game, third, 1).Tokens == 3 && profile.Checkers == 34, "Only the defeated third boss pays, with no payout for the missed boss");
                second = new RogueRun(7, round: 17);
                WinBoss(second);
                Require(profile.Observe(second.Game, second, 1).Tokens == 2 && profile.Checkers == 36, "The second boss pays two checkers");

                Require(!profile.CanBuyHero(HeroPath.Defense), "Hero paths must first be unlocked");
                foreach (var node in Progression.Levels.Take(3).SelectMany(row => row))
                {
                    var earned = profile.Buy(node, out bool paid);
                    Require(paid && (earned?.Id == "major") == node.Major, "First milestone earns an achievement");
                }
                var unlockHero = Progression.Unlocks.Single(n=>n.Id==PermanentUpgrade.Heroism);
                profile.Buy(unlockHero, out bool unlockedHero);
                Require(unlockedHero && profile.Checkers == 26, "Unlock heroism");
                Require(profile.BuyHero(HeroPath.Defense) && profile.Checkers == 21 && profile.HeroLevel == 1 &&
                    !profile.BuyHero(HeroPath.Attack), "The first hero purchase locks both other paths");
                Require(profile.BuyHero(HeroPath.Defense) && profile.Checkers == 11 && profile.HeroLevel == 2,
                    "The selected branch advances by one level at the next price");
                profile = new ProfileProgress(folder);
                Require(profile.Hero == HeroPath.Defense && profile.HeroLevel == 2 && profile.ResetHero() &&
                    profile.Checkers == 22 && profile.Hero == HeroPath.None && profile.CanBuyHero(HeroPath.Attack),
                    "Reset persists and refunds 75 percent of total spending rounded down");

                var pawn = Progression.Tree.Single(n=>n.Id == PermanentUpgrade.Pawn);
                Require(!profile.CanBuy(pawn), "Large upgrades require earlier nodes");
                foreach (var node in Progression.Levels.Skip(3).Take(4).SelectMany(row=>row))
                {
                    if (profile.Has(node.Id)) continue;
                    profile.Buy(node, out bool success);
                    Require(success, "Buy prerequisite");
                }
                Require(profile.Buy(pawn, out bool bought) == null && bought, "A second major purchase cannot earn the same achievement twice");
                profile = new ProfileProgress(folder);
                Require(profile.Has(pawn.Id) && !profile.CanBuy(pawn) && !new ProfileProgress(Path.Combine(folder, "other")).Has(pawn.Id),
                    "Upgrades persist only in their profile");
                var classic = new Game();
                Play(classic, "g1f3", "g8f6", "f3g1", "f6g8");
                int publicCount = Progression.Achievements.Count(a => a.Tier != AchievementTier.Secret);
                Require(publicCount >= 41 && Progression.Achievements.Select(a => a.Id).Distinct().Count() == Progression.Achievements.Length,
                    "New achievements have unique identities");
                using (var hidden = new AchievementsWindow(profile))
                    Require(hidden.Controls.OfType<ListBox>().Single().Items.Count == publicCount, "Locked secret achievements are absent");
                Require(profile.Observe(classic, null, 0).Achievements.Single().Tier == AchievementTier.Secret, "Secret achievement can be earned");
                using (var revealed = new AchievementsWindow(profile))
                    Require(revealed.Controls.OfType<ListBox>().Single().Items.Count == publicCount + 1, "An earned secret achievement appears");

                var passant = new Game();
                Play(passant, "e2e4", "a7a6", "e4e5", "d7d5", "e5d6");
                Require(profile.Observe(passant, null, 1).Achievements.Any(a => a.Id == "passant"),
                    "The capturing player earns the en passant achievement");
                var modified = new RogueRun(72, difficulty: 3, mutators: RunMutator.Stones);
                modified.Game.Play(modified.Game.Legal[0]);
                Require(profile.Observe(modified.Game, modified, 1).Achievements.Any(a => a.Id == "rules") &&
                    new ProfileProgress(folder).Observe(modified.Game, modified, 1) == null, "Modified run award persists exactly once");

                var normal = new RogueRun(7);
                var upgraded = new RogueRun(7, upgrades: PermanentUpgrade.Pawn | PermanentUpgrade.Move);
                Require(upgraded.MoveLimit == normal.MoveLimit + 1 &&
                    Enumerable.Range(0, 64).Count(square => upgraded.Game.Position[square] == (int)Kind.Pawn) ==
                    Enumerable.Range(0, 64).Count(square => normal.Game.Position[square] == (int)Kind.Pawn) + 1, "Permanent board and move bonuses apply");
                var storage = new GameSave(Path.Combine(folder, "slot.txt"));
                var slot = new SaveSlot(storage, null, null);
                slot.Start(true, 0, AiLevel.None, PermanentUpgrade.Purse | PermanentUpgrade.Move);
                Require(slot.Run.Coins == 8 && slot.Save(), "Starting coins are credited on run creation");
                var loaded = storage.LoadRun();
                Require(loaded.Coins == 8 && loaded.Upgrades == slot.Run.Upgrades && loaded.MoveLimit == slot.Run.MoveLimit,
                    "Run snapshots keep their own upgrades and coins");
            }
            finally
            {
                foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
                Directory.Delete(folder);
            }
        }

        private static void CheckClassicPresentation()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            using (var form = new Form { ClientSize = new Size(600, 400), Opacity = 0,
                StartPosition = FormStartPosition.Manual, Location = new Point(-15000, -15000) })
            using (var board = new BoardView { Bounds = new Rectangle(0, 0, 400, 400) })
            using (var history = new MoveHistoryView { Bounds = new Rectangle(400, 0, 196, 248) })
            {
                form.Controls.AddRange(new Control[] { board, history });
                form.Show();
                board.SetClassicPresentation(true);
                board.SquareClicked += delegate { };
                var game = new Game();
                board.ShowPosition(game, -1, game.Legal);
                var animation = typeof(BoardView).GetField("animation", hidden);
                Play(game, "e2e4");
                board.ShowPosition(game, -1, game.Legal);
                Require(animation.GetValue(board) != null, "A classical move begins a board animation");
                Play(game, "d7d5");
                board.ShowPosition(game, -1, game.Legal);
                Require(SpinWait.SpinUntil(() => { Application.DoEvents(); return animation.GetValue(board) == null; }, 1500),
                    "The immediate reply animates and settles on the current board");
                int white = Color.FromArgb(28, 83, 111).ToArgb(), black = Color.FromArgb(91, 49, 27).ToArgb();
                using (var image = new Bitmap(board.Width, board.Height))
                {
                    board.DrawToBitmap(image, board.ClientRectangle);
                    Require(image.GetPixel(208, 308).ToArgb() == white && image.GetPixel(154, 54).ToArgb() == black,
                        "The previous white and most recent black traces both remain after animation");
                    ClickBoard(board, 0, 4);
                    board.ShowPosition(game, -1, game.Legal);
                    board.DrawToBitmap(image, board.ClientRectangle);
                    Require(image.GetPixel(208, 308).ToArgb() != white && image.GetPixel(154, 54).ToArgb() != black,
                        "The next board click clears both traces across refreshes");
                }

                var castle = new Game(Parse("4k3/8/8/8/8/8/8/4K2R", 1, Castling.WhiteShort));
                board.ShowPosition(castle, -1, castle.Legal);
                Play(castle, "e1g1");
                board.ShowPosition(castle, -1, castle.Legal);
                var motion = animation.GetValue(board);
                Require(motion != null && (int)motion.GetType().GetField("RookFrom").GetValue(motion) == Square("h1") &&
                    (int)motion.GetType().GetField("RookTo").GetValue(motion) == Square("f1"),
                    "Castling includes the rook in the same animation");

                board.SetClassicPresentation(false);
                var rogue = new RogueRun(0);
                board.ShowPosition(rogue.Game, -1, rogue.Game.Legal);
                Play(rogue.Game, "f7g6");
                board.ShowPosition(rogue.Game, -1, rogue.Game.Legal);
                Require(board.Animating, "Roguelike figures animate with the same movement as classic figures");

                var capturable = new Game(Parse("4k3/8/8/8/8/8/r7/R3K3"));
                var captureView = history.Controls.OfType<CaptureHistoryView>().Single();
                var rows = captureView.Controls.OfType<ListBox>().Single();
                history.UpdateHistory(capturable);
                Require(rows.Items.Count == 1 && rows.Items[0].ToString() == "Пока без изменений" && captureView.Width < 180,
                    "The narrow capture panel has its empty state");
                Play(capturable, "a1a2");
                history.UpdateHistory(capturable);
                Require(rows.Items.Count == 1 && rows.Items[0].ToString() == "Белые · Взятие ладьи +250",
                    "The capture panel records the capturer, piece name and full classical points");
                using (var image = new Bitmap(captureView.Width, captureView.Height))
                {
                    captureView.DrawToBitmap(image, captureView.ClientRectangle);
                    Require(image.GetPixel(5, 31).ToArgb() == Color.FromArgb(190, 171, 144).ToArgb(),
                        "The dark capture sprite has a light backing in the narrow panel");
                }
                history.UpdateHistory(new Game());
                Require(rows.Items[0].ToString() == "Пока без изменений", "The capture panel resets for the next game");
            }
        }

        private static void CheckAi()
        {
            var position = Position.Start();
            var legal = position.LegalMoves();
            foreach (AiLevel level in new[] { AiLevel.Easy, AiLevel.Normal, AiLevel.Hard, AiLevel.Pro, AiLevel.Cheater })
                Require(legal.Contains(ChessAi.Choose(position, level, CancellationToken.None)), "Every AI level makes a legal move");
            var mate = new Game(Parse("7k/5Q2/6K1/8/8/8/8/8"));
            mate.Play(ChessAi.Choose(mate.Position, AiLevel.Pro, CancellationToken.None));
            Require(mate.Checkmate && mate.Winner == 1, "Pro finds a forced mate in one");
            var cheatPosition = Parse("1n2k3/8/8/8/8/8/nP6/R3K2R");
            var ordinary = new Game(cheatPosition);
            var cheating = new Game(cheatPosition, true);
            Play(ordinary, "a1a2");
            Play(cheating, "a1a2");
            Require(!ordinary.Finished && cheating.CheaterWon && cheating.Winner == -1 && cheating.WhitePoints == 150,
                "Only Cheater wins when it has exactly half the human's pieces");
        }

        private static void CheckAiAndArchive(string path)
        {
            var home = path + ".classic";
            var save = new GameSave(home);
            var storage = save.ForSlot(1);
            var classic = new ClassicMatch(level: AiLevel.Easy);
            classic.Resume(1000);
            classic.Update(5500);
            Play(classic.Game, "e2e4", "d7d5", "e4d5");
            classic.Game.Resign(-1);
            classic.Pause(5500);
            var second = classic.NextRound(0);
            second.Resume(10000);
            second.Update(17500);
            second.Game.Resign(1);
            second.Pause(17500);
            storage.WriteClassic(second);
            try
            {
                var resumed = storage.LoadClassic();
                Require(resumed != null && resumed.Id == classic.Id && resumed.Level == AiLevel.Easy &&
                    resumed.Results.FirstWins == 1 && resumed.Results.SecondWins == 1 && resumed.Results.FirstPoints == 50 &&
                    resumed.Results.Plies == 3 && resumed.Results.Milliseconds == 12000,
                    "Save and resume retain difficulty, points, round outcomes and untimed play duration");
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                using (var window = new ChessWindow(save))
                {
                    typeof(ChessWindow).GetMethod("OpenSlot", flags).Invoke(window, new object[] { 0, null, 0, AiLevel.None });
                    File.WriteAllText(home + ".archive", "blocked");
                    ArchiveEntry entry;
                    Require(window.CommitArchive(out entry) != null && storage.Exists, "A failed archive preserves the slot");
                    File.Delete(home + ".archive");
                    Require(window.CommitArchive(out entry) == null && storage.LoadClassic() == null, "Successful archiving frees the slot");
                    Require(save.Archive().Store(entry), "Retrying a saved result is safe");
                    bool unreadable;
                    var entries = save.Archive().Load(out unreadable);
                    Require(!unreadable && entries.Length == 1 && entries[0].Stats.Rounds == 2 && entries[0].Stats.Duration == "00:00:12",
                        "The saved archive has a single result with the combined statistics");
                }
                storage.WriteClassic(second);
                save.Write(new Game());
                using (var recovered = new ChessWindow(save))
                    Require(storage.LoadClassic() == null, "A restart completes slot cleanup after archiving");
                using (var reopened = new ChessWindow(save))
                    Require(storage.LoadClassic() == null, "An archived slot cannot reimport the original game");
                using (var window = new ChessWindow(save))
                {
                    window.StartPosition = FormStartPosition.Manual;
                    window.Location = new Point(-15000, -15000);
                    window.Opacity = 0;
                    window.Show();
                    typeof(ChessWindow).GetMethod("OpenSlot", flags).Invoke(window, new object[] { 0, false, 0, AiLevel.Easy });
                    var board = window.Controls.OfType<BoardView>().Single();
                    ClickBoard(board, 4, 6);
                    ClickBoard(board, 4, 4);
                    ClickBoard(board, 4, 1);
                    Require(typeof(ChessWindow).GetField("queuedGame", flags).GetValue(window) == null,
                        "A player cannot queue a move for the computer");
                    ClickBoard(board, 6, 7);
                    ClickBoard(board, 5, 5);
                    Require(SpinWait.SpinUntil(() =>
                    {
                        Application.DoEvents();
                        var saved = storage.LoadClassic();
                        return saved != null && saved.Game.Moves.Count == 4 && saved.Game.Moves[2].From == 6 &&
                            saved.Game.Moves[2].To == 21;
                    }, 3500), "AI replies to the premove and all four moves are saved");
                }
            }
            finally
            {
                storage.WriteClassic(null);
                save.Write(null);
                var folder = home + ".archive";
                if (File.Exists(folder)) File.Delete(folder);
                if (Directory.Exists(folder))
                {
                    foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
                    Directory.Delete(folder);
                }
            }
        }

        private static void CheckPauseMenu()
        {
            using (var menu = new PauseWindow(true, "Партия сохранена."))
            {
                var surrender = menu.Controls.OfType<PixelButton>().Single(button => button.Text == "Сдаться");
                Require(surrender.Enabled && !menu.Controls.OfType<PixelButton>().Any(b => b.Text == "Сохранить партию"),
                    "Autosave replaces the save button");
                using (var image = new Bitmap(surrender.Width, surrender.Height))
                {
                    surrender.DrawToBitmap(image, surrender.ClientRectangle);
                    Require(!FindPixels(image, PixelDialog.Negative.ToArgb()).IsEmpty, "Surrender has the danger-red fill");
                }
            }
            using (var menu = new PauseWindow(false, null))
            {
                var surrender = menu.Controls.OfType<PixelButton>().Single(button => button.Text == "Сдаться");
                Require(!surrender.Enabled, "Surrender is disabled after the game or round is over");
            }
            using (var owner = new Form
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-20000, -20000),
                Size = new Size(650, 460),
                Opacity = 0
            })
            {
                owner.Show();
                using (var dim = PixelDialog.Dim(owner))
                {
                    Require(dim != null && dim.Visible && dim.Owner == owner && Math.Abs(dim.Opacity - .72) < .01 &&
                        dim.Bounds == owner.RectangleToScreen(owner.ClientRectangle), "The owned dim layer covers the client area");
                    Require(PixelDialog.Dim(owner) == null, "A dialog opened from the pause menu reuses the dim layer");
                    using (var modal = new PauseWindow(true, null))
                    {
                        modal.StartPosition = FormStartPosition.Manual;
                        modal.Location = owner.Location + new Size(20, 20);
                        modal.Opacity = 0;
                        bool aboveDim = false;
                        modal.Shown += delegate
                        {
                            aboveDim = Application.OpenForms.IndexOf(modal) > Application.OpenForms.IndexOf(dim);
                            modal.Controls.OfType<PixelButton>().Single(button => button.Text == "Сдаться").PerformClick();
                        };
                        Require(modal.ShowDialog(owner) == DialogResult.OK && aboveDim,
                            "The menu remains above the dim layer and its surrender action receives clicks");
                    }
                    owner.ClientSize = new Size(700, 490);
                    Require(dim.Bounds == owner.RectangleToScreen(owner.ClientRectangle), "The dim layer follows the game window size");
                }
                Require(owner.OwnedForms.Length == 0, "Closing the menu releases the dim layer");
            }
        }


        private static void CheckGraphics(string path)
        {
            string settingsPath = path + ".graphics";
            try
            {
                using (var window = new SettingsWindow(new ViewOptions(), ViewOptions.MusicFolder(settingsPath)))
                {
                    window.StartPosition = FormStartPosition.Manual;
                    window.Location = new Point(-15000, -15000);
                    window.Show();
                    var mode = SetupControls(window).OfType<PixelButton>().Single(button => button.Text == "Оконный");
                    mode.PerformClick();
                    Require(mode.Text == "Оконный без рамок" && window.Selection().Save(settingsPath) &&
                        ViewOptions.Load(settingsPath).Display == DisplayMode.Borderless, "Borderless mode persists");
                    mode.PerformClick();
                    Require(mode.Text == "Полноэкранный", "Fullscreen follows borderless mode");
                    mode.PerformClick();
                    Require(mode.Text == "Оконный", "The display mode selector wraps to windowed");
                    window.Controls.OfType<PixelButton>().Single(button => button.Text == "Графика").PerformClick();
                    var graphic = window.Controls.OfType<Panel>().Single(panel => panel.Visible);
                    graphic.Controls.OfType<PixelButton>().Single(button => button.Text == "Низкая").PerformClick();
                    Require(window.Selection().Graphics == GraphicEffects.None, "The low preset turns every graphics option off");
                    var sparks = graphic.Controls.OfType<PixelButton>().Single(button =>
                        (button.AccessibleName ?? "").StartsWith("Эффекты боя:"));
                    sparks.PerformClick();
                    Require(window.Selection().Graphics == GraphicEffects.Battle &&
                        graphic.Controls.OfType<Label>().Any(label => label.Text == "Уровень графики · Свой"),
                        "A single effect can be enabled without piece animation or transitions");
                    Require(window.Selection().Save(settingsPath) && ViewOptions.Load(settingsPath).Graphics == GraphicEffects.Battle,
                        "A custom graphics mask survives restart");
                    graphic.Controls.OfType<PixelButton>().Single(button => button.Text == "Средняя").PerformClick();
                    Require(window.Selection().Graphics == GraphicsOptions.Balanced, "The middle preset enables the balanced combination");
                }
                File.WriteAllLines(settingsPath, new[] { "12" });
                Require(ViewOptions.Load(settingsPath).Graphics ==
                    (GraphicEffects.Background | GraphicEffects.PieceMotion | GraphicEffects.Icons),
                    "Old saves with background animation off retain their previous motion settings");
                using (var owner = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-15000, -15000) })
                {
                    var board = new BoardView { Size = new Size(256, 256) };
                    owner.Controls.Add(board);
                    owner.Show();
                    board.SetEffects(false, true);
                    var game = new Game();
                    board.ShowPosition(game, -1, game.Legal);
                    Play(game, "e2e4", "d7d5");
                    board.ShowPosition(game, -1, game.Legal);
                    Require(!board.Animating, "Quiet moves update immediately with piece animation disabled");
                    Play(game, "e4d5");
                    board.ShowPosition(game, -1, game.Legal);
                    Require(board.Animating == SystemInformation.IsMenuAnimationEnabled &&
                        game.Position[Square("d5")] == (int)Kind.Pawn, "Capture particles remain independent of piece travel");
                    board.SetEffects(false, false);
                    Require(!board.Animating, "Switching effects off clears lit particles");
                }
            }
            finally { File.Delete(settingsPath); }
        }

        private static void CheckArchiveBrowser(string path)
        {
            var save = new GameSave(path + ".archive-browser");
            string folder = path + ".archive-browser.archive";
            string record = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".txt");
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllLines(record, new[] { "chess-archive:1", DateTime.UtcNow.Ticks + " 0 0", "1 0 0 50 0 3 1000" });
                using (var window = new ChessWindow(save)
                {
                    StartPosition = FormStartPosition.Manual, Location = new Point(-15000, -15000)
                })
                using (var watch = new Timer { Interval = 15 })
                {
                    window.Show();
                    bool coverShown = false, loaded = false;
                    int started = Environment.TickCount;
                    watch.Tick += delegate
                    {
                        coverShown |= window.OwnedForms.OfType<LoadingScreen>().Any(cover => cover.Visible);
                        var dialog = window.OwnedForms.OfType<MatchResultsWindow>().FirstOrDefault(form => form.Visible);
                        if (dialog == null) return;
                        var list = dialog.Controls.OfType<Panel>().SelectMany(panel => panel.Controls.OfType<ListBox>()).Single();
                        loaded = list.Visible && list.SelectedItem is ArchiveEntry &&
                            ((ArchiveEntry)list.SelectedItem).Stats.FirstWins == 1;
                        if (loaded || unchecked(Environment.TickCount - started) >= 3500) dialog.Close();
                    };
                    watch.Start();
                    window.Controls.OfType<MenuView>().Single().Controls.OfType<PixelButton>()
                        .Single(button => button.Text == Lang.Get("Завершённые партии")).PerformClick();
                    Require(SpinWait.SpinUntil(() => { Application.DoEvents(); return loaded; }, 3500) &&
                        !coverShown && window.OwnedForms.Length == 0,
                        "The archive loads inside a single dialog without a full-screen loading cover");
                }
            }
            finally { File.Delete(record); Directory.Delete(folder); }
        }

        private static void CheckLoading(string path)
        {
            var storage = new GameSave(path + ".visual");
            var slot = storage.ForSlot(1);
            slot.WriteRun(new RogueRun(7, round: 9, hero: HeroPath.Defense, heroLevel: 1));
            try
            {
                using (var window = new ChessWindow(storage) { StartPosition = FormStartPosition.Manual, Location = new Point(-15000, -15000) })
                {
                    window.Show();
                    window.Size = window.MinimumSize;
                    const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                    var type = typeof(ChessWindow);
                    bool covered = false;
                    var task = (Task)type.GetMethod("ShowLoading", hidden).Invoke(window, new object[]
                    {
                        "Loading", (Action)delegate
                        {
                            var cover = window.OwnedForms.OfType<LoadingScreen>().Single();
                            covered = cover.Visible && cover.Opacity == 1 &&
                                cover.Bounds == window.RectangleToScreen(window.ClientRectangle);
                            type.GetMethod("OpenSlot", hidden).Invoke(window, new object[] { 0, null, 0, AiLevel.None });
                        }, false
                    });
                    Require(SpinWait.SpinUntil(() => { Application.DoEvents(); return task.IsCompleted; }, 3000),
                        "The loading transition completes without blocking the UI");
                    task.GetAwaiter().GetResult();
                    var brief = (BossBrief)type.GetField("bossBrief", hidden).GetValue(window);
                    var inspector = (PiecePreview)type.GetField("piecePreview", hidden).GetValue(window);
                    var board = window.Controls.OfType<BoardView>().Single();
                    Require(covered && window.OwnedForms.Length == 0 && board.Visible && brief.Visible &&
                        brief.AccessibleDescription.Contains("Шашки за победу: 1") &&
                        !brief.Controls.OfType<WrappedTextPanel>().Single().TabStop,
                        "The boss board opens behind the cover and presents its own reward card");
                    var run = (RogueRun)type.GetField("run", hidden).GetValue(window);
                    var ledger = window.Controls.OfType<Panel>().SelectMany(panel => panel.Controls.OfType<RoundLedger>()).Single();
                    foreach (Size size in new[] { new Size(1600,900), new Size(1920,1080), new Size(2560,1440) })
                    {
                        window.Size = size;
                        var rightBounds = ledger.Parent.Controls.Cast<Control>().Select(control => control.Bounds).ToArray();
                        var routeBounds = window.Controls.OfType<RoomStrip>().Single().Bounds;
                        var buffs = window.Controls.OfType<PixelButton>().Single(button => button.Text == "Особенности");
                        var guide = (PixelButton)type.GetField("book", hidden).GetValue(window);
                    Require(RoomStrip.VisibleRooms == 8 && buffs.Visible && routeBounds.Right < board.Left &&
                        buffs.Left > board.Right && guide.Left > board.Right, "Route on left, actions on right");
                        var left = brief.Parent;
                        var visibleHud = left.Controls.Cast<Control>().Where(control =>
                            control.Visible && control != brief && control != inspector).ToArray();
                        type.GetMethod("InspectSquare", hidden).Invoke(window, new object[] { run.Game.Position.KingSquare(-1) });
                        Require(inspector.Visible && brief.Visible && inspector.Parent == left && left.Right < board.Left &&
                            !inspector.Bounds.IntersectsWith(brief.Bounds) &&
                            visibleHud.All(control => control.Visible && !control.Bounds.IntersectsWith(inspector.Bounds) &&
                                !control.Bounds.IntersectsWith(brief.Bounds)),
                            "Both cards fit below the left metrics without hiding or crossing the HUD");
                        Require(ledger.Visible && rightBounds.SequenceEqual(ledger.Parent.Controls.Cast<Control>().Select(control => control.Bounds)) &&
                            routeBounds == window.Controls.OfType<RoomStrip>().Single().Bounds, "The score panel and room strip stay in place");
                        type.GetMethod("InspectSquare", hidden).Invoke(window, new object[] { -1 });
                    }
                    var settings = window.Controls.OfType<PixelButton>().Single(button => button.Text == "Меню партии (Esc)");
                    using (var backdrop = new Bitmap(window.ClientSize.Width, window.ClientSize.Height))
                    using (var graphics = Graphics.FromImage(backdrop))
                    using (var button = new Bitmap(settings.Width, settings.Height))
                    {
                        window.PaintBackdrop(graphics);
                        settings.DrawToBitmap(button, settings.ClientRectangle);
                        Require(backdrop.GetPixel(settings.Left, settings.Top).ToArgb() == button.GetPixel(0, 0).ToArgb(),
                            "The button margin uses the current boss backdrop");
                    }
                    using (var chooseMenu = new Timer { Interval = 25 })
                    {
                        chooseMenu.Tick += delegate
                        {
                            var pause = Application.OpenForms.OfType<PauseWindow>().FirstOrDefault(dialog => dialog.Visible);
                            if (pause == null) return;
                            chooseMenu.Stop();
                            pause.Controls.OfType<PixelButton>().Single(button => button.Text == "Главное меню").PerformClick();
                        };
                        chooseMenu.Start();
                        window.Dispatch(Keys.Escape, false);
                        if (SystemInformation.IsMenuAnimationEnabled)
                            Require(window.OwnedForms.OfType<LoadingScreen>().Any(screen => screen.AccessibleName == "Загрузка главного меню…"),
                                "The pause menu opens a loading screen before returning to the main menu");
                        Require(SpinWait.SpinUntil(() =>
                        {
                            Application.DoEvents();
                            return window.IsMainMenuVisible && window.OwnedForms.Length == 0;
                        }, 3000) && !board.Visible, "Returning to the menu clears both the game view and the dim layer");
                    }
                }
                const BindingFlags constructors = BindingFlags.Instance | BindingFlags.NonPublic;
                var startup = typeof(ChessWindow).GetConstructors(constructors)
                    .Single(candidate => candidate.GetParameters().Length == 4);
                using (var window = (ChessWindow)startup.Invoke(new object[] { storage, null, null, true }))
                {
                    window.StartPosition = FormStartPosition.Manual;
                    window.Location = new Point(-15000, -15000);
                    Require(window.Opacity == 0, "Startup does not expose the unfinished menu");
                    window.Show();
                    var slots = typeof(ChessWindow).GetField("slots", constructors);
                    Require(SpinWait.SpinUntil(() =>
                    {
                        Application.DoEvents();
                        return ((SaveSlot[])slots.GetValue(window)).Length > 0 && window.OwnedForms.Length == 0;
                    }, 3000) && window.Opacity == 1 && window.IsMainMenuVisible,
                        "Startup restores the slots and reveals the completed menu");
                }
            }
            finally { slot.WriteRun(null); }
        }

        private static void CheckRunLayout(ChessWindow window)
        {
            const BindingFlags methods = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(ChessWindow).GetMethod("OpenSlot", methods).Invoke(window, new object[] { 2, true, 0, AiLevel.None });
            var run = (RogueRun)typeof(ChessWindow).GetField("run", methods).GetValue(window);
            var board = window.Controls.OfType<BoardView>().Single();
            var treasury = window.Controls.OfType<Panel>().Single(panel => panel.Controls.OfType<RoundLedger>().Any());
            var sidebar = (Panel)typeof(ChessWindow).GetField("sidebar", methods).GetValue(window);
            var budget = sidebar.Controls.OfType<RunMoveBudget>().Single();
            var ledger = treasury.Controls.OfType<RoundLedger>().Single();
            var lives = sidebar.Controls.OfType<RogueLivesView>().Single();
            var status = (Label)typeof(ChessWindow).GetField("status", methods).GetValue(window);
            var factor = (Label)typeof(ChessWindow).GetField("factor", methods).GetValue(window);
            foreach (Size size in new[] { new Size(1600,900), new Size(1920,1080), new Size(2560,1440) })
            {
                window.Size = size;
                Require(sidebar.Top == treasury.Top && board.Top > sidebar.Top && sidebar.Bottom == treasury.Bottom &&
                    treasury.Bottom >= board.Bottom && sidebar.Left > 0 && sidebar.Width == treasury.Width &&
                    board.Width * 10 == board.Height * 13 &&
                    Math.Abs(sidebar.Width - size.Width*5/24.0) <= 1 &&
                    Math.Abs(window.ClientSize.Width - treasury.Right - sidebar.Left) <= 1,
                    "Roguelike panels keep space for readable content when the board is constrained by width");
                var frame = window.BoardFrameBounds;
                Require(frame.Left - sidebar.Right == treasury.Left - frame.Right && frame.Left > sidebar.Right,
                    "Both gaps are counted from the visible frame, including the coordinate strip");
                Require(frame.Contains(board.Bounds) &&
                    Math.Abs(frame.Width-board.Width-size.Height*172/1080.0) <= 14 &&
                    Math.Abs(frame.Height-board.Height-size.Height*152/1080.0) <= 12 &&
                    window.Controls.OfType<RelicTray>().Single().Top > board.Bottom &&
                    Math.Abs(window.Controls.OfType<RelicTray>().Single().Height-size.Height*200/1080.0) <= 2,
                    "Battle reserves both coordinate strips, banners and the royal card fan");
                Require(budget.Visible && sidebar.ClientRectangle.Contains(budget.Bounds) &&
                    ledger.Visible && treasury.ClientRectangle.Contains(ledger.Bounds),
                    string.Format("The move limit and battle journal remain inside their sidebars at {0}: {1} {2}/{3}, {4} {5}/{6}",
                        size, budget.Visible, budget.Bounds, sidebar.ClientRectangle, ledger.Visible, ledger.Bounds, treasury.ClientRectangle));
                Require(!status.Visible && lives.Visible && lives.Bottom < budget.Top,
                    "Battle header places the heart above the move budget");
                Require(factor.Text.StartsWith("× ") && ledger.ClientRectangle.Contains(ledger.FactorBox) &&
                    ledger.PointsBox.Right < ledger.FactorBox.Left && ledger.PointsBox.Top == ledger.FactorBox.Top,
                    "Round score and multiplier share a row with room for the multiplication sign");
            }
            run.Game.Resign(1);
            typeof(ChessWindow).GetMethod("RefreshView", methods).Invoke(window, null);
            var result = window.Controls.OfType<ResultBanner>().Single();
            var route = window.Controls.OfType<RoomStrip>().Single();
            Require(route.FirstRoom == run.Room + 1 && RoomStrip.VisibleRooms == 8, "Completed rooms leave the eight-room preview");
            Require(result.Visible && result.AccessibleName.StartsWith("Поражение") &&
                Math.Abs(result.Left * 2 + result.Width - window.ClientSize.Width) <= 1 &&
                Math.Abs(result.Top * 2 + result.Height - window.ClientSize.Height) <= 1 &&
                result.Controls.OfType<PixelButton>().Any(item => item.Visible && item.Text == "Начать следующий раунд") &&
                !sidebar.Controls.OfType<Panel>().Any(p => p.Visible && p.Controls.OfType<PixelButton>().Any(b => b.Text == "Начать следующий раунд")),
                "Only the centered popup offers to continue");
            window.Size = window.MinimumSize;
            Require(result.Controls.Cast<Control>().All(c => !c.Visible || result.ClientRectangle.Contains(c.Bounds)),
                "Result controls stay inside compact popup");
            using (var font = PixelArt.Font(12))
            using (var plain = PixelArt.CaptionPath("И", font))
            using (var breve = PixelArt.CaptionPath("Й", font))
            {
                var a = plain.GetBounds();
                var b = breve.GetBounds();
                Require(Math.Abs(a.Bottom - b.Bottom) < .01f && Math.Abs(a.Width - b.Width) < .01f && b.Top < a.Top,
                    "Capital Й keeps the regular letter body and has room for its accent");
            }
        }

        private static void CheckRoundMilestone()
        {
            Require(Lang.Score(19747.8m) == "19 748" && Lang.Score(19747m) == "19 747" &&
                Lang.Score(-12.4m) == "-12", "Scores round up without missing group separator glyphs");
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            using (var window = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-15000, -15000) })
            using (var ledger = new RoundLedger { Dock = DockStyle.Fill })
            {
                window.Controls.Add(ledger);
                window.Show();
                var timer = (Timer)typeof(RoundLedger).GetField("celebrationTimer", hidden).GetValue(ledger);
                var badge = ledger.Controls.OfType<Label>().Single(label => label.AccessibleName == Lang.Get("Более 5000 очков за раунд"));
                var run = new RogueRun(8, difficulty: 1);
                ledger.UpdateScore(run);
                var capture = new ScoreEntry(1, Kind.Pawn, ScoreReason.Capture);
                int thresholdCaptures = 5000 / (capture.Points / 2);
                run.Game.ScoreHistory.AddRange(Enumerable.Repeat(capture, thresholdCaptures));
                ledger.UpdateScore(run);
                Require(run.RoundPoints == 5000 && !badge.Visible && !timer.Enabled,
                    "Exactly 5000 round points do not trigger the celebration");
                run.Game.ScoreHistory.Add(capture);
                ledger.UpdateScore(run);
                Require(badge.Visible && timer.Enabled == SystemInformation.IsMenuAnimationEnabled,
                    "Crossing 5000 raw round points announces the milestone and respects motion preferences");
                run.Game.ScoreHistory.RemoveAt(thresholdCaptures);
                ledger.UpdateScore(run);
                run.Game.ScoreHistory.Add(capture);
                ledger.UpdateScore(run);
                Require(badge.Visible && !timer.Enabled, "The same round celebrates once, even if its score falls and recovers");
                var next = new RogueRun(9, difficulty: 1);
                next.Game.ScoreHistory.AddRange(run.Game.ScoreHistory);
                ledger.UpdateScore(next);
                Require(badge.Visible && !timer.Enabled, "An already high score is visible without replaying on load");
            }
        }

        private static void CheckClock()
        {
            var match = new ClassicMatch(5);
            match.Resume(100);
            Require(!match.Update(2100) && match.WhiteTime == 298000 && match.BlackTime == 300000,
                "Only the side to move loses time initially");
            Play(match.Game, "e2e4");
            match.Pause(5100);
            Require(match.WhiteTime == 298000 && match.BlackTime == 297000 && !match.Running,
                "The other clock runs after a move and stops while paused");
            match.Resume(10000);
            Require(match.Update(307000) && match.Game.TimedOut && match.BlackTime == 0 &&
                match.Game.Result.Contains("Белые победили"), "Expiration ends the game for the side to move");
            var bareKing = new ClassicMatch(5, 1, new Game(Parse("7k/8/8/8/8/8/8/R6K")), 400, 300000);
            bareKing.Resume(0);
            Require(bareKing.Update(400) && bareKing.Game.Result.Contains("Ничья"),
                "A bare king cannot win on time");
            var untimed = new ClassicMatch();
            untimed.Resume(0);
            Require(!untimed.Running && !untimed.Update(1000) && !untimed.Game.Finished,
                "Untimed classic games never flag");
        }

        private static void CheckMusicWindow(string path)
        {
            using (var window = new MusicWindow(MusicProfile.Default, ViewOptions.MusicFolder(path)))
            {
                window.StartPosition = FormStartPosition.Manual;
                window.Location = new Point(-15000, -15000);
                window.Show();
                var scenes = window.Controls.OfType<ComboBox>().Single();
                var library = window.Controls.OfType<ListBox>().Single(list => list.AccessibleName == Lang.Get("Медиатека"));
                var queue = window.Controls.OfType<ListBox>().Single(list => list != library);
                var buttons = window.Controls.OfType<PixelButton>().ToDictionary(button => button.Text);
                scenes.SelectedIndex = (int)MusicScene.Boss;
                Require(queue.Items.Count == 2, "Boss uses a separate, preselected playlist");
                library.SelectedIndex = 1;
                buttons[Lang.Get("В очередь")].PerformClick();
                buttons["↑"].PerformClick();
                Require(((MusicTrack)queue.Items[1]).Id == "first-rank", "A track can be added and moved within a scene");
                scenes.SelectedIndex = (int)MusicScene.Menu;
                Require(queue.Items.Count == 1 && ((MusicTrack)queue.Items[0]).Id == "quiet-gambit",
                    "Editing the boss playlist leaves the main menu track selected");
                buttons[Lang.Get("Готово")].PerformClick();
                Require(window.Result.For(MusicScene.Boss)[1].Id == "first-rank", "The edited playlist is exported from the music dialog");
            }
        }

        private static void CheckAudio()
        {
            var clips = GameAudio.ReadAssets();
            Require(clips.Music.Count == 11 && clips.Music.Values.All(clip => clip.Length >= GameAudio.Rate * 35 && clip.Any(value => value != 0)) &&
                clips.Effects.All(clip => clip.Any(value => value != 0)),
                "Music and every effect are embedded as playable samples");
            var music = new GameAudio.Mixer(clips);
            var output = new short[GameAudio.Rate];
            music.Fill(output, new AudioLevels(100, 60, 0, 0, false));
            Require(output.Any(value => value != 0), "Music is audible with its channel enabled");

            var isolated = new GameAudio.Mixer(clips);
            isolated.Enqueue(AudioCue.Capture);
            isolated.Fill(output, new AudioLevels(100, 0, 100, 0, false));
            var withMutedButton = new GameAudio.Mixer(clips);
            withMutedButton.Enqueue(AudioCue.Button);
            withMutedButton.Enqueue(AudioCue.Capture);
            var comparison = new short[output.Length];
            withMutedButton.Fill(comparison, new AudioLevels(100, 0, 100, 0, false));
            Require(output.Any(value => value != 0) && output.SequenceEqual(comparison),
                "Button volume does not affect gameplay sounds");
            var both = new GameAudio.Mixer(clips);
            both.Enqueue(AudioCue.Button);
            both.Enqueue(AudioCue.Capture);
            both.Fill(comparison, new AudioLevels(100, 0, 100, 100, false));
            Require(!output.SequenceEqual(comparison), "Buttons and effects can play together");
            both.Fill(comparison, new AudioLevels(100, 100, 100, 100, true));
            Require(comparison.All(value => value == 0), "Switching mute on immediately silences an active audio mix");
            var muted = new GameAudio.Mixer(clips);
            muted.Enqueue(AudioCue.Button);
            muted.Enqueue(AudioCue.Capture);
            muted.Fill(comparison, new AudioLevels(100, 100, 100, 100, true));
            Require(comparison.All(value => value == 0), "Mute silences every channel");

            var musicOnly = new AudioLevels(100, 100, 0, 0, false);
            var beds = new GameAudio.Assets();
            beds.Music["quiet-gambit"] = Enumerable.Repeat((short)4000, 4 * GameAudio.Rate).ToArray();
            beds.Music["first-rank"] = Enumerable.Repeat((short)12000, 4 * GameAudio.Rate).ToArray();
            beds.Music["pixel-tempo"] = Enumerable.Repeat((short)9000, 4 * GameAudio.Rate).ToArray();
            var transition = new GameAudio.Mixer(beds);
            transition.Fill(output, musicOnly);
            transition.Fill(output, musicOnly, MusicScene.Classic);
            Require(Math.Abs(output[0] - 4000) < 10 && Math.Abs(output.Last() - 12000) < 40,
                "Starting a game fades menu music into the selected score");
            transition.Fill(output, musicOnly);
            Require(Math.Abs(output[0] - 12000) < 40 && Math.Abs(output.Last() - 4000) < 40,
                "Returning to the menu fades back to its score");

            var lists = MusicProfile.Default.CopyIds();
            lists[(int)MusicScene.Classic] = new[] { "first-rank", "pixel-tempo" };
            lists[(int)MusicScene.Checkers] = new string[0];
            string trackId = Guid.NewGuid().ToString("N");
            var imported = new MusicTrack(trackId, "Мой трек & №2", Path.Combine(Path.GetTempPath(), trackId + ".pcm"));
            lists[(int)MusicScene.Boss] = new[] { trackId, "last-rampart" };
            var profile = new MusicProfile(new[] { imported }, lists);
            var loaded = MusicProfile.Load(profile.Serialize(), Path.GetTempPath());
            Require(loaded.For(MusicScene.Classic).Select(track => track.Id).SequenceEqual(lists[(int)MusicScene.Classic]) &&
                loaded.For(MusicScene.Checkers).Length == 0 && loaded.For(MusicScene.Boss)[0].Title == imported.Title &&
                loaded.For(MusicScene.Boss)[0].FilePath == imported.FilePath, "Order, silent scenes and imported names persist");

            var player = new GameAudio.Mixer(beds);
            var block = new short[512];
            var heard = new List<string>();
            for (int i = 0; i < 350; i++)
            {
                player.Fill(block, musicOnly, MusicScene.Classic, profile);
                if (heard.Count == 0 || heard.Last() != player.Track.Id) heard.Add(player.Track.Id);
            }
            Require(heard.Take(3).SequenceEqual(new[] { "first-rank", "pixel-tempo", "first-rank" }),
                "A scene playlist advances on its own and cycles back to the start");
            player.Fill(block, musicOnly, MusicScene.Classic, profile, new MusicCommand(MusicScene.Classic, "pixel-tempo", 0));
            Require(player.Track.Id == "pixel-tempo", "A track can be selected during playback");
            player.Fill(block, musicOnly, MusicScene.Classic, profile, new MusicCommand(MusicScene.Classic, null, -1));
            Require(player.Track.Id == "first-rank", "Previous changes the current track");
            player.Fill(output, musicOnly, MusicScene.Checkers, profile);
            Require(player.Track == null && output.Last() == 0, "An empty scene playlist fades to silence");

            var delayed = new GameAudio.Mixer(clips);
            delayed.Enqueue(AudioCue.PieceLost, 100);
            delayed.Fill(output, new AudioLevels(100, 0, 100, 0, false));
            Require(output.Take(GameAudio.Rate / 10).All(value => value == 0) &&
                output.Skip(GameAudio.Rate / 10).Any(value => value != 0),
                "A follow-up effect starts at its scheduled sample");

            if (Environment.GetEnvironmentVariable("CHESS_VERIFY_AUDIO_DEVICE") == "1")
            {
                GameAudio.SetLevels(new AudioLevels(100, 100, 100, 100, true));
                try
                {
                    GameAudio.Start();
                    Require(SpinWait.SpinUntil(() => GameAudio.PlayingTrack != null, 2500),
                        "Windows audio starts playing the main menu score");
                    var field = typeof(GameAudio).GetField("running", BindingFlags.Static | BindingFlags.NonPublic);
                    Require((bool)field.GetValue(null), "Windows audio device is accepting mixed audio buffers");
                }
                finally { GameAudio.Stop(); }
            }
        }

        private static void CheckRun(GameSave save)
        {
            try
            {
                var run = new RogueRun(0);
                Require(run.Lives == 3, "Every new run has three lives");
                int initialLimit = run.MoveLimit;
                Require(run.Game.Legal.Count > 0 && run.ExpectedMoves == 1 && run.Round == 1, "First preset is playable");
                Move mate = run.Game.Legal.First(move =>
                {
                    var next = run.Game.Position.Apply(move);
                    return next.InCheck(-1) && next.LegalMoves().Count == 0;
                });
                run.Game.Play(mate);
                decimal movePoints = (initialLimit - 1) * RogueRun.PointsPerUnusedMove;
                decimal winningPoints = 562.5m + movePoints + RogueRun.NearIdealPoints;
                Require(run.WonRound && run.IdealMoves == 1 && run.Points == winningPoints &&
                    run.TotalPoints == winningPoints && run.TotalCoins == 10 &&
                    run.Round == 1 && run.Remaining == initialLimit - 1,
                    "A fastest mate earns the spare-move and near-ideal rewards on top of normal chess scoring");
                Require(run.RoundScores().Single(score => score.Reason == ScoreReason.UnusedMoves).Points == movePoints &&
                    run.RoundScores().Single(score => score.Reason == ScoreReason.NearIdeal).Points == RogueRun.NearIdealPoints,
                    "The score ledger lists the two bonuses separately");
                var almost = new RogueRun(0);
                var late = new RogueRun(0);
                var whiteTurns = typeof(Game).GetProperty("WhiteTurns");
                whiteTurns.SetValue(almost.Game, 1, null);
                whiteTurns.SetValue(late.Game, 2, null);
                almost.Game.Play(mate);
                late.Game.Play(mate);
                Require(almost.NearIdealVictory && late.WonRound && !late.NearIdealVictory &&
                    RogueMateSearch.Estimate(Position.Start(), 36) == 27,
                    "The speed bonus allows precisely one extra turn and the bounded search has a fallback");
                var atLimit = new RogueRun(0);
                typeof(Game).GetProperty("WhiteTurns").SetValue(atLimit.Game, atLimit.MoveLimit - 1, null);
                atLimit.Game.Play(mate);
                Require(atLimit.Game.Checkmate && atLimit.OutOfMoves && !atLimit.WonRound &&
                    atLimit.Outcome == RoundOutcome.Loss && atLimit.Lives == 2 && !atLimit.RoundScores().Any(),
                    "A mate on the final available move still loses the round and earns no mate or speed points");
                var pastSave = new RogueRun(0, usesPreviousRoundRules: true);
                pastSave.Game.Play(mate);
                save.WriteRun(pastSave);
                var oldRules = save.LoadRun();
                Require(oldRules != null && oldRules.UsesPreviousRoundRules && oldRules.Points == 562.5m,
                    "The current round of an older save keeps its original scoring");
                oldRules.Advance();
                Require(!oldRules.UsesPreviousRoundRules, "The next room adopts the new scoring rules");
                save.WriteRun(run);
                var restored = save.LoadRun();
                Require(restored.WonRound && restored.Points == run.Points, "A won round is resumable before advancing");
                var oldPosition = restored.Game.Position.RepetitionKey(restored.Game.Legal);
                restored.Advance();
                Require(restored.Round == 2 && restored.Points == winningPoints && restored.ExpectedMoves == 2
                    && restored.Coins == 10 && restored.LastOutcome == RoundOutcome.Win && restored.MoveLimit != initialLimit
                    && restored.Game.Position.RepetitionKey(restored.Game.Legal) != oldPosition,
                    "Advancing changes the layout and budget and carries the score forward");
                var turn = restored.Game.Legal.First(move =>
                {
                    var next = restored.Game.Position.Apply(move);
                    return next.LegalMoves().Count > 0 && !next.InsufficientMaterial();
                });
                restored.Game.Play(turn);
                Require(restored.ComputerTurn && restored.Game.Legal.Contains(restored.ChooseDefense()),
                    "Computer answers with a legal move");
                save.WriteRun(restored);
                var reloaded = save.LoadRun();
                Require(reloaded.Round == 2 && reloaded.PreviousPoints == winningPoints && reloaded.ComputerTurn && reloaded.Game.Moves.Count == 1,
                    "Loading a run preserves half-points, counters and pending reply");

                var stalemate = new RogueRun(0);
                Play(stalemate.Game, "f7g6", "h4h6", "g6h6");
                Require(stalemate.Outcome == RoundOutcome.Stalemate && stalemate.Lives == 3 && stalemate.PendingStalemate,
                    "The first stalemate starts a pair without costing a life");
                decimal stalematePoints = 125 + stalemate.Remaining * RogueRun.PointsPerUnusedMove;
                stalemate.Advance();
                Require(stalemate.Round == 2 && stalemate.Coins == 5 && stalemate.PreviousPoints == stalematePoints &&
                    stalemate.LastOutcome == RoundOutcome.Stalemate, "Stalemate carries points and gives half the win reward");
                stalemate.Game.Resign(1);
                decimal pointsAfterLoss = stalematePoints + stalemate.Remaining * RogueRun.PointsPerUnusedMove;
                save.WriteRun(stalemate);
                stalemate = save.LoadRun();
                Require(stalemate.Outcome == RoundOutcome.Loss && stalemate.Game.Resigned && stalemate.Round == 2 &&
                    stalemate.Lives == 2 && !stalemate.PendingStalemate,
                    "A saved resignation keeps the finished position pending until the player advances");
                stalemate.Advance();
                stalemate.Advance();
                Require(stalemate.Round == 3 && stalemate.Coins == 5 && stalemate.PreviousPoints == pointsAfterLoss &&
                    stalemate.LastOutcome == RoundOutcome.Loss, "Loss advances once and pays no coins");

                var lastLife = new RogueRun(3, lives: 1);
                Play(lastLife.Game, "c7b6", "a4a6", "b6a6");
                lastLife.Advance();
                save.WriteRun(lastLife);
                lastLife = save.LoadRun();
                Require(lastLife.Lives == 1 && lastLife.PendingStalemate, "A pending stalemate survives save and reload");
                var path = new List<Move>();
                Require(FindStalemate(lastLife.Game.Position, 4, path), "The second round has a short stalemate fixture");
                foreach (var move in path) lastLife.Game.Play(move);
                Require(lastLife.Finished && lastLife.Lives == 0 && lastLife.Results.Stalemates == 2 && lastLife.Results.Coins == 10,
                    "Two consecutive stalemates use the final life and include the second reward");
                save.WriteRun(lastLife);
                lastLife = save.LoadRun();
                lastLife.Advance();
                Require(lastLife.Finished && lastLife.Round == 2 && lastLife.Lives == 0 && !lastLife.ComputerTurn,
                    "A finished run cannot advance or subtract a life again after reloading");

                var lostQueen = new RogueRun(0);
                Play(lostQueen.Game, "e8a4", "h4a4");
                var deduction = lostQueen.RoundScores().Single();
                Require(deduction.IsLoss && deduction.Piece == Kind.Queen && deduction.Reason == ScoreReason.Capture &&
                    deduction.Points == -225 && lostQueen.RoundPoints == -225 && lostQueen.Game.BlackPoints == 450,
                    "A lost queen subtracts the same roguelike value a capture gives, without altering classic scoring");
                lostQueen.Game.Resign(1);
                decimal lossPoints = -225 + lostQueen.Remaining * RogueRun.PointsPerUnusedMove;
                lostQueen.Advance();
                save.WriteRun(lostQueen);
                Require(lossPoints < 0 && save.LoadRun().PreviousPoints == lossPoints,
                    "The negative running total includes the unused moves and survives saving and reloading");
                CheckHeroism(save);
            }
            finally { save.WriteRun(null); }
        }

        private static void WinBoss(RogueRun run)
        {
            var line = new List<Move>();
            Require(run.IsBoss && FindWhiteMate(run.Game.Position, 3, line), "The boss fixture has a short mate");
            foreach (var move in line) run.Game.Play(move);
            Require(run.WonRound, "The boss battle is won");
        }

        private static bool FindWhiteMate(Position position, int depth, List<Move> line)
        {
            var legal = position.LegalMoves();
            if (legal.Count == 0) return position.Side == -1 && position.InCheck(-1);
            if (depth == 0 || position.InsufficientMaterial()) return false;
            foreach (var move in legal)
            {
                line.Add(move);
                if (FindWhiteMate(position.Apply(move), depth - 1, line)) return true;
                line.RemoveAt(line.Count - 1);
            }
            return false;
        }

        private static void CheckKings(GameSave save)
        {
            Require(Heroism.Valid((int)HeroPath.Marshal, 3) && !Heroism.Valid(Heroism.Count + 1, 1),
                "Only the four known kings can be selected");

            const string line = "k3r3/8/8/8/8/4P3/3PP3/1K5R";
            var cross = new Game(Parse(line).WithHero(HeroPath.Defense, 2));
            Require(cross.CanTargetHero(Square("h1")) && cross.ActivateHero(Square("d2")) &&
                cross.Position.ProtectedByHero(Square("e2")) && !cross.Position.ProtectedByHero(Square("e3")),
                "Torvin covers distant allies and grants a cross at level two");
            var ward = new Game(Parse(line).WithHero(HeroPath.Defense, 3));
            Require(ward.ActivateHero(Square("d2")), "Choose the center of the ward");
            Play(ward, "h1h2");
            Require(ward.Position.ProtectedByHero(Square("e3")) && !ward.Legal.Any(m => m.To == Square("e3")),
                "The full ward prevents captures on diagonals");
            Play(ward, "e8f8");
            Require(!ward.Position.ProtectedByHero(Square("e3")), "A ward lasts exactly one enemy turn");

            var strike = new Game(Parse("k7/8/3r4/8/8/3K4/8/7R").WithHero(HeroPath.Attack, 3));
            Play(strike, "d3d6");
            Require(strike.Position.BonusSquare == Square("d6") && !strike.Position.HeroReady &&
                strike.Legal.All(m => m.From == Square("d6") && !strike.Position.IsCapture(m)),
                "Ragnar's long strike grants a quiet retreat");
            Play(strike, "d6d5");
            Require(strike.WhiteTurns == 1 && strike.Position.Side == -1, "The retreat is free");
            var blocked = Parse("k7/8/3r4/8/3P4/3K4/8/7R").WithHero(HeroPath.Attack, 3);
            Require(!blocked.LegalMoves().Any(m => m.Special == Special.HeroAttack), "A charge needs clear sight");

            const string echo = "k7/8/8/8/4p3/8/8/3K3R";
            var time = new Game(Parse(echo).WithHero(HeroPath.Support, 2));
            Require(time.ActivateHero(Square("h1")) && time.Position.Side == 1 && time.WhiteTurns == 0 &&
                !time.CanTargetHero(Square("d1")) && time.Legal.All(m => m.From == Square("h1")),
                "Cyrus gives an immediate double move");
            Play(time, "h1h4", "h4e4");
            Require(time.WhiteTurns == 1 && time.WhitePoints == 50 && time.Position.Side == -1,
                "The second move may capture at level two");
            var royal = new Game(Parse(echo).WithHero(HeroPath.Support, 3));
            Require(royal.ActivateHero(Square("d1")), "Level three lets the king use the echo");
            Play(royal, "d1c1", "c1b1");

            const string rescue = "r7/8/8/8/8/8/1Pk5/K7";
            var lastHope = new Game(Parse(rescue).WithHero(HeroPath.Marshal, 1));
            Require(new Game(Parse(rescue)).Checkmate && lastHope.Legal.Count == 0 &&
                !lastHope.Finished && !lastHope.Checkmate && lastHope.ActivateHero(Square("b2")),
                "A legal leap can prevent checkmate even with no ordinary move");
            Play(lastHope, "b2a4");
            Require(!lastHope.Position.InCheck(1), "The leap blocked the rook");

            const string lineGuard = "k7/8/8/8/8/5p2/PPP5/3K2R1";
            var marshal = new Game(Parse(lineGuard).WithHero(HeroPath.Marshal, 3));
            Require(marshal.Position.MountedKing &&
                marshal.Legal.Any(m => m.From == Square("d1") && m.To == Square("e3")) &&
                marshal.Legal.Any(m => m.From == Square("c2") && m.To == Square("d2")),
                "Three pawns mount Leon and unlock the lateral pawn step");
            Require(marshal.ActivateHero(Square("g1")) && marshal.Legal.All(m => m.From == Square("g1")),
                "The chosen rook must leap");
            Play(marshal, "g1f3");
            Require(!marshal.Position.HeroReady && marshal.WhitePoints == 50, "Leon grants one capturing leap");
            var weaker = new Game(Parse(lineGuard).WithHero(HeroPath.Marshal, 1));
            Require(weaker.ActivateHero(Square("g1")) && !weaker.Legal.Any(m => m.To == Square("f3")),
                "The first rank can only leap onto an empty square");
            var mounted = Parse("8/8/8/8/8/4k3/PPP5/3K2R1", -1).WithHero(HeroPath.Marshal, 3);
            var unmounted = Parse("8/8/8/8/8/4k3/PP6/3K2R1", -1).WithHero(HeroPath.Marshal, 3);
            Require(mounted.InCheck(-1) && !unmounted.InCheck(-1), "Knight attacks track the living pawn count");

            var run = new RogueRun(0, hero: HeroPath.Support, heroLevel: 3);
            int ally = run.Game.Legal.First(m => run.Game.CanTargetHero(m.From) && run.Game.Position.ActivateHero(m.From).Apply(m).BonusSquare >= 0).From;
            Require(run.Game.ActivateHero(ally), "Select an ally before saving");
            save.WriteRun(run);
            run = save.LoadRun();
            Require(run != null && !run.LegacyHero && run.Game.Position.OrderedMove && run.Played == 0 &&
                run.Game.Position.HeroTarget == ally, "The double move and its free activation survive a reload");
            run.Game.Play(run.Game.Legal.First(m => run.Game.Position.Apply(m).BonusSquare >= 0));
            save.WriteRun(run);
            run = save.LoadRun();
            Require(run != null && run.Game.Position.BonusCanCapture && run.Game.SkipBonus() && run.Played == 1,
                "An unused second move can still be skipped after loading");
        }

        private static void CheckHeroism(GameSave save)
        {
            CheckKings(save);
            // The older action log includes the black reply after activating Support.

            var defense = new Game(Parse("k3r3/8/8/8/8/8/4P3/3K3R").WithHero(HeroPath.Defense, 1, legacyHero: true));
            Require(!defense.CanTargetHero(Square("h1")) && defense.ActivateHero(Square("e2")), "A level-one shield targets an adjacent ally");
            Play(defense, "h1h2");
            Require(!defense.Legal.Any(m => m.From == Square("e8") && m.To == Square("e2")), "The enemy cannot capture the shielded ally");
            Play(defense, "e8f8");
            Require(defense.Position.ShieldSquare < 0 && !defense.Position.HeroReady, "The shield expires after one enemy move and stays spent");

            var attack = new Game(Parse("k7/8/8/5r2/8/3K4/8/7R").WithHero(HeroPath.Attack, 1));
            Require(attack.Legal.Count(m => m.Special == Special.HeroAttack) == 1 &&
                !attack.Legal.Any(m => m.From == Square("d3") && m.To == Square("b1")), "Only an occupied outer diagonal grants an extended capture");
            Play(attack, "d3f5");
            Require(!attack.Position.HeroReady && attack.WhitePoints == 250, "A long capture spends the attack and scores the rook");

            var support = new Game(Parse("k7/8/8/8/4p3/8/8/3K3R").WithHero(HeroPath.Support, 1, legacyHero: true));
            Require(support.ActivateHero(Square("h1")) && support.Position.Side == -1 && support.WhiteTurns == 1,
                "Support spends a white turn before the opponent answers");
            Play(support, "a8a7", "h1h4");
            Require(support.Position.BonusSquare == Square("h4") && support.Position.Side == 1 &&
                support.Legal.All(m => m.From == Square("h4") && !support.Position.IsCapture(m)),
                "The ally moves normally before it receives a quiet bonus move");
            Play(support, "h4h5");
            Require(support.Position.Side == -1 && support.WhiteTurns == 2 && !support.Position.HeroReady,
                "The second move neither consumes another turn nor refreshes Heroism");

            var run = new RogueRun(0, hero: HeroPath.Support, heroLevel: 3, legacyHero: true);
            var target = run.Game.Legal.Select(m => m.From).Distinct().First(run.Game.CanTargetHero);
            Require(run.MoveLimit == new RogueRun(0).MoveLimit + 2 && run.Game.ActivateHero(target), "Support level three adds two turns");
            save.WriteRun(run);
            run = save.LoadRun();
            Require(run != null && run.HeroLevel == 3 && run.ComputerTurn && run.Game.Position.HeroTarget == target && run.Played == 1,
                "A spent support activation and enemy turn survive reload");
            var reply = run.Game.Legal.First(m => run.Game.Position.Apply(m).LegalMoves().Any(first =>
                first.From == target && run.Game.Position.Apply(m).Apply(first).BonusSquare >= 0));
            run.Game.Play(reply);
            run.Game.Play(run.Game.Legal.First(m => m.From == target && run.Game.Position.Apply(m).BonusSquare >= 0));
            save.WriteRun(run);
            run = save.LoadRun();
            Require(run != null && run.Game.SkipBonus(), "A pending bonus survives reload and can be skipped");
            save.WriteRun(run);
            run = save.LoadRun();
            Require(run != null && run.ComputerTurn && run.Game.Position.BonusSquare < 0, "Skipping the bonus survives reload");
            run.Game.Resign(1);
            run.Advance();
            Require(run.Game.Position.HeroReady && !run.LegacyHero, "The next room refreshes and upgrades the ability");
        }

        private static bool FindStalemate(Position position, int depth, List<Move> path)
        {
            var legal = position.LegalMoves();
            if (legal.Count == 0) return !position.InCheck(position.Side);
            if (depth == 0 || position.InsufficientMaterial()) return false;
            foreach (var move in legal)
            {
                path.Add(move);
                if (FindStalemate(position.Apply(move), depth - 1, path)) return true;
                path.RemoveAt(path.Count - 1);
            }
            return false;
        }

        private static void CheckRunArchive(string path)
        {
            var home = path + ".run";
            var save = new GameSave(home);
            var storage = save.ForSlot(2);
            var folder = home + ".archive";
            File.WriteAllLines(home + ".slot2", new[] { "chess-rogue:3", "0 2 125 0 0 5 2" });
            var legacy = storage.LoadRun();
            Require(legacy != null && legacy.Lives == 3 && !legacy.PendingStalemate && legacy.Results.Stalemates == 1,
                "Old runs migrate with fresh lives and retain known results");
            storage.WriteRun(new RogueRun(0, lives: 1));
            try
            {
                const BindingFlags methods = BindingFlags.Instance | BindingFlags.NonPublic;
                using (var window = new ChessWindow(save))
                {
                    window.StartPosition = FormStartPosition.Manual;
                    window.Location = new Point(-15000, -15000);
                    window.Opacity = 0;
                    window.Show();
                    typeof(ChessWindow).GetMethod("OpenSlot", methods).Invoke(window, new object[] { 1, null, 0, AiLevel.None });
                    var run = (RogueRun)typeof(ChessWindow).GetField("run", methods).GetValue(window);
                    run.Game.Resign(1);
                    File.WriteAllText(folder, "blocked");
                    ArchiveEntry entry;
                    Require(window.CommitRunArchive(out entry) != null && storage.LoadRun() != null,
                        "An archive write error keeps the roguelike slot");
                    File.Delete(folder);
                    using (var watch = new Timer { Interval = 20 })
                    {
                        bool displayed = false;
                        watch.Tick += delegate
                        {
                            var summary = Application.OpenForms.OfType<MatchResultsWindow>().FirstOrDefault();
                            if (summary == null) return;
                            displayed = summary.Text == "Итоги забега";
                            summary.DialogResult = DialogResult.OK;
                        };
                        watch.Start();
                        typeof(ChessWindow).GetMethod("FinishTurn", methods).Invoke(window, null);
                    Require(save.Archive().Contains(run.Id), "The last turn is archived before the payout animation ends");
                        Require(window.Controls.OfType<ResultBanner>().Single().Visible &&
                    SpinWait.SpinUntil(() => { Application.DoEvents(); return displayed; }, 5000),
                            "The final loss is visible before the results window opens automatically");
                    }
                }
                bool failed;
                var entries = save.Archive().Load(out failed);
                Require(storage.LoadRun() == null && !failed && entries.Length == 1 && entries[0].Run.HasValue &&
                    entries[0].Run.Value.Rounds == 1 && entries[0].Run.Value.Losses == 1,
                    "The archive contains the final roguelike statistics and frees the slot");
            }
            finally
            {
                storage.WriteRun(null);
                if (File.Exists(folder)) File.Delete(folder);
                if (Directory.Exists(folder))
                {
                    foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
                    Directory.Delete(folder);
                }
            }
        }

        private static void CheckClassicSetup(string path)
        {
            var slots = Enumerable.Range(0, PlayerProfiles.SaveSlots)
                .Select(i => new SaveSlot(new GameSave(path + ".classic-setup-" + i), null, null)).ToArray();
            slots[0].Start(false);
            var screen = new Size(770, 570);
            using (var setup = new ClassicSetupWindow(slots, screen))
            {
                setup.StartPosition = FormStartPosition.Manual;
                setup.Location = new Point(-15000, -15000);
                setup.Show();
                var controls = SetupControls(setup).ToArray();
                var buttons = controls.OfType<PixelButton>().Where(button => !(button.Parent is SetupSlotPicker))
                    .ToDictionary(button => button.Text);
                var slotButtons = controls.OfType<SetupSlotPicker>().Single().Controls.OfType<PixelButton>().ToArray();
                Require(slotButtons.Select(button => button.Text).SequenceEqual(slots.Select((slot, index) => (index + 1) + " · " + slot.Title)),
                    "Numbered slot titles distinguish empty saves");
                var submit = (PixelButton)setup.AcceptButton;
                Require(setup.Mode == ClassicSetupMode.Shared && setup.SlotIndex == 1 && submit.Enabled,
                    "The unified setup defaults to a free slot for shared play");
                buttons["Против ИИ"].PerformClick();
                buttons[ChessAi.Name(AiLevel.Cheater)].PerformClick();
                controls.OfType<ComboBox>().Single(box => box.Visible).SelectedIndex = 3;
                var confirm = controls.OfType<CheckBox>().Single();
                slotButtons[0].PerformClick();
                Require(confirm.Visible && !submit.Enabled && setup.DialogResult == DialogResult.None,
                    "An occupied save needs explicit consent within the setup");
                confirm.Checked = true;
                slotButtons[1].PerformClick();
                slotButtons[0].PerformClick();
                Require(!confirm.Checked && !submit.Enabled, "Changing the slot clears replacement consent");
                confirm.Checked = true;
                submit.PerformClick();
                Require(setup.DialogResult == DialogResult.OK && setup.Level == AiLevel.Cheater &&
                    setup.SlotIndex == 0 && setup.Minutes == 10 && slots[0].Classic.Level == AiLevel.None,
                    "Computer level, timer and slot are returned together without modifying another game in the dialog");
            }
            using (var setup = new ClassicSetupWindow(slots, screen, LanSetupAction.Host))
            {
                setup.Show();
                var controls = SetupControls(setup).ToArray();
                controls.OfType<ComboBox>().Single(box => box.Visible).SelectedIndex = 4;
                controls.OfType<NumericUpDown>().Single().Value = 3;
                controls.OfType<TextBox>().Single(box => box.AccessibleName == Lang.Get("Название игры")).Text = "QA";
                ((PixelButton)setup.AcceptButton).PerformClick();
                Require(setup.Mode == ClassicSetupMode.Lan && setup.DialogResult == DialogResult.OK &&
                    setup.NetworkSettings.Name == "QA" && setup.NetworkSettings.Minutes == 5 && setup.NetworkSettings.Rounds == 3,
                    "LAN hosting uses the name, timer and rounds chosen in the unified setup");
            }
            using (var setup = new ClassicSetupWindow(slots, screen, LanSetupAction.Direct))
            {
                setup.Show();
                var field = SetupControls(setup).OfType<TextBox>().Single(box => box.Visible);
                field.Text = "224.0.0.1";
                ((PixelButton)setup.AcceptButton).PerformClick();
                Require(setup.DialogResult == DialogResult.None, "Invalid IPv4 addresses leave the setup open");
                field.Text = "192.168.1.10";
                ((PixelButton)setup.AcceptButton).PerformClick();
                Require(setup.DialogResult == DialogResult.OK && setup.NetworkAddress.ToString() == field.Text,
                    "A valid direct LAN address is returned from the same setup");
            }
        }

        private static void CheckSetupVisualBounds(string path)
        {
            Size[] artSizes = { new Size(186, 132), new Size(83, 53), new Size(128, 172), new Size(35, 32) };
            foreach (Size size in artSizes)
            {
                using (var bitmap = new Bitmap(size.Width + 4, size.Height + 4))
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    var scene = new Rectangle(new Point(2, 2), size);
                    for (int phase = 0; phase < 8; phase++)
                    {
                        graphics.Clear(Color.Transparent);
                        DialogArt.Scene(graphics, scene, DialogArt.Gold, DialogArt.Archive,
                            phase % 2 == 0 ? (int)Kind.Queen : 0, phase);
                        Require(bitmap.GetPixel(scene.Left + scene.Width / 2, scene.Top + scene.Height / 2).A > 0 &&
                            Enumerable.Range(0, bitmap.Width).All(x =>
                                bitmap.GetPixel(x, scene.Top).A == 0 && bitmap.GetPixel(x, scene.Bottom - 1).A == 0) &&
                            Enumerable.Range(0, bitmap.Height).All(y =>
                                bitmap.GetPixel(scene.Left, y).A == 0 && bitmap.GetPixel(scene.Right - 1, y).A == 0),
                            "The piece, illustration and every sparkle frame stay inside the artwork");
                    }
                }
            }

            var slots = Enumerable.Range(0, PlayerProfiles.SaveSlots)
                .Select(i => new SaveSlot(new GameSave(path + ".visual-slot-" + i), null, null)).ToArray();
            for (int i = 0; i < slots.Length; i++) slots[i].Start(i % 2 == 0, 5);
            slots[1].Classic.Game.Resign(1);
            try
            {
                foreach (string language in Lang.Codes)
                {
                    Lang.Select(language);
                    var screen = new Size(770, 570);
                    using (var dialog = new SlotWindow(slots, screen))
                    {
                        dialog.StartPosition = FormStartPosition.Manual;
                        dialog.Location = new Point(-15000, -15000);
                        dialog.Show();
                        var cards = SetupControls(dialog).OfType<DialogArtPanel>()
                            .Where(panel => panel.Controls.OfType<PixelButton>().Any()).ToArray();
                        Require(cards.Length == slots.Length && dialog.Height <= screen.Height,
                            "All save cards remain reachable on a small display");
                        foreach (var card in cards)
                        {
                            var label = card.Controls.OfType<Label>().Single();
                            var measured = TextRenderer.MeasureText(label.Text, label.Font, new Size(label.Width, int.MaxValue),
                                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
                            Require(label.Height >= measured.Height + 8 && card.ClientRectangle.Contains(label.Bounds),
                                "Save statistics, including the second line, fit inside the card with padding");
                        }
                        var viewport = (Panel)cards[0].Parent;
                        viewport.ScrollControlIntoView(cards[cards.Length - 1]);
                        Require(viewport.ClientRectangle.Contains(cards[cards.Length - 1].Bounds),
                            "The last card is fully visible when scrolled into view");
                    }
                }
            }
            finally { Lang.Select(Lang.Default); }
        }

        private static IEnumerable<Control> SetupControls(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control descendant in SetupControls(child)) yield return descendant;
            }
        }

        private static void CheckRogueDifficulty(string path)
        {
            int[] whites = { 5, 5, 6, 7, 7 }, blacks = { 2, 3, 6, 7, 7 }, firstBoss = { 3, 4, 7, 9, 10 };
            decimal[] multipliers = { .25m, .75m, 1m, 1.5m, 3m };
            decimal[] moveFactors = { 1.5m, 1.2m, 1m, 1m, 1m };
            decimal[] opponentMultipliers = { .75m, 1m, 1.5m, 2m, 3m, 5m };
            for (int level = 1; level <= RogueDifficulty.MaxLevel; level++)
            {
                var fresh = new RogueRun(4, difficulty: level);
                var experienced = new RogueRun(4, round: 18, previousMoves: 96, wins: 8, difficulty: level,
                    previousBossMoves: 30, bossWins: 1);
                var bossWithHistory = new RogueRun(4, round: 17, previousMoves: 96, wins: 8, difficulty: level,
                    previousBossMoves: 30, bossWins: 1);
                Require(fresh.ExpectedMoves == 26 + level * 5 &&
                    experienced.ExpectedMoves == (int)Math.Ceiling((2m * fresh.ExpectedMoves + 66) / 9) &&
                    bossWithHistory.ExpectedMoves == (int)Math.Ceiling((2m * (42 + level * 5) + 30) / 3),
                    "The move estimates use difficulty and keep boss wins separate from normal wins");
                Require(new[] { fresh, experienced, bossWithHistory }.All(run =>
                    run.Remaining == (int)Math.Ceiling(run.ExpectedMoves * moveFactors[level - 1])),
                    "Each difficulty uses the requested starting move budget in both regular and boss rooms");
                bool sawHighestRarity = false;
                for (int seed = 0; seed < 32; seed++)
                {
                    var run = new RogueRun(seed, difficulty: level, hero: HeroPath.Attack, heroLevel: 3);
                    var boss = new RogueRun(seed, round: 9, difficulty: level);
                    int white = CountSide(run.Game.Position, 1), black = CountSide(run.Game.Position, -1);
                    Require(white == whites[level - 1] && black == blacks[level - 1] &&
                        CountSide(boss.Game.Position, -1) == firstBoss[level - 1] &&
                        !run.Game.Check && !run.Game.Finished && !boss.Game.Check && !boss.Game.Finished,
                        "The difficulty supplies the requested healthy armies");
                    Require(run.ScoreMultiplier == multipliers[level - 1] * opponentMultipliers[0] &&
                        run.Game.Position.HeroLevel == Math.Max(0, level - 2), "Difficulty limits Heroism and scales the total");
                    if (level == 1)
                        Require(Enumerable.Range(0, 64).All(square => Position.PieceKind(boss.Game.Position[square]) != Kind.Pawn),
                            "Basic encounters contain only major and minor pieces");
                    var shop = new RogueRun(seed, round: 5, inShop: true, difficulty: level).Shop;
                    sawHighestRarity |= shop.Stock.Any(offer => (int)offer.Rarity == level - 1);
                    Require(shop.Stock.Length > 0 && shop.Stock.All(offer => (int)offer.Rarity < level &&
                        offer.Price == RogueDifficulty.Price(ShopTiers.BasePrice(offer.Item, offer.Rarity), level)),
                        "Shop rarity and prices follow the selected run difficulty");
                }
                Require(sawHighestRarity, "The highest rarity permitted by each tier can actually appear");
                for (int i = 0; i < opponentMultipliers.Length; i++)
                {
                    var ai = (RogueAi)(i + 1);
                    Require(RogueDifficulty.TotalMultiplier(level, ai) == multipliers[level - 1] * opponentMultipliers[i],
                        "The total multiplier is the product of game and AI difficulty");
                }
            }
            Require(RogueDifficulty.TotalMultiplier(0, RogueAi.Automatic) == 1m &&
                RogueDifficulty.CapOpponent(1, RogueAi.Grandmaster) == RogueAi.Amateur &&
                RogueDifficulty.CapOpponent(2, RogueAi.Grandmaster) == RogueAi.Professional &&
                RogueDifficulty.CapOpponent(3, RogueAi.Grandmaster) == RogueAi.Grandmaster,
                "Each difficulty unlocks the corresponding pair of AI opponents");
            var setupSlots = Enumerable.Range(0, PlayerProfiles.SaveSlots)
                .Select(i => new SaveSlot(new GameSave(path + ".rogue-setup-" + i), null, null)).ToArray();
            setupSlots[0].Start(true, difficulty: 1);
            using (var setup = new RogueSetupWindow(setupSlots, 3, new Size(1200, 760)))
            {
                setup.StartPosition = FormStartPosition.Manual;
                setup.Location = new Point(-15000, -15000);
                setup.Show();
                var content = setup.Controls.OfType<Panel>().Single(panel => !(panel is DialogArtPanel));
                var choices = content.Controls.OfType<DialogArtPanel>().Single(panel => !(panel is SetupSlotPicker));
                var buttons = choices.Controls.OfType<PixelButton>().ToDictionary(button => button.AccessibleName);
                var summary = setup.Controls.OfType<DialogArtPanel>().Single().Controls.OfType<Label>();
                Require(buttons["Паж · 200"].Tip.Contains("200 Elo") && buttons["Паж · 200"].Tip.Contains("×0,75") &&
                    buttons["Базовый"].Text.Contains("×0,25"), "Run factors and AI Elo are shown for each choice");
                Require(buttons["Паж · 200"].Enabled && buttons["Страж · 500"].Enabled &&
                    !buttons["Рыцарь · 800"].Enabled && !buttons["Капитан · 1200"].Enabled &&
                    !buttons["Воевода · 2000"].Enabled && !buttons["Полководец · 3000"].Enabled,
                    "Basic offers only Page and Guard");
                buttons["Сложный"].PerformClick();
                Require(buttons["Воевода · 2000"].Enabled && buttons["Полководец · 3000"].Enabled,
                    "Both top opponents can be selected at level three");
                buttons["Полководец · 3000"].PerformClick();
                Require(summary.Any(label => label.Text == "×5" && label.AccessibleName == "Итоговый множитель ×5"),
                    "The setup shows the combined multiplier for the selected AI");
                buttons["Продвинутый"].PerformClick();
                Require(buttons["Рыцарь · 800"].Enabled && buttons["Капитан · 1200"].Enabled &&
                    !buttons["Воевода · 2000"].Enabled && !buttons["Полководец · 3000"].Enabled &&
                    summary.Any(label => label.Text == "×1,5"),
                    "Advanced unlocks Knight and Captain and replaces a locked selection with Captain");
                var slotPicker = content.Controls.OfType<SetupSlotPicker>().Single();
                var saveButtons = slotPicker.Controls.OfType<PixelButton>().ToArray();
                var overwrite = slotPicker.Controls.OfType<CheckBox>().Single();
                var start = (PixelButton)setup.AcceptButton;
                Require(setup.SlotIndex == 1 && start.Enabled, "Run setup defaults to the first empty save slot");
                saveButtons[0].PerformClick();
                Require(setup.SlotIndex == 0 && overwrite.Visible && !start.Enabled &&
                    slotPicker.Controls.OfType<Label>().Any(label => label.Text == setupSlots[0].Statistics),
                    "An occupied slot shows its save details and requires overwrite consent in the run setup");
                overwrite.Checked = true;
                saveButtons[1].PerformClick();
                saveButtons[0].PerformClick();
                Require(!overwrite.Checked && !start.Enabled, "Changing the destination clears the overwrite consent");
                overwrite.Checked = true;
                start.PerformClick();
                Require(setup.DialogResult == DialogResult.OK && setup.SlotIndex == 0 &&
                    setup.Difficulty == 2 && setup.Opponent == RogueAi.Professional && setupSlots[0].Run.Difficulty == 1,
                    "The single dialog returns both run settings and slot without altering the existing save");
            }
            Require(RogueDifficulty.Price(5, 1) == 3 && RogueDifficulty.Price(10, 2) == 7 &&
                RogueDifficulty.Price(15, 3) == 15, "Discounts round up to whole coins");

            var second = new RogueRun(5, round: 17, difficulty: 2, reserves: new[] { Kind.Pawn });
            Require(CountSide(second.Game.Position, -1) == 5, "The second boss on difficulty two has an extra pawn");
            second.Game.Resign(1);
            second.Advance();
            Require(second.EnemyReserves.SequenceEqual(new[] { Kind.Pawn, Kind.Pawn }),
                "Difficulty two adds one permanent pawn per boss chamber");
            var advancedLoss = new RogueRun(4, round: 9, difficulty: 3);
            advancedLoss.Game.Resign(1);
            advancedLoss.Advance();
            Require(advancedLoss.EnemyReserves.Count == 0, "Higher difficulties only gain a reserve after a boss victory");
            var capped = new RogueRun(11, round: 129, difficulty: 5, reserves: Enumerable.Repeat(Kind.Queen, 15));
            Require(CountSide(capped.Game.Position, -1) == 16 &&
                Enumerable.Range(0, 64).Count(square => capped.Game.Position[square] == -(int)Kind.Queen) == 5,
                "A full late boss has at most sixteen figures and five queens");
            var promotion = Parse("qqqqq2k/8/8/8/8/8/p7/7K", -1).WithHero(HeroPath.None, 0, RogueDifficulty.MaxEnemyQueens);
            var promotions = promotion.LegalMoves().Where(move => move.From == Square("a2")).ToList();
            Require(promotions.Count == 3 && promotions.All(move => move.Promotion != Kind.Queen),
                "A pawn cannot promote to a sixth black queen");

            string folder = path + ".difficulties";
            Directory.CreateDirectory(folder);
            try
            {
                var profile = new ProfileProgress(folder);
                Require(profile.UnlockedDifficulty == 1, "Only Basic is unlocked initially");
                for (int level = 1; level < RogueDifficulty.MaxLevel; level++)
                {
                    var run = new RogueRun(7, round: 9 + 8 * (level - 1), difficulty: level);
                    var game = new Game(Parse("7k/5K2/6Q1/8/8/8/8/8"));
                    Play(game, "g6g7");
                    typeof(RogueRun).GetProperty("Game").SetValue(run, game, null);
                    Require(run.WonRound && profile.Observe(game, run, 1).Tokens == level &&
                        profile.UnlockedDifficulty == level + 1 && profile.OffersDifficulty(run),
                        "Beating the corresponding boss unlocks the next tier and makes it available for a restart");
                    profile = new ProfileProgress(folder);
                    Require(profile.OffersDifficulty(run), "The unlock and the restart offer survive reopening the profile");
                    run.Advance();
                    Require(!profile.OffersDifficulty(run) && (level < 2 || run.EnemyReserves.Count == 1),
                        "Continuing clears the offer and carries the earned reserve forward");
                    Require(run.PreviousBossMoves == 1 && run.BossWins == 1 && run.PreviousMoves == 1 && run.Wins == 1,
                        "A boss victory records the player's turn count in the move estimate history");
                }
                var store = new GameSave(Path.Combine(folder, "save.txt"), true);
                var saved = new RogueRun(4, round: 18, previousPoints: 562.5m, difficulty: 2, opponent: RogueAi.Grandmaster,
                    reserves: new[] { Kind.Pawn, Kind.Pawn }, previousMoves: 96, wins: 8, previousBossMoves: 30, bossWins: 1);
                store.WriteRun(saved);
                var loaded = store.LoadRun();
                Require(loaded != null && loaded.Difficulty == 2 && loaded.Opponent == RogueAi.Grandmaster &&
                    loaded.TotalPoints == 2109.375m && loaded.EnemyReserves.SequenceEqual(saved.EnemyReserves) &&
                    loaded.PreviousBossMoves == 30 && loaded.BossWins == 1 && loaded.MoveLimit == saved.MoveLimit &&
                    loaded.Game.Position.RepetitionKey(loaded.Game.Legal) == saved.Game.Position.RepetitionKey(saved.Game.Legal),
                    "Difficulty, AI, reserves, exact points, move estimates and deterministic placement survive reload");

                var oldRoom = new RogueRun(4, round: 3, previousMoves: 4, wins: 2, difficulty: 3, usesPreviousMoveBudget: true);
                oldRoom.Game.Play(oldRoom.Game.Legal[0]);
                store.WriteRun(oldRoom);
                var resumed = store.LoadRun();
                Require(resumed != null && resumed.UsesPreviousMoveBudget && resumed.ExpectedMoves == 41 &&
                    resumed.MoveLimit == 44 && resumed.Played == 1 && resumed.Remaining == 43,
                    "An active room saved under the previous rules retains its original move budget and actions");
                resumed.Game.Resign(1);
                resumed.Advance();
                store.WriteRun(resumed);
                loaded = store.LoadRun();
                Require(loaded != null && !loaded.UsesPreviousMoveBudget && loaded.ExpectedMoves == 22 && loaded.MoveLimit == 22,
                    "After the old room ends, the next room switches to the new rules and resumes with the same budget");
            }
            finally { Directory.Delete(folder, true); }
        }

        private static int CountSide(Position position, int side)
        { return Enumerable.Range(0, 64).Count(square => Math.Sign(position[square]) == side); }

        private static void CheckRogueShop(string path)
        {
            var save = new GameSave(path + ".shop");
            var storage = save.ForSlot(1);
            try
            {
                var run = new RogueRun(0, round: 4, coins: 40);
                run.Game.Resign(1);
                run.Advance();
                Require(run.InShop && run.Room == 5 && run.Round == 5 && !run.ComputerTurn && run.Results.Rounds == 4,
                    "A shop replaces room five without adding a played round");
                var rest = run.Shop.Stock.Single(offer => offer.Item == ShopItem.Rest);
                int coins = run.Coins;
                Require(!run.Buy(rest, () => false) && run.Coins == coins && run.Lives == 2 && !run.Has(rest.Item),
                    "A failed purchase rolls back its price, stock and restored life");
                storage.WriteRun(run);
                Func<bool> savePurchase = () => { storage.WriteRun(run); return !storage.Failed; };
                Require(run.Buy(rest, savePurchase) && !run.CanBuy(rest) && run.Lives == 3,
                    "Rest restores one life and can only be purchased once");
                int merchant = run.Shop.Merchant;
                run = storage.LoadRun();
                Require(run != null && run.InShop && run.Room == 5 && run.Coins == coins - rest.Price &&
                    run.Has(rest.Item) && run.Lives == 3 && run.Shop.Merchant == merchant, "Shop purchases and merchant survive reload");
                Require(!run.LeaveShop(() => false) && run.InShop && run.Room == 5, "An unsuccessful checkout leaves the shop active");
                Require(run.LeaveShop(savePurchase) && run.Room == 6 && !run.InShop, "Checkout starts the battle in room six");
                run.Game.Resign(1);
                run.Advance();
                Require(run.Room == 7 && run.Purchased == ShopItem.None, "Shop effects expire after the next battle");
                var tenth = new RogueRun(0, round: 8);
                tenth.Game.Resign(1);
                tenth.Advance();
                Require(tenth.IsBoss && !tenth.InShop && tenth.Room == 10 && tenth.LossFee == 25 &&
                    tenth.PieceMarks(0).Count(mark => mark == RogueMark.Enemy) >= 1, "Room ten opens the boss battle with reserves and its penalty");
                tenth.Game.Resign(1);
                tenth.Advance();
                Require(tenth.InShop && tenth.Room == 10 && tenth.LeaveShop(() => true) && tenth.Room == 11,
                    "The room ten shop is available after the boss battle and then leads to room eleven");

                foreach (ShopItem item in new[] { ShopItem.Hourglass, ShopItem.Reinforce, ShopItem.DoubleStake,
                    ShopItem.CaptureSeal, ShopItem.Shield, ShopItem.Crest })
                {
                    var stocked = Enumerable.Range(0, 64).Select(seed => new RogueRun(seed, round: 5, coins: 100, inShop: true))
                        .First(candidate => candidate.Shop.Stock.Any(entry => entry.Item == item));
                    var offer = stocked.Shop.Stock.Single(value => value.Item == item);
                    int limit = stocked.MoveLimit;
                    Position original = stocked.Game.Position;
                    int target = RogueShop.NeedsChoice(item)
                        ? stocked.Shop.Choices(offer).First(choice => item != ShopItem.Crest || original.LegalMoves().Any(move => move.From == choice.Value)).Value : -1;
                    Require(stocked.Buy(offer, () => true, target) && stocked.LeaveShop(() => true), "Every upgrade can be bought and equipped");
                    switch (item)
                    {
                        case ShopItem.Hourglass:
                            Require(stocked.MoveLimit == limit + 1, "Hourglass adds one move");
                            break;
                        case ShopItem.Reinforce:
                            Require(stocked.MoveLimit == limit - 1 && Enumerable.Range(0, 64).Count(square => original[square] != stocked.Game.Position[square]) == 1,
                                "The forge changes exactly one figure and costs one move");
                            break;
                        case ShopItem.DoubleStake:
                            stocked.Game.ScoreHistory.Add(new ScoreEntry(1, Kind.Pawn, ScoreReason.Capture));
                            stocked.Game.ScoreHistory.Add(new ScoreEntry(-1, Kind.Pawn, ScoreReason.Capture));
                            Require(stocked.MoveLimit == limit - 1 && stocked.RoundPoints == 25, "Double stake doubles gains and preserves losses");
                            break;
                        case ShopItem.CaptureSeal:
                            stocked.Game.ScoreHistory.Add(new ScoreEntry(1, Kind.Pawn, ScoreReason.Capture));
                            Require(stocked.RoundPoints == 37.5m, "The seal adds half the regular capture points");
                            break;
                        case ShopItem.Shield:
                            stocked.Game.ScoreHistory.Add(new ScoreEntry(-1, Kind.Pawn, ScoreReason.Capture));
                            Require(stocked.RoundPoints == -12.5m, "The shield halves the loss penalty");
                            break;
                        case ShopItem.Crest:
                            var marked = stocked.Game.Legal.First(move => move.From == target);
                            stocked.Game.Play(marked);
                            Require(stocked.RoundScores().Single(entry => entry.Reason == ScoreReason.Shop).Points == 15 &&
                                stocked.PieceMarks(1)[marked.To] == RogueMark.Enhanced, "The crest rewards and tracks the selected figure");
                            break;
                    }
                }
                var bounty = Enumerable.Range(0, 64).Select(seed => new RogueRun(seed, round: 5, coins: 100, inShop: true))
                    .First(candidate => candidate.Game.Legal.Any(candidate.Game.Position.IsCapture));
                var capture = bounty.Game.Legal.First(bounty.Game.Position.IsCapture);
                var contract = bounty.Shop.Stock.Single(value => value.Item == ShopItem.Bounty);
                var recruit = bounty.Shop.Stock.Single(value => value.Item == ShopItem.Recruit);
                Require(bounty.Buy(contract, () => true, capture.From) && bounty.Buy(recruit, () => true, (int)Kind.Knight),
                    "A capture bonus and permanent recruit can be purchased in the same shop");
                Require(bounty.LeaveShop(() => true), "The modified encounter starts");
                int beforeCapture = bounty.MoveLimit;
                Require(bounty.Game.Legal.Contains(capture) && bounty.PieceMarks(0).Contains(RogueMark.Recruit), "The purchased knight is on the board");
                bounty.Game.Play(capture);
                storage.WriteRun(bounty);
                bounty = storage.LoadRun();
                Require(bounty != null && bounty.MoveLimit == beforeCapture + 1 && bounty.PieceMarks(1)[capture.To] == RogueMark.Enhanced,
                    "The bonus move, selected figure and recruit are restored from the replay");
                Require(bounty.PieceEffects(capture.To).Contains(Lang.Get("Награда за взятие уже вернула один ход.")) &&
                    !bounty.PieceEffects(capture.From).Any(), "The inspector reports the spent bounty on the moved piece only");
                bounty.Game.Resign(1);
                bounty.Advance();
                Require(bounty.Equipment.Recruits.Count == 1 && bounty.PieceMarks(0).Contains(RogueMark.Recruit) &&
                    ShopCatalog.Price(ShopCatalog.Rarity(ShopItem.Recruit, 1)) > ShopCatalog.Price(ShopCatalog.Rarity(ShopItem.Recruit, 0)),
                    "Recruits reappear and further recruitment costs more");
                var catalog = Enumerable.Range(0, 64).SelectMany(seed => new RogueRun(seed, round: 5, inShop: true).Shop.Stock)
                    .GroupBy(offer => offer.Item).Select(offers => offers.First()).ToArray();
                Require(catalog.Length == 12 && catalog.Select(offer => offer.Category).Distinct().Count() == 5 &&
                    catalog.Select(offer => offer.Rarity).Distinct().Count() == 5 &&
                    catalog.All(offer => offer.Price == new[] { 5, 10, 15, 20, 35 }[(int)offer.Rarity]),
                    "The complete shop catalog covers five categories and follows all five rarity prices");
                Require(recruit.Price == 15 && bounty.Equipment.Recruits.Count == 1 &&
                    new[] { 15, 20, 35 }.SequenceEqual(Enumerable.Range(0, 3).Select(count => ShopCatalog.Price(ShopCatalog.Rarity(ShopItem.Recruit, count)))),
                    "All recruits use the rarity price of their hiring stage");
                storage.WriteRun(new RogueRun(3, round: 5, coins: 40, lives: 2, inShop: true));
                using (var window = new ChessWindow(save))
                {
                    window.StartPosition = FormStartPosition.Manual;
                    window.Location = new Point(-15000, -15000);
                    window.Opacity = 0;
                    window.Show();
                    const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                    typeof(ChessWindow).GetMethod("OpenSlot", hidden).Invoke(window, new object[] { 0, null, 0, AiLevel.None });
                    var shop = window.Controls.OfType<RogueShopView>().Single();
                    var board = window.Controls.OfType<BoardView>().Single();
                    Require(shop.Visible && !board.Visible, "The shop occupies the normal game surface");
                    var details = shop.Controls.OfType<Panel>().Single(panel => panel.Controls.OfType<WrappedTextPanel>().Any());
                    var actions = shop.Controls.OfType<PixelButton>().ToArray();
                    var recruits = shop.Controls.OfType<PixelButton>().Single(button => button.AccessibleName?.StartsWith("Подкрепление") == true);
                    recruits.PerformClick();
                    var text = details.Controls.OfType<WrappedTextPanel>().Single();
                    foreach (Size size in new[] { new Size(1024, 640), new Size(1280, 720), new Size(1920, 1080) })
                    {
                        window.Size = size;
                        var counters = shop.Counters.SelectMany(panel => panel.Controls.OfType<Label>()).Where(label => label.Text == "40" || label.Text == "2/3").ToArray();
                        Require(counters.Length == 2 && counters.All(label => label.Parent.ClientRectangle.Contains(label.Bounds)) &&
                            !counters[0].Parent.Bounds.IntersectsWith(counters[1].Parent.Bounds), "The two shop counters fit side by side");
                        var description = text.Controls.OfType<Label>().Single(label => label.Visible && label.Text.EndsWith("в прошлом бою."));
                        int preferred = TextRenderer.MeasureText(description.Text, description.Font,
                            new Size(description.Width, int.MaxValue),
                            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height;
                        Require(description.Text.EndsWith("в прошлом бою.") && description.Height >= preferred &&
                            (description.Bottom <= text.Height || text.TabStop), "The entire recruit description fits across window sizes");
                    }
                    shop.Controls.OfType<PixelButton>().First(button => button.PieceIcon != 0 && button.Visible).PerformClick();
                    actions.Single(button => button.Text.StartsWith("Купить за")).PerformClick();
                    Require(storage.LoadRun().Purchased != ShopItem.None && storage.LoadRun().Coins < 40,
                        "The purchase button writes the price and effect into the slot");
                    shop.Controls.OfType<PixelButton>().Single(button => button.Text == "В бой").PerformClick();
                    Require(board.Visible && !shop.Visible && storage.LoadRun().Room == 6,
                        "Checkout restores the board and saves the next room");
                    var activeRun = (RogueRun)typeof(ChessWindow).GetField("run", hidden).GetValue(window);
                    var playable = activeRun.Game.Legal.First();
                    typeof(ChessWindow).GetMethod("ClickSquare", hidden).Invoke(window, new object[] { playable.From });
                    var inspector = (PiecePreview)typeof(ChessWindow).GetField("piecePreview", hidden).GetValue(window);
                    Require(inspector.Visible && inspector.AccessibleDescription.Contains(Position.Name(playable.From)),
                        "Clicking a piece shows its portrait and coordinates on the right");
                    typeof(ChessWindow).GetMethod("ClickSquare", hidden).Invoke(window, new object[] { playable.To });
                    Require(inspector.Visible && inspector.AccessibleDescription.Contains(Position.Name(playable.To)),
                        "The preview follows the inspected piece across a move");
                }
            }
            finally { storage.WriteRun(null); }
        }

        private static RogueRun TieredShop(ShopItem item, ShopRarity rarity, out ShopOffer offer, int round = 5, int lives = 3)
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var run = new RogueRun(seed, round: round, difficulty: 5, lives: lives, coins: 250, inShop: true);
                offer = run.Shop.Stock.FirstOrDefault(entry => entry.Item == item && entry.Rarity == rarity);
                if (offer != null) return run;
            }
            throw new InvalidOperationException("The selected shop tier did not appear");
        }

        private static void CheckRoguePresentation(string path)
        {
            for (int level = 1; level <= RogueDifficulty.MaxLevel; level++)
            for (int seed = 0; seed < 12; seed++)
            {
                var previous = RogueDifficulty.Create(level, seed, 9, 1, new Kind[0], 0, false).Position;
                var current = RogueDifficulty.Create(level, seed, 9, 1, new Kind[0], 0).Position;
                var squares = Enumerable.Range(0, 64).ToArray();
                var board = squares.Select(square => current[square]).ToArray();
                var blackTurn = new Position(board, -1, Castling.None, -1, 0);
                Require(board.OrderBy(piece => piece).SequenceEqual(squares.Select(square => previous[square]).OrderBy(piece => piece)) &&
                    squares.Skip(16).Take(16).Any(square => current[square] > 0) &&
                    squares.Skip(32).Take(16).Any(square => current[square] < 0) &&
                    !current.InCheck(1) && !current.InCheck(-1) &&
                    RogueFormation.BestOpeningCapture(current) >= 0 && RogueFormation.BestOpeningCapture(blackTurn) >= 0,
                    "Spread formations preserve the armies, cover more ranks and offer play on both sides without a first-move mate");
            }

            var storage = new GameSave(path + ".formation", true);
            try
            {
                var previousRun = new RogueRun(12, round: 5, difficulty: 4, usesPreviousFormation: true);
                storage.WriteRun(previousRun);
                var loaded = storage.LoadRun();
                Require(loaded.UsesPreviousFormation && Enumerable.Range(0, 64).All(square =>
                    loaded.Game.Position[square] == previousRun.Game.Position[square]), "Loading keeps the old battle's exact position");
                loaded.Game.Resign(1);
                loaded.Advance();
                Require(!loaded.UsesPreviousFormation, "The next battle uses the new deployment");
            }
            finally { storage.WriteRun(null); }

            var run = TieredShop(ShopItem.Reinforce, ShopRarity.Legendary, out var offer);
            var choices = run.ShopChoices(offer).ToArray();
            var plan = choices.First(choice => RogueShop.ForgeStepsAt(choice.Value, choice.Square) >= 2);
            using (var picker = new ArmyPicker(offer, run) { Size = new Size(310, 260) })
            {
                var controls = SetupControls(picker).ToArray();
                var reset = controls.OfType<PixelButton>().Single(button => button.AccessibleName == Lang.Get("Сбросить шаги кузницы"));
                Require(!controls.OfType<ArmyPicker.FloatingPiece>().Any(), "Shop forge keeps the existing army rows");
                picker.ChooseGroup([plan.Square]);
                var firstUpgrade = picker.Result(plan.Square);
                picker.ChooseGroup([plan.Square]);
                Require(firstUpgrade.Length > 0 && picker.Result(plan.Square) != firstUpgrade && reset.Enabled &&
                    picker.Selection != null && !run.Has(ShopItem.Reinforce),
                    "The same army row can be upgraded twice before buying");
                reset.PerformClick();
                Require(!picker.Marked(plan.Square) && !reset.Enabled && picker.Selection == null,
                    "Reset clears the staged Forge plan");
            }

            Require(run.Buy(offer, () => true, plan.Value), "The tested Forge plan can be purchased");
            for (int phase = 0; phase <= 2; phase++)
            {
                using (var buffs = new BuffsWindow(run, new Size(1050, 615)))
                {
                    var labels = SetupControls(buffs).OfType<Label>().Select(label => label.Text).ToArray();
                    Require(labels.Contains(offer.Name) == (phase < 2) &&
                        (phase == 2 || labels.Any(label => label.StartsWith(Lang.Get(phase == 0 ? "Следующий бой" : "Текущий бой")))),
                        "A purchased Forge appears before and during its battle and disappears afterwards");
                }
                if (phase == 0) run.LeaveShop(() => true);
                if (phase == 1) run.Game.Resign(1);
            }
            using (var guide = new ShopReferencePanel(new Rectangle(0, 0, 634, 358)))
            {
                var catalog = SetupControls(guide).OfType<ListBox>().Single();
                Require(catalog.Items.Count == 14, "The guide lists all fourteen items");
                catalog.SelectedItem = ShopCatalog.ItemName(ShopItem.Finisher);
                Require(SetupControls(guide).OfType<PixelButton>().Single(button => button.Enabled).Text ==
                    ShopCatalog.RarityName(ShopRarity.Epic), "The guide only displays rarities that actually exist");
            }
        }

        private static void CheckTutorialRendering()
        {
            using (var owner = new Form { StartPosition = FormStartPosition.Manual,
                Location = new Point(-15000, -15000), ClientSize = new Size(770, 550) })
            using (var tutorial = new TutorialDialogue())
            {
                owner.Controls.Add(tutorial);
                owner.Show();
                var dock = new Rectangle(14, 150, 203, 198);
                tutorial.Bounds = dock;
                tutorial.Present("Обучение", false);
                tutorial.Present("Следующий урок", false);
                Application.DoEvents();
                Require(tutorial.Visible && tutorial.Bounds == dock, "Changing lessons keeps the panel fixed");

                using (var image = new Bitmap(80, 80))
                using (var graphics = Graphics.FromImage(image))
                {
                    var requested = new Rectangle(13, 16, 29, 21);
                    graphics.Clear(Color.Fuchsia);
                    graphics.SetClip(requested);
                    tutorial.Render(graphics);
                    Require(image.GetPixel(requested.X, requested.Y).ToArgb() != Color.Fuchsia.ToArgb() &&
                        image.GetPixel(requested.Right, requested.Y).ToArgb() == Color.Fuchsia.ToArgb() &&
                        image.GetPixel(requested.X, requested.Bottom).ToArgb() == Color.Fuchsia.ToArgb(),
                        "Rendering the tutorial respects the clip set by its parent");
                }

                tutorial.Hide();
                Require(!tutorial.Visible, "The embedded tutorial can be dismissed");
            }
        }

        private static void CheckMentorAndLeaderboard(string path)
        {
            string folder = path + ".mentor";
            Directory.CreateDirectory(folder);
            try
            {
                var profiles = new PlayerProfiles(folder);
                var alice = profiles.Active;
                Require(alice != null && profiles.Create("Boris"), "Local profiles are available for the leaderboard");
                var boris = profiles.Active;
                var results = new RogueStats(2, 1, 0, 1, 2250.25m, 4);
                var older = new ArchiveEntry(Guid.NewGuid(), DateTime.UtcNow, results);
                var higher = new ArchiveEntry(Guid.NewGuid(), DateTime.UtcNow, new RogueStats(4, 3, 0, 1, 9800m, 12));
                var dev = new ArchiveEntry(Guid.NewGuid(), DateTime.UtcNow, new RogueStats(20, 19, 0, 1, 20000m, 30), developerRun: true);
                Require(alice.Storage.Archive().Store(older) && boris.Storage.Archive().Store(higher) &&
                    alice.Storage.Archive().Store(dev), "Records for both profiles and the developer flag can be stored");
                using (var leaderboard = new RunLeaderboard())
                {
                    leaderboard.Load(profiles, null);
                    var ranked = leaderboard.AccessibleDescription;
                    Require(ranked.StartsWith("1. " + boris.Name) && ranked.Contains("2. " + alice.Name) &&
                        !ranked.Contains("3. "), "Local records rank across profiles by score and omit developer runs");
                }

                var slotPath = boris.Storage.ForSlot(1);
                var slot = new SaveSlot(slotPath, null, null);
                slot.Start(true, difficulty: 1, opponent: RogueAi.Amateur);
                Require(slot.Run.TutorialLesson == 0, "Other opponents start without the tutorial");
                slot.Start(true, difficulty: 1, opponent: RogueAi.Beginner, developerMode: true);
                Require(slot.Run.TutorialLesson == 0 && slot.Run.UsedDeveloperMode, "Developer runs bypass the tutorial");
                slot.Start(true, difficulty: 1, opponent: RogueAi.Beginner);
                Require(slot.Run.TutorialLesson == RogueTutorial.First && slot.Save(), "Basic with Page starts the tutorial");
                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                var windowType = typeof(ChessWindow);
                using (var window = (ChessWindow)Activator.CreateInstance(windowType, hidden, null,
                    new object[] { boris.Storage, null, profiles }, null))
                {
                    window.StartPosition = FormStartPosition.Manual;
                    window.Location = new Point(-15000, -15000);
                    window.Show();
                    window.Size = window.MinimumSize;
                    var menu = window.Controls.OfType<MenuView>().Single();
                    var table = menu.Controls.OfType<RunLeaderboard>().Single();
                    Require(table.Visible && table.Right < menu.Controls.OfType<PixelButton>().Single(button => button.Text == "Рогалик").Left,
                        "The leaderboard fits to the left of the menu at its minimum size");
                    bool selectedRecordShown = false;
                    using (var watch = new Timer { Interval = 20 })
                    {
                        watch.Tick += delegate
                        {
                            var details = window.OwnedForms.OfType<MatchResultsWindow>().FirstOrDefault();
                            if (details == null) return;
                            selectedRecordShown = SetupControls(details).OfType<Label>().Any(label =>
                                label.Text == Lang.Score(results.Points));
                            details.DialogResult = DialogResult.OK;
                        };
                        watch.Start();
                        typeof(RunLeaderboard).GetMethod("OnMouseClick", hidden).Invoke(table,
                            new object[] { new MouseEventArgs(MouseButtons.Left, 1, 38, 110, 0) });
                    }
                    Require(selectedRecordShown, "Clicking the second record opens the archived statistics for that exact run");
                    windowType.GetMethod("OpenSlot", hidden).Invoke(window, new object[] { 0, null, 0, AiLevel.None });
                    var tutorial = SetupControls(window).OfType<TutorialDialogue>().Single(panel => panel.Parent is DialogArtPanel);
                    var arrow = window.Controls.OfType<TutorialArrow>().Single();
                    Require(tutorial.Visible && !arrow.Visible && tutorial.Parent.ClientRectangle.Contains(tutorial.Bounds),
                        "The introductory lesson does not display a redundant marker");
                    tutorial.Controls.OfType<PixelButton>().Single(button => button.Text == "Дальше").PerformClick();

                    Require(slotPath.LoadRun().TutorialLesson == RogueTutorial.SelectPiece && arrow.Visible &&
                        tutorial.Parent.GetChildAtPoint(new Point(tutorial.Left + tutorial.Width / 2, tutorial.Top + tutorial.Height / 2)) == tutorial,
                        "The move lesson saves progress and uses a marker while keeping the dialogue above the playfield");
                    Require(arrow.PassThrough, "The tutorial marker keeps the board clickable");
                    var frame = (Timer)typeof(TutorialArrow).GetField("frame", hidden).GetValue(arrow);
                    Require(frame.Enabled == (window.HasGraphic(GraphicEffects.Ambient) && SystemInformation.IsMenuAnimationEnabled),
                        "The visible marker animates according to the graphics and system settings");
                    tutorial.Controls.OfType<PixelButton>().Single(button => button.AccessibleName == Lang.Get("Пропустить обучение")).PerformClick();
                    Require(!tutorial.Visible && !arrow.Visible && !frame.Enabled && slotPath.LoadRun().TutorialLesson == RogueTutorial.Completed,
                        "Skipping closes the tutorial and remains effective on reload");
                }

                var shop = new RogueRun(7, round: 5, difficulty: 1, inShop: true, tutorialLesson: 3);
                Require(RogueTutorial.Current(shop) == RogueTutorial.FirstShop && shop.LeaveShop(() => true) &&
                    RogueTutorial.Current(shop) == RogueTutorial.AfterShop, "Lessons adapt to the actual shop and battle scene");
                var boss = new RogueRun(0, round: 9, difficulty: 1, inShop: true, tutorialLesson: RogueTutorial.BossShop);
                Require(RogueTutorial.Current(boss) == RogueTutorial.BossShop && boss.LeaveShop(() => true) &&
                    RogueTutorial.Current(boss) == RogueTutorial.Boss, "The tutorial points out the boss shop and boss briefing");
                slotPath.WriteRun(boss);
                using (var window = (ChessWindow)Activator.CreateInstance(windowType, hidden, null,
                    new object[] { boris.Storage, null, profiles }, null))
                {
                    window.StartPosition = FormStartPosition.Manual;
                    window.Location = new Point(-15000, -15000);
                    window.Show();
                    windowType.GetMethod("OpenSlot", hidden).Invoke(window, new object[] { 0, null, 0, AiLevel.None });
                    var tutorial = SetupControls(window).OfType<TutorialDialogue>().Single(panel => panel.Parent is DialogArtPanel);
                    var arrow = window.Controls.OfType<TutorialArrow>().Single();
                    Require(tutorial.Visible && arrow.Visible, "The first boss briefing is highlighted");
                    WinBoss((RogueRun)windowType.GetField("run", hidden).GetValue(window));
                    windowType.GetMethod("FinishTurn", hidden).Invoke(window, null);
                    var loaded = slotPath.LoadRun();
                    var progress = new ProfileProgress(boris.Folder);
                    Require(!tutorial.Visible && !arrow.Visible && loaded != null && loaded.WonRound &&
                        loaded.TutorialLesson == RogueTutorial.Completed && progress.OffersDifficulty(loaded),
                        "A legal mate closes and saves the tutorial immediately and keeps the next difficulty available");
                    bool difficultyShown = false;
                    using (var watch = new Timer { Interval = 20 })
                    {
                        watch.Tick += delegate
                        {
                            var offer = window.OwnedForms.OfType<DifficultyUnlockWindow>().FirstOrDefault();
                            if (offer == null) return;
                            difficultyShown = true;
                            offer.DialogResult = DialogResult.Cancel;
                        };
                        watch.Start();
                        Require(SpinWait.SpinUntil(() => { Application.DoEvents(); return difficultyShown; }, 3500),
                            "The next difficulty is offered without a tutorial confirmation click");
                    }
                }
            }
            finally { Directory.Delete(folder, true); }
        }

        private static void CheckTieredShop(string path)
        {
            var catalog = Enumerable.Range(0, 512).SelectMany(seed => new RogueRun(seed, round: 5, inShop: true, difficulty: 5).Shop.Stock)
                .GroupBy(offer => offer.Item).ToDictionary(offers => offers.Key, offers => offers.ToArray());
            Require(catalog.Count == 12 && catalog.All(group => group.Value.All(offer => offer.Price ==
                ShopTiers.BasePrice(offer.Item, offer.Rarity))) &&
                catalog.Where(group => group.Key != ShopItem.Finisher).All(group => group.Value.Select(offer => offer.Rarity).Distinct().Count() == 5),
                "The full shop contains the eleven new five-tier items and the unchanged Precision Mate");

            var storage = new GameSave(path + ".tiered-shop", true);
            try
            {
                var approach = new RogueRun(12, round: 8, difficulty: 1);
                approach.Game.Resign(1);
                approach.Advance();
                Require(approach.BossShop && approach.Room == 10 && approach.LeaveShop(() => true) && approach.IsBoss && approach.Room == 10,
                    "The shop can prepare the very next boss fight without renumbering its room");

                ShopOffer offer;
                var run = TieredShop(ShopItem.Dividend, ShopRarity.Legendary, out offer, round: 9);
                int enemies = CountSide(run.Shop.Preview, -1);
                Require(run.Buy(offer, () => true) && run.LeaveShop(() => true) &&
                    CountSide(run.Game.InitialPosition, -1) == enemies + 3 &&
                    Enumerable.Range(0, 64).Any(square => run.PieceEffects(square).Contains(Lang.Get("Элитное подкрепление по контракту."))),
                    "Legendary contract deploys three extra enemies including a marked elite");
                storage.WriteRun(run);
                run = storage.LoadRun();
                Require(run != null && run.IsBoss && run.Has(ShopItem.Dividend) && CountSide(run.Game.InitialPosition, -1) == enemies + 3,
                    "Contract reinforcements are deterministic and survive reload");
                run.Game.Resign(1);
                Require(run.Lives == 1 && run.RoundReward == -25 && run.TotalCoins == 165,
                    "Losing to a boss with a Legendary contract leaves one life and costs 25 coins");
                run.Advance();
                storage.WriteRun(run);
                run = storage.LoadRun();
                Require(run != null && run.Lives == 1 && run.LastReward == -25, "Signed rewards survive the transition and reload");

                run = TieredShop(ShopItem.Dividend, ShopRarity.Common, out offer);
                int pawns = Enumerable.Range(0, 64).Count(square => run.Shop.Preview[square] == -(int)Kind.Pawn);
                Require(run.Buy(offer, () => true) && run.LeaveShop(() => true) &&
                    Enumerable.Range(0, 64).Count(square => run.Game.InitialPosition[square] == -(int)Kind.Pawn) == pawns + 2,
                    "The Common contract supplies exactly two enemy pawns");

                run = TieredShop(ShopItem.DoubleStake, ShopRarity.Uncommon, out offer);
                int normalLimit = run.MoveLimit;
                Require(run.Buy(offer, () => true) && run.LeaveShop(() => true) && run.MoveLimit == normalLimit - 5,
                    "An Uncommon stake removes five moves");
                run.Game.ScoreHistory.Add(new ScoreEntry(1, Kind.Rook, ScoreReason.Capture));
                run.Game.ScoreHistory.Add(new ScoreEntry(-1, Kind.Pawn, ScoreReason.Capture));
                Require(run.RoundPoints == 120m, "The uncommon stake multiplies the positive net score after penalties by 1.20");

                run = TieredShop(ShopItem.DoubleStake, ShopRarity.Legendary, out offer);
                Require(!run.Buy(offer, () => false) && run.MaxHealth == 3 && run.Lives == 3 &&
                    run.Buy(offer, () => true) && run.MaxHealth == 2 && run.Lives == 2,
                    "Legendary stake lowers the health maximum and rolls back if the purchase cannot be saved");
                Require(run.LeaveShop(() => true), "The Legendary stake is equipped");
                run.Game.ScoreHistory.Add(new ScoreEntry(1, Kind.Pawn, ScoreReason.Capture));
                run.Game.ScoreHistory.Add(new ScoreEntry(-1, Kind.Rook, ScoreReason.Capture));
                run.Game.Resign(1);
                Require(run.RoundPoints == -125m, "Losing a Legendary stake erases gains, including unused moves, while retaining losses");

                run = TieredShop(ShopItem.Rest, ShopRarity.Epic, out offer);
                Require(run.Buy(offer, () => true) && run.LeaveShop(() => true), "Epic Rest can be purchased at full health");
                run.Game.Resign(1);
                Require(run.Lives == 3, "Epic Rest prevents ordinary life loss on defeat");

                run = TieredShop(ShopItem.Rest, ShopRarity.Legendary, out offer, lives: 1);
                Require(run.Buy(offer, () => true) && run.ExtraHeart && run.Lives == 3 && run.LeaveShop(() => true),
                    "Legendary Rest restores all health and grants a reserve heart");
                var endangered = new RogueRun(15, difficulty: 5, lives: 1, equipment: new RogueEquipment { ExtraHeart = true });
                endangered.Game.Resign(1);
                Require(endangered.Lives == 1 && !endangered.ExtraHeart && !endangered.Finished,
                    "The reserve heart absorbs one lethal hit");
                endangered.Advance();
                endangered.Game.Resign(1);
                Require(endangered.Finished, "The consumed reserve heart does not return on its own");

                run = TieredShop(ShopItem.Sprint, ShopRarity.Common, out offer);
                normalLimit = run.MoveLimit;
                Require(run.Buy(offer, () => true) && run.LeaveShop(() => true) && run.MoveLimit == normalLimit + 3,
                    "Common Sprint adds three moves without a points penalty");

                run = TieredShop(ShopItem.Hourglass, ShopRarity.Legendary, out offer, round: 9);
                Require(run.Buy(offer, () => true) && run.LeaveShop(() => true), "The Legendary Hourglass can prepare a boss fight");
                run.Game.Resign(1);
                Require(run.RoundReward == -20 && run.RoundScores().Single(score => score.ShopLabel == Lang.Get("Песочные часы")).Points ==
                    -100m * run.Remaining, "A boss doubles both Legendary Hourglass loss penalties");

                run = TieredShop(ShopItem.Recruit, ShopRarity.Common, out offer);
                using (var shop = new RogueShopView { Size = new Size(1280,720) })
                {
                    shop.ShowRun(run);
                    shop.Controls.OfType<PixelButton>().Single(b => b.AccessibleName?.StartsWith("Подкрепление") == true).PerformClick();
                    Require(shop.Choice == (int)Kind.Pawn && !shop.Controls.OfType<ArmyPicker>().Any() &&
                        shop.BuyButton.Enabled && run.Buy(offer, () => true, shop.Choice.Value) &&
                        run.Equipment.Recruits.Single() == Kind.Pawn, "Single recruit needs no selection");
                }
                run = TieredShop(ShopItem.Recruit, ShopRarity.Legendary, out offer);
                int mateRole = (int)Kind.Rook;
                Require(run.ShopChoices(offer).Any(choice => choice.Value == mateRole) && run.Buy(offer, () => true, mateRole),
                    "Legendary recruitment offers a rook");
                storage.WriteRun(run);
                run = storage.LoadRun();
                Require(run != null && run.Equipment.Recruits.Single() == Kind.Rook &&
                    run.Equipment.RecruitTiers.Single() == ShopRarity.Legendary && run.LeaveShop(() => true),
                    "The new recruit retains its rarity and deploys after loading the shop");

                run = TieredShop(ShopItem.Reinforce, ShopRarity.Epic, out offer);
                var plan = run.ShopChoices(offer).First(choice => choice.SecondSquare >= 0);
                Require(run.Buy(offer, () => true, plan.Value) && run.LeaveShop(() => true) &&
                    run.PieceMarks(0)[plan.Square] == RogueMark.Enhanced && run.PieceMarks(0)[plan.SecondSquare] == RogueMark.Enhanced,
                    "Epic forge can upgrade two figures using one plan");
                storage.WriteRun(run);
                run = storage.LoadRun();
                Require(run != null && run.Equipment.ForgePlan == plan.Value &&
                    run.PieceMarks(0)[plan.SecondSquare] == RogueMark.Enhanced, "Both Forge targets survive reload");
            }
            finally { storage.WriteRun(null); }
        }

        private static void CheckShopRefresh(string path)
        {
            var basic = new RogueRun(0, round: 5, difficulty: 1, inShop: true);
            var basicOdds = basic.Shop.RarityOdds(basic.Purchased);
            Require(Math.Abs(basicOdds[0] - 1) < .000001 && basicOdds.Skip(1).All(chance => chance == 0) && !basic.CanRefreshShop,
                "Only common cards can appear at the first difficulty, and refreshing requires two coins");
            basic.DeveloperMode = true;
            Require(basic.RefreshShop(() => true) && basic.Coins == 0, "Developer mode refreshes without charging coins");
            var run = new RogueRun(16, round: 9, difficulty: 5, coins: 200, lives: 2, inShop: true);
            var storage = new GameSave(path + ".refresh", true);
            try
            {
                var stock = run.Shop.Stock;
                var odds = run.Shop.RarityOdds(run.Purchased);
                Require(Math.Abs(odds.Sum() - 1) < .000001 && odds.All(chance => chance > 0),
                    "The display odds are normalized and every allowed rarity is represented");
                var kept = stock.First(offer => !offer.RequiresChoice && run.CanBuy(offer));
                Require(run.Buy(kept, () => true), "A purchase can be made before refreshing");
                int coins = run.Coins;
                Require(!run.RefreshShop(() => false) && run.Coins == coins && run.Shop.Stock == stock &&
                    run.Equipment.ShopRefreshes == 0 && run.Equipment.PinnedOffers.Count == 0,
                    "A failed refresh rolls back both the stock and the charge");
                var reserved = stock.First(o => o != kept);
                Require(run.RefreshShop(() => true, reserved) && run.Coins == coins - 2 &&
                    run.Shop.Stock.Single(o => o.Item == reserved.Item).Rarity == reserved.Rarity && run.Has(kept.Item) &&
                    run.Shop.Stock.Single(offer => offer.Item == kept.Item).Rarity == kept.Rarity &&
                    run.Shop.Stock.Select(offer => offer.Item).Distinct().Count() == stock.Length,
                    "Refreshing costs two coins and keeps purchased offers at the same rarity without duplicates");
                storage.WriteRun(run);
                Require(storage.LoadRun()?.Shop.Stock.Single(o => o.Item == reserved.Item).Rarity == reserved.Rarity,
                    "Reserved cards survive saving before purchase");
                Require(!run.RefreshShop(() => true, reserved), "Stale cards cannot be reserved");
                var next = run.Shop.Stock.First(offer => !run.Has(offer.Item) && run.CanBuy(offer));
                int choice = next.RequiresChoice ? run.ShopChoices(next).First().Value : -1;
                Require(run.Buy(next, () => true, choice), "The refreshed stock is available for purchase");
                var refreshed = run.Shop.Stock.Select(offer => (int)offer.Item * 5 + (int)offer.Rarity).ToArray();
                storage.WriteRun(run);
                var reloaded = storage.LoadRun();
                Require(reloaded != null && reloaded.Purchased == run.Purchased && reloaded.Coins == run.Coins &&
                    refreshed.SequenceEqual(reloaded.Shop.Stock.Select(offer => (int)offer.Item * 5 + (int)offer.Rarity)),
                    "Reload restores the exact roll and purchases made before and after the refresh");
                Require(reloaded.LeaveShop(() => true), "The refreshed shop can continue to the fight");
                storage.WriteRun(reloaded);
                Require(storage.LoadRun().Purchased == run.Purchased, "The purchased effects survive entering battle and reloading");
            }
            finally { storage.WriteRun(null); }
        }

        private static void CheckProfiles(string path)
        {
            string root = path + ".profiles-test";
            string index = Path.Combine(root, "profiles");
            var legacy = new GameSave(Path.Combine(root, "game.txt"));
            try
            {
                legacy.ForSlot(5).WriteClassic(new ClassicMatch(elapsed: 35000));
                legacy.Archive().Store(new ArchiveEntry(Guid.NewGuid(), DateTime.UtcNow,
                    new ClassicStats { FirstWins = 1, Milliseconds = 65000 }, 0));
                legacy.Archive().Store(new ArchiveEntry(Guid.NewGuid(), DateTime.UtcNow, new RogueStats(3, 1, 0, 2, 125, 10)));
                var profiles = new PlayerProfiles(index, root);
                var first = profiles.Active;
                Require(profiles.Available && first.Storage.ForSlot(5).LoadClassic() != null && first.PlayTime == 100000 &&
                    first.Statistics().Contains("Классика 1  ·  Рогалик 1"), "The first profile carries over existing slots, archive counts and known time");
                Require(profiles.Create("Второй") && profiles.Active.Storage.ForSlot(5).LoadClassic() == null &&
                    profiles.Active.Statistics().Contains("Классика 0  ·  Рогалик 0"), "A new profile starts with isolated saves and statistics");
                var second = profiles.Active;
                Require(second.AddTime(2500) && profiles.Create("Третий") && !profiles.Create("Четвёртый"), "Three profiles is the enforced limit");
                Require(profiles.Select(second) && new PlayerProfiles(index, root).Active.Id == second.Id &&
                    new PlayerProfiles(index, root).Active.PlayTime == 2500, "Selection and game time persist across restarts");
                Require(profiles.Delete(second) && !Directory.Exists(second.Folder) && profiles.Active.Id == first.Id &&
                    first.Storage.ForSlot(5).LoadClassic() != null, "Deletion removes the selected profile and preserves the others");

                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                var constructor = typeof(ChessWindow).GetConstructors(hidden).Single(value => value.GetParameters().Length == 3);
                using (var window = (ChessWindow)constructor.Invoke(new object[] { legacy, null, profiles }))
                {
                    window.StartPosition = FormStartPosition.Manual;
                    window.Location = new Point(-15000, -15000);
                    window.Opacity = 0;
                    window.Show();
                    var slots = (SaveSlot[])typeof(ChessWindow).GetField("slots", hidden).GetValue(window);
                    Require(slots.Length == 5 && slots[4].Occupied, "The active profile exposes five save slots");
                    long before = first.PlayTime;
                    typeof(ChessWindow).GetMethod("OpenSlot", hidden).Invoke(window, new object[] { 4, null, 0, AiLevel.None });
                    Thread.Sleep(90);
                    typeof(ChessWindow).GetMethod("OpenMenu", hidden).Invoke(window, null);
                    long after = first.PlayTime;
                    Thread.Sleep(50);
                    Require(after > before && first.PlayTime == after, "Play time includes the game and stops on the main menu");
                    using (var panel = new SlotWindow(slots))
                    {
                        panel.Show(window);
                        var delete = SetupControls(panel).OfType<PixelButton>()
                            .Single(button => button.AccessibleName == "Удалить сохранение 5");
                        using (var click = new Timer { Interval = 20 })
                        {
                            var response = DialogResult.No;
                            click.Tick += delegate
                            {
                                var confirm = Application.OpenForms.OfType<PixelDialog>().FirstOrDefault(form => form.Text == "Удалить сохранение?");
                                if (confirm != null) confirm.DialogResult = response;
                            };
                            click.Start();
                            delete.PerformClick();
                            Require(slots[4].Occupied, "Cancelling leaves slot five untouched");
                            response = DialogResult.Yes;
                            delete.PerformClick();
                            Require(!slots[4].Occupied && !delete.Enabled && first.Storage.ForSlot(5).LoadClassic() == null,
                                "Confirming delete empties slot five and updates its card");
                        }
                    }
                }
                foreach (var player in profiles.Entries.ToArray()) Require(profiles.Delete(player), "Each profile can be deleted");
                var empty = new PlayerProfiles(index, root);
                Require(empty.Available && empty.Active == null && !empty.Entries.Any() && empty.Create("Новый"),
                    "Deleting the last profile persists the empty list and allows a fresh start");
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        private sealed class DialogProbe : PixelDialog
        {
            public DialogProbe() : base("Выход", 464, 194) { }
        }

        private static void CheckButtonDrawing(PixelButton button)
        {
            button.Enabled = true;
            using (var image = new Bitmap(button.Width, button.Height))
            {
                var light = Color.FromArgb(255, 242, 212).ToArgb();
                var gold = Color.FromArgb(255, 235, 173).ToArgb();
                button.DrawToBitmap(image, button.ClientRectangle);
                Rectangle text = FindPixels(image, light);
                Require(!text.IsEmpty && text.Width > button.Width / 2 && text.Left >= 14 &&
                    text.Right <= button.Width - 14 &&
                    Math.Abs((text.Left + text.Right) / 2 - button.Width / 2) <= 2 &&
                    Math.Abs((text.Top + text.Bottom) / 2 - (button.Height / 2 - 3)) <= 2,
                    "Long native button caption is legible, centered, and fits its face");
                Require(FindPixels(image, gold).IsEmpty, "Gold corners are absent before mouse hover");

                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(PixelButton).GetMethod("OnMouseEnter", flags).Invoke(button, new object[] { EventArgs.Empty });
                // Hover uses elapsed time. Let the real event loop finish it, even on a slow frame.
                void WaitForHover() => Require(SpinWait.SpinUntil(() =>
                {
                    Application.DoEvents();
                    return button.HoverAmount == 1;
                }, 1000), "Button reaches full hover within one second");
                WaitForHover();
                button.DrawToBitmap(image, button.ClientRectangle);
                Require(!FindPixels(image, gold).IsEmpty, "Gold corners appear on mouse hover");
                typeof(PixelButton).GetMethod("OnMouseLeave", flags).Invoke(button, new object[] { EventArgs.Empty });
                button.DrawToBitmap(image, button.ClientRectangle);
                Require(FindPixels(image, gold).IsEmpty, "Gold corners disappear immediately when the mouse leaves");

                button.SelectionAccent = DialogArt.Lilac;
                try
                {
                    button.DrawToBitmap(image, button.ClientRectangle);
                    Rectangle selected = FindPixels(image, DialogArt.Lilac.ToArgb());
                    Require(!selected.IsEmpty, "The selected button shows its persistent corners");
                    typeof(PixelButton).GetMethod("OnMouseEnter", flags).Invoke(button, new object[] { EventArgs.Empty });
                    WaitForHover();
                    button.DrawToBitmap(image, button.ClientRectangle);
                    Require(FindPixels(image, DialogArt.Lilac.ToArgb()) == selected && FindPixels(image, gold).IsEmpty,
                        "Hover keeps the existing selection corners without adding a second frame");
                }
                finally
                {
                    button.SelectionAccent = null;
                    typeof(PixelButton).GetMethod("OnMouseLeave", flags).Invoke(button, new object[] { EventArgs.Empty });
                }
            }
        }

        private static Rectangle FindPixels(Bitmap image, int argb)
        {
            int left = image.Width, right = -1, top = image.Height, bottom = -1;
            for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                if (image.GetPixel(x, y).ToArgb() != argb) continue;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
            return right < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
        }

        private static int Perft(Position position, int depth)
        {
            if (depth == 0) return 1;
            return position.LegalMoves().Sum(move => Perft(position.Apply(move), depth - 1));
        }

        private static void Play(Game game, params string[] moves)
        {
            foreach (string move in moves)
                game.Play(game.Legal.Single(candidate => candidate.From == Square(move.Substring(0, 2))
                    && candidate.To == Square(move.Substring(2))));
        }

        private static int Square(string name) { return name[0] - 'a' + (name[1] - '1') * 8; }

        private static Position Parse(string layout, int side = 1, Castling rights = Castling.None, int ep = -1, int quiet = 0)
        {
            int[] board = new int[64];
            int rank = 7, file = 0;
            foreach (char item in layout)
            {
                if (item == '/') { rank--; file = 0; }
                else if (char.IsDigit(item)) file += item - '0';
                else board[rank * 8 + file++] = " pnbrqk".IndexOf(char.ToLowerInvariant(item)) * (char.IsUpper(item) ? 1 : -1);
            }
            return new Position(board, side, rights, ep, quiet);
        }

        private static void Require(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
        }
    }
}
