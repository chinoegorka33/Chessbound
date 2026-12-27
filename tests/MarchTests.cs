using System;
using System.IO;
using System.Linq;
using System.Drawing;

namespace ClassicChess;

internal static class MarchTests
{
    private static void Check(bool success,string text)
    {
        if(!success) throw new InvalidOperationException("March: "+text);
    }
    private static RogueRun New(int round,int seed=123,bool shop=false) =>
        new(seed,round,previousMoves:(round-1)*5,wins:round-1,coins:100,
            lastOutcome:RoundOutcome.Win,difficulty:1,boardSize:Position.BattleSize,
            draftRoute:true,graduatedDifficulty:true,usesProfileUnlocks:true,forgeRanks:0,
            enableCrown:true,inShop:shop,shopVisits:shop?1:0);

    private static void Tactics()
    {
        static int[] Detect(Kind type,int from,int to,int target,Kind victim,bool fog=false,bool mate=false)
        {
            int[] map=new int[64];
            map[0]=(int)Kind.King;
            map[60]=-(int)Kind.King;
            map[from]=(int)type;
            map[target]=-(int)victim;
            if(type==Kind.Bishop) map[4]=(int)Kind.Rook;
            var p=new Position(map,1,Castling.None,-1,0);
            var move=new Move(from,to);
            return TacticalSchool.Recognize(p,move,p.Apply(move),fog,mate).ToArray();
        }
        Check(Detect(Kind.Knight,26,43,58,Kind.Queen).SequenceEqual([1]),"royal fork");
        Check(Detect(Kind.Knight,26,43,58,Kind.Bishop).SequenceEqual([0]),"fork");
        Check(!Detect(Kind.Knight,26,43,58,Kind.Queen,true).Any(),"hidden targets");
        Check(Detect(Kind.Bishop,12,33,58,Kind.None).SequenceEqual([4]),"double check");
        Check(Detect(Kind.Bishop,12,19,58,Kind.None).SequenceEqual([3]),"discovery");
        Check(Detect(Kind.Rook,8,12,44,Kind.Knight).SequenceEqual([2]),"pin");
    }
    internal static void Run(bool preview=false)
    {
        Tactics();
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt");
        try
        {
            var storage=new GameSave(path);
            RogueRun run=New(3);
            void Reload()
            {
                storage.WriteRun(run);
                var copy=storage.LoadRun();
                Check(copy!=null && copy.MarchData==run.MarchData && copy.PendingDecree==run.PendingDecree &&
                    copy.RoundReward==run.RoundReward && copy.RoundPoints==run.RoundPoints && copy.MoveLimit==run.MoveLimit &&
                    copy.Coins==run.Coins && copy.ReservePly==run.ReservePly && copy.ReserveSquare==run.ReserveSquare &&
                    copy.MarketData==run.MarketData && copy.Feats.SequenceEqual(run.Feats),
                    "replay at "+run.Round+" "+run.PendingDecree+" "+run.MarchData);
                run=copy;
            }
            void Capture(string name,RoyalDialog dialog)
            {
                using var panel=dialog;
                using var frame=new Bitmap(panel.Width,panel.Height);
                using(var g=Graphics.FromImage(frame)) panel.Render(g);
                using var file=frame.Pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png,95);
                File.WriteAllBytes("march-"+name+".png",file.ToArray());
            }
            Check(run.PendingDecree==Decree.Fork && run.DecreeCards().Length==3,"initial fork");
            Reload();
            if(preview) Capture("fork",new CrownWindow(run,new(820,500),false,_=>true));
            Check(!run.ChooseDecree(3,()=>false) && run.Road==0,"rollback road");
            int limit=run.MoveLimit;
            Check(run.ChooseDecree(3,()=>true) && run.MoveLimit==limit-6,"fortress");
            Reload();
            run.Game.WinForTesting();
            int reward=run.RoundReward;
            run.Advance();
            Check(run.Road==0 && run.PendingDecree==Decree.Lesson,"lesson");
            Reload();
            if(preview) Capture("lesson",new CrownWindow(run,new(820,500),false,_=>true));
            int book=run.DecreeCards().First().Id,points=run.TechniqueScore(book);
            Check(!run.ChooseDecree(book,()=>false) && run.BookRank(book)==1,"book rollback");
            Check(run.ChooseDecree(book,()=>true) && run.BookRank(book)==2 &&
                run.TechniqueScore(book)==points+points/2,"book");
            Reload();
            run=New(3);
            Check(run.ChooseDecree(1,()=>true) && run.MoveLimit==limit+2,"road");
            run.Game.WinForTesting();
            Check(reward==run.RoundReward+10,"fortress payout");

            run=New(2);
            Reload();
            string[] old=File.ReadAllLines(path);
            old[0]=old[0].Replace("+march1","");
            File.WriteAllLines(path,old.Where(l=>l!=run.MarchData));
            var previous=storage.LoadRun();
            Check(previous!=null && !previous.OnMarch && previous.CrownActive,"older release");
            previous.Game.WinForTesting();
            previous.Advance();
            Check(previous.PendingDecree==Decree.Fork,"adoption");
            var step=run.Game.Legal.First(m=>run.Game.InitialPosition.Landing(m)==m.To &&
                run.Game.InitialPosition.ObstacleAt(m.To)==Obstacle.None);
            int sq=step.To,near=sq%run.BoardSize==0?sq+1:sq-1;
            Check(run.Plant(Standard.Time,sq,()=>true) && run.Coins==100,"free banner");
            Check(!run.Plant(Standard.Time,sq,()=>false) && run.Flag(Standard.Time).Level==1 && run.Coins==100,"rollback upgrade");
            Check(run.Plant(Standard.Time,sq,()=>true) && run.Plant(Standard.Time,sq,()=>true) &&
                !run.Plant(Standard.Time,sq,()=>true) && run.Coins==68,"max level");
            Check(run.Plant(Standard.Magic,near,()=>true) && run.Linked(1) && run.Coins==60,"adjacency");
            Check(!run.Plant(Standard.War,near+run.BoardSize,()=>true),"capacity");
            Reload();
            limit=run.MoveLimit;
            run.Game.Play(step);
            Check(run.MoveLimit==limit+3 && !run.MayPlant && run.FlagTrigger(Standard.Time)==0,"extra moves");
            Reload();
            var invalid=File.ReadAllLines(path);
            invalid[Array.IndexOf(invalid,run.MarchData)]+=",0,0,1";
            File.WriteAllLines(path,invalid);
            Check(storage.LoadRun()==null,"excess banners");
            if(preview)
            {
                run=New(2);
                run.Plant(Standard.Time,58,()=>true);
                run.Plant(Standard.Magic,59,()=>true);
                Capture("banners",new StandardsWindow(run,new(1020,640),()=>true));
            }
            bool rallied=false;
            for(int seed=1;seed<=30 && !rallied;seed++)
            {
                run=New(2,seed);
                Check(run.Plant(Standard.Command,0,()=>true),"home banner");
                Check(!run.Rally(0,()=>true),"no reserve before a loss");
                var rng=new Random(seed);
                for(int ply=0;ply<20 && run.Outcome==RoundOutcome.None;ply++)
                {
                    if(run.CanRally(0))
                    {
                        Check(!run.Rally(0,()=>false) && run.Game.Position[0]==0 && run.ReservePly<0,"rally rollback");
                        Check(run.Rally(0,()=>true) && !run.CanRally(0),"once per battle");
                        Reload();
                        Check(run.Game.Position[0]==(int)Kind.Pawn && !run.CanRally(0),"rally replay");
                        run.Game.Play(run.Game.Legal.First());
                        Reload();
                        run.Game.WinForTesting();
                        run.Advance();
                        Check(run.ReservePly<0,"reserve reset");
                        rallied=true;
                        break;
                    }
                    var p=run.Game.Position;
                    if(run.Game.DuckTurn!=0) break;
                    var moves=run.Game.Legal.OrderByDescending(m=>p.Side<0 && p.IsCapture(m)).ThenBy(_=>rng.Next());
                    run.Game.Play(moves.First());
                }
            }
            Check(rallied,"reserve tested");
            run=New(7);
            Check(run.ChooseDecree(2,()=>true),"school");
            run.Game.Resign(1);
            run.Advance();
            Check(run.PendingDecree!=Decree.Lesson && run.Road==0,"no book on loss");
            for(int seed=1;seed<=12;seed++)
            {
                run=New(2,seed,true);
                var shelf=run.Shelf(false);
                var prints=shelf.Select((w,i)=>run.PrintFor(w.Id,i)).ToArray();
                Check(prints.Count(e=>e>=Edition.Blood)==1 && prints.Count(e=>e>Edition.Plain && e<Edition.Blood)==1,"shop variants");
                if(preview && seed==2)
                {
                    var shop=new BazaarWindow(run,new(1100,680),0,()=>true,()=>{});
                    var selected=shelf[Array.FindIndex(prints,e=>e>=Edition.Blood)];
                    shop.Controls.OfType<PixelButton>().Single(b=>b.Text==selected.Name).PerformClick();
                    Capture("gambits",shop);
                }
                for(int i=0;i<4;i++)
                {
                    int price=run.WarePrice(shelf[i],false,1),coins=run.Coins;
                    Check(!run.Purchase(shelf[i],false,1,()=>false) && run.Coins==coins &&
                        run.PrintFor(shelf[i].Id)==Edition.Plain,"rollback offer");
                    Check(run.Purchase(shelf[i],false,1,()=>true) && run.Coins==coins-price &&
                        run.PrintFor(shelf[i].Id)==prints[i],"purchase");
                }
                Check(run.LeaveShop(()=>true),"leave");
                Reload();
                run.Game.WinForTesting();
                run.Advance();
                Check(shelf.All(w=>run.PrintFor(w.Id)==Edition.Plain),"expired");
                Reload();
            }
        }
        finally { File.Delete(path); }
    }
}
