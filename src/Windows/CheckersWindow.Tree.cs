using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;
using U = ClassicChess.PermanentUpgrade;

namespace ClassicChess;

internal sealed partial class CheckersWindow
{
    // One scrollable canvas keeps every hit target in the same coordinates as the links.
    private sealed class TreeViewport : Panel
    {
        private readonly Timer timer = new() { Interval = 16 };
        private long start;
        private int from, target;
        public int RowHeight;
        public int Offset => -AutoScrollPosition.Y;
        public int Max => Math.Max(0, AutoScrollMinSize.Height - Height);
        public TreeViewport()
        {
            AutoScroll = true;
            timer.Tick += delegate
            {
                float t = (UiMotion.Now - start) / 205f;
                AutoScrollPosition = new(0, from + (int)Math.Round((target - from) * UiMotion.Ease(t)));
                if (t >= 1) timer.Stop();
            };
        }
        public void Pan(int delta)
        {
            from = Offset;
            target = Math.Clamp((timer.Enabled ? target : from) + delta, 0, Max);
            start = UiMotion.Now;
            if (SystemInformation.IsMenuAnimationEnabled && DialogArt.HasGraphic(this, GraphicEffects.Transitions))
                timer.Start();
            else { timer.Stop(); AutoScrollPosition = new(0, target); }
        }
        public void Reveal(Control c, bool center = false)
        {
            timer.Stop();
            if (center || c.Top < 0 || c.Bottom > Height)
                AutoScrollPosition = new(0, Offset + c.Top - (Height / RowHeight - 1) / 2 * RowHeight);
        }
        protected override void OnMouseWheel(MouseEventArgs e) => Pan(-e.Delta * RowHeight / 120);
        protected override void OnMouseDown(MouseEventArgs e) { timer.Stop(); base.OnMouseDown(e); }
        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }

    private readonly TreeViewport viewport = new();
    private readonly int[] tiers = new int[Map.Length];
    private readonly int[][] rows = new int[Progression.Levels.Length][];
    private int stride;

    // Keep idle nodes as transparent layers. Links, stars, focus and purchase effects
    // are still drawn independently, including while the tree scrolls.
    private readonly Bitmap[] idleNodes = new Bitmap[Map.Length];
    private Bitmap selectedNode, previewSeal;
    private void ClearSelectionCache()
    {
        selectedNode?.Dispose();
        selectedNode = null;
        previewSeal?.Dispose();
        previewSeal = null;
    }

    private void ClearTreeCache()
    {
        ClearSelectionCache();
        for (int i = 0; i < idleNodes.Length; i++)
        {
            idleNodes[i]?.Dispose();
            idleNodes[i] = null;
        }
    }

    private void PaintNode(Graphics g, Rectangle r, int i, bool over)
    {
        if (over || nodes[i].HoverAmount > 0 || nodes[i].PressAmount > 0 ||
            i == selected && effects.Age(focused) is >= 0 and < 370 ||
            i == purchased && effects.Age(activated) is >= 0 and < 675)
        {
            DrawNode(g, r, i, over);
            return;
        }
        ref var image = ref (i == selected ? ref selectedNode : ref idleNodes[i]);
        if (image == null)
        {
            image = new Bitmap(r.Width, r.Height);
            using (var layer = Graphics.FromImage(image)) DrawNode(layer, r, i, false);
            image.Pixels.SetImmutable();
        }
        g.DrawImageUnscaled(image, 0, 0);
    }

    private void PreviewSeal(Graphics g, Point c, int radius)
    {
        if (effects.Age(focused) is >= 0 and < 340)
        {
            Seal(g, selected, c, radius, true, true);
            return;
        }
        int half = radius * 2;
        if (previewSeal == null)
        {
            previewSeal = new Bitmap(half * 2, half * 2);
            using (var layer = Graphics.FromImage(previewSeal))
                Seal(layer, selected, new(half, half), radius, true, true);
            previewSeal.Pixels.SetImmutable();
        }
        g.DrawImageUnscaled(previewSeal, c.X - half, c.Y - half);
    }

