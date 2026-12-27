using System;
using System.Drawing;

namespace ClassicChess
{
    internal sealed class PixelButton : Button
    {
        private readonly Timer timer = new Timer { Interval = 16 };
        private Color face;
        private readonly Color? disabledFace;
        private readonly Font type;
        private readonly bool closeIcon;
        private readonly bool gearIcon, bookIcon;
        private GraphicsPath caption;
        private bool hovered, pressed;
        internal Color? BattleFace;
        internal Action<Graphics,Rectangle,bool> RoyalPaint;
        internal int ArcRank;
        internal int BattleIcon = -1;
        internal string BattleLabel;
        private float selection, depth;
        private long lastFrame, deal = -1, picked = -1, pinned = -1;
        internal float HoverAmount => selection * selection * (3 - 2 * selection);
        internal float PressAmount => depth;
        public int PieceIcon { get; set; }
        public int InlinePiece { get; set; }
        public string[] InlineGlyph { get; set; }
        public string[] CenteredGlyph { get; set; }
        public Color? SelectionAccent { get; set; }
        private ShopRarity? shopRarity;
        private bool shopSelection, shopAvailable = true;
        private ShopOffer shopOffer;
        private bool shopPinned;

        public void SetShopCard(ShopOffer offer, bool selected, bool available, bool pinned)
        {
            if (Parent is RogueShopView shop)
            {
                if (shopOffer != null && shopOffer.Item == offer.Item && !shopSelection && selected)
                    picked = shop.EffectsLayer.Play(460);
                if (pinned && !shopPinned) this.pinned = shop.EffectsLayer.Play(440);
            }
            shopOffer = offer;
            shopPinned = pinned;
            var rarity = offer.Rarity;
            shopRarity = rarity;
            shopSelection = selected;
            shopAvailable = available;
            Face = available ? ShopCardArt.Face(rarity) : Blend(ShopCardArt.Face(rarity), Color.FromArgb(31, 28, 50), .60f);
            Invalidate();
        }

        internal void Deal(long start)
        {
            deal = start;
            picked = pinned = -1;
        }

        public Color Face
        {
            get { return face; }
            set { if (face != value) { face = value; Invalidate(); } }
        }

        public PixelButton(string text, Color face, int fontPixels = 12, bool closeIcon = false,
            bool gearIcon = false, bool bookIcon = false, Color? disabledFace = null)
        {
            Cursor = Cursors.Hand;
            Text = text;
            this.face = face;
            this.disabledFace = disabledFace;
            this.closeIcon = closeIcon;
            this.gearIcon = gearIcon;
            this.bookIcon = bookIcon;
            if (!closeIcon && !gearIcon && !bookIcon) type = PixelArt.Font(fontPixels);
            timer.Tick += delegate
            {
                long now = UiMotion.Now;
                float dt = Math.Clamp(now - lastFrame, 1, 200);
                lastFrame = now;
                bool smooth = SystemInformation.IsMenuAnimationEnabled && DialogArt.HasGraphic(this, GraphicEffects.Transitions);
                selection = Advance(selection, Enabled && hovered ? 1 : 0, smooth ? dt / (Parent is MenuView ? 175 : 135) : 1);
                depth = Advance(depth, Enabled && pressed ? 1 : 0, smooth ? dt / 75 : 1);
                Invalidate();
                if (selection == (Enabled && hovered ? 1 : 0) &&
                    depth == (Enabled && pressed ? 1 : 0)) timer.Stop();
            };
        }

        private static float Advance(float value, int target, float step = .20f)
        {
            if (SystemInformation.IsMenuAnimationEnabled == false) return target;
            return value < target ? Math.Min(value + step, target) : Math.Max(value - step, target);
        }

