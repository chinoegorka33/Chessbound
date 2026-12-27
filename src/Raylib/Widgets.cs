using System;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Linq;

namespace ClassicChess;

internal class Panel : Control
{
    public bool AutoScroll;
    public void ScrollControlIntoView(Control child)
    {
        int top = PointToClient(child.PointToScreen(Point.Empty)).Y;
        if (top < 0) AutoScrollPosition = new(0, scroll + top);
        else if (top + child.Height > Height) AutoScrollPosition = new(0, scroll + top + child.Height - Height);
    }
    public Size AutoScrollMinSize;
    private int scroll;
    private int Limit => Math.Max(0, Math.Max(AutoScrollMinSize.Height,
        Controls.Where(c => c.Visible).Select(c => c.Bottom + scroll).DefaultIfEmpty().Max()) - Height);
    public Point AutoScrollPosition
    {
        get => new(0, -scroll);
        set
        {
            int target = Math.Clamp(value.Y, 0, Limit);
            foreach (var child in Controls) child.Top += scroll - target;
            scroll = target;
            Invalidate();
        }
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (AutoScroll && Limit > 0) AutoScrollPosition = new(0, scroll - e.Delta / 2);
        else base.OnMouseWheel(e);
    }
    internal void DrawScroll(Graphics g)
    {
        if (!AutoScroll) return;
        int limit = Limit;
        if (limit == 0) return;
        int h = Math.Max(16, Height * Height / (Height + limit));
        using var brush = new SolidBrush(DialogArt.Gold);
        g.FillRectangle(brush, Width - 6, (Height - h) * scroll / limit, 4, h);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (AutoScroll && e.X >= Width - 12 && Height > 0) AutoScrollPosition = new(0, Limit * e.Y / Height);
        base.OnMouseDown(e);
    }
}
internal class UserControl : Control { }

internal class Label : Control
{
    public ContentAlignment TextAlign;
    public bool AutoEllipsis { get; set; }
    public virtual Size GetPreferredSize(Size proposed) => TextRenderer.MeasureText(Text, Font, proposed, TextFormatFlags.WordBreak);
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, TextRenderer.Align(TextAlign) |
            (AutoEllipsis ? TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine : TextFormatFlags.WordBreak));
    }
}

internal class Button : Control
{
    public DialogResult DialogResult;
    public Button() { TabStop = true; Cursor = Cursors.Hand; }
    protected override void OnClick(EventArgs e)
    {
        var form = FindForm();
        base.OnClick(e);
        if (form != null && DialogResult != DialogResult.None) form.DialogResult = DialogResult;
    }
}
internal class CheckBox : Button
{
    public event EventHandler CheckedChanged;
    private bool check;
    public bool Checked
    {
        get => check;
        set { if (value == check) return; check = value; OnCheckedChanged(EventArgs.Empty); Invalidate(); }
    }
    protected virtual void OnCheckedChanged(EventArgs e) => CheckedChanged?.Invoke(this, e);
    protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        using var pen = new Pen(Focused ? DialogArt.Gold : ForeColor);
        e.Graphics.DrawRectangle(pen, 1, Height / 2 - 8, 16, 16);
        if (Checked)
        {
            using var brush = new SolidBrush(DialogArt.Mint);
            e.Graphics.FillRectangle(brush, 4, Height / 2 - 5, 11, 11);
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, new(24, 0, Width - 24, Height), ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }
}

