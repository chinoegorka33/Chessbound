using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClassicChess;

internal sealed record Ware(int Id, Kind Icon, ShopRarity Rarity, string Title, string Detail)
{
    internal string Name => Lang.Get(Title);
    internal string Text => Lang.Get(Detail);
}

internal static class Bazaar
{
    internal const int Capacity = 6, MaxUses = 3;
    // Stable identifiers are part of the save format.
    internal static readonly Ware[] Gambits =
    [
        new(1, Kind.Knight, ShopRarity.Rare, "Почтовый тракт","Два коня в начале боя. За каждое взятие конём +80 очков и +1 ход."),
        new(2, Kind.Pawn, ShopRarity.Uncommon, "Медный строй","Три пешки. Начни с 3 дополнительными ходами. Взятия пешкой приносят по 2 монеты."),
        new(3, Kind.Bishop, ShopRarity.Rare, "Витраж","Два слона. За первый шах слоном +180 очков и 5 монет."),
        new(4, Kind.Rook, ShopRarity.Epic, "Мост на цепях","Две ладьи. Начни с 4 дополнительными ходами. За взятие ладьёй +90 очков."),
        new(5, Kind.Queen, ShopRarity.Rare, "Пустой трон","Без ферзя. За победу +3 монеты и +100 очков."),
        new(6, Kind.Rook, ShopRarity.Epic, "Звон наковален","Две закалённые фигуры. Каждый их ход приносит 20 очков, взятие ещё 1 монету."),
        new(7, Kind.Pawn, ShopRarity.Rare, "Золотая миля","Пешка дошла до превращения. За каждое превращение +4 хода и +250 очков."),
        new(8, Kind.Knight, ShopRarity.Uncommon, "Эстафета","Бери фигурами хотя бы двух видов. За каждый вид +65 очков и +1 монета."),
        new(9, Kind.King, ShopRarity.Epic, "Личный указ","Король взял фигуру. За каждое такое взятие +2 хода и +3 монеты."),
        new(10, Kind.Bishop, ShopRarity.Rare, "Белая перчатка","Победа без потерь. По 12 очков за каждый оставшийся ход и +4 монеты."),
        new(11, Kind.Queen, ShopRarity.Legendary, "Охота на корону","Бой с боссом. +6 ходов и +350 очков за победу."),
        new(12, Kind.Pawn, ShopRarity.Common, "Короткая скамья","Не больше трёх бойцов помимо короля. +5 ходов и +60 очков за взятие."),
        new(13, Kind.King, ShopRarity.Epic, "Чёрный бархат","В начале боя одна жизнь. +5 ходов и +9 монет за победу."),
        new(14, Kind.Bishop, ShopRarity.Uncommon, "Косой дождь","В строю слон и конь. Каждое взятие одним из них даёт 80 очков."),
        new(15, Kind.Knight, ShopRarity.Rare, "Чёт и нечёт","Второй сыгранный за бой кубик даёт +3 хода и +120 очков."),
        new(16, Kind.Rook, ShopRarity.Legendary, "Полный герб","Все пять видов бойцов помимо короля. +5 ходов, за победу +10 монет и +300 очков."),
        new(17, Kind.Bishop, ShopRarity.Uncommon, "Ответный выпад","Ответь взятием сразу после потери. Первые два ответа дают по 2 хода и 120 очков."),
        new(18, Kind.King, ShopRarity.Uncommon, "След короля","Примени способность героя или возьми королём. Один раз за бой +1 ход и +90 очков."),
        new(19, Kind.Knight, ShopRarity.Rare, "Три трофея","Возьми фигуры трёх разных видов за бой и получи +2 хода и +160 очков."),
        new(20, Kind.Queen, ShopRarity.Common, "Костяной ключ","Победи, сыграв хотя бы один кубик. Награда за бой — ещё 3 монеты и 75 очков.")
    ];
    internal static readonly Ware[] Dice =
    [
        new(1, Kind.Knight, ShopRarity.Legendary, "Тихий такт","Сначала сделай бесплатный ход без взятия и шаха. Затем ходи как обычно."),
        new(2, Kind.King, ShopRarity.Legendary, "Белый флаг","Следующий ответ чёрных без взятия, если есть такой легальный ход."),
        new(3, Kind.Pawn, ShopRarity.Epic, "Щелчок","Убери видимую чёрную пешку без награды. Цель видна в сумке."),
        new(4, Kind.Knight, ShopRarity.Uncommon, "Путы","Кони противника пропускают следующий ответ, если есть другой ход."),
        new(5, Kind.Rook, ShopRarity.Rare, "Сургуч","Ладьи и ферзи противника не ходят один ответ, если есть другой ход."),
        new(6, Kind.Bishop, ShopRarity.Rare, "Глухой угол","Следующий ход чёрных не даёт шах, если это возможно."),
        new(7, Kind.Pawn, ShopRarity.Common, "Кирка","Разбей один камень. Цель видна в сумке."),
        new(8, Kind.Bishop, ShopRarity.Epic, "Холодная вода","Сними закалку с одной видимой вражеской фигуры до конца боя."),
        new(9, Kind.Queen, ShopRarity.Uncommon, "Дневной свет","Развей туман и сними маскарад до конца боя."),
        new(10, Kind.Pawn, ShopRarity.Common, "Песчинка","+2 хода к лимиту этого боя."),
        new(11, Kind.Knight, ShopRarity.Rare, "Запасная пружина","+5 ходов, если осталось не больше 8 ходов."),
        new(12, Kind.Rook, ShopRarity.Uncommon, "Последний караул","При одной жизни добавь 6 ходов к лимиту."),
        new(13, Kind.King, ShopRarity.Rare, "Осада","В бою с боссом +7 ходов."),
        new(14, Kind.Pawn, ShopRarity.Uncommon, "Горсть меди","За каждую свою пешку на доске +1 ход, до 5."),
        new(15, Kind.Rook, ShopRarity.Rare, "Маятник","За следующие три взятия в этом бою верни по одному ходу."),
        new(16, Kind.Queen, ShopRarity.Rare, "Выкуп","За следующее взятие в этом бою +10 монет."),
        new(17, Kind.Bishop, ShopRarity.Uncommon, "Счётная кость","+50 очков за каждое уже сделанное взятие, до 300."),
        new(18, Kind.Knight, ShopRarity.Common, "Шпоры","Следующее взятие конём в этом бою даёт +200 очков."),
        new(19, Kind.Bishop, ShopRarity.Uncommon, "Зеркало","За каждый шах до конца боя +50 очков, до 250."),
        new(20, Kind.King, ShopRarity.Epic, "Печать победы","Выиграй за следующие 5 ходов и получи +400 очков и +7 монет."),
        new(21, Kind.Pawn, ShopRarity.Common, "Серебряный грош","Если победишь в этом бою, получи ещё 6 монет."),
        new(22, Kind.Rook, ShopRarity.Uncommon, "Поминальный звон","За каждого уже потерянного бойца +2 хода, до 6."),
        new(23, Kind.Queen, ShopRarity.Rare, "Литейная форма","До конца боя за каждый ход закалённой фигурой +35 очков, до 350."),
        new(24, Kind.King, ShopRarity.Epic, "Чёрная жемчужина","Следующее взятие ферзя в этом бою даёт +350 очков и +8 монет."),
        new(25, Kind.Rook, ShopRarity.Uncommon, "Барабан","Каждый из следующих трёх шахов в этом бою возвращает 1 ход."),
        new(26, Kind.Bishop, ShopRarity.Common, "Линия огня","Каждое из следующих трёх взятий в этом бою даёт +50 очков."),
        new(27, Kind.King, ShopRarity.Rare, "Искра","Сыграй перед способностью героя. Её применение в этом бою даст +2 хода и +180 очков."),
        new(28, Kind.Pawn, ShopRarity.Uncommon, "Перевязь","После первой потери можно получить +3 хода и +100 очков в этом бою.")
    ];

