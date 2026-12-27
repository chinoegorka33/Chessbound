using System;
using System.Linq;

namespace ClassicChess
{
    [Flags]
    internal enum PermanentUpgrade { None = 0, Capture = 1, CaptureMore = 2, Pawn = 4,
        Guard = 8, GuardMore = 16, Move = 32, Coin = 64, CoinMore = 128, Purse = 256,
        Forge = 512, CommonStrategy = 1024, RareStrategy = 2048, EpicStrategy = 4096, LegendaryStrategy = 8192,
        BossBounty = 16384, SafeOpening = 32768, BossTempo = 65536,
        Heroism = 1 << 17, QueenDraft = 1 << 18, ArmyLimit = 1 << 19, Savings = 1 << 20,
        ShopRoll = 1 << 21, Visit = 1 << 22, VisitMore = 1 << 23, TravelDiscount = 1 << 24,
        DraftRoll = 1 << 25, DraftRollMore = 1 << 26, DraftRollMax = 1 << 27,
        TwinTemper = 1 << 28, TemperLimit = 1 << 29, Resonance = 1 << 30 }

    internal sealed class UpgradeNode
    {
        public readonly PermanentUpgrade Id, Requires;
        private readonly string name, effect;
        public string Name { get { return Lang.Get(name); } }
        public string Effect { get { return Lang.Get(effect); } }
        public readonly Kind Icon;
        public readonly int Price, MinimumDifficulty;
        public bool Major => Price >= 3;
        public UpgradeNode(PermanentUpgrade id, PermanentUpgrade requires, string name, string effect, Kind icon, int price, int minimumDifficulty = 0)
        {
            Id = id; Requires = requires; this.name = name; this.effect = effect; Icon = icon;
            Price = price; MinimumDifficulty = minimumDifficulty;
        }
    }

    internal enum AchievementTier { Common, Uncommon, Rare, Epic, Legendary, Divine, Secret }

    internal sealed class Achievement
    {
        public readonly string Id;
        private readonly string name, description;
        public string Name { get { return Lang.Get(name); } }
        public string Description { get { return Lang.Get(description); } }
        public readonly Kind Icon;
        public readonly AchievementTier Tier;
        public readonly AchievementGroup Group;
        public Achievement(string id, string name, string description, Kind icon, AchievementTier tier, AchievementGroup group = AchievementGroup.Route)
        { Id = id; this.name = name; this.description = description; Icon = icon; Tier = tier; Group = group; }
        public override string ToString() { return Name; }
    }

    internal static class Progression
    {
        public const int UpgradeMask = int.MaxValue;

        // Profiles up to v5 earned one strategy tier per three improvements.
        public static PermanentUpgrade Migrate(PermanentUpgrade upgrades, int heroLevel, int ranks)
        {
            int earned = Tree.Count(n => (int)n.Id <= (int)PermanentUpgrade.BossTempo && (n.Id & upgrades) != 0) / 3;
            foreach (var node in Unlocks.Where(n => n.Id != PermanentUpgrade.Heroism && n.Id != PermanentUpgrade.Forge).Take(earned)) upgrades |= node.Id;
            if (ranks != 0) upgrades |= PermanentUpgrade.Forge;
            if (heroLevel > 0 || (upgrades & PermanentUpgrade.Forge) != 0) upgrades |= PermanentUpgrade.Heroism;
            return upgrades;
        }

        public static readonly UpgradeNode[][] Levels = BuildLevels();
        public static readonly UpgradeNode[] Unlocks = Levels.SelectMany(row => row).Where(n => n.Id is
            PermanentUpgrade.Heroism or PermanentUpgrade.Forge or PermanentUpgrade.CommonStrategy or
            PermanentUpgrade.RareStrategy or PermanentUpgrade.EpicStrategy or PermanentUpgrade.LegendaryStrategy).ToArray();
        public static readonly UpgradeNode[] Tree = Levels.SelectMany(row => row).Except(Unlocks).ToArray();

