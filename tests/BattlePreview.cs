using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using SkiaSharp;

namespace ClassicChess;

internal static class BattlePreview
{
    internal static void Run()
    {
        // Localized thousands separators must render as spaces in the pixel font.
        static byte[] RenderScore(string text)
        {
            using var b = new Bitmap(350,62);
            using (var g = Graphics.FromImage(b))
                BattleArt.Title(g,text,new Rectangle(0,0,350,62),32);
            return b.Pixels.Bytes;
        }
        var expected = RenderScore("19 747,8");
        foreach (var space in new[]{'\u00a0','\u202f'})
            if (!expected.SequenceEqual(RenderScore("19"+space+"747,8")))
                throw new Exception("Score group separator is not a blank");
        foreach (var code in Lang.Codes)
        {
            Lang.Select(code);
            Preview();
        }
        Lang.Select(Lang.Default);
    }

    private static void Preview()
    {
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var storage = new GameSave(Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt"));
        using var window = new ChessWindow(storage);
        window.Show();
        var type = typeof(ChessWindow);
        T Get<T>(string field) => (T)type.GetField(field,hidden).GetValue(window);
        void Call(string method,params object[] args) => type.GetMethod(method,hidden).Invoke(window,args);
        void Capture(string name)
        {
            using var frame = new Bitmap(window.Width,window.Height);
            using (var g = Graphics.FromImage(frame)) window.Render(g);
            using var png = frame.Pixels.Encode(SKEncodedImageFormat.Png,95);
            using var file = File.Create((Lang.Code == Lang.Default ? "" : Lang.Code+"-")+name+".png");
            png.SaveTo(file);
        }
        Call("StartRogueSlot",1,1,RogueAi.Beginner);
        window.Size = new Size(1920,1080);
        Capture("opening-1920");
        var run = Enumerable.Range(1,200).Select(seed => new RogueRun(seed,round:5,inShop:true,previousPoints:6582.875m,
            equipment:new RogueEquipment { Recruits = {Kind.Bishop, Kind.Rook} },
            boardSize:Position.BattleSize,difficulty:5,hero:HeroPath.Defense,heroLevel:1,coins:140))
            .First(r => r.Shop.Stock.Count(o=>r.CanBuy(o))>=4);
        foreach (var o in run.Shop.Stock.ToArray())
        {
            if (!run.CanBuy(o)) continue;
            run.Buy(o,()=>true,o.RequiresChoice ? run.ShopChoices(o).First().Value : -1);
            if (ShopCatalog.Items.Count(run.Has)==4) break;
        }
        if (!run.LeaveShop(()=>true)) throw new Exception("Shop exit failed");
        type.GetField("run",hidden).SetValue(window,run);
        type.GetField("game",hidden).SetValue(window,run.Game);
        Call("OpenGame");
        Call("InspectSquare",-1);
        Capture("royal-battle");
        run.Game.ScoreHistory.Add(new ScoreEntry(1,Kind.Rook,ScoreReason.Capture));
        run.Game.ScoreHistory.Add(new ScoreEntry(1,Kind.Bishop,ScoreReason.Capture));
        Call("OpenGame");
        var tray = Get<RelicTray>("relics");
        var info = Get<PiecePreview>("piecePreview");
        var board = Get<BoardView>("board");
        void Hover(Control c,int x,int y) => Application.PointerInput(window,c.PointToScreen(new Point(x,y)),MouseButtons.None,false,0);
        foreach (int width in new[]{770,1024,1600,1920,2560})
        {
            window.Size = new Size(width,width*9/16);
            Hover(window,0,0);
            Call("InspectSquare",-1);
            if (!info.AccessibleDescription.StartsWith(Lang.Get("Свободный слот"))) throw new Exception("No slot info");
            if (width==1920 || width==770) Capture("royal-idle-"+width);
            if (Get<Label>("total").Text != (Lang.Code=="ru" ? "14 812" : "14,812") || run.TotalPoints!=14811.46875m)
                throw new Exception("Displayed score or stored fractional total changed");
            var move = run.Game.Legal.OrderByDescending(m=>run.Game.Legal.Count(n=>n.From==m.From)).First();
            Call("ClickSquare",move.From);
            string piece = info.AccessibleDescription;
            if (!piece.Contains(Position.Name(move.From,run.BoardSize))) throw new Exception("Piece info");
            var frame = window.BoardFrameBounds;
            if (tray.Top<=board.Bottom || !frame.Contains(board.Bounds) ||
                Math.Abs(frame.Width-board.Width-width*172/1920.0)>15 || frame.Height-board.Height<width*140/1920.0 || (width>=1600 && frame.Height-board.Height>width*152/1920.0+14) ||
                board.Width<window.Width*.45 || board.Width*10!=board.Height*13 ||
                Math.Abs(tray.Height-window.Height*200/1080.0)>2)
                throw new Exception($"Battle layout at {window.Size}: grid {board.Bounds}, frame {frame}, cards {tray.Bounds}");
            Capture("battle-"+width);
            int cardStep=tray.CardHeight*210/274*99/100;
            foreach(int edge in new[]{-1,1})
            {
                Hover(tray,tray.Width/2+edge*5*cardStep/2,tray.Height/2);
                if(tray.Current==null || !info.AccessibleDescription.StartsWith(tray.Current.Label))
                    throw new Exception($"Missing outer card tooltip at {width}");
            }
            Hover(tray,tray.Width/2+tray.Height/5,tray.Height/2);
            if (tray.Current == null || !info.AccessibleDescription.StartsWith(tray.Current.Label)) throw new Exception("Artifact info");
            for (int i=0;i<24;i++) { System.Threading.Thread.Sleep(17); Application.DoEvents(); }
            Capture("card-"+width);
            Hover(Get<Control>("book"),5,5);
            if (!info.AccessibleDescription.StartsWith(Lang.Get("Справочник"))) throw new Exception("Guide info");
            Hover(window,0,0);
            if (info.AccessibleDescription!=piece) throw new Exception("Piece info was not restored");
            Call("ClickSquare",move.From);
        }
        foreach (var size in new[]{new Size(1024,768),new Size(1366,768),new Size(2560,1080)})
        {
            window.Size=size;
            var frame = window.BoardFrameBounds;
            if(!frame.Contains(board.Bounds) || board.Width*10!=board.Height*13 ||
                frame.Width-board.Width>size.Height*172/1080+15 || tray.Width!=frame.Width ||
                frame.Right+frame.Left!=size.Width || tray.Top<=frame.Bottom)
                throw new Exception($"Board or arcana out of alignment at {size}");
            Capture($"battle-{size.Width}x{size.Height}");
        }
        var end = Get<PixelButton>("endRound");
        if (window.Hit(end.PointToScreen(new Point(end.Width/2,end.Height/2))) != end)
            throw new Exception("Round action is blocked");
        bool cancelled = false;
        using var dismiss = new Timer { Interval=25 };
        dismiss.Tick += delegate
        {
            if (Application.OpenForms.Last() is not ActionConfirmationWindow confirmation) return;
            dismiss.Stop();
            confirmation.Controls.OfType<PixelButton>().Single(b=>b.DialogResult==DialogResult.No).PerformClick();
            cancelled = true;
        };
        dismiss.Start();
        end.PerformClick();
        if (!cancelled || run.Game.Finished) throw new Exception("End round cancellation failed");
        var boss = new RogueRun(9,round:9,difficulty:5,boardSize:Position.BattleSize);
        type.GetField("run",hidden).SetValue(window,boss);
        type.GetField("game",hidden).SetValue(window,boss.Game);
        window.Size = new Size(1920,1080);
        Call("OpenGame");
        var brief = Get<BossBrief>("bossBrief");
        if (!brief.Visible || brief.Controls.OfType<WrappedTextPanel>().Single().TabStop)
            throw new Exception("Boss description is clipped or hidden");
        Capture("boss-1920");

        var crown=new RogueRun(15,round:10,difficulty:1,boardSize:Position.BattleSize,
            draftRoute:true,graduatedDifficulty:true,enableCrown:true,hero:HeroPath.Defense,heroLevel:3,
            upgrades:PermanentUpgrade.Heroism | PermanentUpgrade.Resonance);
        if(!crown.ChooseDecree(0,()=>true) || !crown.ReadMarket("market 1 18.0,11.0 27"))
            throw new Exception("Boss preparation");
        type.GetField("run",hidden).SetValue(window,crown);
        type.GetField("game",hidden).SetValue(window,crown.Game);
        window.Size=new Size(1280,720);
        Call("OpenGame");
        if(!crown.Roll(27,()=>true)) throw new Exception("Spark");
        Call("RefreshView");
        if(!Enumerable.Range(0,crown.Game.Position.SquareCount).Any(crown.Game.ActivateHero))
            throw new Exception("Torvin");
        Call("RefreshView");
        var book=Get<PixelButton>("courtBook");
        if(!book.Visible || book.Bounds.IntersectsWith(brief.Bounds) || !Get<ScoreChains>("chains").History().Any())
            throw new Exception("Missing journal or clipped boss");
        type.GetField("chainAt",hidden).SetValue(window,UiMotion.Now-610);
        Capture("crown-chain");
        window.Size=new Size(800,500);
        Capture("crown-compact");
        Console.WriteLine("Battle previews, hover transitions and resignation cancellation passed.");
    }
}
