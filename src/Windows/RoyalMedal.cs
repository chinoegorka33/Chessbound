using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

// A stepped rim on a 32-pixel grid. The same insignia appears in the collection and the toast.
internal static class RoyalMedal
{
    internal static void Draw(Graphics g, Rectangle area, int piece, Color metal, bool earned, bool ribbon = true)
    {
        int u = Math.Max(1, Math.Min(area.Height / 32, area.Width / 36));
        int x = area.X + area.Width / 2, y = area.Y + area.Height / 2 - (ribbon ? 3 * u : 0);
        void Rect(int a, int b, int w, int h, Color c) => Box(g, new(x + a * u, y + b * u, w * u, h * u), c);
        var dark = RGB(0x100c21);
        var shade = earned ? RGB(0x8e573d) : RGB(0x674262);
        if (ribbon)
        {
            foreach (int d in new[] { -1, 1 })
            {
                for (int j = 0; j < 12; j++)
                {
                    int cx = d * (5 + j / 2);
                    Rect(cx - 4, j + 6, 9, 1, dark);
                    Rect(cx - 3, j + 6, 7, 1, earned ? RGB(0x9e3050) : RGB(0x50335b));
                    Rect(cx - 2, j + 6, 1, 1, earned ? RGB(0xff6a72) : Royal.Border);
                    if (j > 8) Rect(cx - (j - 9), j + 6, 1 + (j - 9) * 2, 1, Royal.Panel);
                }
            }
        }
        void Disc(int radius, Color top, Color bottom)
        {
            for (int j = -radius; j <= radius; j++)
            {
                int w = radius - Math.Max(0, Math.Abs(j) - radius * 2 / 5);
                Rect(-w, j, w * 2 + 1, 1, j < 0 ? top : bottom);
            }
        }
        Disc(12, dark, dark);
        Disc(11, metal, shade);
        Disc(10, shade, metal);
        Disc(9, dark, dark);
        if (piece < 0) Disc(8, RGB(0xf6b2b1), RGB(0xd67c93));
        else Disc(8, earned ? RGB(0x624074) : RGB(0x36203e), earned ? RGB(0x412252) : Royal.Tile);
        Rect(-6, -11, 7, 1, Ink);
        Rect(-11, -5, 1, 4, Ink);
        if (piece != 0) PixelArt.DrawPiece(g, new(x - 7 * u, y - 7 * u, 15 * u, 15 * u), piece);
        else RoyalDialog.Glyph(g, DialogArt.Plus, new(x - 5 * u, y - 5 * u, 11 * u, 11 * u), metal);
        Star(g, x, y + 11 * u, Math.Max(2, 2 * u), metal, true);
        if (!earned) return;
        Star(g, x - 16 * u, y + 2 * u, 2 * u, metal);
        Star(g, x + 15 * u, y - 6 * u, 2 * u, Ink);
        Star(g, x - 12 * u, y - 11 * u, u, Gold, true);
    }
}
