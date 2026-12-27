using System;
using System.Drawing;

namespace ClassicChess
{
    internal static class DialogArt
    {
        public static readonly Color Gold = Color.FromArgb(255, 208, 79);
        public static readonly Color Mint = Color.FromArgb(83, 242, 195);
        public static readonly Color Rose = Color.FromArgb(255, 116, 148);
        public static readonly Color Lilac = Color.FromArgb(202, 152, 255);
        public static readonly Color Muted = Color.FromArgb(196, 206, 242);
        public static readonly Color Inactive = Color.FromArgb(66, 58, 118);
        public static readonly Color Row = Color.FromArgb(36, 34, 74);

        public static readonly string[] Book = { "###..###", "#..##..#", "##.##.##", "#..##..#", "##.##.##", "#..##..#", "#..##..#", "###..###" };
        public static readonly string[] Screen = { "########", "#......#", "#.#..#.#", "#......#", "#......#", "########", "...##...", "..####.." };
        public static readonly string[] Spark = { "...#....", "...#..#.", "..###...", "#######.", "..###...", "...#..#.", "...#....", "........" };
        public static readonly string[] Gear = { "...##...", ".#.##.#.", ".######.", "###..###", "###..###", ".######.", ".#.##.#.", "...##..." };
        public static readonly string[] Sound = { "....#...", "...##.#.", "..#.#..#", "###.#..#", "###.#..#", "..#.#..#", "...##.#.", "....#..." };
        public static readonly string[] Game = { "......##", ".....###", "....###.", ".#.###..", "..###...", "..##....", ".#.##...", "#......." };
        public static readonly string[] Shield = { ".######.", "##....##", "#..##..#", "#.####.#", "#..##..#", ".#.##.#.", "..####..", "...##..." };
        public static readonly string[] Token = { "..####..", ".##..##.", "##.##.##", "#.####.#", "#.####.#", "##.##.##", ".##..##.", "..####.." };

        public static readonly string[] Archive = { ".######.", ".#....#.", "########", "#......#", "#..##..#", "#......#", "#......#", "########" };
        public static readonly string[] Trophy = { "########", "#.####.#", "#.####.#", ".######.", "..####..", "...##...", "...##...", "..####.." };
        public static readonly string[] Clock = { "..####..", ".#....#.", "#..#...#", "#..#...#", "#..###.#", "#......#", ".#....#.", "..####.." };
        public static readonly string[] Profile = { "..####..", ".######.", ".######.", "..####..", "........", ".######.", "########", "########" };
        public static readonly string[] Door = { "####....", "#..#....", "#..#.#..", "#....##.", "#..#####", "#....##.", "#..#.#..", "####...." };
        public static readonly string[] Flag = { "######..", "#.#####.", "#.######", "#..#####", "#.......", "#.......", "#.......", "###....." };
        public static readonly string[] Delete = { "..####..", "########", "........", ".######.", ".#.#..#.", ".#.#..#.", ".#.#..#.", ".######." };
        public static readonly string[] Plus = { "........", "...##...", "...##...", ".######.", ".######.", "...##...", "...##...", "........" };
        public static readonly string[] Back = { "........", "..#.....", ".##.....", "#######.", ".##...##", "..#...##", ".....##.", "........" };
        public static readonly string[] Minus = { "........", "........", "........", "########", "########", "........", "........", "........" };
        public static readonly string[] Close = { "#....#", ".#..#.", "..##..", "..##..", ".#..#.", "#....#" };
        public static readonly string[] Check = { "........", "......#.", ".....##.", "....##..", "#..##...", "####....", ".##.....", "........" };

        public static bool HasGraphic(Control control, GraphicEffects effect)
        {
            var form = control.FindForm();
            var chess = form as ChessWindow;
            if (chess != null) return chess.HasGraphic(effect);
            var dialog = form as PixelDialog;
            return dialog == null || dialog.HasDialogGraphic(effect);
        }

        public static Label Caption(string text, int pixels, Color ink, Rectangle bounds,
            ContentAlignment align = ContentAlignment.MiddleLeft)
        {
            return new PixelCaption(text, pixels, ink, bounds, align);
        }

        public static Label Label(string text, Font font, Color ink, Rectangle bounds,
            ContentAlignment align = ContentAlignment.MiddleLeft)
        {
            return new Label { Text = text, Font = font, ForeColor = ink, Bounds = bounds,
                BackColor = Color.Transparent, TextAlign = align };
        }

        public static void Glyph(Graphics g, string[] glyph, Point position, int scale, Color color)
        {
            using (var ink = new SolidBrush(color))
                for (int y = 0; y < glyph.Length; y++)
                for (int x = 0; x < glyph[y].Length; x++)
                    if (glyph[y][x] == '#')
                        g.FillRectangle(ink, position.X + x * scale, position.Y + y * scale, scale, scale);
        }

