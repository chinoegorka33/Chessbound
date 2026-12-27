using System;
using System.IO;
using System.Linq;
using System.Drawing;
using SkiaSharp;

namespace ClassicChess;

internal static class RoyalPreview
{
    internal static void Run()
    {
        var saves=Enumerable.Range(0,PlayerProfiles.SaveSlots).Select(i=>new SaveSlot(
            new GameSave(Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt")),null,null)).ToArray();
        for(int i=0;i<saves.Length;i++)
            saves[i].Run=new RogueRun(20+i,round:32-i*6,difficulty:i==4?1:4,coins:597-i*112,lives:1+i%3);
        saves[2].Start(false,5);
        foreach(var language in Lang.Codes)
        foreach(var size in new[]{new Size(770,590),new Size(1024,768),new Size(1280,720),
            new Size(1366,768),new Size(1920,1080),new Size(2560,1080)})
        {
            Lang.Select(language);
            var run=Enumerable.Range(1,150).Select(seed=>new RogueRun(seed,round:5,inShop:true,coins:180,difficulty:5,lives:2))
                .OrderByDescending(r=>r.Shop.Stock.Count()).First();
            void Capture(Control view,string name)
            {
                view.Show();
                if (view is Form { CancelButton: { } close } form &&
                    (close.Width<32 || close.Height<32 || form.Hit(close.PointToScreen(new(close.Width/2,close.Height/2)))!=close))
                    throw new Exception($"Close button too small or covered on {name} at {size}");
                using var frame=new Bitmap(view.Width,view.Height);
                using(var g=Graphics.FromImage(frame))view.Render(g);
                using var file=frame.Pixels.Encode(SKEncodedImageFormat.Png,95);
                string prefix=language==Lang.Default ? "" : language+"-";
                File.WriteAllBytes($"{prefix}{name}-{size.Width}.png",file.ToArray());
            }
            void Click(Form view, Control target)
            {
                var p=target.PointToScreen(new(target.Width/2,target.Height/2));
                if(!target.Enabled || view.Hit(p)!=target) throw new Exception($"Blocked {target.Text} at {size}");
                Application.PointerInput(view,p,MouseButtons.Left,false,0);
                Application.PointerInput(view,p,MouseButtons.None,true,0);
                Application.PointerInput(view,new(-1,-1),MouseButtons.None,false,0);
            }
            using var rogue=new RogueSetupWindow(saves,5,size,true,hero:HeroPath.Defense,heroLevel:3);
            Capture(rogue,"run");
            var more=rogue.Controls.OfType<DialogArtPanel>().Single().Controls.OfType<PixelButton>().Single();
            more.PerformClick();
            Capture(rogue,"benefits");
            var details=more.Parent.Controls.OfType<Panel>().Single(c=>c.AutoScroll);
            if(details.TabStop)
            {
                details.Focus();
                rogue.Dispatch(Keys.PageDown,false);
                if(details.AutoScrollPosition.Y>=0)throw new Exception("Profile bonuses do not scroll");
            }
            more.PerformClick();
            if(details.AutoScrollPosition.Y!=0)throw new Exception("Scrolled past run summary");
            var settings=rogue.Controls.OfType<Panel>().SelectMany(c=>c.Controls).OfType<DialogArtPanel>()
                .Single(c=>c.Controls.OfType<PixelButton>().Any(b=>b.AccessibleName==RogueDifficulty.Name(5)));
            Click(rogue,settings.Controls.OfType<PixelButton>().Single(b=>b.AccessibleName==RogueDifficulty.Name(5)));
            var modifiers=rogue.Controls.OfType<PixelButton>().Single(b=>b.Text==Lang.Get("Модификаторы"));
            Click(rogue,modifiers);
            var pane=rogue.Controls.OfType<Panel>().SelectMany(c=>c.Controls).OfType<RogueMutatorsPane>().Single();
            var rules=pane.Controls.SelectMany(c=>c.Controls).OfType<CheckBox>().ToArray();
            Click(rogue,rules.First());
            Capture(rogue,"modifiers");
            var viewport=(Panel)pane.Parent;
            foreach(var rule in rules.Where(c=>c.Enabled))
            {
                if(rogue.ActiveControl!=rule)rogue.Dispatch(Keys.Tab,false);
                int y=viewport.PointToClient(rule.PointToScreen(Point.Empty)).Y;
                if(rogue.ActiveControl!=rule || y<0 || y+rule.Height>viewport.Height)
                    throw new Exception($"Modifier outside viewport at {size}: {rule.Text}");
            }
            Click(rogue,modifiers);
            if(rogue.Mutators==RunMutator.None || pane.Visible)throw new Exception("Modifier not retained");
            Capture(rogue,"endless");
            var slots=settings.Parent.Controls.OfType<SetupSlotPicker>().Single();
            Click(rogue,slots.Controls.OfType<CheckBox>().Single());
            if(!rogue.AcceptButton.Enabled)throw new Exception("Overwrite consent ignored");
            Click(rogue,slots.Controls.OfType<PixelButton>().ElementAt(1));
            if(rogue.AcceptButton.Enabled)throw new Exception("Overwrite consent carried to another slot");
            using var classic=new ClassicSetupWindow(saves,size);
            Capture(classic,"classic");
            var stage=classic.Controls.OfType<DialogArtPanel>().First(c=>c.Controls.OfType<PixelButton>().Any(x=>x.Text==Lang.Get("Против ИИ")));
            var mode=stage.Controls.OfType<PixelButton>().Single(x=>x.Text==Lang.Get("Против ИИ"));
            mode.PerformClick();
            var timer=stage.Controls.OfType<Panel>().SelectMany(c=>c.Controls.OfType<ComboBox>()).Single(c=>c.Visible);
            for (int i=0;i<5;i++)
            {
                var point=timer.PointToScreen(new Point((2*i+1)*timer.Width/10,timer.Height/2));
                if(classic.Hit(point)!=timer)throw new Exception("Classic timer obscured");
                Application.PointerInput(classic,point,MouseButtons.Left,false,0);
                Application.PointerInput(classic,point,MouseButtons.None,true,0);
                if(classic.Minutes!=5*i)throw new Exception("Classic clock selection failed");
            }
            Capture(classic,"ai");
            using var lan=new ClassicSetupWindow(saves,size,LanSetupAction.Host);
            Capture(lan,"host");
            using var resume=new SlotWindow(saves,size);
            Capture(resume,"continue");
            for(int i=0;i<saves.Length;i++)
            {
                var row=resume.Controls.OfType<DialogArtPanel>().Single().Controls.OfType<Panel>().Single()
                    .Controls.OfType<DialogArtPanel>().ElementAt(i).Controls.OfType<PixelButton>().Single();
                var point=row.PointToScreen(new Point(row.Width/2,row.Height/2));
                if(resume.Hit(point)!=row)throw new Exception("Save row blocked");
                Application.PointerInput(resume,point,MouseButtons.Left,false,0);
                Application.PointerInput(resume,point,MouseButtons.None,true,0);
                var action=resume.Controls.OfType<Panel>().SelectMany(c=>c.Controls.OfType<PixelButton>()).Single(x=>x.Visible&&x.AccessibleName?.StartsWith(Lang.Get("Удалить сохранение "))==true);
                if(!action.AccessibleName.EndsWith((i+1).ToString()))throw new Exception("Wrong selected save");
            }
            using var shop=new RogueShopView {Size=size};
            shop.ShowRun(run);
            Capture(shop,"shop");
            var choice=run.Shop.Stock.First(o=>o.RequiresChoice && o.Item!=ShopItem.Reinforce && run.CanBuy(o));
            shop.Controls.OfType<PixelButton>().Single(b=>b.AccessibleName?.StartsWith(choice.Name+" · ")==true).PerformClick();
            Capture(shop,"shop-choice");
            var picker=shop.Controls.OfType<ArmyPicker>().Single();
            var piece=picker.Controls.OfType<ArmyPicker.FloatingPiece>().First(c=>c.Enabled);
            piece.PerformClick();
            if(!shop.BuyButton.Enabled || !shop.Choice.HasValue)throw new Exception("No purchase after choosing piece");
            Capture(shop,"shop-selected");
            using var room=new ForgeWindow(run,size,_=>false);
            Capture(room,"forge");
            var second=room.Controls.OfType<Button>().Where(c=>c.GetType()==typeof(Button)).Last();
            Click(room,second);
            Click(room,room.Controls.OfType<PixelButton>().Single(b=>b.Text==Lang.Get("Закалить")));
            Capture(room,"tempered");
            Click(room,room.Controls.OfType<PixelButton>().Single(b=>b.Text==Lang.Get("Отменить закалку")));
            if(!room.Controls.OfType<PixelButton>().Single(b=>b.Text==Lang.Get("Закалить")).Enabled)
                throw new Exception("Unable to temper after undo");
        }
    }
}
