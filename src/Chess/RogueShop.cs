using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess
{
    [Flags]
    internal enum ShopItem { None = 0, Rest = 1, Hourglass = 2, CaptureSeal = 4, Crest = 8, Shield = 16,
        Reinforce = 32, DoubleStake = 64, Bounty = 128, Recruit = 256, Finisher = 512, Dividend = 1024, Sprint = 2048, Command = 4096, RuneCircle = 8192 }

    internal enum ShopCategory { Supplies, Score, Treasury, Tempo, Arsenal }
    internal enum ShopRarity { Common, Uncommon, Rare, Epic, Legendary }

    internal static class ShopCatalog
    {
        private static readonly int[] Prices = { 5, 10, 15, 20, 35 };
        private static readonly string[] Categories = { "Запасы", "Очки", "Казна", "Темп", "Арсенал" };
        private static readonly string[] Rarities = { "Обычная", "Необычная", "Редкая", "Эпическая", "Легендарная" };
        private static readonly string[] ItemNames =
        {
            "Отдых", "Песочные часы", "Печать взятия", "Личный герб", "Оберег", "Кузница",
            "Двойная ставка", "Награда за взятие", "Подкрепление", "Точный мат", "Контракт победы", "Форсаж", "Королевский приказ", "Рунный круг"
        };
        private static readonly Kind[] ItemIcons = { Kind.King, Kind.Pawn, Kind.Rook, Kind.Knight, Kind.Bishop, Kind.Rook,
            Kind.Queen, Kind.Knight, Kind.Pawn, Kind.King, Kind.Rook, Kind.Bishop, Kind.King, Kind.Queen };

        public static IEnumerable<ShopItem> Items
        { get { return Enumerable.Range(0, ItemNames.Length).Select(i => (ShopItem)(1 << i)); } }

        private static int ItemIndex(ShopItem item)
        {
            for (int i = 0; i < ItemNames.Length; i++)
                if (item == (ShopItem)(1 << i)) return i;
            throw new ArgumentOutOfRangeException("item");
        }
        public static string ItemName(ShopItem item) { return Lang.Get(ItemNames[ItemIndex(item)]); }

        public static ShopOffer ReferenceOffer(ShopItem item, ShopRarity rarity)
        {
            var sample = new ShopOffer(item, ItemName(item), ItemIcons[ItemIndex(item)],
                item == ShopItem.Finisher ? Lang.Get("При победе каждый неиспользованный ход принесёт +25 очков.") : "");
            return ShopTiers.HasVariants(item) ? ShopTiers.Variant(sample, (int)rarity, 0) : sample;
        }

        public static int Price(ShopRarity rarity) { return Prices[(int)rarity]; }
        public static string CategoryName(ShopCategory category) { return Lang.Get(Categories[(int)category]); }
        public static string RarityName(ShopRarity rarity) { return Lang.Get(Rarities[(int)rarity]); }

        public static ShopCategory Category(ShopItem item)
        {
            switch (item)
            {
                case ShopItem.Rest:
                case ShopItem.Hourglass: return ShopCategory.Supplies;
                case ShopItem.Dividend: return ShopCategory.Treasury;
                case ShopItem.Command:
                case ShopItem.Sprint: return ShopCategory.Tempo;
                case ShopItem.Reinforce:
                case ShopItem.Bounty:
                case ShopItem.Recruit: return ShopCategory.Arsenal;
                default: return ShopCategory.Score;
            }
        }

        public static ShopRarity Rarity(ShopItem item, int hired)
        {
            switch (item)
            {
                case ShopItem.Hourglass:
                case ShopItem.Dividend: return ShopRarity.Common;
                case ShopItem.CaptureSeal:
                case ShopItem.Crest:
                case ShopItem.Command:
                case ShopItem.RuneCircle:
                case ShopItem.Bounty: return ShopRarity.Uncommon;
                case ShopItem.Rest:
                case ShopItem.Shield:
                case ShopItem.Sprint: return ShopRarity.Rare;
                case ShopItem.Finisher:
                case ShopItem.Reinforce: return ShopRarity.Epic;
                case ShopItem.DoubleStake: return ShopRarity.Legendary;
                case ShopItem.Recruit: return hired == 0 ? ShopRarity.Rare : hired == 1 ? ShopRarity.Epic : ShopRarity.Legendary;
                default: throw new ArgumentOutOfRangeException("item");
            }
        }
    }

    internal sealed class ShopChoice
    {
        public readonly int Value;
        public readonly Kind Icon;
        public readonly string Label;
        public readonly int Price;
        public readonly int Square, SecondSquare;
        public ShopChoice(int value, Kind icon, string label, int price, int square = -1, int secondSquare = -1)
        { Value = value; Icon = icon; Label = label; Price = price; Square = square; SecondSquare = secondSquare; }
    }

    internal sealed class ShopOffer
    {
        public readonly ShopItem Item;
        public readonly string Name, Effect, CostText;
        public readonly Kind Icon;
        public readonly int Price;
        public readonly ShopCategory Category;
        public readonly ShopRarity Rarity;
        public readonly bool RequiresChoice;
        public readonly bool Tiered;

        public ShopOffer(ShopItem item, string name, Kind icon, string effect, string costText = null, int hired = 0)
        {
            Item = item; Name = name; Icon = icon; Effect = effect; CostText = costText;
            Category = ShopCatalog.Category(item);
            Rarity = ShopCatalog.Rarity(item, hired);
            Price = ShopCatalog.Price(Rarity);
            RequiresChoice = RogueShop.NeedsChoice(item);
        }

        private ShopOffer(ShopOffer source, int price)
        {
            Item = source.Item; Name = source.Name; Effect = source.Effect; CostText = source.CostText;
            Icon = source.Icon; Category = source.Category; Rarity = source.Rarity; Price = price;
            RequiresChoice = source.RequiresChoice;
        }

        internal ShopOffer(ShopOffer source, ShopRarity rarity, int price, string effect, string risk, bool requiresChoice)
        {
            Item = source.Item; Name = source.Name; Icon = source.Icon; Category = source.Category;
            Rarity = rarity; Price = price; Effect = effect; CostText = risk;
            Tiered = true; RequiresChoice = requiresChoice;
        }

        public ShopOffer AtDifficulty(int level, bool graduated = false) { return new ShopOffer(this, RogueDifficulty.Price(Price, level, graduated)); }
    }

    internal sealed class RogueShop
    {
        public const ShopItem AllItems = (ShopItem)16383;
        public const int MaxRecruits = 3;
        public readonly ShopOffer[] Stock;
        public readonly int Merchant;
        public readonly Kind Featured;
        public readonly Position Upgraded;
        public readonly Position Preview;
        private readonly bool tiered, graduatedDifficulty;
        private readonly bool rareForgeDouble;
        private readonly KeyValuePair<ShopOffer, int>[] variants;
        private double[] rarityOdds;
        private ShopItem oddsPurchased;
        private readonly int highWeight, epicWeight, legendaryWeight;

        public RogueShop(int seed, int room, Position position, bool legacy = false, int recruits = 0, int difficulty = 0,
            bool developerLoadout = false, bool tiered = false, int refresh = 0, IDictionary<ShopItem, ShopRarity> pinned = null,
            int extraTiers = 0, int highWeight = 0, int epicWeight = 0, int legendaryWeight = 0, bool graduatedDifficulty = false, bool expanded = false)
        {
            this.tiered = tiered;
            this.graduatedDifficulty = graduatedDifficulty;
            this.highWeight = highWeight;
            this.epicWeight = epicWeight;
            this.legendaryWeight = legendaryWeight;
            rareForgeDouble = new Random(unchecked(seed * 31 + room * 103)).Next(4) == 0;
            Preview = position;
            var random = new Random(unchecked(seed ^ (room * 486187739)));
            Merchant = random.Next(1, 7) * (random.Next(2) == 0 ? 1 : -1);
            Kind improved;
            Upgraded = FindUpgrade(position, out improved);
            var pieces = new List<Kind>();
            var improvedPieces = new HashSet<Kind>();
            if (Upgraded != null)
                for (int square = 0; square < position.SquareCount; square++)
                    if (Upgraded[square] > 0) improvedPieces.Add(Position.PieceKind(Upgraded[square]));
            for (int square = 0; square < position.SquareCount; square++)
            {
                Kind kind = Position.PieceKind(position[square]);
                if (position[square] > 0 && kind != Kind.King && !pieces.Contains(kind) &&
                    (Upgraded == null || improvedPieces.Contains(kind))) pieces.Add(kind);
            }
            Featured = pieces.Count == 0 ? Kind.King : pieces[random.Next(pieces.Count)];
            var scoring = new[]
            {
                new ShopOffer(ShopItem.CaptureSeal, Lang.Get("Печать взятия"), Kind.Rook, Lang.Get("На следующем поле белые получают на 50% больше очков за взятия.")),
                new ShopOffer(ShopItem.Crest, Lang.Get("Личный герб"), legacy ? Featured : Kind.Knight,
                    Lang.Get("Каждый ход выбранной фигуры принесёт +15 очков в следующем бою.")),
                new ShopOffer(ShopItem.Shield, Lang.Get("Оберег"), Kind.Bishop, Lang.Get("На следующем поле штраф за потерю фигур уменьшается вдвое."))
            };
            if (legacy) Stock = new[]
            {
                new ShopOffer(ShopItem.Rest, Lang.Get("Отдых"), Kind.King, Lang.Get("Восстанавливает одну жизнь сразу. Максимум три жизни.")),
                scoring[random.Next(scoring.Length)],
                Upgraded != null && random.Next(2) == 0
                    ? new ShopOffer(ShopItem.Reinforce, Lang.Get("Кузница"), improved, Lang.Get("Улучшает выбранную фигуру на следующей доске. Например, ладья может стать ферзём."),
                        Lang.Get("Цена усиления: −1 ход."))
                    : new ShopOffer(ShopItem.Hourglass, Lang.Get("Песочные часы"), Kind.Pawn, Lang.Get("На следующем поле можно сделать на один ход больше.")),
                new ShopOffer(ShopItem.DoubleStake, Lang.Get("Двойная ставка"), Kind.Queen,
                    Lang.Get("Удваивает все заработанные очки следующего боя. Штрафы считаются отдельно."), Lang.Get("Цена усиления: −1 ход.")),
                BountyOffer(), RecruitOffer(recruits)
            };
            else
            {
                var rewards = new List<ShopOffer>(scoring) { new ShopOffer(ShopItem.Finisher, Lang.Get("Точный мат"), Kind.King,
                    Lang.Get("При победе каждый неиспользованный ход принесёт +25 очков.")) };
                var tools = new List<ShopOffer>
                {
                    new ShopOffer(ShopItem.Hourglass, Lang.Get("Песочные часы"), Kind.Pawn, Lang.Get("+1 ход к лимиту следующего боя.")),
                    new ShopOffer(ShopItem.Sprint, Lang.Get("Форсаж"), Kind.Bishop, Lang.Get("+2 хода к лимиту следующего боя."), Lang.Get("−40 очков за бой."))
                };
                if (Upgraded != null) tools.Add(new ShopOffer(ShopItem.Reinforce, Lang.Get("Кузница"), improved,
                    Lang.Get("Выберите фигуру для улучшения. Например, ладья может стать ферзём."), Lang.Get("−1 ход из лимита.")));
                var rest = new ShopOffer(ShopItem.Rest, Lang.Get("Отдых"), Kind.King, Lang.Get("Восстанавливает одну жизнь сразу. Максимум три."));
                var doubleStake = new ShopOffer(ShopItem.DoubleStake, Lang.Get("Двойная ставка"), Kind.Queen,
                    Lang.Get("Удваивает положительные очки следующего боя."), Lang.Get("−1 ход из лимита."));
                var dividend = new ShopOffer(ShopItem.Dividend, Lang.Get("Контракт победы"), Kind.Rook,
                    Lang.Get("Победа в следующем бою принесёт +12 монет."), Lang.Get("−1 ход из лимита."));
                if (difficulty > 0)
                {
                    var catalog = rewards.Concat(tools).Concat(new[] { rest, doubleStake, dividend, BountyOffer(), RecruitOffer(recruits) });
                    if (expanded && tiered)
                        catalog = catalog.Concat(new[] {
                            new ShopOffer(ShopItem.Command,ShopCatalog.ItemName(ShopItem.Command),Kind.King,""),
                            new ShopOffer(ShopItem.RuneCircle,ShopCatalog.ItemName(ShopItem.RuneCircle),Kind.Queen,"")
                        });
                    int ceiling = developerLoadout ? RogueDifficulty.MaxLevel : difficulty;
                    if (tiered)
                    {
                        variants = Variants(catalog, Math.Min(RogueDifficulty.MaxLevel, ceiling + extraTiers)).ToArray();
                        var kept = pinned == null ? new KeyValuePair<ShopOffer, int>[0] : variants.Where(candidate =>
                            pinned.ContainsKey(candidate.Key.Item) && (int)pinned[candidate.Key.Item] == candidate.Value).ToArray();
                        var draft = refresh == 0 ? random : new Random(unchecked(seed ^ (room * 486187739) ^ (refresh * 104729)));
                        Stock = kept.Select(candidate => CreateOffer(candidate, difficulty)).Concat(DraftVariants(
                            variants.Where(candidate => pinned == null || !pinned.ContainsKey(candidate.Key.Item)).ToList(),
                            draft, difficulty, ceiling + 1 - kept.Length)).ToArray();
                    }
                    else Stock = Draft(catalog, random, difficulty, ceiling).ToArray();
                    return;
                }
                Stock = new[]
                {
                    rest,
                    rewards[random.Next(rewards.Count)], tools[random.Next(tools.Count)],
                    random.Next(2) == 0 ? doubleStake : dividend,
                    BountyOffer(), RecruitOffer(recruits)
                };
            }
        }

        private static IEnumerable<ShopOffer> Draft(IEnumerable<ShopOffer> catalog, Random random, int difficulty, int rarityTier)
        {
            var eligible = catalog.Where(offer => (int)offer.Rarity < rarityTier).ToList();
            int count = Math.Min(rarityTier + 1, eligible.Count);
            for (int i = 0; i < count; i++)
            {
                int roll = random.Next(eligible.Sum(candidate => Weight(candidate)));
                int index = 0;
                while (roll >= Weight(eligible[index])) roll -= Weight(eligible[index++]);
                var offer = eligible[index];
                eligible.RemoveAt(index);
                yield return offer.AtDifficulty(difficulty);
            }
        }

        private static int Weight(ShopOffer offer) { return 9 - 2 * (int)offer.Rarity; }

        private static IEnumerable<KeyValuePair<ShopOffer, int>> Variants(IEnumerable<ShopOffer> catalog, int rarityTier)
        {
            foreach (var offer in catalog)
                if (ShopTiers.HasVariants(offer.Item))
                    for (int tier = 0; tier < rarityTier; tier++) yield return new KeyValuePair<ShopOffer, int>(offer, tier);
                else if ((int)offer.Rarity < rarityTier) yield return new KeyValuePair<ShopOffer, int>(offer, (int)offer.Rarity);
        }

        private ShopOffer CreateOffer(KeyValuePair<ShopOffer, int> variant, int difficulty)
        {
            return ShopTiers.HasVariants(variant.Key.Item) ? ShopTiers.Variant(variant.Key, variant.Value, difficulty, graduatedDifficulty) :
                variant.Key.AtDifficulty(difficulty, graduatedDifficulty);
        }

        internal int TierWeight(int tier)
        {
            return 9 - 2 * tier + (tier >= (int)ShopRarity.Rare ? highWeight : 0) +
                (tier == (int)ShopRarity.Epic ? epicWeight : 0) + (tier == (int)ShopRarity.Legendary ? legendaryWeight : 0);
        }

        private IEnumerable<ShopOffer> DraftVariants(List<KeyValuePair<ShopOffer, int>> offers, Random random, int difficulty, int count)
        {
            for (int i = 0; i < count && offers.Count != 0; i++)
            {
                int roll = random.Next(offers.Sum(offer => TierWeight(offer.Value)));
                int index = 0;
                while (roll >= TierWeight(offers[index].Value)) roll -= TierWeight(offers[index++].Value);
                var selected = offers[index];
                offers.RemoveAll(offer => offer.Key.Item == selected.Key.Item);
                yield return CreateOffer(selected, difficulty);
            }
        }

        public double[] RarityOdds(ShopItem purchased)
        {
            if (rarityOdds != null && oddsPurchased == purchased) return rarityOdds;
            oddsPurchased = purchased;
            rarityOdds = new double[RogueDifficulty.MaxLevel];
            if (variants == null) return rarityOdds;
            var groups = variants.Where(offer => (offer.Key.Item & purchased) == 0)
                .GroupBy(offer => offer.Key.Item, offer => offer.Value).Select(tiers => tiers.ToArray()).ToArray();
            int draws = Math.Min(groups.Length, Stock.Count(offer => (offer.Item & purchased) == 0));
            if (draws == 0) return rarityOdds;

            var weights = groups.Select(tiers => tiers.Sum(tier => TierWeight(tier))).ToArray();
            var states = new double[1 << groups.Length];
            var drawn = new int[states.Length];
            states[0] = 1;
            // Each mask represents the items already drawn. Duplicate variants of those items leave the pool.
            for (int mask = 0; mask < states.Length; mask++)
            {
                if (mask != 0) drawn[mask] = drawn[mask & (mask - 1)] + 1;
                if (drawn[mask] >= draws || states[mask] == 0) continue;
                int total = 0;
                for (int item = 0; item < groups.Length; item++)
                    if ((mask & (1 << item)) == 0) total += weights[item];
                double chancePerWeight = states[mask] / total;
                for (int item = 0; item < groups.Length; item++)
                {
                    if ((mask & (1 << item)) != 0) continue;
                    foreach (int tier in groups[item]) rarityOdds[tier] += chancePerWeight * TierWeight(tier) / draws;
                    states[mask | (1 << item)] += chancePerWeight * weights[item];
                }
            }
            return rarityOdds;
        }

        private static ShopOffer BountyOffer()
        { return new ShopOffer(ShopItem.Bounty, Lang.Get("Награда за взятие"), Kind.Knight,
            Lang.Get("Первое взятие выбранной фигурой вернёт один ход в лимит следующего боя."), Lang.Get("−25 очков за бой.")); }

        private static ShopOffer RecruitOffer(int recruits)
        { return new ShopOffer(ShopItem.Recruit, Lang.Get("Подкрепление"), Kind.Pawn,
            Lang.Get("Выберите бойца. Он выходит на каждую следующую доску забега, даже если его взяли в прошлом бою."), hired: recruits); }

        public static bool NeedsChoice(ShopItem item)
        { return item == ShopItem.Reinforce || item == ShopItem.Crest || item == ShopItem.Bounty || item == ShopItem.Recruit; }

        public IEnumerable<ShopChoice> Choices(ShopOffer offer)
        {
            if (offer.Item == ShopItem.Recruit)
            {
                var recruits = !offer.Tiered ? new[] { Kind.Pawn, Kind.Knight, Kind.Bishop, Kind.Rook } :
                    offer.Rarity == ShopRarity.Common ? new[] { Kind.Pawn } :
                    offer.Rarity == ShopRarity.Uncommon ? new[] { Kind.Pawn, Kind.Knight } :
                    offer.Rarity == ShopRarity.Rare ? new[] { Kind.Knight, Kind.Bishop } : new[] { Kind.Knight, Kind.Bishop, Kind.Rook };
                foreach (Kind kind in recruits)
                    yield return new ShopChoice((int)kind, kind, RogueRun.PieceName(kind), offer.Price);
                yield break;
            }
            if (offer.Item == ShopItem.Reinforce && tiered)
            {
                foreach (var choice in ForgeChoices(offer)) yield return choice;
                yield break;
            }
            for (int square = 0; square < Preview.SquareCount; square++)
            {
                int piece = Preview[square];
                if (piece <= 0) continue;
                string label = RogueRun.PieceName((Kind)piece) + " " + Position.Name(square, Preview.Size);
                if (offer.Item == ShopItem.Reinforce)
                {
                    Kind upgraded;
                    if (Upgrade(Preview, square, out upgraded) == null) continue;
                    label += " -> " + RogueRun.PieceName(upgraded);
                }
                yield return new ShopChoice(square, (Kind)piece, label, offer.Price, square);
            }
        }

        private IEnumerable<ShopChoice> ForgeChoices(ShopOffer offer)
        {
            int tier = (int)offer.Rarity;
            for (int first = 0; first < Preview.SquareCount; first++)
            {
                if (Preview[first] <= 0 || Preview[first] >= (int)Kind.Queen) continue;
                if (tier <= 2)
                {
                    if (tier == 2 && rareForgeDouble)
                    {
                        var big = ForgeChoice(offer, first, 2);
                        if (big != null) { yield return big; continue; }
                    }
                    var small = ForgeChoice(offer, first, 1);
                    if (small != null) yield return small;
                    continue;
                }
                for (int steps = tier == 3 ? 2 : 1; steps <= (tier == 3 ? 2 : 3); steps++)
                {
                    var single = ForgeChoice(offer, first, steps);
                    if (single != null) yield return single;
                }
                for (int second = first + 1; second < Preview.SquareCount; second++)
                {
                    if (Preview[second] <= 0 || Preview[second] >= (int)Kind.Queen) continue;
                    var pair = ForgeChoice(offer, first, 1, second, 1);
                    if (pair != null) yield return pair;
                    if (tier != 4) continue;
                    pair = ForgeChoice(offer, first, 2, second, 1);
                    if (pair != null) yield return pair;
                    pair = ForgeChoice(offer, first, 1, second, 2);
                    if (pair != null) yield return pair;
                }
            }
        }

        private ShopChoice ForgeChoice(ShopOffer offer, int first, int steps, int second = -1, int secondSteps = 0)
        {
            int plan = EncodeForgePlan(first, steps, second, secondSteps);
            var upgraded = ApplyForge(Preview, plan);
            if (upgraded == null) return null;
            string label = ForgeLine(Preview, upgraded, first);
            if (second >= 0) label += "  ·  " + ForgeLine(Preview, upgraded, second);
            return new ShopChoice(plan, (Kind)upgraded[first], label, offer.Price, first, second);
        }

        private static string ForgeLine(Position before, Position after, int square)
        { return RogueRun.PieceName((Kind)before[square]) + " " + Position.Name(square, before.Size) + " -> " + RogueRun.PieceName((Kind)after[square]); }

        // Store the extra bit separately so existing 8×8 choices keep their IDs.
        internal static int EncodeForgePlan(int first, int steps, int second = -1, int secondSteps = 0) =>
            (first & 63) | ((first & 192) << 11) | (steps << 6) | (((second + 1) & 127) << 8) | (((second + 1) & 128) << 12) | (secondSteps << 15);
        public static int FirstForgeSquare(int plan) { return (plan & 63) | ((plan >> 11) & 192); }
        public static int SecondForgeSquare(int plan) { return (((plan >> 8) & 127) | ((plan >> 12) & 128)) - 1; }

        internal static int ForgeStepsAt(int plan, int square)
        {
            return FirstForgeSquare(plan) == square ? (plan >> 6) & 3 : SecondForgeSquare(plan) == square ? (plan >> 15) & 3 : 0;
        }

        internal static int ForgeStepCount(int plan)
        { return ((plan >> 6) & 3) + ((plan >> 15) & 3); }

        public static Position ApplyForge(Position position, int plan)
        {
            int first = FirstForgeSquare(plan), second = SecondForgeSquare(plan);
            int steps = (plan >> 6) & 3, secondSteps = (plan >> 15) & 3;
            if (plan < 0 || plan >= (1 << 20) || steps == 0 || first >= position.SquareCount || second >= position.SquareCount || second == first ||
                (second >= 0) != (secondSteps > 0) || steps + secondSteps > 3) return null;
            var board = Enumerable.Range(0, position.SquareCount).Select(square => position[square]).ToArray();
            board[first] = (int)Improve(board[first], steps);
            if (board[first] == 0) return null;
            if (second >= 0)
            {
                board[second] = (int)Improve(board[second], secondSteps);
                if (board[second] == 0) return null;
            }
            if (!ForgeTraining.QueenUnlocked(position.Training) &&
                (board[first] == (int)Kind.Queen || second >= 0 && board[second] == (int)Kind.Queen)) return null;
            var upgraded = new Position(board, 1, Castling.None, -1, 0);
            return upgraded.InCheck(-1) || upgraded.InCheck(1) || upgraded.LegalMoves().Count == 0 ? null : upgraded;
        }

        internal static Kind Improve(int piece, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                if (piece <= 0 || piece >= (int)Kind.Queen) return Kind.None;
                piece = piece == (int)Kind.Pawn ? (int)Kind.Knight :
                    piece == (int)Kind.Rook ? (int)Kind.Queen : (int)Kind.Rook;
            }
            return (Kind)piece;
        }

        private static Position FindUpgrade(Position position, out Kind improved)
        {
            for (int square = 0; square < position.SquareCount; square++)
            {
                var candidate = Upgrade(position, square, out improved);
                if (candidate != null) return candidate;
            }
            improved = Kind.None;
            return null;
        }

        public static Position Upgrade(Position position, int square, out Kind improved)
        {
            improved = Kind.None;
            if (square < 0 || square >= position.SquareCount || position[square] <= 0 || position[square] >= (int)Kind.Queen) return null;
            int piece = position[square];
            improved = piece == (int)Kind.Pawn ? Kind.Knight : piece == (int)Kind.Rook ? Kind.Queen : Kind.Rook;
            if (improved == Kind.Queen && !ForgeTraining.QueenUnlocked(position.Training)) { improved = Kind.None; return null; }
            var board = new int[position.SquareCount];
            for (int index = 0; index < position.SquareCount; index++) board[index] = position[index];
            board[square] = (int)improved;
            var candidate = new Position(board, 1, Castling.None, -1, 0);
            return !candidate.InCheck(-1) && candidate.LegalMoves().Count > 0 ? candidate : null;
        }
    }
}
