using System;
using System.Collections.Generic;
using System.Drawing;

namespace ClassicChess
{
    internal sealed class PiecePreview : Panel
    {
        private readonly Label name, nameTail, subtitle, description;
        private readonly WrappedTextPanel body;
        private readonly PixelButton close;
        private readonly Font detailFont = new Font("PT Sans", 12);
        private readonly Font subtitleFont = new Font("PT Sans", 10);
        private readonly Font titleMeasure = PixelArt.Font(12);
        private int piece;
        private Temper form;
        private bool disguised;
        private RogueMark mark;
        private Obstacle obstacle;
        private Color? cellSwatch;
        private string titleText = "";
        private const int TextInset = 19, TitleLeft = 53, BottomInset = 6;
        public event EventHandler Closed;
        internal bool BattleLayout;
        private bool classicDetails;
        private string badge;
        private Font battleBody;

        internal void Describe(string title, string info, string text, string tag = null)
        {
            badge = tag;
            ShowCard(title,info,text,0,RogueMark.None,false,Obstacle.None,null);
            Invalidate();
        }

        private void LayoutDetails()
        {
            int size = Math.Clamp(Width/13,15,28);
            if (battleBody?.Size != size)
            {
                battleBody?.Dispose();
                battleBody = new Font("BoldPixels",size,FontStyle.Regular,GraphicsUnit.Pixel);
            }
            description.Font = battleBody;
            description.ForeColor = BattleArt.Ink;
            BackColor = body.BackColor = Color.Transparent;
            name.Visible = nameTail.Visible = subtitle.Visible = false;
            if (close != null)
            {
                close.Visible = classicDetails;
                if (classicDetails)
                {
                    int buttonSize = Math.Clamp(Width / 9, 20, 38);
                    close.SetBounds(Width - buttonSize, 0, buttonSize, buttonSize);
                }
            }
            int top = Math.Min(Height/2,Width/3);
            body.SetBounds(0,top,Width,Math.Max(1,Height-top));
            body.Fit();
        }

        private void PaintDetails(Graphics g)
        {
            int top = body.Top;
            int tag = classicDetails ? Width / 6 : badge == null ? Width/15 : Math.Min(Width/2,Math.Max(Width/5,badge.Length*Width/24));
            BattleArt.Title(g,titleText,new Rectangle(0,0,Width-tag-10,top/2),
                Math.Max(11,Width/16),null,-1);
            if (badge != null)
            {
                var r = new Rectangle(Width-tag,1,tag,Math.Max(13,top*2/5));
                BattleArt.Box(g,r,BattleArt.RGB(0xe4cc94),4);
                BattleArt.Title(g,badge,Rectangle.Inflate(r,-4,-1),Math.Max(9,Width/25),BattleArt.Night);
            }
            else if (!classicDetails) BattleArt.Box(g,new Rectangle(Width-tag,top/4,tag,Math.Max(2,Width/90)),BattleArt.Gold);
            BattleArt.Box(g,new Rectangle(0,top/2,Width,Math.Max(1,Width/180)),Royal.Border);
            BattleArt.Title(g,subtitle.Text,new Rectangle(0,top/2,Width,top/2),Math.Max(9,Width/21),BattleArt.Muted,-1);
            if (titleText == Lang.Get("Свободный слот") && Height > Width)
                Royal.Watermark(g,Width/2,Height*3/4,Math.Max(2,Width/35));
        }

        public PiecePreview(bool dismissible)
        {
            BackColor = Color.FromArgb(34, 29, 49);
            AccessibleName = Lang.Get("Осмотр доски");
            name = DialogArt.Caption("", 12, ProgressArt.Ink, Rectangle.Empty);
            nameTail = DialogArt.Caption("", 12, ProgressArt.Ink, Rectangle.Empty);
            subtitle = new Label { ForeColor = ProgressArt.Muted, Font = subtitleFont };
            description = new Label { ForeColor = ProgressArt.Ink, Font = detailFont };
            body = new WrappedTextPanel(description) { BackColor = BackColor };
            Controls.AddRange(new Control[] { name, nameTail, subtitle, body });
            if (dismissible)
            {
                close = new PixelButton(Lang.Get("Закрыть"), Color.FromArgb(83, 55, 75), closeIcon: true)
                    { AccessibleName = Lang.Get("Закрыть"), TabStop = false };
                close.RoyalPaint = (g, r, over) =>
                {
                    Royal.TileBox(g, r, false, over);
                    RoyalDialog.Glyph(g, DialogArt.Close, r, over ? BattleArt.Gold : BattleArt.Ink);
                };
                close.Click += delegate { if (Closed != null) Closed(this, EventArgs.Empty); };
                Controls.Add(close);
            }
        }

