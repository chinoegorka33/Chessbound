using System;
using System.IO;
using System.Linq;
using System.Drawing;
using SkiaSharp;

namespace ClassicChess;

internal static class DialogPreview
{
    internal static void Run()
    {
        foreach (var language in Lang.Codes)
        foreach (bool compact in new[] { false, true })
        {
            Lang.Select(language);
            Size SizeFor(int width,int height) => compact ? new(700,470) : new(width,height);
            string prefix=(language==Lang.Default ? "" : language+"-")+(compact ? "small-" : "");
            void Capture(Form dialog,string name)
            {
                if(!dialog.Visible) dialog.Show();
                using var frame=new Bitmap(dialog.Width,dialog.Height);
                using(var g=Graphics.FromImage(frame)) dialog.Render(g);
                using var file=frame.Pixels.Encode(SKEncodedImageFormat.Png,95);
                File.WriteAllBytes(prefix+name+".png",file.ToArray());
            }
            void Click(Form form,Control target)
            {
                var point=target.PointToScreen(new(target.Width/2,target.Height/2));
                if (form.Hit(point)!=target || !target.Enabled) throw new Exception("Blocked "+target.Text);
                Application.PointerInput(form,point,MouseButtons.Left,false,0);
                Application.PointerInput(form,point,MouseButtons.None,true,0);
                Application.PointerInput(form,new(-1,-1),MouseButtons.None,false,0);
            }
            void Page(Form form,string tab,string name)
            {
                if(!form.Visible) form.Show();
                Click(form,form.Controls.OfType<PixelButton>().Single(b=>b.Text==Lang.Get(tab)));
                Capture(form,name);
            }
            var run=new RogueRun(23,difficulty:3,boardSize:Position.RogueSize,strategyStartRound:1,
                upgrades:Progression.Tree.Aggregate((PermanentUpgrade)0,(mask,node)=>mask|node.Id),
                mutators:RunMutator.ShortClock|RunMutator.AllyKnight|RunMutator.Duck|RunMutator.Fog);
            using(var pick=new StrategyWindow(run,SizeFor(1270,720),false,card=>run.ChooseStrategy(card,()=>true)))
            {
                Capture(pick,"choice");
                if(language=="en" && pick.Controls.OfType<StrategyCard>().Any(c=>c.Controls.OfType<PixelButton>().Single().Text!="Choose"))
                    throw new Exception("Missing translation for strategy choice");
                Click(pick,pick.Controls.OfType<StrategyCard>().First().Controls.OfType<PixelButton>().Single());
                if (pick.DialogResult!=DialogResult.OK || run.PendingStrategy) throw new Exception("Choice");
            }
            using(var buffs=new BuffsWindow(run,SizeFor(1390,815),run.StrategyAt(0)))
            {
                Capture(buffs,"picked");
                Page(buffs,"Усиления","buffs");
                var scroll=buffs.Controls.OfType<Panel>().Where(p=>p.Visible)
                    .SelectMany(p=>p.Controls.OfType<WrappedTextPanel>()).First(p=>p.TabStop);
                var first=scroll.Controls[0].Top;
                scroll.Focus();
                buffs.Dispatch(Keys.PageDown,false);
                if(scroll.Controls[0].Top>=first) throw new Exception("Feature scroll");
                buffs.Dispatch(Keys.PageUp,false);
                Page(buffs,"Усложнения","risks");
            }
            using(var guide=new GuideWindow(false,SizeFor(1390,840)))
            {
                Capture(guide,"pieces");
                Page(guide,"Рогалик","rules");
                Page(guide,"Лавка","items");
                var shop=guide.Controls.OfType<ShopReferencePanel>().Single();
                var shopControls=shop.Controls.OfType<Panel>().SelectMany(p=>p.Controls);
                var products=shopControls.OfType<ListBox>().Single();
                foreach(var item in ShopCatalog.Items)
                {
                    products.SelectedItem=ShopCatalog.ItemName(item);
                    foreach(var tier in shopControls.OfType<PixelButton>().Where(b=>b.Enabled)) Click(guide,tier);
                }
                products.SelectedItem=ShopCatalog.ItemName(ShopItem.Finisher);
                Capture(guide,"fixed-rarity");
                Page(guide,"Стратегии","catalog");
                var panel=guide.Controls.OfType<StrategyReferencePanel>().Single();
                var controls=panel.Controls.OfType<Panel>().SelectMany(p=>p.Controls);
                var filter=controls.OfType<ComboBox>().Single();
                var list=controls.OfType<ListBox>().Single();
                for(int i=1;i<filter.Items.Count;i++)
                {
                    filter.SelectedIndex=i;
                    if(list.Items.Count==0) throw new Exception("Empty strategy tier");
                    list.SelectedIndex=list.Items.Count-1;
                    if(panel.Controls.OfType<StrategyCard>().Single().AccessibleName!=list.SelectedItem.ToString())
                        throw new Exception("Stale strategy");
                }
                Capture(guide,"rare");
                guide.Dispatch(Keys.Escape,false);
                if (guide.DialogResult!=DialogResult.Cancel) throw new Exception("Esc");
            }
            var size=SizeFor(1160,748);
            using(var settings=new SettingsWindow(new ViewOptions(),Path.GetTempPath(),size))
            {
                Capture(settings,"screen");
                var screen=settings.Controls.OfType<Panel>().Single(p=>p.Visible);
                var before=settings.Selection();
                foreach(var button in screen.Controls.OfType<PixelButton>()) Click(settings,button);
                var after=settings.Selection();
                if (after.Display==before.Display || after.Coordinates==before.Coordinates || after.MoveHints==before.MoveHints)
                    throw new Exception("Display options");
                Capture(settings,"screen-alt");
                Page(settings,"Графика","graphics");
                var graphics=settings.Controls.OfType<Panel>().Single(p=>p.Visible);
                foreach(var toggle in graphics.Controls.OfType<PixelButton>().Skip(3)) Click(settings,toggle);
                if (settings.Selection().Graphics!=GraphicEffects.None) throw new Exception("Graphics options");
                Page(settings,"Звук","volume");
                var slider=settings.Controls.OfType<Panel>().Single(p=>p.Visible).Controls.OfType<PixelSlider>().First();
                Click(settings,slider);
                if (Math.Abs(settings.Selection().Audio.Master-50)>1) throw new Exception("Volume click");
                slider.Focus();
                settings.Dispatch(Keys.End,false);
                if(settings.Selection().Audio.Master!=100) throw new Exception("Volume");
                Page(settings,"Игра","game");
                var dev=settings.Controls.OfType<Panel>().Single(p=>p.Visible).Controls.OfType<PixelButton>().Single();
                Click(settings,dev);
                if(!settings.Selection().DeveloperMode) throw new Exception("Developer toggle");
                Click(settings,settings.AcceptButton);
                if(settings.DialogResult!=DialogResult.OK) throw new Exception("Apply");
            }
            using(var music=new MusicWindow(MusicProfile.Default,Path.GetTempPath(),size)) Capture(music,"playlist");
            using(var menu=new PauseWindow(!compact,compact?Lang.Get("Партия сохранена."):null,compact?new Size(465,470):null))
            {
                Capture(menu,"pause");
                menu.Dispatch(Keys.Enter,false);
                if(menu.DialogResult!=DialogResult.OK) throw new Exception("Resume");
            }
        }
        Lang.Select(Lang.Default);
    }
}
