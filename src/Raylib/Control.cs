using System;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Linq;

namespace ClassicChess;

internal enum DockStyle { None, Fill }
[Flags] internal enum AnchorStyles { Top = 1, Right = 2, Bottom = 4, Left = 8 }
internal enum MouseButtons { None, Left, Right }
internal enum Keys { Space = 32, Escape = 256, Enter, Tab, Back, Insert, Delete, Right, Left, Down, Up, PageUp, PageDown, Home, End, F11 = 300, KeyCode = 65535 }
internal enum Cursors { Default, Hand }
internal sealed class PaintEventArgs(Graphics graphics, Rectangle bounds) : EventArgs
{
    public Graphics Graphics => graphics;
    public Rectangle ClipRectangle => bounds;
}
internal sealed class MouseEventArgs(MouseButtons button, int clicks, int x, int y, int delta) : EventArgs
{
    public MouseButtons Button => button;
    public int X => x;
    public int Y => y;
    public int Clicks => clicks;
    public Point Location => new(x, y);
    public int Delta => delta;
}
internal sealed class KeyEventArgs(Keys key) : EventArgs
{
    public Keys KeyCode => key;
    public bool Handled, SuppressKeyPress;
}
internal sealed class LayoutEventArgs : EventArgs { }
internal sealed class ControlCollection(Control parent) : Collection<Control>
{
    protected override void InsertItem(int index, Control child)
    {
        if (child.Parent == parent) return;
        child.Parent?.Controls.Remove(child);
        child.Parent = parent;
        base.InsertItem(index, child);
        if (child.Dock == DockStyle.Fill) child.Bounds = parent.ClientRectangle;
        parent.Invalidate();
    }
    protected override void RemoveItem(int index)
    {
        this[index].Parent = null;
        base.RemoveItem(index);
        parent.Invalidate();
    }
    protected override void ClearItems()
    {
        foreach (var child in this) child.Parent = null;
        base.ClearItems();
        parent.Invalidate();
    }
    public void AddRange(Control[] children) { foreach (var child in children) Add(child); }
    public int GetChildIndex(Control child) => IndexOf(child);
    internal void Front(Control child)
    {
        if (this[0] == child) return;
        Items.Remove(child);
        Items.Insert(0, child);
        parent.Invalidate();
    }
}

