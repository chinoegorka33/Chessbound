using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Globalization;

namespace ClassicChess;

internal enum AchievementGroup { All, Route, Tactics, Army, Market, Trials, Classic, Collection }

// Bits refer to stable game identifiers, never to the order in a localized list.
// An observation may be replayed after every click, move and save without double counting.
internal readonly record struct Journal(ulong Strategies, ulong Forms, ulong Goods, ulong Heroes,
    ulong Challenges, ulong Finishers, ulong Bosses, ulong Promotions)
{
    internal static ulong Bit(int id) => 1UL << (id - 1);
    internal string Encode() => FormattableString.Invariant(
        $"J {Strategies:X} {Forms:X} {Goods:X} {Heroes:X} {Challenges:X} {Finishers:X} {Bosses:X} {Promotions:X}");

    internal static bool TryRead(string[] parts, out Journal value)
    {
        value = default;
        if (parts.Length != 9) return false;
        int[] widths = [RogueStrategy.Catalog.Count, 9, ShopCatalog.Items.Count(), 4, 10, 5, 5, 4];
        Span<ulong> mask = stackalloc ulong[8];
        for (int i = 0; i < mask.Length; i++)
            if (!ulong.TryParse(parts[i+1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out mask[i]) ||
                mask[i] >= (1UL << widths[i])) return false;
        value = new(mask[0], mask[1], mask[2], mask[3], mask[4], mask[5], mask[6], mask[7]);
        return true;
    }

    internal (ulong Bits, int Goal) Metric(string id) => id switch
    {
        "strategies6" => (Strategies, 6),
        "strategies18" => (Strategies, 18),
        "strategies36" => (Strategies, 36),
        "allforms" => (Forms, 9),
        "allgoods" => (Goods, 12),
        "allheroes" => (Heroes, 4),
        "allchallenges" => (Challenges, 10),
        "allfinishers" => (Finishers, 5),
        "allbosses" => (Bosses, 5),
        "allclassic" => (Promotions, 4),
        _ => (0UL, 0)
    };

    internal (int Count, int Goal) Count(string id)
    {
        var metric = Metric(id);
        return (Math.Min(metric.Goal, BitOperations.PopCount(metric.Bits)), metric.Goal);
    }

    internal string Next(string id)
    {
        var (bits, goal) = Metric(id);
        if (goal == 0 || BitOperations.PopCount(bits) >= goal) return "";
        int n = BitOperations.TrailingZeroCount(~bits) + 1;
        return id switch
        {
            "allforms" => Lang.Get(Temper.Names[n]),
            "allgoods" => ShopCatalog.ItemName((ShopItem)Bit(n)),
            "allheroes" => Heroism.Name((HeroPath)n),
            "allchallenges" => RunMutatorRule.Catalog.First(rule => rule.Id == (RunMutator)Bit(n)).Name,
            "allfinishers" => RogueRun.PieceName((Kind)n),
            "allbosses" => RogueDifficulty.Name(n),
            "allclassic" => RogueRun.PieceName((Kind)(n + 1)),
            _ => RogueStrategy.Find(n).Name
        };
    }

    internal void CompleteCollections(HashSet<string> done)
    {
        foreach (var a in Exploration.Collections)
        {
            var (count, goal) = Count(a.Id);
            if (goal > 0 && count == goal) done.Add(a.Id);
        }
    }
}

internal static class Exploration
{
    internal static readonly Achievement[] Goals =
    [
        new("bishopclassic", "Наискосок", "Превратите пешку в слона в классике.", Kind.Bishop, AchievementTier.Epic, AchievementGroup.Classic),
        new("earlymate", "Ловушка в дебюте", "Поставьте мат в классике за 10 своих ходов или меньше.", Kind.Queen, AchievementTier.Rare, AchievementGroup.Classic),
        new("castlemate", "Надёжный тыл", "В классике сделайте рокировку и выиграйте матом ту же партию.", Kind.Rook, AchievementTier.Uncommon, AchievementGroup.Classic),
        new("knightmate", "Вилка с короной", "Завершите классическую партию матующим ходом коня.", Kind.Knight, AchievementTier.Rare, AchievementGroup.Classic),
        new("ninth", "Мал да удал", "Завершите классическую партию матующим ходом пешки без превращения.", Kind.Pawn, AchievementTier.Secret, AchievementGroup.Classic),
        new("comeback", "Ответный удар", "После проигранного боя сразу выиграйте следующий.", Kind.King, AchievementTier.Uncommon, AchievementGroup.Route),
        new("stale", "Разорвать ничью", "После пата выиграйте следующий бой.", Kind.Bishop, AchievementTier.Rare, AchievementGroup.Route),
        new("nomiss", "Без осечки", "Выиграйте первые десять боёв забега подряд.", Kind.Rook, AchievementTier.Epic, AchievementGroup.Route),
        new("bosses", "Три короны", "Победите трёх боссов в одном забеге.", Kind.King, AchievementTier.Legendary, AchievementGroup.Route),
        new("wild", "Корона на волоске", "Начните бой с боссом с одной жизнью и победите без потерь.", Kind.King, AchievementTier.Legendary, AchievementGroup.Route),
        new("quiet", "Тихий мат", "Выиграйте бой, не взяв ни одной фигуры.", Kind.Bishop, AchievementTier.Rare, AchievementGroup.Tactics),
        new("sweep", "Чистое поле", "Перед матом оставьте на доске только одного чёрного короля из армии в четыре фигуры или больше.", Kind.Rook, AchievementTier.Rare, AchievementGroup.Tactics),
        new("split", "Передача хода", "За один бой сделайте взятия тремя разными типами фигур.", Kind.Knight, AchievementTier.Uncommon, AchievementGroup.Tactics),
        new("slayer", "Цена пешки", "В забеге возьмите ферзя пешкой.", Kind.Pawn, AchievementTier.Rare, AchievementGroup.Tactics),
        new("turncoat", "Новые полномочия", "Превратите пешку во время боя в рогалике.", Kind.Bishop, AchievementTier.Rare, AchievementGroup.Tactics),
        new("rogueking", "Личным примером", "Победите в бою, сделав хотя бы одно взятие королём.", Kind.King, AchievementTier.Uncommon, AchievementGroup.Tactics),
        new("thorin", "Торвин держит строй", "Используйте щит Торвина и победите без потерь.", Kind.Rook, AchievementTier.Rare, AchievementGroup.Tactics),
        new("ragnar", "Удар Рагнара", "Победите в бою, применив дальний удар Рагнара.", Kind.King, AchievementTier.Rare, AchievementGroup.Tactics),
        new("cyrus", "Время Сайруса", "Победите в бою, сыграв дополнительный ход Сайруса.", Kind.Bishop, AchievementTier.Rare, AchievementGroup.Tactics),
        new("leon", "Гвардия Леона", "С Леоном выиграйте бой, сохранив на доске хотя бы три пешки.", Kind.Knight, AchievementTier.Rare, AchievementGroup.Tactics),
        new("echo", "Мат на бис", "Поставьте мат дополнительным ходом героя.", Kind.Knight, AchievementTier.Secret, AchievementGroup.Tactics),
        new("conscript", "Новая присяга", "Наймите фигуру на Совете короны.", Kind.Pawn, AchievementTier.Common, AchievementGroup.Army),
        new("retinue", "Личная свита", "За один забег наймите на Совете трёх бойцов.", Kind.Bishop, AchievementTier.Rare, AchievementGroup.Army),
        new("orders", "По своим местам", "Сохраните свою расстановку на Совете короны.", Kind.Knight, AchievementTier.Common, AchievementGroup.Army),
        new("ordered", "Школа построений", "Выиграйте бой со своей расстановкой из Совета.", Kind.King, AchievementTier.Rare, AchievementGroup.Army),
        new("swaprank", "Кадровый обмен", "За один Совет попробуйте и повысить, и понизить ранг фигур.", Kind.Pawn, AchievementTier.Uncommon, AchievementGroup.Army),
        new("types", "Полная палитра", "Победите с пешкой, конём, слоном, ладьёй и ферзём в постоянном отряде.", Kind.Queen, AchievementTier.Epic, AchievementGroup.Army),
        new("allpawns", "Пеший поход", "Выиграйте первый бой с четырьмя пешками в стартовом отряде.", Kind.Pawn, AchievementTier.Rare, AchievementGroup.Army),
        new("duo", "Парная выездка", "Победите, начав бой с двумя или более конями.", Kind.Knight, AchievementTier.Uncommon, AchievementGroup.Army),
        new("firstform", "Клеймо мастера", "Сделайте ход закалённой фигурой.", Kind.Knight, AchievementTier.Common, AchievementGroup.Army),
        new("tritemper", "Три сплава", "Выиграйте бой, начав его с тремя разными видами закалки.", Kind.Rook, AchievementTier.Epic, AchievementGroup.Army),
        new("garrison", "Внутри стен", "Посадите союзника в Цитадель.", Kind.Rook, AchievementTier.Rare, AchievementGroup.Army),
        new("empress", "Долгая коронация", "Доведите свою Наследницу до формы Императрицы.", Kind.Queen, AchievementTier.Divine, AchievementGroup.Army),
        new("firstgoods", "Первая сделка", "Купите товар в лавке.", Kind.Pawn, AchievementTier.Common, AchievementGroup.Market),
        new("refresh", "Другой прилавок", "Обновите ассортимент лавки.", Kind.Knight, AchievementTier.Common, AchievementGroup.Market),
        new("triplebuy", "Знаток рынка", "За один визит в лавку купите товары трёх разных категорий.", Kind.Rook, AchievementTier.Rare, AchievementGroup.Market),
        new("dividend", "Контракт исполнен", "Победите босса с действующим Контрактом победы.", Kind.King, AchievementTier.Rare, AchievementGroup.Market),
        new("gamble", "Риск оправдан", "Купите Двойную ставку и победите без потерь.", Kind.Queen, AchievementTier.Epic, AchievementGroup.Market),
        new("savings", "Жить на проценты", "Получите за бой не меньше пяти монет от Сбережений.", Kind.Bishop, AchievementTier.Rare, AchievementGroup.Market),
        new("budget", "Без снабжения", "Победите первого босса забега, ни разу не зайдя в лавку.", Kind.King, AchievementTier.Epic, AchievementGroup.Market),
        new("mix", "Смешанные правила", "Победите с одновременным действием помощи и осложнения.", Kind.Knight, AchievementTier.Uncommon, AchievementGroup.Trials),
        new("nohelp", "Честный вызов", "Победите с тремя осложнениями или больше без модификаторов помощи.", Kind.Bishop, AchievementTier.Epic, AchievementGroup.Trials),
        new("stonesfog", "На ощупь", "Победите, когда вместе действуют туман и каменные завалы.", Kind.Bishop, AchievementTier.Epic, AchievementGroup.Trials),
        new("ducktax", "Штраф за парковку", "Переставьте утку и победите с военным сбором.", Kind.Pawn, AchievementTier.Epic, AchievementGroup.Trials),
        new("twinslayer", "Самозванец", "Возьмите короля-двойника и победите настоящего босса.", Kind.King, AchievementTier.Legendary, AchievementGroup.Trials),
        new("singlefog", "Последний огонь", "Победите босса с туманом войны и одной жизнью в начале боя.", Kind.Queen, AchievementTier.Legendary, AchievementGroup.Trials),
        new("strategies6", "Первый том", "Опробуйте 6 разных стратегий. Сделайте ход после выбора карты.", Kind.Pawn, AchievementTier.Rare, AchievementGroup.Collection),
        new("strategies18", "Полка тактика", "Опробуйте 18 разных стратегий, сделав ход с каждой.", Kind.Bishop, AchievementTier.Epic, AchievementGroup.Collection),
        new("strategies36", "Королевская библиотека", "Опробуйте 36 разных стратегий, сделав ход с каждой.", Kind.Queen, AchievementTier.Divine, AchievementGroup.Collection),
        new("allforms", "Энциклопедия стали", "Сделайте ход каждой из девяти форм закалки.", Kind.Rook, AchievementTier.Legendary, AchievementGroup.Collection),
        new("allgoods", "Каталог торговца", "Купите 12 разных арканов. Подходит любая редкость.", Kind.Bishop, AchievementTier.Legendary, AchievementGroup.Collection),
        new("allheroes", "Четыре престола", "Выиграйте хотя бы по одному бою за каждого из четырёх героев.", Kind.King, AchievementTier.Legendary, AchievementGroup.Collection),
        new("allchallenges", "Испытатель", "Победите со всеми десятью осложнениями. Можно в разных боях.", Kind.Knight, AchievementTier.Legendary, AchievementGroup.Collection),
        new("allfinishers", "Пять финалов", "В рогалике завершите бой победным ходом пешки, коня, слона, ладьи и ферзя в разных боях.", Kind.Queen, AchievementTier.Legendary, AchievementGroup.Collection),
        new("allbosses", "Пять дорог", "Победите хотя бы одного босса на каждой сложности забега.", Kind.King, AchievementTier.Divine, AchievementGroup.Collection),
        new("allclassic", "Все пути пешки", "В классике превратите пешку в каждую из четырёх фигур. Учитываются разные партии.", Kind.Queen, AchievementTier.Legendary, AchievementGroup.Collection)
    ];
    internal static readonly Achievement[] Collections = Goals.Where(a => a.Group == AchievementGroup.Collection).ToArray();

    internal static Journal Classic(Journal journal, Game game, int humanSide, HashSet<string> done)
    {
        int moves = 0;
        bool castled = false;
        ulong promotions = journal.Promotions;
        for (int i = 0; i < game.Moves.Count; i++)
        {
            var before = game.BeforeMoves[i];
            if (humanSide != 0 && humanSide != before.Side) continue;
            var move = game.Moves[i];
            if (move.Special == Special.CastleShort || move.Special == Special.CastleLong) done.Add("castle");
            if (move.Special == Special.CastleLong) done.Add("longcastle");
            if (move.Special == Special.EnPassant) done.Add("passant");
            if (move.Promotion is >= Kind.Knight and <= Kind.Queen)
            {
                promotions |= Journal.Bit((int)move.Promotion - 1);
                done.Add("promotion");
                if (move.Promotion == Kind.Knight) done.Add("underpromote");
                if (move.Promotion == Kind.Rook) done.Add("rookpromo");
                if (move.Promotion == Kind.Bishop) done.Add("bishopclassic");
            }
            if (!game.Checkmate || before.Side != game.Winner) continue;
            moves++;
            castled |= move.Special is Special.CastleShort or Special.CastleLong;
            if (i != game.Moves.Count - 1) continue;
            done.Add("mate");
            if (moves <= 10) done.Add("earlymate");
            if (castled) done.Add("castlemate");
            var mover = Position.PieceKind(before[move.From]);
            if (mover == Kind.Knight) done.Add("knightmate");
            if (mover == Kind.Pawn && move.Promotion == Kind.None) done.Add("ninth");
        }
        if (game.History.Take(4).SequenceEqual(new[] { "Nf3", "Nf6", "Ng1", "Ng8" })) done.Add("knights");
        return journal with { Promotions = promotions };
    }

    private static int Count(Position board, Func<int, bool> matches)
    {
        int result = 0;
        for (int i = 0; i < board.SquareCount; i++) if (matches(board[i])) result++;
        return result;
    }

    internal static Journal Run(Journal journal, Game game, RogueRun run, HashSet<string> done,
        bool won, bool boss, bool lostPiece, int challenges, bool movedDuck)
    {
        var initial = game.InitialPosition;
        if (run.DraftRoute)
        {
            if (run.CouncilHires > 0) done.Add("conscript");
            if (run.CouncilHires >= 3) done.Add("retinue");
            if (run.HasFormation) done.Add("orders");
            if (run.CouncilAttempted && run.DemotionAttempted) done.Add("swaprank");
            if (won && run.FormationActive) done.Add("ordered");
            if (won && run.Round == 1 && run.Draft.Pieces.Count(k => k == Kind.Pawn) == 4) done.Add("allpawns");
            if (won && run.CouncilRoster().Select(p => p.Kind).Distinct().Count() == 5) done.Add("types");
            if (won && run.Round == 10 && run.Wins == 9) done.Add("nomiss");
            if (boss && run.BossNumber == 1 && run.ShopVisits == 0) done.Add("budget");
        }
        if (run.Purchased != ShopItem.None)
        {
            journal = journal with { Goods = journal.Goods | (ulong)run.Purchased };
            done.Add("firstgoods");
            if (ShopCatalog.Items.Where(run.Has).Select(ShopCatalog.Category).Distinct().Count() >= 3)
                done.Add("triplebuy");
        }
        if (run.Equipment.ShopRefreshes > 0) done.Add("refresh");
        if (run.SavingsIncome >= 5 && run.TotalCoins < RogueRun.MaxCoins) done.Add("savings");
        if (run.Played > 0)
        {
            foreach (var strategy in run.Strategies)
                journal = journal with { Strategies = journal.Strategies | Journal.Bit(strategy.Id) };
            if ((!run.DraftRoute || run.Round > 1) && run.HasMutator(RunMutator.AllyPawn) &&
                run.HasMutator(RunMutator.AllyKnight) && run.HasMutator(RunMutator.AllyRook) &&
                Count(initial, p=>p==(int)Kind.Pawn) > 0 && Count(initial, p=>p==(int)Kind.Knight) > 0 &&
                Count(initial, p=>p==(int)Kind.Rook) > 0) done.Add("army");
        }
        ulong types = 0;
        bool decoy = false, extraMove = false, ranged = false;
        Kind last = Kind.None;
        for (int i = 0; i < game.Moves.Count; i++)
        {
            var before = game.BeforeMoves[i];
            if (before.Side != 1) continue;
            var move = game.Moves[i];
            last = (Kind)before[move.From];
            ranged |= move.Special == Special.HeroAttack;
            extraMove |= before.BonusSquare >= 0;
            if (move.Promotion != Kind.None) done.Add("turncoat");
            if (before.Form(move.From) is Temper form)
            {
                journal = journal with { Forms = journal.Forms | Journal.Bit(form.Id) };
                done.Add("firstform");
            }
            if (before[move.To] > 0 && before.Form(move.To)?.Id == 8) done.Add("garrison");
            var taken = before.CapturedKind(move);
            if (taken == Kind.None) continue;
            types |= Journal.Bit((int)last);
            if (last == Kind.Pawn && taken == Kind.Queen) done.Add("slayer");
            if (taken == Kind.DecoyKing) decoy = true;
        }
        if (BitOperations.PopCount(types) >= 3) done.Add("split");
        if (run.TemperedCount > 0)
        {
            for (int i = 0; i < game.Position.SquareCount; i++)
                if (game.Position[i] > 0 && game.Position.Form(i) is { Id:9, Moves:>=7, Takes:>=4 })
                    done.Add("empress");
        }
        if (!won) return journal;
        if (last is >= Kind.Pawn and <= Kind.Queen)
            journal = journal with { Finishers = journal.Finishers | Journal.Bit((int)last) };
        if (run.Hero != HeroPath.None)
            journal = journal with { Heroes = journal.Heroes | Journal.Bit((int)run.Hero) };
        if (run.LastOutcome == RoundOutcome.Loss) done.Add("comeback");
        if (run.LastOutcome == RoundOutcome.Stalemate) done.Add("stale");
        if (types == 0) done.Add("quiet");
        if (Count(initial,p=>p<0) >= 4 && Count(game.Position,p=>p<0) == 1) done.Add("sweep");
        if ((types & Journal.Bit((int)Kind.King)) != 0) done.Add("rogueking");
        if (run.Hero == HeroPath.Defense && game.HeroActionPly >= 0 && !lostPiece) done.Add("thorin");
        if (run.Hero == HeroPath.Attack && ranged) done.Add("ragnar");
        if (run.Hero == HeroPath.Support && extraMove) done.Add("cyrus");
        if (run.Hero == HeroPath.Marshal && game.Position.HasPawnGuard) done.Add("leon");
        if (game.BeforeMoves.LastOrDefault()?.BonusSquare >= 0) done.Add("echo");
        if (Count(initial,p=>p==(int)Kind.Knight) >= 2) done.Add("duo");
        if (Enumerable.Range(0,initial.SquareCount).Where(i=>initial[i]>0 && initial.Form(i)!=null)
            .Select(i=>initial.Form(i).Id).Distinct().Count() >= 3) done.Add("tritemper");
        if (!lostPiece && run.Has(ShopItem.DoubleStake)) done.Add("gamble");
        bool assisted = false;
        foreach (var rule in RunMutatorRule.Catalog.Where(rule => run.HasMutator(rule.Id)))
        {
            if (rule.Challenge) journal = journal with { Challenges = journal.Challenges | (ulong)rule.Id };
            else assisted = true;
        }
        if (challenges > 0 && assisted) done.Add("mix");
        if (challenges >= 3 && !assisted) done.Add("nohelp");
        if (run.HasMutator(RunMutator.Stones) && run.HasMutator(RunMutator.Fog)) done.Add("stonesfog");
        if (run.HasMutator(RunMutator.WinTax) && movedDuck) done.Add("ducktax");
        if (boss)
        {
            if (run.Difficulty > 0) journal = journal with { Bosses = journal.Bosses | Journal.Bit(run.Difficulty) };
            if (run.BossWins >= 2) done.Add("bosses");
            if (run.LivesBeforeRound == 1 && !lostPiece) done.Add("wild");
            if (run.Has(ShopItem.Dividend)) done.Add("dividend");
            if (decoy) done.Add("twinslayer");
            if (run.LivesBeforeRound == 1 && run.HasMutator(RunMutator.Fog)) done.Add("singlefog");
        }
        return journal;
    }
}
