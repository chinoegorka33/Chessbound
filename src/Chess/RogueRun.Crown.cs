using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClassicChess;

internal enum Decree { None, Contract, Audience, Trophy, Talent, Evolution, Fork, Lesson }
internal record CrownCard(int Id,string Name,string Body,string Prize,int Grade=0);
internal record Monarch(string Name,string Rule,string Goal,string Relic,string Effect,string Motto);

internal sealed partial class RogueRun
{
    internal static string L(string ru,string en) => Lang.Code=="ru" ? ru : en;
    // Only the state at the entrance to a battle is stored. In-battle progress is derived from the replay.
    private sealed class CourtState
    {
        internal int Offer, Quest, Count, Audience, Loot, Training, Momentum;
        internal readonly int[] Relics=new int[3], Skills=new int[7], XP=new int[21], Paths=new int[21];
        internal string Pack() => string.Join(",",new[]{Offer,Quest,Count,Audience,Loot,Training,Momentum}
            .Concat(Relics).Concat(Skills).Concat(XP).Concat(Paths).Select(i=>i.ToString(CultureInfo.InvariantCulture)));
        internal static CourtState Read(string data,int round,HeroPath hero)
        {
            if(data==null || data.Length>256) throw new FormatException();
            var values=data.Split(',');
            int p=0;
            int Next(int max)
            {
                if(p>=values.Length || !int.TryParse(values[p++],NumberStyles.None,CultureInfo.InvariantCulture,out int n) || n>max)
                    throw new FormatException();
                return n;
            }
            var s=new CourtState { Offer=Next(round),Quest=Next(23),Count=Next(10),Audience=Next(round),Loot=Next(24),Training=Next(1),Momentum=Next(2) };
            for(int i=0;i<3;i++) s.Relics[i]=Next(24);
            for(int i=0;i<7;i++) s.Skills[i]=Next(3);
            for(int i=0;i<21;i++) s.XP[i]=Next(14);
            for(int i=0;i<21;i++) s.Paths[i]=Next(2);
            var ids=s.Relics.Where(x=>x!=0).Select(Key).ToArray();
            if(p!=values.Length || ids.Distinct().Count()!=ids.Length || s.Skills.Count(x=>x>0)>4 ||
               hero==HeroPath.None && (s.Skills.Sum()>0 || s.Training>0) ||
               s.Paths.Where((v,i)=>v!=0 && s.XP[i]!=14).Any() || s.XP[0]!=0 ||
               s.Quest>0 && (s.Offer==0 || s.Offer%5!=1 || round>s.Offer+4 || s.Count>=Target(s.Quest)) ||
               (s.Loot>0 || s.Training>0) && round%10!=1) throw new FormatException();
            return s;
        }
    }
    private CourtState court;
    internal bool CrownActive => court!=null;
    internal string CrownData => court?.Pack();
    private void StartCourt() { if(SharedChallenges && !CrownActive) court=new(); }
    private static int Key(int relic) => relic==0 ? 0 : (relic-1)%12+1;
    internal int BossIdAt(int battle) => 1+(int)(((uint)Seed%12 + (battle-1)/10*5L)%12);
    internal int Lord => CrownActive && IsBoss ? BossIdAt(Round) : 0;
    internal bool RoyalFog => Lord==2 || Copies(Edition.Veil)>0 || HasMutator(RunMutator.Fog);
    internal bool RoyalMask => Lord==10 || HasMutator(RunMutator.Disguise);
    private int Relic(int id)
    {
        int value=court?.Relics.FirstOrDefault(x=>Key(x)==id)??0;
        return value==0 ? 0 : value>12 ? 2 : 1;
    }
    private int Skill(HeroPath hero,int index) => Hero==hero && CrownActive ? court.Skills[index] : 0;
    internal int Mastery(int id) => (court?.XP[id]??0) switch { >=14=>5,>=9=>4,>=5=>3,>=2=>2,_=>1 };

