using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;
using static ClassicChess.RogueRun;

namespace ClassicChess;

internal sealed class ScoreChains
{
    internal record Step(string Name,decimal Amount,string Unit)
    {
        public string Value => Amount.ToString("+0.####;-0.####;0",Lang.Culture)+Unit;
    }
    private readonly List<(int turn,Step[] items)> log=[];
    private Dictionary<string,decimal> previous=[];
    private Dictionary<string,int> tempo=[];
    private int dice,paid;
    private bool paidMarket;
    internal static string Label(RoundScore s) => s.Reason switch
    {
        ScoreReason.Mate=>Lang.Get(s.IsLoss?"Получен мат":"Поставлен мат"),
        ScoreReason.UnusedMoves=>Lang.Get("Оставшиеся ходы"),
        ScoreReason.NearIdeal=>Lang.Get("Близко к идеалу"),
        ScoreReason.Remaining=>Lang.Get("Бонус: ")+PieceName(s.Piece),
        ScoreReason.Shop=>s.ShopLabel??Lang.Get("Герб: ")+PieceName(s.Piece),
        _=>Lang.Get(s.IsLoss?"Потеря: ":"Взятие: ")+PieceName(s.Piece)
    };
    internal Step[] Update(RogueRun run,bool reset)
    {
        var current=run.RoundScores().OrderBy(s=>s.Reason==ScoreReason.Shop?1:0)
            .GroupBy(Label).ToDictionary(g=>g.Key,g=>g.Sum(s=>s.Points));
        var moves=run.MarketTempo().Where(b=>b.Moves>0).GroupBy(b=>b.Ware.Name)
            .ToDictionary(g=>g.Key,g=>g.Sum(b=>b.Moves));
        foreach(var f in run.Flags)
        {
            if(f.Type==Standard.Time && run.FlagTrigger(f.Type)>=0) moves[FlagName(f.Type)]=f.Level;
        }
        if(run.PairTriggered(1)) moves[L("Время и Магия","Time + Magic")]=1;
        var steps=new List<Step>();
        if(reset) log.Clear();
        else
        {
            foreach(var key in current.Keys.Union(previous.Keys))
            {
                decimal diff=current.GetValueOrDefault(key)-previous.GetValueOrDefault(key);
                if(diff!=0) steps.Add(new(key,diff,""));
            }
            foreach(var (name,amount) in moves)
            {
                int gain=amount-tempo.GetValueOrDefault(name);
                if(gain>0) steps.Add(new(name,gain,L(" х."," mv")));
            }
            if(run.Outcome!=RoundOutcome.None && !paidMarket)
                foreach(var b in run.BazaarBonuses().Where(b=>b.Coins>0))
                    steps.Add(new(b.Ware.Name,b.Coins,L(" мон."," g")));
            if(run.UsedDice.Count>dice)
            {
                var die=Bazaar.Dice[run.UsedDice[^1].Id-1];
                if(steps.All(s=>s.Name!=die.Name))
                    steps.Add(new(die.Name,1,L(" куб."," die")));
            }
            if(!paidMarket && run.Outcome!=RoundOutcome.None && run.FlagTrigger(Standard.Treasury)>=0)
                steps.Add(new(FlagName(Standard.Treasury),run.Flag(Standard.Treasury).Level,L(" мон."," g")));
            if(!paidMarket && run.Outcome!=RoundOutcome.None)
            {
                if(run.PairTriggered(0)) steps.Add(new(L("Казна и Война","Treasury + War"),2,L(" мон."," g")));
                if(run.RoadCoins>0) steps.Add(new(run.Roads()[run.Road-1].Name,run.RoadCoins,L(" мон."," g")));
                if(run.GreedCoins>0) steps.Add(new(Inscription(Edition.Greed).Name,run.GreedCoins,L(" мон."," g")));
            }
            if(run.ContractPay>paid)
                steps.Add(new(run.CourtButton,run.ContractPay,L(" мон."," g")));
        }
        paid=run.ContractPay;
        tempo=moves;
        paidMarket=run.Outcome!=RoundOutcome.None;
        dice=run.UsedDice.Count;
        previous=current;
        var result=steps.ToArray();
        if(result.Length>0)
        {
            log.Insert(0,(run.Played,result));
            if(log.Count>64) log.RemoveAt(log.Count-1);
        }
        return result;
    }
    internal IEnumerable<(string,string)> History()
    {
        foreach(var entry in log)
        {
            for(int i=0;i<entry.items.Length;i+=3)
                yield return (L("Ход ","Move ")+entry.turn+"   ·   "+(1+i/3)+"/"+((entry.items.Length+2)/3),
                    string.Join("   ·   ",entry.items.Skip(i).Take(3).Select(s=>s.Name+" "+s.Value)));
        }
    }
}

