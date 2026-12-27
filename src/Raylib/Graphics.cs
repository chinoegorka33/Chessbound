using System;
using System.Drawing;
using SkiaSharp;

namespace ClassicChess;

internal sealed class Bitmap : IDisposable
{
    internal readonly SKBitmap Pixels;
    public int Width => Pixels.Width;
    public int Height => Pixels.Height;
    public Size Size => new(Width, Height);
    public Bitmap(int w, int h)
    {
        Pixels = new SKBitmap(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);
        Pixels.Erase(SKColors.Transparent);
    }
    public void SetPixel(int x, int y, Color color) => Pixels.SetPixel(x, y, new SKColor((uint)color.ToArgb()));
    public Color GetPixel(int x, int y) => Color.FromArgb((int)(uint)Pixels.GetPixel(x, y));
    public void Dispose() => Pixels.Dispose();
}

internal class Brush : IDisposable
{
    internal readonly SKPaint Paint = new();
    public Color Color { get => Color.FromArgb((int)(uint)Paint.Color); set => Paint.Color = new SKColor((uint)value.ToArgb()); }
    public void Dispose() => Paint.Dispose();
}
internal sealed class SolidBrush : Brush
{
    public SolidBrush(Color color) => Color = color;
}
internal sealed class Pen : Brush
{
    public Pen(Color color, float width = 1, bool dotted = false)
    {
        Color = color;
        Paint.Style = SKPaintStyle.Stroke;
        Paint.StrokeWidth = width;
        if (dotted)
        {
            using var dash = SKPathEffect.CreateDash([2f, 2f], 0);
            Paint.PathEffect = dash;
        }
    }
}
internal enum LinearGradientMode { Vertical }
internal sealed class LinearGradientBrush : Brush
{
    public LinearGradientBrush(Rectangle rect, Color a, Color b, LinearGradientMode mode)
    {
        using var shader = SKShader.CreateLinearGradient(new(rect.Left, rect.Top), new(rect.Left, rect.Bottom),
            new SKColor[] { (uint)a.ToArgb(), (uint)b.ToArgb() }, SKShaderTileMode.Clamp);
        Paint.Shader = shader;
    }
}

internal sealed class GraphicsPath : IDisposable
{
    private readonly SKPathBuilder builder = new();
    private SKPath built;
    internal SKPath Path => built ??= builder.Snapshot();
    public int PointCount => Path.PointCount;
    public RectangleF GetBounds()
    {
        var b = Path.TightBounds;
        return new(b.Left, b.Top, b.Width, b.Height);
    }
    public void Reset() { built?.Dispose(); built = null; builder.Reset(); }
    public void AddRectangle(RectangleF r) => builder.AddRect(Graphics.Rect(r));
    public void AddString(string text, string family, int style, float size, PointF at, StringFormat format)
    {
        using var font = new Font(family, size, (FontStyle)style, GraphicsUnit.Pixel);
        using var glyphs = font.Native.GetTextPath(text, new SKPoint(at.X, at.Y));
        builder.AddPath(glyphs);
    }
    public void Dispose() { built?.Dispose(); builder.Dispose(); }
}

internal readonly record struct GraphicsState(int Depth);