    private int NextEvolution => Enumerable.Range(1,20).FirstOrDefault(i=>court.XP[i]==14 && court.Paths[i]==0);
    internal string MasteryLabel(int id)
    {
        if(!CrownActive) return "";
        int n=Mastery(id);
        return L("Мастерство ","Mastery ")+new[]{"","I","II","III","IV","V"}[n]+"  ·  "+
            (n==5 ? PathName(court.Paths[id]) : court.XP[id]+"/"+new[]{0,2,5,9,14}[n]);
    }
    private string PathName(int path) => path==1 ? L("Слава","Glory") : path==2 ? L("Золото","Gold") : L("Выбор","Choose");
    private void MasteryBonus(int id,ref int score,ref int coins)
    {
        if(!CrownActive || score+coins<=0) return;
        int n=Mastery(id);
        if(n>=2) score+=n>=4 ? 40 : 20;
        if(n>=3) coins++;
        if(court.Paths[id]==1) score+=Math.Max(50,score/2);
        if(court.Paths[id]==2) coins+=3;
    }
    private IEnumerable<int> Triggered() => BazaarBonuses()
        .Where(b=>ReferenceEquals(b.Ware,Bazaar.Gambits.ElementAtOrDefault(b.Ware.Id-1)) && b.Points+b.Coins>0)
        .Select(b=>b.Ware.Id);
    internal Decree PendingDecree
    {
        get
        {
            if(!CrownActive || Outcome!=RoundOutcome.None || Game.Moves.Count!=0 || HeroUsed || usedDice.Count!=0) return Decree.None;
            if(court.Loot>0) return Decree.Trophy;
            if(court.Training>0) return Decree.Talent;
            if(NextEvolution>0) return Decree.Evolution;
            if(march?.Lesson==true) return Decree.Lesson;
            if(InShop || PendingCouncil || PendingForge || PendingStrategy) return Decree.None;
            if(OnMarch && Fork && Road==0) return Decree.Fork;
            if(Round%5==1 && court.Offer!=Round) return Decree.Contract;
            if(Lord>0 && court.Audience!=Round) return Decree.Audience;
            return Decree.None;
        }
    }

