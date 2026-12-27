using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

// The entire court is rasterized once on a common pixel grid. Only the lights move.
internal sealed class RoyalCourt(Graphics g, int width, int wing)
{
    internal const int Height = 270;
    private readonly Random dice = new(1754);
    private void Rect(int x, int y, int w, int h, int color) => Box(g, new(x, y, w, h), RGB(color));
    private void Shape(int color, params Point[] points)
    {
        using var brush = new SolidBrush(RGB(color));
        g.FillPolygon(brush, points);
    }
    private void Disc(int x, int y, int r, int color)
    {
        using var brush = new SolidBrush(RGB(color));
        g.FillEllipse(brush, x - r, y - r, 2 * r, 2 * r);
    }

    internal Point Paint()
    {
        int knightX = width - wing / 2;
        Sky(knightX);
        for (int i = 0; i < 3; i++) Ridge(i);
        for (int i = 0; i < width; i += dice.Next(8, 19)) Tower(i, dice.Next(148, 173), dice.Next(3, 6), false);
        for (int side = 0; side < 2; side++)
        {
            var save = g.Save();
            if (side != 0) { g.TranslateTransform(width, 0); g.ScaleTransform(-1, 1); }
            Tower(wing * 4 / 5, 122, 6, true);
            Tower(wing * 4 / 5 + 12, 143, 4, true);
            Tower(wing * 4 / 5 - 9, 148, 4, true);
            Tower(13, 130, 6, true);
            Tower(25, 142, 4, true);
            Tower(32, 158, 5, true);
            g.Restore(save);
        }
        Balcony();
        for (int side = 0; side < 2; side++)
        {
            var save = g.Save();
            if (side != 0) { g.TranslateTransform(width, 0); g.ScaleTransform(-1, 1); }
            Pillar();
            Standard(Math.Min(55, wing / 3));
            g.Restore(save);
        }
        var state = g.Save();
        float s = Math.Min(1.15f, (wing - 17) / 96f);
        g.TranslateTransform(knightX, 218);
        g.ScaleTransform(s, s);
        Knight();
        g.Restore(state);
        return new((int)Math.Round(knightX - 9 * s), (int)Math.Round(218 - 64 * s));
    }

    private void Sky(int x)
    {
        int[] shades = [0x140e25,0x1d1233,0x271942,0x322051,0x42285f,0x57336c,0x714175,
            0x96507d,0xbc6483,0xe88688,0xffbb8e];
        for (int y = 0; y < 180; y++)
        {
            float t = y / 18f;
            int k = (int)t;
            var a = RGB(shades[k]); var b = RGB(shades[k + 1]);
            float mix = MathF.Floor((t - k) * 4) / 4;
            int Blend(int v, int w) => v + (int)((w - v) * mix);
            Box(g, new(0, y, width, 1), Color.FromArgb(Blend(a.R, b.R), Blend(a.G, b.G), Blend(a.B, b.B)));
        }
        for (int i = 0; i < width * 2 / 3; i++)
        {
            int sx = dice.Next(width), sy = dice.Next(128);
            if (Math.Abs(sx - width / 2) < width / 4 && sy > 24 && sy < 66) continue;
            Rect(sx, sy, 1, 1, i % 8 == 0 ? 0xffdda1 : i % 3 == 0 ? 0xb080ab : 0x735189);
        }
        int radius = Math.Min(36, wing / 4);
        for (int i = 14; i > 0; i--)
        {
            using var brush = new SolidBrush(Color.FromArgb(10, 255, 158, 112));
            int r = radius + i * 2;
            g.FillEllipse(brush, x - r, 110 - r, 2 * r, 2 * r);
        }
        Disc(x, 110, radius, 0xffae80);
        Disc(x, 110, radius - 1, 0xffd69d);
        Disc(x - 1, 109, radius - 3, 0xffedc0);
        Disc(x - 2, 108, radius - 6, 0xfff1d0);
        for (int i = 0; i < width / 14; i++)
        {
            int cx = dice.Next(width), y = dice.Next(90, 148);
            int length = dice.Next(14, 48);
            int shadow = y < 114 ? 0x87517f : 0xb36485;
            int light = y < 114 ? 0xbf708f : 0xe98e94;
            if (Math.Abs(cx - x) < radius + length / 3 && y < 117) continue;
            for (int j = 0; j < 4; j++)
            {
                int w = dice.Next(5, length);
                Rect(cx - w / 2 + j * 3, y + j * 2, w, 2, shadow);
            }
            Rect(cx - length / 2, y + 7, length, 1, light);
            Rect(cx - length / 2 + 6, y + 9, length / 3, 1, light);
        }
    }

