using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed partial class CheckersWindow
{
    private static readonly Color[] HeroColors = [Mint, Royal.Rose, RGB(0xc8a0ff), Gold];
    private static string[] HeroIcon(int index) => index switch { 0 => Crest, 1 => Sword, 2 => Hourglass, _ => Crown };
    private readonly RoyalCopy[] levels = new RoyalCopy[Heroism.MaxLevel];
    private HeroPath selectedHero = HeroPath.Defense;
    private RoyalCopy heroStatus, specialty;
    private PixelButton buyHero, resetHero;
    private HeroPath CurrentKing => developerMode ? DeveloperHero : progress.Hero;
    private bool HeroLocked => CurrentKing != HeroPath.None && CurrentKing != selectedHero;
    private int HeroLevel => developerMode ? Heroism.MaxLevel : progress.Hero == selectedHero ? progress.HeroLevel : 0;

    private void BuildCourt()
    {
        heroes.Paint += DrawCourt;
        var area = heroes.ClientRectangle;
        int pitch = (area.Width + Gap) / Heroism.Count;
        for (int i = 0; i < Heroism.Count; i++)
        {
            int index = i;
            var path = (HeroPath)(i + 1);
            var button = new PixelButton(Heroism.Name(path), Royal.Tile)
            {
                Bounds = new(i * pitch, 0, pitch - Gap, area.Height * 15 / 100),
                AccessibleDescription = Heroism.Title(path) + " · " + Heroism.Ability(path)
            };
            button.RoyalPaint = (g, r, over) =>
            {
                bool active = path == selectedHero;
                Color accent = HeroColors[index];
                Royal.TileBox(g, r, active, over);
                if (HasDialogGraphic(GraphicEffects.Icons))
                    Glyph(g, HeroIcon(index), Royal.Part(r, 4, 17, 18, 66), accent);
                Title(g, button.Text, Royal.Part(r, 22, 7, 56, 48), TextSize + 3, active ? accent : Ink);
                Title(g, Heroism.Title(path), Royal.Part(r, 18, 53, 64, 37), TextSize - 2, active ? Ink : Muted);
                if (CurrentKing == path) Glyph(g, DialogArt.Check, Royal.Part(r, 82, 19, 13, 62), Mint);
            };
            button.Click += delegate
            {
                selectedHero = path;
                if (developerMode) DeveloperHero = path;
                failed = false;
                RefreshPage();
            };
            heroes.Controls.Add(button);
        }

        specialty = new RoyalCopy("", TextSize - 1, Ink, 0) { Bounds = Royal.Part(area, 2, 60, 28, 19) };
        for (int i = 0; i < levels.Length; i++)
        {
            levels[i] = new RoyalCopy("", TextSize, Ink) { Bounds = Royal.Part(area, 48, 18 + 22 * i, 50, 18) };
            heroes.Controls.Add(levels[i]);
        }
        heroStatus = new RoyalCopy("", TextSize - 1, Muted, 0) { Bounds = Royal.Part(area, 26, 84, 48, 16) };
        Rectangle Action(int x) => Royal.Part(area, x, 84, 25, 16) with
        {
            Y = area.Height * 92 / 100 - ActionHeight / 2, Height = ActionHeight
        };
        resetHero = new PixelButton(Lang.Get("Сменить короля"), Negative)
            { Bounds = Action(0), BattleFace = Negative };
        resetHero.Click += delegate { ResetHero(); };
        buyHero = new PixelButton("", Gold) { Bounds = Action(75), BattleFace = Gold };
        buyHero.Click += delegate
        {
            failed = !progress.BuyHero(selectedHero);
            GameAudio.Play(failed ? AudioCue.Invalid : AudioCue.Upgrade);
            RefreshPage();
        };
        heroes.Controls.AddRange([specialty, heroStatus, buyHero, resetHero]);
    }

    private string HeroStatus()
    {
        if (failed) return Lang.Get("Не удалось сохранить изменения.");
        if (developerMode) return Lang.Get("Король выбран для нового забега.");
        if (HeroLocked) return Lang.Format("Сначала смените короля. Сейчас отряд возглавляет {0}.", Heroism.Name(CurrentKing));
        if (HeroLevel < Heroism.MaxLevel && progress.Checkers < Heroism.Price(HeroLevel + 1))
            return Lang.Get("Не хватает шашек.");
        return HeroLevel == 0 ? Lang.Get("Выберите короля для своего отряда.") :
            Lang.Format("Ваш король · {0}", Heroism.Name(CurrentKing));
    }

    private void ResetHero()
    {
        string question = Lang.Get("Возврат шашек — ") + progress.HeroRefund + Lang.Get(".\n75% затрат, округляя вниз.\n") +
            Lang.Get("Вы сможете выбрать другого короля.");
        if (!ActionConfirmationWindow.ConfirmHeroReset(this, question)) return;
        failed = !progress.ResetHero();
        GameAudio.Play(failed ? AudioCue.Invalid : AudioCue.Refund);
        RefreshPage();
    }

    private void RefreshCourt()
    {
        int level = HeroLevel;
        specialty.Text = Heroism.Specialty(selectedHero);
        for (int i = 0; i < levels.Length; i++)
            levels[i].Text = Heroism.Effect(selectedHero, i + 1);
        buyHero.Enabled = !developerMode && progress.CanBuyHero(selectedHero);
        buyHero.Text = HeroLocked ? Lang.Get("Другой король") : level == Heroism.MaxLevel ? Lang.Get("Макс. уровень") :
            Lang.Format(level == 0 ? "Выбрать за {0}" : "Улучшить за {0}", Heroism.Price(level + 1));
        resetHero.Enabled = !developerMode && progress.Available && progress.Hero != HeroPath.None;
        heroStatus.Text = HeroStatus();
        heroStatus.ForeColor = failed ? Royal.Rose : HeroLocked ? Gold : Muted;
    }

    private void DrawCourt(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = heroes.ClientRectangle;
        int index = (int)selectedHero - 1;
        var accent = HeroColors[index];
        var portrait = Royal.Part(r, 0, 17, 32, 64);
        Royal.Frame(g, portrait, TextSize);
        DrawKing(g, Royal.Part(portrait, 5, 5, 90, 39), index, accent);
        Title(g, Heroism.Ability(selectedHero), Royal.Part(portrait, 4, 45, 92, 12), TextSize + 3, Ink);
        Title(g, Lang.Get(" · 1 раз за бой").TrimStart(' ', '·'), Royal.Part(portrait, 4, 56, 92, 9), TextSize - 2, accent);
        Box(g, Royal.Part(portrait, 10, 66, 80, 1) with { Height = 1 }, Royal.Border);
        for (int i = 0; i < levels.Length; i++)
        {
            bool owned = i < HeroLevel, next = i == HeroLevel && !HeroLocked;
            var row = Royal.Part(r, 33, 17 + 22 * i, 67, 20);
            var edge = owned ? Mint : next ? Gold : Royal.Border;
            Box(g, Rectangle.Inflate(row, -1, -1), owned ? Royal.Selected : Royal.Panel, 4, edge);
            Title(g, Lang.Get("Ур. ") + (i + 1), Royal.Part(row, 1, 8, 18, 44), TextSize + 2, owned ? Mint : Ink);
            Title(g, owned ? Lang.Get("Куплено") : Heroism.Price(i + 1) + Lang.Get(" шашек"),
                Royal.Part(row, 1, 52, 18, 36), TextSize - 2, owned ? Mint : Gold);
            Box(g, Royal.Part(row, 20, 15, 1, 70) with { Width = 1 }, edge);
        }
    }

    // Pixel portraits use the king's heraldic colours and a distinct crown silhouette.
    private static void DrawKing(Graphics g, Rectangle area, int index, Color accent)
    {
        int u = Math.Max(1, Math.Min(area.Width / 32, area.Height / 25));
        var center = UiMotion.Center(area);
        var saved = g.Save();
        g.TranslateTransform(center.X - u * 16, center.Y - u * 12);
        g.ScaleTransform(u, u);
        UiMotion.Glow(g, 16, 12, 16, accent, .25f);
        using var paint = new SolidBrush(Night);
        void Rect(int x, int y, int w, int h, Color fill)
        {
            paint.Color = fill;
            g.FillRectangle(paint, x, y, w, h);
        }
        var cloth = index switch { 0 => RGB(0x1e746b), 1 => RGB(0x9a2940), 2 => RGB(0x6736a5), _ => RGB(0x375b99) };
        var hair = index switch { 0 => RGB(0x677997), 1 => RGB(0xa43925), 2 => RGB(0x9481a8), _ => RGB(0x3e2241) };
        var light = index switch { 0 => RGB(0xd0eaff), 1 => RGB(0xff873a), 2 => Ink, _ => RGB(0x865059) };
        var face = index == 3 ? RGB(0xba6641) : RGB(0xf59968);
        var skin = index == 3 ? RGB(0xfaad69) : RGB(0xffd095);
        var brass = RGB(0xc76c29);
        Rect(4, 19, 24, 5, Night);
        Rect(6, 17, 20, 6, Night);
        Rect(5, 20, 22, 4, cloth);
        Rect(7, 18, 18, 5, cloth);
        Rect(8, 6, 16, 14, Night);
        Rect(9, 6, 14, 14, hair);
        Rect(10, 8, 12, 9, face);
        Rect(11, 9, 9, 6, skin);
        Rect(9, 10, 4, 1, hair);
        Rect(18, 10, 4, 1, hair);
        Rect(12, 11, 2, 2, Night);
        Rect(18, 11, 2, 2, Night);
        Rect(15, 12, 2, 2, face);
        Rect(10, 15, 12, 5, hair);
        Rect(12, 19, 8, index == 2 ? 4 : 2, hair);
        Rect(12, 14, 8, 2, light);
        Rect(11, 15, 2, 2, light);
        Rect(19, 15, 2, 2, light);
        Rect(14, 16, 4, 1, Night);
        Rect(14, 18, 3, index == 2 ? 4 : 2, light);
        Rect(8, 5, 16, 4, brass);
        Rect(9, 5, 14, 3, Gold);
        for (int side = 0; side < 2; side++)
        {
            int x = side == 0 ? 8 : 21;
            Rect(x, 2, 3, 5, Gold);
            Rect(x, 2, 2, 2, Ink);
            if (index is 1 or 3) Rect(x, 0, 2, 2, Gold);
            if (index == 2) Rect(x + (side == 0 ? 3 : -2), 3, 2, 3, Ink);
            Rect(side == 0 ? 7 : 22, 19, 3, 3, Gold);
            Rect(side == 0 ? 5 : 25, 20, 2, 1, accent);
        }
        Rect(14, 2, 4, 5, Gold);
        Rect(15, 0, 2, 2, Ink);
        Rect(14, 4, 4, 4, cloth);
        Rect(15, 5, 2, 2, accent);
        Rect(15, 5, 1, 1, Ink);
        if (index == 1) Rect(17, 11, 4, 2, Night);
        if (index == 3) Rect(14, 18, 4, 1, Gold);
        Star(g, 3, 8, 2, accent);
        Star(g, 28, 13, 2, Ink);
        g.Restore(saved);
    }
}