        public static void Card(Graphics g, Rectangle bounds, Color fill, Color accent, bool selected = false)
        {
            using (var bg = new SolidBrush(fill))
            using (var edge = new Pen(Color.FromArgb(selected ? 155 : 72, accent)))
            using (var line = new SolidBrush(Color.FromArgb(selected ? 255 : 142, accent)))
            {
                g.FillRectangle(bg, bounds);
                g.DrawRectangle(edge, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
                g.FillRectangle(line, bounds.X + 1, bounds.Y + 1, 3, bounds.Height - 2);
            }
        }

        public static void Scene(Graphics g, Rectangle box, Color accent, string[] glyph, int piece, int phase = 0)
        {
            const int padding = 2;
            int scale = Math.Min((box.Width - padding * 2) / 28, (box.Height - padding * 2) / 23);
            if (scale < 1) return;
            int cx = box.Left + box.Width / 2;
            int cy = box.Top + (box.Height - 23 * scale) / 2 + 12 * scale;
            using (var glow = new SolidBrush(Color.FromArgb(36, accent)))
            using (var tile = new SolidBrush(Color.FromArgb(115, accent)))
            using (var dark = new SolidBrush(Color.FromArgb(23, 18, 35)))
            {
                for (int i = 0; i < 4; i++)
                {
                    int w = (10 - i * 2) * scale;
                    g.FillRectangle(glow, cx - w, cy - 8 * scale + i * 4 * scale, w * 2, 4 * scale);
                }
                int floor = cy + 5 * scale;
                g.FillRectangle(dark, cx - 11 * scale, floor, 22 * scale, 6 * scale);
                for (int y = 0; y < 2; y++)
                for (int x = 0; x < 7; x++)
                    if ((x + y) % 2 == 0)
                        g.FillRectangle(tile, cx + (x * 3 - 10) * scale, floor + y * 2 * scale, 3 * scale, 2 * scale);
                g.FillRectangle(tile, cx - 11 * scale, floor + 4 * scale, 22 * scale, scale);
            }
            if (piece != 0)
                PixelArt.DrawPiece(g, new Rectangle(cx - 9 * scale, cy - 12 * scale, 18 * scale, 18 * scale), piece);
            else if (glyph != null)
            {
                Glyph(g, glyph, new Point(cx - 8 * scale + scale, cy - 11 * scale + scale), scale * 2, Color.FromArgb(26, 20, 38));
                Glyph(g, glyph, new Point(cx - 8 * scale, cy - 11 * scale), scale * 2, accent);
            }
            int drift = phase % 8 < 4 ? phase % 4 : 3 - phase % 4;
            int sparkScale = scale > 4 ? 2 : 1;
            Glyph(g, Spark, new Point(cx - 12 * scale, cy - 7 * scale - drift), sparkScale, accent);
            int rightSpark = Math.Min(cx + 8 * scale, box.Right - padding - Spark[0].Length * sparkScale);
            Glyph(g, Spark, new Point(rightSpark, cy - 12 * scale + drift), sparkScale, accent);
        }
    }

    internal class DialogArtPanel : Panel
    {
        private readonly Color accent;

        public DialogArtPanel(Rectangle bounds, Color accent)
        {
            this.accent = accent;
            BackColor = Color.FromArgb(36, 27, 53);
            Bounds = bounds;
        }

        internal bool Bare, RoyalFrame;
        private void PaintSurface(Graphics g)
        {
            if (Bare) return;
            if (RoyalFrame) { Royal.Frame(g,ClientRectangle,Math.Max(10,Height/48)); return; }
            if (Width < 4 || Height < 4) return;
            bool patterned = DialogArt.HasGraphic(this, GraphicEffects.Background);
            PixelBackdrop.Paint(g, ClientRectangle, BackColor, Color.FromArgb(27, 21, 42), accent, patterned ? 64 : 0);
            using (var border = new Pen(Color.FromArgb(105, accent)))
            using (var corners = new SolidBrush(Color.FromArgb(178, accent)))
            {
                g.DrawRectangle(border, 1, 1, Width - 3, Height - 3);
                PixelArt.Corners(g, Rectangle.Inflate(ClientRectangle, -2, -2), corners, 8);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e) { PaintSurface(e.Graphics); }
    }

    internal sealed class DialogIllustration : Control
    {
        private readonly Timer timer = new Timer { Interval = 110 };
        private Color accent;
        private readonly string[] glyph;
        private int piece;
        private int phase;

        public DialogIllustration(Rectangle bounds, Color accent, string[] glyph, int piece = 0)
        {
            Bounds = bounds;
            this.accent = accent;
            this.glyph = glyph;
            this.piece = piece;
            BackColor = Color.Transparent;
            timer.Tick += delegate { phase = (phase + 1) % 8; Invalidate(); };
        }

        public void SetPiece(int piece, Color accent)
        {
            this.piece = piece;
            this.accent = accent;
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (timer == null) return;
            UpdateMotion();
        }

        public void UpdateMotion()
        {
            var form = FindForm();
            timer.Enabled = Visible && form != null && form.Visible && SystemInformation.IsMenuAnimationEnabled &&
                DialogArt.HasGraphic(this, GraphicEffects.Ambient);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            DialogArt.Scene(e.Graphics, ClientRectangle, accent, glyph, piece, timer.Enabled ? phase : 0);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) timer.Dispose();
        }
    }
}
