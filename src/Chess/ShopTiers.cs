using System;
using System.Collections.Generic;

namespace ClassicChess
{
    internal static class ShopTiers
    {
        private static readonly Dictionary<ShopItem, int[]> Prices = new Dictionary<ShopItem, int[]>
        {
            { ShopItem.Dividend, new[] { 5, 10, 20, 40, 60 } }, { ShopItem.Crest, new[] { 5, 10, 15, 20, 30 } },
            { ShopItem.CaptureSeal, new[] { 3, 7, 15, 25, 40 } }, { ShopItem.Shield, new[] { 3, 6, 12, 20, 30 } },
            { ShopItem.Rest, new[] { 10, 15, 25, 35, 50 } }, { ShopItem.Hourglass, new[] { 5, 8, 12, 18, 25 } },
            { ShopItem.Sprint, new[] { 5, 10, 15, 25, 35 } }, { ShopItem.Bounty, new[] { 3, 6, 10, 16, 24 } },
            { ShopItem.DoubleStake, new[] { 8, 15, 25, 40, 60 } }, { ShopItem.Reinforce, new[] { 6, 10, 16, 24, 32 } },
            { ShopItem.Recruit, new[] { 6, 12, 22, 36, 50 } },
            { ShopItem.Command, new[] { 4, 7, 11, 16, 22 } },
            { ShopItem.RuneCircle, new[] { 3, 5, 9, 13, 18 } }
        };

        internal static readonly int[] ContractCoins = { 15, 30, 45, 80, 135 }, ContractPawns = { 100, 30, 20, 5, 2 };
        internal static readonly int[] CrestPoints = { 10, 15, 25, 15, 20 }, HourglassPoints = { 5, 10, 15, 25, 50 };
        internal static readonly int[] SprintMoves = { 3, 5, 7, 10, 15 }, SprintCost = { 0, 10, 15, 20, 25 };
        internal static readonly int[] SprintWindow = { 0, 4, 4, 5, 6 }, SprintCaptures = { 0, 1, 2, 2, 3 };
        internal static readonly int[] SprintPoints = { 0, 0, 75, 150, 250 }, BountyCaptures = { 1, 1, 2, 2, 3 };
        internal static readonly int[] BountyPoints = { 50, 75, 75, 100, 125 }, StakeCost = { 0, 5, 10, 10, 14 };
        internal static readonly int[] RecruitPoints = { 0, 40, 50, 75, 100 };
        internal static readonly int[] CommandPoints = { 80, 130, 200, 280, 380 }, RunePoints = { 40, 65, 95, 140, 180 };
        internal static readonly int[] ForgePoints = { 0, 50, 75, 75, 0 };
        // Each move spent also forfeits 50 points before multiplication.
        internal static readonly decimal[] StakeFactor = { 1.05m, 1.20m, 1.40m, 1.75m, 2m };

        public static bool HasVariants(ShopItem item) { return Prices.ContainsKey(item); }
        public static int BasePrice(ShopItem item, ShopRarity rarity)
        { return HasVariants(item) ? Prices[item][(int)rarity] : ShopCatalog.Price(rarity); }

        public static ShopOffer Variant(ShopOffer original, int tier, int difficulty, bool graduatedDifficulty = false)
        {
            string effect, risk;
            Describe(original.Item, tier, out effect, out risk);
            return new ShopOffer(original, (ShopRarity)tier, RogueDifficulty.Price(BasePrice(original.Item, (ShopRarity)tier), difficulty, graduatedDifficulty),
                effect, risk, NeedsChoice(original.Item, tier));
        }

        private static bool NeedsChoice(ShopItem item, int tier)
        {
            return item == ShopItem.Reinforce || item == ShopItem.Bounty || item == ShopItem.Recruit ||
                item == ShopItem.Crest && tier < 3;
        }

        private static string T(string key, params object[] values) { return Lang.Format(key, values); }
        private static string Lines(params string[] values) { return string.Join("\n\n", values); }