    private void Ridge(int layer)
    {
        int y = 151 + layer * 11;
        for (int x = -5; x < width + 35;)
        {
            int w = dice.Next(14, 39), peak = y - dice.Next(8, 27);
            Shape(layer switch { 0 => 0x955477, 1 => 0x703f6c, _ => 0x4c2b56 },
                new(x - w, y + 26), new(x, peak), new(x + w / 3, peak + 8), new(x + w, y + 26));
            if (layer == 0) Shape(0xd67d8b, new(x, peak), new(x + w / 3, peak + 8), new(x + 3, peak + 5));
            x += w;
        }
    }

    private void Tower(int x, int y, int w, bool near)
    {
        int wall = near ? 0x281937 : 0x55305a, edge = near ? 0x43244d : 0x774064;
        Rect(x - w, y, w * 2, 184 - y, wall);
        Rect(x + w / 3, y, w - w / 3, 184 - y, edge);
        Rect(x - w - 1, y, 2 * w + 2, 3, wall);
        Rect(x + 1, y, w + 1, 1, 0xd1777e);
        Shape(wall, new(x - w - 2, y), new(x, y - 3 * w), new(x + w + 2, y));
        Shape(edge, new(x, y - 3 * w), new(x + w + 2, y), new(x + 1, y));
        if (near)
        {
            Rect(x, y - 3 * w - 5, 1, 9, 0x2a1832);
            Shape(0xc03d66, new(x + 1, y - 3 * w - 5), new(x + 10, y - 3 * w - 3), new(x + 1, y - 3 * w - 1));
        }
        for (int row = y + 6; row < 176; row += 7)
            for (int i = -1; i <= 1; i += 2)
                if (dice.Next(4) != 0) Rect(x + i * (w / 2), row, 1, near ? 3 : 2, dice.Next(2) == 0 ? 0xffc77a : 0xe68375);
    }

    private void Balcony()
    {
        Rect(0, 177, width, 93, 0x170e24);
        for (int i = 0; i < width; i += 11)
        {
            Rect(i, 171, 6, 9, 0x21142e);
            Rect(i + 4, 171, 2, 9, 0x49244b);
        }
        Rect(0, 168, width, 5, 0x351b3d);
        Rect(0, 168, width, 1, 0xa3596c);
        Rect(0, 174, width, 2, 0x4a284f);
        Rect(0, 182, width, 3, 0x2b1937);
        int[] rows = [185, 188, 192, 198, 207, 220, 240, 270];
        for (int k = 0; k < rows.Length - 1; k++)
        {
            int y = rows[k], end = rows[k + 1];
            float a = 12 + (y - 185) * .79f, b = 12 + (end - 185) * .79f;
            for (int i = -(int)(width / a / 2) - 1; i < width / a / 2 + 1; i++)
            {
                int left = width / 2 + (int)(i * a), right = width / 2 + (int)((i + 1) * a);
                int foot = width / 2 + (int)(i * b), next = width / 2 + (int)((i + 1) * b);
                bool light = ((i + k) & 1) == 0;
                Shape(light ? (k < 4 ? 0x46244d : 0x321c3a) : 0x201129, new(left, y), new(right - 1, y), new(next - 1, end - 1), new(foot, end - 1));
                if (light) Rect(left, y, right - left - 1, 1, k < 4 ? 0x633455 : 0x482445);
            }
        }
        for (int i = 0; i < 10; i++) Box(g, new(0, 230 + 4 * i, width, 40), Color.FromArgb(20, 13, 6, 25));
    }

