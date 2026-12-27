using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

// Locked tabs stay clickable so that the player can jump to the matching unlock.
internal static class ChainTab
{
    internal static void Draw(Graphics g, Rectangle r, string text, int pixels, bool over,
        float hover = 0, float press = 0)
    {
        var face = over ? RGB(0x482b46) : RGB(0x291e35);
        var metal = over ? Gold : RGB(0xb3a7bf);
        var rim = over ? RGB(0xa8724b) : RGB(0x57465e);
        Box(g, Rectangle.Inflate(r, -2, -2), face, 5, rim, 2);
        int h = r.Height, cy = r.Top + h / 2;
        int side = Math.Min(r.Width / 4, h * 2);
        int u = Math.Max(2, h / 14), x = r.Left + side - 5 * u;
        float tug = UiMotion.Pulse(hover) - UiMotion.Pulse(press);
        float depth = 2 - 1.5f * hover - .38f * tug + press;
        for (int end = 0; end < 2; end++)
        {
            var state = g.Save();
            g.TranslateTransform(end == 0 ? r.Left + 3 : r.Right - 3, cy);
            if (end == 1) g.ScaleTransform(-1, 1);
            int reach = Math.Max(1, side - (end == 0 ? 5 * u : 4 * u) - 3);
            int count = Math.Max(2, reach / (4 * u));
            for (int i = 0; i < count; i++)
            {
                var link = g.Save();
                float t = (i + .5f) / count;
                g.TranslateTransform(t * reach, u * (depth * 4 * t * (1 - t) - 2 * (1 - t)));
                g.RotateTransform((depth * 4 * (1 - 2 * t) + 2) * u * 57 / reach);
                int w = reach / count / 2 + u, k = (i % 2 == 0 ? 2 : 1) * u;
                var rect = new Rectangle(-w, -k, 2 * w, 2 * k);
                Box(g, rect, face, k, Night, u + 2);
                Box(g, rect, Color.Transparent, k, i % 2 == 0 ? metal : rim, u);
                g.Restore(link);
            }
            g.Restore(state);
        }
        int lift = (int)(u * (press - tug));
        var lockState = g.Save();
        g.TranslateTransform(x, cy + lift);
        g.RotateTransform(tug * 6);
        UiMotion.Glow(g, 0, 0, u * 8, Gold, .28f * hover + .12f * press);
        Box(g, new(-2*u, -5*u, 4*u, 6*u), face, 2*u, metal, u);
        Box(g, new(-4*u, -u, 8*u, 6*u), metal, u, Night, 2);
        Box(g, new(-u, 0, 2*u, 2*u), Night, u);
        Box(g, new(-u/2, u, u, 3*u), Night);
        g.Restore(lockState);
        Star(g, r.Right - side + 4*u, cy, 3*u, metal, true);
        Title(g, text, new(r.X + side, r.Y, r.Width - 2 * side, h), pixels, over ? Ink : Muted);
    }
}