internal class TextBox : Control
{
    public int MaxLength = 32767;
    public bool ReadOnly;
    public int TextLength => Text.Length;
    public int SelectionStart;
    private int length;
    public void Select(int start, int count) { SelectionStart = start; length = count; }
    public string SelectedText
    {
        set
        {
            if (SelectionStart > TextLength) SelectionStart = TextLength;
            Text = Text.Remove(SelectionStart, Math.Min(length, TextLength - SelectionStart)).Insert(SelectionStart, value);
            SelectionStart += value.Length;
            length = 0;
        }
    }
    public TextBox() => TabStop = true;
    public void Clear() => Text = "";
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Select(TextLength, 0); }
    internal void Input(string s)
    {
        if (ReadOnly) return;
        s = new string(s.Where(c => !char.IsControl(c)).Take(MaxLength - TextLength + length).ToArray());
        if (s.Length > 0) SelectedText = s;
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (ReadOnly || e.Handled) return;
        switch (e.KeyCode)
        {
            case Keys.Back:
                if (length == 0 && SelectionStart > 0) Select(SelectionStart - 1, 1);
                SelectedText = ""; break;
            case Keys.Delete:
                if (length == 0 && SelectionStart < TextLength) length = 1;
                SelectedText = ""; break;
            case Keys.Left: Select(Math.Max(0, SelectionStart - 1), 0); break;
            case Keys.Right: Select(Math.Min(TextLength, SelectionStart + 1), 0); break;
            case Keys.Home: Select(0, 0); break;
            case Keys.End: Select(TextLength, 0); break;
            default: return;
        }
        e.Handled = true;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        using var pen = new Pen(Focused ? DialogArt.Gold : DialogArt.Lilac);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        int start = Math.Min(TextLength, SelectionStart);
        int caret = (int)Font.Native.MeasureText(Text.AsSpan(0, start));
        int left = Math.Min(5, Width - 8 - caret);
        if (length > 0 && Focused)
        {
            using var mark = new SolidBrush(Color.FromArgb(95, DialogArt.Lilac));
            e.Graphics.FillRectangle(mark, left + caret, 2, Font.Native.MeasureText(Text.AsSpan(start, Math.Min(length, TextLength - start))), Height - 4);
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, new(left, 0, Width - left - 3, Height), ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (Focused && !ReadOnly) e.Graphics.DrawLine(pen, left + caret, 5, left + caret, Height - 5);
    }
}
internal sealed class RichTextBox : TextBox
{
    private int offset;
    public void AppendText(string text) => Text += text;
    public void ScrollToCaret() { offset = 0; Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e) { offset = Math.Max(0, offset + e.Delta / 3); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        int h = TextRenderer.MeasureText(Text, Font, Size, TextFormatFlags.WordBreak).Height;
        offset = Math.Min(offset, Math.Max(0, h - Height));
        TextRenderer.DrawText(e.Graphics, Text, Font, new(0, Math.Min(0, Height - h + offset), Width, h), ForeColor, TextFormatFlags.WordBreak);
    }
}
internal class NumericUpDown : Button
{
    public decimal Minimum, Maximum;
    private decimal value;
    public decimal Value { get => value; set { this.value = Math.Clamp(value, Minimum, Maximum); Invalidate(); } }
    protected override void OnMouseClick(MouseEventArgs e) => Value += e.X < Width / 2 ? -1 : 1;
    protected override void OnMouseWheel(MouseEventArgs e) => Value += Math.Sign(e.Delta);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Left or Keys.Down) Value--;
        if (e.KeyCode is Keys.Right or Keys.Up) Value++;
    }
    protected override void OnPaint(PaintEventArgs e) =>
        TextRenderer.DrawText(e.Graphics, $"-  {Value}  +", Font, ClientRectangle, ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
}

