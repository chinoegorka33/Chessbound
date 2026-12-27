using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess
{
    internal sealed class BuffsWindow : RoyalDialog
    {
        private sealed class Entry
        {
            public readonly string Name, Detail, Source, Exchange;
            public readonly ShopRarity? Rarity;

            public Entry(string name, string detail, string source, ShopRarity? rarity = null, string exchange = null)
            { Name = name; Detail = detail; Source = source; Rarity = rarity; Exchange = exchange; }
        }

        internal BuffsWindow(RogueRun run, Size size, RogueStrategy selectedStrategy = null, bool profileHasStrategies = false)
            : base("Особенности", size, DialogArt.Shield)
        {
            var r = Content;
            int width = (r.Width - 2 * Gap) / 3;
            Rectangle Slot(int i) => new(r.X + (width + Gap) * i, r.Y, width, r.Height);
            var upgrades = new[]
            {
                Column(Slot(0), Lang.Get("Шашечная"), RGB(0xdfaeff), DialogArt.Token, Checkers(run)),
                Column(Slot(1), Lang.Get("Постоянные"), Mint, DialogArt.Shield, Permanent(run)),
                Column(Slot(2), Lang.Get("Временные"), Gold, DialogArt.Clock, Temporary(run))
            };
            string empty = Lang.Get("Нет действующих усложнений.");
            var challenges = new[]
            {
                Column(Slot(0), Lang.Get("Постоянные"), Royal.Rose, MutatorArt.Glyph(MutatorIcon.Sword), PermanentChallenges(run),empty),
                Column(Slot(1), Lang.Get("Временные"), Gold, DialogArt.Clock, TemporaryChallenges(run),empty),
                Column(Slot(2), Lang.Get("Модификаторы"), RGB(0xdfaeff), DialogArt.Gear, Modifiers(run),
                    Lang.Get("В этом забеге модификаторы не выбраны."))
            };
            var strategies = new List<Control>();
            int reserve = ActionHeight + Gap;
            for (int i = 0; i < RogueStrategy.Milestones.Length; i++)
            {
                var card = run.StrategyAt(i);
                var rect = Slot(i);
                rect.Height -= reserve;
                int battle = run.StrategyRounds[i];
                if (card != null)
                {
                    strategies.Add(new StrategyCard(card, rect, Lang.Format("Выбрано перед боем {0}", battle))
                    { Emphasized = card == selectedStrategy });
                    continue;
                }
                var blank = new Panel { Bounds = rect };
                blank.Paint += (_, e) =>
                {
                    var g = e.Graphics;
                    Box(g, Rectangle.Inflate(blank.ClientRectangle, -2, -2), Royal.Tile, 4, RGB(0x573356));
                    Royal.Watermark(g, blank.Width / 2, blank.Height * 2 / 5, Math.Max(2, blank.Height / 55));
                    Title(g, Lang.Get("Свободный слот"), Royal.Part(blank.ClientRectangle, 5, 57, 90, 12), TextSize, Muted);
                    Title(g, Lang.Format("Бой {0}", battle), Royal.Part(blank.ClientRectangle, 5, 72, 90, 10), TextSize, Gold);
                };
                strategies.Add(blank);
            }
            int next = run.StrategyRounds.Where((battle, index) => battle >= Math.Max(run.Round, run.StrategyStartRound) &&
                run.StrategyAt(index) == null).FirstOrDefault();
            string strategyStatus = run.StrategyStartRound == 0 ? Lang.Get(profileHasStrategies ?
                "Стратегии открыты в профиле. Начни новый забег." : "Открой обычные стратегии в Шашечной.") :
                next > 0 ? Lang.Format("Следующий выбор стратегии перед боем {0}.", next) : Lang.Get("Все доступные этапы выбора стратегии пройдены.");
            strategies.Add(new RoyalCopy(strategyStatus, TextSize, Muted, 0)
            { Bounds = new(r.X, r.Bottom - ActionHeight, r.Width, ActionHeight) });
            Tabs(["Усиления", "Стратегические усиления", "Усложнения"], selectedStrategy == null ? 0 : 1, tab =>
            {
                foreach (var column in upgrades) column.Visible = tab == 0;
                foreach (var card in strategies) card.Visible = tab == 1;
                foreach (var column in challenges) column.Visible = tab == 2;
            });
            Controls.AddRange(upgrades);
            Controls.AddRange(challenges);
            Controls.AddRange(strategies.ToArray());
            Footer();
        }

        private Panel Column(Rectangle area, string caption, Color accent, string[] icon, IEnumerable<Entry> entries, string empty = null)
        {
            var panel = new Panel { Bounds = area };
            var active = entries.OrderBy(item => item.Rarity ?? ShopRarity.Common).ToArray();
            int h = ActionHeight + Gap, pad = Gap, n = TextSize;
            panel.Paint += (_, e) =>
            {
                var g = e.Graphics;
                Royal.Frame(g, panel.ClientRectangle, n);
                Box(g, new(pad, h, panel.Width - pad * 2, 1), Royal.Border);
                if (HasDialogGraphic(GraphicEffects.Icons))
                {
                    Glyph(g, icon, new(pad, 4, h / 2 - 3, h - 5), accent);
                    if (active.Length == 0)
                        Glyph(g, icon, new(area.Width / 3, area.Height * 28 / 100, area.Width / 3, area.Height / 5), RGB(0x6a4269));
                }
            };
            panel.Controls.Add(new RoyalLabel(caption, new(pad + h / 2 + 5, 4, area.Width - 2 * pad - h - 8, h - 5), Ink, n));
            panel.Controls.Add(new RoyalLabel(active.Length.ToString(), new(area.Width - pad - h / 2, 4, h / 2, h - 5), accent, n + 1, 1));
            if (active.Length == 0)
            {
                panel.Controls.Add(new RoyalCopy(empty ?? Lang.Get("Нет действующих усилений."), n, Muted, 0)
                { Bounds = Royal.Part(panel.ClientRectangle, 8, 50, 84, 25) });
                return panel;
            }
            var rows = new List<Label>();
            foreach (var entry in active)
            {
                Color color = entry.Rarity.HasValue ? ShopCardArt.Accent(entry.Rarity.Value) : accent;
                string meta = entry.Source;
                if (entry.Rarity.HasValue) meta += " · " + ShopCatalog.RarityName(entry.Rarity.Value);
                rows.Add(new RoyalLabel(entry.Name, Rectangle.Empty, color, n, 0)
                { BackColor = Royal.Tile, MinimumSize = new Size(0, n * 2 + 4), Tip = entry.Name });
                rows.Add(new RoyalLabel(meta, Rectangle.Empty, Muted, Math.Max(10, n - 3)));
                rows.Add(new RoyalCopy(entry.Detail, n - 1, Ink));
                if (!string.IsNullOrEmpty(entry.Exchange))
                {
                    rows.Add(new RoyalLabel(Lang.Get("Взамен"), Rectangle.Empty, Mint, n - 2));
                    rows.Add(new RoyalCopy(entry.Exchange, n - 1, Mint));
                }
            }
            panel.Controls.Add(new WrappedTextPanel(rows.ToArray())
            { Bounds = new(pad, h + pad, area.Width - 2 * pad, area.Height - h - 2 * pad) });
            return panel;
        }

        private static IEnumerable<Entry> Checkers(RogueRun run)
        {
            string checkers = Lang.Get("До конца забега");
            foreach (var node in Progression.ActiveEffects(run.Upgrades))
            {
                if (node.Id == PermanentUpgrade.Purse ||
                    node.Id == PermanentUpgrade.Pawn && !run.DeveloperLoadout && run.Difficulty > 0 && run.Difficulty < 3) continue;
                string effect=node.Id==PermanentUpgrade.Savings && !(run.NewCourt && run.GraduatedDifficulty)
                    ? Lang.Get("В конце боя каждые 20 монет в кошельке приносят 1 монету. Награда за сам бой не учитывается.")
                    : node.Effect;
                yield return new Entry(node.Name, effect, checkers);
            }
            if (run.Hero != HeroPath.None)
                yield return new Entry(Heroism.Name(run.Hero) + " · " + Lang.Get("Ур. ") + run.HeroLevel,
                    Heroism.Description(run.Hero, run.HeroLevel, run.LegacyHero, run.NewCourt && run.GraduatedDifficulty) + (run.DraftRoute ? "\n" + Heroism.Specialty(run.Hero) : ""), checkers);
        }

        private static IEnumerable<Entry> Permanent(RogueRun run)
        {
            string duration = Lang.Get("До конца забега");
            if (run.HasFormation)
                yield return new Entry(Lang.Get("Расстановка"), Lang.Get(run.FormationActive ?
                    "Свой строй" : "Строй недоступен в этом бою. Позиции сохранены."), Lang.Get("Совет короны"));
            for (int i = 0; i < run.Equipment.Recruits.Count; i++)
            {
                var rarity = run.Equipment.RecruitTiers[i];
                var piece = run.Equipment.Recruits[i];
                string detail = Lang.Get("Наёмник возвращается в каждом следующем бою забега.");
                if (rarity != ShopRarity.Uncommon || piece == Kind.Pawn)
                {
                    if (ShopTiers.RecruitPoints[(int)rarity] > 0)
                        detail += "\n" + Lang.Format("Первое взятие бойца в каждом бою даёт +{0} очков.", ShopTiers.RecruitPoints[(int)rarity]);
                    if (rarity == ShopRarity.Epic) detail += "\n" + Lang.Get("Победа приносит 3 монеты, если боец сделал взятие и выжил.");
                    if (rarity == ShopRarity.Legendary)
                        detail += "\n" + Lang.Get("Первое взятие также возвращает один ход. Мат бойцом даёт 5 монет, против босса — 10.");
                }
                yield return new Entry(RogueRun.PieceName(piece) + " · " + ShopCatalog.ItemName(ShopItem.Recruit), detail, duration, rarity);
            }
            if (run.ExtraHeart)
                yield return new Entry(Lang.Get("Запасное сердце"), Lang.Get("Действует до первого смертельного удара."),
                    duration, ShopRarity.Legendary);
        }

        private static IEnumerable<Entry> Temporary(RogueRun run)
        {
            string duration = Lang.Get(run.InShop ? "Следующий бой" : "Текущий бой");
            foreach (var offer in ActiveShopOffers(run))
            {
                if (offer.Item == ShopItem.Recruit) continue;
                string detail = offer.Effect;
                if (offer.Item == ShopItem.Rest)
                {
                    if (!offer.Tiered || offer.Rarity != ShopRarity.Epic && !run.Equipment.RestScore) continue;
                    detail = Lang.Get(run.Equipment.RestScore ? "+500 очков в этом бою." :
                        "Отменяет обычную потерю жизни за поражение.");
                }
                int target = offer.Item == ShopItem.Crest ? run.Equipment.Crest :
                    offer.Item == ShopItem.Bounty ? run.Equipment.Bounty : -1;
                if (target >= 0)
                    detail = Lang.Format("Выбранная фигура: {0} · {1}",
                        RogueRun.PieceName((Kind)run.Shop.Preview[target]), Position.Name(target, run.BoardSize)) + "\n" + detail;
                if (offer.Item == ShopItem.Reinforce && run.Equipment.ForgePlan >= 0)
                {
                    var plan = run.Equipment.ForgePlan;
                    var preview = run.Shop.Preview;
                    var upgraded = RogueShop.ApplyForge(preview, plan);
                    if (upgraded != null)
                    {
                        var squares = new[] { RogueShop.FirstForgeSquare(plan), RogueShop.SecondForgeSquare(plan) };
                        detail = string.Join("\n", squares.Where(square => square >= 0).Select(square =>
                            RogueRun.PieceName((Kind)preview[square]) + " " + Position.Name(square, preview.Size) + " -> " +
                            RogueRun.PieceName((Kind)upgraded[square]))) + "\n\n" + detail;
                    }
                }
                yield return new Entry(offer.Name, detail, duration, offer.Rarity);
            }
        }

        private static IEnumerable<ShopOffer> ActiveShopOffers(RogueRun run)
        {
            return run.Shop != null && (run.InShop || run.Outcome == RoundOutcome.None) ?
                run.Shop.Stock.Where(offer => run.Has(offer.Item)) : Enumerable.Empty<ShopOffer>();
        }

        private static IEnumerable<Entry> PermanentChallenges(RogueRun run)
        {
            string duration = Lang.Get("До конца забега");
            if (run.GraduatedDifficulty)
            {
                var guard = run.NewCourt ? Kind.None : RogueDifficulty.BlackGuard(run.Difficulty);
                string entry = Lang.Format("Цены товаров в лавке ×{0}. Округление вверх.", RogueDifficulty.PriceFactor(run.Difficulty));
                if (guard != Kind.None)
                    entry += "\n" + Lang.Format("Гвардия чёрных · +1 {0}, если в строю есть место.", RogueRun.PieceName(guard).ToLower(Lang.Culture));
                yield return new Entry(RogueDifficulty.Name(run.Difficulty), entry, duration);
            }
            foreach (var rule in run.Rivals)
                yield return new Entry(rule.Name,rule.Description,duration);
            if (run.Equipment.HeartLimitLoss > 0)
            {
                var stake = ShopCatalog.ReferenceOffer(ShopItem.DoubleStake, ShopRarity.Legendary);
                yield return new Entry(stake.Name, Lang.Format("Текущий максимум жизней — {0}.", run.MaxHealth),
                    duration, stake.Rarity, stake.Effect);
            }
            if (run.EnemyReserves.Count > 0)
            {
                var pieces = run.EnemyReserves.GroupBy(kind => kind).Select(group => RogueRun.PieceName(group.Key) + " ×" + group.Count());
                yield return new Entry(Lang.Get("Резерв противника"), Lang.Get("Фигуры из резерва выходят в следующих боях, если хватает места.") +
                    "\n" + string.Join(", ", pieces), duration);
            }
            foreach (var strategy in run.Strategies.Where(card => card.Moves < 0 || card.Enemy != Kind.None || card.SecondEnemy != Kind.None))
                yield return new Entry(strategy.Name, strategy.Detail, duration, strategy.Rarity);
        }

        private static IEnumerable<Entry> TemporaryChallenges(RogueRun run)
        {
            bool next = run.InShop || run.Outcome != RoundOutcome.None;
            string duration = Lang.Get(next ? "Следующий бой" : "Текущий бой");
            if (run.PendingStalemate)
                yield return new Entry(Lang.Get("Первый пат"), Lang.Get("Повторный пат отнимет жизнь. Победа или поражение сбрасывают счётчик."),
                    duration);
            if (run.InShop || run.Outcome == RoundOutcome.None)
            {
                bool boss = run.IsBoss || run.BossShop;
                int penalty = boss ? 25 : run.LossFee;
                if (boss || penalty > 0)
                {
                    string name = boss ? Lang.Get("Чёрный маршал") : Lang.Format("Угроза {0}", run.Threat);
                    string reward = boss ? Lang.Format("За победу {0} базовых монет.", RogueRun.Reward(RoundOutcome.Win) + 15) : null;
                    yield return new Entry(name, Lang.Format("За потерю каждой фигуры начисляется ещё {0} очков штрафа до применения защиты.",
                        penalty), duration, exchange: reward);
                }
            }
            foreach (var offer in ActiveShopOffers(run).Where(item => !string.IsNullOrEmpty(item.CostText) && item.Item != ShopItem.Rest))
                yield return new Entry(offer.Name, offer.CostText, duration, offer.Rarity, offer.Effect);
        }

        private static IEnumerable<Entry> Modifiers(RogueRun run)
        {
            foreach (var rule in RunMutatorRule.Catalog.Where(item => run.HasMutator(item.Id)))
                yield return new Entry(rule.NameFor(run.PreviousMutatorRules), rule.DescriptionFor(run.PreviousMutatorRules),
                    (run.MandatoryRules & rule.Id) != 0 ? Lang.Get("Обязательно для этой сложности") :
                    Lang.Format("Множитель очков ×{0:0.##}", rule.FactorFor(run.PreviousMutatorRules)));
            if (run.HasMutator(RunMutator.SecondDuck))
                yield return new Entry(RunMutatorRule.ExtraDuck.Name, RunMutatorRule.ExtraDuck.Description,
                    (run.MandatoryRules & RunMutator.SecondDuck)!=0 ? Lang.Get("Обязательно для этой сложности") :
                    Lang.Format("Множитель очков ×{0:0.##}", RunMutatorRule.SecondDuckFactor));
        }

        internal static void Open(Form owner, RogueRun run, RogueStrategy selectedStrategy = null, bool profileHasStrategies = false)
        {
            using (var window = new BuffsWindow(run, ReadingSize(owner, 1390, 815), selectedStrategy, profileHasStrategies)) window.ShowDialog(owner);
        }

    }
}