    internal static int BasePrice(Ware ware, bool dice, int duration)
    {
        int tier=(int)ware.Rarity;
        if (dice) return ware.Id switch
        {
            14 => 3, // Needs pawns on the board.
            25 or 26 => 4, // Three checks or captures for the full benefit.
            15 => 4, // Three refunds at most, all conditional on captures.
            16 => 5, // Even at ×1.5 the ten-coin payout must exceed the price.
            _ => 3+2*tier
        };
        int single = ware.Id==9 ? 8 : 4+2*tier;
        return single * (duration switch { 1=>1, 3=>2, _=>5 });
    }

    internal static string Duration(int n) => n == 0 ? Lang.Get("До конца забега") :
        n == 1 ? Lang.Get("Один бой") : Lang.Format("{0} боя",n);
}

internal sealed partial class RogueRun
{
    private readonly Dictionary<int,int> gambits = new();
    private readonly List<int> bag = new();
    internal IReadOnlyList<int> Bag => bag;
    internal IReadOnlyDictionary<int,int> Gambits => gambits;
    internal readonly record struct DieUse(int Id, int Ply, int Turn, int Amount, int Target);
    private readonly List<DieUse> usedDice = new();
    internal IReadOnlyList<DieUse> UsedDice => usedDice;
    internal bool Revealed => usedDice.Any(d=>d.Id==9);
    internal bool FieldPromotion { get; private set; }

