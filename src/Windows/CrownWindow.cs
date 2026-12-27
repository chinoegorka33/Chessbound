using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;
using static ClassicChess.RogueRun;
using static ClassicChess.Royal;

namespace ClassicChess;

// The entire ceremony runs on the dialog frame loop. Never pause the board thread to show a card.
internal sealed class CrownWindow : RoyalDialog
{
    private readonly Timer timer=new(){Interval=16};
    private readonly List<Panel> cards=[];
    private readonly List<float> lift=[];
    private readonly RoyalCopy caption;
    private readonly bool animate;
    private readonly Func<int,bool> choose;
    private readonly Decree stage;
    private readonly CrownCard[] choices;
    private readonly int boss;
    private long epoch,previous;
    private int chosen=-1;
    private float Age=>epoch==0?1000:UiMotion.Now-epoch;
    private readonly MotionLayer effects=new();
    private static readonly Color[] Tints=[Mint,RGB(0xcea0ff),Gold];

    internal CrownWindow(RogueRun run,Size size,bool motion,Func<int,bool> choose)
        :base(run.DecreeTitle,size,UiGlyph.Crown)
    {
        this.choose=choose;
        animate=motion;
        stage=run.PendingDecree;
        boss=run.Lord;
        choices=run.DecreeCards();
        caption=new(run.Caption,TextSize+1,Ink,0){Bounds=new(Pad,Head,Width-2*Pad,Content.Top-Head)};
        Controls.Add(caption);
        int n=choices.Length;
        int w=Math.Min((Content.Width-(n-1)*Gap)/n,Content.Width*45/100);
        int x=(Width-n*w-(n-1)*Gap)/2;
        for(int i=0;i<n;i++)
        {
            int index=i;
            var card=choices[i];
            var slot=new Panel {Bounds=new(x+i*(w+Gap),Content.Top,w,Content.Height),BackColor=Color.Transparent,
                AccessibleName=card.Name,AccessibleDescription=card.Body};
            cards.Add(slot);
            lift.Add(0);
            slot.Paint+=(_,e)=>DrawCard(e.Graphics,index);
            slot.Controls.Add(new RoyalCopy(card.Body,TextSize+1,Ink,0)
                {Bounds=Part(slot.ClientRectangle,7,43,86,stage==Decree.Audience?36:24)});
            if(stage!=Decree.Audience)
            {
                string label=stage==Decree.Trophy && n==3?L("Заменить","Replace"):
                    stage==Decree.Trophy?L("Забрать","Claim"):stage==Decree.Contract?L("Принять","Accept"):Lang.Get("Выбрать");
                var action=new PixelButton(label,Gold){BattleFace=Gold,Bounds=Part(slot.ClientRectangle,7,80,86,15),
                    AccessibleName=label+" · "+card.Name};
                action.Click+=delegate { SelectCard(index); };
                slot.Controls.Add(action);
            }
            Controls.Add(slot);
        }
        if(stage is Decree.Audience or Decree.Contract or Decree.Trophy)
        {
            string label=stage==Decree.Contract?L("Отказаться","Decline"):stage==Decree.Trophy?
                L("Продать за 15 монет","Sell for 15 coins"):L("В бой","Fight");
            Color color=stage==Decree.Audience?Gold:Purple;
            var more=new PixelButton(label,color){BattleFace=color,Bounds=new(Width/3,Height-Pad-ActionHeight,Width/3,ActionHeight)};
            more.Click+=delegate { SelectCard(stage==Decree.Audience?0:-2); };
            Controls.Add(more);
        }
        else Controls.Add(new RoyalCopy(stage==Decree.Fork?
            L("Следующая развилка · бой ","Next crossroads · battle ")+(run.Round+(run.Round%10==3?4:6)):
            L("Действует до конца забега","Lasts until the end of the run"),TextSize,Muted,0)
            {Bounds=new(Pad,Height-Pad-ActionHeight,Width-2*Pad,ActionHeight)});
        Controls.Add(effects);
        effects.BringToFront();
        effects.Paint+=(_,e)=>PaintGlints(e.Graphics);
        timer.Tick+=delegate { TickCards(); };
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        GameAudio.Play(stage==Decree.Audience?AudioCue.Round:AudioCue.Upgrade);
        if(!animate) return;
        previous=epoch=UiMotion.Now;
        timer.Start();
        TickCards();
    }
    private void SelectCard(int index)
    {
        if(chosen!=-1) return;
        if(!choose(index<0?-1:choices[index].Id))
        {
            caption.Text=Lang.Get("Не удалось сохранить выбор. Попробуй ещё раз.");
            caption.ForeColor=Rose;
            GameAudio.Play(AudioCue.Invalid);
            return;
        }
        GameAudio.Play(index<0?AudioCue.Button:AudioCue.Reward);
        if(!animate || index<0 || stage==Decree.Audience){DialogResult=DialogResult.OK;return;}
        chosen=index;
        CancelButton.Enabled=false;
        caption.Text=choices[index].Name;
        caption.ForeColor=Mint;
        epoch=UiMotion.Now;
        timer.Interval=16;
    }
    private void TickCards()
    {
        float age=Age;
        float dt=Math.Clamp(UiMotion.Now-previous,1,80)/140f;
        previous=UiMotion.Now;
        bool moving=false;
        for(int i=0;i<cards.Count;i++)
        {
            var c=cards[i];
            bool over=c.ClientRectangle.Contains(c.PointToClient(Application.Pointer));
            float old=lift[i];
            lift[i]=Math.Clamp(old+(over?dt:-dt),0,1);
            moving|=old!=lift[i];
            float enter=UiMotion.Ease((age-60*i)/330f);
            float rise=chosen==-1 ? 2.2f*(1-enter)-.38f*UiMotion.Pulse(enter)-.6f*UiMotion.Ease(lift[i]) :
                i==chosen ? -.8f*UiMotion.Pulse(age/400f) : .6f*UiMotion.Ease(age/400f);
            c.Top=Content.Top+(int)(Gap*rise);
            c.Invalidate();
        }
        effects.Invalidate();
        timer.Interval=chosen!=-1 || moving || age<950?16:40;
        if(chosen!=-1 && age>=400){timer.Stop();DialogResult=DialogResult.OK;}
    }
    private void PaintGlints(Graphics g)
    {
        if(!animate || epoch==0) return;
        for(int i=0;i<cards.Count;i++)
        {
            var r=cards[i].Bounds;
            float t=Age-65*i;
            if(chosen==-1) UiMotion.Shine(g,Rectangle.Inflate(r,-4,-4),(t-80)/530f,Ink,47);
            else if(chosen==i)
            {
                UiMotion.Shine(g,r,Age/370f,Gold,92);
                for(int s=1;s<=3;s+=2) UiMotion.Sparks(g,r.Left+r.Width*s/4,r.Y+r.Height/3,Gap*4,Age/430f,Gold,19);
            }
            else Box(g,r,Color.FromArgb((int)(176*UiMotion.Ease(Age/340f)),Night),8);
        }
    }
    private void DrawCard(Graphics g,int index)
    {
        var card=choices[index];
        var r=Rectangle.Inflate(cards[index].ClientRectangle,-2,-2);
        var accent=Tints[card.Grade];
        var active=chosen==index || lift[index]>.2f;
        Box(g,r,active?RGB(0x47244c):Royal.Panel,9,active?Gold:Border,2);
        // Inlaid corners frame a stitched pennant. The glow follows the same clock as its seal.
        int u=Math.Max(2,Math.Min(r.Height,r.Width)/70);
        foreach(int side in new[]{-1,1})
        {
            int edge=side<0?r.Left+4*u:r.Right-4*u;
            Star(g,edge,r.Top+5*u,2*u,accent,true);
            Box(g,new(side<0?edge+3*u:edge-12*u,r.Top+5*u,9*u,1),Border);
            Box(g,new(edge,r.Top+8*u,1,8*u),Border);
            Box(g,new(side<0?edge:edge-7*u,r.Top+r.Height*44/100,7*u,1),Border);
        }
        var art=Part(r,4,1,92,31);
        int mid=r.Left+r.Width/2, ribbon=Math.Max(15,art.Height*3/8);
        for(int layer=0;layer<=1;layer++)
        {
            int dx=ribbon-layer*2, bottom=art.Bottom-3*layer;
            using var fabric=new SolidBrush(layer==0?accent:card.Grade==0?RGB(0x145059):card.Grade==1?RGB(0x47245e):RGB(0x702640));
            g.FillPolygon(fabric,[new(mid-dx,r.Top),new(mid+dx,r.Top),new(mid+dx,bottom),
                new(mid,bottom-dx/3),new(mid-dx,bottom)]);
        }
        var center=UiMotion.Center(art);
        float time=animate && epoch!=0?(UiMotion.Now%6000)*MathF.PI/1500+index*2:0;
        int k=Math.Max(2,Math.Min(art.Height,art.Width)/22);
        int x=center.X,y=center.Y+(int)(MathF.Sin(time)*k*.6f);
        UiMotion.Glow(g,x,y,13*k,accent,.32f+.13f*lift[index]);
        for(int j=0;j<10;j++)
        {
            float a=j*MathF.PI/5+time*.5f;
            Star(g,x+(int)(MathF.Cos(a)*13*k),y+(int)(MathF.Sin(a)*9*k),Math.Max(1,k/2),j%2==0?accent:Gold,true);
        }
        if(stage==Decree.Fork)
        {
            for(int j=0;j<9;j++)
            {
                int px=x+(j-4)*5*k, py=y+(int)(Math.Sin(j*.9+index)*k*3);
                Star(g,px,py,k+1,Color.FromArgb(110,accent),true);
                if(animate && epoch!=0)
                    Star(g,px,py,1+(int)(k*UiMotion.Pulse((Age%1800-j*100)/850f)*1.5f),accent);
            }
        }
        if(stage==Decree.Audience && index==0) Portrait(g,x,y,k,boss);
        else
        {
            Box(g,new(x-8*k,y-6*k,16*k,13*k),Night,k*2,accent,k*.6f);
            Box(g,new(x-6*k,y-8*k,12*k,16*k),Tile,k,accent,k*.5f);
            var icon=stage switch
            {
                Decree.Fork=>index==0?DialogArt.Flag:index==1?DialogArt.Book:DialogArt.Shield,
                Decree.Lesson=>DialogArt.Book,
                Decree.Audience=>index==1?DialogArt.Flag:DialogArt.Trophy,
                Decree.Trophy=>DialogArt.Trophy, Decree.Evolution=>index==0?DialogArt.Spark:DialogArt.Token,
                Decree.Contract=>index==0?DialogArt.Game:index==1?DialogArt.Book:UiGlyph.Crown,
                _=>new[]{DialogArt.Shield,DialogArt.Game,DialogArt.Token,DialogArt.Clock,DialogArt.Flag,DialogArt.Spark,UiGlyph.Crown}[card.Id]
            };
            if(stage==Decree.Contract && card.Id is >=1 and <=5)
                PixelArt.BattlePiece(g,new(x-5*k,y-5*k,10*k,10*k),card.Id);
            else Glyph(g,icon,new(x-4*k,y-4*k,8*k,8*k),accent);
        }
        float pulse=active?UiMotion.Pulse((MathF.Sin(time)+1)/2):0;
        if(active) UiMotion.Glow(g,x,y,10*k,Ink,.23f*pulse);
        Title(g,card.Name,Part(r,5,32,90,11),TextSize+5,accent);
        Title(g,card.Prize,Part(r,4,stage==Decree.Audience?80:67,92,12),TextSize+1,Gold);
    }