    private static int Target(int id) => id switch
    {
        1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 10 or 11 or 13 or 14 or 17 or 20 or 21 or 22 or 23 => 2,
        12 or 15 => 3, 16=>4, _=>1
    };
    private static int Bounty(int id) => id switch { 0=>0, 1 or 2 or 3 or 4 or 5=>9, 6 or 7 or 8 or 9 or 10 or >=19=>12, 11 or 12 or 13 or 14=>7, _=>16 };
    private CrownCard Contract(int id)
    {
        (string title,string detail)=id switch
        {
            1=>(L("Пехота","Infantry"),L("Два взятия пешкой.","Capture twice with pawns.")),
            2=>(L("Конная гвардия","Cavalry"),L("Два взятия конём.","Capture twice with knights.")),
            3=>(L("Диагональ","Diagonal"),L("Два взятия слоном.","Capture twice with bishops.")),
            4=>(L("Осадный полк","Siege corps"),L("Два взятия ладьёй.","Capture twice with rooks.")),
            5=>(L("Первый советник","First advisor"),L("Два взятия ферзём.","Capture twice with queens.")),
            6=>(L("Глаза во тьме","Night watch"),L("Две победы в тумане без «Дневного света».","Win twice in fog without Daylight.")),
            7=>(L("Маскарад","Masquerade"),L("Две победы при маскировке без потерь.","Win twice in disguise without losses.")),
            8=>(L("Через завалы","Through rubble"),L("Две победы среди камней без «Кирки».","Win twice among rocks without a Pickaxe.")),
            9=>(L("Последняя минута","Last minute"),L("Две победы с запасом от трёх ходов.","Win twice with at least three moves left.")),
            10=>(L("Шумный двор","Noisy court"),L("Две победы с утками без потерь.","Win twice with ducks and no losses.")),
            11=>(L("Верная служба","Loyal service"),L("Одержи две победы.","Win two battles.")),
            12=>(L("Военная добыча","Spoils"),L("Возьми три фигуры.","Capture three pieces.")),
            13=>(L("Натиск","Pressure"),L("Дважды объяви шах.","Give check twice.")),
            14=>(L("Личный пример","Lead by example"),L("Примени способность героя в двух боях.","Use your hero power in two battles.")),
            15=>(L("Железный строй","Iron ranks"),L("Три победы без потерь.","Win three battles without losses.")),
            16=>(L("Верность трону","Loyal to the throne"),L("Выиграй четыре боя.","Win four battles.")),
            17=>(L("Молниеносная война","Blitz"),L("Две победы за пять ходов или быстрее.","Win twice in five moves or less.")),
            19=>(L("Две короны","Two crowns"),L("Возьми короля-двойника и победи босса.","Capture the decoy king and defeat the boss.")),
            20=>(L("Прорыв блокады","Breakthrough"),L("Возьми две нейтральные пешки.","Capture two neutral pawns.")),
            21=>(L("Береги отряд","Guard the ranks"),L("Две победы с потерей не более одного бойца в каждой.","Two wins with at most one loss each.")),
            22=>(L("Военная казна","War chest"),L("Две победы без покупки арканов к этим боям.","Win twice without buying arcana for those battles.")),
            23=>(L("На краю","On the brink"),L("Две победы на последней жизни с запасом пяти ходов.","Win twice on your last life with five moves left.")),
            _=>(L("Цареубийца","Kingslayer"),L("Победи босса без потерь.","Beat the boss without losses."))
        };
        string extra=ChallengeQuest(id)?L(" · +2 хода в след. бою"," · +2 moves next battle"):"";
        return new(id,title,detail,"+"+Lang.CoinAmount(Bounty(id))+extra,id is >=15 and <=18?2:id<=10 || id>=19?1:0);
    }
    private static bool ChallengeQuest(int id) => id is >=6 and <=10 or >=19;
    private CrownCard[] Contracts()
    {
        var rng=new Random(unchecked(Seed*31+Round*7919+DraftRollsUsed));
        var army=Enumerable.Range(0,Game.InitialPosition.SquareCount).Select(i=>Game.InitialPosition[i]).Where(k=>k>=1&&k<=5).Distinct().ToList();
        var rules=new[]{RunMutator.Fog,RunMutator.Disguise,RunMutator.Stones,RunMutator.ShortClock,RunMutator.Duck};
        var challenges=Enumerable.Range(0,5).Where(i=>HasMutator(rules[i])).Select(i=>6+i).ToList();
        if(Round%10==6 && HasMutator(RunMutator.EnemyKnight)) challenges.Add(19);
        if(HasMutator(RunMutator.EnemyPawns)) challenges.Add(20);
        if(HasMutator(RunMutator.CostlyLoss)) challenges.Add(21);
        if(HasMutator(RunMutator.WinTax)) challenges.Add(22);
        if(HasMutator(RunMutator.OneLife)) challenges.Add(23);
        int a=army.Count>0?army[rng.Next(army.Count)]:11;
        int b=challenges.Count>0?challenges[rng.Next(challenges.Count)]:rng.Next(a==11?12:11,Hero==HeroPath.None?14:15);
        return [Contract(a),Contract(b),Contract(rng.Next(15,Round%10==6?19:18))];
    }
    private bool Clean => BattleLog.Losses.Length==0;
    private int Checks => MovesFrom().Count(GivesCheck);
    private int ProgressNow(int id) => id switch
    {
        >=1 and <=5 => Takes((Kind)id),
        6=>WonRound && !Revealed ? 1:0,
        7 or 10 or 15=>WonRound && Clean ? 1:0,
        8=>WonRound && !usedDice.Any(d=>d.Id==7)?1:0,
        9=>WonRound && Remaining>=3?1:0,
        11 or 16=>WonRound?1:0,12=>BattleLog.Captures.Length,13=>Checks,14=>HeroUsed?1:0,
        17=>WonRound && Played<=5?1:0,18=>IsBoss && WonRound && Clean?1:0,
        19=>IsBoss && WonRound && BattleLog.Captures.Any(m=>m.Captured==Kind.DecoyKing)?1:0,
        20=>MovesFrom().Count(i=>Game.BeforeMoves[i].ObstacleAt(Game.Moves[i].To)==Obstacle.NeutralPawn),
        21=>WonRound && BattleLog.Losses.Length<=1?1:0,22=>WonRound && Purchased==ShopItem.None?1:0,
        23=>WonRound && LivesBeforeRound==1 && Remaining>=5?1:0,_=>0
    };
    private int Quest => court?.Quest??0;
    private int Done => Quest==0?0:Math.Min(Target(Quest),court.Count+ProgressNow(Quest));
    private bool Fulfilled => Quest>0 && Done>=Target(Quest);
    internal string ContractReceipt => ContractPay>0?L("Контракт выполнен  ","Contract complete  ")+Contract(Quest).Prize:"";
    internal string CourtButton => Quest==0 ? L("Двор короны","Royal court") :
        (Fulfilled?"+ ":"")+Contract(Quest).Name+"  "+Done+"/"+Target(Quest);
    internal string QuestStatus => Quest==0 ? L("Следующий выбор в бою ","Next offer in battle ")+(Round+(5-(Round-1)%5)) :
        Contract(Quest).Body+"  "+Done+"/"+Target(Quest)+"  ·  "+L("до боя ","through battle ")+(court.Offer+4)+"  ·  "+Contract(Quest).Prize;

