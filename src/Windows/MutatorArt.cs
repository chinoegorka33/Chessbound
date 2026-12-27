using System.Drawing;
using System.Linq;

namespace ClassicChess
{
    internal static class MutatorArt
    {
        private static readonly string[][] Glyphs = new[]
        {
            "..###../.#...#./#..#..#/#.###.#/#..#..#/.#...#./..###..",
            "##...##/#######/###.###/#.#.#.#/.#####./..#.#../.......",
            "..###../.#####./###.###/#######/##.####/.#####./.......",
            "...###./...##../....###/.#..##./#######/.#####./..###..",
            "#######/.#...#./..#.#../...#.../..#.#../.#...#./#######",
            "......#/.#...##/..#.##./...##../..###../.#...#./#......",
            "#######/#..#..#/#######/..#..#./#######/#..#..#/#######",
            "..###../.#...#./#..#..#/#.###.#/#..#..#/.#...#./..###..",
            ".##.##./###.###/#######/.#####./..###../...#.../.......",
            ".######/.#.####/.######/.#.####/.#...../.#...../###...."
        }.Select(pattern => pattern.Split('/')).ToArray();

        public static string[] Glyph(MutatorIcon icon) { return Glyphs[(int)icon]; }
        private static readonly string[] NeutralPawn = { "..###..", ".#####.", ".#####.", "..###..", "..###..", ".#####.", "#######" };

        public static void DrawChecker(Graphics g, Rectangle area)
        {
            int unit = System.Math.Max(1, System.Math.Min(area.Width,area.Height) / 13);
            int x = area.Left + (area.Width - unit * 9) / 2;
            int y = area.Top + (area.Height - unit * 7) / 2;
            using (var shade = new SolidBrush(Color.FromArgb(36, 24, 53)))
            using (var baseInk = new SolidBrush(Color.FromArgb(99, 64, 122)))
            using (var edge = new SolidBrush(Color.FromArgb(221, 175, 234)))
            {
                g.FillRectangle(shade, x + unit, y + 2 * unit, unit * 7, unit * 5);
                g.FillRectangle(shade, x, y + 3 * unit, unit * 9, unit * 3);
                g.FillRectangle(baseInk, x + unit, y + unit, unit * 7, unit * 4);
                g.FillRectangle(baseInk, x, y + 2 * unit, unit * 9, unit * 2);
                g.FillRectangle(edge, x + 2 * unit, y + unit, unit * 5, unit);
                g.FillRectangle(edge, x + 3 * unit, y + 3 * unit, unit * 3, unit);
            }
        }

        public static void DrawObstacle(Graphics g, Rectangle area, Obstacle obstacle)
        {
            int scale = System.Math.Max(1, System.Math.Min(area.Width,area.Height) / 10);
            var position = new Point(area.Left + (area.Width - 7 * scale) / 2, area.Top + (area.Height - 7 * scale) / 2);
            if (obstacle == Obstacle.NeutralPawn)
            {
                DialogArt.Glyph(g, NeutralPawn, new Point(position.X, position.Y + scale), scale, Color.FromArgb(49, 48, 62));
                DialogArt.Glyph(g, NeutralPawn, position, scale, Color.FromArgb(177, 174, 193));
                using (var shade = new SolidBrush(Color.FromArgb(108, 105, 128)))
                    g.FillRectangle(shade, position.X + scale, position.Y + 6 * scale, 5 * scale, scale);
                return;
            }
            if (obstacle == Obstacle.Duck)
            {
                DialogArt.Glyph(g, Glyph(MutatorIcon.Duck), new Point(position.X, position.Y + scale), scale, Color.FromArgb(95, 55, 33));
                DialogArt.Glyph(g, Glyph(MutatorIcon.Duck), position, scale, Color.FromArgb(249, 198, 83));
                using (var face = new SolidBrush(Color.FromArgb(118, 64, 38)))
                {
                    g.FillRectangle(face, position.X + 4 * scale, position.Y, scale, scale);
                    face.Color = Color.FromArgb(234, 133, 71);
                    g.FillRectangle(face, position.X + 5 * scale, position.Y + 2 * scale, 2 * scale, scale);
                }
                return;
            }
            int width = (obstacle == Obstacle.StoneAcross ? 8 : 4) * scale, height = (obstacle == Obstacle.StoneAcross ? 4 : 8) * scale;
            var bounds = new Rectangle(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height);
            using (var shadow = new SolidBrush(Color.FromArgb(56, 49, 66)))
            using (var stone = new SolidBrush(Color.FromArgb(113, 104, 127)))
            using (var edge = new SolidBrush(Color.FromArgb(189, 184, 199)))
            {
                g.FillRectangle(shadow, Rectangle.Inflate(bounds, -scale, 0));
                g.FillRectangle(shadow, bounds.X, bounds.Y + scale, bounds.Width, bounds.Height - scale);
                g.FillRectangle(stone, bounds.X + scale, bounds.Y + scale, bounds.Width - 2 * scale, bounds.Height - 2 * scale);
                g.FillRectangle(edge, bounds.X + scale, bounds.Y + scale, bounds.Width - 2 * scale, scale);
                g.FillRectangle(shadow, bounds.X + 2 * scale, bounds.Bottom - 2 * scale, scale, scale);
            }
        }
    }
}