        private static void Describe(ShopItem item, int tier, out string effect, out string risk)
        {
            effect = risk = null;
            switch (item)
            {
                case ShopItem.Command:
                    effect = T("Один раз за бой получи +{0} очков за применение способности героя или взятие королём.",CommandPoints[tier]);
                    if (tier>=2) effect=Lines(effect,T("Если условие выполнено, победа приносит ещё 3 монеты."));
                    break;
                case ShopItem.RuneCircle:
                    effect = T("За каждый сыгранный в этом бою кубик получи +{0} очков.",RunePoints[tier]);
                    if (tier>=2) effect=Lines(effect,T("Сыграй хотя бы два кубика и победи, чтобы получить 4 монеты."));
                    break;
                case ShopItem.Dividend:
                    effect = T("+{0} монет за победу.", ContractCoins[tier]);
                    if (tier == 0) effect = Lines(effect, T("Победа над боссом: ещё +{0} монет.", 5));
                    if (tier == 1) effect = Lines(effect, T("Победа с потерей не более одной фигуры: ещё +{0} монет.", 10));
                    if (tier == 2) effect = Lines(effect, T("Победа не позднее {0}-го хода: ещё +{1} монет.", 8, 15));
                    risk = tier == 0 ? T("Подкрепление врага: две пешки.") :
                        T(tier == 4 ? "Подкрепление врага: три фигуры, одна элитная. Шанс пешки для двух остальных — {0}%." :
                        "Подкрепление врага: две фигуры. Шанс пешки для каждой — {0}%.", ContractPawns[tier]);
                    if (tier == 2) risk = Lines(T("Поражение отнимет ещё одну жизнь."), risk);
                    if (tier == 3) risk = Lines(T("Поражение отнимет все жизни. Три взятия отменяют этот штраф."), risk);
                    if (tier == 4) risk = Lines(T("Поражение отнимет все жизни. Против босса останется одна жизнь, но сгорит до 25 монет."), risk);
                    break;
                case ShopItem.Crest:
                    effect = T(tier < 3 ? "Выбери фигуру. Каждый её ход даёт +{0} очков." : "Каждый ход любой твоей фигурой даёт +{0} очков.", CrestPoints[tier]);
                    if (tier == 1) effect = Lines(effect, T("Ход со взятием даёт ещё +{0} очков.", 10));
                    if (tier >= 2) effect = Lines(effect, tier == 2 ? T("Используй только одну или две фигуры, чтобы увеличить бонус на 35%.") :
                        T("Используй больше {0} разных фигур, чтобы увеличить бонус на {1}%.", tier, tier == 3 ? 25 : 35));
                    if (tier == 4) effect = Lines(effect, T("Бой с боссом: свыше 5000 очков за раунд дают 20 монет."));
                    break;
                case ShopItem.CaptureSeal:
                    effect = tier == 0 ? T("Первое взятие даёт на {0}% больше очков.", 50) :
                        T("Каждое взятие даёт на {0}% больше очков.", tier == 1 ? 25 : tier == 4 ? 75 : 50);
                    if (tier == 1) effect = Lines(effect, T("Первое взятие даёт на {0}% больше очков.", 75));
                    if (tier == 2) effect = Lines(effect, T("Третье взятие даёт ещё +{0} очков.", 100));
                    if (tier >= 3) effect = Lines(effect, T("Первое взятие фигуры каждого типа даёт ещё +{0} очков.", tier == 3 ? 100 : 150));
                    if (tier == 4) effect = Lines(effect, T("Победа над боссом: взятие четырёх разных типов фигур даёт 15 монет."));
                    break;
                case ShopItem.Shield:
                    effect = tier == 0 ? T("Штраф за первую потерю фигуры меньше на {0}%.", 50) :
                        T("Штраф за каждую потерю фигуры меньше на {0}%.", new[] { 0, 30, 50, 60, 75 }[tier]);
                    if (tier == 1) effect = Lines(effect, T("Штраф за первую потерю фигуры меньше на {0}%.", 60));
                    if (tier == 2) effect = Lines(effect, T("Победа с потерей не более одной фигуры: +{0} очков.", 100));
                    if (tier >= 3) effect = Lines(effect, T("Ответь взятием на следующем своём ходу, чтобы вернуть остаток штрафа."));
                    if (tier == 4) effect = Lines(effect, T("Ответное взятие также даёт +50 очков. Победа без потерь: +250 очков и 10 монет."));
                    break;
                case ShopItem.Rest:
                    effect = tier == 4 ? T("Восстанови все жизни и получи запасное сердце. Оно один раз спасёт от смертельного урона.") :
                        T("Сразу восстанови одну жизнь.");
                    if (tier == 1) effect = Lines(effect, T("Восстановил третью жизнь? Получи +500 очков в следующем бою."));
                    if (tier == 2 || tier == 3) effect = Lines(effect, T("Если оставалась одна жизнь, восстанови две."));
                    if (tier == 3) effect = Lines(effect, T("В следующем бою отменяет обычную потерю жизни за поражение."));
                    if (tier >= 3) risk = T("Можно купить при полном здоровье. Штрафы контракта действуют отдельно.");
                    else risk = T("Доступно только при неполном здоровье.");
                    break;
                case ShopItem.Hourglass:
                    effect = T("+{0} очков за каждый оставшийся ход.", HourglassPoints[tier]);
                    if (tier >= 2) effect = Lines(effect, T("Победа за пять ходов или быстрее: +{0} монет.", tier == 2 ? 5 : 10));
                    if (tier >= 3) risk = T("При поражении бонус за ходы превращается в штраф.");
                    if (tier == 4) risk = Lines(risk, T("Поражение также стоит 10 монет. Против босса все эффекты часов удваиваются."));
                    break;
                case ShopItem.Sprint:
                    effect = T("+{0} к лимиту ходов следующего боя.", SprintMoves[tier]);
                    if (tier > 0) risk = T("−{0} очков за каждый оставшийся ход.", SprintCost[tier]);
                    if (tier == 1) effect = Lines(effect, T("Взятие за первые четыре своих хода отменяет штраф."));
                    if (tier >= 2) effect = Lines(effect, T("Сделай {0} взятия за первые {1} своих ходов, чтобы снять штраф и получить +{2} очков.",
                        SprintCaptures[tier], SprintWindow[tier], SprintPoints[tier]));
                    if (tier == 4) effect = Lines(effect, T("Если выполнить условие и победить босса: ещё +10 монет."));
                    break;
                case ShopItem.Bounty:
                    effect = T(tier < 2 ? "Выбери фигуру. Её первое взятие возвращает один ход." :
                        "Первые {0} взятия выбранной фигурой возвращают по одному ходу.", BountyCaptures[tier]);
                    effect = Lines(effect, T("Каждое такое взятие даёт +{0} очков.", BountyPoints[tier]));
                    if (tier == 3) effect = Lines(effect, T("Оба взятия за первые пять своих ходов дают ещё один ход."));
                    if (tier == 4) effect = Lines(effect, T("Мат выбранной фигурой приносит 15 монет."));
                    break;
                case ShopItem.DoubleStake:
                    effect = T("Положительный итог боя умножается на ×{0:0.##}. Сначала вычитаются штрафы.", StakeFactor[tier]);
                    if (tier >= 1) risk = T("−{0} ходов из лимита.", StakeCost[tier]);
                    if (tier == 2) risk = Lines(risk, T("При поражении множитель падает до ×1,05."));
                    if (tier == 3) risk = Lines(risk, T("При поражении или пате множитель падает до ×1,05."));
                    if (tier == 4)
                    {
                        effect = Lines(effect, T("Победа без потерь повышает множитель до ×3."));
                        risk = Lines(risk, T("Максимум жизней до конца забега уменьшается на одну."), T("При пате действует ×1,05. При поражении очки сгорают, штрафы остаются."));
                    }
                    break;
                case ShopItem.Reinforce:
                    effect = tier <= 1 ? T("Выбери фигуру и улучши её на один шаг.") :
                        tier == 2 ? T("Выбери фигуру. Она получит один шаг улучшения с шансом 75% или два с шансом 25%.") :
                        tier == 3 ? T("Улучши одну фигуру на два шага или две на один шаг каждую.") :
                        T("Распредели до трёх шагов улучшения между одной или двумя фигурами.");
                    if (ForgePoints[tier] > 0) effect = Lines(effect, T("Первое взятие каждой улучшенной фигурой даёт +{0} очков.", ForgePoints[tier]));
                    if (tier == 4) effect = Lines(effect, T("Победа: если все улучшенные фигуры выжили и сделали по взятию, получи +200 очков и 10 монет."));
                    effect = Lines(effect, T("Цепочка улучшений: пешка -> конь -> ладья -> ферзь. Слон сразу становится ладьёй."));
                    break;
                case ShopItem.Recruit:
                    effect = T(new[] { "Найми пешку.", "Найми пешку или коня.", "Найми коня или слона.", "Найми коня, слона или ладью.", "Найми коня, слона или ладью." }[tier]);
                    effect = Lines(effect, T("Боец возвращается в каждом бою забега. На твоей стороне может быть до 16 фигур."));
                    if (tier == 1) effect = Lines(effect, T("Первое взятие наёмной пешкой в каждом бою даёт +40 очков."));
                    if (tier >= 2) effect = Lines(effect, T("Первое взятие бойца в каждом бою даёт +{0} очков.", RecruitPoints[tier]));
                    if (tier == 3) effect = Lines(effect, T("Победа приносит 3 монеты, если боец сделал взятие и выжил."));
                    if (tier == 4) effect = Lines(effect, T("Первое взятие также возвращает один ход. Мат бойцом даёт 5 монет, против босса — 10."));
                    break;
                default: throw new ArgumentOutOfRangeException("item");
            }
        }
    }
}