    internal static Monarch Boss(int id) => id switch
    {
        1=>new(L("Железный регент","Iron Regent"),L("−20 очков за каждое взятие.","−20 points per capture."),L("Победи без потерь.","Win without losses."),L("Щит регента","Regent's shield"),L("+50 за победу без потерь","+50 for a flawless win"),L("Сталь помнит каждый удар.","Steel remembers every blow.")),
        2=>new(L("Слепой пророк","Blind Prophet"),L("Доску скрывает туман.","Fog blankets the board."),L("Победи без «Дневного света» за 12 ходов.","Win in 12 moves without Daylight."),L("Глаз пророка","Prophet's eye"),L("+30 за первые три шаха","+30 for each of the first three checks"),L("Я слышу шаги твоего короля.","I hear your king approaching.")),
        3=>new(L("Золотой тиран","Golden Tyrant"),L("−2 монеты за потерю, до 6 за бой.","Lose 2 coins per loss, up to 6."),L("Победи без потерь.","Win without losses."),L("Золотая печать","Golden seal"),L("+1 монета за каждые 10 в казне при победе, до 3","+1 per 10 coins on victory, up to 3"),L("У каждой головы есть цена.","Every head has a price.")),
        4=>new(L("Хранитель часов","Timekeeper"),L("Каждый четвёртый ход расходует ещё один.","Every fourth move costs an extra move."),L("Победи с запасом 5 ходов.","Win with 5 moves left."),L("Сломанные часы","Broken clock"),L("+1 ход за каждые 5 ходов, до двух","+1 move every 5 turns, twice"),L("Твои секунды принадлежат мне.","Your seconds belong to me.")),
        5=>new(L("Чёрный всадник","Black Rider"),L("В бой вступает двойник короля.","A decoy king joins the battle."),L("Возьми двойника и победи.","Capture the decoy and win."),L("Вторая корона","Second crown"),L("+70 за первое взятие","+70 for the first capture"),L("Кого из нас ты преследуешь?","Which of us are you chasing?")),
        6=>new(L("Каменный монарх","Stone Monarch"),L("Завалы перекрывают линии атаки.","Stones obstruct attack lines."),L("Победи без «Кирки» за 15 ходов.","Win in 15 turns without a Pickaxe."),L("Каменное сердце","Stone heart"),L("+60 за победу с запасом 5 ходов","+60 for winning with 5 turns left"),L("Проведи войско сквозь гору.","Lead your army through a mountain.")),
        7=>new(L("Шут короны","Court Jester"),L("Каждый кубик снижает лимит на ход.","Each die costs one move."),L("Победи за 10 ходов без кубиков.","Win in 10 turns without dice."),L("Колпак шута","Jester's cap"),L("+45 за каждый кубик","+45 per die"),L("Бросишь кости или дрогнешь?","Will you roll or fold?")),
        8=>new(L("Алый герцог","Scarlet Duke"),L("Каждая потеря отнимает два хода.","Each loss costs two moves."),L("Победи, взяв хотя бы две фигуры.","Win with at least two captures."),L("Алый кубок","Scarlet chalice"),L("+2 монеты за первую потерю","+2 coins for the first loss"),L("За каждого павшего заплатишь временем.","Pay in time for every fallen soldier.")),
        9=>new(L("Архитектор","Architect"),L("Сокращает лимит на 4 хода.","Move budget reduced by 4."),L("Победи за 8 ходов.","Win within 8 moves."),L("Чертёж","Blueprint"),L("+1 ход в начале боя","+1 move at battle start"),L("Здесь нет лишних ходов.","No move is wasted here.")),
        10=>new(L("Зеркальный король","Mirror King"),L("Войско скрыто маскировкой.","The army wears disguises."),L("Победи без способности и раскрытия.","Win without a power or reveal."),L("Осколок зеркала","Mirror shard"),L("+65 за взятия двумя видами фигур","+65 for two kinds of capturers"),L("Выбери, чему верить.","Choose what to believe.")),
        11=>new(L("Безмолвный судья","Silent Judge"),L("Первый шах и способность стоят по 2 хода.","First check and hero power each cost 2 moves."),L("Победи одним шахом, без способности.","Win with one check and no power."),L("Молот судьи","Judge's gavel"),L("+75 за победу без способности","+75 for victory without a power"),L("Тишина дороже золота.","Silence outweighs gold.")),
        12=>new(L("Падший император","Fallen Emperor"),L("Налог тирана и часы хранителя.","Tyrant's tax and Timekeeper's clock."),L("Победи без потерь с запасом 5 ходов.","Win with no losses and 5 moves left."),L("Падшая корона","Fallen crown"),L("+100 за победу над боссом","+100 for defeating a boss"),L("Этот трон уже погубил меня.","This throne has already claimed me.")),
        _=>throw new ArgumentOutOfRangeException(nameof(id))
    };
    internal bool ExtraGoal => Lord switch
    {
        1 or 3=>Clean,2=>!Revealed && Played<=12,4=>Remaining>=5,
        5=>BattleLog.Captures.Any(m=>m.Captured==Kind.DecoyKing),
        6=>Played<=15 && !usedDice.Any(d=>d.Id==7),7=>Played<=10 && usedDice.Count==0,
        8=>BattleLog.Captures.Length>=2,9=>Played<=8,10=>!HeroUsed && !Revealed,
        11=>!HeroUsed && Checks==1,12=>Clean && Remaining>=5,_=>false
    };
    private void RoyalArmy()
    {
        if(Lord!=5 || HasMutator(RunMutator.EnemyKnight)) return;
        if(!AddMutatorPiece(Kind.DecoyKing,-1,0)) encounter.EditEnemy(false,Kind.DecoyKing);
    }
    private int CrownMoves()
    {
        if(!CrownActive || InShop) return 0;
        int penalty=Lord switch
        {
            4 or 12=>Played/4,7=>usedDice.Count,8=>BattleLog.Losses.Length*2,9=>4,
            11=>(HeroUsed?2:0)+(Checks>0?2:0),_=>0
        };
        // A killing check is resolved before a periodic boss tax.
        if(Game.Checkmate && Game.Position.Side<0 && (Lord is 4 or 12 && Played>0 && Played%4==0 || Lord==11 && Checks==1))
            penalty-=Lord==11?2:1;
        return court.Momentum+Relic(9)+Math.Min(2,Played/(Relic(4)==2?4:5))*Math.Min(1,Relic(4))
            +(Hero switch
            {
                HeroPath.Attack when court.Skills[3]>0 && Game.Moves.Any(m=>m.Special==Special.HeroAttack)=>court.Skills[3],
                HeroPath.Marshal when court.Skills[4]>0=>court.Skills[4]*Math.Min(PromotionsMade(),2),
                HeroPath.Defense when court.Skills[5]>0 && HeroUsed=>court.Skills[5],
                HeroPath.Support=>court.Skills[0]*2,
                _=>0
            })-penalty;
    }
    internal int ContractPay => Fulfilled && Outcome!=RoundOutcome.None ? Bounty(Quest) : 0;
    private int CrownCoins()
    {
        if(!CrownActive || Outcome==RoundOutcome.None) return 0;
        int bonus=ContractPay+MarchCoins()+(Clean?0:Relic(8)*2);
        if(Lord is 3 or 12) bonus-=Math.Min(6,2*BattleLog.Losses.Length);
        if(WonRound)
        {
            bonus+=Relic(3)*Math.Min(3,Coins/10);
            if(Clean) bonus+=Skill(HeroPath.Defense,2)*3;
            if(Played<=5) bonus+=Skill(HeroPath.Support,5)*3;
            if(HeroUsed) bonus+=Skill(HeroPath.Marshal,2)*2;
        }
        if(Hero==HeroPath.Attack) bonus+=Skill(HeroPath.Attack,1)*Math.Min(2,Takes(Kind.King));
        return bonus;
    }
    private IEnumerable<RoundScore> CourtScores()
    {
        if(!CrownActive) yield break;
        bool win=WonRound;
        if(Lord==1 && BattleLog.Captures.Length>0) yield return new(Kind.Rook,-20*BattleLog.Captures.Length,Boss(1).Name);
        if(win && Lord>0 && ExtraGoal) yield return new(Kind.King,150,L("Цель босса","Boss objective"));
        foreach(int r in court.Relics)
        {
            if(r==0) continue;
            int id=Key(r);
            int points=id switch
            {
                1 when win && Clean=>50,2=>30*Math.Min(3,Checks),5 when BattleLog.Captures.Length>0=>70,
                6 when win && Remaining>=5=>60,7=>45*usedDice.Count,10 when DistinctTakers()>=2=>65,
                11 when win && !HeroUsed=>75,12 when win && IsBoss=>100,_=>0
            };
            if(points>0) yield return new(Kind.King,points*Relic(id),Boss(id).Relic);
        }
        for(int i=0;i<7;i++)
        {
            if(court.Skills[i]==0) continue;
            int points=(Hero,i) switch
            {
                (HeroPath.Defense,0) when HeroUsed=>60,
                (HeroPath.Defense,1)=>Replies*80,
                (HeroPath.Defense,3) when win && BattleLog.Losses.Length<=1=>75,
                (HeroPath.Defense,4) when win=>15*Enumerable.Range(0,Game.Position.SquareCount).Count(s=>Game.Position[s]>0 && Game.Position[s]!=(int)Kind.King),
                (HeroPath.Defense,6) when win && Clean=>240,
                (HeroPath.Attack,0)=>40*Takes(Kind.King),
                (HeroPath.Attack,2)=>Replies*100,
                (HeroPath.Attack,4)=>125*BattleLog.Captures.Count(m=>m.Captured==Kind.Queen),
                (HeroPath.Attack,5) when win && BattleLog.LastMoveBy(Game.InitialPosition.KingSquare(1))=>200,
                (HeroPath.Attack,6) when Takes(Kind.King)>=2=>280,
                (HeroPath.Support,1) when win=>10*Remaining,
                (HeroPath.Support,2)=>80*MovesFrom().Count(j=>Game.BeforeMoves[j].BonusSquare>=0 && Game.CapturingMoves[j]),
                (HeroPath.Support,3) when win && Remaining==1=>250,
                (HeroPath.Support,4)=>20*Math.Min(3,Checks),
                (HeroPath.Support,6) when win && HeroUsed && Played<=8=>280,
                (HeroPath.Marshal,0) when HeroUsed=>60,
                (HeroPath.Marshal,1)=>110*MovesFrom().Count(j=>Game.BeforeMoves[j].OrderedMove && Game.CapturingMoves[j]),
                (HeroPath.Marshal,3)=>60*Takes(Kind.Knight),
                (HeroPath.Marshal,5)=>40*MovesFrom().Where(j=>GivesCheck(j)).Select(j=>Game.MovedKinds[j]).Distinct().Count(),
                (HeroPath.Marshal,6) when DistinctTakers()>=3=>300,
                _=>0
            };
            if(points>0) yield return new(Kind.King,points*court.Skills[i],Talent(i).Name);
        }
    }

