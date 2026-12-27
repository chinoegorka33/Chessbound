using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal enum PauseAction { Resume, MainMenu, Resign, Settings, Guide, Exit }

internal sealed class PauseWindow : RoyalDialog
{
    private PauseAction Choice { get; set; }
    private readonly Rectangle hall;

    internal PauseWindow(bool canResign, string notice, Size? size = null)
        : base("Меню партии", size ?? new Size(530, Math.Min(650, Application.Area.Height - 24)), UiGlyph.Crown)
    {
        var area = Rectangle.FromLTRB(Pad, Head + Gap, Width - Pad, Height - Pad);
        Rectangle Part(int x, int y, int w, int h) => Royal.Part(area, x, y, w, h);
        hall = Part(0, 0, 100, string.IsNullOrEmpty(notice) ? 29 : 20);
        if (!string.IsNullOrEmpty(notice))
            Controls.Add(new RoyalCopy(notice, TextSize - 1, Muted, 0) { Bounds = Part(0, 20, 100, 10) });
        void Add(PauseAction action, string text, Rectangle rect, Color face, string[] glyph = null)
        {
            var button = new PixelButton(Lang.Get(text), face)
            {
                Bounds = rect,
                BattleFace = face,
                Enabled = action != PauseAction.Resign || canResign
            };
            if (glyph != null)
                button.RoyalPaint = (g, r, over) =>
                {
                    Royal.TileBox(g, r, false, over);
                    if (HasDialogGraphic(GraphicEffects.Icons))
                        Glyph(g, glyph, Royal.Part(r, 6, 20, 16, 60), over ? Gold : Muted);
                    Title(g, button.Text, Royal.Part(r, 24, 0, 71, 100), TextSize + 1, over ? Gold : Ink);
                };
            button.Click += delegate { Choice = action; DialogResult = DialogResult.OK; };
            Controls.Add(button);
            if (action == PauseAction.Resume) AcceptButton = button;
        }
        Add(PauseAction.Resume, "Продолжить", Part(0, 32, 100, 13), Gold);
        Add(PauseAction.Settings, "Настройки", Part(0, 48, 49, 11), Purple, DialogArt.Gear);
        Add(PauseAction.Guide, "Справочник", Part(51, 48, 49, 11), Purple, DialogArt.Book);
        Add(PauseAction.MainMenu, "Главное меню", Part(0, 62, 100, 11), Purple);
        Add(PauseAction.Exit, "Выход", Part(0, 75, 100, 10), Royal.Tile);
        Add(PauseAction.Resign, "Сдаться", Part(0, 90, 100, 10), Negative);
        ActiveControl = AcceptButton;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        Royal.Art(e.Graphics, hall, Royal.Hall);
        int y = Height - Pad - (Height - Pad - hall.Top) / 8;
        Box(e.Graphics, new(Pad, y, Width - 2 * Pad, 1), Royal.Border);
        Star(e.Graphics, Width / 2, y, 4, Gold, true);
    }

    public static PauseAction Pick(Form owner, bool canResign, string notice)
    {
        using var menu = new PauseWindow(canResign, notice);
        return menu.ShowDialog(owner) == DialogResult.OK ? menu.Choice : PauseAction.Resume;
    }
}