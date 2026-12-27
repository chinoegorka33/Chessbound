using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace ClassicChess;

// Optional headless playthroughs. Use the same seeds and decisions for paired comparisons.
internal static class BalanceRuns
{
    private enum Plan { Control, Arcana, Gambits, Dice, Mixed }
    private static bool Accept() => true;

    internal static void Run(bool native)
    {
        var jobs = (from level in Enumerable.Range(1,5)
                    from seed in new[]{ 12, 24, 41, 58, 84, 105, 9, 40, 27, 16, 25, 5 }
                    from plan in Enum.GetValues<Plan>()
                    select (level, seed, plan)).ToArray();
        var rows = new string[jobs.Length];
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
        {
            var (level, seed, plan) = jobs[i];
            rows[i] = Play(level, seed, plan, native);
        });
        File.WriteAllText(native ? "native.tsv" : "balance.tsv",
            "Level\tSeed\tPlan\tArmy\tRound\tOutcome\tTurns\tLimit\tPoints\tReward\tWallet\tLives\tOffers\tBought\tUsed\tCaptures\tLosses\tFirst\tSecond\tThird\tKnight\tKing\tPromotion\tTypes\tChecks\tQueen\tBonus\n" +
            string.Concat(rows));
    }

    private static string Play(int level, int seed, Plan plan, bool native)
    {
        bool advanced = seed is 9 or 40 or 27 or 16 or 25 or 5;
        var upgrades = advanced ? PermanentUpgrade.Purse | PermanentUpgrade.ArmyLimit | PermanentUpgrade.Visit |
            PermanentUpgrade.QueenDraft | PermanentUpgrade.Coin | PermanentUpgrade.ShopRoll | PermanentUpgrade.Move |
            PermanentUpgrade.TravelDiscount | PermanentUpgrade.CommonStrategy | PermanentUpgrade.Forge : 0;
        var run = new RogueRun(seed, difficulty:level, opponent:RogueAi.Beginner, upgrades:upgrades, coins:advanced?8:0,
            boardSize:Position.BattleSize, usesProfileUnlocks:true, forgeRanks:0,
            draftRoute:true, graduatedDifficulty:true);
        string army = string.Concat(run.Draft.Pieces.Select(k => " PNBRQ"[(int)k]));
        var rows = new System.Text.StringBuilder();
        while (true)
        {
            var offers = new List<string>();
            var paid = new List<string>();
            if (run.PendingStrategy && !run.ChooseStrategy(run.StrategyOffers[0],Accept))
                throw new InvalidOperationException("Strategy failed");
            if (run.PendingCouncil) run.LeaveCouncil(Accept);
            if (run.InShop)
            {
                for (int attempt=0;attempt<3;attempt++)
                {
                    Buy(run, plan, offers, paid);
                    if (paid.Count>0 || attempt==2 || run.Coins<10 || !run.RefreshShop(Accept)) break;
                }
                if (!run.LeaveShop(Accept)) throw new InvalidOperationException("Checkout failed");
            }
            if (run.PendingForge && !run.LeaveForge(Accept)) throw new InvalidOperationException("Forge failed");
            var game = run.Game;
            var rng = new Random(seed*7919 + run.Round);
            while (run.Outcome == RoundOutcome.None)
            {
                if(game.DuckTurn!=0)
                {
                    if(!game.TryDuckAction(-1,-1)) throw new InvalidOperationException("Duck action failed");
                    continue;
                }
                if (game.Moves.Count>400 || game.Legal.Count==0) throw new InvalidOperationException("Battle stalled");
                if (game.Position.Side<0)
                {
                    // The native AI uses Random.Shared. Paired mode uses a seeded, fallible opponent.
                    game.Play(native ? ChessAi.ChooseRogue(game.Position,run.Opponent,default) :
                        rng.Next(100)<80 ? game.Legal[rng.Next(game.Legal.Count)] :
                        game.Legal.MaxBy(m=>Game.PiecePoints(game.Position.CapturedKind(m))*10+rng.Next(10)));
                }
                else
                {
                    var move=Choose(game,rng);
                    if (run.MayRoll && run.Bag.Count>0)
                    {
                        var p=game.Position;
                        var hit=p.CapturedKind(move);
                        bool mate=p.Apply(move).InCheck(-1) && p.Apply(move).LegalMoves().Count==0;
                        foreach(int id in run.Bag.OrderByDescending(id=>id is 20 or 21 && mate ? 2 : 1))
                        {
                            bool useful=id switch
                            {
                                16=>hit!=Kind.None, 17=>mate || run.Remaining<4,
                                18=>hit!=Kind.None && p[move.From]==2, 20 or 21=>mate,
                                22=>run.Remaining<6 || mate, 24=>hit==Kind.Queen, _=>true
                            };
                            if (!useful || !run.Roll(id,Accept)) continue;
                            if (!game.Legal.Contains(move)) move=Choose(game,rng);
                            break;
                        }
                    }
                    game.Play(move);
                }
            }
            var log=new RogueBattleLog(game);
            var takes=Enumerable.Range(0,game.Moves.Count).Where(i=>game.BeforeMoves[i].Side==1 && game.CapturingMoves[i]).ToArray();
            int Hit(int index)=>index<log.Captures.Length ? log.Captures[index].Turn : 0;
            string bonus=string.Join(",",run.RoundScores().Where(s=>s.ShopLabel!=null).Select(s=>s.ShopLabel+"="+s.Points.ToString(CultureInfo.InvariantCulture)));
            rows.AppendLine(string.Join("\t",level,seed,plan,army,run.Round,run.Outcome,run.Played,run.MoveLimit,
                run.RoundPoints.ToString(CultureInfo.InvariantCulture),run.RoundReward,run.TotalCoins,run.Lives,
                string.Join(",",offers),string.Join(",",paid),string.Join(",",run.UsedDice.Select(d=>d.Id)),
                takes.Length,log.Losses.Length,Hit(0),Hit(1),Hit(2),takes.Count(i=>game.MovedKinds[i]==Kind.Knight),
                takes.Count(i=>game.MovedKinds[i]==Kind.King),game.Moves.Where((m,i)=>game.BeforeMoves[i].Side==1 && m.Promotion!=Kind.None).Count(),
                takes.Select(i=>game.MovedKinds[i]).Distinct().Count(),game.BeforeMoves.Count(p=>p.Side<0 && p.InCheck(-1))+(game.Checkmate && game.Position.Side<0?1:0),
                log.Captures.Count(x=>x.Captured==Kind.Queen),bonus));
            if (run.Finished || run.Round>=15) return rows.ToString();
            bool shop=plan!=Plan.Control && run.CanVisitShop && (run.TotalCoins>=run.VisitPrice+20 ||
                run.Lives==1 && run.TotalCoins>=run.VisitPrice+4 || run.Round%10==9);
            run.Advance(shop);
        }
    }

    private static void Buy(RogueRun run,Plan plan,List<string> offers,List<string> paid)
    {
        foreach (var o in run.Shop.Stock) offers.Add(o.Item+"."+(int)o.Rarity);
        foreach (bool dice in new[]{false,true})
            foreach(var w in run.Shelf(dice)) offers.Add((dice?"D":"G")+w.Id);
        if (plan is Plan.Arcana or Plan.Mixed)
        {
            foreach (var o in run.Shop.Stock.OrderBy(o=>o.Item switch
                { ShopItem.Rest=>0,ShopItem.Recruit=>1,ShopItem.Reinforce=>2,ShopItem.Sprint=>3,ShopItem.Dividend=>5,_=>4 }))
            {
                if (!run.CanBuy(o)) continue;
                int choice=o.RequiresChoice ? run.ShopChoices(o).MaxBy(c=>c.Icon==Kind.King ? 0 : Game.PiecePoints(c.Icon)).Value : -1;
                if (run.Buy(o,Accept,choice)) paid.Add(o.Item+"."+(int)o.Rarity+"="+o.Price);
                if (plan==Plan.Mixed) break;
            }
        }
        if (plan is Plan.Gambits or Plan.Mixed)
        {
            foreach (var w in run.Shelf(false).OrderBy(w=>w.Id==5?0:1))
            {
                if (!run.GambitReady(w.Id) && w.Id is not (7 or 8 or 9 or 15)) continue;
                if (w.Id==15 && plan!=Plan.Mixed || w.Id==7 && !run.Draft.Pieces.Contains(Kind.Pawn)) continue;
                int term=w.Id==11 ? 1 : run.Coins>=run.WarePrice(w,false,0) ? 0 :
                    run.Coins>=run.WarePrice(w,false,3) ? 3 : 1;
                if (run.Purchase(w,false,term,Accept)) paid.Add("G"+w.Id+"."+term+"="+run.WarePrice(w,false,term));
                if (plan==Plan.Mixed && paid.Any(s=>s.StartsWith("G"))) break;
            }
        }
        if (plan is Plan.Dice or Plan.Mixed)
        {
            foreach (var w in run.Shelf(true).OrderBy(w=>w.Id is 16 or 21 or 24 ? 0 : w.Id>=10 ? 1 : 2))
            {
                if (w.Id is 7 or 9 or 23 || w.Id==8 && run.BossWins==0 || w.Id==18 && !run.Draft.Pieces.Contains(Kind.Knight)) continue;
                if (run.Purchase(w,true,1,Accept)) paid.Add("D"+w.Id+"="+run.WarePrice(w,true,1));
            }
        }
    }

    internal static Move Choose(Game game,Random random)
    {
        var p=game.Position;
        int king=p.KingSquare(-1);
        int Distance(int sq)=>Math.Max(Math.Abs(sq%p.Size-king%p.Size),Math.Abs(sq/p.Size-king/p.Size));
        return game.Legal.MaxBy(move=>
        {
            var next=p.Apply(move);
            var replies=next.LegalMoves();
            bool check=next.InCheck(-1);
            if (replies.Count==0) return check ? 100000 : -100000;
            int danger=next.Side>0 ? 0 : replies.Max(m=>Game.PiecePoints(next.CapturedKind(m)));
            int progress=p[move.From]==1 ? move.To/p.Size*3 : 0;
            int approach=(Distance(move.From)-Distance(move.To))*(p[move.From]==6 ? 6 : 2);
            int repeat=game.Moves.TakeLast(10).Count(m=>m.From==move.From && m.To==move.To);
            return Game.PiecePoints(p.CapturedKind(move))+Game.PiecePoints(move.Promotion)-danger+
                progress+approach+random.Next(10)-repeat*35+(check?24:0)-replies.Count(m=>next[m.From]==-6)*7;
        });
    }
}
