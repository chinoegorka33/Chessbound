using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

// One repaint timer per scene. A hidden layer never intercepts input or keeps rendering.
internal sealed class MotionLayer : Control
{
    private readonly Timer timer = new() { Interval = 16 };
    private long until;
    private bool ambient;
    internal override bool PassThrough => true;
    internal bool Ambient => ambient && Visible;
    internal long Now => UiMotion.Now;

    internal MotionLayer()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.Transparent;
        timer.Tick += delegate
        {
            if (Now >= until)
            {
                timer.Interval = 30;
                if (!Ambient) timer.Stop();
            }
            Invalidate();
        };
    }

    internal void SetAmbient(bool enabled)
    {
        ambient = enabled && SystemInformation.IsMenuAnimationEnabled;
        timer.Enabled = Visible && (ambient || Now < until);
        Invalidate();
    }

    internal long Age(long start) => start < 0 ? -1 : Now - start;

    internal long Play(int duration, GraphicEffects effect = GraphicEffects.Transitions)
    {
        if (!Visible || !SystemInformation.IsMenuAnimationEnabled || !DialogArt.HasGraphic(this, effect)) return -1;
        long start = Now;
        until = Math.Max(until, start + duration);
        timer.Interval = 16;
        timer.Start();
        Invalidate();
        return start;
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible) until = 0;
        timer.Enabled = Ambient;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}

internal static class UiMotion
{
    // Keep animation time independent of the number of frames actually presented.
    internal static long Now => (long)System.Diagnostics.Stopwatch.GetElapsedTime(0).TotalMilliseconds;
    internal static Point Center(Rectangle r) => new(r.X + r.Width/2, r.Y + r.Height/2);

    internal static void Trace(Graphics g, Point a, Point b, int radius, float phase, Color tint)
    {
        if (phase is <= 0 or >= 1) return;
        using var fill = new SolidBrush(tint);
        for (int i = 9; i >= 0; i--)
        {
            float t = phase - i*.022f;
            if (t <= 0) continue;
            int x = a.X + (int)((b.X-a.X)*t), y = a.Y + (int)((b.Y-a.Y)*t);
            int k = Math.Max(1,radius*(10-i)/10);
            fill.Color = Color.FromArgb((int)(210*Pulse(phase)*(10-i)/10), tint);
            g.FillRectangle(fill,x-k,y-k,2*k,2*k);
            if (i != 0) continue;
            Glow(g,x,y,6*k,tint,.65f*Pulse(t));
            Star(g,x,y,(int)(3*k*Pulse(t)),Ink);
        }
    }

    internal static float Ease(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    internal static float Pulse(float t) => t is <= 0 or >= 1 ? 0 : MathF.Sin(t * MathF.PI);

    internal static void Glow(Graphics g, int x, int y, int radius, Color tint, float strength)
    {
        if (strength <= 0 || radius < 1) return;
        var state = g.Save();
        g.TranslateTransform(x-radius,y-radius);
        int alpha = Math.Clamp((int)(255 * strength),0,255);
        using var shader = SkiaSharp.SKShader.CreateRadialGradient(new(radius,radius), radius,
            [(uint)Color.FromArgb(alpha,tint).ToArgb(),(uint)Color.FromArgb(0,tint).ToArgb()],
            SkiaSharp.SKShaderTileMode.Clamp);
        using var paint = new SkiaSharp.SKPaint { Shader = shader };
        g.Canvas.DrawRect(0,0,radius*2,radius*2,paint);
        g.Restore(state);
    }

    internal static void Shine(Graphics g, Rectangle r, float phase, Color color, int alpha = 64)
    {
        if (phase is <= 0 or >= 1 || r.Width < 4) return;
        int w = Math.Max(2, r.Width/8), slant = Math.Min(r.Height/2,r.Width/2);
        int x = r.Left - slant - 2*w + (int)((r.Width+slant+2*w)*phase);
        var saved = g.Save();
        g.SetClip(r);
        using var light = new SolidBrush(Color.FromArgb(alpha,color));
        void Stripe(int left,int width) => g.FillPolygon(light,
            [new(left,r.Bottom),new(left+slant,r.Top),new(left+slant+width,r.Top),new(left+width,r.Bottom)]);
        Stripe(x,w);
        Stripe(x+w*3/2,Math.Max(1,w/4));
        g.Restore(saved);
    }

    // Pixel trails follow short ballistic arcs, expressed in screen-relative units.
    internal static void Sparks(Graphics g, int x, int y, int radius, float age, Color color, int count = 14)
    {
        if (age is < 0 or >= 1) return;
        Glow(g,x,y,radius,color,.45f*(1-age)*(1-age));
        using var brush = new SolidBrush(color);
        for (int i=0;i<count;i++)
        {
            float t = age * (1 + (i*3%7)*.07f);
            if (t >= 1) continue;
            float vx = MathF.Cos(i * 2.4f) * (.55f + i%4*.19f);
            float vy = -.72f - (i*7%11)*.13f;
            int k = Math.Max(1,(int)(radius*.055f*(1-.65f*t)));
            for (int j=2;j>=0;j--)
            {
                float p = Math.Max(0,t-j*.032f);
                int px = x+(int)(vx*radius*p), py = y+(int)(radius*p*(vy+1.5f*p));
                brush.Color = Color.FromArgb((int)(255*(1-t*t)/(1+j)), j==0 && i%3==0 ? Ink : color);
                if (i%4==0 && j==0) Star(g,px,py,2*k,brush.Color);
                else g.FillRectangle(brush,px,py,k,k);
            }
        }
    }

    internal static void Coins(Graphics g, Point from, Point to, int side, long elapsed, int count)
    {
        for (int i=0;i<count;i++)
        {
            float p = (elapsed - i*65)/460f;
            if (p is < 0 or > 1) continue;
            float t = Ease(p);
            int x = from.X+(int)((to.X-from.X)*t);
            float arc = from.Y < 3*side ? 4.5f-i*.35f : -2-i*.45f;
            int y = from.Y+(int)((to.Y-from.Y)*t + arc*side*4*t*(1-t));
            int h = Math.Max(2,(int)(side*MathF.Min(1,5*Pulse(p))));
            int w = Math.Max(2,(int)(h*MathF.Abs(MathF.Cos(p*8+i))));
            Glow(g,x,y,h,Gold,.32f);
            Royal.Art(g,new(x-w/2,y-h/2,w,h),Royal.Coin,false);
            if (w>h/2) Star(g,x-w/3,y-h/3,Math.Max(1,h/6),Ink);
        }
    }
}
