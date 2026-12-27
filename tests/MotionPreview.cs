using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using SkiaSharp;

namespace ClassicChess;

internal static class MotionPreview
{
    private static byte[] Frame(Control view)
    {
        using var bitmap = new Bitmap(view.Width,view.Height);
        using (var g = Graphics.FromImage(bitmap)) view.Render(g);
        using var png = bitmap.Pixels.Encode(SKEncodedImageFormat.Png,95);
        return png.ToArray();
    }

    internal static void Run(bool record)
    {
        var folder = Directory.CreateTempSubdirectory("chessbound-motion-");
        try { Preview(new GameSave(Path.Combine(folder.FullName,"test.txt")),record); }
        finally { folder.Delete(true); }
    }

    private static void Preview(GameSave save, bool record)
    {
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var fixture = Enumerable.Range(1,150)
            .Select(i => new RogueRun(i,round:5,inShop:true,coins:180,difficulty:5,lives:2))
            .First(r => r.Shop.Stock.Count()==6 && r.Shop.Stock.Any(o=>o.Item==ShopItem.Rest && r.CanBuy(o)));
        save.ForSlot(1).WriteRun(fixture);
        using var window = new ChessWindow(save);
        window.Show();
        window.Size = new(1080,640);
        void Call(string method,params object[] args) => typeof(ChessWindow).GetMethod(method,hidden).Invoke(window,args);
        T Field<T>(string name) => (T)typeof(ChessWindow).GetField(name,hidden).GetValue(window);
        void Hover(Form parent,Control target)
        {
            var p = target.PointToScreen(new(target.Width/2,target.Height/2));
            if (parent.Hit(p) != target) throw new Exception("Animation obscured " + target.Text);
            Application.PointerInput(parent,p,MouseButtons.None,false,0);
        }
        void Sample(Control view,string name,int duration)
        {
            var sw = Stopwatch.StartNew();
            int i = 0;
            do
            {
                Application.DoEvents();
                long ms = sw.ElapsedMilliseconds;
                var png = Frame(view);
                if (record) File.WriteAllBytes($"{name}-{ms:D5}.png",png);
                int wait = (++i * (record ? 40 : 110)) - (int)sw.ElapsedMilliseconds;
                if (wait>0) Thread.Sleep(wait);
            } while (sw.ElapsedMilliseconds < duration);
        }
        void Still(Control view)
        {
            Application.DoEvents();
            var first = Frame(view);
            Thread.Sleep(125);
            Application.DoEvents();
            if (!first.SequenceEqual(Frame(view))) throw new Exception("Moving with animation disabled: "+view.GetType().Name);
        }
        var menu = Field<MenuView>("menu");
        if (record)
        {
            Sample(menu,"01-menu",750);
            Hover(window,menu.Controls.OfType<PixelButton>().Single(c=>c.Text==Lang.Get("Рогалик")));
            Sample(menu,"02-hover",680);
        }
        Call("OpenSlot",0,null,0,AiLevel.None);
        var run = Field<RogueRun>("run");
        var shop = Field<RogueShopView>("shopView");
        var rest = run.Shop.Stock.Single(o=>o.Item==ShopItem.Rest);
        PixelButton Card(ShopOffer offer) => shop.Controls.OfType<PixelButton>().Single(c=>
            c.Visible && c.AccessibleName?.StartsWith(offer.Name+" · ")==true);
        if (record) Sample(shop,"03-deal",810);
        Card(rest).PerformClick();
        Hover(window,shop.BuyButton);
        if (record) Sample(shop,"04-choice",400);
        int coins = run.Coins;
        shop.BuyButton.PerformClick();
        shop.BuyButton.PerformClick();
        if (!run.Has(rest.Item) || coins-run.Coins != rest.Price) throw new Exception("Duplicate or missed purchase");
        var tray = shop.Controls.OfType<RelicTray>().Single();
        if (!tray.ClientRectangle.Contains(tray.Landing)) throw new Exception("Offscreen landing");
        Sample(shop,"05-purchase",1160);
        window.Size = new(770,590);
        if (!tray.ClientRectangle.Contains(tray.Landing)) throw new Exception("Offscreen landing on resize");
        window.Size = new(1080,640);
        using (var forge = new ForgeWindow(run,window.Size,_=>false))
        {
            forge.Show(window);
            PixelButton Action(string key) => forge.Controls.OfType<PixelButton>().Single(c=>c.Text==Lang.Get(key));
            var second = forge.Controls.OfType<Button>().Last(c=>c.GetType()==typeof(Button));
            Hover(forge,second);
            second.PerformClick();
            if (record) Sample(forge,"06-choose",490);
            foreach (var tab in new[] { "До", "После" })
            {
                Hover(forge,Action(tab));
                Action(tab).PerformClick();
                if (forge.Controls.OfType<ArmyPicker.FloatingPiece>().Any(f => f.Temper != null))
                    throw new Exception("Preview modified the roster");
            }
            var apply = Action("Закалить");
            Hover(forge,apply);
            apply.PerformClick();
            Sample(forge,"07-temper",1430);
            Action("Отменить закалку").PerformClick();
            if (!apply.Enabled) throw new Exception("Blocked after undo");
            apply.PerformClick();
            var roster = forge.Controls.OfType<ArmyPicker.FloatingPiece>().Where(f=>f.Visible).ToArray();
            roster.First(f=>f.Temper == null).PerformClick();
            if (apply.Enabled || roster.Count(f=>f.Temper != null) != 1)
                throw new Exception("Free visit allowed a second temper without a perk");
            Action("Отменить закалку").PerformClick();
            if (record) Sample(forge,"08-undo",540);
            if (roster.Any(f=>f.Temper != null) || run.Coins != coins-rest.Price)
                throw new Exception("Undo changed the army or coins");
            forge.Close();
        }
        Application.PointerInput(window,new(-1,-1),MouseButtons.None,false,0);
        Field<ViewOptions>("options").Graphics = GraphicEffects.None;
        Call("ApplyOptions");
        if (shop.EffectsLayer.Ambient || shop.EffectsLayer.Play(500) >= 0) throw new Exception("Motion was not disabled");
        Still(shop);
        using (var forge = new ForgeWindow(run,window.Size,_=>false))
        {
            forge.Show(window);
            forge.Controls.OfType<PixelButton>().Single(c=>c.Text==Lang.Get("Закалить")).PerformClick();
            Still(forge);
            forge.Close();
        }
        Field<ViewOptions>("options").Graphics = GraphicEffects.All;
        Call("ApplyOptions");
        if (!run.LeaveShop(()=>true)) throw new Exception("Cannot return to battle");
        typeof(ChessWindow).GetField("game",hidden).SetValue(window,run.Game);
        Call("OpenGame");
        if (shop.EffectsLayer.Ambient || !Field<MotionLayer>("battleMotion").Ambient)
            throw new Exception("Wrong scene is animated");
        if (record) Sample(window,"09-battle",860);
        var move = run.Game.Legal.OrderByDescending(m=>run.Game.Position.IsCapture(m)).First();
        Call("ClickSquare",move.From);
        if (record) Sample(window,"10-piece",440);
        Call("ClickSquare",move.To);
        Sample(window,"11-move",780);
        if (!run.Game.Moves.Any()) throw new Exception("Move did not register");
        Console.WriteLine("Motion checks passed: purchase, resize, temper, undo, disabled effects, battle.");
    }
}
