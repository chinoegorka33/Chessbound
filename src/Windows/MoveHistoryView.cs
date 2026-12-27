using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess
{
    internal sealed class MoveHistoryView : Panel
    {
        private int Unit => Math.Clamp(Math.Min(Width / 17, Height / 43), 10, 28);
        private int Inset => Unit * 6 / 5;
        private int HeaderTop => Unit * 4;
        private int HeaderHeight => Unit * 2;
        private int NumberWidth => Math.Max(26, Width / 6);
        private readonly RoyalLabel title;
        private readonly ListBox moves;
        private readonly CaptureHistoryView captures;
        private Game game;
        private int moveCount = -1;

        public MoveHistoryView()
        {
            BackColor = Color.Transparent;
            title = new RoyalLabel(Lang.Get("История ходов"), Rectangle.Empty, Ink, 18);
            moves = new ListBox
            {
                BackColor = Royal.Tile, ForeColor = Ink,
                ItemHeight = 28, SelectionMode = SelectionMode.None,
                AccessibleName = Lang.Get("История ходов")
            };
            moves.DrawItem += DrawRow;
            captures = new CaptureHistoryView();
            Controls.AddRange(new Control[] { title, moves, captures });
            PlaceContents();
        }

        public void UpdateHistory(Game current)
        {
            captures.UpdateCaptures(current);
            if (game == current && moveCount == current.History.Count) return;
            game = current;
            moveCount = game.History.Count;
            {
                moves.Items.Clear();
                if (moveCount == 0) moves.Items.Add(Lang.Get("Пока без ходов"));
                for (int i = 0; i < moveCount; i += 2)
                {
                    string black = i + 1 < moveCount ? " " + game.History[i + 1] : "";
                    moves.Items.Add(string.Format("{0}. {1}{2}", i / 2 + 1, game.History[i], black));
                }
                ScrollToLatest();
            }
            Invalidate(new Rectangle(moves.Left, HeaderTop, moves.Width, HeaderHeight));
        }

        private void ScrollToLatest()
        {
            if (moves.Items.Count == 0) return;
            int visibleRows = Math.Max(1, moves.ClientSize.Height / moves.ItemHeight);
            moves.TopIndex = Math.Max(0, moves.Items.Count - visibleRows);
        }

        private void DrawRow(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= moves.Items.Count) return;
            var graphics = e.Graphics;
            Box(graphics, e.Bounds, e.Index % 2 == 0 ? Royal.Tile : Royal.Panel);

            if (moveCount == 0)
            {
                WriteCell(graphics, Lang.Get("Пока без ходов"), Muted, e.Bounds);
                return;
            }

            int index = e.Index * 2;
            PaintCell(graphics, (e.Index + 1).ToString(), e.Bounds, 0, false, Muted);
            PaintCell(graphics, game.History[index], e.Bounds, 1, index == moveCount - 1, Ink);
            string black = index + 1 < moveCount ? game.History[index + 1] : "—";
            PaintCell(graphics, black, e.Bounds, 2, index + 1 == moveCount - 1, black == "—" ? Muted : Ink);
        }

        private void PaintCell(Graphics graphics, string text, Rectangle row, int column, bool latest, Color color)
        {
            int whiteWidth = (row.Width - NumberWidth) / 2;
            if (whiteWidth <= 0) return;
            var cell = new Rectangle(row.X, row.Y, NumberWidth, row.Height);
            if (column == 1) cell = new Rectangle(row.X + NumberWidth, row.Y, whiteWidth, row.Height);
            if (column == 2) cell = Rectangle.FromLTRB(row.X + NumberWidth + whiteWidth, row.Y, row.Right, row.Bottom);
            if (latest)
            {
                Box(graphics, Rectangle.Inflate(cell, -1, -1), Royal.Selected, 3, Mint);
                color = Mint;
            }
            WriteCell(graphics, text, color, cell);
        }

        private void WriteCell(Graphics graphics, string text, Color color, Rectangle cell)
        {
            Title(graphics, text, Rectangle.Inflate(cell, -2, 0), Math.Max(9, Unit * 9 / 10), color);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            Royal.Frame(g, new Rectangle(0, 0, Width, captures.Top - Unit * 2), Unit);
            Royal.Frame(g, new Rectangle(0, captures.Top - Unit, Width, Height - captures.Top + Unit), Unit);
            if (DialogArt.HasGraphic(this, GraphicEffects.Icons))
                RoyalDialog.Glyph(g, DialogArt.Book, new(Inset, Unit, Unit * 2, Unit * 2), Gold);
            var header = new Rectangle(moves.Left, HeaderTop, moves.ClientSize.Width, HeaderHeight);
            Box(g, header, RGB(0x49294f), 3);
            PaintCell(e.Graphics, Lang.Get("Ход"), header, 0, false, Muted);
            PaintCell(e.Graphics, Lang.Get("Белые"), header, 1, false, Muted);
            PaintCell(e.Graphics, Lang.Get("Чёрные"), header, 2, false, Muted);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (moves == null) return;
            PlaceContents();
            ScrollToLatest();
        }

        public void ApplyGraphicOptions()
        {
            PlaceContents();
            Invalidate(true);
        }

        private void PlaceContents()
        {
            int n = Unit, width = Math.Max(1, Width - 2 * Inset);
            int listTop = HeaderTop + HeaderHeight;
            int captureTop = Height * 2 / 3;
            int offset = DialogArt.HasGraphic(this, GraphicEffects.Icons) ? n * 5 / 2 : 0;
            title.SetBounds(Inset + offset, n, Math.Max(1, width - offset), 2 * n);
            title.Pixels = n * 11 / 10;
            int available = Math.Max(1, captureTop - 3 * n - listTop);
            int count = Math.Max(1, available / (2 * n));
            moves.ItemHeight = Math.Max(1, available / count);
            moves.SetBounds(Inset, listTop, width, count * moves.ItemHeight);
            captures.SetBounds(Inset, captureTop, width, Math.Max(1, Height - captureTop - Inset));
        }
    }
}