        private static UpgradeNode[][] BuildLevels()
        {
            // Every node in a row shares the same prerequisites. Older profiles may own isolated
            // nodes, so check the entire path and keep every previously purchased effect.
            PermanentUpgrade required = PermanentUpgrade.None;
            UpgradeNode[] Row(params UpgradeNode[] nodes)
            {
                foreach (var node in nodes) required |= node.Id;
                return nodes;
            }
            return
            [
                Row(
                    new UpgradeNode(PermanentUpgrade.Capture, required, "Трофей", "+5 очков за каждое ваше взятие.", Kind.Knight, 1)),
                Row(
                    new UpgradeNode(PermanentUpgrade.Guard, required, "Бережный ход", "На 5 очков меньше штрафа за каждую потерянную фигуру.", Kind.Bishop, 1),
                    new UpgradeNode(PermanentUpgrade.Move, required, "Запас темпа", "+1 ход к лимиту каждого боя.", Kind.Knight, 1),
                    new UpgradeNode(PermanentUpgrade.Coin, required, "Премия", "+1 монета за каждый выигранный бой.", Kind.Pawn, 1)),
                Row(
                    new UpgradeNode(PermanentUpgrade.CommonStrategy, required, "Обычные стратегии", "Выбирай стратегию перед боями 2, 16 и 31. Каждая даёт ещё 2 монеты.", Kind.Pawn, 3)),
                Row(
                    new UpgradeNode(PermanentUpgrade.Heroism, required, "Героизм", "Выбери одного из четырёх королей и развивай его способности во вкладке «Героизм».", Kind.King, 3),
                    new UpgradeNode(PermanentUpgrade.Forge, required, "Закалочная", "После победы над боссом бесплатно закали одну фигуру. В отряде может быть до трёх закалённых фигур.", Kind.Rook, 3)),
                Row(
                    new UpgradeNode(PermanentUpgrade.DraftRoll, required, "Второй шанс", "При сборе отряда можно бесплатно сменить весь состав один раз.", Kind.Knight, 3)),
                Row(
                    new UpgradeNode(PermanentUpgrade.ShopRoll, required, "Новый товар", "Первое обновление товаров при каждом визите в лавку бесплатно.", Kind.Pawn, 1),
                    new UpgradeNode(PermanentUpgrade.BossBounty, required, "Награда за босса", "+1 монета за победу над боссом.", Kind.Queen, 1),
                    new UpgradeNode(PermanentUpgrade.SafeOpening, required, "Осторожный дебют", "+1 ход к лимиту обычного боя.", Kind.King, 1)),
                Row(
                    new UpgradeNode(PermanentUpgrade.Visit, required, "Торговый путь", "Между победами над боссами можно посетить лавку дважды вместо одного раза.", Kind.Knight, 3)),
                Row(
                    new UpgradeNode(PermanentUpgrade.Pawn, required, "Пеший резерв", "Со второго боя на сложности 3+ к отряду присоединяется пешка, если хватает лимита.", Kind.Pawn, 3),
                    new UpgradeNode(PermanentUpgrade.Purse, required, "Стартовый кошель", "+8 монет при начале нового забега.", Kind.Queen, 3)),
                Row(
                    new UpgradeNode(PermanentUpgrade.TwinTemper, required, "Второй жар", "При каждом визите в Закалочную с шансом 20% можно закалить ещё одну фигуру.", Kind.Bishop, 4),
                    new UpgradeNode(PermanentUpgrade.TemperLimit, required, "Четвёртая печать", "В отряде может быть четыре закалённые фигуры вместо трёх.", Kind.Rook, 4)),
                Row(
                    new UpgradeNode(PermanentUpgrade.RareStrategy, required, "Редкие стратегии", "В выборе появляются необычные и редкие стратегии.", Kind.Knight, 4)),
                Row(
                    new UpgradeNode(PermanentUpgrade.GuardMore, required, "Бережный ход II", "Ещё на 5 очков меньше штрафа за каждую потерю.", Kind.Rook, 2),
                    new UpgradeNode(PermanentUpgrade.CaptureMore, required, "Трофей II", "Ещё +5 очков за каждое ваше взятие.", Kind.Bishop, 2),
                    new UpgradeNode(PermanentUpgrade.CoinMore, required, "Премия II", "Ещё +2 монеты за каждый выигранный бой.", Kind.Rook, 2)),
                Row(
                    new UpgradeNode(PermanentUpgrade.QueenDraft, required, "Королевский зов", "При каждом сборе отряда шанс получить ферзя составляет 15%.", Kind.Queen, 4)),
                Row(
                    new UpgradeNode(PermanentUpgrade.DraftRollMore, required, "Новобранцы", "При сборе отряда доступны 3 бесплатных перекрута вместо одного.", Kind.Rook, 4),
                    new UpgradeNode(PermanentUpgrade.VisitMore, required, "Караван", "Теперь лавку можно посетить трижды между победами над боссами.", Kind.Bishop, 4)),
                Row(
                    new UpgradeNode(PermanentUpgrade.Savings, required, "Сбережения", "Каждые 20 монет до награды дают 1 монету в конце боя, максимум 8.", Kind.King, 4)),
                Row(
                    new UpgradeNode(PermanentUpgrade.BossTempo, required, "Темп против босса", "+1 ход к лимиту боя с боссом.", Kind.Knight, 2)),
                Row(
                    new UpgradeNode(PermanentUpgrade.EpicStrategy, required, "Эпические стратегии", "Добавляет эпические стратегии к предложениям.", Kind.Bishop, 5)),
                Row(
                    new UpgradeNode(PermanentUpgrade.TravelDiscount, required, "Вольная грамота", "Вход в лавку стоит 5 монет вместо 10.", Kind.Queen, 5),
                    new UpgradeNode(PermanentUpgrade.ArmyLimit, required, "Большое войско", "Стартовый лимит отряда растёт с 10 до 15, максимальный — с 15 до 30.", Kind.King, 5),
                    new UpgradeNode(PermanentUpgrade.DraftRollMax, required, "Королевский отбор", "При сборе отряда доступны 5 бесплатных перекрутов вместо трёх.", Kind.Queen, 5)),
                Row(
                    new UpgradeNode(PermanentUpgrade.Resonance, required, "Резонанс", "Первый кубик за бой при наличии гамбитов даёт +75 очков.", Kind.Knight, 4),
                    new UpgradeNode(PermanentUpgrade.LegendaryStrategy, required, "Легендарные стратегии", "Добавляет легендарные стратегии к предложениям.", Kind.Queen, 7)),
            ];
        }

