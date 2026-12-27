using System.Drawing;

namespace ClassicChess
{
    internal sealed class DifficultyUnlockWindow : PixelDialog
    {
        private readonly Font body = new Font("PT Sans", 13);

        internal DifficultyUnlockWindow(int tier) : base(Lang.Get("Новая сложность"), 642, 312)
        {
            var art = new DialogArtPanel(new Rectangle(22, 61, 146, 174), DialogArt.Gold);
            art.Controls.Add(new DialogIllustration(new Rectangle(6, 11, 134, 152), DialogArt.Gold, DialogArt.Trophy));

            var unlocked = new DialogArtPanel(new Rectangle(182, 61, 438, 83), DialogArt.Gold);
            unlocked.Controls.Add(DialogArt.Caption(Lang.Get("Открыт уровень"), 11, DialogArt.Muted,
                new Rectangle(24, 10, 390, 25), ContentAlignment.MiddleCenter));
            unlocked.Controls.Add(DialogArt.Caption(RogueDifficulty.Name(tier), 19, DialogArt.Gold,
                new Rectangle(24, 38, 390, 33), ContentAlignment.MiddleCenter));

            var warning = new DialogArtPanel(new Rectangle(182, 154, 438, 81), DialogArt.Rose);
            warning.Paint += delegate(object sender, PaintEventArgs e)
            {
                if (HasDialogGraphic(GraphicEffects.Icons))
                    DialogArt.Glyph(e.Graphics, DialogArt.Flag, new Point(15, 33), 2, DialogArt.Rose);
            };
            warning.Controls.Add(DialogArt.Label(Lang.Get("Новый забег заменит текущий в этом слоте."), body, ForeColor,
                new Rectangle(42, 8, 378, 65)));

            var restart = new PixelButton(Lang.Get("Начать новый забег"), Negative)
            {
                Bounds = new Rectangle(22, 244, 293, 51), InlineGlyph = DialogArt.Plus, DialogResult = DialogResult.Yes
            };
            var resume = new PixelButton(Lang.Get("Продолжить забег"), Positive)
            {
                Bounds = new Rectangle(327, 244, 293, 51), InlineGlyph = DialogArt.Back, DialogResult = DialogResult.No
            };
            Controls.AddRange(new Control[] { art, unlocked, warning, restart, resume });
            AcceptButton = resume;
            ActiveControl = resume;
        }

        public static DialogResult Pick(Form owner, int tier)
        {
            using (var dialog = new DifficultyUnlockWindow(tier))
                return dialog.ShowDialog(owner);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) body.Dispose();
        }
    }
}
