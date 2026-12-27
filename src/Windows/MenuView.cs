using System;
using System.Diagnostics;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed class MenuView : Panel
{
    private readonly Timer timer = new() { Interval = 16 };
    private readonly Stopwatch clock = new();
    private readonly RoyalCopy warning = new("", 16, Gold, 0);
    private readonly RunLeaderboard leaderboard = new();
    private readonly PixelButton resume, start, classic, exit, settings, guide, completed, profile, achievements, checkers;
    private PixelButton language;
    private Bitmap backdrop;
    private bool canResume, ambient = true, decoration = true, icons = true, transitions = true;
    private string profileName, resumeText;
    private Rectangle panel, logo;
    private Point ruby;
    private int unit;

    internal static readonly string[] GuideIcon = DialogArt.Book;
    internal static readonly string[] GearIcon = DialogArt.Gear;
    internal static readonly string[] ProfileIcon = ["...###...", "..#####..", "..#####..", "...###...", ".........", ".#######.", "#########", "#########"];
    private static readonly string[] Globe = ["..####..", ".#.##.#.", "#..##..#", "########", "#..##..#", "#..##..#", ".#.##.#.", "..####.."];
    private static readonly string[] Play = ["##......", "####....", "######..", "########", "######..", "####....", "##......"];

    public MenuView(PixelButton resume, PixelButton start, PixelButton classic, PixelButton exit, PixelButton settings,
        PixelButton guide, PixelButton completed, PixelButton profile, PixelButton achievements, PixelButton checkers)
    {
        Dock = DockStyle.Fill;
        this.resume = resume;
        this.start = start;
        this.classic = classic;
        this.exit = exit;
        this.settings = settings;
        this.guide = guide;
        this.completed = completed;
        this.profile = profile;
        this.achievements = achievements;
        this.checkers = checkers;
        checkers.AccessibleDescription = Lang.Get("Постоянные улучшения за шашки");
        foreach (var b in new[] { resume, start, classic, achievements, checkers, completed, guide, profile, settings, exit })
        {
            b.RoyalPaint = (g, r, _) => PaintAction(g, r, b);
            Controls.Add(b);
        }
        Controls.AddRange([warning, leaderboard]);
        timer.Tick += delegate { Invalidate(); };
    }

    public PixelButton AddLanguageButton(EventHandler click, string caption)
    {
        language = new PixelButton(Lang.Code.ToUpperInvariant(), Royal.Panel) { AccessibleName = caption, InlineGlyph = Globe };
        language.RoyalPaint = (g, r, _) => PaintAction(g, r, language);
        language.Click += click;
        Controls.Add(language);
        LayoutButtons();
        return language;
    }

    public void SetState(bool canResume, string saveMessage, bool ready = true, string profileName = null, bool progressReady = false, string resumeText = null)
    {
        this.canResume = canResume;
        this.profileName = profileName;
        this.resumeText = resumeText;
        resume.Visible = canResume;
        resume.AccessibleDescription = resumeText ?? Lang.Get("Выбрать сохранённую партию");
        warning.Text = saveMessage;
        warning.Visible = !string.IsNullOrEmpty(saveMessage);
        start.Enabled = classic.Enabled = completed.Enabled = ready;
        achievements.Enabled = checkers.Enabled = progressReady;
        profile.AccessibleDescription = profileName == null ? Lang.Get("Создать или выбрать профиль") : Lang.Get("Активный профиль: ") + profileName;
        LayoutButtons();
        if (canResume) resume.Focus();
        else if (ready) start.Focus();
        else profile.Focus();
    }

    internal void UpdateLeaderboard(PlayerProfiles profiles, MatchArchive archive) => leaderboard.Load(profiles, archive);

    internal void SetGraphics(bool animate, bool background, bool showIcons, bool smooth)
    {
        ambient = animate;
        transitions = smooth;
        if (decoration != background || icons != showIcons) ResetBackdrop();
        icons = showIcons;
        decoration = background;
        UpdateMotion();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        UpdateMotion();
    }

    private void UpdateMotion()
    {
        timer.Enabled = Visible && ambient && SystemInformation.IsMenuAnimationEnabled;
        if (timer.Enabled) clock.Start(); else clock.Stop();
        Invalidate(true);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (resume != null) LayoutButtons();
    }

    private void LayoutButtons()
    {
        if (Width < 400 || Height < 330) return;
        unit = Math.Clamp(Math.Min(Height / 52, Width / 82), 10, 30);
        int edge = Math.Clamp(unit, 12, 24), gap = Math.Max(7, unit * 2 / 3);
        int pad = unit + unit / 3;
        int button = Math.Clamp(Height * 59 / 1080, 38, 78);
        int width = Math.Min(Width - 2 * (edge + gap + 160), Math.Clamp(Width * 41 / 100, 350, Math.Max(350, Height * 84 / 100)));
        int half = (width - 2 * pad - gap) / 2;
        int inner = 2 * half + gap;
        int mode = Math.Min(half * 31 / 100 + button, Height * 17 / 100);
        int main = button * 7 / 5;
        int total = 2 * pad + mode + 3 * button + 4 * gap + (canResume ? main + gap : 0);
        int top = Height * 56 / 100 - total / 2;
        int x = (Width - inner) / 2;
        panel = new(x - pad, top, inner + 2 * pad, total);
        int sideWidth = Math.Min(x - pad - edge - gap, Height * 43 / 100);
        int sideHeight = Math.Clamp(Height * 46 / 100, 320, 610);
        leaderboard.SetBounds(edge, top + (total - sideHeight) / 2, sideWidth, sideHeight);
        int y = top + pad;
        resume.SetBounds(x, y, inner, main);
        if (canResume) y += main + gap;
        start.SetBounds(x, y, half, mode);
        classic.SetBounds(x + half + gap, y, half, mode);
        y += mode + gap;
        achievements.SetBounds(x, y, half, button);
        checkers.SetBounds(x + half + gap, y, half, button);
        y += button + gap;
        completed.SetBounds(x, y, inner, button);
        y += button + 2 * gap;
        guide.SetBounds(x, y, button, button);
        profile.SetBounds(guide.Right + gap, y, button, button);
        settings.SetBounds(profile.Right + gap, y, button, button);
        exit.SetBounds(settings.Right + gap, y, inner - 3 * (button + gap), button);
        int langH = Math.Clamp(Height / 22, 36, 56);
        language?.SetBounds(Width - edge - langH * 2, Height - edge - langH, langH * 2, langH);
        warning.Bounds = new(x, panel.Bottom + gap, inner, Math.Clamp(Height - panel.Bottom - 2 * gap, 26, button + gap));
        int logoWidth = Math.Min(Width * 60 / 100, Height);
        logo = new((Width - logoWidth) / 2, top * 40 / 100, logoWidth, top * 40 / 100);
        ResetBackdrop();
    }

    private void ResetBackdrop()
    {
        backdrop?.Dispose();
        backdrop = null;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (panel.IsEmpty) return;
        if (backdrop == null)
        {
            backdrop = new Bitmap(Width, Height);
            using (var frame = Graphics.FromImage(backdrop)) DrawBackdrop(frame);
            backdrop.Pixels.SetImmutable();
        }
        e.Graphics.DrawImageUnscaled(backdrop, 0, 0);
        var g = e.Graphics;
        double t = timer.Enabled ? clock.Elapsed.TotalSeconds : 0;
        var state = g.Save();
        if (timer.Enabled)
        {
            float opening = 1 - UiMotion.Ease((float)t / .65f);
            g.TranslateTransform(0, (float)Math.Sin(t*1.65)*unit*.12f - opening*unit*.65f);
        }
        DrawLogo(g);
        if (timer.Enabled) DrawLights(g,t);
        g.Restore(state);
        if (timer.Enabled && decoration) DrawCourtLights(g,t);
    }

    private void DrawBackdrop(Graphics g)
    {
        g.Clear(Night);
        if (decoration)
        {
            int w = Math.Clamp((int)Math.Round((double)Width * RoyalCourt.Height / Height), 256, 1280);
            using var scene = new Bitmap(w, RoyalCourt.Height);
            using (var pixels = Graphics.FromImage(scene))
            {
                var gem = new RoyalCourt(pixels, w, panel.X * w / Width).Paint();
                ruby = new(gem.X * Width / w, gem.Y * Height / RoyalCourt.Height);
            }
            g.DrawImage(scene, ClientRectangle, 0, 0, w, RoyalCourt.Height, GraphicsUnit.Pixel);
        }
        var shadow = Rectangle.Inflate(panel, 3, 3);
        shadow.Offset(0, unit / 3);
        Box(g, shadow, Color.FromArgb(155, Night), 5);
        Royal.Frame(g, panel, unit, RGB(0x29152f));
        Box(g, new(guide.Left, (guide.Top + completed.Bottom) / 2, completed.Width, 1), Royal.Border);
        if (!string.IsNullOrEmpty(profileName))
        {
            int x = Width - panel.X / 2;
            int y = Height * 84 / 100;
            var slot = new Rectangle(x - panel.X * 38 / 100, y, panel.X * 76 / 100, unit * 5 / 2);
            if (!decoration)
                RoyalMedal.Draw(g, new Rectangle(Width - panel.X, Height / 3, panel.X, Height / 3), (int)Kind.Knight, Gold, true);
            Box(g, slot, Color.FromArgb(218, Night), 3);
            int k = Math.Max(3, unit / 3);
            foreach (int d in new[] { -1, 1 }) Star(g, x + d * (slot.Width / 2 - k), y + slot.Height / 2, k, Gold, true);
            Title(g, profileName, Rectangle.Inflate(slot, -unit, -4), Math.Max(unit, 12), Ink);
        }
        if (!string.IsNullOrEmpty(warning.Text)) Box(g, warning.Bounds, Royal.Panel, 4, Royal.Rose);
    }

    private void DrawLogo(Graphics g)
    {
        int cx = Width / 2, cy = logo.Top * 56 / 100;
        int k = Math.Max(2, Math.Min(logo.Width / 170, cy / 9));
        for (int d = -1; d <= 1; d += 2)
        {
            int x = cx + d * 14 * k;
            Box(g, new(d == 1 ? x : x - 20 * k, cy, 20 * k, Math.Max(1, k / 3)), RGB(0xc58859));
            Star(g, x, cy, 2 * k, Gold, true);
            Star(g, cx + d * 36 * k, cy, k, Gold, true);
        }
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.ScaleTransform(k, k);
        using var brush = new SolidBrush(RGB(0x8f3948));
        Point[] crown = [new(-10, -4), new(-5, 0), new(0, -6), new(5, 0), new(10, -4), new(8, 4), new(-8, 4)];
        g.FillPolygon(brush, crown);
        g.TranslateTransform(0, -1);
        brush.Color = Gold; g.FillPolygon(brush, crown);
        Box(g, new(-8, 5, 16, 2), RGB(0xffbc5b));
        Box(g, new(-8, 5, 13, 1), Ink);
        Star(g, 0, 1, 3, RGB(0x9b3159), true);
        Star(g, 0, 0, 1, RGB(0xff97a0), true);
        foreach (int d in new[] { -1, 1 }) Box(g, new(d * 10 - 1, -6, 2, 2), Ink);
        g.Restore(state);

        var r = logo;
        int h = r.Height * 9 / 10;
        int depth = Math.Max(2, unit / 4);
        void Letter(int y, Color colour)
        {
            var line = r; line.Offset(0, y);
            Title(g, "CHESSBOUND", line, h, colour);
        }
        Letter(depth * 3, Night);
        Letter(depth * 2, RGB(0x772444));
        Letter(depth, RGB(0xb65b43));
        Letter(0, RGB(0xffbe61));
        var clip = g.Save();
        g.SetClip(new(r.Left, r.Top, r.Width, r.Height * 57 / 100));
        Letter(0, RGB(0xffdc8c));
        g.SetClip(new(r.Left, r.Top, r.Width, r.Height * 24 / 100));
        Letter(0, Ink);
        g.Restore(clip);
    }

    private void DrawLights(Graphics g, double t)
    {
        // A brief gold reflection crosses the lettering, then catches the ruby.
        double phase = t % 9;
        if (phase < 2)
        {
            float x = logo.Left - logo.Height + (float)(phase * .5) * (logo.Width + logo.Height * 2);
            int w = logo.Height / 2;
            var state = g.Save();
            using var stripe = new SkiaSharp.SKPathBuilder();
            stripe.MoveTo(x, logo.Bottom);
            stripe.LineTo(x + w, logo.Top);
            stripe.LineTo(x + 2 * w, logo.Top);
            stripe.LineTo(x + w, logo.Bottom);
            stripe.Close();
            using var mask = stripe.Detach();
            g.Canvas.ClipPath(mask);
            Title(g, "CHESSBOUND", logo, logo.Height * 9 / 10, Color.FromArgb(110, 255, 255, 235));
            g.Restore(state);
        }
        int cy = logo.Top * 56 / 100;
        float glow = (float)(.5+.5*Math.Cos(t*2.35));
        UiMotion.Glow(g,Width/2,cy,Math.Max(12,cy),Gold,.10f+.12f*glow);
        int k = Math.Max(2, Math.Min(logo.Width / 170, cy / 9));
        if (phase < 1.65)
        {
            float p = UiMotion.Ease((float)phase / 1.65f);
            for (int d=-1;d<=1;d+=2)
                UiMotion.Trace(g,new(Width/2+d*36*k,cy),new(Width/2+d*10*k,cy-5*k),Math.Max(1,k/2),p,Gold);
        }
        for (int i = 0; i < 6; i++)
        {
            int d = (i & 1) == 0 ? -1 : 1;
            double shine = .5 + .5 * Math.Sin(t * 1.65 + i * 2.35);
            int size = (int)((.22 + .56 * shine) * unit);
            int x = Width / 2 + d * (i < 2 ? logo.Width * 51 / 100 : i < 4 ? logo.Width * 42 / 100 : logo.Width * 22 / 100);
            int y = logo.Y + (i < 2 ? logo.Height * 2 / 3 : i < 4 ? -unit / 3 : logo.Height + unit);
            Star(g, x, y, size, Color.FromArgb(90 + (int)(165 * shine), Ink));
        }
    }

    private void DrawCourtLights(Graphics g, double t)
    {
        float glint = UiMotion.Pulse((float)(t%9-2)/1.2f);
        UiMotion.Glow(g,ruby.X,ruby.Y,unit*3,RGB(0xff4865),.19f+.48f*glint);
        if (glint > 0) Star(g,ruby.X,ruby.Y,(int)(unit*glint),Color.FromArgb((int)(230*glint),Ink));
        for (int i=0;i<2;i++)
        {
            float phase = (float)((t+4.4*i)%10.7)/1.3f;
            int x = i == 0 ? Width-panel.X/4 : panel.X*9/10;
            UiMotion.Trace(g,new(x,Height/14),new(x-panel.X/2,Height/4),Math.Max(1,unit/6),phase,Ink);
        }
        for (int i = 0; i < 34; i++)
        {
            double travel = (t / (7 + i % 9) + i * .381966) % 1;
            int x = (int)(panel.Left * (.10 + (i * 29 % 79) / 100.0) + Math.Sin(t * .63 + i) * unit * .65);
            if ((i & 1) != 0) x = Width - x;
            int y = (int)(Height * (.82 - .68 * travel));
            int alpha = (int)(Math.Sin(travel * Math.PI) * 180);
            int p = Math.Max(1, unit / (i % 3 == 0 ? 4 : 6));
            Box(g, new(x, y, p, p), Color.FromArgb(alpha, Gold));
        }
    }

    private void LightPreview(Graphics g, Rectangle image, bool road, float hover)
    {
        float t = (float)(clock.Elapsed.TotalSeconds % 600);
        int cx = image.X+image.Width*(road ? 71 : 50)/100;
        int cy = image.Y+image.Height*(road ? 34 : 32)/100;
        float light = .2f + .07f*MathF.Sin(2.4f*t) + .24f*hover;
        UiMotion.Glow(g,cx,cy,image.Height/2,road ? Gold : RGB(0xc2a8ff),light);
        for (int i=0;i<(road ? 1 : 2);i++)
        {
            int x = image.X+image.Width*(road ? 47 : i==0 ? 20 : 80)/100;
            int y = image.Y+image.Height*(road ? 62 : 42)/100;
            UiMotion.Glow(g,x,y,image.Height/4,RGB(0xff742a),.46f+.13f*MathF.Sin(11*t+i)+hover*.16f);
            for (int j=0;j<5;j++)
            {
                float p = (t*(.64f+.08f*j)+.36f*j+.21f*i)%1;
                int drift = (int)(unit*.36f*MathF.Sin(t*2+j)*p);
                int s = Math.Max(1,unit/7);
                Box(g,new(x+drift,y-(int)(image.Height*p*.36f),s,s),
                    Color.FromArgb((int)(235*UiMotion.Pulse(p)),Gold));
            }
        }
    }

    private void PaintAction(Graphics g, Rectangle bounds, PixelButton b)
    {
        bool focus = b.Focused && Application.KeyboardFocus;
        float hover = focus ? 1 : transitions ? b.HoverAmount : b.ClientRectangle.Contains(b.PointToClient(Application.Pointer)) ? 1 : 0;
        if (!b.Enabled) hover = 0;
        int press = transitions ? (int)(b.PressAmount * Math.Max(2, unit / 4)) : 0;
        bool mode = b == start || b == classic;
        bool primary = b == resume || b == profile && !start.Enabled && b.Enabled;
        int drop = Math.Max(3, unit / 4);
        var r = Rectangle.Inflate(bounds, -2, -1);
        r.Y += press;
        r.Height -= drop;
        Color face = primary ? RGB(0xeeb15b) : b == exit ? RGB(0x682b46) : mode ? b == start ? RGB(0x77294a) : RGB(0x413672) :
            b == completed ? RGB(0x422348) : RGB(0x502956);
        Color accent = primary ? RGB(0xffe6a8) : b == exit ? RGB(0xce6381) : mode ? b == start ? RGB(0xfb9780) : RGB(0xc0adff) : Royal.Border;
        if (!b.Enabled) { face = RGB(0x302038); accent = RGB(0x593950); }
        var shadow = r; shadow.Y = drop + 1;
        Box(g, shadow, RGB(0x10091b), 4);
        Box(g, r, face, 4, hover > .4f ? Gold : accent, Math.Max(1, unit / 10));
        Color ink = !b.Enabled ? RGB(0xae8da8) : primary ? Night : Ink;
        int n = Math.Max(12, unit);
        if (mode)
        {
            int h = r.Height * 65 / 100;
            var image = new Rectangle(r.X + 3, r.Y + 3, r.Width - 6, h - 3);
            var state = g.Save(); g.SetClip(image);
            var zoom = Rectangle.Inflate(image, (int)(hover * unit * .65), (int)(hover * unit * .23));
            Royal.Art(g, zoom, b == start ? Royal.Road : Royal.Hall, false);
            if (timer.Enabled && b.Enabled) LightPreview(g,zoom,b==start,hover);
            if (!b.Enabled) Box(g, image, Color.FromArgb(146, Night));
            g.Restore(state);
            Box(g, new(r.X + 2, r.Y + h, r.Width - 4, 1), accent);
            Title(g, b.Text, new(r.X, r.Y + h, r.Width, r.Height - h), n + 3, ink);
        }
        else if (b == resume)
        {
            if (icons) RoyalDialog.Glyph(g, Play, Royal.Part(r, 4, 26, 8, 48), Night);
            if (resumeText == null) Title(g, b.Text, Royal.Part(r, 14, 0, 72, 100), n + 4, Night);
            else
            {
                Title(g, b.Text, Royal.Part(r, 14, 5, 72, 53), n + 2, Night);
                Title(g, resumeText, Royal.Part(r, 8, 56, 84, 38), Math.Max(9, n - 5), RGB(0x552437));
            }
        }
        else if (b.CenteredGlyph != null)
        {
            int side = r.Height * 55 / 100;
            var state = g.Save();
            g.TranslateTransform(b.Width/2f,r.Y+r.Height/2f);
            if (transitions) g.RotateTransform(b==settings ? 45*hover : -8*UiMotion.Pulse(hover));
            RoyalDialog.Glyph(g, b.CenteredGlyph, new(-side/2,-side/2,side,side), ink);
            g.Restore(state);
        }
        else
        {
            string[] glyph = b == achievements ? DialogArt.Trophy : b == checkers ? DialogArt.Token : b.InlineGlyph;
            bool show = icons && glyph != null;
            int w = show ? r.Height * 3 / 4 : 0;
            if (show)
            {
                int side = r.Height * 57 / 100;
                RoyalDialog.Glyph(g, glyph, new(r.X + (w - side) / 2 + unit / 4, r.Y + (r.Height - side) / 2, side, side),
                    !b.Enabled ? ink : b == exit ? Royal.Rose : b == language ? Ink : Gold);
            }
            Title(g, b.Text, new(r.X + w, r.Y, r.Width - w - (b == language ? 4 : w), r.Height),
                b == language ? Math.Max(11, n - 3) : n, ink);
        }
        if (hover > 0)
        {
            if (transitions) UiMotion.Shine(g,Rectangle.Inflate(r,-3,-3),hover,Ink,54);
            Box(g, r, Color.FromArgb((int)(hover * 40), 255, 229, 169), 4);
            using var corners = new SolidBrush(Color.FromArgb((int)(hover * 255), Gold));
            PixelArt.Corners(g, r, corners, Math.Max(5, unit * 2 / 3));
            if (mode)
            {
                int y = r.Top + r.Height * 82 / 100;
                int offset = (int)(r.Width * (.08 + .05 * hover));
                foreach (int x in new[] { r.Left + offset, r.Right - offset }) Star(g, x, y, Math.Max(3, unit / 3), corners.Color, true);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Dispose(); backdrop?.Dispose(); }
        base.Dispose(disposing);
    }
}
