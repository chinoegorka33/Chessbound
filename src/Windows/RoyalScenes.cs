using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

// Work in the atlas's pixel coordinates, leaving the room, counters and anvil stationary.
internal static class RoyalScenes
{
    internal static void Draw(Graphics g, Rectangle area, Rectangle sprite, long ms, long reaction = -1, bool paid = false, float attention = 0)
    {
        if (area.Width <= 0 || area.Height <= 0 || ms < 0 && sprite != Royal.Trader)
        {
            Royal.Art(g, area, sprite);
            return;
        }

        float scale = Math.Min((float)area.Width / sprite.Width, (float)area.Height / sprite.Height);
        var saved = g.Save();
        g.TranslateTransform(area.X + MathF.Round((area.Width - sprite.Width * scale) / 2),
                             area.Y + MathF.Round((area.Height - sprite.Height * scale) / 2));
        g.ScaleTransform(scale, scale);
        var frame = new Rectangle(0, 0, sprite.Width, sprite.Height);
        g.SetClip(frame);
        Royal.Art(g, frame, sprite, false);
        if (sprite == Royal.Trader)
        {
            if (ms >= 0) Merchant(g, ms, reaction, paid, attention);
        }
        else Blacksmith(g, ms, reaction, attention);
        g.Restore(saved);
    }

    private static void Merchant(Graphics g, long ms, long reaction, bool paid, float attention)
    {
        float t = (ms % 125664) * .001f;
        float nod = UiMotion.Pulse(reaction / 480f);
        float smile = paid ? UiMotion.Pulse((reaction-190)/650f) : 0;
        float lift = MathF.Sin(t * 2.2f) * .85f - attention + nod * 2.4f;
        float lean = MathF.Sin(t * 1.15f) * .7f + attention;
        // Mask only the original eye pixels in atlas space. Never move a crop of the room.
        for (int x=51;x<=62;x+=11)
        {
            Box(g,new(x,34,3,3),RGB(0x160e24));
            Box(g,new(x,37,3,3),RGB(0x221632));
        }
        var saved = g.Save();
        g.SetClip(new Rectangle(46,31,24,11));
        g.TranslateTransform(MathF.Round(lean),MathF.Round(lift));
        int blink = (int)(ms % 4250);
        int glance = attention > .4f ? 0 : blink is > 1900 and < 3150 ? 1 : -1;
        for (int x=51;x<=62;x+=11)
        {
            int h = blink is > 3980 and < 4090 ? 1 : 5;
            if (smile > .35f)
            {
                Box(g,new(x-1,36,5,2),Gold);
                Box(g,new(x,35,3,1),Ink);
                Box(g,new(x,37,3,1),RGB(0x160e24));
            }
            else
            {
                Box(g,new(x+glance,35+(5-h)/2,3,h),RGB(0xfff4ae));
                if (h==5) Box(g,new(x+glance,38,3,2),RGB(0xfb9c51));
            }
            UiMotion.Glow(g,x+1,37,5,Gold,.12f+attention*.18f+smile*.3f);
        }
        g.Restore(saved);

        // The coin is a foreground gesture. Lamps and shelves remain still.
        long toss = reaction;
        if (toss is >= 0 and < 940)
        {
            float u = toss/940f;
            int y = 52-(int)((paid && reaction >= 0 ? 88 : 62)*u*(1-u));
            int w = 1+2*(int)MathF.Round(3*MathF.Abs(MathF.Cos(4*MathF.PI*u)));
            int x = 73+(int)MathF.Round(4*UiMotion.Pulse(u));
            UiMotion.Glow(g,x,y,9,Gold,.4f);
            Royal.Art(g,new(x-w/2,y-3,w,7),Royal.Coin,false);
            if (u is > .37f and < .63f) Star(g,x+2,y-2,3,Ink);
        }
        if (paid) UiMotion.Sparks(g,98,53,18,(reaction-300)/650f,Gold,9);
    }

    internal const int Strike = 380;
    private static float Blow(long t)
    {
        if (t<0 || t>=1020) return 0;
        if (t<240) return -.24f*UiMotion.Ease(t/240f);
        if (t<Strike) return -.24f+1.24f*MathF.Pow((t-240)/140f,2);
        if (t<550) return 1-.105f*UiMotion.Pulse((t-Strike)/170f);
        return 1-UiMotion.Ease((t-550)/470f);
    }

