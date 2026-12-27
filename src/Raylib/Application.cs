using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using R = Raylib_cs.Raylib;
using Raylib_cs;

namespace ClassicChess;

// AI searches and loading screens resume on the thread that owns the raylib context.
internal sealed class GameContext : SynchronizationContext
{
    private readonly ConcurrentQueue<Action> pending = new();
    public override void Post(SendOrPostCallback d, object state) => pending.Enqueue(() => d(state));
    internal void Drain() { while (pending.TryDequeue(out var work)) work(); }
}

internal static class Application
{
    public static readonly List<Form> OpenForms = new();
    public static System.Drawing.Rectangle Area { get; private set; } = new(0, 0, 1280, 800);
    public static bool Dirty = true, KeyboardFocus;
    public static Point Pointer { get; private set; }
    public static ComboBox Dropdown;
    private static readonly GameContext context = new();
    private static Form root;
    private static Bitmap buffer;
    private static Texture2D texture;
    private static bool native;
    private static System.Drawing.Rectangle windowedBounds;
    private static bool windowWasMaximized;
    private static bool unfocused;
    private static Control hover, pressed, lastClick;
    private static long hoverStart, clickedAt;
    private static bool tipVisible;
    private static int generation;
    private static MouseButtons button;
    private static float scale = 1;
    private static Vector2 margin;
    private static Form Top => OpenForms.LastOrDefault(f => f.Visible && !f.PassThrough);

    internal static void Initialize(bool window, bool hidden = false)
    {
        SynchronizationContext.SetSynchronizationContext(context);
        if (!window) return;
        R.SetTraceLogLevel(TraceLogLevel.Warning);
        R.SetConfigFlags(ConfigFlags.ResizableWindow |
            ConfigFlags.AlwaysRunWindow | (hidden ? ConfigFlags.HiddenWindow : 0));
        R.InitWindow(1600, 900, "Chessbound");
        if (!R.IsWindowReady()) throw new InvalidOperationException("Could not create an OpenGL window.");
        native = true;
        if (R.IsWindowFullscreen()) R.ToggleFullscreen();
        SetIcon();
        FitWindow();
        R.SetExitKey(KeyboardKey.Null);
        R.SetTargetFPS(60);
    }

    private static void FitWindow()
    {
        int monitor = R.GetCurrentMonitor();
        var origin = R.GetMonitorPosition(monitor);
        int availableWidth = R.GetMonitorWidth(monitor) - 48;
        int availableHeight = R.GetMonitorHeight(monitor) - 100;
        int width = availableWidth >= 1920 && availableHeight >= 1080 ? 1920 :
            availableWidth >= 1600 && availableHeight >= 900 ? 1600 :
            Math.Min(availableWidth/16,availableHeight/9)*16;
        int height = width/16*9;
        R.SetWindowMinSize(770, 590);
        R.SetWindowSize(width, height);
        R.SetWindowPosition((int)origin.X + (R.GetMonitorWidth(monitor) - width) / 2,
            (int)origin.Y + (R.GetMonitorHeight(monitor) - height) / 2);
    }
    internal static void Shutdown()
    {
        if (!native) return;
        if (buffer != null) { R.UnloadTexture(texture); buffer.Dispose(); buffer = null; }
        R.CloseWindow();
        native = false;
    }

    internal static void Run(ChessWindow window)
    {
        root = window;
        R.SetWindowTitle(window.Text);
        Resize();
        window.Show();
        while (window.Visible) Frame();
        root = null;
    }

    private static void SetIcon()
    {
        using var source = GameFiles.Open("Menu/chess-icon.png");
        using var data = new System.IO.MemoryStream();
        source.CopyTo(data);
        var icon = R.LoadImageFromMemory(".png", data.ToArray());
        try { R.SetWindowIcon(icon); }
        finally { R.UnloadImage(icon); }
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);

    private static unsafe void ReleaseTopmost()
    {
        // The native borderless toggle can leave WS_EX_TOPMOST set even after raylib clears its flag.
        const uint NoSize = 1, NoMove = 2, NoActivate = 16;
        const int NotTopmost = -2;
        R.ClearWindowState(ConfigFlags.TopmostWindow);
        SetWindowPos((nint)R.GetWindowHandle(), NotTopmost, 0, 0, 0, 0, NoSize | NoMove | NoActivate);
    }