    private static readonly Color Sky = RGB(0x191227);
    private static Color Accent(int i) => Map[i].Id switch
    {
        U.CommonStrategy => ShopCardArt.Accent(ShopRarity.Common),
        U.RareStrategy => ShopCardArt.Accent(ShopRarity.Rare),
        U.EpicStrategy => ShopCardArt.Accent(ShopRarity.Epic),
        U.LegendaryStrategy => ShopCardArt.Accent(ShopRarity.Legendary),
        U.Guard or U.GuardMore => Mint,
        U.Move or U.SafeOpening or U.BossTempo => RGB(0x91dcff),
        U.Capture or U.CaptureMore or U.Forge or U.TwinTemper or U.TemperLimit => Royal.Rose,
        U.DraftRoll or U.DraftRollMore or U.DraftRollMax => RGB(0xc395ff),
        _ => Gold
    };

    private void BuildTree()
    {
        int header = Math.Max(ActionHeight + Gap, graph.Height / 10);
        viewport.Bounds = new(Gap, header, graph.Width - 2*Gap, graph.Height - header - Gap);
        int visibleRows = viewport.Height >= 470 ? 5 : 4;
        stride = viewport.RowHeight = viewport.Height / visibleRows;
        viewport.Height = stride * visibleRows;
        int width = viewport.Width - 12;
        viewport.AutoScrollMinSize = new(width, stride * rows.Length);
        graph.Paint += (_,e) =>
        {
            var g = e.Graphics;
            Royal.Frame(g, graph.ClientRectangle, TextSize, Sky);
            Title(g, Lang.Get("Древо улучшений"), new(Gap, Gap/2, graph.Width*4/10, header-Gap/2), TextSize + 1, Gold, -1);
            int count = Map.Count(n => HasUpgrade(n.Id));
            var meter = new Rectangle(graph.Width*45/100, header/2 + TextSize/2, graph.Width*29/100, 4);
            Title(g, Lang.Format("Открыто {0} из {1}", count, Map.Length),
                new(meter.X, Gap/2, meter.Width, meter.Y-Gap/2), TextSize-2, Mint);
            Box(g, meter, Royal.Border);
            Box(g, meter with { Width = meter.Width * count / Map.Length }, Mint);
        };
        foreach (int step in new[]{-1, 1})
        {
            int side = Math.Min(ActionHeight - 4, graph.Width / 11);
            var arrow = new PixelButton("", Royal.Tile)
            {
                AccessibleName = Lang.Get(step < 0 ? "Вверх" : "Вниз"),
                Bounds = new(graph.Width - Gap - side - (step < 0 ? side + Gap/2 : 0), (header - side + Gap/2)/2, side, side)
            };
            arrow.RoyalPaint = (g, r, over) =>
            {
                bool atEnd = step < 0 ? viewport.Offset == 0 : viewport.Offset == viewport.Max;
                Royal.TileBox(g, r, false, over && !atEnd);
                var c = UiMotion.Center(r);
                int a = r.Width/6;
                using var stroke = new Pen(atEnd ? Royal.Border : Gold, Math.Max(2, a/2));
                g.DrawLines(stroke, [new(c.X-a,c.Y-step*a/2), new(c.X,c.Y+step*a/2), new(c.X+a,c.Y-step*a/2)]);
            };
            arrow.Click += delegate { viewport.Pan(step * stride * 2); };
            graph.Controls.Add(arrow);
        }

        graph.Controls.Add(viewport);
        viewport.Paint += DrawRoutes;
        int first = 0;
        for (int row = 0; row < rows.Length; row++)
        {
            int count = Progression.Levels[row].Length;
            rows[row] = Enumerable.Range(first, count).ToArray();
            first += count;
            int pitch = width * (count == 2 ? 40 : 32) / 100;
            for (int j = 0; j < count; j++)
            {
                int i = rows[row][j];
                tiers[i] = row;
                var node = Map[i];
                int x = width / 2 + pitch * (2*j + 1 - count) / 2;
                int w = count == 1 ? width/2 : pitch;
                var button = new PixelButton(node.Name, Royal.Tile)
                {
                    Bounds = new(x-w/2, row*stride, w, stride),
                    AccessibleName = node.Name, AccessibleDescription = node.Effect, Tip = node.Effect
                };
                button.RoyalPaint = (g,r,over) => PaintNode(g, r, i, over);
                button.Click += delegate { Inspect(i); };
                nodes[i] = button;
                viewport.Controls.Add(button);
            }
        }
    }

