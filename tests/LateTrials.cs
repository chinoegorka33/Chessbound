using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Threading.Tasks;
using System.Text;

namespace ClassicChess;

// Opt-in simulation. Prepared mid-run positions isolate late battles from opening luck.
internal static class LateTrials
{
    internal static void Run(bool native, bool extras, bool targeted)
    {
        // Find legal opening drafts for a separate, deliberately enriched strategy sample.
        int[] seeds=targeted
            ? Enumerable.Range(37,4).Select(id=>Enumerable.Range(150,4000)
                .First(s=>RogueStrategy.Draft(s,0,[])[0].Id==id)).ToArray()
            : [12,41,58,84,95,106];
        var jobs=(from seed in seeds
            from level in new[]{3,4,5}
            from hero in Enum.GetValues<HeroPath>().Skip(1)
            from plan in (targeted ? new[]{0,4,5} : Enumerable.Range(0, extras ? 6 : 5))
            select (seed,level,hero,plan)).ToArray();
        var rows=new string[jobs.Length];
        Parallel.For(0,jobs.Length,new ParallelOptions { MaxDegreeOfParallelism=6 },i=>
        {
            var (seed,level,hero,plan)=jobs[i];
            rows[i]=Play(seed,level,hero,plan,native);
        });
        File.WriteAllText((targeted?"targeted":"late")+(native?"-native":"")+".tsv",
            "Seed\tLevel\tHero\tPlan\tRound\tOutcome\tTurns\tLimit\tPoints\tReward\tBank\tLives\tPower\tKingTakes\tTakes\tLost\tDice\tArcana\tGambits\tStrategy\tHeroBonus\tItems\tRules\tChecks\tDrumRefund\tSavings\tRoster\n"+string.Concat(rows));
    }