    internal static void SetDisplay(Form window, DisplayMode previous, DisplayMode mode, System.Drawing.Rectangle restored)
    {
        if (!native)
        {
            window.Bounds = mode == DisplayMode.Windowed ? restored : Area;
            return;
        }

        int monitor = R.GetCurrentMonitor();
        var origin = R.GetMonitorPosition(monitor);
        if (previous == DisplayMode.Windowed)
        {
            windowWasMaximized = R.IsWindowMaximized();
            if (windowWasMaximized) R.RestoreWindow();
            var position = R.GetWindowPosition();
            windowedBounds = new((int)position.X, (int)position.Y, R.GetScreenWidth(), R.GetScreenHeight());
        }
        // Keep the desktop video mode active so notifications and Alt+Tab never switch resolution.
        if (previous == DisplayMode.Fullscreen) R.ToggleBorderlessWindowed();
        if (previous == DisplayMode.Borderless)
        {
            R.ClearWindowState(ConfigFlags.UndecoratedWindow);
            R.SetWindowState(ConfigFlags.ResizableWindow);
        }
        if (mode == DisplayMode.Fullscreen)
        {
            R.ToggleBorderlessWindowed();
            ReleaseTopmost();
        }
        else if (mode == DisplayMode.Borderless)
        {
            R.ClearWindowState(ConfigFlags.ResizableWindow);
            R.SetWindowState(ConfigFlags.UndecoratedWindow);
            R.SetWindowSize(R.GetMonitorWidth(monitor), R.GetMonitorHeight(monitor));
            R.SetWindowPosition((int)origin.X, (int)origin.Y);
        }
        else
        {
            R.SetWindowSize(windowedBounds.Width, windowedBounds.Height);
            R.SetWindowPosition(windowedBounds.X, windowedBounds.Y);
            if (windowWasMaximized) R.MaximizeWindow();
        }
        ResetPointer();
        Resize();
    }

    private static void Resize()
    {
        if (root == null || root.IsDisposed || OpenForms.Any(f => f is PixelDialog)) return;
        int w = R.GetScreenWidth(), h = R.GetScreenHeight();
        if (w < 1 || h < 1) return;
        Area = new(0, 0, Math.Max(root.MinimumSize.Width, w), Math.Max(root.MinimumSize.Height, h));
        root.Bounds = Area;
    }

    internal static void ResetPointer()
    {
        generation++;
        Dropdown = null;
        if (hover != null && !hover.IsDisposed) hover.SetHover(false);
        hover = pressed = lastClick = null;
        button = MouseButtons.None;
        tipVisible = false;
        Dirty = true;
    }

    public static void DoEvents()
    {
        context.Drain();
        Timer.Poll();
    }

    internal static void Frame()
    {
        DoEvents();
        if (!native) { Thread.Sleep(1); return; }
        Resize();
        if (Top == null) return;
        // A fixed-size dialog can be larger than the current window. Scale the entire scene,
        // keeping hit testing and rendering in the same logical coordinates.
        var scene = Area;
        foreach (var form in OpenForms)
            if (form.Visible && !form.PassThrough) scene = System.Drawing.Rectangle.Union(scene, form.Bounds);
        scale = Math.Min(R.GetScreenWidth() / (float)scene.Width, R.GetScreenHeight() / (float)scene.Height);
        if (scale <= 0 || R.IsWindowMinimized()) { R.PollInputEvents(); Thread.Sleep(20); return; }
        margin = new((R.GetScreenWidth() - scene.Width * scale) / 2, (R.GetScreenHeight() - scene.Height * scale) / 2);
        Present(scene);
        var mouse = (R.GetMousePosition() - margin) / scale;
        var point = new Point((int)mouse.X + scene.X, (int)mouse.Y + scene.Y);
        Input(point);
    }

    // Only copy an already presented frame. Rendering the old board again here
    // would mix its controls with the next round's game state.
    internal static Bitmap Snapshot(Form owner)
    {
        if (!native || buffer == null || buffer.Size != owner.ClientSize || owner != root) return null;
        var copy = new Bitmap(buffer.Width, buffer.Height);
        using var g = Graphics.FromImage(copy);
        g.DrawImageUnscaled(buffer, 0, 0);
        return copy;
    }