        private void Animate()
        {
            if (timer == null || IsDisposed || timer.Enabled) return;
            lastFrame = UiMotion.Now;
            timer.Start();
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Animate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); ResetPointer(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); pressed = false; Animate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); if (!Enabled) ResetPointer(); }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible) ResetPointer(); }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && pressed) { pressed = false; Animate(); }
        }

        private void ResetPointer()
        {
            hovered = pressed = false;
            if (!Visible || !Enabled || !DialogArt.HasGraphic(this,GraphicEffects.Transitions)) selection = depth = 0;
            Invalidate();
            Animate();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            if (caption != null) { caption.Dispose(); caption = null; }
            base.OnTextChanged(e);
            Invalidate();
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { pressed = true; Animate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            pressed = false;
            Animate();
            base.OnMouseUp(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { pressed = true; Animate(); }
            base.OnKeyDown(e);
        }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            pressed = false;
            Animate();
            base.OnKeyUp(e);
        }

        protected override void OnClick(EventArgs e)
        {
            GameAudio.Play(AudioCue.Button);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var graphics = e.Graphics;
            if (RoyalPaint != null)
            {
                bool focus = Focused && ShowFocusCues;
                RoyalPaint(graphics,ClientRectangle,Enabled && (hovered || focus));
                return;
            }
            if (shopRarity.HasValue) { DrawShopProduct(graphics, ClientRectangle); return; }
            if (BattleFace.HasValue)
            {
                BattleArt.Button(graphics, ClientRectangle, BattleLabel ?? Text, BattleIcon, BattleFace.Value,
                    Enabled, Focused && ShowFocusCues ? 1f : HoverAmount, depth, CenteredGlyph);
                if (Enabled && HoverAmount is > 0 and < 1 && (hovered || pressed))
                    UiMotion.Shine(graphics,Rectangle.Inflate(ClientRectangle,-3,-4),HoverAmount, BattleArt.Gold,43);
                return;
            }
            int travel = closeIcon ? 3 : 4;
            int offset = (int)Math.Round(travel * depth);
            int inset = closeIcon ? 5 : 8;
            var body = new Rectangle(inset, 5 + offset, Width - inset * 2, Height - 16);
            if (body.Width < 10 || body.Height < 10) return;
            using (var outline = new SolidBrush(Color.FromArgb(23, 18, 33)))
            using (var lower = new SolidBrush(Enabled ? Color.FromArgb(46, 29, 46) : Color.FromArgb(44, 39, 53)))
            using (var top = new SolidBrush(Enabled ? Blend(face, Color.White, .16f * selection)
                : disabledFace ?? Color.FromArgb(68, 62, 74)))
            using (var shine = new SolidBrush(Color.FromArgb(Enabled ? 78 : 38, 255, 231, 182)))
            using (var text = new SolidBrush(Enabled ? Color.FromArgb(255, 242, 212) : Color.FromArgb(173, 163, 170)))
            {
                int thickness = 5 - offset;
                graphics.FillRectangle(outline, body.X - 2, body.Y + 2, body.Width + 4, body.Height + thickness - 2);
                graphics.FillRectangle(outline, body.X + 2, body.Y - 2, body.Width - 4, body.Height + thickness + 4);
                graphics.FillRectangle(lower, body.X, body.Bottom - 1, body.Width, thickness + 1);
                graphics.FillRectangle(top, body.X, body.Y + 3, body.Width, body.Height - 5);
                graphics.FillRectangle(top, body.X + 3, body.Y, body.Width - 6, body.Height);
                graphics.FillRectangle(shine, body.X + 4, body.Y + 2, body.Width - 8, 2);
                if ((Parent is MenuView || FindForm() is RogueSetupWindow) && !closeIcon && body.Height >= 25)
                {
                    using var shade = new SolidBrush(Color.FromArgb(70, 31, 14, 53));
                    graphics.FillRectangle(shade, body.Left + 3, body.Bottom - 5, body.Width - 6, 5);
                    graphics.FillRectangle(shade, body.Right - 4, body.Top + 4, 4, body.Height - 8);
                    graphics.FillRectangle(shine, body.Left + 2, body.Top + 4, 2, body.Height - 9);
                    graphics.FillRectangle(shine, body.Left + 6, body.Top + 4, 8, 2);
                    if (hovered && Enabled)
                        DialogArt.Glyph(graphics, DialogArt.Spark, new Point(body.Right - 11, body.Top - 3), 2, DialogArt.Gold);
                }
                if (closeIcon) DrawCross(graphics, body, text, outline);
                else if (gearIcon || bookIcon) DrawIcon(graphics, body, text, gearIcon ? Gear : Book);
                else if (CenteredGlyph != null && Parent is MenuView) DrawMenuIcon(graphics, body);
                else if (CenteredGlyph != null)
                {
                    int scale = Math.Max(1, (Math.Min(body.Width, body.Height) - 4) / CenteredGlyph.Length);
                    int size = scale * CenteredGlyph.Length;
                    DialogArt.Glyph(graphics, CenteredGlyph,
                        new Point(body.Left + (body.Width - size) / 2, body.Top + (body.Height - size) / 2),
                        scale, SelectionAccent ?? text.Color);
                }
                else if (PieceIcon != 0)
                {
                    var icon = Rectangle.FromLTRB(body.Left, body.Top + 2, body.Right, body.Bottom - 21);
                    PixelArt.DrawPiece(graphics, icon, PieceIcon);
                    DrawCaption(graphics, new Rectangle(body.Left, body.Bottom - 22, body.Width, 20), text, outline);
                }
                else if (InlinePiece != 0)
                {
                    int icon = Math.Min(25, body.Height - 6);
                    PixelArt.DrawPiece(graphics, new Rectangle(body.X + 7, body.Y + (body.Height - icon) / 2, icon, icon), InlinePiece);
                    DrawCaption(graphics, Rectangle.FromLTRB(body.Left + icon + 10, body.Top, body.Right, body.Bottom), text, outline);
                }
                else
                {
                    bool showIcon = InlineGlyph != null && body.Width >= 48 && ShowsInlineIcons();
                    if (showIcon)
                    {
                        DialogArt.Glyph(graphics, InlineGlyph, new Point(body.Left + 10, body.Top + (body.Height - 16) / 2), 2, text.Color);
                        var label = Rectangle.FromLTRB(body.Left + 24, body.Top, body.Right, body.Bottom);
                        DrawCaption(graphics, label, text, outline);
                    }
                    else DrawCaption(graphics, body, text, outline);
                }
                if (SelectionAccent.HasValue)
                {
                    using (var marker = new SolidBrush(SelectionAccent.Value))
                        PixelArt.Corners(graphics, Rectangle.Inflate(body, 2, 2), marker, 8);
                }
                else if (Enabled && hovered && selection > 0)
                {
                    int gap = 2 + (int)(2 * selection);
                    var frame = Rectangle.Inflate(body, gap, gap);
                    using (var marker = new SolidBrush(Color.FromArgb((int)(255 * selection), 255, 235, 173)))
                        PixelArt.Corners(graphics, frame, marker, closeIcon ? 6 : 8);
                }
                if (Focused && ShowFocusCues && !hovered)
                {
                    var focus = Rectangle.Inflate(body, -4, -4);
                    using (var pen = new Pen(Color.FromArgb(193, 179, 201), dotted: true))
                        graphics.DrawRectangle(pen, focus);
                }
            }
        }

        private void DrawMenuIcon(Graphics g, Rectangle body)
        {
            const int scale = 2;
            int size = scale * CenteredGlyph.Length;
            int left = body.X + (body.Width - size) / 2;
            int top = body.Y + (body.Height - size) / 2;
            using var ink = new SolidBrush(Color.Black);
            for (int y = 0; y < CenteredGlyph.Length; y++)
            for (int x = 0; x < CenteredGlyph[y].Length; x++)
            {
                char pixel = CenteredGlyph[y][x];
                if (pixel == '.') continue;
                ink.Color = pixel switch
                {
                    'w' => Color.FromArgb(255, 247, 215),
                    'b' => Color.FromArgb(111, 191, 226),
                    'y' => Color.FromArgb(255, 193, 87),
                    'r' => Color.FromArgb(197, 71, 97),
                    _ => Color.FromArgb(30, 19, 51)
                };
                g.FillRectangle(ink, left + x * scale, top + y * scale, scale, scale);
            }
        }

        internal Rectangle ShopCardBounds()
        {
            float hover = Focused && ShowFocusCues ? 1 : HoverAmount;
            float select = picked < 0 || !shopSelection ? 0 : UiMotion.Pulse((UiMotion.Now-picked)/360f);
            int lift = Math.Max(4,Height/32);
            int h = Math.Min(Height * 77 / 100 - lift - 5, (Width-12)*274/210);
            int w = h*210/274;
            float rise = Math.Max(shopSelection ? .72f : 0,hover) + .25f*select - .5f*depth;
            return new Rectangle((Width-w)/2, Height*77/100-h-(int)(rise*lift),w,h);
        }

        private void DrawShopProduct(Graphics g, Rectangle area)
        {
            long now = UiMotion.Now;
            float hover = Focused && ShowFocusCues ? 1 : HoverAmount;
            float entry = deal < 0 ? 1 : UiMotion.Ease((now-deal)/300f);
            var card = ShopCardBounds();
            int w = card.Width, h = card.Height;
            var accent = ShopCardArt.Accent(shopOffer.Rarity);
            if (entry < 1)
            {
                int width = Math.Max(2,(int)(w*(.18f+.82f*entry)));
                card = new((Width-width)/2,card.Y+(int)((1-entry)*h*.08f),width,h);
            }
            if (entry < .32f)
            {
                BattleArt.Box(g,card,Royal.Tile,4,accent);
                BattleArt.Star(g,Width/2,card.Y+h/2,Math.Min(card.Width/3,h/8),accent,true);
            }
            else Royal.Arc(g,card,shopOffer.Item,shopOffer.Name,ArcRank,!shopAvailable,rarity:shopOffer.Rarity);
            if (entry < 1) BattleArt.Box(g,card,Color.FromArgb((int)(125*(1-entry)),BattleArt.Night),4);
            if (shopSelection)
                BattleArt.Box(g,Rectangle.Inflate(card,2,2),Color.Transparent,5,BattleArt.Mint,2);
            if (hover > 0)
            {
                using var brush = new SolidBrush(Color.FromArgb((int)(255*hover),BattleArt.Gold));
                PixelArt.Corners(g,Rectangle.Inflate(card,4,4),brush,Math.Max(6,w/12));
                if (hovered) UiMotion.Shine(g,Rectangle.Inflate(card,-4,-4),hover,accent);
            }
            if (deal>=0) UiMotion.Shine(g,Rectangle.Inflate(card,-4,-4),(now-deal-155)/350f,accent);
            if (shopSelection && picked>=0)
                UiMotion.Shine(g,Rectangle.Inflate(card,-4,-4),(now-picked)/440f,BattleArt.Ink,78);
            if (shopPinned)
            {
                int x = card.X+card.Width/7, y = card.Y+h/9;
                float age = pinned<0 ? 1 : (now-pinned)/440f;
                BattleArt.Star(g,x,y,Math.Max(5,w/14)+(int)(w*.05f*UiMotion.Pulse(age)),BattleArt.Gold);
                UiMotion.Sparks(g,x,y,w/4,age,BattleArt.Gold,9);
            }
            var rarity=shopOffer.Rarity;
            BattleArt.Title(g,shopPinned ? Lang.Get("Закреплено") : ShopCatalog.RarityName(rarity),
                Royal.Part(area,3,78,94,10),Math.Max(9,Height/21),shopPinned ? BattleArt.Gold : ShopCardArt.Accent(rarity));
            BattleArt.Title(g,Text,Royal.Part(area,2,88,96,11),Math.Max(10,Height/18),shopAvailable?BattleArt.Gold:DialogArt.Rose);
        }

        private bool ShowsInlineIcons()
        {
            var form = FindForm();
            var dialog = form as PixelDialog;
            if (dialog != null) return dialog.HasDialogGraphic(GraphicEffects.Icons);
            var chess = form as ChessWindow;
            return chess == null || chess.HasGraphic(GraphicEffects.Icons);
        }

        private void DrawCaption(Graphics graphics, Rectangle body, Brush ink, Brush shadow)
        {
            if (string.IsNullOrWhiteSpace(Text) || body.Width <= 16 || body.Height <= 8) return;
            if (caption == null) caption = PixelArt.CaptionPath(Text, type);
            PixelArt.DrawCaption(graphics, caption, Rectangle.Inflate(body, -8, -4), ink, shadow: shadow);
        }

        private static void DrawCross(Graphics graphics, Rectangle body, Brush ink, Brush shadow)
        {
            const int extent = 10;
            int left = body.X + (body.Width - extent) / 2, top = body.Y + (body.Height - extent) / 2;
            for (int row = 0; row < extent; row += 2)
            {
                graphics.FillRectangle(shadow, left + row + 1, top + row + 1, 2, 2);
                graphics.FillRectangle(shadow, left + extent - row - 1, top + row + 1, 2, 2);
            }
            for (int row = 0; row < extent; row += 2)
            {
                graphics.FillRectangle(ink, left + row, top + row, 2, 2);
                graphics.FillRectangle(ink, left + extent - row - 2, top + row, 2, 2);
            }
        }

        private static readonly string[] Gear =
        {
            "...##...", ".#.##.#.", ".######.", "###..###",
            "###..###", ".######.", ".#.##.#.", "...##..."
        };

        private static readonly string[] Book =
        {
            ".##..##.", "#..##..#", "#...#..#", "#...#..#",
            "#...#..#", "#...#..#", "########", ".##..##."
        };

        private static void DrawIcon(Graphics graphics, Rectangle body, Brush ink, string[] icon)
        {
            int left = body.X + (body.Width - 16) / 2, top = body.Y + (body.Height - 16) / 2;
            for (int row = 0; row < icon.Length; row++)
            for (int column = 0; column < icon[row].Length; column++)
                if (icon[row][column] == '#') graphics.FillRectangle(ink, left + column * 2, top + row * 2, 2, 2);
        }

        private static Color Blend(Color from, Color to, float amount)
        {
            return Color.FromArgb((int)(from.R + (to.R - from.R) * amount),
                (int)(from.G + (to.G - from.G) * amount), (int)(from.B + (to.B - from.B) * amount));
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                timer.Dispose();
                if (type != null) type.Dispose();
                if (caption != null) caption.Dispose();
            }
        }
    }
}
