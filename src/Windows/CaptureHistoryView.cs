using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess
{
    internal sealed class CaptureHistoryView : Panel
    {
        private static readonly string[] Names = { "", "пешки", "коня", "слона", "ладьи", "ферзя", "короля" };
        private readonly RoyalLabel title;
        private readonly ListBox rows;
        private Game game;
        private int scoreCount;

        public CaptureHistoryView()
        {
            BackColor = Color.Transparent;
            title = new RoyalLabel(Lang.Get("Взятия"), Rectangle.Empty, Gold, 16);
            rows = new ListBox
            {
                BackColor = Royal.Tile, ForeColor = Ink,
                ItemHeight = 40, 
                SelectionMode = SelectionMode.None, AccessibleName = Lang.Get("История взятий")
            };
            rows.DrawItem += DrawCapture;
            rows.Items.Add(Lang.Get("Пока без изменений"));
            Controls.AddRange(new Control[] { title, rows });
        }

        public void UpdateCaptures(Game current)
        {
            if (game == current && scoreCount == current.ScoreHistory.Count) return;
            {
                if (game != current) { rows.Items.Clear(); scoreCount = 0; }
                game = current;
                while (scoreCount < current.ScoreHistory.Count)
                {
                    var score = current.ScoreHistory[scoreCount++];
                    if (score.Reason != ScoreReason.Capture) continue;
                    if (rows.Items.Count == 1 && rows.Items[0] is string) rows.Items.Clear();
                    rows.Items.Add(new CaptureRow(score));
                }
                if (rows.Items.Count == 0) rows.Items.Add(Lang.Get("Пока без изменений"));
                ScrollToLatest();
            }
        }

        private void ScrollToLatest()
        {
            if (rows.Items.Count != 0)
                rows.TopIndex = Math.Max(0, rows.Items.Count - Math.Max(1, rows.ClientSize.Height / rows.ItemHeight));
        }

        private void DrawCapture(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= rows.Items.Count) return;
            Graphics g = e.Graphics;
            Box(g, e.Bounds, e.Index % 2 == 0 ? Royal.Tile : Royal.Panel);
            var row = rows.Items[e.Index] as CaptureRow;
            if (row == null)
            {
                Title(g, rows.Items[e.Index].ToString(), Rectangle.Inflate(e.Bounds, -6, -1), Unit, Muted);
                return;
            }

            int n = Unit, size = Math.Min(4 * n, e.Bounds.Height - 12);
            var icon = new Rectangle(e.Bounds.X + 5, e.Bounds.Y + (e.Bounds.Height - size) / 2, size, size);
            Box(g, icon, row.Score.Side == 1 ? RGB(0xbeab90) : RGB(0x624569));
            PixelArt.DrawPiece(g, icon, -row.Score.Side * (int)row.Score.Piece);
            var body = Rectangle.FromLTRB(icon.Right + n / 2, e.Bounds.Top, e.Bounds.Right - 4, e.Bounds.Bottom);
            Title(g, row.Name, Royal.Part(body, 0, 4, 100, 46), n, Ink, -1);
            Title(g, Game.ColorName(row.Score.Side), Royal.Part(body, 0, 50, 56, 44), n * 4 / 5, Muted, -1);
            Title(g, row.Points, Royal.Part(body, 56, 50, 44, 44), n, Mint, 1);
        }

        private int Unit => Math.Clamp(Width / 19, 10, 24);

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (rows == null) return;
            int head = Math.Max(25, Unit * 5 / 2);
            title.SetBounds(0, 0, Width, head);
            title.Pixels = Unit * 6 / 5;
            rows.ItemHeight = Math.Max(40, Unit * 7 / 2);
            rows.SetBounds(0, head, Width, Math.Max(1, Height - head));
            ScrollToLatest();
        }


        private sealed class CaptureRow
        {
            public readonly ScoreEntry Score;
            public string Name { get { return Lang.Get("Взятие ") + Lang.Get(Names[(int)Score.Piece]); } }
            public string Points { get { return "+" + Score.Points; } }
            public CaptureRow(ScoreEntry score) { Score = score; }
            public override string ToString() { return Game.ColorName(Score.Side) + " · " + Name + " " + Points; }
        }
    }
}