    private static unsafe void Present(System.Drawing.Rectangle scene)
    {
        if (buffer?.Size != scene.Size)
        {
            if (buffer != null) { R.UnloadTexture(texture); buffer.Dispose(); }
            buffer = new Bitmap(scene.Width, scene.Height);
            texture = R.LoadTextureFromImage(new Image
            {
                Width = scene.Width,
                Height = scene.Height,
                Mipmaps = 1,
                Format = PixelFormat.UncompressedR8G8B8A8,
                Data = buffer.Pixels.GetPixels().ToPointer()
            });
            Dirty = true;
        }
        if (Dirty)
        {
            Dirty = false;
            using var g = Graphics.FromImage(buffer);
            g.Clear(System.Drawing.Color.FromArgb(18, 19, 47));
            g.TranslateTransform(-scene.Left, -scene.Top);
            // A full page completely covers the game and its animated menu.
            int first = OpenForms.FindLastIndex(f => f.Visible && f.Opacity == 1 && f.Bounds.Contains(scene) && f is PixelDialog or LoadingScreen);
            // The opaque checkers panel hides most of the animated menu and dim
            // layer. Preserve the moving edges without repainting the covered area.
            int panel = OpenForms.FindLastIndex(f => f is CheckersWindow && f.Visible && f.Opacity == 1);
            for (int i = Math.Max(0, first); i < OpenForms.Count; i++)
            {
                var form = OpenForms[i];
                if (!form.Visible || form.Opacity <= 0) continue;
                var state = g.Save();
                if (i < panel)
                    g.Canvas.ClipRect(Graphics.Rect(OpenForms[panel].Bounds), SkiaSharp.SKClipOperation.Difference);
                g.TranslateTransform(form.Left, form.Top);
                if (form is LoadingScreen cover && cover.DrawSnapshot(g))
                {
                    g.Restore(state);
                    continue;
                }
                if (form.SolidOverlay)
                {
                    using var fill = new SolidBrush(System.Drawing.Color.FromArgb((int)(255 * form.Opacity), form.BackColor));
                    g.FillRectangle(fill, form.ClientRectangle);
                    g.Restore(state);
                    continue;
                }
                if (form.Opacity < 1)
                {
                    using var paint = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.White.WithAlpha((byte)(255 * form.Opacity)) };
                    g.Canvas.SaveLayer(paint);
                }
                var covered = i < panel ? OpenForms[panel].Bounds : System.Drawing.Rectangle.Empty;
                covered.Offset(-form.Left, -form.Top);
                form.Render(g, covered);
                g.Restore(state);
            }
            Dropdown?.DrawPopup(g);
            if (tipVisible && !string.IsNullOrEmpty(hover?.Tip)) DrawTip(g);
            R.UpdateTexture(texture, buffer.Pixels.GetPixels().ToPointer());
        }
        R.BeginDrawing();
        R.ClearBackground(new Raylib_cs.Color(21, 13, 32, 255));
        R.DrawTextureEx(texture, margin, 0, scale, Raylib_cs.Color.White);
        R.EndDrawing();
    }

    private static void DrawTip(Graphics g)
    {
        var size = TextRenderer.MeasureText(hover.Tip, Font.Default, new Size(330, 0), TextFormatFlags.WordBreak);
        var box = new System.Drawing.Rectangle(Math.Clamp(Pointer.X + 10, 0, Area.Width - size.Width - 18),
            Math.Max(0, Math.Min(Pointer.Y + 22, Area.Height - size.Height - 14)), size.Width + 16, size.Height + 12);
        using var fill = new SolidBrush(Royal.Tile);
        using var edge = new Pen(BattleArt.Gold);
        g.FillRectangle(fill, box);
        g.DrawRectangle(edge, box);
        TextRenderer.DrawText(g, hover.Tip, Font.Default, System.Drawing.Rectangle.Inflate(box, -7, -5), BattleArt.Ink, TextFormatFlags.WordBreak);
    }

    private static readonly Keys[] repeatKeys = [Keys.Back, Keys.Delete, Keys.Left, Keys.Right, Keys.Up, Keys.Down];
    private static void Input(Point p)
    {
        var form = Top;
        if (form == null) return;
        if (R.WindowShouldClose()) { form.Close(); return; }
        if (!R.IsWindowFocused())
        {
            if (!unfocused) ResetPointer();
            unfocused = true;
            return;
        }
        unfocused = false;
        if (R.IsFileDropped())
        {
            var files = R.GetDroppedFiles();
            if (form is MusicWindow music) music.ImportFiles(files);
            if (form is MusicPicker picker) picker.AcceptFiles(files);
            return;
        }
        int frame = generation;
        foreach (var key in repeatKeys)
            if (R.IsKeyPressedRepeat((KeyboardKey)key)) form.Dispatch(key, false);
        bool ctrl = R.IsKeyDown(KeyboardKey.LeftControl) || R.IsKeyDown(KeyboardKey.RightControl);
        for (int k = R.GetKeyPressed(); k != 0; k = R.GetKeyPressed())
        {
            if (Dropdown != null && k == (int)Keys.Escape) { Dropdown = null; Dirty = true; continue; }
            if (ctrl && form.ActiveControl is TextBox field)
            {
                if (k == 'V') field.Input(R.GetClipboardText_() ?? "");
                if (k == 'A') { field.Select(0, field.TextLength); Dirty = true; }
                if (k == 'C') R.SetClipboardText(field.Text);
            }
            KeyboardFocus = true;
            form.Dispatch((Keys)k, R.IsKeyDown(KeyboardKey.LeftShift) || R.IsKeyDown(KeyboardKey.RightShift));
            if (frame != generation || Top != form) return;
        }
        for (int c = R.GetCharPressed(); c != 0; c = R.GetCharPressed())
            if (!ctrl && form.ActiveControl is TextBox text && text.CanFocus && c <= char.MaxValue) text.Input(((char)c).ToString());
        bool left = R.IsMouseButtonPressed(MouseButton.Left), right = R.IsMouseButtonPressed(MouseButton.Right);
        if (Dropdown != null && (left || right))
        {
            var list = Dropdown;
            Dropdown = null;
            if (list.Popup.Contains(p)) list.SelectedIndex = (p.Y - list.Popup.Y) / list.ItemHeight;
            Dirty = true;
            return;
        }
        var down = left ? MouseButtons.Left : right ? MouseButtons.Right : MouseButtons.None;
        bool up = R.IsMouseButtonReleased(button == MouseButtons.Right ? MouseButton.Right : MouseButton.Left);
        PointerInput(form, p, down, up, (int)(R.GetMouseWheelMove() * 120));
    }

    internal static void PointerInput(Form form, Point point, MouseButtons down, bool up, int wheel)
    {
        bool moved = Pointer != point;
        Pointer = point;
        var target = form.Hit(point);
        long now = Environment.TickCount64;
        if (target != hover || moved)
        {
            if (tipVisible) { tipVisible = false; Dirty = true; }
            hoverStart = now;
        }
        if (target != hover)
        {
            if (hover != null && !hover.IsDisposed) hover.SetHover(false);
            hover = target;
            hover?.SetHover(true);
            if (native) R.SetMouseCursor(hover?.Cursor == Cursors.Hand ? MouseCursor.PointingHand : MouseCursor.Arrow);
        }
        if (!tipVisible && now - hoverStart > 500 && !string.IsNullOrEmpty(hover?.Tip)) { tipVisible = true; Dirty = true; }
        MouseEventArgs Args(Control c, int clicks = 1)
        {
            var p = c.PointToClient(point);
            return new(button, clicks, p.X, p.Y, wheel);
        }
        if (moved || wheel != 0)
        {
            var recipient = pressed ?? target;
            if (recipient?.Enabled == true) recipient.Motion(Args(recipient));
        }
        if (down != MouseButtons.None && target?.Enabled == true)
        {
            KeyboardFocus = false;
            pressed = target;
            button = down;
            pressed.Press(Args(pressed));
        }
        if (up && pressed != null)
        {
            var c = pressed;
            pressed = null;
            int count = c == lastClick && now - clickedAt < 350 ? 2 : 1;
            lastClick = c;
            clickedAt = now;
            var args = Args(c, count);
            button = MouseButtons.None;
            if (!c.IsDisposed) c.Release(args, c == target);
            Dirty = true;
        }
    }
}
