using System;
using System.Drawing;
using SkiaSharp;
using static ClassicChess.BattleArt;

namespace ClassicChess;

// Artwork only. Captions, ranks, prices and states come from the live game.
internal static class Royal
{
    internal static readonly Color Panel = RGB(0x301837), Border = RGB(0x805078),
        Tile = RGB(0x24132f), Selected = RGB(0x133e40), Rose = RGB(0xff92a4);
    private static readonly SKBitmap Sheet = Load("royal");
    internal static readonly Rectangle Road = new(0,280,176,54), Hall = new(176,280,312,94),
        Archive = new(488,280,152,91), Network = new(640,280,128,64),
        Trader = new(768,280,116,76), Smith = new(884,280,116,93), Coin = new(1000,280,17,19);

    internal static Rectangle Part(Rectangle area, int x, int y, int w, int h) =>
        Rectangle.FromLTRB(area.X + x*area.Width/100, area.Y + y*area.Height/100,
            area.X + (x+w)*area.Width/100, area.Y + (y+h)*area.Height/100);

    internal static void Art(Graphics g, Rectangle area, Rectangle src, bool fit=true)
    {
        if (area.Width<1 || area.Height<1) return;
        if (fit)
        {
            float s = Math.Min((float)area.Width/src.Width,(float)area.Height/src.Height);
            int w = (int)Math.Round(src.Width*s), h = (int)Math.Round(src.Height*s);
            area = new(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h);
        }
        g.Canvas.DrawBitmap(Sheet,Graphics.Rect(src),Graphics.Rect(area),new SKSamplingOptions(SKFilterMode.Nearest));
    }

    internal static void Banner(Graphics g, Rectangle area, int height)
    {
        Box(g, new(area.Left, area.Top, area.Width, height), RGB(0x27132f));
        Box(g, new(area.Left, area.Top + height - 2, area.Width, 2), Border);
        int k = Math.Max(1, height / 30), x = area.Left + height / 4, y = area.Top + height / 10;
        int w = height * 2 / 3, h = height * 4 / 5;
        using var flag = new SolidBrush(Gold);
        foreach (int i in new[] { 0, k })
        {
            if (i > 0) flag.Color = RGB(0x75284e);
            g.FillPolygon(flag, [new(x+i,y+i),new(x+w-i,y+i),new(x+w-i,y+h*4/5-i),
                new(x+w/2,y+h-i),new(x+i,y+h*4/5-i)]);
        }
        PixelArt.DrawPiece(g, new(x+w/8,y+k,w*3/4,w*3/4), (int)Kind.Rook);
    }

    internal static void Frame(Graphics g, Rectangle area, int unit, Color? fill = null)
    {
        int pad = Math.Max(3,unit*2/5), stroke = Math.Max(1,unit/12);
        Box(g,Rectangle.Inflate(area,-1,-1), fill ?? Panel, 3, Border, stroke);
        using var brush = new SolidBrush(Border);
        foreach (int y in new[]{area.Top+pad,area.Bottom-pad})
        {
            brush.Color = RGB(0x65406b);
            g.FillRectangle(brush,area.X+pad,y,area.Width-2*pad,stroke);
            brush.Color=Gold;
            foreach (int sign in new[]{-1,1})
            {
                int x=sign<0?area.Left+pad:area.Right-pad;
                g.FillRectangle(brush,sign<0?x:x-unit*2,y,unit*2,stroke);
                Star(g,x,y,Math.Max(2,pad-1),Gold,true);
            }
        }
    }

