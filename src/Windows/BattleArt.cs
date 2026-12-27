using System;
using System.Drawing;
using System.Collections.Generic;
using SkiaSharp;

namespace ClassicChess;

internal static class BattleArt
{
    internal static Color RGB(int rgb) => Color.FromArgb(unchecked((int)0xff000000) | rgb);
    internal static readonly Color Ink = RGB(0xffedcd), Gold = RGB(0xffd07e), Mint = RGB(0x70deb0),
        Muted = RGB(0xd6b5d1), Night = RGB(0x150d20), Purple = RGB(0x49265c);
    private static readonly SKBitmap Sparkle = Load("sparkle");
    internal static SKBitmap Load(string name)
    {
        using var stream = GameFiles.Open("Roguelike/" + name + ".png");
        return SKBitmap.Decode(stream) ?? throw new System.IO.InvalidDataException(name);
    }

    internal static void Token(Graphics g, Rectangle r) => Royal.Art(g,r,Royal.Coin);

    internal static void Burst(Graphics g, Rectangle r, int frame)
    {
        if (frame < 0 || frame >= 14) return;
        g.Canvas.DrawBitmap(Sparkle, SKRect.Create(frame * 32, 0, 32, 32), Graphics.Rect(r), new SKSamplingOptions(SKFilterMode.Nearest));
    }

    internal static void Box(Graphics g, Rectangle r, Color fill, int radius = 0, Color? stroke = null, float weight = 1)
    {
        using var paint = new SKPaint { Color = (uint)fill.ToArgb(), IsAntialias = radius > 0 };
        g.Canvas.DrawRoundRect(Graphics.Rect(r), radius, radius, paint);
        if (!stroke.HasValue) return;
        paint.Color = (uint)stroke.Value.ToArgb();
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = weight;
        g.Canvas.DrawRoundRect(Graphics.Rect(r), radius, radius, paint);
    }

    internal static void Star(Graphics g, int x, int y, int size, Color c, bool diamond = false)
    {
        using var fill = new SolidBrush(c);
        int d = diamond ? size / 2 : size / 3;
        g.FillPolygon(fill, [new(x, y-size),new(x+d,y-d),new(x+size,y),new(x+d,y+d),
            new(x,y+size),new(x-d,y+d),new(x-size,y),new(x-d,y-d)]);
    }

    internal static void Frame(Graphics g, Rectangle r, int tint, int unit, bool pattern) => Royal.Frame(g,r,unit);

    // UI thread only. Paths are in font coordinates, so a title can be reused at
    // different scales and colours. Bound the cache even for timers and scores.
    private static readonly Dictionary<string, (GraphicsPath path, RectangleF bounds)> titles = new();
    private static readonly Queue<string> titleOrder = new();
    private static (GraphicsPath, RectangleF) TitleShape(string text)
    {
        if (titles.TryGetValue(text, out var cached)) return cached;
        var path = new GraphicsPath();
        path.AddString(text, text.Contains('∞') ? "PT Sans" : "BoldPixels", 0, 24, PointF.Empty, StringFormat.GenericTypographic);
        var bounds = path.GetBounds();
        if (titles.Count >= 256 && titles.Remove(titleOrder.Dequeue(), out var old)) old.path.Dispose();
        titles.Add(text, (path, bounds));
        titleOrder.Enqueue(text);
        return (path, bounds);
    }

    internal static void Title(Graphics g, string text, Rectangle r, int height, Color? color = null, int align = 0)
    {
        if (string.IsNullOrEmpty(text) || r.Width < 1 || r.Height < 1) return;
        // BoldPixels has no glyph for either localized non-breaking group separator.
        text = text.Replace('\u00a0',' ').Replace('\u202f',' ');
        var (path, bounds) = TitleShape(text);
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        float sy = Math.Min(r.Height, height) / 15f;
        float sx = Math.Min(sy, r.Width / bounds.Width);
        sy = Math.Min(sy, sx * 1.27f);
        float x = r.X + (align + 1) * (r.Width - bounds.Width*sx) / 2;
        var state = g.Save();
        g.TranslateTransform(MathF.Round(x - bounds.Left*sx), MathF.Round(r.Y + (r.Height-bounds.Height*sy)/2 - bounds.Top*sy));
        g.ScaleTransform(sx,sy);
        using var ink = new SolidBrush(color ?? Ink);
        ink.Paint.IsAntialias = true;
        g.FillPath(ink,path);
        g.Restore(state);
    }

    private static readonly string[][] Emblems = {
        new[]{"#.......#","##.....##",".##...##.","..##.##..","...###...","..#####..",".##...##.","#.#...#.#","...#.#..."},
        new[]{".#######.",".#.....#.",".#..#..#.",".#.###.#.",".#..#..#.",".#.....#.","..#...#..","...#.#...","....#...."},
        new[]{"....#....","....#....","...###...","..#####..","#########","..#####..","...###...","....#....","....#...."}
    };
    internal static void Button(Graphics g, Rectangle bounds, string label, int icon, Color face, bool enabled,
        float hover, float depth, string[] emblem)
    {
        int h = bounds.Height, drop = Math.Max(3,h/10);
        var r = new Rectangle(1,1+(int)(drop*depth),bounds.Width-2,h-drop-2);
        if (r.Width < 4 || r.Height < 4) return;
        var shadow = r;
        shadow.Y = 1 + drop;
        Box(g,shadow,RGB(0x0b0718),3);
        bool slot = icon >= 0;
        Color fill = face == Gold ? RGB(0xe8ae54) : face;
        if (!enabled && !slot) fill = RGB(0x302038);
        Box(g,r,fill,Math.Max(2,h/14),Color.FromArgb(enabled || slot ? 128 : 64,234,203,157), Math.Max(1,h/28));
        if (hover > 0) Box(g,r,Color.FromArgb((int)(hover*43),255,242,193),3,Gold);
        using var top = new SolidBrush(Color.FromArgb(42,255,246,198));
        g.FillRectangle(top,r.Left+2,r.Top+1,r.Width-4,2);
        Color ink = !enabled && !slot ? RGB(0xa690ad) : face == Gold ? Night : Ink;
        if (slot)
        {
            var glyph = emblem ?? Emblems[icon];
            int k = Math.Max(1, Math.Min(r.Width/glyph[0].Length, r.Height*2/3/glyph.Length));
            DialogArt.Glyph(g,glyph,new Point(r.X+(r.Width-glyph[0].Length*k)/2,r.Y+(r.Height-glyph.Length*k)/2),k,ink);
        }
        else Title(g,label,Rectangle.Inflate(r,-Math.Clamp(r.Width/20,4,16),-1),Math.Max(10,h*34/100),ink);
    }
}