    private void Inspect(int i)
    {
        if (selected != i) ClearSelectionCache();
        selected = i;
        failed = false;
        viewport.Reveal(nodes[i]);
        focused = effects.Play(430);
        GameAudio.Play(AudioCue.ForgeSelect);
        RefreshPage();
    }

    protected override bool ProcessCmdKey(Keys key)
    {
        if (page == Page.Upgrades)
        {
            if (key == Keys.PageUp || key == Keys.PageDown)
            {
                viewport.Pan((key == Keys.PageUp ? -1 : 1) * (viewport.Height - stride));
                return true;
            }
            if (key is Keys.Left or Keys.Right or Keys.Up or Keys.Down)
            {
                var point = UiMotion.Center(nodes[selected].Bounds);
                int row = tiers[selected] + (key == Keys.Up ? -1 : key == Keys.Down ? 1 : 0);
                int x = point.X + (key == Keys.Left ? -nodes[selected].Width : key == Keys.Right ? nodes[selected].Width : 0);
                if (row >= 0 && row < rows.Length)
                {
                    int i = rows[row]
                        .MinBy(j => Math.Abs(UiMotion.Center(nodes[j].Bounds).X - x));
                    Inspect(i);
                    nodes[i].Focus();
                }
                return true;
            }
        }
        return base.ProcessCmdKey(key);
    }

    private static Point AnchorPoint(Rectangle r) => new(r.X + r.Width/2, r.Y + r.Height*38/100);

    private void DrawRoutes(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        long ms = effects.Ambient ? effects.Now : 0;
        var area = viewport.ClientRectangle;
        if (HasDialogGraphic(GraphicEffects.Background))
        {
            using var speck = new SolidBrush(Ink);
            using var star = new SkiaSharp.SKPathBuilder();
            star.MoveTo(0, -3);
            star.LineTo(1, -1); star.LineTo(3, 0); star.LineTo(1, 1); star.LineTo(0, 3);
            star.LineTo(-1, 1); star.LineTo(-3, 0); star.LineTo(-1, -1); star.Close();
            using var shape = star.Detach();
            for (int j = 0; j < 145; j++)
            {
                int x = (int)(Math.Abs(Math.Sin(j*23.77)) * area.Width);
                int y = ((j*997 + 37) % (area.Height + 50)) - viewport.Offset/4;
                if (y < 0) y += area.Height + 50;
                int a = 34 + (int)(22*Math.Sin(ms/700f + j));
                if (j % 7 == 0)
                {
                    speck.Color = Color.FromArgb(a*2,Gold);
                    g.TranslateTransform(x, y);
                    g.Canvas.DrawPath(shape, speck.Paint);
                    g.TranslateTransform(-x, -y);
                }
                else
                {
                    speck.Color = Color.FromArgb(a, Ink);
                    g.FillRectangle(speck, x, y, 2, 2);
                }
            }
        }
        // Every junction follows two consecutive tiers. Shared paths light only when
        // all of their prerequisites are owned, including any gaps in an old save.
        for (int row = 1; row < rows.Length; row++)
        {
            if (nodes[rows[row][0]].Bottom < 0 || nodes[rows[row-1][0]].Top > area.Bottom) continue;
            foreach (int i in rows[row])
            foreach (int prev in rows[row-1])
            {
                var a = AnchorPoint(nodes[prev].Bounds);
                var b = AnchorPoint(nodes[i].Bounds);
                bool unlocked = HasUpgrade(Map[i].Requires);
                bool owned = HasUpgrade(Map[prev].Id);
                Color line = unlocked ? Mint : owned ? Gold : RGB(0x765276);
                if (selected == i && !owned) line = RGB(0xbf90a8);
                int k = Math.Max(1, TextSize / 8);
                using var stroke = new Pen(line, k);
                if (a.X == b.X)
                {
                    g.DrawLine(stroke,a.X,a.Y,b.X,b.Y);
                    if (prev == purchased) UiMotion.Trace(g,a,b,k+2,effects.Age(activated)/570f,Mint);
                    continue;
                }
                // A short gold arm, a bevel, then a slanted run toward the next seal.
                var center = rows[row].Length == 1 ? b : a;
                var side = rows[row].Length == 1 ? a : b;
                int dx = Math.Sign(side.X-center.X), dy = Math.Sign(side.Y-center.Y);
                int run = Math.Min(stride*3/4, Math.Abs(side.X-center.X)*56/100);
                int bevel = stride/9;
                Point p = new(side.X-dx*run,center.Y);
                Point q = new(side.X,side.Y-dy*bevel);
                Point[] route = [center, new(p.X - dx*bevel,p.Y),new(p.X,p.Y + dy*bevel/2),q,side];
                g.DrawLines(stroke,route);
                Star(g,p.X-dx*bevel,p.Y,k*2+1,line,true);
                if (dy < 0) Array.Reverse(route);
                float t = prev == purchased ? effects.Age(activated)/650f :
                    effects.Ambient && unlocked && !HasUpgrade(Map[i].Id) ? ((ms + i*227)%4300)/1900f : -1;
                if (t is > 0 and < 1)
                {
                    int segment = Math.Min(3,(int)(t*4));
                    var start = route[segment];
                    var end = route[segment+1];
                    float f = t*4-segment;
                    int x = start.X + (int)((end.X-start.X)*f);
                    int y = start.Y + (int)((end.Y-start.Y)*f);
                    UiMotion.Glow(g,x,y,k*9,line,.78f);
                    Star(g,x,y,2*k+1,Ink);
                }
            }
        }
    }

