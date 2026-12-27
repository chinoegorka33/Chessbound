using System;
using System.Diagnostics;
using System.Drawing;


namespace ClassicChess
{
    internal sealed class RoundLedger : Panel
    {
        private const int HighScore = 5000;
        private const int CelebrationDuration = 1100;
        private readonly Label heading, value, milestone, journal;
        private readonly ListBox items;
        private readonly ToolTip tip = new ToolTip();
        internal Label Multiplier;
        private int Unit(int y) => (int)Math.Round(y*(Parent is Panel ? Parent.Height/1080.0 : Height/642.0));
        internal Rectangle FactorBox => new(Width-PointsBox.Width,Unit(53),PointsBox.Width,Unit(70));
        internal Rectangle PointsBox => new(0,Unit(53),Width*19/44,Unit(70));
        private readonly Stopwatch celebration = new Stopwatch();
        private readonly Timer celebrationTimer = new Timer { Interval = 24 };
        private Game game;
        private bool celebrated, overThreshold;
        private int entryCount, moveCount, diceCount, heroPly;
        private RoundOutcome outcome;
        private int hoverIndex = -1;

        public RoundLedger()
        {
            BackColor = Color.Transparent;
            heading = DialogArt.Caption(Lang.Get("Очки за раунд"), 11, DialogArt.Muted, Rectangle.Empty, ContentAlignment.MiddleCenter);
            value = DialogArt.Caption("", 21, DialogArt.Gold, Rectangle.Empty, ContentAlignment.MiddleCenter);
            milestone = DialogArt.Caption("> " + HighScore.ToString("N0", Lang.Culture), 10, DialogArt.Gold, Rectangle.Empty,
                ContentAlignment.MiddleCenter);
            milestone.AccessibleName = Lang.Get("Более 5000 очков за раунд");
            milestone.Visible = false;
            journal = DialogArt.Caption(Lang.Get("Журнал боя"), 10, DialogArt.Lilac, Rectangle.Empty);
            items = new ListBox
            {
                BackColor = BackColor,
                ItemHeight = 46, 
                SelectionMode = SelectionMode.None, AccessibleName = Lang.Get("Начисления и потери очков")
            };
            items.DrawItem += DrawScore;
            items.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                int index = items.IndexFromPoint(e.Location);
                if (hoverIndex == index) return;
                hoverIndex = index;
                tip.SetToolTip(items, index >= 0 ? items.Items[index].ToString() : "");
            };
            items.MouseLeave += delegate { hoverIndex = -1; tip.SetToolTip(items, ""); };
            Controls.AddRange(new Control[] { heading, value, milestone, journal, items });
            heading.Visible = value.Visible = journal.Visible = false;
            celebrationTimer.Tick += delegate
            {
                if (celebration.ElapsedMilliseconds >= CelebrationDuration || !SystemInformation.IsMenuAnimationEnabled)
                    StopCelebration();
                Invalidate(ScoreBounds);
            };
        }

        public void UpdateScore(RogueRun run)
        {
            decimal points = run.RoundPoints;
            value.Text = rawPoints = Lang.Score(points);
            UpdateMilestone(run.Game, points);
            if (game == run.Game && entryCount == game.ScoreHistory.Count && moveCount == game.Moves.Count && diceCount==run.UsedDice.Count && heroPly==game.HeroActionPly && outcome == run.Outcome) return;
            game = run.Game;
            entryCount = game.ScoreHistory.Count;
            moveCount = game.Moves.Count;
            diceCount=run.UsedDice.Count;
            heroPly=game.HeroActionPly;
            outcome = run.Outcome;
            hoverIndex = -1;
            tip.SetToolTip(items, "");
            items.Items.Clear();
            foreach (RoundScore entry in run.RoundScores()) items.Items.Add(new LedgerItem(entry));
            LayoutEntries();
        }

