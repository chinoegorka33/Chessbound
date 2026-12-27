namespace ClassicChess
{
    internal enum HeroPath { None, Defense, Attack, Support, Marshal }

    internal static class Heroism
    {
        public const int Count = (int)HeroPath.Marshal;
        public const int MaxLevel = 3;
        public static int Price(int level) { return 5 * level; }
        public static int TotalPrice(int level) { return 5 * level * (level + 1) / 2; }

        private static readonly string[] Names = { "", "Торвин", "Рагнар", "Сайрус", "Леон" };
        private static readonly string[] Titles = { "", "Страж", "Завоеватель", "Хрономант", "Полководец" };
        private static readonly string[] Abilities = { "", "Живой бастион", "Прорыв", "Эхо времени", "Крылатый строй" };
        private static readonly string[,] Effects =
        {
            { "До конца хода чёрных защитите любого союзника от взятия.",
              "Щит накрывает и соседей по прямой. За каждую потерю на 10 очков меньше штрафа.",
              "Щит защищает всех союзников в квадрате 3×3 вокруг выбранной фигуры." },
            { "Король берёт через одну свободную клетку по прямой или диагонали.",
              "Дальность удара до 3 клеток. Вся армия получает +10 очков за взятие. Первое взятие королём возвращает 2 хода.",
              "После дальнего удара король может сразу шагнуть на соседнюю клетку без взятия." },
            { "Выберите союзника и походите им дважды подряд. Второй ход без взятия.",
              "Вторым ходом можно брать. Лимит боя увеличен на 1 ход.",
              "Теперь можно выбрать и короля. Общий бонус к лимиту боя вырос до 2 ходов." },
            { "Обычная пешка, ладья, слон или ферзь прыгает как конь на свободную клетку.",
              "Прыжок позволяет брать. Все обычные пешки могут шагать вбок без взятия.",
              "Пока на доске хотя бы 3 ваши пешки, король также ходит и бьёт как конь." }
        };

        // Runs saved mid-battle before the four kings finish that battle under its original rules.
        private static readonly string[,] LegacyEffects =
        {
            { "Щит защищает союзную фигуру рядом с королём до конца хода чёрных.",
              "Щит можно наложить на фигуру в радиусе двух клеток.",
              "Щит можно наложить на фигуру в радиусе трёх клеток." },
            { "Король может взять фигуру в двух клетках по диагонали.",
              "Дальний удар доступен и в двух клетках по прямой.",
              "Дальний удар достаёт на три клетки по диагонали." },
            { "Пропустите ход. После ответа чёрных выбранная фигура ходит и получает ещё ход без взятия.",
              "Второй ход и +1 к лимиту ходов на бой.",
              "Второй ход и +2 к лимиту ходов на бой." }
        };

        public static string Specialty(HeroPath path) => Lang.Get(path switch
        {
            HeroPath.Defense => "За победу без потерь +30 очков за уровень.",
            HeroPath.Attack => "При победе с взятием королём +30 очков за уровень.",
            HeroPath.Support => "За победу со вторым ходом +30 очков за уровень.",
            HeroPath.Marshal => "За победу с тремя или более пешками +30 очков за уровень.",
            _ => ""
        });

        public static string Title(HeroPath path) => Lang.Get(Titles[(int)path]);
        public static string Name(HeroPath path) { return Lang.Get(Names[(int)path]); }
        public static string Ability(HeroPath path) { return Lang.Get(Abilities[(int)path]); }
        public static string Effect(HeroPath path, int level, bool legacy = false, bool court = true) =>
            Lang.Get(!legacy && !court && path==HeroPath.Attack && level==2
                ? "Дальность удара до 3 клеток. Вся армия получает +10 очков за каждое взятие."
                : (legacy ? LegacyEffects : Effects)[(int)path - 1, level - 1]);

        public static string Description(HeroPath path, int level, bool legacy = false, bool court = true)
        {
            string text = Effect(path, 1, legacy);
            for (int i = 2; i <= level; i++) text += " " + Effect(path, i, legacy, court);
            return text;
        }

        public static bool Valid(int path, int level)
        { return path >= 0 && path <= Count && (path == 0 ? level == 0 : level >= 1 && level <= MaxLevel); }
    }
}