    private CrownCard Talent(int i)
    {
        (string title,string detail)=(((int)Hero-1)*7+i) switch
        {
            0=>(L("Стальная воля","Steel will"),L("+60 очков за применение щита.","+60 points for using your shield.")),
            1=>(L("Ответный удар","Counterstrike"),L("+80 за ответное взятие после потери, дважды за бой.","+80 for a recapture after a loss, twice per battle.")),
            2=>(L("Несокрушимый строй","Iron formation"),L("+3 монеты за победу без потерь.","+3 coins for a flawless win.")),
            3=>(L("Бастион","Bastion"),L("+75 за победу с одной потерей или без потерь.","+75 for victory with at most one loss.")),
            4=>(L("Клятва верности","Loyalty"),L("+15 за каждого уцелевшего бойца при победе, кроме короля.","+15 per surviving ally other than the king on victory.")),
            5=>(L("Второе дыхание","Second wind"),L("Щит возвращает один ход.","Shield returns one move.")),
            6=>(L("Крепость","Fortress"),L("+240 за победу без потерь.","+240 for a flawless victory.")),
            7=>(L("Жажда битвы","Battlelust"),L("+40 за каждое взятие королём.","+40 per king capture.")),
            8=>(L("Кровавый налог","Blood tax"),L("По монете за первые два взятия королём.","One coin for each of the first two king captures.")),
            9=>(L("Ярость","Fury"),L("+100 за ответное взятие после потери, дважды за бой.","+100 per immediate recapture, twice per battle.")),
            10=>(L("Преследование","Pursuit"),L("Прорыв возвращает один ход.","Your power returns one move.")),
            11=>(L("Трофей войны","War prize"),L("+125 за каждого взятого ферзя.","+125 per queen captured.")),
            12=>(L("Палач","Executioner"),L("+200 за победу последним ходом короля.","+200 for winning on a king move.")),
            13=>(L("Берсерк","Berserker"),L("+280 за два взятия королём, раз за бой.","+280 for two king captures, once per battle.")),
            14=>(L("Пески времени","Sands of time"),L("+2 хода в начале боя.","+2 moves at battle start.")),
            15=>(L("Идеальный расчёт","Precision"),L("+10 за каждый оставшийся ход при победе.","+10 per unused move on victory.")),
            16=>(L("Дежавю","Déjà vu"),L("+80 за взятие вторым действием способности.","+80 for a capture on the bonus move.")),
            17=>(L("Точный момент","Just in time"),L("+250 за победу с одним ходом в запасе.","+250 for winning with one move left.")),
            18=>(L("Хронограф","Chronograph"),L("+20 за каждый из первых трёх шахов.","+20 for each of your first three checks.")),
            19=>(L("Быстрая победа","Swift victory"),L("+3 монеты за победу за пять ходов или быстрее.","+3 coins for winning in five moves or less.")),
            20=>(L("Остановка времени","Time stop"),L("+280 за победу за восемь ходов после применения способности.","+280 for winning within eight moves using your power.")),
            21=>(L("Лёгкая поступь","Light step"),L("+60 за применение способности.","+60 for activating your power.")),
            22=>(L("Воздушный удар","Air strike"),L("+110 за взятие прыжком Леона.","+110 for capturing with Leon’s jump.")),
            23=>(L("Обходной манёвр","Flank"),L("+2 монеты за победу с применением способности.","+2 coins for winning using your power.")),
            24=>(L("Школа конницы","Riding school"),L("+60 за взятие конём.","+60 per knight capture.")),
            25=>(L("Путь героя","Hero’s path"),L("+1 ход за превращение, дважды за бой.","+1 move per promotion, twice per battle.")),
            26=>(L("Свободный строй","Free formation"),L("+40 за каждый вид фигур, объявивших шах.","+40 per kind of checking piece.")),
            27=>(L("Крылья короны","Royal wings"),L("+300 за взятия тремя видами фигур, раз за бой.","+300 for capturing with three kinds of pieces, once per battle.")),
            _=>throw new ArgumentOutOfRangeException(nameof(i))
        };
        return new(i,title,detail,L("Ранг ","Rank ")+(court.Skills[i]+1),i==6?2:i%2);
    }