        private void UpdateMilestone(Game current, decimal points)
        {
            bool sameRound = game == current;
            bool above = points > HighScore;
            if (!sameRound)
            {
                StopCelebration();
                celebrated = above;
            }
            else if (above && !celebrated)
            {
                celebrated = true;
                if (Visible && DialogArt.HasGraphic(this, GraphicEffects.Battle) && SystemInformation.IsMenuAnimationEnabled)
                {
                    celebration.Restart();
                    celebrationTimer.Start();
                }
            }
            if (overThreshold != above)
            {
                overThreshold = above;
                milestone.Visible = above;
                if (!above) StopCelebration();
                LayoutEntries();
                Invalidate(ScoreBounds, true);
            }
        }

        private void StopCelebration()
        {
            celebrationTimer.Stop();
            celebration.Reset();
        }

        private Rectangle ScoreBounds { get { return new Rectangle(6, 5, Width - 12, journal.Top - 10); } }

        private void DrawScore(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= items.Items.Count) return;
            var graphics = e.Graphics;
            var entry = (LedgerItem)items.Items[e.Index];
            var score = entry.Score;
            Color accent = score.IsLoss ? DialogArt.Rose : DialogArt.Mint;
            var row = Rectangle.Inflate(e.Bounds,0,-Math.Max(2,Unit(3)));
            BattleArt.Box(graphics,row,BattleArt.Night,Math.Max(3,Unit(6)));
            int size = Math.Max(13,Unit(21)), pad = Math.Max(4,Unit(10));
            using var number = new Font("PT Sans",size,FontStyle.Bold,GraphicsUnit.Pixel);
            using var text = new Font("BoldPixels",size,FontStyle.Regular,GraphicsUnit.Pixel);
            int width = Math.Min(Width/2,(int)Math.Ceiling(number.Native.MeasureText(entry.Points))+2);
            const TextFormatFlags flags = TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(graphics,entry.Points,number,new Rectangle(pad,row.Top,width,row.Height),
                score.IsLoss ? accent : BattleArt.Mint,flags);
            TextRenderer.DrawText(graphics,entry.Description,text,new Rectangle(pad+width+4,row.Top,
                Math.Max(1,Width-width-2*pad-4),row.Height),BattleArt.Ink,flags);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (items == null || Width < 16 || Height < 30) return;
            var g = e.Graphics;
            var a = PointsBox;
            var b = FactorBox;
            BattleArt.Title(g,heading.Text,new Rectangle(0,0,Width,Unit(42)),Math.Max(10,Unit(19)));
            int edge = Math.Max(1,Unit(2));
            BattleArt.Box(g,Rectangle.Inflate(a,-1,-1),BattleArt.RGB(0x354c8b),Math.Max(3,Unit(6)),BattleArt.RGB(0x638dd2),edge);
            BattleArt.Box(g,Rectangle.Inflate(b,-1,-1),Color.FromArgb(144+(int)(76*multiplierPulse),45,73),Math.Max(3,Unit(6)),BattleArt.RGB(0xd85c71),edge);
            int height = Math.Max(12,Unit(25));
            BattleArt.Title(g,value.Text,Rectangle.Inflate(a,-5,0),height);
            int cx = Width/2, cy = a.Top+a.Height/2;
            int k = Math.Max(2,Unit(3));
            using var ink = new SolidBrush(BattleArt.Ink);
            DialogArt.Glyph(g,new[]{"#...#",".#.#.","..#..",".#.#.","#...#"},new Point(cx-5*k/2,cy-5*k/2),k,ink.Color);
            BattleArt.Title(g,Multiplier?.Text.TrimStart('×',' ') ?? "1",Rectangle.Inflate(b,-5,0),height,
                multiplierPulse > 0 ? BattleArt.Gold : BattleArt.Ink);
            BattleArt.Box(g,new Rectangle(0,Unit(229),Width,edge),Royal.Border);
            BattleArt.Title(g,journal.Text,new Rectangle(0,journal.Top,Width/2,journal.Height),Math.Max(10,Unit(19)),null,-1);
            if (items.Items.Count == 0)
            {
                BattleArt.Title(g,Lang.Get("Пока без изменений"),new Rectangle(0,Unit(311),Width,Unit(48)),Math.Max(10,Unit(17)),BattleArt.Muted);
                if (Height > Unit(480)) Royal.Watermark(g,Width/2,Height-Unit(105),Math.Max(2,Width/35));
            }
            if (flowPulse > 0)
            {
                using var gold = new SolidBrush(Color.FromArgb((int)(255 * flowPulse), DialogArt.Gold));
                PixelArt.Corners(g, Rectangle.Inflate(a,-2,-2), gold, 8 + (int)(flowPulse * 14));
            }
            if (celebrationTimer.Enabled) PaintCelebration(g, a);
        }

        private void PaintCelebration(Graphics graphics, Rectangle card)
        {
            double time = Math.Min(1, celebration.Elapsed.TotalMilliseconds / CelebrationDuration);
            double fade = Math.Sin(Math.PI * time);
            int drift = (int)Math.Round(13 * time);
            var glow = Rectangle.Inflate(card, -2, -2);
            using (var edge = new SolidBrush(Color.FromArgb((int)(220 * fade), DialogArt.Gold)))
                PixelArt.Corners(graphics, glow, edge, 7 + drift);
            if (!DialogArt.HasGraphic(this, GraphicEffects.Icons)) return;
            Color spark = Color.FromArgb((int)(250 * fade), DialogArt.Gold);
            int top = card.Top + card.Height / 2 - 3;
            DialogArt.Glyph(graphics, DialogArt.Spark, new Point(card.Left + 8, top - drift), 1, spark);
            DialogArt.Glyph(graphics, DialogArt.Spark, new Point(card.Right - 16, top - drift), 1, spark);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (items != null) LayoutEntries();
        }

        public void ApplyMotion()
        {
            if (!DialogArt.HasGraphic(this, GraphicEffects.Battle)) StopCelebration();
            LayoutEntries();
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible && celebrationTimer != null) StopCelebration();
        }

        private double multiplierPulse, flowPulse;
        public void SetPulse(double multiplier, double flow)
        {
            multiplierPulse = multiplier;
            flowPulse = flow;
            Invalidate(ScoreBounds);
        }
        private string rawPoints = "";
        public void ShowTransfer(decimal remaining, bool active)
        {
            value.Text = active ? Lang.Score(remaining) : rawPoints;
        }
        private void LayoutEntries()
        {
            int width = Math.Max(1, Width);
            journal.SetBounds(0,Unit(249),width,Math.Max(15,Unit(40)));
            milestone.SetBounds(width/2,journal.Top,width/2,journal.Height);
            int listTop = journal.Bottom + Math.Max(3,Unit(5));
            int available = Math.Max(1, Height - listTop);
            items.ItemHeight = Math.Max(25,Unit(45));
            int rows = Math.Max(1, available / items.ItemHeight);
            items.SetBounds(0,listTop,width,Math.Min(available, rows*items.ItemHeight));
            bool hasEvents = items.Items.Count != 0;
            items.Visible = hasEvents;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing) return;
            tip.Dispose();
            celebrationTimer.Dispose();
        }

        private sealed class LedgerItem
        {
            public readonly RoundScore Score;
            public readonly string Points;

            public LedgerItem(RoundScore score)
            {
                Score = score;
                Points = (score.IsLoss ? "−" : "+") + Lang.Score(Math.Abs(decimal.Ceiling(score.Points)));
            }

            public string Description
            {
                get
                {
                    string piece = RogueRun.PieceName(Score.Piece).ToLowerInvariant();
                    string label = Score.Reason == ScoreReason.Mate ? (Score.IsLoss ? Lang.Get("Получен мат") : Lang.Get("Поставлен мат"))
                        : Score.Reason == ScoreReason.Remaining ? Lang.Get("Бонус: ") + piece
                        : Score.Reason == ScoreReason.UnusedMoves ? Lang.Get("Оставшиеся ходы")
                        : Score.Reason == ScoreReason.NearIdeal ? Lang.Get("Близко к идеалу")
                        : Score.Reason == ScoreReason.Shop ? (Score.ShopLabel ?? (Lang.Get("Герб: ") + piece))
                        : (Score.IsLoss ? Lang.Get("Потеря: ") : Lang.Get("Взятие: ")) + piece;
                    if (Score.Count > 1) label += " ×" + Score.Count;
                    return label;
                }
            }

            public override string ToString() { return Description + " " + Points; }
        }
    }
}
