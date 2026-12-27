using System.Drawing;

namespace ClassicChess
{
    internal sealed class ActionWindow : PixelDialog
    {
        private ActionWindow(string title, string message, string[] labels, bool[] enabled, int selected)
            : base(title, 440, 67 + labels.Length * 47 + (message == null ? 0 : 76))
        {
            int y = 54;
            if (message != null)
            {
                var font = new Font("PT Sans", 12);
                var label = new Label { Text = message, Font = font, ForeColor = ForeColor, 
                    TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(24, y, 392, 69) };
                label.Disposed += delegate { font.Dispose(); };
                Controls.Add(label);
                y += 76;
            }
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                var button = new PixelButton(labels[i], i == selected ? Positive : Color.FromArgb(59, 58, 83))
                {
                    Bounds = new Rectangle(43, y + i * 47, 354, 45),
                    Enabled = enabled == null || enabled[i]
                };
                button.Click += delegate { Choice = index; DialogResult = DialogResult.OK; };
                Controls.Add(button);
                if (i == selected && button.Enabled) Shown += delegate { button.Focus(); };
            }
        }

        private int Choice { get; set; }

        public static int Pick(Form owner, string title, string message, string[] labels, bool[] enabled = null, int selected = 0)
        {
            using (var dialog = new ActionWindow(title, message, labels, enabled, selected))
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Choice : -1;
        }
    }
}