    // The castle trim is painted once into the cached battle backdrop.
    internal static void BoardFrame(Graphics g, Rectangle area)
    {
        var state = g.Save();
        g.TranslateTransform(area.X,area.Y);
        g.ScaleTransform(area.Width/1056f,area.Height/832f);
        using var brush = new SolidBrush(Panel);
        void Rect(int x,int y,int w,int h,int color)
        {
            brush.Color = RGB(color);
            g.FillRectangle(brush,x,y,w,h);
        }
        foreach (var (inset,color) in new[]{(0,0x472051),(3,0x21102a),(6,0xa96239),
            (8,0xf1c468),(11,0x673543),(14,0x29132f)})
            Rect(inset,inset,1056-2*inset,832-2*inset,color);

        foreach (int side in new[]{-1,1})
        {
            int x = 528+side*494;
            Rect(x-20,14,40,804,0x21142b);
            for (int j=0;j<20;j++)
            {
                int y = 16+j*40;
                Rect(x-20,y,40,38,j%2==0?0x321d3e:0x301c3d);
                Rect(x-18,y,36,2,0x432950);
                if (j%2==0) Rect(x-6*side,y,2,38,0x22132d);
            }
            foreach (int y in new[]{14,786})
            {
                Rect(x-20,y,40,32,0x321c3e);
                foreach(int dy in new[]{0,5,24,29}) Rect(x-20,y+dy,40,3,0x503057);
            }
            // Hanging standard with a stepped point and a woven rook.
            foreach (var (width, color) in new[]{(19,0x190f25),(17,0xefb856),(15,0x512056),(13,0x672a68)})
            {
                Rect(x-width,366,2*width,84,color);
                for (int i=width;i>0;i-=2) Rect(x-i,450+width-i,2*i,2,color);
            }
            Rect(x-22,364,44,4,0xa05a32);
            Rect(x-22,364,44,2,0xffdc83);
            foreach (int dx in new[]{-20,-11,11,20}) Rect(x+dx-1,362,3,8,0xf1bc60);
            DialogArt.Glyph(g,Rook,new Point(x-10,402),2,Gold);
            foreach (int y in new[]{408,420,424}) Rect(x-10,y,20,2,0xc98341);
            Rect(x-1,411,2,5,0x602661);
        }
        foreach (int x in new[]{16,1040})
        foreach (int y in new[]{16,816})
        {
            Rect(x-14,y-14,28,28,0x43223b);
            Rect(x-12,y-12,24,24,0xedb75d);
            Rect(x-9,y-9,18,18,0x5d2739);
            Rect(x-6,y-6,12,12,0xb52f45);
            Rect(x-5,y-5,5,5,0xff9872);
        }
        foreach (int y in new[]{26,804})
        {
            Rect(60,y,936,2,0x603357);
            Star(g,528,y+1,6,RGB(0xba7455),true);
        }
        g.Restore(state);
    }

    private static readonly string[] Rook = ["##..##..##","##..##..##","##########","##########",
        ".########.","..######..","..######..","..######..",".########.","##########","##########"];

    internal static void Watermark(Graphics g,int x,int y,int scale) =>
        g.DrawImage(PixelArt.WatermarkRook,new Rectangle(x-8*scale,y-8*scale,16*scale,16*scale),
                new Rectangle(0,0,16,16),GraphicsUnit.Pixel);

    internal static void CloseButton(PixelButton button, Rectangle bounds)
    {
        button.Bounds = bounds;
        button.Text = "";
        button.RoyalPaint = (g, r, over) =>
        {
            TileBox(g, r, false, over);
            int k = Math.Max(2, r.Width / 13), x = (r.Width - k) / 2, y = (r.Height - k) / 2;
            for (int i = -2; i <= 2; i++)
            {
                Box(g, new(x + i*k, y + i*k, k, k), over ? Gold : Ink);
                Box(g, new(x + i*k, y - i*k, k, k), over ? Gold : Ink);
            }
        };
    }

    internal static void TileBox(Graphics g, Rectangle area, bool active, bool hover=false, bool gold=false)
    {
        var accent = gold ? Gold : Mint;
        Box(g,Rectangle.Inflate(area,-1,-1), active ? gold ? RGB(0x4b3030) : Selected :
              hover ? RGB(0x412645) : Tile, 3,active ? accent : RGB(0x633e61),Math.Clamp(area.Height/42,1,2));
        if (hover) { using var brush=new SolidBrush(Gold); PixelArt.Corners(g,area,brush,Math.Clamp(Math.Min(area.Height,area.Width)/7,5,14)); }
    }

    internal static void Selection(Graphics g,Rectangle r,string text,bool active)
    {
        int n=Math.Max(9,r.Height*27/100);
        if(active)
        {
            int scale=Math.Max(1,Math.Min(r.Width/98,r.Height/27));
            int x=r.X+Math.Max(5,r.Width/20);
            DialogArt.Glyph(g,DialogArt.Check,new Point(x,r.Y+(r.Height-DialogArt.Check.Length*scale)/2),scale,Mint);
            int pad=x-r.X+DialogArt.Check[0].Length*scale+4;
            r=new Rectangle(r.Left+pad,r.Y,r.Width-pad-3,r.Height);
        }
        Title(g,text,Rectangle.Inflate(r,-5,0),n,active?Mint:Ink);
    }