        public void ShowPiece(int figure, int square, RogueMark style, IEnumerable<string> effects, int boardSize = Position.ClassicSize,
            bool hiddenIdentity = false, Temper temper = null)
        {
            string title = hiddenIdentity ? Lang.Get("Скрытая фигура") : RogueRun.PieceName(Position.PieceKind(figure));
            string info = Game.ColorName(Math.Sign(figure)) + (square < 0 ? "" : " · " + Position.Name(square, boardSize));
            if (BattleLayout) badge = null;
            form=temper;
            if (temper != null) title += " | " + Lang.Get(temper.Name);
            ShowCard(title, info, string.Join("\n\n", effects), figure, style, hiddenIdentity, Obstacle.None, null);
        }

        public void ShowSquare(int square, int boardSize, bool fogged, bool classic)
        {
            badge = null;
            string info = Lang.Get(BoardView.IsLightSquare(square, boardSize) ? "Светлая клетка" : "Тёмная клетка") +
                " · " + Position.Name(square, boardSize);
            ShowCard(Lang.Get(fogged ? "Клетка под туманом" : "Пустая клетка"), info,
                Lang.Get(fogged ? "Туман войны скрывает содержимое клетки." : "На клетке нет активных эффектов."),
                0, RogueMark.None, false, Obstacle.None, BoardView.TileColor(square, boardSize, classic, fogged));
        }

        public void ShowObstacle(Obstacle item, int square, int boardSize)
        {
            badge = null;
            string title, type, text;
            switch (item)
            {
                case Obstacle.Duck:
                    title = "Утка";
                    type = "Нейтральный объект";
                    text = "Перекрывает линии и не берёт фигуры. После хода можно переставить одну утку на свободную клетку, сохранив короля в безопасности.";
                    break;
                case Obstacle.NeutralPawn:
                    title = "Нейтральная пешка";
                    type = null;
                    text = "Не ходит. Твоё взятие даёт очки. Взятие соперника отнимает их.";
                    break;
                default:
                    title = "Камень";
                    type = "Препятствие";
                    text = "Занимает клетку и перекрывает линии. Камень нельзя передвинуть или взять.";
                    break;
            }
            string coordinate = Position.Name(square, boardSize);
            string info = type == null ? coordinate : Lang.Get(type) + " · " + coordinate;
            ShowCard(Lang.Get(title), info, Lang.Get(text),
                0, RogueMark.None, false, item, null);
        }

        private void ShowCard(string title, string info, string text, int figure, RogueMark style, bool hiddenIdentity,
            Obstacle item, Color? swatch)
        {
            if (piece == figure && disguised == hiddenIdentity && mark == style && obstacle == item && cellSwatch == swatch &&
                titleText == title && subtitle.Text == info && description.Text == text) return;
            piece = figure;
            disguised = hiddenIdentity;
            mark = style;
            obstacle = item;
            cellSwatch = swatch;
            titleText = title;
            subtitle.Text = info;
            description.Text = text;
            AccessibleDescription = title + ". " + info + ". " + text;
            LayoutCard();
            Invalidate();
        }

        public int MeasureHeight(int width)
        {
            int split, subtitleHeight;
            return HeaderHeight(width, out split, out subtitleHeight) + body.MeasureContent(width - TextInset) + BottomInset;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (body == null) return;
            LayoutCard();
        }

