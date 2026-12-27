using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;
using static ClassicChess.RogueRun;
using static ClassicChess.Royal;

namespace ClassicChess;

internal static class FlagArt
{
    internal static readonly Color[] Colors=[Gold,RGB(0xff6566),RGB(0x74cfff),RGB(0xffa45f),
        RGB(0xdf76ff),Mint,RGB(0xbc9bff),Ink];
    internal static readonly string[][] Icons=[DialogArt.Token,DialogArt.Game,DialogArt.Clock,DialogArt.Trophy,
        UiGlyph.Heart,DialogArt.Shield,DialogArt.Spark,UiGlyph.Crown];
    internal static void Marker(Graphics g,Rectangle cell,Ensign flag,bool spent,bool motion)
    {
        int n=cell.Width, k=Math.Max(1,(n+8)/19),x=cell.Left+k,y=cell.Top+k;
        Color tint=spent?RGB(0xb7a3ad):Colors[(int)flag.Type];
        Box(g,Rectangle.Inflate(cell,-k,-k),Color.FromArgb(spent?12:40,tint),k,Color.FromArgb(spent?120:225,Night),2*k);
        Box(g,Rectangle.Inflate(cell,-k,-k),Color.Transparent,k,tint,k);
        Box(g,new(x,y,k,9*k),Night);
        int wave=motion && !spent ? (int)Math.Round(k*Math.Sin((UiMotion.Now%2400)*Math.PI/1200+flag.Square)):0;
        using var brush=new SolidBrush(Night);
        g.FillPolygon(brush,[new(x,y),new(x+8*k,y+wave),new(x+6*k,y+wave+3*k),new(x+8*k,y+wave+6*k),new(x,y+6*k)]);
        brush.Color=tint;
        g.FillPolygon(brush,[new(x+k,y+k),new(x+6*k,y+wave+k),new(x+5*k,y+wave+3*k),new(x+6*k,y+wave+5*k),new(x+k,y+5*k)]);
        for(int i=0;i<flag.Level;i++)
        {
            int dx=cell.Right-(3+3*i)*k,dy=cell.Bottom-3*k;
            Star(g,dx,dy,k+1,Night,true);
            Star(g,dx,dy,k,tint,true);
        }
    }
}

internal sealed class StandardMap : Control
{
    private readonly RogueRun run;
    private readonly Action<int> select;
    private readonly bool[] visibleCells;
    private readonly Position position;
    private int hover=-1;
    internal int Selected=-1;
    internal bool Animate;
    private int Cell=>Math.Min(Width/(position.Size+1),Height/(position.RankCount+1));
    internal Rectangle Square(int id)=>new((Width-Cell*position.Size)/2+id%position.Size*Cell,
        (Height-Cell*(position.RankCount+1))/2+(position.RankCount-1-id/position.Size)*Cell,Cell,Cell);
    internal StandardMap(RogueRun run,Action<int> select)
    {
        this.run=run;
        this.select=select;
        position=run.Game.Position;
        if(run.RoyalFog && !run.Revealed) visibleCells=position.WhiteVisibility(run.Game.Legal);
        Cursor=Cursors.Hand;
        BackColor=Color.Transparent;
    }
    private int At(Point p)
    {
        var r=Square(0);
        int dx=p.X-r.X,dy=r.Bottom-1-p.Y;
        return Cell<1 || dx<0 || dy<0 || dx>=Cell*position.Size || dy>=Cell*position.RankCount?-1:dy/Cell*position.Size+dx/Cell;
    }
    protected override void OnMouseMove(MouseEventArgs e){hover=At(e.Location);Invalidate();}
    protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e)
    {
        int id=At(e.Location);
        if(id>=0 && e.Button==MouseButtons.Left) select(id);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        int n=Cell;
        if(n<2) return;
        for(int i=0;i<position.SquareCount;i++)
        {
            var r=Square(i);
            int rank=i/position.Size,file=i%position.Size;
            bool light=(rank+file)%2!=0;
            bool fog=visibleCells?[i]==false;
            Box(g,r,fog?RGB(light?0x483855:0x362a46):RGB(light?0xeed6aa:0x655999));
            if(file==0) Title(g,(rank+1).ToString(),new(r.X-n/2,r.Y,n/2,n),n/4,Muted);
            if(rank==0) Title(g,((char)('a'+file)).ToString(),new(r.X,r.Bottom,n,n/2),n/4,Muted);
            if(!fog)
            {
                var inner=Rectangle.Inflate(r,-n/12,-n/12);
                if(position.ObstacleAt(i)!=Obstacle.None) MutatorArt.DrawObstacle(g,inner,position.ObstacleAt(i));
                else if(position[i]!=0)
                {
                    if(run.RoyalMask && !run.Revealed && BoardView.IsDisguised(position[i])) MutatorArt.DrawChecker(g,inner);
                    else ForgeWindow.DrawFigure(g,inner,position[i],position.Form(i));
                }
            }
            if(i==Selected || i==hover)
            {
                Box(g,Rectangle.Inflate(r,-2,-2),Color.FromArgb(70,Gold),2,Night,4);
                Box(g,Rectangle.Inflate(r,-2,-2),Color.Transparent,2,i==Selected?Gold:Ink,2);
            }
        }
        foreach(var f in run.Flags)
        {
            var cell=Square(f.Square);
            bool spent=run.Lit(f);
            if((position[f.Square]==0 || visibleCells?[f.Square]==false) && position.ObstacleAt(f.Square)==Obstacle.None)
            {
                var ribbon=Part(cell,16,16,68,68);
                Color tint=spent?Muted:FlagArt.Colors[(int)f.Type];
                Box(g,ribbon,Night,n/9,tint,Math.Max(1,n/23));
                var icon=FlagArt.Icons[(int)f.Type];
                int scale=Math.Max(1,n/19);
                DialogArt.Glyph(g,icon,new Point(cell.X+(n-icon[0].Length*scale)/2,cell.Y+(n-icon.Length*scale)/2),scale,tint);
            }
            FlagArt.Marker(g,cell,f,spent,Animate);
        }
        for(int i=0;i<Links.Length;i++)
        {
            if(!run.Linked(i)) continue;
            Point a=UiMotion.Center(Square(run.Flag(Links[i].A).Square)),b=UiMotion.Center(Square(run.Flag(Links[i].B).Square));
            Star(g,(a.X+b.X)/2,(a.Y+b.Y)/2,n/6,Night);
            Star(g,(a.X+b.X)/2,(a.Y+b.Y)/2,n/8,Gold);
        }
    }
}