    private IEnumerable<int> TalentPool()
    {
        bool full=court.Skills.Count(x=>x>0)>=4;
        return Enumerable.Range(0,7).Where(i=>full ? court.Skills[i] is 1 or 2 :
            court.Skills[i]==0 && !(HeroLevel==1 && (Hero==HeroPath.Support && i==2 || Hero==HeroPath.Marshal && i==1)));
    }
    private static string RelicText(int r) => Boss(Key(r)).Effect+(r<=12?"":Key(r)==4?L(" (каждые 4 вместо 5)"," (every 4 instead of 5)"):"  ×2");
    internal string DecreeTitle => PendingDecree switch
    {
        Decree.Fork=>L("Развилка","Crossroads")+"  ·  "+Lang.Get("Бой")+" "+Round,
        Decree.Lesson=>L("Школа тактики","Tactics school"),
        Decree.Contract=>L("Контракты короны","Crown contracts"),
        Decree.Audience=>Boss(Lord).Name,
        Decree.Talent=>L("Таланты","Talents")+"  ·  "+Heroism.Name(Hero),
        Decree.Trophy=>L("Трофей","Trophy")+"  ·  "+Boss(Key(court.Loot)).Relic,
        Decree.Evolution=>L("Эволюция","Evolution")+"  ·  "+Bazaar.Gambits[NextEvolution-1].Name,
        _=>""
    };
    internal string Caption => PendingDecree switch
    {
        Decree.Fork=>LibraryFull?L("Библиотека заполнена. Вместо книги ты получишь 6 монет.","Library full. Earn 6 coins in place of a book."):L("Путь меняет только этот бой. Книга остаётся до конца забега.","Your road affects this battle. A book lasts for this run."),
        Decree.Lesson=>L("Усиль один приём. Каждый приём засчитывается раз за бой.","Improve one technique. Each scores once per battle."),
        Decree.Contract=>L("Выбери одно задание на бои ","Choose a quest for battles ")+Round+"–"+(Round+4),
        Decree.Audience=>"«"+Boss(Lord).Motto+"»",
        Decree.Talent=>L("Четыре таланта за забег. Каждый новый ранг повторяет эффект.","Four talents per run. Each rank adds the effect again."),
        Decree.Trophy=>court.Relics.Contains(0) || Relic(Key(court.Loot))>0 ?
            L("Трофеи действуют до конца забега. Мест занято ","Trophies last for this run. Slots filled ")+court.Relics.Count(x=>x!=0)+"/3" :
            L("Выбери, что заменить. Новый эффект — ","Choose what to replace. New effect — ")+RelicText(court.Loot),
        Decree.Evolution=>L("Мастерство V   ·   Выбери постоянный эффект на этот забег","Mastery V   ·   Choose a bonus for the rest of this run"),
        _=>""
    };
    internal CrownCard[] DecreeCards()
    {
        switch(PendingDecree)
        {
            case Decree.Fork:return Roads();
            case Decree.Lesson:return Lessons();
            case Decree.Contract:return Contracts();
            case Decree.Talent:
                var rng=new Random(unchecked(Seed*293+Round*97));
                return TalentPool().OrderBy(i=>rng.Next()).Take(3).Select(Talent).ToArray();
            case Decree.Evolution:return [
                new(1,PathName(1),L("Ещё +50% очков гамбита при срабатывании, минимум +50.","An extra 50% of gambit points on trigger, at least +50."),"+50%",2),
                new(2,PathName(2),L("Ещё три монеты за бой, в котором сработал гамбит.","Three extra coins per battle in which the gambit triggers."),"+"+Lang.CoinAmount(3),1)];
            case Decree.Audience:
                var b=Boss(Lord);
                return [new(0,L("Указ босса","Boss rule"),b.Rule,L("Бой ","Battle ")+Round,2),
                    new(1,L("Особая цель","Objective"),b.Goal,L("+150 и усиление","+150 and upgrade"),1),
                    new(2,b.Relic,b.Effect,L("Трофей","Trophy"),0)];
            case Decree.Trophy:
                int match=Array.FindIndex(court.Relics,x=>Key(x)==Key(court.Loot));
                if(match>=0 || court.Relics.Contains(0))
                {
                    int slot=match>=0?match:Array.IndexOf(court.Relics,0);
                    var prize=Boss(Key(court.Loot));
                    return [new(slot,prize.Relic,RelicText(court.Loot),court.Loot>12?L("Усиленный","Enhanced"):L("Трофей","Trophy"),2)];
                }
                return court.Relics.Select((r,i)=>new CrownCard(i,Boss(Key(r)).Relic,RelicText(r),L("Заменить","Replace"),i)).ToArray();
            default:return [];
        }
    }

