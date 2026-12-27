using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;

namespace ClassicChess;

internal enum Edition { Plain, Gold, Fire, Sapphire, Prism, Living, Royal, Blood, Candle, Greed, Veil, Vow, LastStand }
internal enum Standard { Treasury, War, Time, Glory, Sacrifice, Guard, Magic, Command }
internal readonly record struct Ensign(Standard Type,int Square,int Level);
internal readonly record struct Feat(int Id,int Square,int Ply);

internal sealed partial class RogueRun
{
    // One row stores only durable decisions. Board events are reconstructed from the move log.
    private sealed class March
    {
        internal int Road;
        internal bool Lesson;
        internal readonly int[] Books=new int[10];
        internal readonly Edition[] Print=new Edition[21];
        internal readonly List<Ensign> Flags=[];
        internal string Pack() => string.Join(",",new[]{Road,Lesson?1:0}.Concat(Books)
            .Concat(Print.Skip(1).Select(e=>(int)e)).Concat(Flags.SelectMany(f=>new[]{(int)f.Type,f.Square,f.Level}))
            .Select(i=>i.ToString(CultureInfo.InvariantCulture)));
    }
    private March march;
    internal bool OnMarch => march!=null;
    internal string MarchData => march?.Pack();
    internal int FlagCapacity => Math.Min(5,2+BossWins);
    internal IReadOnlyList<Ensign> Flags => march?.Flags ?? (IReadOnlyList<Ensign>)Array.Empty<Ensign>();
    internal bool Fork => Round%10 is 3 or 7;
    internal int Road => march?.Road??0;
    internal int BookRank(int i) => 1+(march?.Books[i]??0);

    internal bool ReadMarch(string data)
    {
        if(!CrownActive || data==null || data.Length>256) return false;
        string[] fields=data.Split(',');
        if(fields.Length<32 || (fields.Length-32)%3!=0 || fields.Length>32+3*FlagCapacity) return false;
        int k=0;
        int Next(int max)
        {
            if(!int.TryParse(fields[k++],NumberStyles.None,CultureInfo.InvariantCulture,out int n) || n>max)
                throw new FormatException();
            return n;
        }
        var state=new March{Road=Next(Fork?3:0),Lesson=Next(Round%10 is 4 or 8?1:0)==1};
        for(int i=0;i<10;i++) state.Books[i]=Next(4);
        if(state.Lesson && (state.Books.All(i=>i==4) || LastOutcome!=RoundOutcome.Win)) return false;
        for(int i=1;i<=20;i++)
        {
            state.Print[i]=(Edition)Next((int)Edition.LastStand);
            if(state.Print[i]!=Edition.Plain && !gambits.ContainsKey(i)) return false;
        }
        while(k<fields.Length)
        {
            var f=new Ensign((Standard)Next(7),Next(Game.InitialPosition.SquareCount-1),Next(3));
            if(f.Level<1 || state.Flags.Any(x=>x.Square==f.Square || x.Type==f.Type)) return false;
            state.Flags.Add(f);
        }
        march=state;
        return true;
    }

    private void EndMarch(bool won)
    {
        if(!CrownActive) return;
        // An older save keeps its original rules until that battle is fully settled.
        march??=new();
        ReservePly=ReserveSquare=-1;
        march.Lesson=won && Road>=2 && march.Books.Any(i=>i<4);
        march.Road=0;
        for(int i=1;i<=20;i++) if(!gambits.ContainsKey(i)) march.Print[i]=Edition.Plain;
    }

