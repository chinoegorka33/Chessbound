using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace ClassicChess;

internal enum DialogResult { None, OK, Yes, No, Cancel }
internal enum FormStartPosition { CenterScreen, CenterParent, Manual }
internal enum CloseReason { UserClosing }
internal sealed class FormClosingEventArgs : EventArgs
{
    public bool Cancel;
    public CloseReason CloseReason => CloseReason.UserClosing;
}

internal class Form : Control
{
    public Form Owner { get; private set; }
    public Form[] OwnedForms => Application.OpenForms.Where(c => c.Owner == this).ToArray();
    public FormStartPosition StartPosition;
    public Button AcceptButton, CancelButton;
    public event EventHandler Shown, FormClosed;
    public event EventHandler<FormClosingEventArgs> FormClosing;
    private double opacity = 1;
    private bool modal, closing;
    private Control active;
    private DialogResult result;

    // Solid dim layers can be blended directly without a full-window offscreen surface.
    internal virtual bool SolidOverlay => false;
    public Form() { Visible = false; Size = new(640, 480); }
    public double Opacity { get => opacity; set { opacity = Math.Clamp(value, 0, 1); Invalidate(); } }
    public Control ActiveControl
    {
        get => active;
        set
        {
            if (active == value) return;
            active?.FocusChange(false);
            active = value;
            active?.FocusChange(true);
        }
    }
    public DialogResult DialogResult
    {
        get => result;
        set { result = value; if (modal && Visible && value != DialogResult.None) Close(); }
    }
    public override void Show() => Show(null);
    public void Show(Form owner)
    {
        if (Visible) return;
        Owner = owner;
        if (StartPosition != FormStartPosition.Manual && owner != null)
            Location = new(owner.Left + (owner.Width - Width) / 2, owner.Top + (owner.Height - Height) / 2);
        Application.OpenForms.Add(this);
        Visible = true;
        OnShown(EventArgs.Empty);
    }
    public DialogResult ShowDialog(Form owner)
    {
        modal = true;
        Application.ResetPointer();
        Show(owner);
        while (Visible && !IsDisposed) Application.Frame();
        return result;
    }
    protected virtual void OnShown(EventArgs e) => Shown?.Invoke(this, e);
    protected virtual void OnFormClosing(FormClosingEventArgs e) => FormClosing?.Invoke(this, e);
    public void Close()
    {
        if (closing || IsDisposed) return;
        closing = true;
        if (modal && result == DialogResult.None) result = DialogResult.Cancel;
        var e = new FormClosingEventArgs();
        OnFormClosing(e);
        closing = false;
        if (e.Cancel) { result = DialogResult.None; return; }
        Visible = false;
        Application.OpenForms.Remove(this);
        Application.ResetPointer();
        FormClosed?.Invoke(this, EventArgs.Empty);
        Application.Dirty = true;
        if (!modal) Dispose();
    }
    protected override void Dispose(bool disposing)
    {
        foreach (var form in OwnedForms) form.Dispose();
        Application.OpenForms.Remove(this);
        base.Dispose(disposing);
    }
    protected virtual bool ProcessCmdKey(Keys key) => false;
    private static IEnumerable<Control> TabOrder(Control parent)
    {
        foreach (var child in parent.Controls)
        {
            if (!child.CanFocus) continue;
            if (child.TabStop) yield return child;
            foreach (var nested in TabOrder(child)) yield return nested;
        }
    }
    internal void Dispatch(Keys key, bool reverse)
    {
        if (ProcessCmdKey(key)) return;
        if (key == Keys.Tab)
        {
            var order = TabOrder(this).ToList();
            int count = order.Count;
            if (count == 0) return;
            int index = order.IndexOf(active);
            if (reverse && index < 0) index = 0;
            var next = order[(index + (reverse ? count - 1 : 1)) % count];
            next.Focus();
            for (var parent = next.Parent; parent != null; parent = parent.Parent)
                if (parent is Panel { AutoScroll: true } panel) panel.ScrollControlIntoView(next);
            return;
        }
        if (key == Keys.Escape)
        {
            if (CancelButton != null) CancelButton.PerformClick();
            else if (modal) Close();
            return;
        }
        var target = active != null && active.CanFocus ? active : null;
        if (target != null && target.SendKey(key)) return;
        if (key == Keys.Enter && target is ComboBox combo) { Application.Dropdown = Application.Dropdown == combo ? null : combo; Application.Dirty = true; return; }
        if (key == Keys.Enter) (target as Button ?? AcceptButton)?.PerformClick();
        if (key == Keys.Space && target is Button) target.PerformClick();
    }
}

internal static class SystemInformation
{
    public static bool IsMenuAnimationEnabled => true;
    public const int VerticalScrollBarWidth = 14;
}
internal sealed class Screen
{
    public static readonly Screen PrimaryScreen = new();
    public static Screen FromControl(Control control) => PrimaryScreen;
    public Rectangle Bounds => Application.Area;
    public Rectangle WorkingArea => Application.Area;
}
internal sealed class ToolTip : IDisposable
{
    public void SetToolTip(Control c, string text) => c.Tip = text;
    public void Dispose() { }
}

internal sealed class Timer : IDisposable
{
    private static readonly List<Timer> running = new();
    private long next;
    private bool enabled, busy;
    public int Interval { get; set; } = 100;
    public event EventHandler Tick;
    public bool Enabled
    {
        get => enabled;
        set
        {
            if (value == enabled) return;
            enabled = value;
            if (value) { next = Environment.TickCount64 + Interval; running.Add(this); }
            else running.Remove(this);
        }
    }
    public void Start() => Enabled = true;
    public void Stop() => Enabled = false;
    public void Dispose() { Stop(); Tick = null; }
    private void OnTick(EventArgs e) => Tick?.Invoke(this, e);
    public static void Poll()
    {
        long now = Environment.TickCount64;
        foreach (var t in running.ToArray())
        {
            if (!t.enabled || t.busy || t.next > now) continue;
            t.next = now + t.Interval;
            t.busy = true;
            try { t.OnTick(EventArgs.Empty); }
            finally { t.busy = false; }
        }
    }
}