    internal bool ChooseDecree(int id,Func<bool> save)
    {
        var stage=PendingDecree;
        if(stage==Decree.None || !(id==-1 && stage is Decree.Contract or Decree.Trophy) && !DecreeCards().Any(c=>c.Id==id)) return false;
        int coins=Coins;
        string original=CrownData;
        switch(stage)
        {
            case Decree.Fork:march.Road=id;break;
            case Decree.Lesson:march.Lesson=false; march.Books[id]++;break;
            case Decree.Contract:court.Offer=Round; court.Quest=Math.Max(0,id); court.Count=0; break;
            case Decree.Audience:court.Audience=Round;break;
            case Decree.Trophy:
                if(id<0) Coins=Math.Min(MaxCoins,Coins+15);
                else court.Relics[id]=court.Loot;
                court.Loot=0;
                break;
            case Decree.Talent:court.Skills[id]++;court.Training=0;break;
            case Decree.Evolution:court.Paths[NextEvolution]=id;break;
        }
        if(save()) return true;
        Coins=coins;
        if(stage==Decree.Fork) march.Road=0;
        if(stage==Decree.Lesson){march.Lesson=true; march.Books[id]--;}
        court=CourtState.Read(original,Round,Hero);
        return false;
    }

    private void SettleCourt()
    {
        if(!CrownActive) return;
        // Take all snapshots before mutating mastery or expiring one-battle purchases.
        var earned=Triggered().ToArray();
        int momentum=Fulfilled && ChallengeQuest(Quest)?2:0;
        if(Quest>0)
        {
            court.Count=Done;
            if(court.Count>=Target(Quest) || Round>=court.Offer+4) court.Quest=court.Count=0;
        }
        foreach(int id in earned) court.XP[id]=Math.Min(14,court.XP[id]+XPIncrement(id));
        bool bossWin=Lord>0 && WonRound;
        bool enhanced=bossWin && (ExtraGoal || Relic(Lord)>0);
        court.Momentum=momentum;
        if(!bossWin) return;
        court.Loot=Lord+(enhanced?12:0);
        if(Hero!=HeroPath.None && TalentPool().Any()) court.Training=1;
    }