    private static bool Accept()=>true;
    private static string Play(int seed,int level,HeroPath hero,int plan,bool native)
    {
        int start=seed is 12 or 41 or 95 ? 16 : 26;
        int bosses=start/10;
        var reserve=Enumerable.Range(1,bosses).Select(i=>RogueDifficulty.RollReserve(level,seed,i,Array.Empty<Kind>())).ToArray();
        // Use both pawn-heavy and officer-heavy council rosters.
        bool queen=seed is 12 or 58;
        string army=seed==95 ? "122345" : seed==106 ? "123344" : queen ? "111245" : "1112344";
        var upgrades=(PermanentUpgrade)Progression.UpgradeMask;
        var chosen=new RogueStrategy[3];
        for(int i=0;i<bosses;i++) chosen[i]=RogueStrategy.Draft(seed,i,chosen)[0];
        var run=new RogueRun(seed, round:start, wins:start-1, previousMoves:(start-1)*23, previousBossMoves:bosses*27,
            coins:115, lives:3, upgrades:upgrades, hero:hero,heroLevel:3, lastOutcome:RoundOutcome.Win,
            difficulty:level, opponent:RogueAi.Beginner,reserves:reserve, bossWins:bosses, boardSize:Position.BattleSize,
            selectedStrategies:chosen,usesProfileUnlocks:true,forgeRanks:58, draftRoute:true,graduatedDifficulty:true,
            councilData:"0:20:0:0:"+army+":0:3:-",forgeData:bosses==1?"0;200,4,0,0":"0;200,4,0,0;100,1,0,0",
            inShop:plan!=0,shopVisits:plan==0?0:1);
        var log=new StringBuilder();
        while(true)
        {
            if(run.PendingCouncil && !run.LeaveCouncil(Accept)) throw new Exception("council");
            if(run.PendingStrategy && !run.ChooseStrategy(run.StrategyOffers[0],Accept)) throw new Exception("strategy");
            if(run.InShop)
            {
                Purchase(run,plan);
                if(!run.LeaveShop(Accept)) throw new Exception("shop");
            }
            if(run.PendingForge && !run.LeaveForge(Accept)) throw new Exception("forge");
            var g=run.Game;
            var rng=new Random(seed*7919+run.Round);
            while(run.Outcome==RoundOutcome.None)
            {
                if(g.Moves.Count>360) throw new Exception("stalled");
                if(g.DuckTurn!=0) { g.TryDuckAction(-1,-1); continue; }
                if(g.Legal.Count==0)
                {
                    if(g.SkipBonus()) continue;
                    if(!Enumerable.Range(0,g.Position.SquareCount).Any(g.ActivateHero)) throw new Exception("no actions");
                }
                var p=g.Position;
                if(p.Side<0)
                {
                    g.Play(native?ChessAi.ChooseRogue(p,run.Opponent,default):
                        rng.Next(100)<80?g.Legal[rng.Next(g.Legal.Count)]:
                        g.Legal.MaxBy(m=>Game.PiecePoints(p.CapturedKind(m))*10+rng.Next(10)));
                    continue;
                }
                if(run.MayRoll)
                    foreach(int id in run.Bag.ToArray())
                    {
                        if(id==24&&!g.Legal.Any(m=>p.CapturedKind(m)==Kind.Queen))continue;
                        if(run.Roll(id,Accept))break;
                    }
                p=g.Position;
                var move=BalanceRuns.Choose(g,rng);
                if(p.HeroReady && !p.QuietStep)
                {
                    if(hero==HeroPath.Attack)
                    {
                        var strike=g.Legal.Where(m=>m.Special==Special.HeroAttack).ToArray();
                        if(strike.Length>0) move=strike.MaxBy(m=>Game.PiecePoints(p.CapturedKind(m)));
                    }
                    else if(hero==HeroPath.Marshal)
                    {
                        int target=Enumerable.Range(0,p.SquareCount).Where(g.CanTargetHero)
                            .OrderByDescending(i=>p.ActivateHero(i).LegalMoves().Max(m=>Game.PiecePoints(p.CapturedKind(m))))
                            .FirstOrDefault(-1);
                        if(target>=0 && (g.WhiteTurns>=3 || p.ActivateHero(target).LegalMoves().Any(p.IsCapture)))
                            g.ActivateHero(target);
                    }
                    else if(g.CanTargetHero(move.From) && (p.IsCapture(move) || g.WhiteTurns>=2))
                        g.ActivateHero(move.From);
                    if(p!=g.Position && !g.Legal.Contains(move))move=BalanceRuns.Choose(g,rng);
                }
                g.Play(move);
            }
            var events=new RogueBattleLog(g);
            var bonus=run.RoundScores().Where(x=>x.ShopLabel!=null).ToArray();
            var active=g.HeroActionPly>=0 || g.Moves.Any(m=>m.Special==Special.HeroAttack);
            var checks=Enumerable.Range(0,g.Moves.Count)
                .Where(i=>g.BeforeMoves[i].Side==1 && (i+1==g.Moves.Count?g.Position:g.BeforeMoves[i+1]).InCheck(-1)).ToArray();
            int drum=run.UsedDice.Where(d=>d.Id==25).Sum(d=>Math.Min(3,checks.Count(i=>i>=d.Ply)));
            log.AppendLine(string.Join("\t",seed,level,hero,plan,run.Round,run.Outcome,run.Played,run.MoveLimit,
                run.RoundPoints.ToString(CultureInfo.InvariantCulture),run.RoundReward,run.TotalCoins,run.Lives,active?1:0,
                events.Captures.Count(x=>x.Figure==g.InitialPosition.KingSquare(1)),events.Captures.Length,events.Losses.Length,
                string.Join(",",run.UsedDice.Select(d=>d.Id)),(int)run.Purchased,string.Join(",",run.Gambits.Keys),
                string.Join(",",run.Strategies.Select(c=>c.Id)),bonus.Where(x=>x.ShopLabel==Heroism.Ability(hero)).Sum(x=>x.Points),
                string.Join(",",bonus.Select(x=>x.ShopLabel+"="+x.Points.ToString(CultureInfo.InvariantCulture))),string.Join(",",run.RolledChallenges.Select(r=>r.Id)),checks.Length,drum,run.SavingsIncome,army));
            if(run.Finished || run.Round>=start+6) return log.ToString();
            run.Advance(plan!=0 && run.CanVisitShop && run.TotalCoins>run.VisitPrice+12 &&
                (run.Round%10==9 || run.Round%10==7 || run.IsBoss || run.Lives==1));
        }
    }

    private static void Purchase(RogueRun run,int plan)
    {
        for(int turn=0;turn<3;turn++)
        {
            int before=run.Coins;
            if(plan is 1 or 4 or 5)
                foreach(var o in run.Shop.Stock.OrderByDescending(o=>(int)o.Item>=4096?2:o.Item==ShopItem.Rest?1:0))
                {
                    if(plan==5 && (int)o.Item<4096 || o.Item is ShopItem.Dividend or ShopItem.DoubleStake ||
                        !run.CanBuy(o)) continue;
                    run.Buy(o,Accept,o.RequiresChoice?run.ShopChoices(o).MaxBy(c=>c.Icon==Kind.King?0:Game.PiecePoints(c.Icon)).Value:-1);
                    if(plan==4)break;
                }
            if(plan is 2 or 4 or 5)
                foreach(var w in run.Shelf(false).OrderByDescending(w=>w.Id>16))
                {
                    if(plan==5 && w.Id<=16 || w.Id<=16 && !run.GambitReady(w.Id) && w.Id is not (7 or 8 or 9 or 15)) continue;
                    if(run.Purchase(w,false,3,Accept) && plan==4)break;
                }
            if(plan is 3 or 4 or 5)
                foreach(var w in run.Shelf(true).OrderByDescending(w=>w.Id>24))
                    if((plan!=5 || w.Id>24) && w.Id is not (1 or 3 or 7 or 8 or 9))run.Purchase(w,true,1,Accept);
            if(run.Coins<before || turn==2 || !run.RefreshShop(Accept))break;
        }
    }
}