internal sealed class StandardsWindow : RoyalDialog
{
    private readonly RogueRun run;
    private readonly Func<bool> save;
    private readonly Rectangle area,info;
    private readonly StandardMap map;
    private readonly PixelButton apply;
    private readonly RoyalCopy hint,link,feedback;
    private readonly MotionLayer effects=new();
    private Standard selection;
    private long flash=-1;
    private int stamped=-1;
    internal StandardsWindow(RogueRun run,Size size,Func<bool> save):base(L("Знамёна","Banners"),size,DialogArt.Flag)
    {
        this.run=run;
        this.save=save;
        var body=Rectangle.FromLTRB(Pad,Head+Gap,Width-Pad,Height-Pad);
        area=Part(body,0,0,60,100);
        info=Part(body,61,0,39,100);
        map=new StandardMap(run,SelectSquare){Bounds=Part(area,3,3,94,83)};
        Controls.Add(map);
        for(int i=0;i<8;i++)
        {
            var type=(Standard)i;
            var button=new PixelButton(FlagName(type),Purple){Bounds=Part(info,5+46*(i%2),6+9*(i/2),44,8)};
            button.RoyalPaint=(g,r,over)=>
            {
                var f=run.Flag(type);
                Color tint=FlagArt.Colors[(int)type];
                Box(g,Rectangle.Inflate(r,-2,-2),selection==type?Selected:over?Royal.Panel:Tile,4,selection==type?tint:Border,selection==type?2:1);
                Glyph(g,FlagArt.Icons[(int)type],Part(r,4,15,19,70),tint);
                Title(g,FlagName(type)+(f.Level>0?" "+f.Level:""),Part(r,24,8,72,84),TextSize-1,selection==type?tint:Ink);
            };
            button.Click+=delegate
            {
                selection=type;
                var f=run.Flag(type);
                map.Selected=f.Level>0?f.Square:-1;
                GameAudio.Play(AudioCue.ForgeSelect);
                Sync();
            };
            Controls.Add(button);
        }
        hint=new("",TextSize+1,Ink,0){Bounds=Part(info,6,43,88,11)};
        link=new("",TextSize-1,Mint,0){Bounds=Part(info,6,55,88,13)};
        feedback=new("",TextSize,Muted,0){Bounds=Part(area,5,86,90,11)};
        apply=new("",Gold){BattleFace=Gold,Bounds=Part(info,6,70,88,12)};
        apply.Click+=delegate { Commit(); };
        var close=new PixelButton(L("К отряду","Return"),Purple){BattleFace=Purple,Bounds=Part(info,6,84,88,11),DialogResult=DialogResult.OK};
        Controls.AddRange([hint,link,feedback,apply,close,effects]);
        effects.BringToFront();
        effects.Paint+=(_,e)=>
        {
            long age=effects.Age(flash);
            if(stamped<0 || age<0 || age>=780) return;
            var r=map.Square(stamped);
            r.Offset(map.Left,map.Top);
            var p=UiMotion.Center(r);
            UiMotion.Trace(e.Graphics,UiMotion.Center(apply.Bounds),p,Math.Max(2,r.Width/10),UiMotion.Ease(age/315f),Gold);
            UiMotion.Sparks(e.Graphics,p.X,p.Y,r.Width,(age-240)/540f,Mint,24);
            UiMotion.Shine(e.Graphics,r,(age-230)/420f,Gold,150);
        };
        if(run.Flags.Count>0)
        {
            var focus=run.Flags.FirstOrDefault(f=>run.CanRally(f.Square),run.Flags[0]);
            selection=focus.Type;
            map.Selected=focus.Square;
        }
        Sync();
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        effects.SetAmbient(HasDialogGraphic(GraphicEffects.Ambient));
        map.Animate=effects.Ambient;
    }
    private void SelectSquare(int id)
    {
        var present=run.Flags.FirstOrDefault(f=>f.Square==id);
        if(present.Level>0) selection=present.Type;
        map.Selected=id;
        GameAudio.Play(AudioCue.Select);
        Sync();
    }
    private void Sync()
    {
        int sq=map.Selected;
        var flag=run.Flag(selection);
        bool upgrade=flag.Level>0 && sq==flag.Square;
        int cost=run.FlagPrice(selection,sq);
        int rank=upgrade && run.MayPlant?Math.Min(3,flag.Level+1):Math.Max(1,flag.Level);
        hint.Text=(upgrade && rank>flag.Level?L("После улучшения · ","Upgrade · "):"")+FlagText(selection,rank);
        int pair=run.PairOf(selection);
        link.Text=(run.Linked(pair)?L("Связка активна. ","Linked. "):L("Поставь рядом и активируй оба. ","Place side by side and trigger both. "))+LinkText(pair);
        apply.Enabled=cost>=0 && run.CanAfford(cost);
        apply.Text=!run.MayPlant?L("Только до первого хода","Before first move only"):sq<0?L("Выбери клетку","Pick a tile"):
            cost<0?upgrade?L("Максимум","Maximum"):run.Game.InitialPosition.ObstacleAt(sq)!=Obstacle.None?L("Препятствие","Blocked"):L("Нет свободных мест","No slots left"):
            (upgrade?L("Улучшить","Upgrade"):flag.Level>0?L("Перенести","Move"):L("Поставить","Plant"))+" · "+
            (cost==0 || run.DeveloperMode?Lang.Get("Бесплатно"):Lang.CoinAmount(cost));
        feedback.Text=(sq<0?"":run.SquareName(sq)+"  ·  ")+
            (cost>=0 && !run.CanAfford(cost)?Lang.Get("Не хватает монет"):run.Flags.Count==0?
            L("Первое знамя бесплатно. Выбери тип и клетку.","First banner free. Choose a type and tile."):
            L("Один раз за бой. Нажми на знамя для улучшения.","Once per battle. Select a banner to upgrade."));
        if(!run.MayPlant)
        {
            apply.Enabled=run.CanRally(sq);
            apply.Text=run.ReservePly>=0?L("Резерв уже в строю","Reserve deployed"):L("Вызвать пешку","Call a pawn");
            feedback.Text=run.ReservePly>=0?
                L("Резерв короны · пешка вышла на ","Crown reserve · deployed at ")+run.SquareName(run.ReserveSquare):
                run.ReserveReady?L("Выбери свободное видимое знамя на своей половине. Шах запрещён.","Pick an empty visible home banner. No checks."):
                L("Резерв короны · после потери, в начале своего хода без шаха. Раз за бой.","Reserve · after a loss, start your turn out of check. Once per battle.");
        }
        Invalidate(true);
    }
    private void Commit()
    {
        if(!apply.Enabled) return;
        if(!run.MayPlant)
        {
            if(run.Rally(map.Selected,save))
            {
                GameAudio.Play(AudioCue.Upgrade);
                DialogResult=DialogResult.OK;
            }
            else feedback.Text=Lang.Get("Не удалось сохранить");
            return;
        }
        if(!run.Plant(selection,map.Selected,save))
        {
            feedback.Text=Lang.Get("Не удалось сохранить");
            GameAudio.Play(AudioCue.Invalid);
            return;
        }
        stamped=map.Selected;
        flash=effects.Play(780,GraphicEffects.Battle);
        GameAudio.Play(AudioCue.Upgrade);
        Sync();
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        Royal.Frame(e.Graphics,area,TextSize);
        Royal.Frame(e.Graphics,info,TextSize);
        Title(e.Graphics,run.Flags.Count+"/"+run.FlagCapacity+"   ·   "+Lang.CoinAmount(run.Coins),
            new(Width/2,0,CancelButton.Left-Gap-Width/2,Head),TextSize,Gold,1);
    }
}
