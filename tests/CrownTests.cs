using System;
using System.IO;
using System.Linq;
using System.Drawing;

namespace ClassicChess;

internal static class CrownTests
{
    private static void Require(bool pass,string message)
    {
        if(!pass) throw new InvalidOperationException("Crown: "+message);
    }

    private static RogueRun New(int seed,int round,HeroPath hero=HeroPath.Support)
    {
        var run=new RogueRun(seed,round,previousMoves:(round-1)*5,wins:round-1,coins:40,
            lastOutcome:round==1?RoundOutcome.None:RoundOutcome.Win,difficulty:1,boardSize:Position.BattleSize,
            draftRoute:true,graduatedDifficulty:true,usesProfileUnlocks:true,forgeRanks:0,
            hero:hero,heroLevel:hero==HeroPath.None?0:3,upgrades:PermanentUpgrade.Heroism,enableCrown:true);
        return run;
    }
    internal static void Motion(bool fork=false)
    {
        var run=New(123,fork?3:1);
        using var panel=new CrownWindow(run,new(820,500),true,id=>run.ChooseDecree(id,()=>true));
        panel.Show();
        var action=panel.Controls.OfType<Panel>().SelectMany(c=>c.Controls.OfType<PixelButton>()).Last();
        var sw=System.Diagnostics.Stopwatch.StartNew();
        Point Center()=>action.PointToScreen(new Point(action.Width/2,action.Height/2));
        int frame=0;
        bool pressed=false;
        while(sw.ElapsedMilliseconds<2650)
        {
            Application.DoEvents();
            if(sw.ElapsedMilliseconds>1100 && !pressed)
                Application.PointerInput(panel,Center(),MouseButtons.None,false,0);
            if(sw.ElapsedMilliseconds>2150 && !pressed)
            {
                Require(panel.Hit(Center())==action,"effects must not block buttons");
                action.PerformClick();
                pressed=true;
            }
            using var bmp=new Bitmap(panel.Width,panel.Height);
            using(var g=Graphics.FromImage(bmp))panel.Render(g);
            using var bytes=bmp.Pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png,95);
            File.WriteAllBytes(Path.Combine(Path.GetTempPath(),$"decree-{frame:D3}.png"),bytes.ToArray());
            System.Threading.Thread.Sleep(Math.Max(0,++frame*50-(int)sw.ElapsedMilliseconds));
        }
        Require(panel.DialogResult==DialogResult.OK && run.PendingDecree==Decree.None,"animated choice committed");
    }

    internal static void Run(bool preview=false)
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt");
        try
        {
            var storage=new GameSave(path);
            RogueRun run=New(123,1);
            void Reload()
            {
                storage.WriteRun(run);
                var copy=storage.LoadRun();
                Require(copy!=null && copy.CrownData==run.CrownData && copy.PendingDecree==run.PendingDecree &&
                    copy.RoundReward==run.RoundReward && copy.RoundPoints==run.RoundPoints && copy.MoveLimit==run.MoveLimit,
                    "replay at "+run.Round+" "+run.PendingDecree);
                run=copy;
            }
            void Pick(int index=0)
            {
                var stage=run.PendingDecree;
                var offers=run.DecreeCards();
                int id=index<0?-1:offers[index].Id;
                string state=run.CrownData;
                int coins=run.Coins;
                Require(!run.ChooseDecree(id,()=>false) && run.CrownData==state && run.Coins==coins,"rollback "+stage);
                Require(run.ChooseDecree(id,()=>true) && run.PendingDecree!=stage,"commit "+stage);
            }
            void Capture(string name,bool book=false)
            {
                if(!preview) return;
                using RoyalDialog panel=book?new CourtJournal(run,new(820,500),[]):new CrownWindow(run,new(820,500),false,_=>true);
                using var frame=new Bitmap(panel.Width,panel.Height);
                using(var g=Graphics.FromImage(frame)) panel.Render(g);
                using var file=frame.Pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png,95);
                File.WriteAllBytes("crown-"+name+".png",file.ToArray());
            }
            Require(run.PendingDecree==Decree.Contract && run.DecreeCards().Length==3,"open");
            Reload();
            Capture("contracts");
            Pick(-1);
            Reload();
            run.Game.Play(run.Game.Legal.First());
            Reload();
            Require(run.PendingDecree==Decree.None,"no duplicate");
            var lines=File.ReadAllLines(path);
            lines[3]="-1";
            File.WriteAllLines(path,lines);
            Require(storage.LoadRun()==null,"invalid state");
            // The previous release has a market row but no royal extension. Adopt it after the ongoing battle.
            run=new RogueRun(15,round:10,previousMoves:45,wins:9,lastOutcome:RoundOutcome.Win,difficulty:1,
                draftRoute:true,graduatedDifficulty:true,boardSize:Position.BattleSize,usesProfileUnlocks:true,forgeRanks:0);
            run.Game.Play(run.Game.Legal.First());
            Reload();
            Require(!run.CrownActive && run.Lord==0,"legacy boss kept");
            run.Game.WinForTesting();
            run.Advance();
            Reload();
            Require(run.PendingDecree==Decree.Contract && run.CrownActive,"next chapter migration");
            for(int i=1;i<=12;i++)
            {
                run=New(i+11,10,(HeroPath)(i%4+1));
                Require(run.Lord==i && run.PendingDecree==Decree.Audience && run.Game.Legal.Count>0,"boss "+i);
                if(i==4) Capture("boss");
                if(i==5) Require(Enumerable.Range(0,run.Game.Position.SquareCount).Any(s=>run.Game.Position[s]==-(int)Kind.DecoyKing),"decoy");
                Pick(); Reload();
                run.Game.WinForTesting();
                run.Advance(i%2==0);
                Require(run.PendingDecree==Decree.Trophy,"reward");
                Reload();
                if(i==1) Capture("relic");
                Pick(i==3?-1:0);
                Reload();
                Require(run.PendingDecree==Decree.Talent && run.DecreeCards().Length==3,"hero");
                if(i==4) Capture("talents");
                Pick();
                Reload();
                if(run.InShop) Require(run.LeaveShop(()=>true),"leave");
                Require(run.PendingDecree==Decree.Contract,"renew");
                Pick(0);
                if(i==1) Capture("journal",true);
                Reload();
            }

            run=New(32,1);
            for(int round=1;round<=51;round++)
            {
                if(run.PendingCouncil) Require(run.LeaveCouncil(()=>true),"long run council");
                if(run.PendingDecree==Decree.Trophy)
                {
                    Require(run.DecreeCards().Length==(round>40?3:1),"relic capacity");
                    Pick();
                    Reload();
                    Require(run.PendingDecree==Decree.Talent,"long run training");
                    Pick();
                    Reload();
                }
                if(run.PendingDecree==Decree.Contract) Pick(-1);
                if(run.PendingDecree==Decree.Fork) Pick();
                if(run.PendingDecree==Decree.Audience) Pick();
                run.Game.WinForTesting();
                run.Advance();
            }
            Require(run.CourtRows(1).Count()==8,"three trophies and four talents");
            run=New(32,1,HeroPath.None);
            Require(run.ReadMarket("market 1 10.0 -"),"one gambit");
            int paid=0;
            for(int round=1;round<=14;round++)
            {
                if(run.PendingCouncil) Require(run.LeaveCouncil(()=>true),"council");
                if(run.PendingDecree==Decree.Contract)
                {
                    if(round==1)
                    {
                        int option=Array.FindIndex(run.DecreeCards(),c=>c.Id is 15 or 16 or 17);
                        Pick(option);
                    }
                    else Pick(-1);
                }
                if(run.PendingDecree==Decree.Fork) Pick();
                if(run.PendingDecree==Decree.Audience) Pick();
                var chain=new ScoreChains();
                chain.Update(run,true);
                decimal start=run.RoundPoints;
                run.Game.WinForTesting();
                var steps=chain.Update(run,false);
                Require(steps.Where(s=>s.Unit=="").Sum(s=>s.Amount)==run.RoundPoints-start,"exact chain");
                Require(chain.Update(run,false).Length==0,"no duplicated chain");
                paid+=run.ContractPay;
                run.Advance();
                if(run.PendingDecree==Decree.Trophy) Pick();
                Reload();
                Require(run.Mastery(10)==(round>=14?5:round>=9?4:round>=5?3:round>=2?2:1),"level "+round);
            }
            Require(paid==16,"paid once");
            Require(run.PendingDecree==Decree.Evolution,"choose path");
            Capture("evolution");
            Pick(1); Reload();
            Require(run.LeaveCouncil(()=>true),"council 15");
            run.Game.WinForTesting();
            Require(run.RoundReward==18,"gold path");
            var taxed=new RogueRun(293,difficulty:3,draftRoute:true,graduatedDifficulty:true,boardSize:Position.BattleSize,
                mutators:RunMutator.WinTax,usesProfileUnlocks:true,forgeRanks:0,enableCrown:true);
            for(int seed=294;taxed.DecreeCards()[1].Id!=22 && seed<330;seed++)
                taxed=new RogueRun(seed,difficulty:3,draftRoute:true,graduatedDifficulty:true,boardSize:Position.BattleSize,
                    mutators:RunMutator.WinTax,usesProfileUnlocks:true,forgeRanks:0,enableCrown:true);
            run=taxed;
            Pick(1);
            run.Game.WinForTesting(); run.Advance();
            run.Game.WinForTesting();
            Require(run.ContractPay==12,"war chest");
            run.Advance();
            Reload();
            Require(run.CourtRows(0).First().Item2.Contains("+2"),"contract tempo");
            run.Game.WinForTesting(); run.Advance();
            Reload();
            Require(!run.CourtRows(0).First().Item2.Contains("+2"),"tempo expires");
            run=New(11,10);
            Pick();
            run.Game.Resign(1);
            run.Advance();
            Require(run.PendingDecree==Decree.Contract,"no trophy on defeat");
        }
        finally { if(File.Exists(path))File.Delete(path); }
    }
}