        private int HeaderHeight(int width, out int split, out int subtitleHeight)
        {
            split = -1;
            if (titleText.Length > 0 && TextRenderer.MeasureText(PixelArt.UpperCaption(titleText), titleMeasure).Width > TitleWidth(width))
            {
                split = titleText.LastIndexOf(' ', titleText.Length / 2);
                if (split < 0) split = titleText.IndexOf(' ');
            }
            subtitleHeight = Math.Max(19, subtitle.GetPreferredSize(new Size(Math.Max(1, width - TitleLeft - 8), 0)).Height);
            return Math.Max(58, (split < 0 ? 34 : 43) + subtitleHeight + 5);
        }

        private int TitleWidth(int width) { return Math.Max(1, width - TitleLeft - (close == null ? 9 : 32)); }

        internal void SetBattleLayout(bool enabled, bool classic = false)
        {
            if (BattleLayout == enabled && classicDetails == classic) return;
            classicDetails = classic;
            BattleLayout = enabled;
            if (!enabled)
            {
                description.Font = detailFont;
                description.ForeColor = ProgressArt.Ink;
                BackColor = body.BackColor = Color.FromArgb(34,29,49);
                name.Visible = subtitle.Visible = true;
                if (close != null) close.Visible = true;
            }
            LayoutCard();
        }

        private void LayoutCard()
        {
            if (BattleLayout) { LayoutDetails(); return; }
            int split, subtitleHeight;
            int textTop = HeaderHeight(Width, out split, out subtitleHeight);
            name.Text = split < 0 ? titleText : titleText.Substring(0, split);
            nameTail.Text = split < 0 ? "" : titleText.Substring(split + 1);
            name.SetBounds(TitleLeft, split < 0 ? 10 : 8, TitleWidth(Width), split < 0 ? 24 : 17);
            nameTail.SetBounds(TitleLeft, 25, Math.Max(1, Width - TitleLeft - 13), 18);
            nameTail.Visible = split >= 0;
            subtitle.SetBounds(TitleLeft, split < 0 ? 34 : 43, Math.Max(1, Width - TitleLeft - 8), subtitleHeight);
            if (close != null) close.SetBounds(Width - 30, 2, 27, 28);
            body.SetBounds(10, textTop, Math.Max(1, Width - TextInset), Math.Max(1, Height - textTop - BottomInset));
            body.Fit();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { battleBody?.Dispose(); detailFont.Dispose(); subtitleFont.Dispose(); titleMeasure.Dispose(); }
        }

        private Color Accent
        {
            get
            {
                switch (mark)
                {
                    case RogueMark.Enhanced: return Color.FromArgb(114, 216, 183);
                    case RogueMark.Recruit: return Color.FromArgb(123, 171, 239);
                    case RogueMark.Enemy: return Color.FromArgb(205, 149, 227);
                    case RogueMark.Boss: return Color.FromArgb(244, 126, 115);
                    case RogueMark.Elite: return DialogArt.Gold;
                    default: return ProgressArt.Gold;
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width < 14 || Height < 14) return;
            if (BattleLayout) { PaintDetails(e.Graphics); return; }
            var accent = Accent;
            var portrait = new Rectangle(9, 9, 38, 44);
            var g = e.Graphics;
            PixelArt.Frame(g, ClientRectangle);
            using (var fill = new LinearGradientBrush(portrait, Color.FromArgb(48, 40, 66),
                Color.FromArgb(32, 28, 48), LinearGradientMode.Vertical))
            using (var trim = new SolidBrush(accent))
            {
                g.FillRectangle(fill, portrait);
                PixelArt.Corners(g, portrait, trim, 6);
                if (disguised) MutatorArt.DrawChecker(g, portrait);
                else if (piece != 0) {ForgeWindow.DrawFigure(g,portrait,piece,form,mark);}
                else if (obstacle != Obstacle.None) MutatorArt.DrawObstacle(g, Rectangle.Inflate(portrait, -4, -4), obstacle);
                else if (cellSwatch.HasValue)
                    using (var tile = new SolidBrush(cellSwatch.Value))
                        g.FillRectangle(tile, portrait.X + 8, portrait.Y + 10, 22, 22);
                g.FillRectangle(trim, 10, body.Top - 5, Math.Max(1, Width - 20), 1);
            }
        }
    }
}
