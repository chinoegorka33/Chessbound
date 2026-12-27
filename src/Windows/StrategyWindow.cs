using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess
{
    internal sealed class StrategyCard : DialogArtPanel
    {
        private static readonly string[][] Emblems = new[]
        {
            "..###../..#.#../.#####./#.....#/#..#..#/#.....#/.#####.",
            "...#.../..###../..###../...#.../..###../..###../.#####.",
            "..###../.#...#./#..#..#/#.###.#/#..#..#/.#...#./..###..",
            ".##.##./###.###/.#####./..###../...#.../...#.../..###..",
            "#######/.#...#./..#.#../...#.../..#.#../.#...#./#######",
            "......#/.#...##/..#.##./...##../..###../.#...#./#......",
            ".######/.#....#/.#.##.#/###.#.#/.#.##.#/.#....#/.######",
            ".#####./##...##/#..#..#/#..#..#/.#...#./..#.#../...#...",
            "...##../..###../.####../###.#../#...#../..###../.#####.",
            "...#.../..#.#../.#.###./..###../...#.../..###../.#####.",
            "..###../.#...#./#.#.#.#/#..#..#/#....##/.#..##./..###..",
            ".######/.#....#/.#.##.#/.#....#/.#.##.#/.#....#/.######",
            "..###../.#...#./#..#..#/#..##.#/#.....#/.#...#./..###..",
            ".##.##./###.###/#######/.#####./..###../...#.../.......",
            ".#####./#######/#.#.#.#/#######/#.....#/#.###.#/#######",
            "####.../#...#../#...#../####.../#...#../#....#./#.....#",
            ".#.#.#./.#####./..###../..###../..###../.#####./#######",
            "###.###/#.#.#.#/##...##/...#.../..#.#../.#...#./#.....#",
            "#..#..#/##.#.##/.#####./..###../..###../...#.../..###..",
            "...#.../..###../.#####./...#.../.#####./..###../...#...",
            "#######/#.....#/#######/#..#..#/#.###.#/#.....#/#######",
            "...#.../.#####./.#...#./###.###/.#...#./.#####./...#...",
            "#.....#/.#...#./..#.#../...#.../..#.#../.##.##./#.....#",
            ".#####./.#...#./##.#.##/#.###.#/##.#.##/..#.#../...#...",
            ".##.##./###.###/..###../##.#.##/...#.../..###../#######",
            "..###../.#...#./#.#.#.#/#..#..#/#.#.#.#/.#...#./..###..",
            "....###/...###./..###../.###.../.##..#./##..#../#......",
            "##...../###..#./.##..../..##.../....##./.#..###/.....##",
            "...#.../..###../.#.#.#./##.#.##/#.###.#/.#####./..###..",
            "...#.../..#.#../.#...#./#..#..#/.#.#.#./..#.#../...#...",
            "#.....#/.##.##./.#####./..###../...#.../..###../.#####.",
            "##.#.##/#.###.#/#######/.#####./..###../.#####./##...##",
            "...#.../..###../.#####./#######/.#####./..###../...#...",
            "##...##/.##.##./..###../...#.../.#####./#..#..#/#######",
            "#######/.#.#.#./..###../...#.../..###../.#####./#######",
            "#..#..#/##.#.##/.##.##./..#.#../.##.##./##...##/#.....#",
            "..###../.#...#./#.#...#/#..#..#/#...#.#/.#...#./..###..",
            "...#.../#.###.#/#######/.#...#./..#.#../..###../.#####.",
            ".....##/....#.#/..###../.#...#./##..#../.#.#.../..#....",
            "#..#..#/.#.#.#./..###../.#.#.#./..###../..#.#../.#####."
        }.Select(pattern => pattern.Split('/')).ToArray();

        private readonly RogueStrategy strategy;
        private readonly string note;
        private readonly PixelButton action;
        private readonly bool reference;
        private bool focused;
        public bool Emphasized { get; set; }
        public RogueStrategy Card => strategy;
        private readonly Control veil;
        internal void Reveal(float amount)
        {
            if (veil == null) return;
            veil.Visible = amount < 1;
            veil.BackColor = Color.FromArgb((int)(255 * (1 - amount)), RGB(0x21112b));
        }
        internal double Glow { get; set; }
        private bool Highlighted { get { return Emphasized || focused || ClientRectangle.Contains(PointToClient(Application.Pointer)); } }

        public static string[] Emblem(RogueStrategy strategy) { return Emblems[strategy.Id - 1]; }

        public StrategyCard(RogueStrategy strategy, Rectangle bounds, string note, Action choose = null, bool reference = false)
            : base(bounds, ShopCardArt.Accent(strategy.Rarity))
        {
            this.strategy = strategy;
            this.note = note;
            this.reference = reference;
            AccessibleName = strategy.Name;
            AccessibleDescription = strategy.Detail;
            Bare = true;
            // Fade the entire card together, including the text and button.
            if (choose != null)
            {
                veil = new Control { Dock = DockStyle.Fill, Visible = false };
                Controls.Add(veil);
            }
            int pad = Math.Max(10, Math.Min(Width / 15, Height / 20));
            int buttonHeight = Math.Clamp(Height / 8, 36, 58);
            bool wide = reference && Width > Height;
            var copy = new RoyalCopy(strategy.Detail, Math.Clamp(Height / 29, 12, 18), Ink, 0)
            {
                Bounds = wide ? Royal.Part(ClientRectangle, 37, 47, 58, 38)
                    : Rectangle.FromLTRB(pad, Height * 53 / 100, Width - pad,
                        Height - pad - (choose == null ? note == null ? 0 : Height / 10 : buttonHeight + 4))
            };
            if (copy.Measure(copy.Width) > copy.Height) Tip = copy.Tip = strategy.Detail;
            Controls.Add(copy);
            if (choose == null) return;
            Color accent = ShopCardArt.Accent(strategy.Rarity);
            action = new PixelButton(Lang.Get("Выбрать"), Gold)
            {
                BattleFace = Gold,
                Bounds = new Rectangle(pad, Height - pad - buttonHeight, Width - 2 * pad, buttonHeight),
                AccessibleName = Lang.Get("Выбрать") + " · " + strategy.Name,
                AccessibleDescription = strategy.Detail,
                SelectionAccent = accent
            };
            action.Click += delegate { choose(); };
            action.GotFocus += delegate { focused = true; Invalidate(); };
            action.LostFocus += delegate { focused = false; Invalidate(); };
            action.MouseEnter += delegate { Invalidate(); };
            action.MouseLeave += delegate { Invalidate(); };
            Controls.Add(action);
        }

        public void SetActionEnabled(bool enabled)
        {
            if (action != null) action.Enabled = enabled;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var accent = ShopCardArt.Accent(strategy.Rarity);
            bool wide = reference && Width > Height;
            bool hover = Highlighted && !reference;
            var area = ClientRectangle;
            Box(g, Rectangle.Inflate(area, -2, -2), hover ? RGB(0x40213f) : Royal.Panel, 5,
                Emphasized ? Mint : hover ? Gold : Royal.Border, 2);
            if (hover)
            {
                using var brush = new SolidBrush(Gold);
                PixelArt.Corners(g, Rectangle.Inflate(area, -2, -2), brush, Math.Max(9, Width / 25));
            }
            int size = Math.Clamp(Height / 25, 12, 22);
            var art = wide ? Royal.Part(area, 4, 10, 30, 80) : Royal.Part(area, 10, 3, 80, 30);
            int cx = art.X + art.Width / 2, cy = art.Y + art.Height / 2;
            int unit = Math.Max(2, Math.Min(art.Height, art.Width) / 22);
            DrawStandard(g, cx, cy, unit, ShopCardArt.Face(strategy.Rarity), accent,
                DialogArt.HasGraphic(this, GraphicEffects.Icons) ? Emblem(strategy) : null, (int)strategy.Rarity + 1);
            var block = wide ? Royal.Part(area, 37, 0, 58, 100) : Royal.Part(area, 5, 0, 90, 100);
            Title(g, ShopCatalog.RarityName(strategy.Rarity), Royal.Part(block, 0, wide ? 15 : 33, 100, 7), size * 4 / 5, accent);
            Title(g, strategy.Name, Royal.Part(block, 0, wide ? 23 : 40, 100, wide ? 17 : 11), size + 2, Ink);
            var line = Royal.Part(block, 9, wide ? 43 : 52, 82, 1);
            Box(g, new(line.X, line.Y, line.Width, 1), Royal.Border);
            Star(g, line.X + line.Width / 2, line.Y, Math.Max(3, size / 4), accent, true);
            if (Glow > 0)
            {
                int radius = (int)(Width * (.13 + Glow * .32));
                Box(g, Rectangle.Inflate(area,-4,-4),Color.FromArgb((int)(34*Math.Sin(Math.PI * Glow)),Mint),4,Mint,2);
                for (int i = 0; i < 12; i++)
                {
                    double a = i * Math.PI / 6 + Glow * .22;
                    int x = cx + (int)(Math.Cos(a) * radius);
                    int y = cy + (int)(Math.Sin(a) * radius * .62);
                    Star(g, x,y, Math.Max(1,(int)(size * .49 * Math.Sin(Math.PI*Glow))), i % 2 == 0 ? Gold : Mint,i % 3 == 0);
                }
            }
            if (!string.IsNullOrEmpty(note))
            {
                var footer = Royal.Part(area, 5, 86, 90, 10);
                Box(g, footer, Royal.Selected, 3);
                Title(g, note, Rectangle.Inflate(footer, -6, 0), Math.Max(10, size * 3 / 4), Mint);
            }
        }

        // Stepped cloth, gilded crossbar and the strategy's own seven-pixel crest.
        internal static void DrawStandard(Graphics g, int x, int y, int u, Color face, Color trim, string[] icon, int rank)
        {
            void Stripe(int left, int top, int width, int h, Color c) =>
                Box(g, new(x + left * u, y + top * u, width * u, h * u), c);
            Stripe(-8, -9, 16, 15, Night);
            Stripe(-7, -8, 14, 13, trim);
            Stripe(-6, -8, 12, 12, face);
            for (int i = 0; i < 5; i++)
            {
                Stripe(-7 + i, 5 + i, 14 - 2 * i, 1, Night);
                Stripe(-7 + i, 4 + i, 14 - 2 * i, 1, trim);
                Stripe(-6 + i, 4 + i, 12 - 2 * i, 1, face);
            }
            Stripe(-9, -9, 18, 1, Gold);
            Stripe(-5, -10, 2, 3, trim);
            Stripe(3, -10, 2, 3, trim);
            if (icon != null) RoyalDialog.Glyph(g, icon, new(x - 4 * u, y - 6 * u, u * 8, u * 8), Ink);
            else Star(g, x, y - u * 2, 3 * u, Gold);
            for (int i = 0; i < rank; i++) Star(g, x + (i * 2 - rank + 1) * u, y + 4 * u, Math.Max(1, u * 2 / 3), trim, true);
            foreach (int side in new[] { -1, 1 })
            {
                Star(g, x + side * 10 * u, y - 2 * u, Math.Max(2, u), Gold);
                Star(g, x + side * 8 * u, y + 3 * u, Math.Max(1, u / 2), trim, true);
            }
        }
    }

    internal sealed class StrategyWindow : RoyalDialog
    {
        private readonly Timer timer = new Timer { Interval = 16 };
        private readonly List<StrategyCard> cards = new List<StrategyCard>();
        private readonly Label caption;
        private readonly bool animate;
        private readonly System.Diagnostics.Stopwatch clock = new();
        private int chosen = -1;
        private int RestTop => Head + ActionHeight + Gap;

        public StrategyWindow(RogueRun run, Size size, bool animate, Func<RogueStrategy, bool> choose)
            : base("Стратегическое усиление", size, DialogArt.Spark)
        {
            this.animate = animate;
            caption = new RoyalLabel(Lang.Format("Бой {0} · выбери одно из трёх", run.Round) +
                (run.DraftRoute ? "   ·   " + Lang.Format("Лимит {0}/{1}",run.DeploymentCost,run.ArmyLimit) : ""),
                new Rectangle(Pad, Head, Width - 2 * Pad, ActionHeight + Gap), Muted, TextSize, 0);
            Controls.Add(caption);
            int width = (Width - 2 * Pad - 2 * Gap) / 3;
            foreach (var strategy in run.StrategyOffers)
            {
                var card = new StrategyCard(strategy, new Rectangle(Pad + (width + Gap) * cards.Count, RestTop, width, Height - RestTop - Pad),
                    null, () => SelectCard(strategy, choose));
                cards.Add(card);
                Controls.Add(card);
            }
            timer.Tick += AnimateCards;
            GameAudio.Play(AudioCue.Upgrade);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!animate) return;
            foreach (var card in cards) { card.Hide(); card.SetActionEnabled(false); }
            clock.Restart();
            timer.Start();
        }

        private void AnimateCards(object sender, EventArgs e)
        {
            double ms = clock.Elapsed.TotalMilliseconds;
            if (chosen >= 0)
            {
                float t = UiMotion.Ease((float)ms / 390);
                for (int i=0; i<cards.Count; i++)
                {
                    var card = cards[i];
                    card.Top = RestTop + (int)(i == chosen ? -Gap * .65f * UiMotion.Pulse(t) : Gap * .7f * t);
                    card.Glow = i == chosen ? t : 0;
                    if (i != chosen) card.Reveal(1 - t);
                    card.Invalidate();
                }
                if (t >= 1) { timer.Stop(); DialogResult = DialogResult.OK; }
                return;
            }
            bool done = true;
            for (int i=0; i<cards.Count; i++)
            {
                float t = UiMotion.Ease(((float)ms - 90 - i * 58) / 310);
                var card = cards[i];
                card.Reveal(t);
                card.Top = RestTop + (int)(Gap * .7f * (1 - t));
                card.Visible = t > 0;
                card.Invalidate();
                done &= t >= 1;
            }
            if (!done) return;
            timer.Stop();
            foreach (var card in cards) card.SetActionEnabled(true);
        }

        private void SelectCard(RogueStrategy strategy, Func<RogueStrategy, bool> choose)
        {
            if (chosen >= 0) return;
            int index = cards.FindIndex(c => c.Card == strategy);
            if (!choose(strategy))
            {
                caption.ForeColor = DialogArt.Rose;
                caption.Text = Lang.Get("Не удалось сохранить выбор. Попробуй ещё раз.");
                GameAudio.Play(AudioCue.Invalid);
                return;
            }
            GameAudio.Play(AudioCue.Reward);
            if (!animate || index < 0) { DialogResult = DialogResult.OK; return; }
            chosen = index;
            caption.Text = strategy.Name;
            caption.ForeColor = Mint;
            cards[chosen].Emphasized = true;
            CancelButton.Enabled = false;
            foreach (var card in cards) card.SetActionEnabled(false);
            clock.Restart();
            timer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class StrategyStrip : Panel
    {
        private readonly PixelButton[] buttons = new PixelButton[RogueStrategy.Milestones.Length];
        private readonly ToolTip hints = new ToolTip();
        private readonly RogueStrategy[] displayed = new RogueStrategy[RogueStrategy.Milestones.Length];
        public event Action<RogueStrategy> Inspect;

        public StrategyStrip()
        {
            AccessibleName = Lang.Get("Стратегии забега");
            BackColor = Color.Transparent;
            for (int i = 0; i < buttons.Length; i++)
            {
                int stage = i;
                var button = new PixelButton("", DialogArt.Row, 10, disabledFace: DialogArt.Row) { Enabled = false };
                button.Click += delegate
                {
                    var open = Inspect;
                    if (open != null && displayed[stage] != null) open(displayed[stage]);
                };
                buttons[i] = button;
                Controls.Add(button);
            }
        }

        private bool battle;
        public void ShowRun(RogueRun run)
        {
            battle = run != null && !run.InShop;
            Visible = run != null && (battle || run.StrategyStartRound > 0);
            if (!Visible) return;
            LayoutButtons();
            for (int i = 0; i < buttons.Length; i++)
            {
                var card = run.StrategyAt(i);
                var button = buttons[i];
                displayed[i] = card;
                button.Enabled = card != null;
                button.TabStop = card != null;
                button.Face = card == null ? DialogArt.Row : ShopCardArt.Face(card.Rarity);
                button.SelectionAccent = card == null ? null : (Color?)ShopCardArt.Accent(card.Rarity);
                button.CenteredGlyph = card == null ? null : StrategyCard.Emblem(card);
                button.AccessibleName = card == null ? Lang.Format("Пустая ячейка стратегии · бой {0}", run.StrategyRounds[i]) :
                    card.Name + " · " + ShopCatalog.RarityName(card.Rarity);
                button.AccessibleDescription = card == null ? "" : card.Detail;
                button.BattleFace = battle ? (card == null ? BattleArt.RGB(i switch { 0 => 0x354c8b, 1 => 0x215049, _ => 0x503353 }) : ShopCardArt.Face(card.Rarity)) : null;
                button.BattleIcon = i;
                hints.SetToolTip(button, battle ? "" : button.AccessibleName);
                button.Invalidate();
            }
        }

        private void LayoutButtons()
        {
            int gap = battle ? Math.Max(4, Width / 32) : 4;
            int width = Math.Min(battle ? Width : 44, (Width - (buttons.Length - 1) * gap) / buttons.Length);
            if (width <= 0) return;
            int left = (Width - buttons.Length * width - (buttons.Length - 1) * gap) / 2;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                buttons[i].SetBounds(left, 0, width, Height);
                left += width + gap;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (buttons != null) LayoutButtons();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) hints.Dispose();
            base.Dispose(disposing);
        }
    }
}
