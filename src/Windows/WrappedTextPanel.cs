using System;
using System.Drawing;

namespace ClassicChess
{
    internal sealed class WrappedTextPanel : Panel
    {
        private readonly Label[] rows;
        private int contentHeight, scroll, dragOffset;
        private bool dragging;
        private const int Gutter = 10;

        public int MeasureContent(int width)
        {
            int height = 0;
            foreach (var row in rows)
                if (!string.IsNullOrEmpty(row.Text)) height += RowHeight(row, Math.Max(1, width - 2)) + 6;
            return Math.Max(0, height - 6);
        }

        public WrappedTextPanel(params Label[] rows)
        {
            this.rows = rows;
            TabStop = false;
            Controls.AddRange(rows);
            foreach (var row in rows) row.MouseDown += delegate { if (TabStop) Focus(); };
        }

        public void Fit()
        {
            if (rows == null || Width < 1 || Height < 1) return;
            SuspendLayout();
            scroll = 0;
            int width = Math.Max(1, Width - 2);
            contentHeight = PlaceRows(width);
            if (contentHeight > Height)
                contentHeight = PlaceRows(Math.Max(1, width - Gutter));
            TabStop = contentHeight > Height;
            ResumeLayout();
            Invalidate();
        }

        private int PlaceRows(int width)
        {
            int y = 0;
            foreach (var row in rows)
            {
                row.Visible = !string.IsNullOrEmpty(row.Text);
                if (string.IsNullOrEmpty(row.Text)) continue;
                int height = RowHeight(row, width);
                row.SetBounds(0, y, width, height);
                y += height + 6;
            }
            return Math.Max(0, y - 6);
        }

        private static int RowHeight(Label row, int width)
        {
            if (row is RoyalCopy copy) return copy.Measure(width);
            if (row is RoyalLabel title) return Math.Max(title.Pixels * 2, title.MinimumSize.Height);
            if (row is PixelCaption) return Math.Max(20, row.MinimumSize.Height);
            return TextRenderer.MeasureText(row.Text, row.Font, new Size(width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height + 2;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Fit();
        }

        private Rectangle Thumb
        {
            get
            {
                int height = Math.Min(Height, Math.Max(18, (int)((long)Height * Height / Math.Max(1, contentHeight))));
                int top = (int)((long)scroll * (Height - height) / Math.Max(1, contentHeight - Height));
                return new Rectangle(Width - 7, top, 5, height);
            }
        }

        private void ScrollTo(int target)
        {
            int next = Math.Max(0, Math.Min(target, contentHeight - Height));
            if (next == scroll) return;
            SuspendLayout();
            foreach (var row in rows) row.Top += scroll - next;
            scroll = next;
            ResumeLayout();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!TabStop || Width <= Gutter) return;
            using (var rail = new SolidBrush(Color.FromArgb(59, 49, 75)))
            using (var thumb = new SolidBrush(Color.FromArgb(169, 136, 126)))
            {
                e.Graphics.FillRectangle(rail, Width - 7, 0, 5, Height);
                e.Graphics.FillRectangle(thumb, Thumb);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (TabStop) ScrollTo(scroll - e.Delta * 48 / 120);
            else base.OnMouseWheel(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!TabStop || e.Button != MouseButtons.Left) return;
            Focus();
            if (e.X < Width - Gutter) return;
            var thumb = Thumb;
            dragOffset = thumb.Contains(e.Location) ? e.Y - thumb.Top : thumb.Height / 2;
            dragging = true;
            Capture = true;
            DragThumb(e.Y);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging && TabStop) DragThumb(e.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = false;
            Capture = false;
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) dragging = false;
        }

        private void DragThumb(int y)
        { ScrollTo((int)((long)(y - dragOffset) * (contentHeight - Height) / Math.Max(1, Height - Thumb.Height))); }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.PageUp || keyData == Keys.PageDown ||
                base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch (e.KeyCode)
            {
                case Keys.Up: ScrollTo(scroll - 18); break;
                case Keys.Down: ScrollTo(scroll + 18); break;
                case Keys.PageUp: ScrollTo(scroll - Height); break;
                case Keys.PageDown: ScrollTo(scroll + Height); break;
                default: return;
            }
            e.Handled = true;
        }
    }
}
