using System;
using System.Drawing;

namespace ClassicChess
{
    internal sealed class PixelSlider : Control
    {
        private int value;
        public event EventHandler ValueChanged;
        public event EventHandler Preview;

        public PixelSlider(string caption, int initial)
        {
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleName = caption;
            Value = initial;
        }

        public int Value
        {
            get { return value; }
            set
            {
                int next = Math.Max(0, Math.Min(100, value));
                if (this.value == next) return;
                this.value = next;
                AccessibleDescription = next + "%";
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            return key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down ||
                key == Keys.Home || key == Keys.End || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch (e.KeyCode)
            {
                case Keys.Left:
                case Keys.Down: Value--; break;
                case Keys.Right:
                case Keys.Up: Value++; break;
                case Keys.Home: Value = 0; break;
                case Keys.End: Value = 100; break;
                default: return;
            }
            e.Handled = true;
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (IsInputKey(e.KeyCode) && Preview != null) Preview(this, EventArgs.Empty);
        }

        private void SetFromX(int x)
        {
            if (Width > 16) Value = (int)Math.Round((x - 8) * 100.0 / (Width - 16));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            Capture = true;
            SetFromX(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture) SetFromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            SetFromX(e.X);
            Capture = false;
            if (Preview != null) Preview(this, EventArgs.Empty);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int y = Height / 2, track = Math.Max(1, Width - 16), thumb = 8 + track * Value / 100;
            int h = Math.Clamp(Height / 5, 6, 12), k = Math.Max(5, h * 3 / 4);
            var g = e.Graphics;
            BattleArt.Box(g, new(8, y - h / 2, track, h), BattleArt.RGB(0x65415e), 2);
            if (thumb > 8) BattleArt.Box(g, new(8, y - h / 2, thumb - 8, h), BattleArt.Mint, 2);
            BattleArt.Box(g, new(thumb - k, y - h - 2, k * 2, h * 2 + 4), BattleArt.Gold, 2, BattleArt.Night, 2);
            if (Focused && ShowFocusCues)
            {
                using var brush = new SolidBrush(BattleArt.Gold);
                PixelArt.Corners(g, Rectangle.Inflate(ClientRectangle, -1, -1), brush, 5);
            }
        }
    }
}