        public static System.Collections.Generic.IEnumerable<UpgradeNode> ActiveEffects(PermanentUpgrade upgrades)
        {
            if (upgrades.HasFlag(PermanentUpgrade.VisitMore)) upgrades &= ~PermanentUpgrade.Visit;
            if (upgrades.HasFlag(PermanentUpgrade.DraftRollMax)) upgrades &= ~(PermanentUpgrade.DraftRollMore | PermanentUpgrade.DraftRoll);
            if (upgrades.HasFlag(PermanentUpgrade.DraftRollMore)) upgrades &= ~PermanentUpgrade.DraftRoll;
            return Tree.Where(node => upgrades.HasFlag(node.Id));
        }

        public static ShopRarity? StrategyCap(PermanentUpgrade upgrades)
        {
            if ((upgrades & PermanentUpgrade.LegendaryStrategy) != 0) return ShopRarity.Legendary;
            if ((upgrades & PermanentUpgrade.EpicStrategy) != 0) return ShopRarity.Epic;
            if ((upgrades & PermanentUpgrade.RareStrategy) != 0) return ShopRarity.Rare;
            if ((upgrades & PermanentUpgrade.CommonStrategy) != 0) return ShopRarity.Common;
            return null;
        }

        public static readonly Achievement[] Achievements = new Achievement[]
        {
            new Achievement("capture", "Первый трофей", "Возьмите фигуру в любом режиме.", Kind.Pawn, AchievementTier.Common, AchievementGroup.Tactics),
            new Achievement("mate", "Последнее слово", "Поставьте мат в классике.", Kind.King, AchievementTier.Common, AchievementGroup.Classic),
            new Achievement("castle", "Под прикрытием", "Сделайте рокировку в классике.", Kind.Rook, AchievementTier.Uncommon, AchievementGroup.Classic),
            new Achievement("five", "Первая шашка", "Победите босса в рогалике.", Kind.Pawn, AchievementTier.Uncommon),
            new Achievement("promotion", "Из пешек в дамки", "Превратите пешку в классической партии.", Kind.Queen, AchievementTier.Rare, AchievementGroup.Classic),
            new Achievement("marshal", "Маршал повержен", "Победите первого босса забега.", Kind.King, AchievementTier.Rare),
            new Achievement("room25", "Дальше по маршруту", "Пройдите 25 комнат в одном забеге.", Kind.Bishop, AchievementTier.Epic),
            new Achievement("major", "Дело мастера", "Купите большое улучшение в Шашечной.", Kind.Rook, AchievementTier.Epic, AchievementGroup.Army),
            new Achievement("room50", "Ветеран доски", "Пройдите 50 комнат в одном забеге.", Kind.Queen, AchievementTier.Legendary),
            new Achievement("room100", "Владыка клеток", "Пройдите 100 комнат в одном забеге.", Kind.King, AchievementTier.Divine),
            new Achievement("perfect50", "Три сердца", "Пройдите 50 комнат в одном забеге, сохранив три жизни.", Kind.King, AchievementTier.Divine),
            new Achievement("rules", "Свои правила", "Сделайте ход в забеге с модификатором.", Kind.Pawn, AchievementTier.Common, AchievementGroup.Trials),
            new Achievement("duckmove", "Утиный манёвр", "Переставьте утку за белых.", Kind.Pawn, AchievementTier.Common, AchievementGroup.Trials),
            new Achievement("army", "Полный резерв", "Сыграйте ход с тремя резервными модификаторами и пешкой, конём и ладьёй в стартовом строю.", Kind.Rook, AchievementTier.Uncommon, AchievementGroup.Army),
            new Achievement("strategy", "План на партию", "Выберите стратегию и сделайте ход.", Kind.Bishop, AchievementTier.Common),
            new Achievement("hoard", "Золотой запас", "Накопите 50 монет в забеге.", Kind.Queen, AchievementTier.Rare, AchievementGroup.Market),
            new Achievement("victory", "Первый рубеж", "Выиграйте бой в рогалике.", Kind.King, AchievementTier.Common),
            new Achievement("fast", "Блиц", "Выиграйте бой за пять ходов белых или меньше.", Kind.Knight, AchievementTier.Rare, AchievementGroup.Tactics),
            new Achievement("lastmove", "На грани", "Победите, оставив в запасе ровно один ход.", Kind.Pawn, AchievementTier.Epic, AchievementGroup.Tactics),
            new Achievement("flawless", "Все в строю", "Выиграйте бой без взятий со стороны чёрных.", Kind.Rook, AchievementTier.Uncommon, AchievementGroup.Tactics),
            new Achievement("fogwin", "Сквозь туман", "Победите с туманом войны.", Kind.Bishop, AchievementTier.Rare, AchievementGroup.Trials),
            new Achievement("maskwin", "Маски сброшены", "Выиграйте бой с маскарадом.", Kind.Knight, AchievementTier.Uncommon, AchievementGroup.Trials),
            new Achievement("stoneswin", "Каменотёс", "Победите среди каменных завалов.", Kind.Rook, AchievementTier.Uncommon, AchievementGroup.Trials),
            new Achievement("duckwin", "Кряк и мат", "Выиграйте бой с двумя утками.", Kind.Pawn, AchievementTier.Rare, AchievementGroup.Trials),
            new Achievement("clockwin", "Время поджимает", "Выиграйте бой с коротким сроком.", Kind.Knight, AchievementTier.Epic, AchievementGroup.Trials),
            new Achievement("wallwin", "За заслоном", "Победите с пешечным заслоном.", Kind.Pawn, AchievementTier.Uncommon, AchievementGroup.Trials),
            new Achievement("pricewin", "Сберечь отряд", "Победите с дорогими потерями без взятий со стороны чёрных.", Kind.Bishop, AchievementTier.Rare, AchievementGroup.Trials),
            new Achievement("taxwin", "Сбор уплачен", "Победите с военным сбором.", Kind.Rook, AchievementTier.Uncommon, AchievementGroup.Trials),
            new Achievement("riskwin", "Ва-банк", "Выиграйте бой с модификатором «Последняя жизнь».", Kind.King, AchievementTier.Rare, AchievementGroup.Trials),
            new Achievement("threehard", "Тройной вызов", "Победите с тремя или более осложнениями.", Kind.Queen, AchievementTier.Epic, AchievementGroup.Trials),
            new Achievement("fivehard", "Пять преград", "Победите с пятью или более осложнениями.", Kind.King, AchievementTier.Legendary, AchievementGroup.Trials),
            new Achievement("blind", "Игра вслепую", "Победите с туманом войны и маскарадом одновременно.", Kind.Bishop, AchievementTier.Epic, AchievementGroup.Trials),
            new Achievement("captain", "Выше капитана", "Победите ИИ «Капитан» или сильнее.", Kind.Knight, AchievementTier.Rare, AchievementGroup.Trials),
            new Achievement("general", "Смена командования", "Выиграйте бой против Полководца.", Kind.Queen, AchievementTier.Legendary, AchievementGroup.Trials),
            new Achievement("scorefive", "Высокие ставки", "Выиграйте бой с общим множителем не ниже ×5.", Kind.Queen, AchievementTier.Epic, AchievementGroup.Trials),
            new Achievement("boss2", "Новый ранг", "Победите босса на сложности «Продвинутый».", Kind.Rook, AchievementTier.Rare),
            new Achievement("boss3", "Тяжёлый бой", "Победите босса на сложности «Сложный».", Kind.King, AchievementTier.Epic),
            new Achievement("boss4", "Испытание пройдено", "Победите босса на сложности «Испытание».", Kind.King, AchievementTier.Legendary),
            new Achievement("boss5", "За горизонтом", "Победите босса на сложности «Бесконечный».", Kind.King, AchievementTier.Divine),
            new Achievement("twins", "Настоящий маршал", "Победите босса с модификатором «Чёрный всадник».", Kind.King, AchievementTier.Epic, AchievementGroup.Trials),
            new Achievement("iron", "Права на ошибку нет", "Победите босса с модификатором «Последняя жизнь».", Kind.Rook, AchievementTier.Legendary, AchievementGroup.Trials),
            new Achievement("fogboss", "Маяк в тумане", "Победите босса в тумане войны.", Kind.Bishop, AchievementTier.Legendary, AchievementGroup.Trials),
            new Achievement("royal", "Шах короне", "Победите босса против Полководца с тремя осложнениями или больше.", Kind.Queen, AchievementTier.Divine, AchievementGroup.Trials),
            new Achievement("passant", "Мимо не пройти", "Возьмите пешку на проходе в классике.", Kind.Pawn, AchievementTier.Rare, AchievementGroup.Classic),
            new Achievement("longcastle", "Длинный путь", "Сделайте длинную рокировку в классике.", Kind.Rook, AchievementTier.Uncommon, AchievementGroup.Classic),
            new Achievement("underpromote", "Выбор коня", "Превратите пешку в коня в классике.", Kind.Knight, AchievementTier.Epic, AchievementGroup.Classic),
            new Achievement("rookpromo", "Новая башня", "Превратите пешку в ладью в классике.", Kind.Rook, AchievementTier.Rare, AchievementGroup.Classic),
            new Achievement("knights", "Кони передумали", "Выведите обоих коней с линии g и верните их домой первыми четырьмя полуходами: Nf3, Nf6, Ng1, Ng8.", Kind.Knight, AchievementTier.Secret, AchievementGroup.Classic),
            new Achievement("nap", "Вздремнул и сдался", "Купите отдых в лавке и сдайте следующий бой, не сделав ни одного хода.", Kind.King, AchievementTier.Secret, AchievementGroup.Market)
        }.Concat(Exploration.Goals).ToArray();
    }
}