    internal Ware[] Shelf(bool dice)
    {
        if (!DraftRoute || !InShop || Shop==null) return [];
        var rng = new Random(unchecked(Seed*397 ^ Round*104729 ^ Equipment.ShopRefreshes*8191 ^ (dice ? 0x2719 : 0x6967)));
        // Keep prices and stock stable while shopping, even when the roster changes.
        // Weighted sampling without replacement uses the arcana rarity boosts.
        var catalog=dice ? Bazaar.Dice : Bazaar.Gambits;
        var pool=(NewCourt ? catalog.AsEnumerable() : catalog.Take(dice ? 24 : 16))
            .OrderBy(w=>-Math.Log(1-rng.NextDouble())/Shop.TierWeight((int)w.Rarity))
            .Where(w=>EligibleForRun(w.Id,dice)).ToArray();
        int n=dice ? 6 : 4;
        bool Flexible(Ware item) => dice ? item.Id is 10 or 15 or 16 or 19 or 21 :
            item.Id is 8 or 9 or 10 || item.Id==5 && !Draft.Pieces.Contains(Kind.Queen) ||
            item.Id==7 && Draft.Pieces.Contains(Kind.Pawn) || item.Id==11 && BossShop;
        if (!pool.Take(n).Any(Flexible)) pool[n-1]=pool.First(Flexible);
        return pool[..n];
    }

    // Keep situational purchases for future rooms. Exclude only requirements that
    // cannot be met in this run. Buying a recruit or using the forge must not reroll the shelf.
    private bool EligibleForRun(int id, bool dice) => (dice,id) switch
    {
        (true,7) => HasMutator(RunMutator.Stones) || CrownActive && BossIdAt(Round)==6,
        (true,9) => CrownActive && BossIdAt(Round) is 2 or 10 || HasMutator(RunMutator.Fog) || HasMutator(RunMutator.Disguise),
        (true,23) => ForgeUnlocked || TemperedCount>0,
        (true,27) => Hero!=HeroPath.None,
        (false,6) => ForgeUnlocked || TemperedCount>=2,
        (false,16) => MaxArmyLimit>=ArmyDraft.Price(Kind.Pawn)+ArmyDraft.Price(Kind.Knight)+
            ArmyDraft.Price(Kind.Bishop)+ArmyDraft.Price(Kind.Rook)+ArmyDraft.Price(Kind.Queen),
        _ => true
    };

    internal int WarePrice(Ware ware, bool dice, int duration)
    {
        if (DeveloperMode) return 0;
        int price=Bazaar.BasePrice(ware,dice,duration)+(dice?0:Surcharge(OfferPrint(ware)));
        return RogueDifficulty.Price(Math.Max(1,price),Difficulty,GraduatedDifficulty);
    }

    internal bool CanPurchase(Ware ware, bool dice, int duration)
    {
        if (!InShop || !DraftRoute || PendingCouncil || PendingStrategy || Shop==null ||
            ware==null || !Shelf(dice).Contains(ware)) return false;
        if (dice ? duration!=1 || bag.Count>=Bazaar.Capacity || bag.Contains(ware.Id) :
            duration is not (1 or 3 or 0) || gambits.ContainsKey(ware.Id)) return false;
        return Coins>=WarePrice(ware,dice,duration);
    }

    internal bool Purchase(Ware ware, bool dice, int duration, Func<bool> save)
    {
        if (!CanPurchase(ware,dice,duration)) return false;
        int debit = WarePrice(ware,dice,duration);
        if(OnMarch && !dice) march.Print[ware.Id]=OfferPrint(ware);
        Coins -= debit;
        if (dice) bag.Add(ware.Id);
        else gambits.Add(ware.Id,duration);
        if (save()) return true;
        Coins += debit;
        if (dice) bag.Remove(ware.Id);
        else { gambits.Remove(ware.Id); if(OnMarch) march.Print[ware.Id]=Edition.Plain; }
        return false;
    }

    internal bool DiscardDie(int id,Func<bool> save)
    {
        int index=bag.IndexOf(id);
        if (!InShop || !DraftRoute || PendingCouncil || PendingStrategy || index<0) return false;
        bag.RemoveAt(index);
        if (save()) return true;
        bag.Insert(index,id);
        return false;
    }

    private void EndMarketRound()
    {
        usedDice.Clear();
        foreach (var (id,left) in gambits.ToArray())
            if (left==1) gambits.Remove(id);
            else if (left>1) gambits[id] = left-1;
        FieldPromotion = DraftRoute;
    }