    internal IEnumerable<(string,string)> CourtRows(int page)
    {
        if(page==0)
        {
            foreach(var row in MarchRows()) yield return row;
            yield return (CourtButton,QuestStatus+(court.Momentum>0?L(" · +2 хода сейчас"," · +2 moves now"):""));
            var boss=Boss(BossIdAt(Round));
            yield return (boss.Name+"   ·   "+((Round+9)/10*10),boss.Rule);
            yield return (L("Особая цель","Objective")+"   +150",boss.Goal);
            yield return (boss.Relic,boss.Effect);
            yield return (L("Трофеи","Trophies")+"   "+court.Relics.Count(x=>x>0)+"/3",
                L("Цель усиливает трофей. После боя его можно продать за 15 монет.","The objective upgrades the trophy. You may sell it for 15 coins after battle."));
        }
        if(page==1)
        {
            foreach(int r in court.Relics.Where(r=>r>0)) yield return (Boss(Key(r)).Relic,RelicText(r));
            yield return (Hero==HeroPath.None?L("Героизм","Heroism"):Heroism.Name(Hero),
                Hero==HeroPath.None?L("Выбери короля в Шашечной до начала забега.","Select a king before a new run."):
                L("После победы над боссом выбери талант. Ранги складываются.","Defeat a boss to choose a talent. Ranks stack."));
            for(int i=0;i<7;i++)
                if(court.Skills[i]>0) yield return (Talent(i).Name+"  ×"+court.Skills[i],Talent(i).Body);
        }
        if(page==2)
        {
            yield return (L("Мастерство","Mastery"),L("За выплату в бою даётся отметка, у живого гамбита — две. Опыт сохраняется при повторной покупке.","Earn a mark per paying battle, two for a living gambit. Repurchasing keeps progress."));
            yield return ("II / III / IV / V",L("2 отметки дают +20 очков, 5 добавляют монету, 9 удваивают очки бонуса, 14 открывают путь.","2 marks add 20 pts, 5 add a coin, 9 double the point bonus, 14 unlock a path."));
            foreach(int id in Enumerable.Range(1,20).Where(i=>gambits.ContainsKey(i)||court.XP[i]>0).OrderByDescending(i=>gambits.ContainsKey(i)))
                yield return (Bazaar.Gambits[id-1].Name,MasteryLabel(id)+"  ·  "+(gambits.TryGetValue(id,out int left)?Bazaar.Duration(left):L("Не активен","Inactive"))+
                    (Triggered().Contains(id) && court.XP[id]<14?"   +"+Math.Min(XPIncrement(id),14-court.XP[id]):""));
        }
    }
}