    private static void Blacksmith(Graphics g, long ms, long reaction, float attention)
    {
        var dark = RGB(0x150e21);
        // The resting hammer is part of the background atlas. Restore the wall behind its moving head.
        Box(g, new(1, 36, 19, 14), RGB(0x36233b));
        Box(g, new(6, 33, 14, 22), RGB(0x36233b));
        Box(g, new(9, 32, 8, 2), dark);
        Box(g, new(0, 44, 18, 1), dark);
        Box(g, new(0, 45, 18, 1), RGB(0x503147));
        Box(g, new(0, 50, 16, 3), RGB(0x804232));
        Box(g, new(0, 53, 18, 4), dark);
        Box(g, new(16, 39, 6, 9), dark);
        Box(g, new(18, 43, 5, 7), RGB(0x452a3d));
        long idle = ms%3370-1090;
        bool active = reaction is >= 0 and < 1370;
        float blend = active ? UiMotion.Ease(reaction/135f)*(1-UiMotion.Ease((reaction-1160)/210f)) : 0;
        float swing = Blow(idle)*(1-blend)+Blow(reaction)*blend;
        float age = ((active ? reaction : idle)-Strike)/620f;
        float heat = UiMotion.Pulse(age);
        int x = 20 + (int)Math.Round(swing * 13);
        int y = 59 - (int)Math.Round(10 * swing + 2 * attention * (1-swing));
        // Light on the face and apron rises with the fire, then with the impact.
        UiMotion.Glow(g,50,48,31,RGB(0xff7233),.12f+.25f*heat);
        for (int i=0;i<6;i++)
        {
            float p = ((ms+i*293)%(630+40*i))/(630f+40*i);
            int fx = 66+i*7, fy = 55-(int)(p*(i==2 ? 26 : 16));
            int k = (int)(3*UiMotion.Pulse(p));
            if (k==0) continue;
            Box(g,new(fx-k,fy,k*2,55-fy),Color.FromArgb(120,255,158,45));
            Box(g,new(fx,fy-3,k,55-fy),Color.FromArgb(190,255,235,114));
        }
        float clock = (ms%62832)*.001f;
        UiMotion.Glow(g,83,49,32,RGB(0xff9239),.29f+.12f*MathF.Sin(clock*8)+.06f*MathF.Cos(clock*17));
        Box(g, new(12, 57, 14, 9), dark);
        Box(g, new(14, 59, x - 9, 6), RGB(0x43304b));
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(-18 + 108 * swing);
        Box(g, new(-2, -21, 5, 25), dark);
        Box(g, new(-1, -20, 3, 23), RGB(0xac5631));
        Box(g, new(-1, -19, 1, 18), RGB(0xffbd56));
        Box(g, new(-11, -22, 23, 12), dark);
        Box(g, new(-10, -21, 21, 10), RGB(0x473955));
        Box(g, new(-10, -21, 21, 2), RGB(0xeed1a1));
        Box(g, new(-10, -19, 3, 7), RGB(0x897088));
        Box(g, new(-2, -21, 5, 10), RGB(0xb16a4a));
        Box(g, new(-2, -21, 5, 2), RGB(0xffcd4c));
        g.Restore(state);
        Box(g, new(x - 6, y - 4, 12, 8), dark);
        Box(g, new(x - 5, y - 3, 10, 6), RGB(0xa94e31));
        Box(g, new(x - 5, y - 3, 10, 2), RGB(0xffc17b));
        Box(g, new(x - 3, y, 8, 2), RGB(0xd5733c));

        for (int i = 0; i < 8; i++)
        {
            double phase = (ms + 179 * i) % 1300 / 1300.0;
            int fx = 76 + i * 3 + (int)(2 * Math.Sin(phase * 7 + i));
            int fy = 55 - (int)(phase * (18 + i % 3 * 6));
            Box(g, new(fx, fy, 1, 2), phase > .75 ? RGB(0xe66326) : Gold);
        }
        if (age is < 0 or >= 1) return;
        int reach = active ? 39 : 25;
        UiMotion.Sparks(g,51,60,reach,age,Gold,active ? 22 : 11);
        UiMotion.Glow(g,54,60,reach,RGB(0xff7222),.6f*(1-age));
        if (age<.32f) Star(g,51,60,(int)((active ? 15 : 9)*(1-age/.32f)),Ink);
        Box(g,new(48,60,28,2),Color.FromArgb((int)(255*(1-age)),Ink));
    }
}