    // Rebuild the starting pouch and replay die actions alongside moves, ducks and hero actions.
    internal string MarketData => "market " + (FieldPromotion ? "1" : "0") + " " +
        (gambits.Count==0 ? "-" : string.Join(",",gambits.OrderBy(p=>p.Key).Select(p=>FormattableString.Invariant($"{p.Key}.{p.Value}")))) +
        " " + (bag.Count+usedDice.Count==0 ? "-" : string.Join(",",bag.Concat(usedDice.Select(d=>d.Id))));

    internal bool ReadMarket(string text)
    {
        if (!DraftRoute || text==null || text.Length>256) return false;
        var data = text.Split(' ');
        if (data.Length!=4 || data[0]!="market" || data[1]!=(FieldPromotion ? "1":"0")) return false;
        static int Number(string s) => int.Parse(s,NumberStyles.None,CultureInfo.InvariantCulture);
        if (data[2]!="-")
        foreach (var pair in data[2].Split(','))
        {
            var fields = pair.Split('.');
            if (fields.Length!=2) return false;
            int id=Number(fields[0]), left=Number(fields[1]);
            if (id<1 || id>Bazaar.Gambits.Length || left>3 || !gambits.TryAdd(id,left)) return false;
        }
        if (data[3]!="-")
        foreach (var field in data[3].Split(','))
        {
            int id=Number(field);
            if (id<1 || id>Bazaar.Dice.Length || bag.Count>=Bazaar.Capacity || bag.Contains(id)) return false;
            bag.Add(id);
        }
        return true;
    }

    private bool WhiteMove(int i) => Game.BeforeMoves[i].Side==1;
    private bool GivesCheck(int i) => (i+1<Game.Moves.Count ? Game.BeforeMoves[i+1] : Game.Position).InCheck(-1);
    private IEnumerable<int> MovesFrom(int ply=0) => Enumerable.Range(ply,Game.Moves.Count-ply).Where(WhiteMove);
    private int Takes(Kind kind) => MovesFrom().Count(i=>Game.CapturingMoves[i] && Game.MovedKinds[i]==kind);
    private int DistinctTakers() => MovesFrom().Where(i=>Game.CapturingMoves[i]).Select(i=>Game.MovedKinds[i]).Distinct().Count();
    private int PromotionsMade() => MovesFrom().Count(i=>Game.Moves[i].Promotion!=Kind.None);
    // Ragnar uses a special move. The other three heroes use an action between plies.
    private bool HeroUsed => Game.HeroActionPly>=0 || Game.Moves.Any(m=>m.Special==Special.HeroAttack);
    private bool RoyalAction => HeroUsed || Takes(Kind.King)>0;
    private bool RagnarCapture => NewCourt && GraduatedDifficulty && Hero==HeroPath.Attack &&
        HeroLevel>=2 && !InShop && Takes(Kind.King)>0;
    private int Replies => BattleLog.Losses.Where(AnsweredLoss).Select(m=>m.Turn).Distinct().Take(2).Count();

    internal bool GambitReady(int id)
    {
        // The shop preview includes this visit's hires and temporary upgrades.
        var army = InShop ? ShopArmy(out _) : Game.InitialPosition;
        int ArmyCount(Kind kind) => Enumerable.Range(0,army.SquareCount).Count(i=>army[i]==(int)kind);
        return id switch
        {
            1 => ArmyCount(Kind.Knight)>=2,
            2 => ArmyCount(Kind.Pawn)>=3,
            3 => ArmyCount(Kind.Bishop)>=2,
            4 => ArmyCount(Kind.Rook)>=2,
            5 => ArmyCount(Kind.Queen)==0,
            6 => Enumerable.Range(0,army.SquareCount).Count(i=>army[i]>0 && army.Form(i)!=null)>=2,
            7 => PromotionsMade()>0,
            8 => DistinctTakers()>=2,
            9 => Takes(Kind.King)>0,
            10 => !Game.ScoreHistory.Any(s=>s.Side<0 && s.Reason==ScoreReason.Capture),
            11 => IsBoss || BossShop,
            12 => Enumerable.Range(0,army.SquareCount).Count(i=>army[i]>0)<=4,
            13 => LivesBeforeRound==1,
            14 => ArmyCount(Kind.Bishop)>0 && ArmyCount(Kind.Knight)>0,
            15 => usedDice.Count>=2,
            16 => Enumerable.Range(1,5).All(k=>ArmyCount((Kind)k)>0),
            17 => Replies>0,
            18 => RoyalAction,
            19 => BattleLog.Captures.Select(m=>m.Captured).Distinct().Take(3).Count()==3,
            20 => usedDice.Count>0,
            _ => false
        };
    }