    private static int ArcIndex(ShopItem item) => item switch
    {
        ShopItem.Hourglass=>0, ShopItem.Rest=>1, ShopItem.DoubleStake=>2, ShopItem.Dividend=>3,
        ShopItem.Reinforce=>4, ShopItem.Bounty=>5, ShopItem.Shield=>6, ShopItem.Sprint=>7,
        ShopItem.CaptureSeal=>8, ShopItem.Crest=>9, ShopItem.Finisher=>10, _=>11
    };
    private static readonly string[] Ranks = ["I","II","III","IV","V","VI","VII","VIII","IX","X","XI","XII","XIII","XIV"];
    private static readonly string[] Decree =
    [
        "......#......", "#....###....#", "##..#####..##", ".###..#..###.", ".###########.",
        "..#########..", ".............", "..#########..", ".............", "....#####....",
        "...##.#.##...", "....#####....", "....##.##...."
    ];
    private static readonly string[] Circle =
    [
        ".....###.....", "...##.#.##...", "..#...#...#..", ".#...#.#...#.", ".#..#...#..#.",
        "#..#..#..#..#", "###..###..###", "#..#..#..#..#", ".#..#...#..#.", ".#...#.#...#.",
        "..#...#...#..", "...##.#.##...", ".....###....."
    ];
    private static void Insignia(Graphics g,Rectangle card,bool command)
    {
        var face=Graphics.Rect(Part(card,17,17,66,51));
        Color jewel=command ? Gold : Mint;
        using var paint=new SKPaint { IsAntialias=true,Color=(uint)(command?RGB(0x54203A):RGB(0x183341)).ToArgb() };
        g.Canvas.DrawOval(face,paint);
        paint.Style=SKPaintStyle.Stroke;
        paint.StrokeWidth=Math.Max(1,card.Width/72);
        paint.Color=(uint)jewel.ToArgb();
        g.Canvas.DrawOval(face,paint);
        var art=Part(card,25,23,50,39);
        var glyph=command ? Decree : Circle;
        int offset=Math.Max(1,card.Width/64);
        GlyphAt(offset,RGB(0x130C22));
        GlyphAt(0,jewel);
        void GlyphAt(int y,Color color) => RoyalDialog.Glyph(g,glyph,new(art.X,art.Y+y,art.Width,art.Height),color);
        int size=Math.Max(1,card.Width/35);
        foreach(int x in new[]{24,76})
            Star(g,card.X+x*card.Width/100,card.Y+43*card.Height/100,size,Ink,true);
        Star(g,card.X+card.Width/2,card.Y+(command?55:42)*card.Height/100,size,command?Rose:Ink,true);
    }
    internal static void Arc(Graphics g, Rectangle r, ShopItem item, string label, int rank, bool dim=false, bool fan=false, ShopRarity? rarity=null)
    {
        int index = ArcIndex(item);
        Art(g,r,new Rectangle(210*index,0,210,274),false);
        if(item is ShopItem.Command or ShopItem.RuneCircle) Insignia(g,r,item==ShopItem.Command);
        if (rarity is ShopRarity tier)
        {
            var accent = ShopCardArt.Accent(tier);
            int k = Math.Max(2,r.Width/36);
            // Protect the central illustration so the rarity tint stays on the card stock.
            var medallion=Graphics.Rect(Part(r,18,18,64,49));
            using var path=new SKPathBuilder();
            path.AddOval(medallion);
            using var cutout=path.Detach();
            g.Canvas.Save();
            g.Canvas.ClipPath(cutout,SKClipOperation.Difference,true);
            Box(g,Rectangle.Inflate(r,-k,-k),Color.FromArgb(188,ShopCardArt.Face(tier)),k,accent,k);
            g.Canvas.Restore();
            using var rim=new SKPaint { Style=SKPaintStyle.Stroke,StrokeWidth=Math.Max(1,k/2),
                Color=(uint)Color.FromArgb(tier==ShopRarity.Legendary ? 240 : 140,accent).ToArgb(), IsAntialias=true };
            g.Canvas.DrawOval(medallion,rim);
            for (int side=13;side<=87;side+=74)
                Star(g,r.X+side*r.Width/100,r.Y+10*r.Height/100,k*2,accent,true);
            if (tier==ShopRarity.Legendary)
            {
                Box(g,Rectangle.Inflate(r,-2*k,-2*k),Color.Transparent,k,Gold,1);
                using var gilding = new SolidBrush(Gold);
                PixelArt.Corners(g,Rectangle.Inflate(r,-k,-k),gilding,4*k);
            }
            Box(g,Part(r,7,72,86,22),Color.FromArgb(240,ShopCardArt.Face(tier)),k);
        }
        int size = Math.Max(8,r.Height/(fan ? 12 : 16));
        Title(g,rank<Ranks.Length ? Ranks[rank] : (rank+1).ToString(),Part(r,27,6,46,11),size,Gold);
        int split = label.IndexOf(' ');
        if(split<0)
            Title(g,label,Part(r,8,72,84,21),fan ? r.Height/10 : size,Ink);
        else
        {
            Title(g,label[..split],Part(r,9,73,82,10),size,Ink);
            Title(g,label[(split+1)..],Part(r,9,83,82,10),size,Ink);
        }
        if(dim)Box(g,r,Color.FromArgb(130,Night),5);
    }
}
