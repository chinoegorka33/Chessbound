using System;
using System.Drawing;

namespace ClassicChess
{
    internal class PixelDialog : Form
    {
        private static readonly Color Interior = Color.FromArgb(26, 26, 61);
        private static readonly Color Header = Color.FromArgb(34, 50, 86);
        internal static readonly Color Positive = Color.FromArgb(10, 112, 99);
        internal static readonly Color Negative = Color.FromArgb(129, 60, 65);
        private readonly Font title = PixelArt.Font(14);
        private Bitmap backdrop;
        private bool backdropDecorated;
        private Color backdropColor;
        protected virtual bool DimOwner { get { return true; } }

        protected PixelDialog(string caption, int width, int height)
        {
            Text = caption;
            ClientSize = new Size(width, height);
            BackColor = Interior;
            ForeColor = Color.FromArgb(251, 237, 214);
            StartPosition = FormStartPosition.CenterParent;
            var close = new PixelButton(Lang.Get("Закрыть"), Negative, closeIcon: true)
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Bounds = new Rectangle(width - 50, 12, 38, 34),
                BackColor = Header,
                DialogResult = DialogResult.Cancel,
                AccessibleName = Lang.Get("Закрыть окно"),
                TabStop = false
            };
            Controls.Add(close);
            CancelButton = close;
        }

        protected virtual bool FullPage { get { return false; } }


        protected virtual void LayoutPage(Size area)
        {
            int dx = (area.Width - ClientSize.Width) / 2;
            int dy = (area.Height - ClientSize.Height) / 2;
            foreach (Control control in Controls)
                if (control != CancelButton)
                    control.Location = new Point(control.Left + dx, control.Top + dy);
        }

        private void FitPage(ChessWindow owner)
        {
            Rectangle area = FullArea(owner);
            SuspendLayout();
            LayoutPage(area.Size);
            StartPosition = FormStartPosition.Manual;
            Bounds = area;
            ResumeLayout(true);
        }

        public new DialogResult ShowDialog(Form owner) => ShowDialog(owner, DimOwner);

        internal DialogResult ShowDialog(Form owner, bool dim)
        {
            Form root = owner;
            while (root is PixelDialog) root = root.Owner;
            var chess = root as ChessWindow;
            bool page = FullPage && owner == chess && chess != null;
            if (page) FitPage(chess);
            using (!page && dim ? Dim(owner) : null) return base.ShowDialog(owner);
        }

        internal static Size ReadingSize(Form owner, int width, int height)
        {
            var area = Screen.FromControl(owner).WorkingArea;
            return new Size(Math.Max(700, Math.Min(width, area.Width - 24)),
                Math.Max(470, Math.Min(height, area.Height - 24)));
        }

        internal static Rectangle FullArea(Form owner)
        {
            var screen = Screen.FromControl(owner);
            var chess = owner as ChessWindow;
            var area = chess != null && chess.Display != DisplayMode.Windowed ? screen.Bounds : screen.WorkingArea;
            return area;
        }

