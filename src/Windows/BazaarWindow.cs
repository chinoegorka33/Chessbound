using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;
using static ClassicChess.Royal;

namespace ClassicChess;

internal sealed class BazaarWindow : RoyalDialog
{
    private enum Page { Gambits, Dice, Bag, Owned, Spent }
    private readonly RogueRun run;
    private readonly Func<bool> save;
    private readonly Action refresh;
    private readonly PixelButton[] tiles = new PixelButton[Bazaar.Gambits.Length];
    private readonly PixelButton[] terms = new PixelButton[3];
    private readonly PixelButton confirm, restock, targetButton;
    private int[] targets=[];
    private int targetIndex;
    private readonly RoyalCopy description, note,inscription;
    private readonly Rectangle grid, info;
    private readonly MotionLayer motion = new();
    private static readonly int[] Lengths = [1,3,0];
    private bool discarding;
    private int selected, term=1;
    private long paidAt = -1;
    private Page page;
    private Ware[] wares=[];
    private bool IsDie => page is Page.Dice or Page.Bag or Page.Spent;
    private bool Buying => page is Page.Gambits or Page.Dice;
    private Ware Choice => wares.Length==0 ? null : wares[selected];
    private int Duration => IsDie ? 1 : Lengths[term];

    internal BazaarWindow(RogueRun run, Size size, int startPage, Func<bool> save, Action refresh)
        : base(run.InShop ? "Торговая лавка" : "Походная сумка",size,DialogArt.Spark)
    {
        this.run=run;
        this.save=save;
        this.refresh=refresh;
        int split=Content.X+Content.Width*56/100;
        grid=Rectangle.FromLTRB(Content.X,Content.Y,split-Gap,Content.Bottom);
        info=Rectangle.FromLTRB(split,Content.Y,Content.Right,Content.Bottom);
        for (int i=0;i<tiles.Length;i++)
        {
            int index=i;
            var tile=tiles[i]=new PixelButton("",Night);
            tile.RoyalPaint=(g,r,over)=>DrawWare(g,r,index,over);
            tile.Click+=delegate { selected=index; targetIndex=0; discarding=false; UpdateChoice(); GameAudio.Play(AudioCue.ForgeSelect); };
            Controls.Add(tile);
        }
        description=new RoyalCopy("",TextSize+1,Ink,0) {Bounds=Part(info,6,24,88,24)};
        note=new RoyalCopy("",TextSize-1,Mint,0) {Bounds=Part(info,5,49,90,13)};
        inscription=new RoyalCopy("",TextSize-1,Gold,0){Bounds=Part(info,5,45,90,17)};
        Controls.AddRange([description,note,inscription]);
        for(int i=0;i<terms.Length;i++)
        {
            int t=i;
            var button=terms[i]=new PixelButton(Bazaar.Duration(Lengths[t]),Purple)
                {Bounds=Part(info,5+30*i,64,29,12)};
            button.Click+=delegate {term=t; UpdateChoice();};
            button.RoyalPaint=(g,r,hover)=>
            {
                Royal.TileBox(g,r,t==term,hover);
                Title(g,button.Text,Rectangle.Inflate(r,-5,0),TextSize-2,t==term ? Mint : Ink);
            };
            Controls.Add(button);
        }
        PixelButton ActionButton(string name,Rectangle bounds,Color color,Action action)
        {
            var b=new PixelButton(Lang.Get(name),color) {Bounds=bounds,BattleFace=color};
            b.Click+=delegate {action();};
            Controls.Add(b);
            return b;
        }
        targetButton=ActionButton("",Part(info,6,64,88,12),Purple,()=>
        {
            targetIndex=(targetIndex+1)%targets.Length;
            UpdateChoice();
        });
        confirm=ActionButton("",Part(info,6,80,88,14),RGB(0x24735e),Confirm);
        int y=Height-Pad-ActionHeight, w=(Width-2*Pad)/4;
        restock=ActionButton("",new(Pad,y,w,ActionHeight),Purple,()=>
        {
            var before=run.Shop;
            refresh();
            ChangePage(page);
            note.Text=Lang.Get(before==run.Shop ? "Не удалось сохранить" : "Ассортимент обновлён.");
        });
        ActionButton(run.InShop ? "К арканам" : "К доске",new(Width-Pad-w,y,w,ActionHeight),Gold,()=>DialogResult=DialogResult.Cancel);
        if (run.InShop) Tabs(["Гамбиты","Кубики","Сумка","Мои гамбиты"],startPage,i=>ChangePage((Page)i));
        else Tabs(["Сумка","Мои гамбиты","Сыграно за бой"],0,i=>ChangePage((Page)(i+2)));
        Controls.Add(motion);
        motion.BringToFront();
    }