    private static readonly string[] LockMark = ["..####..",".##..##.",".#....#.","########","###..###","###..###","########",".######."];
    private static readonly string[] Reroll = ["..####.#",".##..###","##...###","#.......",".......#","###...##","###..##.","#.####.."];

    private static readonly string[] Sword =
    [
        "........####",".......#####","......###.##",".....###.###",
        "....###.###.","...###.###..",".#.##.###...",".#######....",
        "..#####.....",".###.##.....","###...##....","##....#....."
    ];
    private static readonly string[] Crest =
    [
        ".....##.....","..########..","############","##...##...##",
        ".#..####..#.",".#.######.#.",".##..##..##.","..#..##..#..",
        "..##.##.##..","...######...","....####....",".....##....."
    ];
    private static readonly string[] Hourglass =
    [
        "############",".##########.","..#......#..","..#.####.#..",
        "...######...","....####....","....####....","...##..##...",
        "..##.##.##..","..#.####.#..",".##########.","############"
    ];
    private static readonly string[] Workshop =
    [
        ".....###....","...######...","..######.#..",".#####..##..",
        "..##..##....",".....##.....","....##..##..","############",
        ".##########.","...######...","....####....","..########.."
    ];
    private static readonly string[] Crown =
    [
        ".....##.....",".....##.....","#...####...#","##..####..##",
        "###.####.###",".##########.",".####..####.",".####..####.",
        "..########..","............","..########..","..########.."
    ];