    private bool LibraryFull=>march!=null && march.Books.All(i=>i==4);
    internal int RoadCoins=>WonRound?((Road==3?10:0)+(Road>=2 && LibraryFull?6:0)):0;
    internal CrownCard[] Roads() => [
        new(1,L("Королевский тракт","King’s road"),L("Спокойный путь. В этом бою у тебя два дополнительных хода.","Safe passage. You have two extra moves this battle."),L("+2 хода","+2 moves")),
        new(2,L("Школа тактики","Tactics school"),L("Лимит меньше на три хода.","Lose three moves."),LibraryFull?L("Победа · 6 монет","Win · 6 coins"):L("Книга за победу","Book on victory"),1),
        new(3,L("Вражеская крепость","Enemy fortress"),L("Лимит меньше на шесть ходов. Каждая потеря стоит ещё 40 очков.","Lose six moves. Every lost piece costs another 40 points."),LibraryFull?L("Победа · 16 монет","Win · 16 coins"):L("Книга и 10 монет за победу","Win a book and 10 coins"),2)
    ];
    private int RoadTime => Road switch {1=>2,2=>-3,3=>-6,_=>0};
    internal static string Technique(int i) => i switch
    {
        0=>L("Вилка","Fork"),1=>L("Королевская вилка","Royal fork"),2=>L("Связка","Pin"),
        3=>L("Вскрытый шах","Discovered check"),4=>L("Двойной шах","Double check"),
        5=>L("Превращение","Promotion"),6=>L("Мат пешкой","Pawn mate"),
        7=>L("Ответный удар","Recapture"),8=>L("Спёртый мат","Smothered mate"),
        _=>L("Мат после жертвы","Sacrificial mate")
    };
    internal static string LessonText(int id) => id switch
    {
        0=>L("Одной фигурой создай угрозу двум фигурам старше пешки.","Attack two non-pawns with one piece."),
        1=>L("Одновременно атакуй короля и ферзя.","Attack the king and queen at once."),
        2=>L("Свяжи фигуру на линии между своей дальнобойной фигурой и королём.","Pin a piece to its king with a slider."),
        3=>L("Открой шах другой своей фигурой.","Move away to uncover another piece’s check."),
        4=>L("Объяви шах двумя фигурами сразу.","Check with two pieces at once."),
        5=>L("Проведи пешку до превращения.","Promote a pawn."),
        6=>L("Поставь мат шахом пешки.","Deliver mate with a pawn."),
        7=>L("Сразу возьми фигуру, взявшую твоего бойца.","Immediately capture the piece that took your ally."),
        8=>L("Мат конём, когда все соседние клетки короля заняты его армией.","Knight mate when allies surround the king."),
        _=>L("Поставь мат в течение двух своих ходов после потери ладьи или ферзя.","Mate within two moves of losing a rook or queen.")
    };
    private static readonly int[] Tuition=[40,100,30,70,120,60,200,45,300,250];
    internal int TechniqueScore(int i) => Tuition[i]*(4+march.Books[i]*2)/4;
    private CrownCard[] Lessons()
    {
        var random=new Random(unchecked(Seed*5737+Round*7919));
        return Enumerable.Range(0,10).Where(i=>march.Books[i]<4).OrderBy(_=>random.Next()).Take(3)
            .Select(i=>new CrownCard(i,Technique(i),LessonText(i),L("Ур. ","Lv. ")+(BookRank(i)+1)+"   ·   "+TechniqueScore(i)+" → "+(Tuition[i]*(6+march.Books[i]*2)/4),i%3)).ToArray();
    }
    internal IEnumerable<(string,string)> SchoolRows()
    {
        yield return (L("Библиотека","Library"),L("Каждый приём один раз за бой. Книги за победу в школе или крепости повышают уровень до V.","Once per technique per battle. Win at school or fortress to upgrade a technique up to V."));
        for(int i=0;i<10;i++)
            yield return (Technique(i)+"  "+BookRank(i)+" · +"+TechniqueScore(i),LessonText(i));
    }