[Flags] internal enum DrawItemState { Selected = 1, Focus = 2, ComboBoxEdit = 4 }
internal enum SelectionMode { One, None }
internal sealed class DrawItemEventArgs(Graphics graphics, int index, Rectangle bounds, DrawItemState state) : EventArgs
{
    public Graphics Graphics => graphics;
    public int Index => index;
    public Rectangle Bounds => bounds;
    public DrawItemState State => state;
    public void DrawFocusRectangle()
    {
        using var pen = new Pen(DialogArt.Gold);
        Graphics.DrawRectangle(pen, Rectangle.Inflate(Bounds, -1, -1));
    }
}
internal abstract class ListControl : Control
{
    internal sealed class Entries(ListControl owner) : Collection<object>
    {
        public new int Add(object item) { base.Add(item); owner.Invalidate(); return Count - 1; }
        public void AddRange(object[] items) { foreach (var item in items) Add(item); }
        protected override void ClearItems() { base.ClearItems(); owner.TopIndex = 0; owner.SelectedIndex = -1; owner.Invalidate(); }
    }
    public Entries Items { get; }
    public int ItemHeight = 24;
    public SelectionMode SelectionMode;
    public event EventHandler SelectedIndexChanged;
    public event EventHandler<DrawItemEventArgs> DrawItem;
    private int selected = -1, top;
    protected ListControl() { Items = new(this); TabStop = true; }
    private int Rows => Math.Max(1, Height / ItemHeight);
    public int TopIndex { get => top; set { top = Math.Clamp(value, 0, Math.Max(0, Items.Count - Rows)); Invalidate(); } }
    public int SelectedIndex
    {
        get => selected;
        set
        {
            if (value == selected) return;
            selected = value >= 0 && value < Items.Count ? value : -1;
            if (selected < top) TopIndex = selected;
            if (selected >= top + Rows) TopIndex = selected - Rows + 1;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    public object SelectedItem { get => selected < 0 ? null : Items[selected]; set => SelectedIndex = Items.IndexOf(value); }
    public string GetItemText(object item) => item?.ToString() ?? "";
    public int IndexFromPoint(Point p) => p.Y >= 0 && top + p.Y / ItemHeight < Items.Count ? top + p.Y / ItemHeight : -1;
    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (SelectionMode != SelectionMode.None) SelectedIndex = IndexFromPoint(e.Location);
    }
    protected override void OnMouseWheel(MouseEventArgs e) => TopIndex -= Math.Sign(e.Delta) * 3;
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Items.Count == 0 || SelectionMode == SelectionMode.None) return;
        if (e.KeyCode == Keys.Down) SelectedIndex = Math.Min(Items.Count - 1, selected + 1);
        if (e.KeyCode == Keys.Up) SelectedIndex = Math.Max(0, selected - 1);
    }
    internal void Row(Graphics g, int index, Rectangle rect, DrawItemState state)
    {
        if (index < 0 || index >= Items.Count) return;
        if (DrawItem != null) DrawItem(this, new(g, index, rect, state));
        else
        {
            if (state.HasFlag(DrawItemState.Selected))
            {
                using var b = new SolidBrush(DialogArt.Row);
                g.FillRectangle(b, rect);
            }
            TextRenderer.DrawText(g, GetItemText(Items[index]), Font, Rectangle.Inflate(rect, -6, 0), ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        for (int i = top; i < Items.Count && (i - top) * ItemHeight < Height; i++)
            Row(e.Graphics, i, new(0, (i - top) * ItemHeight, Width, ItemHeight), i == selected ? DrawItemState.Selected | (Focused ? DrawItemState.Focus : 0) : 0);
        if (Items.Count > Rows)
        {
            using var thumb = new SolidBrush(DialogArt.Lilac);
            e.Graphics.FillRectangle(thumb, Width - 4, Height * top / Items.Count, 3, Math.Max(4, Height * Rows / Items.Count));
        }
    }
}
internal sealed class ListBox : ListControl { }
internal class ComboBox : ListControl
{
    protected override void OnMouseClick(MouseEventArgs e) => Application.Dropdown = this;
    protected override void OnPaint(PaintEventArgs e)
    {
        Row(e.Graphics, SelectedIndex, new(0, 0, Width - 16, Height), DrawItemState.ComboBoxEdit);
        using var ink = new SolidBrush(ForeColor);
        e.Graphics.FillPolygon(ink, [new(Width - 16, Height / 2 - 2), new(Width - 6, Height / 2 - 2), new(Width - 11, Height / 2 + 3)]);
    }
    internal Rectangle Popup
    {
        get
        {
            var p = PointToScreen(Point.Empty);
            int h = Items.Count * ItemHeight;
            return new(p.X, p.Y + Height + h > Application.Area.Bottom ? p.Y - h : p.Y + Height, Width, h);
        }
    }
    internal void DrawPopup(Graphics g)
    {
        var box = Popup;
        using var fill = new SolidBrush(BackColor);
        g.FillRectangle(fill, box);
        for (int i = 0; i < Items.Count; i++)
            Row(g, i, new(box.X, box.Y + i * ItemHeight, Width, ItemHeight), i == SelectedIndex ? DrawItemState.Selected : 0);
    }
}