    private void Seal(Graphics g, int i, Point c, int radius, bool highlight, bool preview)
    {
        var node = Map[i];
        bool owned = HasUpgrade(node.Id);
        bool unlocked = HasUpgrade(node.Requires);
        Color tint = owned ? Mint : Accent(i);
        Color metal = preview || unlocked || owned ? tint : RGB(0x906e98);
        int x = c.X, y = c.Y;
        if (highlight || owned || unlocked)
            UiMotion.Glow(g,x,y,2*radius,tint,highlight ? .34f : owned ? .22f : .1f);
        int k = Math.Max(1, radius/16);
        Rectangle Disc(int r) => new(x-r, y-r, 2*r, 2*r);
        if (node.Major)
        {
            int tip = radius * 121/100;
            using var pen = new Pen(metal,k);
            g.DrawPolygon(pen,[new(x-tip,y),new(x,y-tip),new(x+tip,y),new(x,y+tip)]);
            int half = radius*4/5;
            g.DrawPolygon(pen,[new(x-half,y-half),new(x+half,y-half),new(x+half,y+half),new(x-half,y+half)]);
            foreach (int dir in new[] {-1,1})
            {
                Star(g,x+dir*tip,y,3*k,metal,true);
                using var rim = new Pen(metal,k);
                g.DrawLines(rim,[new(x+dir*tip,y),new(x+dir*(tip+radius/3),y),
                    new(x+dir*(tip+radius/2),y-radius/6)]);
            }
        }
        Box(g, Disc(radius), Night, radius, metal, k);
        Box(g, Disc(radius-3*k), owned ? Royal.Selected : RGB(0x2d1b3d), radius, Color.FromArgb(155,metal), k);
        var icon = Disc(radius*66/100);
        string[] symbol = node.Id switch
        {
            U.Capture or U.CaptureMore => Sword,
            U.Guard or U.GuardMore => Crest,
            U.Move or U.SafeOpening or U.BossTempo => Hourglass,
            U.Coin or U.CoinMore or U.Savings => DialogArt.Token,
            U.BossBounty => DialogArt.Trophy,
            U.Purse => DialogArt.Archive,
            U.Heroism => Crown,
            U.Forge => Workshop,
            U.TwinTemper => DialogArt.Spark,
            U.TemperLimit => DialogArt.Plus,
            U.ShopRoll or U.DraftRoll or U.DraftRollMore or U.DraftRollMax => Reroll,
            U.TravelDiscount => DialogArt.Minus,
            U.Visit or U.VisitMore => DialogArt.Door,
            _ => null
        };
        if (symbol == null) PixelArt.DrawPiece(g,icon,(int)node.Icon);
        else Glyph(g,symbol,icon,metal);
        if (highlight)
        {
            int h = radius + 3*k;
            Box(g,Disc(h),Color.Transparent,h,Ink,k);
            Star(g,x-h*7/10,y-h*7/10,4*k,Gold);
            Star(g,x+h*7/10,y+h*7/10,3*k,Ink);
        }
    }

    private void DrawNode(Graphics g, Rectangle r, int i, bool over)
    {
        var n = Map[i];
        bool current = i == selected, owned = HasUpgrade(n.Id), blocked = !owned && !HasUpgrade(n.Requires);
        var c = AnchorPoint(r);
        int limit = Math.Min(r.Width*24/100, r.Height*27/100);
        float hover = nodes[i].HoverAmount;
        int radius = (int)(limit * ((n.Major ? 1f : .71f) + .06f*hover - .06f*nodes[i].PressAmount));
        if (current) radius += (int)(limit*.07f*UiMotion.Pulse(effects.Age(focused)/370f));
        Seal(g, i, c, radius, current || over, false);
        int k = Math.Clamp(stride/6, 12, 20);
        int x = c.X + radius + k/3, y = c.Y + radius*2/3;
        if (owned)
        {
            Box(g, new(x-k/2,y-k/2,k,k), Royal.Selected, k, Mint);
            Glyph(g, DialogArt.Check, new(x-k/2,y-k/2,k,k), Mint);
        }
        else
        {
            var price = new Rectangle(x-k,y-k/2,2*k,k+2);
            var hue = blocked ? Muted : Gold;
            Box(g, price, Night, k/3, blocked ? Royal.Border : Gold);
            Glyph(g,blocked ? LockMark : DialogArt.Token,Royal.Part(price, 2,10,42,80),hue);
            Title(g,n.Price.ToString(),Royal.Part(price,44,0,49,100), k*3/4,hue);
        }
        var label = Royal.Part(r, 3, 74, 94, 24);
        Color color = current || over ? Gold : owned ? Mint : blocked ? Muted : Ink;
        int px = Math.Max(11,TextSize-2);
        // Keep the text legible as the centre spine passes underneath.
        Box(g,label,Sky);
        Title(g,n.Name,label,px,color);
        if (i == purchased)
            UiMotion.Sparks(g,c.X,c.Y,limit*2,effects.Age(activated)/675f, Mint);
    }
}
