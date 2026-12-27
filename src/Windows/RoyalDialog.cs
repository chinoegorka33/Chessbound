using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess;

// The dialog and its hit targets use the same coordinates, including in compact windows.
internal abstract class RoyalDialog : PixelDialog
{
    private readonly string[] emblem;
    protected int Pad => Math.Clamp(Height / 30, 14, 28);
    protected int Gap => Math.Max(8, Pad * 2 / 3);
    protected int Head => Math.Max(54, Height / 9);
    protected int ActionHeight => Math.Clamp(Height / 13, 36, 58);
    protected int TextSize => Math.Clamp(Height / 42, 12, 19);
    protected Rectangle Content => Rectangle.FromLTRB(Pad, Head + Gap * 2 + ActionHeight,
        Width - Pad, Height - Pad - ActionHeight - Gap);

    protected RoyalDialog(string title, Size size, string[] emblem) : base(Lang.Get(title), size.Width, size.Height)
    {
        this.emblem = emblem;
        ForeColor = Ink;
        BackColor = Night;
        int n = Math.Min(50, Head * 3 / 5);
        Royal.CloseButton((PixelButton)CancelButton, new Rectangle(Width - Pad - n, (Head - n) / 2 + 3, n, n));
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        Box(g, ClientRectangle, Night);
        Royal.Frame(g, ClientRectangle, TextSize, RGB(0x21112b));
        int x = Pad, h = Head * 2 / 3, y = (Head - h) / 2 + 2, w = h * 9 / 10;
        if (HasDialogGraphic(GraphicEffects.Icons))
        {
            using var brush = new SolidBrush(Gold);
            for (int i = 0; i <= 2; i += 2)
            {
                if (i > 0) brush.Color = RGB(0x792749);
                g.FillPolygon(brush, [new(x+i,y+i),new(x+w-i,y+i),new(x+w-i,y+h*4/5-i),
                    new(x+w/2,y+h-i),new(x+i,y+h*4/5-i)]);
            }
            Glyph(g, emblem, new(x + w / 6, y + h / 8, w * 2 / 3, h * 2 / 3), Gold);
            x += w + Gap;
        }
        Title(g, Text, new(x, 3, CancelButton.Left - Gap - x, Head), Math.Clamp(Head / 3, 18, 30), Gold, -1);
        Box(g, new(Pad, Head, Width - 2 * Pad, 1), Royal.Border);
    }
    protected override void OnPaint(PaintEventArgs e) { }

    internal static void Glyph(Graphics g, string[] glyph, Rectangle r, Color color)
    {
        int k = Math.Max(1, Math.Min(r.Width / glyph[0].Length, r.Height / glyph.Length));
        DialogArt.Glyph(g, glyph, new(r.X + (r.Width - glyph[0].Length * k) / 2, r.Y + (r.Height - glyph.Length * k) / 2), k, color);
    }

