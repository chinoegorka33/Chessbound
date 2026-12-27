using System.Drawing;

namespace ClassicChess
{
    internal static class ShopCardArt
    {
        private static readonly Color[] Faces =
        {
            Color.FromArgb(73, 78, 89), Color.FromArgb(16, 86, 78), Color.FromArgb(30, 66, 137),
            Color.FromArgb(93, 37, 132), Color.FromArgb(137, 83, 22)
        };
        private static readonly Color[] Accents =
        {
            Color.FromArgb(216, 222, 229), Color.FromArgb(97, 255, 172), Color.FromArgb(94, 224, 255),
            Color.FromArgb(255, 145, 245), Color.FromArgb(255, 222, 77)
        };

        public static Color Face(ShopRarity rarity) { return Faces[(int)rarity]; }
        public static Color Accent(ShopRarity rarity) { return Accents[(int)rarity]; }

        public static void Draw(Graphics graphics, Rectangle body, ShopRarity rarity, bool selected)
        {
            int rank = (int)rarity, count = rank + 1;
            Color accent = Accent(rarity);
            using (var trim = new SolidBrush(Color.FromArgb(rank < 2 ? 125 : 185, accent)))
            using (var jewel = new SolidBrush(accent))
            {
                graphics.FillRectangle(trim, body.Left + 5, body.Top + 2, body.Width - 10, 2);
                if (rank >= 1)
                    graphics.FillRectangle(trim, body.Left + 5, body.Bottom - 3, body.Width - 10, 1);
                if (rank >= 2)
                    PixelArt.Corners(graphics, Rectangle.Inflate(body, -3, -4), trim, rank >= 3 ? 10 : 6);
                if (rarity == ShopRarity.Legendary)
                {
                    PixelArt.Corners(graphics, Rectangle.Inflate(body, -6, -7), trim, 6);
                    graphics.FillRectangle(trim, body.Left + 3, body.Top + 14, 1, body.Height - 28);
                    graphics.FillRectangle(trim, body.Right - 4, body.Top + 14, 1, body.Height - 28);
                }
                int row = body.Left + (body.Width - (count * 7 - 2)) / 2;
                for (int i = 0; i < count; i++)
                {
                    int x = row + i * 7;
                    graphics.FillRectangle(jewel, x + 1, body.Top + 6, 3, 5);
                    graphics.FillRectangle(jewel, x, body.Top + 7, 5, 3);
                }
            }
            if (selected)
                using (var focus = new SolidBrush(Color.FromArgb(255, 243, 206)))
                {
                    int y = body.Top + body.Height / 2 - 3;
                    graphics.FillRectangle(focus, body.Left + 6, y, 3, 7);
                    graphics.FillRectangle(focus, body.Right - 9, y, 3, 7);
                }
        }
    }
}
