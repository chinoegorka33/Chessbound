using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess
{
    internal enum StrategyFamily { Money, Army, Attack, Time, Guard, Shop, Disrupt, Risk }

    internal sealed class RogueStrategy
    {
        public readonly int Id;
        public readonly ShopRarity Rarity;
        public readonly StrategyFamily Family;
        private readonly string name, detail;
        public string Name { get { return Lang.Get(name); } }
        public string Detail { get { return Lang.Get(detail); } }

        public readonly int Coins, WinCoins, FallbackCoins, CleanCoins, BossCoins, FastCoins, IdealCoins, Heal, Moves;
        public readonly int CapturePoints, FirstCapture, ThirdCapture, PawnPoints, LossShield, UnusedPoints;
        public readonly int SafeWin, BossPoints, IdealPoints, WinPoints, CleanPoints;
        public readonly int ShopTier, HighWeight, EpicWeight, LegendaryWeight, RemoveEnemy, RemoveBoss;
        public readonly bool Strongest;
        public readonly Kind Ally, SecondAlly, Enemy, SecondEnemy;

        private RogueStrategy(int id, ShopRarity rarity, StrategyFamily family, string name, string detail,
            int coins = 0, int winCoins = 0, int fallbackCoins = 0, int cleanCoins = 0, int bossCoins = 0,
            int fastCoins = 0, int idealCoins = 0, int heal = 0, int moves = 0, int capturePoints = 0,
            int firstCapture = 0, int thirdCapture = 0, int pawnPoints = 0, int lossShield = 0, int unusedPoints = 0,
            int safeWin = 0, int bossPoints = 0, int idealPoints = 0, int winPoints = 0, int cleanPoints = 0,
            int shopTier = 0, int highWeight = 0, int epicWeight = 0, int legendaryWeight = 0, int removeEnemy = 0,
            int removeBoss = 0, bool strongest = false, Kind ally = Kind.None, Kind secondAlly = Kind.None,
            Kind enemy = Kind.None, Kind secondEnemy = Kind.None)
        {
            Id = id;
            Rarity = rarity;
            Family = family;
            this.name = name;
            this.detail = detail;
            Coins = coins;
            WinCoins = winCoins;
            FallbackCoins = fallbackCoins;
            CleanCoins = cleanCoins;
            BossCoins = bossCoins;
            FastCoins = fastCoins;
            IdealCoins = idealCoins;
            Heal = heal;
            Moves = moves;
            CapturePoints = capturePoints;
            FirstCapture = firstCapture;
            ThirdCapture = thirdCapture;
            PawnPoints = pawnPoints;
            LossShield = lossShield;
            UnusedPoints = unusedPoints;
            SafeWin = safeWin;
            BossPoints = bossPoints;
            IdealPoints = idealPoints;
            WinPoints = winPoints;
            CleanPoints = cleanPoints;
            ShopTier = shopTier;
            HighWeight = highWeight;
            EpicWeight = epicWeight;
            LegendaryWeight = legendaryWeight;
            RemoveEnemy = removeEnemy;
            RemoveBoss = removeBoss;
            Strongest = strongest;
            Ally = ally;
            SecondAlly = secondAlly;
            Enemy = enemy;
            SecondEnemy = secondEnemy;
        }

        public static readonly int[] Milestones = { 1, 15, 30 }; // Original save format and draft seed.
        public static readonly int[] DraftMilestones = { 2, 16, 31 };
        private static readonly int[][] Weights =
        {
            new[] { 50, 27, 15, 6, 2 }, new[] { 28, 32, 23, 13, 4 }, new[] { 12, 22, 32, 23, 11 }
        };

        // IDs are part of the save format.
        public static readonly IList<RogueStrategy> Catalog = Array.AsReadOnly(new[]
        {
            new RogueStrategy(1, ShopRarity.Common, StrategyFamily.Money, "Походный кошель",
                "Сразу получи 12 монет.", coins: 12),
            new RogueStrategy(2, ShopRarity.Common, StrategyFamily.Army, "Ополченец",
                "В начале каждого боя к тебе присоединяется пешка, если в строю есть место.", ally: Kind.Pawn),
            new RogueStrategy(3, ShopRarity.Common, StrategyFamily.Money, "Жалованье",
                "Каждая победа приносит на 2 монеты больше.", winCoins: 2),
            new RogueStrategy(4, ShopRarity.Common, StrategyFamily.Attack, "Красные чернила",
                "Каждое взятие приносит +15 очков.", capturePoints: 15),
            new RogueStrategy(5, ShopRarity.Common, StrategyFamily.Time, "Запас времени",
                "+2 к лимиту ходов в каждом бою.", moves: 2),
            new RogueStrategy(6, ShopRarity.Common, StrategyFamily.Attack, "Первый удар",
                "Первое взятие в каждом бою приносит +75 очков.", firstCapture: 75),
            new RogueStrategy(7, ShopRarity.Common, StrategyFamily.Money, "Запас на отход",
                "Пат или поражение приносит +3 монеты.", fallbackCoins: 3),
            new RogueStrategy(8, ShopRarity.Common, StrategyFamily.Guard, "Белый заслон",
                "За каждую потерянную фигуру возвращается до 15 очков штрафа.", lossShield: 15),
            new RogueStrategy(9, ShopRarity.Uncommon, StrategyFamily.Army, "Конный разведчик",
                "В начале каждого боя к тебе присоединяется конь, если в строю есть место.", ally: Kind.Knight),
            new RogueStrategy(10, ShopRarity.Uncommon, StrategyFamily.Army, "Советник",
                "В начале каждого боя к тебе присоединяется слон, если в строю есть место.", ally: Kind.Bishop),
            new RogueStrategy(11, ShopRarity.Uncommon, StrategyFamily.Guard, "Чистая победа",
                "Победа без потерь приносит +5 монет.", cleanCoins: 5),
            new RogueStrategy(12, ShopRarity.Uncommon, StrategyFamily.Money, "Открытая книга",
                "Сразу получи 8 монет. За каждую победу получай ещё по 3 монеты.", coins: 8, winCoins: 3),
            new RogueStrategy(13, ShopRarity.Uncommon, StrategyFamily.Time, "Терпеливая рука",
                "При победе каждый неиспользованный ход приносит +15 очков.", unusedPoints: 15),
            new RogueStrategy(14, ShopRarity.Uncommon, StrategyFamily.Guard, "Полевой госпиталь",
                "Сразу восстанови одну жизнь. Победы с потерей не более одной фигуры дают +100 очков.", heal: 1, safeWin: 100),
            new RogueStrategy(15, ShopRarity.Uncommon, StrategyFamily.Shop, "Купеческая грамота",
                "В лавке доступны товары на одну редкость выше. Редкие, эпические и легендарные товары появляются чаще.", shopTier: 1, highWeight: 2),
            new RogueStrategy(16, ShopRarity.Uncommon, StrategyFamily.Attack, "Пешечная охота",
                "За каждую взятую вражескую пешку получай +55 очков.", pawnPoints: 55),
            new RogueStrategy(17, ShopRarity.Rare, StrategyFamily.Army, "Башенный щит",
                "В начале каждого боя к тебе присоединяется ладья, если в строю есть место.", ally: Kind.Rook),
            new RogueStrategy(18, ShopRarity.Rare, StrategyFamily.Disrupt, "Ложный приказ",
                "Перед обычным боем убери одну самую слабую фигуру врага. Король остаётся на доске.", removeEnemy: 1),
            new RogueStrategy(19, ShopRarity.Rare, StrategyFamily.Attack, "Охота на корону",
                "Каждая победа над боссом даёт +12 монет и +350 очков.", bossCoins: 12, bossPoints: 350),
            new RogueStrategy(20, ShopRarity.Rare, StrategyFamily.Time, "Форсированный марш",
                "+4 к лимиту ходов. Победа за 12 ходов или быстрее даёт +5 монет.", moves: 4, fastCoins: 5),
            new RogueStrategy(21, ShopRarity.Rare, StrategyFamily.Money, "Сундук казначея",
                "Сразу получи 25 монет. Каждая победа приносит ещё +2 монеты.", coins: 25, winCoins: 2),
            new RogueStrategy(22, ShopRarity.Rare, StrategyFamily.Time, "Картограф мата",
                "Победа близко к идеалу приносит ещё +400 очков и 5 монет.", idealPoints: 400, idealCoins: 5),
            new RogueStrategy(23, ShopRarity.Rare, StrategyFamily.Risk, "Вызов дуэлянта",
                "К врагу могут прибыть конь и пешка. Каждая победа приносит +9 монет.", enemy: Kind.Knight, secondEnemy: Kind.Pawn, winCoins: 9),
            new RogueStrategy(24, ShopRarity.Rare, StrategyFamily.Guard, "Второй рубеж",
                "Сразу восстанови одну жизнь. За потерю фигуры возвращается до 35 очков штрафа.", heal: 1, lossShield: 35),
            new RogueStrategy(25, ShopRarity.Epic, StrategyFamily.Army, "Двойной караул",
                "В начале каждого боя к тебе присоединяются конь и слон, если в строю есть место.", ally: Kind.Knight, secondAlly: Kind.Bishop),
            new RogueStrategy(26, ShopRarity.Epic, StrategyFamily.Shop, "Запретный прилавок",
                "В лавке доступны все редкости. Эпические и легендарные товары появляются чаще. Шанс легендарных растёт сильнее.", shopTier: 4, epicWeight: 3, legendaryWeight: 4),
            new RogueStrategy(27, ShopRarity.Epic, StrategyFamily.Attack, "Темп атаки",
                "Каждое взятие приносит +45 очков. Третье взятие приносит ещё +175.", capturePoints: 45, thirdCapture: 175),
            new RogueStrategy(28, ShopRarity.Epic, StrategyFamily.Disrupt, "Пустой фланг",
                "В обычном бою враг теряет до двух слабейших фигур. Босс теряет до одной. Король остаётся.", removeEnemy: 2, removeBoss: 1),
            new RogueStrategy(29, ShopRarity.Epic, StrategyFamily.Risk, "Договор пепла",
                "К врагу могут прибыть две ладьи. Победа приносит +14 монет и +250 очков.", enemy: Kind.Rook, secondEnemy: Kind.Rook, winCoins: 14, winPoints: 250),
            new RogueStrategy(30, ShopRarity.Epic, StrategyFamily.Time, "На последней минуте",
                "Лимит меньше на три хода. При победе каждый неиспользованный ход даёт ещё +35 очков.", moves: -3, unusedPoints: 35),
            new RogueStrategy(31, ShopRarity.Epic, StrategyFamily.Guard, "Королевская милость",
                "Сразу восстанови до двух жизней. Каждая победа без потерь даёт +300 очков и 6 монет.", heal: 2, cleanPoints: 300, cleanCoins: 6),
            new RogueStrategy(32, ShopRarity.Legendary, StrategyFamily.Army, "Знамя ферзя",
                "Если в строю есть место, к тебе присоединяется ферзь. До его открытия в закалочной приходит ладья. Победа даёт +200 очков.", ally: Kind.Queen, winPoints: 200),
            new RogueStrategy(33, ShopRarity.Legendary, StrategyFamily.Shop, "Золотая биржа",
                "Сразу получи 18 монет. В лавке доступны все редкости, а легендарные товары появляются намного чаще.", coins: 18, shopTier: 4, legendaryWeight: 10),
            new RogueStrategy(34, ShopRarity.Legendary, StrategyFamily.Risk, "Позолоченная война",
                "К врагу могут прибыть ферзь и ладья. При победе получи +20 монет и +500 очков.", enemy: Kind.Queen, secondEnemy: Kind.Rook, winCoins: 20, winPoints: 500),
            new RogueStrategy(35, ShopRarity.Legendary, StrategyFamily.Time, "Последний отсчёт",
                "+6 к лимиту ходов. Победа близко к идеалу даёт ещё +650 очков и 8 монет.", moves: 6, idealPoints: 650, idealCoins: 8),
            new RogueStrategy(36, ShopRarity.Legendary, StrategyFamily.Disrupt, "Раскол короны",
                "В каждом бою враг теряет до двух самых сильных фигур. Король остаётся на доске.", removeEnemy: 2, removeBoss: 2, strongest: true),
            new RogueStrategy(37, ShopRarity.Common, StrategyFamily.Shop, "Связной",
                "Сразу получи 5 монет. Первый сыгранный кубик в каждом бою даёт +60 очков.",coins:5),
            new RogueStrategy(38, ShopRarity.Uncommon, StrategyFamily.Guard, "Ближняя свита",
                "Один раз за бой получи +100 очков за применение способности героя или взятие королём."),
            new RogueStrategy(39, ShopRarity.Rare, StrategyFamily.Money, "Сговор",
                "+1 ход в каждом бою. Победа с действующим гамбитом приносит ещё 3 монеты.",moves:1),
            new RogueStrategy(40, ShopRarity.Epic, StrategyFamily.Attack, "Огни маяка",
                "Три шаха за бой дают +180 очков. Победа над боссом приносит ещё 7 монет.",bossCoins:7)
        });

        public static RogueStrategy Find(int id) { return Catalog.FirstOrDefault(strategy => strategy.Id == id); }

        public static RogueStrategy[] Draft(int seed, int stage, IEnumerable<RogueStrategy> chosen, ShopRarity cap = ShopRarity.Legendary, bool expanded = true)
        {
            var random = new Random(unchecked(seed ^ (Milestones[stage] * 134775813) ^ 719033));
            var available = Catalog.Except(chosen).Where(card => (expanded || card.Id<=36) && card.Rarity <= cap).ToList();
            var cards = new RogueStrategy[3];
            for (int i = 0; i < cards.Length; i++)
            {
                var tiers = available.Select(card => (int)card.Rarity).Distinct().OrderBy(tier => tier).ToArray();
                int roll = random.Next(tiers.Sum(tier => Weights[stage][tier]));
                int index = 0;
                while (roll >= Weights[stage][tiers[index]]) roll -= Weights[stage][tiers[index++]];
                var tierCards = available.Where(card => (int)card.Rarity == tiers[index]).ToArray();
                cards[i] = tierCards[random.Next(tierCards.Length)];
                available.RemoveAll(card => card.Family == cards[i].Family);
            }
            return cards;
        }
    }
}
