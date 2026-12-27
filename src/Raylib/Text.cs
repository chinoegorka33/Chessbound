using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using SkiaSharp;

namespace ClassicChess;

internal enum FontStyle { Regular, Bold }
internal enum GraphicsUnit { Pixel, Point }
internal enum StringAlignment { Near, Center, Far }
internal enum StringTrimming { None, EllipsisCharacter }
internal enum StringFormatFlags { NoWrap = 1 }
internal sealed class StringFormat : IDisposable
{
    internal static readonly StringFormat GenericTypographic = new();
    public StringAlignment Alignment, LineAlignment;
    public StringTrimming Trimming { get; set; }
    public StringFormatFlags FormatFlags { get; set; }
    public StringFormat(StringFormat source = null) { }
    public void Dispose() { }
}

internal sealed class Font : IDisposable
{
    private static SKTypeface Face(string file)
    {
        using var stream = GameFiles.Open("Fonts/" + file + ".ttf");
        return SKTypeface.FromStream(stream) ?? throw new InvalidDataException(file);
    }
    private static readonly SKTypeface RoyalFace = Face("BoldPixels");
    private static readonly SKTypeface Pixel = Face("PressStart2P-Regular");
    private static readonly SKTypeface Regular = Face("PT_Sans-Web-Regular");
    private static readonly SKTypeface Bold = Face("PT_Sans-Web-Bold");
    public static readonly Font Default = new("PT Sans", 10);
    public readonly string FontFamily;
    public readonly float Size;
    public readonly int Height;
    internal readonly SKFont Native;
    public Font(int pixels) : this("Press Start 2P", pixels, FontStyle.Regular, GraphicsUnit.Pixel) { }
    public Font(string family, float size, FontStyle style = FontStyle.Regular, GraphicsUnit unit = GraphicsUnit.Point)
    {
        FontFamily = family;
        Size = size;
        bool pixel = family == "Press Start 2P";
        float px = unit == GraphicsUnit.Pixel ? size : size * 4 / 3;
        Native = new SKFont(family == "BoldPixels" ? RoyalFace : pixel ? Pixel : style == FontStyle.Bold ? Bold : Regular, px);
        Native.Edging = pixel ? SKFontEdging.Alias : SKFontEdging.Antialias;
        Height = (int)Math.Ceiling(Native.Metrics.Descent - Native.Metrics.Ascent);
    }
    public void Dispose() => Native.Dispose();
}

internal enum ContentAlignment { TopLeft, TopCenter, TopRight, MiddleLeft, MiddleCenter, MiddleRight, BottomLeft, BottomCenter, BottomRight }
[Flags]
internal enum TextFormatFlags
{
    NoPrefix = 0, NoPadding = 0, PreserveGraphicsClipping = 0, PreserveGraphicsTranslateTransform = 0, TextBoxControl = 0,
    WordBreak = 1, SingleLine = 2, EndEllipsis = 4, HorizontalCenter = 8, VerticalCenter = 16, Right = 32, Bottom = 64
}

internal static class TextRenderer
{
    internal static TextFormatFlags Align(ContentAlignment alignment) =>
        ((int)alignment % 3 == 1 ? TextFormatFlags.HorizontalCenter : (int)alignment % 3 == 2 ? TextFormatFlags.Right : 0) |
        ((int)alignment / 3 == 1 ? TextFormatFlags.VerticalCenter : (int)alignment / 3 == 2 ? TextFormatFlags.Bottom : 0);

        internal static IEnumerable<string> Lines(string text, Font font, int width, TextFormatFlags flags)
    {
        if ((flags & TextFormatFlags.SingleLine) != 0) text = text.Replace('\n', ' ');
        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var line = raw;
            while (width > 0 && line.Length > 1 && font.Native.MeasureText(line) > width)
            {
                bool cut = (flags & TextFormatFlags.EndEllipsis) != 0 && (flags & TextFormatFlags.WordBreak) == 0;
                if (!cut && (flags & TextFormatFlags.WordBreak) == 0) break;
                float limit = cut ? width - font.Native.MeasureText("…") : width;
                int low = 1, high = line.Length;
                while (low + 1 < high)
                {
                    int mid = (low + high) / 2;
                    if (font.Native.MeasureText(line.AsSpan(0, mid)) <= limit) low = mid;
                    else high = mid;
                }
                if (cut) { line = line[..low] + "…"; break; }
                int space = line.LastIndexOf(' ', low);
                int length = space > 0 ? space : low;
                yield return line[..length];
                line = line[length..].TrimStart();
            }
            yield return line;
        }
    }

    public static Size MeasureText(Graphics g, string text, Font font, Size area, TextFormatFlags flags) =>
        MeasureText(text, font, area, flags);
    public static Size MeasureText(string text, Font font, Size area = default, TextFormatFlags flags = 0)
    {
        float width = 0;
        int height = 0;
        foreach (var line in Lines(text ?? "", font, area.Width, flags))
        {
            width = Math.Max(width, font.Native.MeasureText(line));
            height += font.Height;
        }
        return new Size((int)Math.Ceiling(width), height);
    }
    public static void DrawText(Graphics g, string text, Font font, Rectangle box, Color color, TextFormatFlags flags)
    {
        if (string.IsNullOrEmpty(text) || box.Width <= 0 || box.Height <= 0) return;
        var lines = new List<string>(Lines(text, font, box.Width, flags));
        int space = Math.Max(0, box.Height - lines.Count * font.Height);
        int y = box.Y + ((flags & TextFormatFlags.VerticalCenter) != 0 ? space / 2 : (flags & TextFormatFlags.Bottom) != 0 ? space : 0);
        bool center = (flags & TextFormatFlags.HorizontalCenter) != 0;
        bool right = (flags & TextFormatFlags.Right) != 0;
        var state = g.Save();
        g.SetClip(box);
        using var brush = new SolidBrush(color);
        foreach (var line in lines)
        {
            var gap = box.Width - font.Native.MeasureText(line);
            g.DrawString(line, font, brush, box.X + MathF.Round(center ? gap / 2 : right ? gap : 0), y);
            y += font.Height;
            if (y >= box.Bottom) break;
        }
        g.Restore(state);
    }
}
