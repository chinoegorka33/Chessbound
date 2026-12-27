using System;
using System.Diagnostics;
using System.Drawing;

namespace ClassicChess
{
    internal sealed class TutorialDialogue : DialogArtPanel
    {
        private readonly Font body = new Font("PT Sans", 11);
        private readonly Label speaker, lesson, message;
        private readonly Panel speechCard;
        private readonly WrappedTextPanel speech;
        private readonly PixelButton next, skip;
        private readonly bool shop;
        private readonly Bitmap professor = CreateProfessor();

        internal event Action<bool> Dismissed;

        internal TutorialDialogue(bool shop = false) : base(Rectangle.Empty, DialogArt.Gold)
        {
            this.shop = shop;
            Visible = false;
            speaker = DialogArt.Caption(Lang.Get("Профессор Пешкин"), shop ? 15 : 12, DialogArt.Gold, Rectangle.Empty);
            lesson = DialogArt.Caption(Lang.Get("Обучение рогалику"), 9, DialogArt.Lilac, Rectangle.Empty);
            message = DialogArt.Label("", body, ProgressArt.Ink, Rectangle.Empty);
            speechCard = new Panel { BackColor = DialogArt.Row };
            speechCard.Paint += delegate(object sender, PaintEventArgs e)
            {
                if (speechCard.Width > 2 && speechCard.Height > 2)
                    DialogArt.Card(e.Graphics, speechCard.ClientRectangle, DialogArt.Row, DialogArt.Lilac);
            };
            speech = new WrappedTextPanel(message) { BackColor = DialogArt.Row };
            speechCard.Controls.Add(speech);
            next = new PixelButton(Lang.Get("Дальше"), PixelDialog.Positive, 10);
            skip = new PixelButton(Lang.Get("Пропустить"), DialogArt.Inactive, 9)
                { AccessibleName = Lang.Get("Пропустить обучение") };
            if (!shop)
            {
                next.BattleFace = BattleArt.RGB(0x24735e);
                skip.BattleFace = BattleArt.Purple;
            }
            next.Click += delegate { if (Dismissed != null) Dismissed(false); };
            skip.Click += delegate { if (Dismissed != null) Dismissed(true); };
            Controls.AddRange(new Control[] { speaker, lesson, speechCard, next, skip });
            AccessibleName = Lang.Get("Обучение рогалику");
        }

        internal void Present(string text, bool last)
        {
            if (message.Text != text)
            {
                message.Text = text;
                AccessibleDescription = text;
                speech.Fit();
            }
            next.Text = Lang.Get(last ? "Понятно" : "Дальше");
            skip.Visible = !last;
            Show();
        }

        internal int MeasureHeight(int width)
        {
            int height = speech.MeasureContent(Math.Max(40, width - 32));
            const int compactChrome = 33 + 33 + 2 + 8;
            const int regularChrome = 46 + 41 + 2 + 8;
            return height + compactChrome < 162 ? height + compactChrome : height + regularChrome;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (speech == null || Width < 120 || Height < 90) return;

            bool compact = !shop && Height < 162;
            int textLeft = shop ? Math.Min(142, Width / (Width < 420 ? 4 : 3)) : 8;
            int titleLeft = shop ? textLeft : 45;
            int speechTop = compact ? 33 : 46;
            int actionHeight = compact ? 33 : 41;
            speaker.SetBounds(titleLeft, 5, Width - titleLeft - 8, 24);
            lesson.Visible = !compact;
            lesson.SetBounds(titleLeft, 28, Width - titleLeft - 8, 15);
            speechCard.SetBounds(textLeft, speechTop, Width - textLeft - 8, Height - speechTop - actionHeight - 2);
            speech.SetBounds(8, 4, speechCard.Width - 16, speechCard.Height - 8);
            int nextWidth = Math.Min(157, Width * 43 / 100);
            next.SetBounds(Width - nextWidth - 4, Height - actionHeight, nextWidth, actionHeight - 3);
            skip.SetBounds(4, Height - actionHeight, Math.Min(220, next.Left - 6), actionHeight - 3);
            skip.Text = Lang.Get(Width >= 365 ? "Пропустить обучение" : "Пропустить");
            next.InlineGlyph = Width >= 365 ? DialogArt.Check : null;
            skip.InlineGlyph = Width >= 365 ? DialogArt.Back : null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (speechCard.Width <= 1) return;
            var g = e.Graphics;
            var portrait = shop
                ? new Rectangle(9, 9, speechCard.Left - 17, Height - 53)
                : new Rectangle(8, 4, 31, Height < 162 ? 27 : 34);
            DialogArt.Card(g, portrait, Color.FromArgb(48, 36, 65), DialogArt.Gold, true);
            if (shop)
            {
                int picture = Math.Min(92, Math.Min(portrait.Width - 9, portrait.Height - 8));
                DrawProfessor(g, new Rectangle(portrait.Left + (portrait.Width - picture) / 2,
                    portrait.Top + (portrait.Height - picture) / 2, picture, picture));
                int y = portrait.Top + (portrait.Height + picture) / 2 - 7;
                using (var wood = new SolidBrush(Color.FromArgb(132, 82, 56)))
                using (var trim = new SolidBrush(Color.FromArgb(218, 156, 92)))
                {
                    g.FillRectangle(wood, portrait.Left + 8, y, portrait.Width - 16, Math.Min(13, portrait.Bottom - y - 4));
                    g.FillRectangle(trim, portrait.Left + 6, y, portrait.Width - 12, 3);
                }
            }
            else DrawProfessor(g, Rectangle.Inflate(portrait, -2, -2));
        }