internal class Control : IDisposable
{
    public ControlCollection Controls { get; }
    public Control Parent { get; internal set; }
    public bool IsDisposed { get; private set; }
    public bool TabStop;
    internal virtual bool PassThrough => this is TutorialArrow or AchievementToast.Popup;
    public string AccessibleName, AccessibleDescription;
    internal string Tip;
    public DockStyle Dock;
    public AnchorStyles Anchor = AnchorStyles.Left | AnchorStyles.Top;
    public Cursors Cursor;
    private Color back, fore;
    private Font font;
    private string text = "";
    private Rectangle bounds;
    private bool enabled = true, visible = true, captured;
    private int suspended;
    public Control() => Controls = new(this);
    public event EventHandler GotFocus, LostFocus, Disposed, Resize, ClientSizeChanged, LocationChanged, VisibleChanged, Click, DoubleClick,
        MouseEnter, MouseLeave, TextChanged;
    public event EventHandler<PaintEventArgs> Paint;
    public event EventHandler<MouseEventArgs> MouseMove, MouseDown;
    public event EventHandler<KeyEventArgs> KeyDown;
    public Color ForeColor { get => fore.IsEmpty ? Parent?.ForeColor ?? Color.White : fore; set { if (fore != value) { fore = value; Invalidate(); } } }
    public Color BackColor { get => back.IsEmpty ? Parent?.BackColor ?? Color.Transparent : back; set { if (back != value) { back = value; Invalidate(); } } }
    public Font Font { get => font ?? Parent?.Font ?? Font.Default; set { font = value; Invalidate(); } }
    public string Text
    {
        get => text;
        set { if (text == value) return; text = value ?? ""; OnTextChanged(EventArgs.Empty); Invalidate(); }
    }
    public bool Visible
    {
        get => visible && !IsDisposed && (Parent?.Visible ?? true);
        set { if (visible == value) return; visible = value; NotifyVisibility(); Application.Dirty = true; }
    }
    private void NotifyVisibility()
    {
        OnVisibleChanged(EventArgs.Empty);
        foreach (var child in Controls.ToArray()) if (child.visible) child.NotifyVisibility();
    }
    public bool Enabled
    {
        get => enabled && (Parent?.Enabled ?? true);
        set { if (enabled == value) return; enabled = value; OnEnabledChanged(EventArgs.Empty); Invalidate(); }
    }
    public bool Capture
    {
        get => captured;
        set { if (captured != value) { captured = value; OnMouseCaptureChanged(EventArgs.Empty); } }
    }
    public Size MinimumSize;
    public Rectangle ClientRectangle => new(Point.Empty, Size);
    public Size ClientSize { get => Size; set => Size = value; }
    public Rectangle Bounds { get => bounds; set => SetBounds(value.X, value.Y, value.Width, value.Height); }
    public Point Location { get => bounds.Location; set => SetBounds(value.X, value.Y, Width, Height); }
    public Size Size { get => bounds.Size; set => SetBounds(Left, Top, value.Width, value.Height); }
    public int Left { get => bounds.Left; set => SetBounds(value, Top, Width, Height); }
    public int Top { get => bounds.Top; set => SetBounds(Left, value, Width, Height); }
    public int Width { get => bounds.Width; set => SetBounds(Left, Top, value, Height); }
    public int Height { get => bounds.Height; set => SetBounds(Left, Top, Width, value); }
    public int Right => bounds.Right;
    public int Bottom => bounds.Bottom;
    public void SetBounds(int x, int y, int width, int height)
    {
        var old = bounds;
        bounds = new(x, y, Math.Max(width, MinimumSize.Width), Math.Max(height, MinimumSize.Height));
        if (old == bounds) return;
        if (old.Location != Location) LocationChanged?.Invoke(this, EventArgs.Empty);
        if (old.Size != Size)
        {
            foreach (var c in Controls)
            {
                if (c.Dock == DockStyle.Fill) c.Bounds = ClientRectangle;
                else if (c.Anchor != (AnchorStyles.Top | AnchorStyles.Left))
                    c.Location = new(c.Left + ((c.Anchor & AnchorStyles.Right) != 0 ? Width - old.Width : 0),
                        c.Top + ((c.Anchor & AnchorStyles.Bottom) != 0 ? Height - old.Height : 0));
            }
            OnResize(EventArgs.Empty);
            ClientSizeChanged?.Invoke(this, EventArgs.Empty);
            PerformLayout();
        }
        Invalidate();
    }
    public void SuspendLayout() => suspended++;
    public void ResumeLayout(bool performLayout = true) { suspended = Math.Max(0, suspended - 1); if (performLayout) PerformLayout(); }
    public void PerformLayout() { if (suspended == 0) OnLayout(new()); }
    public void BringToFront() => Parent?.Controls.Front(this);
    public void Hide() => Visible = false;
    public virtual void Show() => Visible = true;
    public Form FindForm() => this as Form ?? Parent?.FindForm();
    protected bool ShowFocusCues => Application.KeyboardFocus;
    protected void DrawFocusRectangle(Graphics g, Rectangle bounds)
    {
        using var edge = new Pen(DialogArt.Gold);
        g.DrawRectangle(edge, bounds);
    }
    public bool CanFocus => Visible && Enabled;
    public bool Focused => FindForm()?.ActiveControl == this;
    public bool Focus()
    {
        var form = FindForm();
        if (form == null || !CanFocus) return false;
        form.ActiveControl = this;
        return true;
    }
    public Point PointToScreen(Point p)
    {
        for (Control c = this; c != null; c = c.Parent) p.Offset(c.Location);
        return p;
    }
    public Point PointToClient(Point p) => p - (Size)PointToScreen(Point.Empty);
    public Rectangle RectangleToScreen(Rectangle r) => new(PointToScreen(r.Location), r.Size);
    public Rectangle RectangleToClient(Rectangle r) => new(PointToClient(r.Location), r.Size);
    public Control GetChildAtPoint(Point p) => Controls.FirstOrDefault(c => c.Visible && !c.PassThrough && c.Bounds.Contains(p));
    internal Control Hit(Point screen)
    {
        if (!Visible || PassThrough || !ClientRectangle.Contains(PointToClient(screen))) return null;
        return GetChildAtPoint(PointToClient(screen))?.Hit(screen) ?? this;
    }
    public void Invalidate(bool children = false) { if (Visible) Application.Dirty = true; }
    public void Invalidate(Rectangle r, bool children = false) => Invalidate();
    public void Refresh() => Invalidate();
    public void Update() => Invalidate();
    public void DrawToBitmap(Bitmap bitmap, Rectangle area)
    {
        using var g = Graphics.FromImage(bitmap);
        g.TranslateTransform(area.Left, area.Top);
        g.SetClip(new Rectangle(Point.Empty, area.Size));
        g.Clear(Color.Transparent);
        if (Parent != null)
        {
            var state = g.Save();
            g.TranslateTransform(-Left, -Top);
            Parent.OnPaintBackground(new PaintEventArgs(g, Bounds));
            g.Restore(state);
        }
        Render(g);
    }
    internal void Render(Graphics g, Rectangle covered = default)
    {
        if (Width < 1 || Height < 1) return;
        var state = g.Save();
        g.SetClip(ClientRectangle);
        var e = new PaintEventArgs(g, ClientRectangle);
        OnPaintBackground(e);
        OnPaint(e);
        for (int i = Controls.Count - 1; i >= 0; i--)
        {
            var c = Controls[i];
            if (!c.visible || c.IsDisposed || !ClientRectangle.IntersectsWith(c.Bounds)) continue;
            // The clip removes hidden pixels, but drawing covered buttons still
            // builds paths, text and effects. Cull those subtrees before painting.
            if (covered.Contains(c.Bounds)) continue;
            var childCover = covered;
            childCover.Offset(-c.Left, -c.Top);
            g.TranslateTransform(c.Left, c.Top);
            c.Render(g, childCover);
            g.TranslateTransform(-c.Left, -c.Top);
        }
        if (this is Panel panel) panel.DrawScroll(g);
        g.Restore(state);
    }
    protected virtual void OnPaintBackground(PaintEventArgs e)
    {
        if (back.A == 0 || this is PixelButton) return;
        using var fill = new SolidBrush(back);
        e.Graphics.FillRectangle(fill, ClientRectangle);
    }
    protected virtual void OnPaint(PaintEventArgs e) => Paint?.Invoke(this, e);
    protected virtual void OnLayout(LayoutEventArgs e) { }
    protected virtual void OnResize(EventArgs e) => Resize?.Invoke(this, e);
    protected virtual void OnTextChanged(EventArgs e) => TextChanged?.Invoke(this, e);
    protected virtual void OnVisibleChanged(EventArgs e) => VisibleChanged?.Invoke(this, e);
    protected virtual void OnEnabledChanged(EventArgs e) { }
    protected virtual void OnGotFocus(EventArgs e) { GotFocus?.Invoke(this, e); Invalidate(); }
    protected virtual void OnLostFocus(EventArgs e) { LostFocus?.Invoke(this, e); Invalidate(); }
    protected virtual void OnMouseEnter(EventArgs e) => MouseEnter?.Invoke(this, e);
    protected virtual void OnMouseLeave(EventArgs e) => MouseLeave?.Invoke(this, e);
    protected virtual void OnMouseMove(MouseEventArgs e) => MouseMove?.Invoke(this, e);
    protected virtual void OnMouseDown(MouseEventArgs e) => MouseDown?.Invoke(this, e);
    protected virtual void OnMouseUp(MouseEventArgs e) { }
    protected virtual void OnMouseCaptureChanged(EventArgs e) { }
    protected virtual void OnMouseWheel(MouseEventArgs e) => Parent?.OnMouseWheel(e);
    protected virtual void OnMouseClick(MouseEventArgs e) { }
    protected virtual void OnClick(EventArgs e) => Click?.Invoke(this, e);
    protected virtual bool IsInputKey(Keys key) => false;
    protected virtual void OnKeyDown(KeyEventArgs e) => KeyDown?.Invoke(this, e);
    protected virtual void OnKeyUp(KeyEventArgs e) { }
    public void PerformClick() { if (Enabled && !IsDisposed) OnClick(EventArgs.Empty); }
    internal void FocusChange(bool active) { if (active) OnGotFocus(EventArgs.Empty); else OnLostFocus(EventArgs.Empty); }
    internal void SetHover(bool active) { if (active) OnMouseEnter(EventArgs.Empty); else OnMouseLeave(EventArgs.Empty); }
    internal void Motion(MouseEventArgs e) { OnMouseMove(e); if (e.Delta != 0) OnMouseWheel(e); }
    internal void Press(MouseEventArgs e) { if (TabStop) Focus(); OnMouseDown(e); }
    internal void Release(MouseEventArgs e, bool hit)
    {
        Capture = false;
        OnMouseUp(e);
        if (!hit || !CanFocus) return;
        OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        PerformClick();
        if (e.Clicks == 2 && !IsDisposed) DoubleClick?.Invoke(this, EventArgs.Empty);
    }
    internal bool SendKey(Keys key)
    {
        var args = new KeyEventArgs(key);
        OnKeyDown(args);
        OnKeyUp(args);
        return args.Handled || args.SuppressKeyPress;
    }
    public void Dispose()
    {
        if (IsDisposed) return;
        IsDisposed = true;
        Dispose(true);
        GC.SuppressFinalize(this);
    }
    protected virtual void Dispose(bool disposing)
    {
        Parent?.Controls.Remove(this);
        foreach (var child in Controls.ToArray()) child.Dispose();
        Disposed?.Invoke(this, EventArgs.Empty);
        Application.Dirty = true;
    }
}
