using System.Drawing;

namespace ClassicChess
{
    internal static class UiGlyph
    {
        public static readonly string[] Crown = { "#..#..#", "##.#.##", "#######", ".#####.", ".#####." };
        public static readonly string[] Stall = { "..###..", ".#####.", "#######", ".#...#.", ".#####." };
        public static readonly string[] Coin = { "..###..", ".#...#.", ".#.#.#.", ".#...#.", "..###.." };
        public static readonly string[] Heart = { ".##.##.", "#######", "#######", ".#####.", "...#..." };

        public static void Draw(Graphics g, Brush ink, string[] shape, int x, int y)
        {
            for (int row = 0; row < shape.Length; row++)
            for (int col = 0; col < shape[row].Length; col++)
                if (shape[row][col] == '#') g.FillRectangle(ink, x + col * 2, y + row * 2, 2, 2);
        }
    }
}