internal sealed partial class ChessWindow
{
    private readonly PixelButton courtBook=new("",Mint){BattleFace=RGB(0x235855),Visible=false};
    private readonly ScoreChains chains=new();
    private ScoreChains.Step[] burst=[];
    private long chainAt=-1,contractAt=-1;
    private void UpdateCourtButton()
    {
        rooms.Forks=run.OnMarch;
        standards.Visible=run.OnMarch && !run.InShop;
        standards.Enabled=!run.ComputerTurn;
        bool rally=run.ReserveReady && run.Flags.Any(f=>run.CanRally(f.Square));
        standards.BattleFace=rally?Gold:Purple;
        standards.Text=rally?L("Резерв","Reserve"):L("Знамёна","Banners")+" "+run.Flags.Count+"/"+run.FlagCapacity;
        gearTip.SetToolTip(standards,rally?L("Призови пешку на своё знамя.","Rally a pawn to a banner."):
            L("Первое знамя бесплатно. После потери вызови пешку на знамя на своей половине.","First banner free. After a loss, rally a pawn to a home banner."));
        board.Standards=run.OnMarch?run:null;
        courtBook.Visible=run.CrownActive && !run.InShop;
        if(!courtBook.Visible) return;
        var label=run.CourtButton;
        if(lastBattle==game && courtBook.Text!=label)
            contractAt=battleMotion.Play(740,GraphicEffects.Battle);
        courtBook.Text=label;
        courtBook.Enabled=!run.ComputerTurn;
        courtBook.AccessibleName=label;
        gearTip.SetToolTip(courtBook,run.QuestStatus+"\n"+L("Глава · Трофеи · Мастерство · Цепочки · Школа","Chapter · Trophies · Mastery · Chains · School"));
    }
    private void TrackChain(bool reset)
    {
        if(reset){chainAt=contractAt=-1;burst=[];}
        if(!run.CrownActive || run.InShop) return;
        TrackMarch(reset);
        var steps=chains.Update(run,reset);
        if(steps.Length==0) return;
        burst=steps;
        chainAt=battleMotion.Play(1600,GraphicEffects.Battle);
        if(burst.Length>=3 && chainAt>=0) GameAudio.Play(AudioCue.Upgrade);
    }
    private void DrawChain(Graphics g)
    {
        DrawMarch(g);
        long progress=battleMotion.Age(contractAt);
        if(courtBook.Visible && progress is >=0 and <740)
        {
            var c=courtBook.Bounds;
            c.Offset(sidebar.Left,sidebar.Top);
            UiMotion.Shine(g,c,progress/480f,Mint,100);
            UiMotion.Sparks(g,c.Right-6,c.Top+4,Y(40),progress/740f,Gold);
        }
        long age=battleMotion.Age(chainAt);
        if(age<0 || age>=1590 || burst.Length==0) return;
        int n=burst.Length;
        int spacing=Math.Min(165,780/n);
        int last=(n-1)*spacing;
        float hold=UiMotion.Ease(age/115f)*(1-UiMotion.Ease((age-last-560)/250f));
        if(hold<=0) return;
        int line=Math.Max(17,Y(52)),k=Math.Max(2,Y(5));
        int w=ledger.Width, x=treasury.Left+ledger.Left+(int)((1-hold)*w);
        int count=Math.Min(n,4);
        int y=Y(424);
        int h=(count+2)*line;
        var r=new Rectangle(x,y,w,h);
        Color tint=n>=5?RGB(0xe4a3ff):n>=3?Gold:Mint;
        Box(g,r,RGB(0x21142e),2*k,tint,2);
        Title(g,n>1?L("Цепочка  ·  ","Chain  ·  ")+n:L("Действие","Action"),new(x+k,y,w-2*k,line),line*2/5,tint);
        int shown=Math.Min(n,1+(int)age/spacing),first=Math.Max(0,shown-count);
        for(int i=first;i<shown;i++)
        {
            var step=burst[i];
            float t=UiMotion.Ease((age-i*spacing)/140f);
            int top=y+(i-first+1)*line;
            int dx=(int)((1-t)*k*4);
            var row=new Rectangle(x+k,top,w-2*k,line-2);
            var color=step.Amount<0?Royal.Rose:tint;
            Box(g,row,Color.FromArgb((int)(24+50*UiMotion.Pulse(t)),color),k);
            Title(g,step.Name,new(row.Left+k+dx,top,row.Width*2/3-k-dx,line),line/3,Ink,-1);
            Title(g,step.Value,new(row.Left+row.Width*2/3,top,row.Width/3-k,line),line*2/5,color,1);
            if(t<1 && (relics.Source(step.Name) ??
                (Bazaar.Dice.Any(d=>d.Name==step.Name)?UiMotion.Center(bagButton.Bounds):
                 Bazaar.Gambits.Any(d=>d.Name==step.Name)?UiMotion.Center(courtBook.Bounds)+new Size(sidebar.Left,sidebar.Top):null)) is Point source)
            {
                UiMotion.Glow(g,source.X,source.Y,Y(100),Gold,.65f*UiMotion.Pulse(t));
                UiMotion.Trace(g,source,new(row.Left,top+line/2),k,t,Gold);
            }
        }
        decimal pts=burst.Take(shown).Where(s=>s.Unit=="").Sum(s=>s.Amount);
        Title(g,pts!=0?pts.ToString("+0.####;-0.####",Lang.Culture):L("Применено","Applied"),
            new(x,y+h-line,w,line),line/2,pts<0?Royal.Rose:Gold);
        var dest=UiMotion.Center(ledger.PointsBox);
        dest.Offset(treasury.Left+ledger.Left,treasury.Top+ledger.Top);
        float flight=(age-last-100)/340f;
        UiMotion.Trace(g,new(x+w/2,y),dest,k,UiMotion.Ease(flight),tint);
        UiMotion.Sparks(g,dest.X,dest.Y,k*(6+Math.Min(n,6)),(age-last-340)/380f,tint,Math.Min(26,7+n*3));
    }
}
