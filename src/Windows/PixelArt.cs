using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace ClassicChess
{
    internal static class PixelArt
    {
        private const int Size = 16;
        private static readonly Color[] Ivory =
        {
            Color.FromArgb(31, 23, 42), Color.FromArgb(241, 208, 159),
            Color.FromArgb(176, 116, 107), Color.FromArgb(255, 241, 202)
        };
        private static readonly Color[] Obsidian =
        {
            Color.FromArgb(26, 20, 39), Color.FromArgb(83, 72, 117),
            Color.FromArgb(49, 39, 72), Color.FromArgb(146, 125, 174)
        };
        private static readonly Color[] Silhouette =
        {
            Color.FromArgb(27, 205, 182, 143), Color.FromArgb(53, 205, 182, 143),
            Color.FromArgb(36, 205, 182, 143), Color.FromArgb(69, 205, 182, 143)
        };
        private static readonly Color[] Empowered = { Ivory[0], Color.FromArgb(123, 229, 184), Color.FromArgb(57, 128, 122), Color.FromArgb(233, 255, 195) };
        private static readonly Color[] Recruited = { Ivory[0], Color.FromArgb(149, 204, 241), Color.FromArgb(71, 111, 165), Color.FromArgb(224, 245, 255) };
        private static readonly Color[] EnemyReserve = { Obsidian[0], Color.FromArgb(163, 94, 122), Color.FromArgb(87, 48, 79), Color.FromArgb(222, 151, 172) };
        private static readonly Color[] EnemyBoss = { Obsidian[0], Color.FromArgb(206, 92, 79), Color.FromArgb(113, 40, 62), Color.FromArgb(255, 193, 106) };
        // Fourteen-pixel masks share the same silhouettes on the board and in the fan.
        // Generate a one-pixel contour for the board and leave the card print flat.
        private static readonly string[][] Masks =
        [
            [
                ".....####.....","....######....","....######....","....######....",
                ".....####.....","..##########..","..##########..",".....####.....",
                ".....####.....","....######....","....######....","....######....",
                "...########...","..##########..","##############","##++++++++++##"
            ],
            [
                ".....#.#......","....#####.....","...########...","..###.#####...",
                ".###########..","############..","#####..#####..","####..######..",
                "......######..",".....######...","....######....","...########...",
                "..##########..",".############.","##############","##++++++++++##"
            ],
            [
                "......##......",".....####.....","....######....","...####.###...",
                "..####.#####..","..###.######..","..##########..","..##########..",
                "...########...",".....####.....","....######....","...########...",
                "..##########..",".############.","##############","##++++++++++##"
            ],
            [
                "###..####..###","###..####..###","###..####..###","##############",
                "##############",".############.","....######....","....######....",
                "....######....","....######....","....######....","...########...",
                "...########...","..##########..","##############","##++++++++++##"
            ],
            [
                "......##......","..##..##..##..","#.##.####.##.#","##############",
                ".############.",".############.","..##########..","...########...",
                ".....####.....","....######....","....######....","...########...",
                "...########...","..##########..","##############","##++++++++++##"
            ],
            [
                "......##......","....######....","......##......","......##......",
                "..##########..",".############.",".############.",".############.",
                "..##########..","...########...","....######....","....######....",
                "...########...","..##########..","##############","##++++++++++##"
            ]
        ];
        private static readonly Bitmap[][] BattleSprites = Enumerable.Range(0,3)
            .Select(tone => Masks.Select(mask => MakeSprite(mask,tone)).ToArray()).ToArray();

        private static Bitmap MakeSprite(string[] rows,int tone)
        {
            var sprite = new Bitmap(20,20);
            Color line = BattleArt.RGB(tone == 0 ? 0x291733 : 0xf389b6);
            Color body = BattleArt.RGB(tone == 1 ? 0x511552 : 0xfff1cc);
            Color shade = BattleArt.RGB(tone == 1 ? 0x381044 : 0xd0c3a9);
            for (int pass=0; pass<2; pass++)
            for (int y=0; y<rows.Length; y++)
            for (int x=0; x<rows[y].Length; x++)
            {
                if (rows[y][x]=='.') continue;
                if (pass==1) sprite.SetPixel(x+3,y+2,rows[y][x]=='+' && tone!=2 ? shade : body);
                else if (tone!=2)
                    for (int j=-1;j<=1;j++)
                    for (int i=-1;i<=1;i++) sprite.SetPixel(x+3+i,y+2+j,line);
            }
            return sprite;
        }

        internal static void BattlePiece(Graphics g, Rectangle r, int piece, bool print = false)
        {
            int kind = Math.Abs(piece);
            if (kind == (int)Kind.DecoyKing) kind = (int)Kind.King;
            var sprite = BattleSprites[print ? 2 : piece>0 ? 0 : 1][kind-1];
            g.DrawImage(sprite,r,print ? new Rectangle(2,1,16,18) : new Rectangle(0,0,20,20),GraphicsUnit.Pixel);
        }
        internal static Bitmap WatermarkRook { get; private set; }
        private static readonly Bitmap[][] Sprites = LoadSprites();
        internal static Bitmap TemperSprite(string[] rows, int light, int shade, bool enemy)
        {
            var sprite = new Bitmap(Size,Size);
            Color[] palette = [..(enemy ? Obsidian : Ivory), BattleArt.RGB(light), BattleArt.RGB(shade)];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int index = "#o+*ab".IndexOf(rows[y][x]);
                if (index >= 0) sprite.SetPixel(x,y,palette[index]);
            }
            return sprite;
        }

        private static Bitmap[][] LoadSprites()
        {
            using (var stream = GameFiles.Open("Board/pieces.txt"))
            using (var reader = new StreamReader(stream))
            {
                var rows = reader.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (rows.Length != 6 * Size || rows.Any(row => row.Length != Size))
                    throw new InvalidDataException("Invalid chess sprite dimensions.");
                Bitmap Sprite(int piece, Color[] palette)
                {
                    var bitmap = new Bitmap(Size, Size);
                    for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int color = "#o+*".IndexOf(rows[piece * Size + y][x]);
                        if (color >= 0) bitmap.SetPixel(x, y, palette[color]);
                    }
                    return bitmap;
                }
                // Golden rook from the tournament mockup, at 12% opacity.
                WatermarkRook = Sprite((int)Kind.Rook-1, new[]{0x180f23,0xeeb856,0xb2693b,0xffe69d}
                    .Select(rgb => Color.FromArgb(31,BattleArt.RGB(rgb))).ToArray());
                return new[] { Ivory, Obsidian, Silhouette, Empowered, Recruited, EnemyReserve, EnemyBoss }
                    .Select(palette => Enumerable.Range(0,6).Select(i => Sprite(i,palette)).ToArray()).ToArray();
            }
        }

        public static Font Font(int pixels) => new Font(pixels);

        public static string UpperCaption(string value) { return value.Replace("ß", "ss").ToUpperInvariant(); }

        public static Label Label(string text, int pixels, Color color, ContentAlignment alignment = ContentAlignment.TopLeft)
        {
            var font = Font(pixels);
            var label = new Label
            {
                Text = text, Font = font, ForeColor = color, BackColor = Color.Transparent,
                TextAlign = alignment
            };
            label.Disposed += delegate { font.Dispose(); };
            return label;
        }

        internal static void DrawCaption(Graphics graphics, GraphicsPath path, Rectangle body, Brush ink,
            ContentAlignment alignment = ContentAlignment.MiddleCenter, Brush shadow = null)
        {
            if (path.PointCount == 0 || body.Width <= 0 || body.Height <= 0) return;
            RectangleF bounds = path.GetBounds();
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            float scale = Math.Min(1, Math.Min(body.Width / bounds.Width, body.Height / bounds.Height));
            float free = body.Width - bounds.Width * scale;
            float offset = alignment == ContentAlignment.MiddleLeft ? 0 : alignment == ContentAlignment.MiddleRight ? free : free / 2;
            float x = (float)Math.Round(body.X + offset - bounds.X * scale);
            float y = (float)Math.Round(body.Y + (body.Height - bounds.Height * scale) / 2 - bounds.Y * scale);
            GraphicsState state = graphics.Save();
            graphics.TranslateTransform(x, y);
            graphics.ScaleTransform(scale, scale);
            if (shadow != null)
            {
                GraphicsState shifted = graphics.Save();
                graphics.TranslateTransform(1 / scale, 1 / scale);
                graphics.FillPath(shadow, path);
                graphics.Restore(shifted);
            }
            graphics.FillPath(ink, path);
            graphics.Restore(state);
        }

        internal static void DrawCaption(Graphics graphics, string text, Font font, Rectangle bounds, Color color,
            ContentAlignment alignment = ContentAlignment.MiddleLeft)
        {
            using (var path = CaptionPath(text, font))
            using (var ink = new SolidBrush(color))
                DrawCaption(graphics, path, bounds, ink, alignment);
        }

        internal static GraphicsPath CaptionPath(string text, Font font)
        {
            text = UpperCaption(text);
            var path = new GraphicsPath();
            if (string.IsNullOrWhiteSpace(text)) return path;
            path.AddString(text.Replace('Й', 'И'), font.FontFamily, (int)FontStyle.Regular, font.Size,
                PointF.Empty, StringFormat.GenericTypographic);
            if (text.IndexOf('Й') < 0) return path;
            using (var sample = new GraphicsPath())
            {
                sample.AddString("И", font.FontFamily, (int)FontStyle.Regular, font.Size,
                    PointF.Empty, StringFormat.GenericTypographic);
                RectangleF body = sample.GetBounds();
                sample.Reset();
                sample.AddString("ИИ", font.FontFamily, (int)FontStyle.Regular, font.Size,
                    PointF.Empty, StringFormat.GenericTypographic);
                float advance = sample.GetBounds().Width - body.Width;
                float pixel = font.Size / 8f;
                float top = body.Top - 2.7f * pixel;
                for (int i = 0; i < text.Length; i++)
                {
                    if (text[i] != 'Й') continue;
                    float x = body.Left + advance * i + (body.Width - 5 * pixel) / 2;
                    path.AddRectangle(new RectangleF(x, top, pixel, pixel));
                    path.AddRectangle(new RectangleF(x + 4 * pixel, top, pixel, pixel));
                    path.AddRectangle(new RectangleF(x + pixel, top + pixel, 3 * pixel, pixel));
                }
            }
            return path;
        }

        public static void Frame(Graphics graphics, Rectangle bounds)
        {
            using (var edge = new Pen(Color.FromArgb(114, 92, 122)))
            using (var ink = new SolidBrush(Color.FromArgb(165, 133, 112)))
            {
                graphics.DrawRectangle(edge, bounds.Left, bounds.Top, bounds.Width - 1, bounds.Height - 1);
                Corners(graphics, bounds, ink, 7);
            }
        }

        public static void DrawPiece(Graphics graphics, Rectangle bounds, int piece, bool silhouette = false, RogueMark mark = RogueMark.None)
        {
            int side = Math.Min(bounds.Width, bounds.Height);
            int width = side >= 30 ? side + 2 : Math.Max(Size,side);
            RogueMark palette = mark == RogueMark.Elite ? RogueMark.Enemy : mark;
            int kind = Math.Abs(piece);
            if (kind == (int)Kind.DecoyKing) kind = (int)Kind.King;
            var sprite = Sprites[silhouette ? 2 : palette != RogueMark.None ? 2 + (int)palette : piece > 0 ? 0 : 1][kind - 1];
            GraphicsState state = graphics.Save();
            graphics.DrawImage(sprite, new Rectangle(bounds.X + (bounds.Width - width) / 2,
                bounds.Y + (bounds.Height - width) / 2, width, width),
                new Rectangle(0, 0, Size, Size), GraphicsUnit.Pixel);
            graphics.Restore(state);
            if (!silhouette && mark == RogueMark.Elite)
                DialogArt.Glyph(graphics, UiGlyph.Crown, new Point(bounds.Right - 12, bounds.Top + 2), 1, DialogArt.Gold);
        }

        public static void Corners(Graphics graphics, Rectangle box, Brush ink, int length = 10)
        {
            const int stroke = 2;
            graphics.FillRectangle(ink, box.Left, box.Top, length, stroke);
            graphics.FillRectangle(ink, box.Left, box.Top, stroke, length);
            graphics.FillRectangle(ink, box.Right - length, box.Top, length, stroke);
            graphics.FillRectangle(ink, box.Right - stroke, box.Top, stroke, length);
            graphics.FillRectangle(ink, box.Left, box.Bottom - stroke, length, stroke);
            graphics.FillRectangle(ink, box.Left, box.Bottom - length, stroke, length);
            graphics.FillRectangle(ink, box.Right - length, box.Bottom - stroke, length, stroke);
            graphics.FillRectangle(ink, box.Right - stroke, box.Bottom - length, stroke, length);
        }
    }

    internal sealed class PixelCaption : Label
    {
        private readonly Font type;
        private GraphicsPath caption;

        public PixelCaption(string text, int pixels, Color color, Rectangle bounds, ContentAlignment alignment)
        {
            type = PixelArt.Font(pixels);
            Text = text;
            ForeColor = color;
            BackColor = Color.Transparent;
            TextAlign = alignment;
            Bounds = bounds;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            if (caption != null) { caption.Dispose(); caption = null; }
            base.OnTextChanged(e);
            Invalidate();
        }

        public override Size GetPreferredSize(Size proposed)
        {
            caption ??= PixelArt.CaptionPath(Text, type);
            var box = caption.GetBounds();
            float scale = proposed.Width > 0 && box.Width > proposed.Width ? proposed.Width / box.Width : 1;
            return Size.Ceiling(new SizeF(box.Width * scale, box.Height * scale));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (caption == null) caption = PixelArt.CaptionPath(Text, type);
            using (var ink = new SolidBrush(ForeColor))
                PixelArt.DrawCaption(e.Graphics, caption, Rectangle.Inflate(ClientRectangle, -1, -2), ink, TextAlign);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                type.Dispose();
                if (caption != null) caption.Dispose();
            }
        }
    }
}