    private Edition Variant(int i)=>IsDie || i<0 || i>=wares.Length?Edition.Plain:run.PrintFor(wares[i].Id,page==Page.Gambits?i:-1);
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        motion.SetAmbient(!IsDie && run.OnMarch && HasDialogGraphic(GraphicEffects.Ambient));
    }

    private void ChangePage(Page next)
    {
        page=next;
        if(Visible) motion.SetAmbient(!IsDie && run.OnMarch && HasDialogGraphic(GraphicEffects.Ambient));
        discarding=false;
        paidAt=-1;
        selected=targetIndex=0;
        wares=page switch
        {
            Page.Gambits or Page.Dice => run.Shelf(IsDie),
            Page.Bag => run.Bag.Select(id=>Bazaar.Dice[id-1]).ToArray(),
            Page.Owned => run.Gambits.Keys.OrderBy(id=>id).Select(id=>Bazaar.Gambits[id-1]).ToArray(),
            _ => run.UsedDice.Select(d=>Bazaar.Dice[d.Id-1]).ToArray()
        };
        int cols=wares.Length>9 ? 4 : wares.Length>4 ? 3 : 2;
        int rows=Math.Max(2,(wares.Length+cols-1)/cols);
        int width=(grid.Width-Gap)/cols,height=(grid.Height-Gap)/rows;
        for(int i=0;i<tiles.Length;i++)
        {
            var tile=tiles[i];
            tile.Visible=i<wares.Length;
            if (i>=wares.Length) continue;
            tile.SetBounds(grid.X+Gap+i%cols*width,grid.Y+Gap+i/cols*height,width-Gap,height-Gap);
            tile.Text=tile.AccessibleName=wares[i].Name;
            var print=RogueRun.Inscription(Variant(i));
            tile.AccessibleDescription=wares[i].Text+" "+print.Name+" "+print.Body;
        }
        UpdateChoice();
    }

    private bool Ready(Ware w) => (w.Id is not (10 or 20) || run.WonRound) && run.GambitReady(w.Id);
    private string Condition(Ware w) => Lang.Get(Ready(w) ? "Условие выполнено" :
        w.Id is 7 or 8 or 9 or 15 or 17 or 18 or 19 or 20 || w.Id==10 && run.GambitReady(10) ? "Условие в бою" : "Условие не выполнено");
    private bool Owned(Ware w) => IsDie ? run.Bag.Contains(w.Id) : run.Gambits.ContainsKey(w.Id);

    private void UpdateChoice()
    {
        var item=Choice;
        var print=Variant(selected);
        bool special=print!=Edition.Plain;
        inscription.Visible=special;
        if(special)
        {
            var text=RogueRun.Inscription(print);
            inscription.Text=text.Name+" · "+text.Body;
            inscription.ForeColor=print>=Edition.Blood?Rose:Gold;
        }
        description.Bounds=Part(info,6,special?21:24,88,special?22:24);
        note.Bounds=special?Part(info,5,50,90,12):Part(info,5,49,90,13);
        note.Visible=!special;
        targetButton.Visible=false;
        targets=[];
        foreach (var b in terms) b.Visible=page==Page.Gambits;
        restock.Visible=Buying;
        restock.Enabled=run.CanRefreshShop;
        restock.Text=Lang.Format("Обновить всё · {0}",run.RefreshPrice);
        description.Text=item?.Text ?? Lang.Get(IsDie ? "Купи кубики в лавке и используй их в свой ход." :
            "Гамбиты продаются в лавке. Подбери их под свой отряд.");
        confirm.Visible=Buying || page==Page.Bag && item!=null;
        note.Text="";
        if (item!=null)
        {
            note.Text=IsDie ? Lang.Get("Одно применение · хранится до использования") : Condition(item);
            if (Buying)
            {
                int price=run.WarePrice(item,IsDie,Duration);
                confirm.Enabled=run.CanPurchase(item,IsDie,Duration);
                confirm.Text=Owned(item) ? Lang.Get("Куплено") :
                    IsDie && run.Bag.Count>=Bazaar.Capacity ? Lang.Get("Сумка полна") :
                    !run.CanAfford(price) ? Lang.Get("Не хватает монет") : Lang.Format("Купить за {0}",price);
            }
            else if (page==Page.Bag && run.InShop)
            {
                confirm.Enabled=true;
                confirm.Text=Lang.Get(discarding ? "Подтвердить сброс" : "Выбросить кубик");
                if (discarding) note.Text=Lang.Get("Кубик исчезнет без возврата монет.");
            }
            else if (page==Page.Bag)
            {
                confirm.Enabled=run.CanRoll(item.Id);
                confirm.Text=Lang.Get(confirm.Enabled ? "Использовать" : "Недоступно");
                note.Text=run.UsedDice.Count>=Bazaar.MaxUses ? Lang.Get("Лимит кубиков исчерпан") :
                    !run.MayRoll ? Lang.Get("Дождись следующего своего хода") :
                    item.Id==27 && !confirm.Enabled && run.Hero==HeroPath.Attack && run.Game.Position.HeroReady ?
                        Lang.Get("Для «Искры» нужна цель для «Прорыва».") :
                    !confirm.Enabled ? Lang.Get("Нет подходящей цели или условия") :
                    Lang.Get("Кубик не тратит ход");
                if (confirm.Enabled && item.Id is 3 or 7 or 8)
                {
                    targets=run.DieTargets(item.Id).ToArray();
                    targetButton.Visible=true;
                    targetButton.Enabled=targets.Length>1;
                    string square=Position.Name(targets[targetIndex],run.BoardSize);
                    targetButton.Text=Lang.Format("Цель · {0}",square)+"   "+(targetIndex+1)+"/"+targets.Length;
                    if (targets.Length>1) note.Text=Lang.Get("Нажми на координаты для смены цели");
                }
            }
            else if (page==Page.Spent) note.Text=Lang.Get("Использован");
        }
        Invalidate(true);
    }

    private void Confirm()
    {
        if (!confirm.Enabled || Choice==null) return;
        if (page==Page.Bag && run.InShop)
        {
            if (!discarding) { discarding=true; UpdateChoice(); return; }
            if (run.DiscardDie(Choice.Id,save)) ChangePage(Page.Bag);
            else note.Text=Lang.Get("Не удалось сохранить");
            return;
        }
        bool success=Buying ? run.Purchase(Choice,IsDie,Duration,save) :
            page==Page.Bag && run.Roll(Choice.Id,save,targets.Length==0 ? -1 : targets[targetIndex]);
        UpdateChoice();
        GameAudio.Play(success ? AudioCue.Purchase : AudioCue.Invalid);
        if (!success) { note.Text=Lang.Get("Не удалось сохранить"); return; }
        if (!Buying) {DialogResult=DialogResult.OK; return;}
        paidAt=motion.Play(600);
        note.Text=IsDie ? Lang.Get("Кубик в сумке") : Bazaar.Duration(Duration)+"  ·  "+Condition(Choice);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var g=e.Graphics;
        Royal.Frame(g,grid,TextSize);
        Royal.Frame(g,info,TextSize);
        Title(g, Lang.CoinAmount(run.Coins)+"     "+Lang.Format("Сумка · {0}/6",run.Bag.Count),
            new(Width/2,0,CancelButton.Left-Gap-Width/2,Head),TextSize,Gold,1);
        var hint=Lang.Get(run.InShop ? "Обновление меняет товары во всех отделах." : "Один кубик за ход · три за бой");
        if (!run.InShop) hint+="     "+run.UsedDice.Count+"/3";
        int x=run.InShop ? Width*29/100 : Pad;
        Title(g,hint,new(x,Height-Pad-ActionHeight,Width*71/100-x,ActionHeight),TextSize-1,Muted,run.InShop?0:-1);
        if (Choice==null)
        {
            Royal.Watermark(g,grid.X+grid.Width/2,grid.Y+grid.Height/2,Math.Max(2,grid.Height/46));
            Title(g,Lang.Get("Пока пусто"),Part(info,5,9,90,12),TextSize+5,Gold);
            return;
        }
        var color=ShopCardArt.Accent(Choice.Rarity);
        Title(g,!IsDie && run.CrownActive ? ShopCatalog.RarityName(Choice.Rarity)+"  ·  "+run.MasteryLabel(Choice.Id) : ShopCatalog.RarityName(Choice.Rarity),Part(info,6,4,88,7),TextSize-2,color);
        Title(g,Choice.Name,Part(info,5,11,90,10),TextSize+7,Gold);
        if(Variant(selected)!=Edition.Plain)
        {
            Box(g,Part(info,4,44,92,19),Variant(selected)>=Edition.Blood?RGB(0x571e37):RGB(0x233d52),6);
            Title(g,note.Text,Part(info,6,76,88,4),Math.Max(9,TextSize-4),Mint);
        }
        if (page==Page.Owned)
            Title(g,Bazaar.Duration(run.Gambits[Choice.Id]),Part(info,6,68,88,12),TextSize+1,Gold);
        if (page==Page.Dice || page==Page.Bag && run.InShop)
            Title(g,Lang.Get("Один кубик за ход · три за бой"),Part(info,4,64,92,12),TextSize,Gold);
        if (paidAt>=0) UiMotion.Sparks(g,info.X+info.Width/2,info.Y+info.Height/2,6*TextSize,motion.Age(paidAt)/600f,Gold,15);
    }

    private void DrawWare(Graphics g,Rectangle bounds,int index,bool hover)
    {
        if(index>=wares.Length) return;
        var item=wares[index];
        var r=Rectangle.Inflate(bounds,-3,-3);
        var accent=ShopCardArt.Accent(item.Rarity);
        var face=ShopCardArt.Face(item.Rarity);
        var edition=Variant(index);
        bool curse=edition>=Edition.Blood;
        if(edition!=Edition.Plain)
        {
            accent=curse?Rose:edition switch {Edition.Living=>Mint,Edition.Sapphire=>RGB(0x8cddff),Edition.Prism=>RGB(0xe4acff),Edition.Fire=>RGB(0xff9967),_=>Gold};
            face=curse?RGB(0x431527):RGB(0x25365a);
        }
        bool active=index==selected;
        Box(g,r,face,5,active ? Gold : hover ? Ink : accent,active ? 3 : 1);
        Box(g,Part(r,1,59,98,40),Color.FromArgb(191,Night),4);
        int side=Math.Min(r.Width*55/100,r.Height*(edition==Edition.Plain?46:37)/100);
        int cx=r.X+r.Width/2,cy=r.Y+r.Height*(edition==Edition.Plain?30:24)/100;
        if(edition!=Edition.Plain)
        {
            float phase=motion.Ambient?(motion.Now%3200)/3200f:0;
            float spin=phase*MathF.Tau;
            UiMotion.Glow(g,cx,cy,side,accent,.29f+.12f*MathF.Sin(spin*2));
            if(curse)
            {
                for(int s=-1;s<=1;s+=2)
                for(int j=0;j<9;j++)
                {
                    float t=(phase*2+j*.113f)%1;
                    int x=cx+s*(int)(side*(.6f+.13f*MathF.Sin(j+spin*2)));
                    Star(g,x,cy+(int)(side*(.56f-t)),Math.Max(1,side/19),Color.FromArgb((int)(220*UiMotion.Pulse(t)),j%2==0?Gold:Rose),true);
                }
            }
            else
            {
                UiMotion.Shine(g,Part(r,1,1,98,57),phase,accent,115);
                for(int i=0;i<6;i++)
                {
                    float a=spin+MathF.Tau*i/6;
                    Star(g,cx+(int)(side*.78f*MathF.Cos(a)),cy+(int)(side*.45f*MathF.Sin(a)),Math.Max(1,side/18),i%2==0?Ink:accent);
                }
            }
            Title(g,RogueRun.Inscription(edition).Name,Part(r,3,44,94,14),TextSize-1,accent);
        }
        if (IsDie) DrawDie(g,cx,cy,side,item.Id,accent);
        else
        {
            Star(g,cx,cy,side*3/5,Color.FromArgb(76,accent),true);
            PixelArt.DrawPiece(g,new(cx-side/2,cy-side/2,side,side),(int)item.Icon);
            if(Ready(item)) Glyph(g,DialogArt.Check,Part(r,79,6,16,19),Mint);
        }
        using var trim=new SolidBrush(accent);
        PixelArt.Corners(g,Rectangle.Inflate(r,-2,-2),trim,Math.Max(4,r.Width/15));
        Title(g,item.Name,Part(r,4,60,92,20),TextSize,Ink);
        string sub=Buying ? Owned(item) ? Lang.Get("Куплено") : Lang.CoinAmount(run.WarePrice(item,IsDie,Duration)) :
            IsDie ? ShopCatalog.RarityName(item.Rarity) : Bazaar.Duration(run.Gambits[item.Id]);
        Title(g,sub,Part(r,4,80,92,17),TextSize-2,Buying ? Gold : accent);
    }

    private static readonly string[][] Emblems =
    [
        ["#...#..",".#.#...","#######","#.#.#.#","##.#.##","#.#.#.#","#######"],
        ["...#...","..##...",".###.#.",".######","###.###","##...##",".#####."],
        ["...##..","..##...",".###...","#######","...###.","...##..","..##..."],
        ["..###..","..###..","#######","#######","#######","..###..","..###.."]
    ];

    internal static void DrawDie(Graphics g,int x,int y,int side,int id,Color accent)
    {
        int n=Math.Max(2,side/10),s=n*8;
        var body=new Rectangle(x-s/2,y-s/2,s,s);
        Box(g,new(body.X,body.Y+n,s,s),Night,n);
        Box(g,body,accent,n,Ink,2);
        Box(g,Rectangle.Inflate(body,-n/2,-n/2),Color.FromArgb(48,Ink),n);
        if(id is >=25 and <=28)
        {
            Glyph(g,Emblems[id-25],Rectangle.Inflate(body,-n/2,-n/2),Night);
            return;
        }
        int value=(id-1)%6+1;
        void Pip(int a,int b)=>Box(g,new(x+2*n*a-n/2,y+2*n*b-n/2,n+1,n+1),Night,n/3);
        if (value%2==1) Pip(0,0);
        if (value>=2) {Pip(-1,1); Pip(1,-1);}
        if (value>=4) {Pip(-1,-1); Pip(1,1);}
        if (value==6) {Pip(-1,0); Pip(1,0);}
    }
}
