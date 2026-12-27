using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess
{
    internal static class ProgressArt
    {
        public static readonly Color Ink = Color.FromArgb(251, 237, 214);
        public static readonly Color Muted = Color.FromArgb(196, 188, 206);
        public static readonly Color Gold = Color.FromArgb(239, 197, 120);
        public static readonly Color Card = Color.FromArgb(31, 26, 45);
        public static readonly Color Teal = Color.FromArgb(120, 205, 183);
        public static readonly Color Rule = Color.FromArgb(101, 85, 116);
        private static readonly string[] Tiers =
            { "Обычное", "Необычное", "Редкое", "Эпическое", "Легендарное", "Божественное", "Секретное" };
        private static readonly Color[] Colors = { Muted, Teal, Color.FromArgb(138, 193, 248),
            Color.FromArgb(208, 163, 249), Gold, Color.FromArgb(255, 232, 164), Color.FromArgb(247, 151, 202) };

        public static string TierName(AchievementTier tier) { return Lang.Get(Tiers[(int)tier]); }
        public static Color TierColor(AchievementTier tier) { return Colors[(int)tier]; }
        public static void Badge(Graphics g, Rectangle box, Kind icon, Color accent)
        {
            using (var frame = new Pen(accent))
            using (var corners = new SolidBrush(accent))
            {
                g.DrawRectangle(frame, box.X + 2, box.Y + 2, box.Width - 5, box.Height - 5);
                PixelArt.Corners(g, box, corners, 8);
                box.Inflate(-5, -5);
                PixelArt.DrawPiece(g, box, (int)icon);
            }
        }

        public static void Paragraph(Graphics g, string text, Font font, Rectangle bounds, Color color)
        {
            TextRenderer.DrawText(g, text, font, bounds, color, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix |
                TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.PreserveGraphicsClipping);
        }
    }

    internal sealed class AchievementsWindow : RoyalDialog
    {
        private readonly Achievement[] entries;
        private readonly ListBox list;
        private readonly Panel details;
        private readonly RoyalCopy description;
        private readonly int earnedCount;
        private readonly ProfileProgress progress;
        private readonly bool developerMode;
        private readonly PixelButton[] categories = new PixelButton[Enum.GetValues<AchievementGroup>().Length];
        private AchievementGroup group;
        private int status;
        private readonly Rectangle results;
        private bool Earned(Achievement entry) => developerMode || progress.Unlocked(entry);

        public AchievementsWindow(ProfileProgress progress, bool developerMode = false, Size? size = null)
            : base("Достижения", size ?? ReadingSize(null, 1340, 828), DialogArt.Trophy)
        {
            this.progress = progress;
            this.developerMode = developerMode;
            entries = Progression.Achievements.Where(a => a.Tier != AchievementTier.Secret || Earned(a)).OrderBy(a => a.Tier).ToArray();
            earnedCount = entries.Count(Earned);
            string[] labels = ["Все", "Маршрут", "Тактика", "Отряд", "Лавка", "Испытания", "Классика", "Коллекции"];
            int height = Math.Max(28,ActionHeight*4/5);
            int gap = Math.Max(3,Gap/3);
            for (int i=0;i<categories.Length;i++)
            {
                var category = (AchievementGroup)i;
                int x = Content.X + (Content.Width+gap)*i/categories.Length;
                int end = Content.X + (Content.Width+gap)*(i+1)/categories.Length-gap;
                var button = categories[i] = new PixelButton(Lang.Get(labels[i]),Royal.Tile)
                    { Bounds = new(x, Content.Y, end-x, height) };
                button.RoyalPaint = (g,rect,over) =>
                {
                    Royal.TileBox(g,rect,category==group,over);
                    Title(g,button.Text,Rectangle.Inflate(rect,-5,0),TextSize-2,category==group ? Gold : Ink);
                };
                button.Click += delegate { group = category; Filter(status); };
                Controls.Add(button);
            }
            var r = results = Rectangle.FromLTRB(Content.X,Content.Y+height+Gap,Content.Right,Content.Bottom);
            int width = (r.Width - Gap) * 49 / 100, rows = Math.Clamp(r.Height / 54, 6, 11);
            int step = (r.Height - 2 * Gap) / rows;
            list = new ListBox
            {
                ItemHeight = step,
                AccessibleName = Lang.Get("Достижения"),
                BackColor = Royal.Panel,
                Bounds = new(r.X + Gap, r.Y + Gap, width - 2 * Gap, step * rows)
            };
            list.DrawItem += DrawEntry;
            list.MouseMove += delegate { list.Invalidate(); };
            list.MouseLeave += delegate { list.Invalidate(); };
            details = new Panel { Bounds = Rectangle.FromLTRB(r.X + width + Gap, r.Top, r.Right, r.Bottom) };
            details.Paint += DrawDetails;
            description = new RoyalCopy("", TextSize, Ink, 0) { Bounds = Royal.Part(details.ClientRectangle, 6, 69, 88, 28) };
            details.Controls.Add(description);
            list.SelectedIndexChanged += delegate
            {
                var a = list.SelectedItem as Achievement;
                description.Text = a?.Description ?? "";
                details.AccessibleName = a?.Name ?? "";
                details.Invalidate(true);
            };
            Tabs(["Все достижения", "Получено", "Не открыто"], 0, Filter);
            Controls.AddRange([list, details]);
            Footer();
            ActiveControl = list;
        }

        private void Filter(int mode)
        {
            status = mode;
            var selected = list.SelectedItem as Achievement;
            list.Items.Clear();
            list.Items.AddRange(entries.Where(a => (group == AchievementGroup.All || a.Group == group) &&
                (mode == 0 || Earned(a) == (mode == 1))).ToArray());
            list.Visible = details.Visible = list.Items.Count > 0;
            if (list.Items.Count > 0) list.SelectedIndex = selected != null && list.Items.Contains(selected) ? list.Items.IndexOf(selected) : 0;
            else list.SelectedIndex = -1;
            Invalidate(true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            var g = e.Graphics;
            var track = new Rectangle(Width * 49 / 100, Head / 2 - 3, CancelButton.Left - Gap - Width * 49 / 100, 9);
            Title(g, Lang.Get("Открыто  ") + earnedCount + " / " + entries.Length, Royal.Part(new(track.X, 0, track.Width, Head), 0, 0, 44, 100), TextSize, Gold, -1);
            track = Royal.Part(track, 47, 0, 53, 100);
            Box(g, track, RGB(0x573653), 2);
            if (earnedCount > 0) Box(g, track with { Width = track.Width * earnedCount / entries.Length }, Mint, 2);
            if (list.Items.Count > 0)
                Royal.Frame(g, new(results.X, results.Y, list.Width + Gap * 2, results.Height), TextSize);
            else
            {
                Royal.Frame(g, results, TextSize);
                RoyalMedal.Draw(g, Royal.Part(results, 30, 11, 40, 47), (int)Kind.Queen, Muted, false);
                Title(g, Lang.Get("Нет достижений в этой категории."), Royal.Part(results, 6, 62, 88, 17), TextSize, Muted);
            }
        }

        private void DrawEntry(object sender, DrawItemEventArgs e)
        {
            var a = (Achievement)list.Items[e.Index];
            bool done = Earned(a), active = e.State.HasFlag(DrawItemState.Selected);
            var g = e.Graphics;
            var r = Rectangle.Inflate(e.Bounds, -1, -2);
            var rarity = ProgressArt.TierColor(a.Tier);
            bool hover = r.Contains(list.PointToClient(Application.Pointer)) || (active && list.Focused && Application.KeyboardFocus);
            if (active || hover) Royal.TileBox(g, r, active, hover);
            else Box(g, r, e.Index % 2 == 0 ? Royal.Tile : RGB(0x382040), 3);
            int s = r.Height - 6;
            if (HasDialogGraphic(GraphicEffects.Icons))
                PixelArt.DrawPiece(g, new(r.X + 5, r.Y + 3, s, s), (int)a.Icon);
            else s = 1;
            int x = r.X + s + 12;
            Title(g, a.Name, new(x, r.Y, r.Width * 60 / 100 - s - 12, r.Height), TextSize - 1, active ? Mint : Ink, -1);
            Title(g, ProgressArt.TierName(a.Tier), Royal.Part(r, 62, 0, 28, 100), Math.Max(9, TextSize - 4), rarity, -1);
            Glyph(g, done ? DialogArt.Check : DialogArt.Minus, Royal.Part(r, 91, 22, 7, 56), done ? Mint : Royal.Border);
        }

        private void DrawDetails(object sender, PaintEventArgs e)
        {
            if (list.SelectedItem is not Achievement a) return;
            var g = e.Graphics;
            var r = details.ClientRectangle;
            Color rarity = ProgressArt.TierColor(a.Tier);
            bool done = Earned(a);
            Royal.Frame(g, r, TextSize);
            Title(g, ProgressArt.TierName(a.Tier), Royal.Part(r, 5, 3, 90, 9), TextSize, rarity);
            bool collection = a.Group == AchievementGroup.Collection;
            RoyalMedal.Draw(g, Royal.Part(r, 10, 12, 80, collection ? 21 : 34), (int)a.Icon, rarity, done);
            Title(g, a.Name, Royal.Part(r, 5, collection ? 33 : 46, 90, 11), TextSize + 5, Ink);
            if (collection)
            {
                var (count,goal) = progress.Discoveries.Count(a.Id);
                if (done) count = goal;
                var bar = Royal.Part(r,10,48,59,3);
                Box(g,bar,Royal.Tile,2);
                if (count > 0) Box(g,bar with { Width = bar.Width*count/goal },Mint,2);
                Title(g,$"{count} / {goal}",Royal.Part(r,70,44,21,10),TextSize,Gold);
                if (!done)
                {
                    Title(g,Lang.Format("Попробуй · {0}",progress.Discoveries.Next(a.Id)),
                        Royal.Part(r,5,55,90,11),TextSize,Mint);
                    return;
                }
            }
            var chip = Royal.Part(r, 28, 58, 44, 8);
            Box(g, chip, done ? Royal.Selected : Royal.Tile, 3);
            Title(g, Lang.Get(done ? "Получено" : "Не открыто"), chip, TextSize - 2, done ? Mint : Muted);
        }
    }

    internal sealed class AchievementToast : IDisposable
    {
        private sealed class Entry
        {
            public string Heading, Message;
            public Kind Icon;
            public Color Accent;
            public AudioCue Sound;
        }

        private const int EnterTime = 320, HoldTime = 3460, ExitTime = 300, FrameInterval = 10;
        private readonly Form owner;
        private readonly Queue<Entry> pending = new Queue<Entry>();
        private readonly Timer timer = new Timer { Interval = FrameInterval };
        private readonly Stopwatch clock = new Stopwatch();
        private Popup popup;
        private bool animate, exiting;

        public AchievementToast(Form owner)
        {
            this.owner = owner;
            timer.Tick += delegate { Advance(); };
            owner.LocationChanged += FollowOwner;
            owner.ClientSizeChanged += FollowOwner;
            owner.VisibleChanged += FollowOwner;
            owner.Disposed += OwnerDisposed;
        }

        public void Push(Achievement a)
        {
            pending.Enqueue(new Entry
            {
                Heading = Lang.Get("Достижение  ·  ") + ProgressArt.TierName(a.Tier),
                Message = a.Name,
                Icon = a.Icon,
                Accent = ProgressArt.TierColor(a.Tier),
                Sound = AudioCue.Achievement
            });
            if (popup == null) Next();
        }

        public void Push(int amount)
        {
            string noun = Lang.Count(amount, "шашка", "шашки", "шашек");
            pending.Enqueue(new Entry
            {
                Heading = Lang.Get("Награда за босса"),
                Message = "+" + amount + " " + noun,
                Icon = Kind.Pawn,
                Accent = ProgressArt.Gold,
                Sound = AudioCue.Reward
            });
            if (popup == null) Next();
        }

        public void Clear()
        {
            pending.Clear();
            Next();
        }

        private void Next()
        {
            timer.Stop();
            clock.Reset();
            if (popup != null) { popup.Dispose(); popup = null; }
            if (pending.Count == 0 || !owner.Visible) return;
            Entry current = pending.Dequeue();
            var chess = owner as ChessWindow ?? owner.Owner as ChessWindow;
            animate = SystemInformation.IsMenuAnimationEnabled && (chess == null || chess.HasGraphic(GraphicEffects.Transitions));
            exiting = false;
            popup = new Popup(CreateCard(current));
            popup.AccessibleName = current.Heading + " " + current.Message;
            Present(animate ? 0 : 1);
            popup.Show(owner);
            GameAudio.Play(current.Sound, 340);
            clock.Restart();
            timer.Interval = animate ? FrameInterval : HoldTime;
            timer.Start();
        }

        private void Advance()
        {
            if (popup == null) return;
            long elapsed = clock.ElapsedMilliseconds;
            if (!animate || elapsed >= EnterTime + HoldTime + ExitTime) { Next(); return; }
            if (elapsed < EnterTime)
                Present(1 - Math.Pow(1 - elapsed / (double)EnterTime, 3));
            else if (elapsed < EnterTime + HoldTime)
            {
                Present(1);
                timer.Interval = Math.Max(1, EnterTime + HoldTime - (int)elapsed);
            }
            else
            {
                if (!exiting) { exiting = true; timer.Interval = FrameInterval; }
                double remaining = (EnterTime + HoldTime + ExitTime - elapsed) / (double)ExitTime;
                Present(1 - Math.Pow(1 - remaining, 2));
            }
        }

        private void FollowOwner(object sender, EventArgs e)
        {
            if (!owner.Visible) { Clear(); return; }
            if (popup != null) Present(popup.Opacity);
            else if (pending.Count != 0) Next();
        }

        private void Present(double visible)
        {
            var area = owner.RectangleToScreen(owner.ClientRectangle);
            var position = new Point(area.Right - popup.Width - 24,
                area.Bottom - popup.Height - 24 + (int)Math.Round(20 * (1 - visible)));
            if (popup.Location != position) popup.Location = position;
            if (popup.Opacity != visible) popup.Opacity = visible;
        }

        private Bitmap CreateCard(Entry entry)
        {
            var card = new Bitmap(406, 102);
            using var g = Graphics.FromImage(card);
            g.Clear(Night);
            Royal.Frame(g, new(0, 0, card.Width, card.Height), 13);
            RoyalMedal.Draw(g, new(8, 7, 88, 88), (int)entry.Icon, entry.Accent, true);
            Title(g, entry.Heading, new(98, 12, 290, 31), 13, entry.Accent, -1);
            Title(g, entry.Message, new(98, 43, 290, 42), 18, Ink, -1);
            return card;
        }

        private void OwnerDisposed(object sender, EventArgs e) { Dispose(); }

        public void Dispose()
        {
            owner.LocationChanged -= FollowOwner;
            owner.ClientSizeChanged -= FollowOwner;
            owner.VisibleChanged -= FollowOwner;
            owner.Disposed -= OwnerDisposed;
            Clear();
            timer.Dispose();
        }

        internal sealed class Popup : Form
        {
            private readonly Bitmap card;

            public Popup(Bitmap card)
            {
                this.card = card;
                StartPosition = FormStartPosition.Manual;
                ClientSize = card.Size;
            }




            protected override void OnPaintBackground(PaintEventArgs e) { }
            protected override void OnPaint(PaintEventArgs e) { e.Graphics.DrawImageUnscaled(card, 0, 0); }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing) card.Dispose();
            }
        }
    }
}
