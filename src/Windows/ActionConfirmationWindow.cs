using System.Drawing;

namespace ClassicChess
{
    internal sealed class ActionConfirmationWindow : RoyalDialog
    {
        private ActionConfirmationWindow(string title, string message, string action, Color actionFace, string[] icon)
            : base(title, new Size(610, 290 + ExtraMessageHeight(message)), icon)
        {
            int top = Height - Pad - 50;
            var copy = new RoyalCopy(message, 16, BattleArt.Ink, 0)
            { Bounds = Rectangle.FromLTRB(Pad + 8, Head + Gap, Width - Pad - 8, top - Gap) };
            Controls.Add(copy);
            int width = (Width - 2 * Pad - Gap) / 2;
            if (action != null)
            {
                Controls.Add(new PixelButton(action, actionFace)
                {
                    Bounds = new Rectangle(Pad, top, width, 50),
                    BattleFace = actionFace,
                    DialogResult = DialogResult.Yes
                });
            }
            var cancel = new PixelButton(Lang.Get(action == null ? "Закрыть" : "Отмена"), BattleArt.Purple)
            {
                Bounds = new Rectangle(action == null ? (Width - width) / 2 : Width - Pad - width, top, width, 50),
                BattleFace = BattleArt.Purple,
                DialogResult = DialogResult.No
            };
            Controls.Add(cancel);
            AcceptButton = cancel;
            ActiveControl = cancel;
            Shown += delegate { cancel.Focus(); };
        }

        private static int ExtraMessageHeight(string message)
        {
            using var copy = new RoyalCopy(message, 16, BattleArt.Ink);
            return System.Math.Max(0, copy.Measure(566) - 130);
        }

        public static bool ConfirmExit(Form owner, bool network)
        {
            string message = network ? Lang.Get("Выйти из игры и прервать сетевую партию?") : Lang.Get("Выйти из игры?");
            using (var dialog = new ActionConfirmationWindow(Lang.Get("Выход"), message, Lang.Get("Выход"),
                network ? Negative : Color.FromArgb(117, 79, 65), DialogArt.Door))
                return dialog.ShowDialog(owner) == DialogResult.Yes;
        }

    internal static bool ConfirmLeaveNetwork(Form owner)
    {
        using var dialog = new ActionConfirmationWindow(Lang.Get("Покинуть партию?"),
            Lang.Get("Связь с соперником будет закрыта."), Lang.Get("Главное меню"), Negative, DialogArt.Door);
        return dialog.ShowDialog(owner) == DialogResult.Yes;
    }

        public static bool ConfirmResignation(Form owner, string message)
        {
            using (var dialog = new ActionConfirmationWindow(Lang.Get("Сдаться?"), message, Lang.Get("Сдаться"),
                Negative, DialogArt.Flag))
                return dialog.ShowDialog(owner) == DialogResult.Yes;
        }

        public static bool ConfirmProfileDeletion(Form owner, string name)
        {
            using (var dialog = new ActionConfirmationWindow(Lang.Get("Удалить профиль?"),
                name + "\n" + Lang.Get("Сохранения и статистика этого профиля будут удалены."), Lang.Get("Удалить"),
                Negative, DialogArt.Delete))
                return dialog.ShowDialog(owner) == DialogResult.Yes;
        }

        internal static bool ConfirmHeroReset(Form owner, string message)
        {
            using var dialog = new ActionConfirmationWindow(Lang.Get("Сменить короля?"), message, Lang.Get("Сбросить"), Negative, DialogArt.Shield);
            return dialog.ShowDialog(owner) == DialogResult.Yes;
        }

        public static bool ConfirmMatchEnd(Form owner, string message)
        {
            using (var dialog = new ActionConfirmationWindow(Lang.Get("Завершить партию?"), message, Lang.Get("Завершить"),
                Negative, DialogArt.Archive))
                return dialog.ShowDialog(owner) == DialogResult.Yes;
        }

        public static void ShowMatchEndError(Form owner, string message)
        {
            using (var dialog = new ActionConfirmationWindow(Lang.Get("Завершение партии"), message, null,
                Negative, DialogArt.Archive))
                dialog.ShowDialog(owner);
        }

    }
}