    // One deterministic foil and one cursed variant per four-card shelf, independent of price or inventory changes.
    internal Edition PrintFor(int id,int shelfIndex=-1)
    {
        if(!OnMarch) return Edition.Plain;
        if(gambits.ContainsKey(id) || shelfIndex<0) return march.Print[id];
        var random=new Random(unchecked(Seed*167+Round*739+Equipment.ShopRefreshes*3061));
        int foil=random.Next(4),curse=(foil+1+random.Next(3))%4;
        if(shelfIndex==curse) return (Edition)random.Next((int)Edition.Blood,(int)Edition.LastStand+1);
        if(shelfIndex!=foil) return Edition.Plain;
        int roll=random.Next(100);
        return roll switch { <26=>Edition.Gold,<50=>Edition.Fire,<69=>Edition.Sapphire,<84=>Edition.Prism,<97=>Edition.Living,_=>Edition.Royal };
    }
    internal static (string Name,string Body) Inscription(Edition e) => e switch
    {
        Edition.Gold=>(L("Золотой","Gold"),L("+1 монета при выплате гамбита.","+1 coin on payout.")),
        Edition.Fire=>(L("Пылающий","Blazing"),L("+35 очков при выплате гамбита.","+35 points on payout.")),
        Edition.Sapphire=>(L("Сапфировый","Sapphire"),L("+1 ход в начале боя.","+1 move at battle start.")),
        Edition.Prism=>(L("Призматический","Prismatic"),L("+50% к очкам гамбита, минимум +25 при выплате.","+50% gambit points, minimum +25 on payout.")),
        Edition.Living=>(L("Живой","Living"),L("Двойной прогресс мастерства.","Double mastery progress.")),
        Edition.Royal=>(L("Королевский","Royal"),L("+50 очков и 2 монеты при выплате.","+50 points and 2 coins on payout.")),
        Edition.Blood=>(L("Кровавый договор","Blood pact"),L("+60 за взятие, −90 за потерю.","+60 per capture, −90 per loss.")),
        Edition.Candle=>(L("Последняя свеча","Last candle"),L("−5 ходов. За победу +240 очков.","−5 moves. +240 points on victory.")),
        Edition.Greed=>(L("Алчность","Greed"),L("−3 хода. За победу +5 монет.","−3 moves. +5 coins on victory.")),
        Edition.Veil=>(L("Слепая вера","Blind faith"),L("Туман. За победу без раскрытия +300.","Fog. +300 for winning without revealing.")),
        Edition.Vow=>(L("Безумная ставка","Wild wager"),L("Победа без потерь +350. Любая потеря −120 один раз.","Flawless win +350. Any loss −120 once.")),
        Edition.LastStand=>(L("Тяжесть короны","Heavy crown"),L("−2 хода. +90 за шах, до трёх раз.","−2 moves. +90 per check, three times.")),
        _=>("","")
    };
    private int Copies(Edition e) => march==null?0:march.Print.Count(v=>v==e);
    private static int Surcharge(Edition e) => e switch { Edition.Plain=>0,Edition.Royal=>5,>=Edition.Blood=>-1,_=>2 };
    private Edition OfferPrint(Ware ware) => !OnMarch || !InShop?Edition.Plain:PrintFor(ware.Id,Array.IndexOf(Shelf(false),ware));
    private int XPIncrement(int id) => PrintFor(id)==Edition.Living?2:1;
    private void PrintBonus(int id,ref int score,ref int coins)
    {
        if(!OnMarch || score+coins<=0) return;
        switch(PrintFor(id))
        {
            case Edition.Gold:coins++;break;
            case Edition.Fire:score+=35;break;
            case Edition.Prism:score+=Math.Max(25,score/2);break;
            case Edition.Royal:score+=50;coins+=2;break;
        }
    }
    private int PrintTime => Copies(Edition.Sapphire)-5*Copies(Edition.Candle)-3*Copies(Edition.Greed)-2*Copies(Edition.LastStand);
    internal IEnumerable<(string,string)> MarchRows()
    {
        if(Road>0) yield return (Roads()[Road-1].Name,Roads()[Road-1].Body+" "+Roads()[Road-1].Prize);
        foreach(int id in gambits.Keys.OrderBy(i=>i))
        {
            var e=PrintFor(id);
            if(e!=Edition.Plain)
            {
                var text=Inscription(e);
                yield return (text.Name+" · "+Bazaar.Gambits[id-1].Name,text.Body);
            }
        }
        foreach(var f in Flags) yield return (FlagName(f.Type)+" "+SquareName(f.Square),FlagText(f.Type,f.Level));
    }
}
