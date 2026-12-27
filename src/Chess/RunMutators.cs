using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess
{
    [Flags]
    internal enum RunMutator
    {
        None = 0,
        Fog = 1 << 0,
        Disguise = 1 << 1,
        Stones = 1 << 2,
        Duck = 1 << 3,
        ShortClock = 1 << 4,
        EnemyKnight = 1 << 5,
        EnemyPawns = 1 << 6,
        CostlyLoss = 1 << 7,
        WinTax = 1 << 8,
        OneLife = 1 << 9,
        LongClock = 1 << 10,
        AllyPawn = 1 << 11,
        AllyKnight = 1 << 12,
        AllyRook = 1 << 13,
        StartingMoney = 1 << 14,
        VictoryMoney = 1 << 15,
        CaptureBonus = 1 << 16,
        Insurance = 1 << 17,
        EnemyThin = 1 << 18,
        BetterShop = 1 << 19,
        SecondDuck = 1 << 20
    }

    internal enum MutatorIcon { Eye, Mask, Stone, Duck, Clock, Sword, Wall, Coin, Heart, Flag }

    internal sealed class RunMutatorRule
    {
        public readonly RunMutator Id;
        public readonly MutatorIcon Icon;
        public readonly decimal Factor;
        private readonly string name, description;
        public string Name { get { return Lang.Get(name); } }
        public string Description { get { return Lang.Get(description); } }
        public bool Challenge { get { return Factor > 1; } }

        private RunMutatorRule(RunMutator id, string name, string description, int percent, MutatorIcon icon)
        {
            Id = id;
            Icon = icon;
            this.name = name;
            this.description = description;
            Factor = 1 + percent / 100m;
        }

        public const int MinimumDifficulty = 3;
        public const decimal SecondDuckFactor = 1.15m;
        public static readonly RunMutatorRule ExtraDuck = new(RunMutator.SecondDuck, "Вторая утка",
            "На доске две утки. За один ход можно переставить любую из них.", 15, MutatorIcon.Duck);
        private const int ValidBits = (1 << 21) - 1;
        public static readonly IList<RunMutatorRule> Catalog = Array.AsReadOnly(new[]
        {
            new RunMutatorRule(RunMutator.Fog, "Туман войны",
                "Видны свои фигуры, нейтральные препятствия и клетки, доступные белым. В тумане фигуры противника скрыты.", 25, MutatorIcon.Eye),
            new RunMutatorRule(RunMutator.Disguise, "Маскарад",
                "Чёрные пешки, кони, слоны и ладьи выглядят как шашки. Их ходы остаются шахматными.", 15, MutatorIcon.Mask),
            new RunMutatorRule(RunMutator.Stones, "Каменные завалы",
                "На доске появляются до четырёх неподвижных камней. Они перекрывают линии и занимают клетки.", 20, MutatorIcon.Stone),
            new RunMutatorRule(RunMutator.Duck, "Утки",
                "После хода каждая сторона может переставить одну утку. Утки перекрывают линии, не берут фигуры и не атакуют.", 20, MutatorIcon.Duck),
            new RunMutatorRule(RunMutator.ShortClock, "Короткий срок",
                "Лимит ходов в каждом бою уменьшается на 20. Остаётся не меньше одного хода.", 150, MutatorIcon.Clock),
            new RunMutatorRule(RunMutator.EnemyKnight, "Чёрный всадник",
                "У каждого босса два короля. Короля-двойника можно взять как обычную фигуру. Для победы поставь мат маршалу.", 40, MutatorIcon.Sword),
            new RunMutatorRule(RunMutator.EnemyPawns, "Пешечный заслон",
                "На доске появляются две неподвижные нейтральные пешки. Взял ты — получаешь очки. Взял соперник — теряешь очки. За оставшиеся пешки очков нет.", 20, MutatorIcon.Wall),
            new RunMutatorRule(RunMutator.CostlyLoss, "Дорогие потери",
                "Потеря белой фигуры добавляет 25 очков к штрафу до применения защиты.", 20, MutatorIcon.Sword),
            new RunMutatorRule(RunMutator.WinTax, "Военный сбор",
                "Победа приносит на 4 монеты меньше. Выплата не опускается ниже нуля.", 15, MutatorIcon.Coin),
            new RunMutatorRule(RunMutator.OneLife, "Последняя жизнь",
                "Забег начинается с одной жизнью. Это твой максимум на весь забег.", 30, MutatorIcon.Heart),
            new RunMutatorRule(RunMutator.LongClock, "Запас ходов",
                "Лимит ходов в каждом бою увеличивается на 10.", -30, MutatorIcon.Clock),
            new RunMutatorRule(RunMutator.AllyPawn, "Пешка в резерве",
                "Со второго боя к тебе присоединяется пешка.", -20, MutatorIcon.Flag),
            new RunMutatorRule(RunMutator.AllyKnight, "Конь в резерве",
                "Со второго боя к тебе присоединяется конь.", -35, MutatorIcon.Flag),
            new RunMutatorRule(RunMutator.AllyRook, "Ладья в резерве",
                "Со второго боя к тебе присоединяется ладья.", -60, MutatorIcon.Flag),
            new RunMutatorRule(RunMutator.StartingMoney, "Стартовый пай",
                "В начале забега получи 15 монет.", -20, MutatorIcon.Coin),
            new RunMutatorRule(RunMutator.VictoryMoney, "Премия за победу",
                "Каждая победа приносит на 4 монеты больше.", -25, MutatorIcon.Coin),
            new RunMutatorRule(RunMutator.CaptureBonus, "Награда за взятие",
                "Каждое взятие белых даёт ещё 30 базовых очков.", -30, MutatorIcon.Sword),
            new RunMutatorRule(RunMutator.Insurance, "Страховка",
                "Если первое поражение случится в обычном бою, оно не отнимет жизнь по общим правилам.", -35, MutatorIcon.Heart),
            new RunMutatorRule(RunMutator.EnemyThin, "Слабое звено",
                "Перед обычным боем у чёрных убирается до одной слабейшей фигуры, кроме короля.", -40, MutatorIcon.Mask),
            new RunMutatorRule(RunMutator.BetterShop, "Связи в лавке",
                "В лавке доступны товары на одну редкость выше. Редкие, эпические и легендарные товары появляются чаще.", -35, MutatorIcon.Coin)
        });

        // The extra duck is a dependent option in the same challenge column.
        internal static readonly RunMutatorRule[] Challenges = Catalog.Where(r=>r.Challenge).Append(ExtraDuck).ToArray();

        internal static int DrawCount(int level,RunMutator chosen) =>
            Math.Min(Math.Clamp(level-2,0,3), Challenges.Count(r=>(chosen & r.Id)==0));

        internal static RunMutatorRule[] Draw(int seed,int level,RunMutator chosen,int rolls)
        {
            int count=DrawCount(level,chosen);
            if(count==0) return [];
            var rng=new Random(unchecked(seed*7919 ^ 0x419C3DE));
            RunMutator previous=0;
            for(int spin=0; ; spin++)
            {
                var picks=new RunMutatorRule[count];
                RunMutator drawn=0;
                for(int i=0;i<count;i++)
                {
                    var active=chosen|drawn;
                    var candidates=Challenges.Where(r=>(r.Id&active)==0 &&
                        (r.Id!=RunMutator.SecondDuck || (active&RunMutator.Duck)!=0)).ToArray();
                    // Change the set on a reroll whenever another legal set exists.
                    if(i==count-1 && (drawn&~previous)==0 && spin>0)
                    {
                        var fresh=candidates.Where(r=>(previous&r.Id)==0).ToArray();
                        if(fresh.Length>0) candidates=fresh;
                    }
                    picks[i]=candidates[rng.Next(candidates.Length)];
                    drawn|=picks[i].Id;
                }
                if(spin==rolls) return picks;
                previous=drawn;
            }
        }

        internal string Caption => Lang.Get(Id switch
        {
            RunMutator.Fog=>"Ограничен обзор", RunMutator.Disguise=>"Фигуры скрыты",
            RunMutator.Stones=>"До 4 камней", RunMutator.Duck=>"Ход утки",
            RunMutator.SecondDuck=>"2 утки на доске", RunMutator.ShortClock=>"−20 ходов",
            RunMutator.EnemyKnight=>"У босса двойник", RunMutator.EnemyPawns=>"2 нейтральные пешки",
            RunMutator.CostlyLoss=>"−25 за потерю", RunMutator.WinTax=>"−4 монеты за победу",
            RunMutator.OneLife=>"Только 1 жизнь", _=>name
        });

        public static bool Valid(RunMutator mask, int difficulty)
        {
            return mask == RunMutator.None || difficulty >= MinimumDifficulty && ((int)mask & ~ValidBits) == 0 &&
                ((mask & RunMutator.SecondDuck) == 0 || (mask & RunMutator.Duck) != 0);
        }

        private static readonly int[] PreviousPercents =
            { 25, 15, 20, 20, 15, 15, 20, 20, 15, 30, -15, -10, -15, -22, -8, -12, -12, -15, -18, -18 };

        public string NameFor(bool previous)
        {
            return previous && Id == RunMutator.AllyKnight ? Lang.Get("Слон в резерве") : Name;
        }

        public string DescriptionFor(bool previous)
        {
            if (!previous) return Description;
            switch (Id)
            {
                case RunMutator.ShortClock: return Lang.Get("Лимит ходов в каждом бою уменьшается на 6.");
                case RunMutator.EnemyKnight: return Lang.Get("В каждом бою у чёрных появляется дополнительный конь, если для него есть место.");
                case RunMutator.EnemyPawns: return Lang.Get("Перед каждым боем к чёрным могут присоединиться две пешки.");
                case RunMutator.LongClock: return Lang.Get("Лимит ходов в каждом бою увеличивается на 6.");
                case RunMutator.AllyKnight: return Lang.Get("В начале каждого боя к белым присоединяется слон, если в строю есть место.");
                default: return Description;
            }
        }

        public decimal FactorFor(bool previous)
        {
            return previous ? 1 + PreviousPercents[Catalog.IndexOf(this)] / 100m : Factor;
        }

        public static decimal Multiplier(RunMutator mask, bool previous = false)
        {
            decimal factor = 1;
            for (int i = 0; i < Catalog.Count; i++)
                if ((mask & Catalog[i].Id) != 0) factor *= previous ? 1 + PreviousPercents[i] / 100m : Catalog[i].Factor;
            return (mask & RunMutator.SecondDuck) == 0 ? factor : factor * SecondDuckFactor;
        }

        public static int Ducks(RunMutator mask)
        {
            return (mask & RunMutator.Duck) == 0 ? 0 : (mask & RunMutator.SecondDuck) == 0 ? 1 : 2;
        }
    }
}