        private static Bitmap CreateProfessor()
        {
            var bitmap = new Bitmap(80, 80);
            using (var portrait = Graphics.FromImage(bitmap))
            {
                PixelArt.DrawPiece(portrait, new Rectangle(0, 0, 80, 80), (int)Kind.Pawn);
                using (var frames = new Pen(Color.FromArgb(46, 34, 48), 2))
                using (var lenses = new SolidBrush(Color.FromArgb(157, 213, 222)))
                using (var moustache = new SolidBrush(Color.FromArgb(70, 43, 49)))
                {
                    var left = new Rectangle(25, 22, 14, 11);
                    var right = new Rectangle(41, 22, 14, 11);
                    portrait.FillRectangle(lenses, left);
                    portrait.FillRectangle(lenses, right);
                    portrait.DrawRectangle(frames, left);
                    portrait.DrawRectangle(frames, right);
                    portrait.DrawLine(frames, left.Right, left.Top + 4, right.Left, right.Top + 4);
                    portrait.FillPolygon(moustache, new[] { new Point(18, 34), new Point(25, 38),
                        new Point(33, 34), new Point(40, 39), new Point(47, 34), new Point(55, 38),
                        new Point(62, 34), new Point(59, 44), new Point(48, 46), new Point(40, 43),
                        new Point(32, 46), new Point(21, 44) });
                }
            }
            return bitmap;
        }

        private void DrawProfessor(Graphics g, Rectangle bounds)
        {
            var state = g.Save();
            g.DrawImage(professor, bounds, 0, 0, 80, 80, GraphicsUnit.Pixel);
            g.Restore(state);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { professor.Dispose(); body.Dispose(); }
        }
    }

    internal sealed class TutorialArrow : Control
    {
        private const int MarkerWidth = 30, MarkerHeight = 33, ShapeHeight = 20;
        private static readonly Point[] Outline = { new Point(15, 0), new Point(29, 14), new Point(24, 19),
            new Point(15, 10), new Point(6, 19), new Point(1, 14) };
        private static readonly Point[] Face = { new Point(15, 3), new Point(26, 14), new Point(24, 16),
            new Point(15, 7), new Point(6, 16), new Point(4, 14) };
        private readonly Timer frame = new Timer { Interval = 16 };
        private readonly Stopwatch motionTime = new Stopwatch();
        private Rectangle anchor;
        private bool pointsUp, motion = true;
        private int travel;

        internal TutorialArrow()
        {
            TabStop = false;
            Size = new Size(MarkerWidth, ShapeHeight);
            Visible = false;
            frame.Tick += delegate
            {
                int next = (int)Math.Round(4 * (1 - Math.Cos(motionTime.Elapsed.TotalSeconds * Math.PI * 2 / .95)));
                if (next == travel) return;
                travel = next;
                MoveMarker();
            };
        }

        internal void SetMotion(bool enabled)
        {
            motion = enabled;
            UpdateMotion();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            UpdateMotion();
        }

        private void UpdateMotion()
        {
            bool animate = Visible && motion && SystemInformation.IsMenuAnimationEnabled;
            if (frame.Enabled == animate) return;
            if (animate) motionTime.Restart();
            else motionTime.Reset();
            frame.Enabled = animate;
            travel = 0;
            MoveMarker();
        }

        internal void PointAt(Rectangle target, Rectangle dialogue)
        {
            int left = Math.Max(0, Math.Min(Parent.ClientSize.Width - MarkerWidth,
                target.Left + (target.Width - MarkerWidth) / 2));
            const int gap = 1;
            var below = new Rectangle(left, target.Bottom + gap, MarkerWidth, MarkerHeight);
            var above = new Rectangle(left, target.Top - MarkerHeight - gap, MarkerWidth, MarkerHeight);
            bool belowFits = Parent.ClientRectangle.Contains(below) && !below.IntersectsWith(dialogue);
            bool aboveFits = Parent.ClientRectangle.Contains(above) && !above.IntersectsWith(dialogue);
            pointsUp = belowFits && (!aboveFits || dialogue.Top >= target.Bottom);
            anchor = pointsUp ? below : above;
            if (!belowFits && !aboveFits)
            {
                pointsUp = dialogue.Top < target.Top;
                int y = pointsUp ? target.Bottom - MarkerHeight : target.Top;
                anchor.Y = Math.Max(0, Math.Min(Parent.ClientSize.Height - MarkerHeight, y));
            }
            UpdateShape();
            MoveMarker();
            if (!Visible)
            {
                Show();
                BringToFront();
            }
        }

        private void MoveMarker()
        {
            if (anchor.IsEmpty) return;
            Point next = anchor.Location;
            next.Y += pointsUp ? 2 + travel : MarkerHeight - ShapeHeight - 2 - travel;
            if (Location != next)
            {
                var old = Bounds;
                Location = next;
                if (Visible && Parent != null) Parent.Invalidate(old, true);
            }
        }


        private Point[] PositionArrow(Point[] shape)
        {
            return pointsUp ? shape : Array.ConvertAll(shape, point => new Point(point.X, ShapeHeight - 1 - point.Y));
        }

        private void UpdateShape()
        {
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var edge = new SolidBrush(Color.FromArgb(66, 37, 45)))
            using (var light = new SolidBrush(Color.FromArgb(255, 223, 123)))
            {
                e.Graphics.FillPolygon(edge, PositionArrow(Outline));
                e.Graphics.FillPolygon(light, PositionArrow(Face));
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                frame.Stop();
            }
            base.Dispose(disposing);
            if (disposing) frame.Dispose();
        }
    }
}
