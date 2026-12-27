using System;
using System.Drawing;


namespace ClassicChess
{
    internal sealed class RogueLivesView : Control
    {
        private static readonly string[] Heart =
        {
            "..rrrr...rrrr..",
            ".rppppr.rppppr.",
            "rpwwppprppppppr",
            "rpwpppppppppppr",
            "rpppppppppppppr",
            "srrrrrrrrrrrrrs",
            ".srrrrrrrrrrrs.",
            "..srrrrrrrrrs..",
            "...srrrrrrrs...",
            "....srrrrrs....",
            ".....srrrs.....",
            "......srs......",
            ".......s......."
        };
        private static readonly int[] Ruby = { 0x922044, 0xd63154, 0xff6078, 0xffdbcd };
        private static readonly int[] Amber = { 0xab591e, 0xe99326, 0xffcb43, 0xfff5ab };
        private static readonly int[] Empty = { 0x42263f, 0x603451, 0x80415c, 0x9b576e };
        private int lives = RogueRun.MaxLives;
        private int maximum = RogueRun.MaxLives;
        private bool unlimited, extra;

        public RogueLivesView()
        {
            BackColor = Color.Transparent;
            ForeColor = Color.FromArgb(216, 191, 132);
            AccessibleName = Lang.Get("Жизни");
        }

        public void UpdateLives(int remaining, bool unlimited = false, int maximum = RogueRun.MaxLives, bool extra = false)
        {
            if (lives == remaining && this.maximum == maximum && this.unlimited == unlimited && this.extra == extra &&
                !string.IsNullOrEmpty(AccessibleDescription)) return;
            lives = remaining;
            this.unlimited = unlimited;
            this.maximum = maximum;
            this.extra = extra;
            AccessibleDescription = unlimited ? Lang.Get("Бесконечно") : remaining + Lang.Get(" из ") + maximum +
                (extra ? " · " + Lang.Get("Запасное сердце") : "");
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            DrawHeart(e.Graphics,ClientRectangle,lives,maximum,extra,unlimited);
        }

        internal static void DrawHeart(Graphics g,Rectangle bounds,int lives,int maximum,bool extra,bool unlimited=false)
        {
            int Width=bounds.Width, Height=bounds.Height;
            if (Height < 4) return;
            int columns = Heart[0].Length, rows = Heart.Length;
            int fill = unlimited ? columns : (int)Math.Round((double)columns * lives / Math.Max(1, maximum));
            int width = Math.Min(Width, Height * columns / rows);
            int height = width * rows / columns;
            int left = bounds.Left+(Width - width) / 2, top = bounds.Top+(Height - height) / 2;
            using var brush = new SolidBrush(Color.White);
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                int shade = "srpw".IndexOf(Heart[y][x]);
                if (shade < 0) continue;
                int[] palette = x >= fill ? Empty : extra ? Amber : Ruby;
                brush.Color = BattleArt.RGB(palette[shade]);
                g.FillRectangle(brush, left + x * width / columns, top + y * height / rows,
                    (x + 1) * width / columns - x * width / columns, (y + 1) * height / rows - y * height / rows);
            }
        }
    }
}