internal sealed class Graphics : IDisposable
{
    internal readonly SKCanvas Canvas;
    private Graphics(Bitmap bitmap) => Canvas = new SKCanvas(bitmap.Pixels);
    public static Graphics FromImage(Bitmap bitmap) => new(bitmap);
    public void Dispose() => Canvas.Dispose();
    public GraphicsState Save() => new(Canvas.Save());
    public void Restore(GraphicsState state) => Canvas.RestoreToCount(state.Depth);
    public void TranslateTransform(float x, float y) => Canvas.Translate(x, y);
    public void ScaleTransform(float x, float y) => Canvas.Scale(x, y);
    public void RotateTransform(float angle) => Canvas.RotateDegrees(angle);
    internal static SKRect Rect(RectangleF r) => new(r.Left, r.Top, r.Right, r.Bottom);
    public void SetClip(Rectangle r) => Canvas.ClipRect(Rect(r));
    public void Clear(Color color) => Canvas.DrawColor((uint)color.ToArgb(), SKBlendMode.Src);
    public void RadialGlow(int width, int height, Color center, Color edge)
    {
        var state = Save();
        ScaleTransform(width, height);
        using var shader = SKShader.CreateRadialGradient(new SKPoint(.5f, .5f), .75f, new SKColor[] { (uint)center.ToArgb(), (uint)edge.ToArgb() }, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader };
        Canvas.DrawRect(0, 0, 1, 1, paint);
        Restore(state);
    }
    public void FillRectangle(Brush brush, RectangleF r) => Canvas.DrawRect(Rect(r), brush.Paint);
    public void FillRectangle(Brush brush, float x, float y, float w, float h) => Canvas.DrawRect(x, y, w, h, brush.Paint);
    public void DrawRectangle(Pen pen, Rectangle r) => DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
    public void DrawRectangle(Pen pen, float x, float y, float w, float h)
    {
        float offset = pen.Paint.StrokeWidth % 2 == 1 ? .5f : 0;
        Canvas.DrawRect(x + offset, y + offset, w, h, pen.Paint);
    }
    public void DrawLine(Pen pen, float x, float y, float x2, float y2) => Canvas.DrawLine(x + .5f, y + .5f, x2 + .5f, y2 + .5f, pen.Paint);
    public void FillEllipse(Brush b, float x, float y, float w, float h) => Canvas.DrawOval(SKRect.Create(x, y, w, h), b.Paint);
    public void FillPath(Brush brush, GraphicsPath path) => Canvas.DrawPath(path.Path, brush.Paint);
    public void FillPolygon(Brush b, Point[] points) => Polygon(b, points, true);
    public void DrawPolygon(Pen p, Point[] points) => Polygon(p, points, true);
    public void DrawLines(Pen p, Point[] points) => Polygon(p, points, false);
    private void Polygon(Brush brush, Point[] points, bool closed)
    {
        using var path = new SKPathBuilder();
        path.MoveTo(points[0].X, points[0].Y);
        for (int i = 1; i < points.Length; i++) path.LineTo(points[i].X, points[i].Y);
        if (closed) path.Close();
        using var shape = path.Detach();
        Canvas.DrawPath(shape, brush.Paint);
    }
    public void DrawImageUnscaled(Bitmap image, int x, int y) => Canvas.DrawBitmap(image.Pixels, x, y, new SKSamplingOptions(SKFilterMode.Nearest));
    public void DrawImage(Bitmap image, Rectangle dst, Rectangle src, GraphicsUnit unit) =>
        Canvas.DrawBitmap(image.Pixels, Rect(src), Rect(dst), new SKSamplingOptions(SKFilterMode.Nearest));
    public void DrawImage(Bitmap image, Rectangle dst, int x, int y, int w, int h, GraphicsUnit unit) =>
        DrawImage(image, dst, new(x, y, w, h), unit);
    public SizeF MeasureString(string text, Font font, PointF point = default, StringFormat format = null) =>
        new(font.Native.MeasureText(text), font.Height);
    public void DrawString(string text, Font font, Brush brush, float x, float y) =>
        Canvas.DrawText(text, x, y - font.Native.Metrics.Ascent, SKTextAlign.Left, font.Native, brush.Paint);
    public void DrawString(string text, Font font, Brush brush, RectangleF box, StringFormat format)
    {
        var flags = format.FormatFlags == StringFormatFlags.NoWrap ? TextFormatFlags.SingleLine : TextFormatFlags.WordBreak;
        if (format.Alignment == StringAlignment.Center) flags |= TextFormatFlags.HorizontalCenter;
        if (format.Alignment == StringAlignment.Far) flags |= TextFormatFlags.Right;
        if (format.LineAlignment == StringAlignment.Center) flags |= TextFormatFlags.VerticalCenter;
        if (format.Trimming == StringTrimming.EllipsisCharacter) flags |= TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(this, text, font, Rectangle.Round(box), brush.Color, flags);
    }
}