    private static void Portrait(Graphics g,int x,int y,int k,int id)
    {
        Color trim=new[]{Gold,Rose,Mint,RGB(0xafafff)}[id%4];
        void Block(int l,int top,int w,int h,Color c)=>Box(g,new(x+l*k,y+top*k,w*k,h*k),c);
        Block(-9,6,18,4,RGB(0x711f48));
        Block(-6,-5,12,12,trim);
        Block(-5,-4,10,10,Night);
        Block(-3,6,6,3,trim);
        for(int i=-1;i<=1;i+=2)
        {
            Block(i<0?-7:5,-3,2,9,Gold);
            Block(i<0?-4:1,-1,3,1,Rose);
            Block(i<0?-4:2,0,2,1,Ink);
            Block(i<0?-6:4,-10+id%3,2,6,trim);
            Block(i<0?-8:6,-6,2,2,Gold);
            if(id%2==0) Block(i<0?-4:2,3,2,4,Border);
        }
        Block(-6,-6,12,2,Gold);
        Block(-1,-10,2,6,Gold);
        Star(g,x,y-6*k,2*k,trim,true);
        Star(g,x,y+8*k,2*k,Rose,true);
        // Each lord wears the sigil of their rule.
        var sigil=new[]{DialogArt.Shield,DialogArt.Spark,DialogArt.Token,DialogArt.Clock,UiGlyph.Crown,
            DialogArt.Gear,DialogArt.Game,UiGlyph.Heart,DialogArt.Flag,DialogArt.Profile,DialogArt.Book,DialogArt.Trophy}[id-1];
        Glyph(g,sigil,new(x+7*k,y+k,7*k,7*k),trim);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}

internal sealed class CourtJournal : RoyalDialog
{
    private readonly RoyalCopy[] names=new RoyalCopy[5],details=new RoyalCopy[5];
    private readonly PixelButton back,next;
    private (string name,string body)[] rows=[];
    private int offset;
    internal CourtJournal(RogueRun run,Size size,IEnumerable<(string,string)> history):base(L("Двор короны","Royal court"),size,UiGlyph.Crown)
    {
        int step=Content.Height/5;
        for(int i=0;i<5;i++)
        {
            var r=new Rectangle(Content.X,Content.Y+step*i,Content.Width,step-4);
            var panel=new Panel{Bounds=r,BackColor=Color.Transparent};
            panel.Paint+=(_,e)=>Box(e.Graphics,panel.ClientRectangle,Tile,5,Border);
            var a=panel.ClientRectangle;
            panel.Controls.Add(names[i]=new("",TextSize,Gold){Bounds=Part(a,2,2,28,96)});
            panel.Controls.Add(details[i]=new("",TextSize,Ink){Bounds=Part(a,32,2,66,96)});
            Controls.Add(panel);
        }
        int y=Height-Pad-ActionHeight;
        Controls.Add(back=new PixelButton(L("Назад","Back"),Purple){BattleFace=Purple,Bounds=new(Pad,y,Width/5,ActionHeight)});
        Controls.Add(next=new PixelButton(L("Далее","Next"),Purple){BattleFace=Purple,Bounds=new(Width-Pad-Width/5,y,Width/5,ActionHeight)});
        back.Click+=delegate {offset-=5;Display();};
        next.Click+=delegate {offset+=5;Display();};
        Footer();
        string[] labels=[L("Глава","Chapter"),L("Наследие","Legacy"),L("Мастерство","Mastery"),L("Цепочки","Chains")];
        if(run.OnMarch) labels=[..labels,L("Тактика","Tactics")];
        Tabs(labels,0,i=>
        {
            offset=0;
            rows=(i==3?history:i==4?run.SchoolRows():run.CourtRows(i)).ToArray();
            if(rows.Length==0) rows=[(L("Цепочки","Chains"),L("Здесь появятся начисления за действия в этом бою.","This battle’s score changes will appear here."))];
            Display();
        });
    }
    private void Display()
    {
        for(int i=0;i<5;i++)
        {
            names[i].Parent.Visible=offset+i<rows.Length;
            if(offset+i<rows.Length) (names[i].Text,details[i].Text)=rows[offset+i];
        }
        back.Enabled=offset>0; next.Enabled=offset+5<rows.Length;
        Invalidate(true);
    }
}
