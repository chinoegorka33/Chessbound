using System.Drawing;

namespace ClassicChess
{
    internal static class PixelBackdrop
    {
        public static void Paint(Graphics graphics, Rectangle area, Color top, Color bottom, Color accent, int step)
        {
            if (area.Width < 1 || area.Height < 1) return;
            using (var floor = new LinearGradientBrush(area, top, bottom, LinearGradientMode.Vertical))
            using (var tile = new SolidBrush(Color.FromArgb(16, accent)))
            using (var edge = new Pen(Color.FromArgb(29, accent)))
            {
                graphics.FillRectangle(floor, area);
                if (step <= 0) return;
                int radius = step / 3;
                var points = new Point[4];
                for (int y = area.Top + step / 2, row = 0; y < area.Bottom + radius; y += step / 2, row++)
                for (int x = area.Left + (row % 2 == 0 ? 0 : step / 2); x < area.Right + radius; x += step)
                {
                    points[0] = new Point(x, y - radius / 2);
                    points[1] = new Point(x + radius, y);
                    points[2] = new Point(x, y + radius / 2);
                    points[3] = new Point(x - radius, y);
                    graphics.FillPolygon(tile, points);
                    graphics.DrawPolygon(edge, points);
                    if ((x / step + row) % 3 == 0)
                        graphics.FillRectangle(tile, x - 2, y - 2, 4, 4);
                }
            }
        }
    }
}
