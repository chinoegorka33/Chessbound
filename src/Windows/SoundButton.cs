using System;
using System.Drawing;

namespace ClassicChess
{
    internal sealed class SoundButton : Button
    {
        private readonly ToolTip tip = new ToolTip();
        private bool muted, hovered;

        public SoundButton(ChessWindow owner)
        {
            Size = new Size(34, 31);
            Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            Cursor = Cursors.Hand;
            Click += delegate { owner.ToggleSound(); };
            GameAudio.MuteChanged += ShowMute;
            ShowMute(GameAudio.Levels.Muted);
        }

        private void ShowMute(bool value)
        {
            muted = value;
            AccessibleName = Lang.Get(value ? "Включить звук" : "Отключить весь звук");
            tip.SetToolTip(this, AccessibleName);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color ink = muted ? DialogArt.Rose : DialogArt.Mint;
            using (var fill = new SolidBrush(hovered ? DialogArt.Inactive : ProgressArt.Card))
            {
                e.Graphics.FillRectangle(fill, ClientRectangle);
                PixelArt.Frame(e.Graphics, ClientRectangle);
                var icon = new Point((Width - 16) / 2, (Height - 16) / 2);
                DialogArt.Glyph(e.Graphics, DialogArt.Sound, icon, 2, ink);
                if (muted)
                    using (var slash = new Pen(ink, 2))
                        e.Graphics.DrawLine(slash, icon.X - 1, icon.Y + 17, icon.X + 17, icon.Y - 1);
                if (Focused && ShowFocusCues) DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -3, -3));
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                GameAudio.MuteChanged -= ShowMute;
                tip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