    private void Pillar()
    {
        int w = Math.Min(15, wing / 8);
        Rect(0, 0, w, 199, 0x140e21);
        for (int y = 4; y < 186; y += 17)
        {
            Rect(0, y, w - 2, 16, 0x302038);
            Rect(w - 5, y, 3, 16, 0x593051);
            Rect(w - 3, y, 1, 16, 0x80415c);
            Rect(0, y, w - 4, 1, 0x462643);
        }
        foreach (int y in new[] { 52, 61, 177, 186 })
        {
            Rect(0, y, w + 2, 6, 0x140e21); Rect(0, y + 1, w + 1, 3, 0x5c304e);
            Rect(0, y + 1, w + 1, 1, 0xbd6f6a);
        }
        Shape(0x170e23, new(0, 0), new(81, 0), new(51, 7), new(32, 17), new(19, 34), new(w, 60), new(0, 60));
        Shape(0x46223e, new(0, 0), new(60, 0), new(38, 7), new(21, 19), new(0, 46));
        Shape(0x230f2b, new(0, 0), new(42, 0), new(17, 12), new(0, 31));
        Rect(0, 189, w + 4, 11, 0x170e23);
        Rect(0, 191, w + 3, 3, 0x38213e);
    }

    private void Standard(int x)
    {
        const int half = 13;
        Rect(x - 1, 0, 2, 13, 0x8e4a4b);
        Rect(x - half - 4, 10, 2 * half + 8, 2, 0xd78d59);
        for (int side = -1; side <= 1; side += 2) Disc(x + side * (half + 4), 11, 2, 0xffcf78);
        foreach (var (w, c) in new[] { (half + 1, 0x180d24), (half, 0xea985a), (half - 1, 0x6a2449), (half - 3, 0x8b2c52) })
            Shape(c, new(x - w, 12), new(x + w, 12), new(x + w, 62 - w), new(x, 62 - (half - w)), new(x - w, 62 - w));
        Rect(x - 9, 13, 3, 35, 0x9e3653); Rect(x + 6, 13, 3, 35, 0x792049);
        Rect(x - 11, 14, 22, 1, 0xf2bc69);
        RoyalDialog.Glyph(g, UiGlyph.Crown, new(x - 9, 22, 18, 16), Gold);
        Star(g, x, 46, 3, Gold, true);
        Rect(x - 1, 62, 2, 4, 0xe69155);
    }