        internal void PlaceIn(Rectangle area)
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(area.Left + Math.Max(0, (area.Width - Width) / 2),
                area.Top + Math.Max(0, (area.Height - Height) / 2));
        }

        internal static Form Dim(Form owner)
        {
            var window = owner;
            if (window == null || !window.Visible) return null;
            foreach (Form owned in window.OwnedForms)
                if (owned is DialogBackdrop && owned.Visible) return null;
            var backdrop = new DialogBackdrop(window);
            backdrop.Show(window);
            return backdrop;
        }

        public static bool Confirm(Form owner, string caption, string question,
            string acceptText = null, string cancelText = null, bool danger = false)
        {
            using (var body = new Font("PT Sans", 12))
            {
                int height = Math.Max(62, TextRenderer.MeasureText(question, body, new Size(424, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 6);
                using (var dialog = new PixelDialog(caption, 476, 132 + height))
                {
                    var message = new Label { Text = question, Font = body, ForeColor = dialog.ForeColor,
                        TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(26, 57, 424, height) };
                    var yes = new PixelButton(acceptText ?? Lang.Get("Да"), danger ? Negative : Positive, 12)
                    {
                        Bounds = new Rectangle(77, 63 + height, 150, 48), DialogResult = DialogResult.Yes
                    };
                    var no = new PixelButton(cancelText ?? Lang.Get("Нет"), danger ? Positive : Negative, 12)
                    {
                        Bounds = new Rectangle(249, 63 + height, 150, 48), DialogResult = DialogResult.No
                    };
                    dialog.Controls.AddRange(new Control[] { message, yes, no });
                    dialog.AcceptButton = no;
                    dialog.Shown += delegate { no.Focus(); };
                    return dialog.ShowDialog(owner) == DialogResult.Yes;
                }
            }
        }

        private sealed class DialogBackdrop : Form
        {
            private readonly Form window;

            internal override bool SolidOverlay => true;

            public DialogBackdrop(Form window)
            {
                this.window = window;
                StartPosition = FormStartPosition.Manual;
                BackColor = Color.FromArgb(16, 12, 26);
                var chess = window as ChessWindow;
                Opacity = chess == null ? .72 : chess.IsMainMenuVisible ? .94 : .82;
                FollowWindow(null, EventArgs.Empty);
                window.LocationChanged += FollowWindow;
                window.ClientSizeChanged += FollowWindow;
            }



            private void FollowWindow(object sender, EventArgs e)
            {
                Bounds = window.RectangleToScreen(window.ClientRectangle);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    window.LocationChanged -= FollowWindow;
                    window.ClientSizeChanged -= FollowWindow;
                }
                base.Dispose(disposing);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e) { PaintBackdrop(e.Graphics); }

        internal bool HasDialogGraphic(GraphicEffects effect)
        {
            Form root = Owner;
            while (root is PixelDialog) root = root.Owner;
            var chess = root as ChessWindow;
            return chess == null || chess.HasGraphic(effect);
        }

        internal void PaintBackdrop(Graphics graphics)
        {
            bool decorate = HasDialogGraphic(GraphicEffects.Background);
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            if (backdrop == null || backdrop.Size != ClientSize || backdropDecorated != decorate || backdropColor != BackColor)
            {
                if (backdrop != null) backdrop.Dispose();
                backdrop = new Bitmap(ClientSize.Width, ClientSize.Height);
                backdropDecorated = decorate;
                backdropColor = BackColor;
                using (var frame = Graphics.FromImage(backdrop))
                using (var header = new LinearGradientBrush(
                    new Rectangle(7, 7, Math.Max(1, Width - 14), 39), Color.FromArgb(35, 101, 116), Header,
                    LinearGradientMode.Vertical))
                {
                    PixelBackdrop.Paint(frame, ClientRectangle, BackColor, Color.FromArgb(16, 18, 42),
                        Color.FromArgb(130, 102, 155), decorate ? 84 : 0);
                    frame.FillRectangle(header, 7, 7, Width - 14, 39);
                }
            }
            graphics.DrawImageUnscaled(backdrop, 0, 0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var graphics = e.Graphics;
            using (var brass = new Pen(Color.FromArgb(235, 181, 84), 2))
            using (var border = new Pen(Color.FromArgb(25, 19, 34), 2))
            using (var ink = new SolidBrush(ForeColor))
            {
                graphics.DrawRectangle(border, 2, 2, Width - 5, Height - 5);
                graphics.DrawRectangle(brass, 5, 5, Width - 11, Height - 11);
                graphics.DrawLine(brass, 5, 46, Width - 6, 46);
                PixelArt.Corners(graphics, new Rectangle(2, 2, Width - 4, Height - 4), ink, 13);
                string caption = PixelArt.UpperCaption(Text);
                float measured = graphics.MeasureString(caption, title).Width;
                if (measured <= Width - 80) graphics.DrawString(caption, title, ink, 22, 19);
                else
                    using (var fitted = PixelArt.Font(Math.Max(8, (int)(title.Size * (Width - 80) / measured))))
                        graphics.DrawString(caption, fitted, ink, 22, 19 + (title.Size - fitted.Size) / 2);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                title.Dispose();
                if (backdrop != null) { backdrop.Dispose(); backdrop = null; }
            }
        }
    }
}