    // Move budget is independent of the result, which itself depends on the budget.
    private int BazaarMoves() => InShop || gambits.Count+usedDice.Count==0 ? 0 : MarketTempo().Sum(step=>step.Moves);

    internal IEnumerable<(Ware Ware,int Moves)> MarketTempo()
    {
        if(InShop) yield break;
        foreach (int id in gambits.Keys)
            if (id is 1 or 2 or 4 or 7 or 9 or 11 or 12 or 13 or 15 or 16 or 17 or 18 or 19 && GambitReady(id)) yield return (Bazaar.Gambits[id-1],id switch
            {
                1=>Takes(Kind.Knight), 2=>3, 4=>4, 7=>4*PromotionsMade(), 9=>2*Takes(Kind.King),
                11=>6, 12=>5, 13=>5, 15=>3, 16=>5, 17=>2*Replies, 18=>1, 19=>2, _=>0
            });
        foreach (var d in usedDice)
            yield return (Bazaar.Dice[d.Id-1],d.Id switch
            {
                10=>2, 11=>5, 12=>6, 13=>7, 14 or 22=>d.Amount,
                15=>Math.Min(3,MovesFrom(d.Ply).Count(i=>Game.CapturingMoves[i])),
                25=>MovesFrom(d.Ply).Where(GivesCheck).Take(3).Count(),
                27 when HeroUsed=>2, 28=>3, _=>0
            });
    }

    internal IEnumerable<(Ware Ware,int Points,int Coins)> BazaarBonuses()
    {
        if (InShop || gambits.Count+usedDice.Count==0) yield break;
        bool win=Outcome==RoundOutcome.Win;
        foreach (int id in gambits.Keys)
        {
            if (!GambitReady(id)) continue;
            (int score,int coins) = id switch
            {
                1 => (80*Takes(Kind.Knight),0),
                2 => (0,2*Takes(Kind.Pawn)),
                3 when MovesFrom().Any(i=>Game.MovedKinds[i]==Kind.Bishop && GivesCheck(i)) => (180,5),
                4 => (90*Takes(Kind.Rook),0),
                5 when win => (100,3),
                6 => (20*MovesFrom().Count(TemperedMove),MovesFrom().Count(i=>TemperedMove(i) && Game.CapturingMoves[i])),
                7 => (250*PromotionsMade(),0),
                8 => (65*DistinctTakers(),DistinctTakers()),
                9 => (0,3*Takes(Kind.King)),
                10 when win => (12*Remaining,4),
                11 when win => (350,0),
                12 => (60*BattleLog.Captures.Length,0),
                13 when win => (0,9),
                14 => (80*(Takes(Kind.Bishop)+Takes(Kind.Knight)),0),
                15 => (120,0),
                16 when win => (300,10),
                17 => (120*Replies,0),
                18 => (90,0),
                19 => (160,0),
                20 when win => (75,3),
                _ => (0,0)
            };
            MasteryBonus(id,ref score,ref coins);
            PrintBonus(id,ref score,ref coins);
            yield return (Bazaar.Gambits[id-1],score,coins);
        }
        foreach (var d in usedDice)
        {
            var moves=MovesFrom(d.Ply);
            (int score,int coins)=d.Id switch
            {
                16 when moves.Any(i=>Game.CapturingMoves[i]) => (0,10),
                17 => (d.Amount,0),
                18 when moves.Any(i=>Game.MovedKinds[i]==Kind.Knight && Game.CapturingMoves[i]) => (200,0),
                19 => (50*moves.Where(GivesCheck).Take(5).Count(),0),
                20 when win && Played-d.Turn<=5 => (400,7),
                21 when win => (0,6),
                23 => (35*moves.Where(TemperedMove).Take(10).Count(),0),
                24 when moves.Any(i=>Game.BeforeMoves[i].CapturedKind(Game.Moves[i])==Kind.Queen) => (350,8),
                26 => (50*moves.Where(i=>Game.CapturingMoves[i]).Take(3).Count(),0),
                27 when HeroUsed => (180,0),
                28 => (100,0),
                _ => (0,0)
            };
            yield return (Bazaar.Dice[d.Id-1],score,coins);
        }
    }

    private bool TemperedMove(int i) => Game.BeforeMoves[i].Form(Game.Moves[i].From)!=null;
    private int BazaarCoins() => Outcome==RoundOutcome.None ? 0 : BazaarBonuses().Sum(b=>b.Coins);
}