    protected void Tabs(string[] names, int selected, Action<int> show)
    {
        int step = (Width - Pad * 2 + Gap) / names.Length;
        var tabs = names.Select((name, i) => new PixelButton(Lang.Get(name), Royal.Tile)
        { Bounds = new(Pad + step * i, Head + Gap, step - Gap, ActionHeight) }).ToArray();
        void Switch(int index)
        {
            for (int i = 0; i < tabs.Length; i++)
                tabs[i].SelectionAccent = i == index ? Mint : null;
            show(index);
            Invalidate(true);
        }
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            var tab = tabs[i];
            tab.RoyalPaint = (g, r, over) =>
            {
                bool active = tab.SelectionAccent.HasValue;
                Royal.TileBox(g, r, active, over);
                int pad = active ? Math.Clamp(r.Height * 2 / 3, 22, 34) : 6;
                if (active) Glyph(g, DialogArt.Check, new(7, 0, pad - 9, r.Height), Mint);
                Title(g, tab.Text, new(pad, 0, r.Width - pad - 6, r.Height), TextSize, active ? Mint : Ink);
            };
            tab.Click += delegate { Switch(index); };
            Controls.Add(tab);
        }
        Switch(selected);
    }

    protected void Footer(bool apply = false)
    {
        int w = Math.Clamp(Width / 4, 170, 290), top = Height - Pad - ActionHeight;
        if (apply)
        {
            var back = new PixelButton(Lang.Get("Отмена"), Purple)
            { BattleFace = Purple, Bounds = new(Pad, top, w, ActionHeight), DialogResult = DialogResult.Cancel };
            Controls.Add(back);
        }
        var ok = new PixelButton(Lang.Get(apply ? "Применить" : "Закрыть"), Gold)
        {
            BattleFace = apply ? Gold : Purple,
            Bounds = new(apply ? Width - Pad - w : (Width - w) / 2, top, w, ActionHeight),
            DialogResult = DialogResult.OK
        };
        Controls.Add(ok);
        AcceptButton = ok;
    }

    internal static void StyleCombo(ComboBox combo)
    {
        combo.BackColor = RGB(0x45264c);
        combo.ForeColor = Gold;
        combo.ItemHeight = combo.Height;
        combo.DrawItem += (_, e) =>
        {
            bool selected = e.State.HasFlag(DrawItemState.Selected);
            bool edit = e.State.HasFlag(DrawItemState.ComboBoxEdit);
            var r = e.Bounds;
            Box(e.Graphics, r, selected ? Royal.Selected : combo.BackColor, 2,
                edit && combo.Focused ? Gold : Royal.Border);
            Title(e.Graphics, combo.GetItemText(combo.Items[e.Index]), Rectangle.Inflate(r, -9, 0),
                Math.Max(11, r.Height / 3), selected ? Mint : Ink, -1);
        };
    }

    internal static Rectangle ListRow(ListBox list, DrawItemEventArgs e)
    {
        var r = Rectangle.Inflate(e.Bounds, -2, -1);
        bool active = e.State.HasFlag(DrawItemState.Selected);
        bool hover = r.Contains(list.PointToClient(Application.Pointer)) ||
            (Application.KeyboardFocus && e.State.HasFlag(DrawItemState.Focus));
        if (active || hover) Royal.TileBox(e.Graphics, r, active, hover);
        else if (e.Index % 2 == 0) Box(e.Graphics, r, RGB(0x341e3c));
        int n = Math.Max(14, r.Height / 2);
        if (active) Glyph(e.Graphics, DialogArt.Check, new(r.Right - n - 7, r.Y, n, r.Height), Mint);
        return new(r.X + 8, r.Y, r.Width - n - 17, r.Height);
    }
}

// Multi-line copy shares BoldPixels measurements with the scroll container.
internal sealed class RoyalCopy : Label
{
    private readonly int align;
    private (string text, Size size, int pixels) layout;
    private string[] lines;
    private int fitted;
    internal int Pixels { get; set; }
    internal RoyalCopy(string text, int pixels, Color ink, int align = -1)
    {
        Text = text; Pixels = pixels; this.align = align; ForeColor = ink;
    }
    private static string[] Wrap(string text, int width, int px)
    {
        using var font = new Font("BoldPixels", px * 1.6f, FontStyle.Regular, GraphicsUnit.Pixel);
        var lines = TextRenderer.Lines(text, font, width, TextFormatFlags.WordBreak).ToArray();
        for (int i = 0; i < lines.Length - 1; i++)
        {
            int split = lines[i].LastIndexOf(' ');
            if (split <= 0) continue;
            string tail = lines[i][(split + 1)..];
            if (tail.ToLowerInvariant() is "в" or "и" or "с" or "к" or "у" or "за" or "на" or "по" or "из" or "от" or "a" or "an" or "the" or "to")
            {
                lines[i] = lines[i][..split];
                lines[i + 1] = tail + " " + lines[i + 1];
            }
        }
        return lines;
    }
    internal int Measure(int width) => Wrap(Text, width, Pixels).Length * Line(Pixels);
    private static int Line(int px) => px * 3 / 2 + 4;
    protected override void OnPaint(PaintEventArgs e)
    {
        if (string.IsNullOrEmpty(Text)) return;
        if (layout != (Text, Size, Pixels))
        {
            layout = (Text, Size, Pixels);
            fitted = Pixels;
            lines = Wrap(Text, Width, fitted);
            while (fitted > 9 && Line(fitted) * lines.Length > Height) lines = Wrap(Text, Width, --fitted);
        }
        int px = fitted;
        int dy = Math.Min(Line(px), Height / lines.Length), y = (Height - dy * lines.Length) / 2;
        foreach (var line in lines)
        {
            Title(e.Graphics, line, new(0, y, Width, dy), px, ForeColor, align);
            y += dy;
        }
    }
}