    private void Knight()
    {
        const int outline = 0x1a102a, shadow = 0x9b5260, stone = 0xe6a078, cream = 0xffda99, light = 0xfff0c4;
        const int brass = 0xb75c37, bright = 0xffce68, plum = 0x492040;
        // Stepped onyx plinth and the shadow cast on the board.
        using var shade = new SolidBrush(Color.FromArgb(157, 14, 7, 23));
        g.FillEllipse(shade, -49, -9, 100, 16);
        Rect(-41, -9, 82, 10, outline); Rect(-37, -14, 74, 7, outline);
        Rect(-39, -8, 78, 4, 0x563051); Rect(-39, -8, 72, 1, 0xb36868);
        Rect(-36, -12, 72, 3, 0x804059); Rect(-34, -12, 63, 1, 0xec9466);
        Rect(-33, -17, 66, 5, outline); Rect(-30, -18, 60, 3, 0xd7854e);
        Rect(-28, -20, 56, 3, outline); Rect(-27, -19, 54, 1, bright);

        // Dark mane, fluted marble neck and the chamfered head.
        Shape(outline, new(-24, -19), new(-24, -26), new(-19, -34), new(-9, -42), new(-5, -52),
            new(-14, -49), new(-21, -43), new(-30, -44), new(-35, -50), new(-34, -58), new(-20, -76),
            new(-19, -81), new(-12, -87), new(-14, -100), new(-3, -93), new(5, -101), new(6, -92),
            new(15, -90), new(12, -87), new(23, -81), new(20, -79), new(30, -68), new(26, -68),
            new(34, -54), new(30, -55), new(35, -42), new(31, -44), new(33, -31), new(26, -34), new(27, -19));
        Shape(plum, new(-1, -88), new(11, -88), new(8, -85), new(18, -81), new(15, -79), new(25, -70),
            new(21, -70), new(30, -57), new(25, -59), new(31, -46), new(26, -49), new(30, -35), new(14, -41));
        Shape(0x99365a, new(7, -84), new(18, -75), new(17, -73), new(24, -66), new(19, -66), new(26, -53), new(13, -63));
        Shape(shadow, new(-22, -20), new(-22, -26), new(-15, -34), new(-5, -41), new(-1, -52), new(-5, -63),
            new(-17, -62), new(-10, -84), new(0, -89), new(12, -80), new(19, -67), new(23, -50), new(24, -20));
        Shape(stone, new(-21, -23), new(-15, -33), new(-3, -41), new(2, -55), new(-2, -62), new(-13, -64),
            new(-16, -78), new(-10, -85), new(-1, -87), new(11, -77), new(17, -60), new(16, -44), new(9, -29));
        Shape(cream, new(-20, -25), new(-16, -32), new(-1, -43), new(5, -54), new(3, -62), new(8, -67),
            new(12, -55), new(10, -44), new(0, -31), new(5, -32), new(-2, -25));
        Shape(light, new(-19, -28), new(-14, -33), new(0, -43), new(7, -56), new(5, -45), new(-1, -38), new(-2, -39));
        Shape(stone, new(-11, -85), new(-12, -96), new(-3, -89), new(3, -96), new(4, -82));
        Shape(light, new(-11, -94), new(-10, -84), new(-5, -89));
        Shape(cream, new(-5, -88), new(2, -94), new(-1, -84));
        Shape(cream, new(-32, -56), new(-18, -75), new(-17, -80), new(-10, -86), new(0, -85), new(6, -76),
            new(3, -64), new(-6, -56), new(-15, -54), new(-24, -46), new(-29, -47), new(-32, -51));
        Shape(light, new(-32, -56), new(-18, -75), new(-17, -80), new(-10, -86), new(-7, -84), new(-14, -77),
            new(-14, -72), new(-25, -60), new(-28, -53), new(-31, -49));
        Shape(stone, new(-26, -48), new(-19, -61), new(-7, -71), new(1, -74), new(-2, -61), new(-15, -54));
        Shape(shadow, new(-25, -46), new(-13, -59), new(-4, -60), new(2, -68), new(-1, -58), new(-13, -53));
        Shape(shadow, new(-17, -72), new(-10, -77), new(-7, -76), new(-15, -72));
        Shape(outline, new(-17, -70), new(-10, -74), new(-9, -70), new(-12, -67), new(-15, -68));
        Rect(-14, -71, 2, 2, 0xfff8d7);
        Rect(-29, -55, 4, 2, plum); Rect(-30, -54, 2, 3, plum);
        Shape(plum, new(-31, -48), new(-25, -49), new(-20, -53), new(-23, -48), new(-30, -46));

        // Gold bridle, jewel and raised collar.
        Shape(plum, new(-6, -85), new(-1, -86), new(-7, -62), new(-11, -60));
        Shape(bright, new(-5, -84), new(-3, -84), new(-8, -62), new(-10, -62));
        Shape(brass, new(-16, -80), new(-10, -84), new(-5, -83), new(-6, -80), new(-11, -81), new(-17, -78));
        Shape(bright, new(-16, -81), new(-10, -85), new(-5, -84), new(-6, -82), new(-11, -83), new(-16, -79));
        Shape(brass, new(-25, -64), new(-22, -66), new(-16, -55), new(-18, -52));
        Shape(bright, new(-25, -64), new(-24, -65), new(-17, -54), new(-18, -53));
        Shape(plum, new(-18, -54), new(-8, -64), new(5, -58), new(12, -56), new(19, -56), new(19, -53),
            new(10, -53), new(-9, -60), new(-17, -52));
        Shape(bright, new(-9, -63), new(5, -57), new(18, -55), new(12, -54), new(-9, -61));
        Disc(-8, -62, 6, plum); Disc(-8, -62, 5, bright); Disc(-8, -62, 3, 0xb12c50); Rect(-10, -64, 2, 2, 0xffabb1);
        Shape(outline, new(-23, -28), new(-11, -27), new(7, -35), new(23, -38), new(25, -22), new(-24, -21));
        Shape(0x973650, new(-20, -26), new(-7, -26), new(9, -33), new(22, -35), new(23, -24), new(-20, -23));
        Shape(bright, new(-20, -27), new(-9, -27), new(6, -34), new(22, -37), new(22, -35), new(7, -32), new(-8, -25));
        Star(g, 8, -28, 4, Gold, true);
        Star(g, 8, -28, 2, RGB(0x9e275a), true);
        Rect(-27, -24, 54, 5, outline); Rect(-25, -23, 50, 3, brass); Rect(-25, -23, 39, 2, bright); Rect(-23, -23, 12, 1, light);
    }
}
