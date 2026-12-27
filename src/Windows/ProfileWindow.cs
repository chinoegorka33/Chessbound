using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed class ProfileWindow : RoyalDialog
{
    private static readonly Kind[] Portraits = [Kind.King, Kind.Knight, Kind.Rook];
    private readonly PlayerProfiles profiles;
    private readonly RoyalCopy notice;
    private readonly Panel[] cards = new Panel[PlayerProfiles.Limit];

    internal ProfileWindow(PlayerProfiles profiles, Size? size = null)
        : base("Игровые профили", size ?? ReadingSize(null, 1260, 734), DialogArt.Profile)
    {
        this.profiles = profiles;
        notice = new RoyalCopy("", TextSize - 1, Gold, 0)
        { Bounds = new(Pad, Head + 4, Width - 2 * Pad, ActionHeight) };
        Controls.Add(notice);
        UpdateCards();
        Footer();
    }

    private void UpdateCards()
    {
        var entries = profiles.Entries.ToArray();
        int w = (Width - 2 * Pad - 2 * Gap) / 3;
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i]?.Dispose();
            var player = i < entries.Length ? entries[i] : null;
            bool active = player != null && player == profiles.Active;
            var card = new Panel { Bounds = new(Pad + i * (w + Gap), Content.Y, w, Content.Height) };
            cards[i] = card;
            Controls.Add(card);
            var r = card.ClientRectangle;
            int slot = i;
            var stats = player?.Summary();
            card.Paint += (_, e) =>
            {
                var g = e.Graphics;
                Royal.Frame(g, r, TextSize, player == null ? Royal.Tile : Royal.Panel);
                if (active) Box(g, Rectangle.Inflate(r, -2, -2), Color.Transparent, 3, Mint, 2);
                var art = Royal.Part(r, 6, 4, 88, 25);
                if (player == null)
                {
                    Royal.Watermark(g, w / 2, r.Height * 37 / 100, Math.Max(3, r.Height / 60));
                    Title(g, Lang.Get("Свободный слот"), Royal.Part(r, 6, 52, 88, 10), TextSize, Muted);
                    return;
                }
                Portrait(g, art, slot, active);
                Title(g, player.Name, Royal.Part(r, 5, 30, 90, 9), TextSize + 3, active ? Mint : Ink);
                Box(g, new(Gap, r.Height * 40 / 100, w - 2 * Gap, 1), Royal.Border);
                var data = stats.Value;
                Title(g, Lang.Get("Завершено партий"), Royal.Part(r, 4, 41, 92, 7), TextSize - 3, Muted);
                void Field(int y, string label, string value, Color color)
                {
                    Title(g, Lang.Get(label), Royal.Part(r, 6, y, 54, 7), TextSize - 2, Ink, -1);
                    Title(g, value, Royal.Part(r, 61, y, 33, 7), TextSize - 1, color, 1);
                }
                Field(48, "Классика", data.Classic.ToString(), Gold);
                Field(55, "Рогалик", data.Runs.ToString(), Gold);
                Field(62, "Побед в забегах", data.Wins.ToString(), Mint);
                Field(69, "Время в игре", data.Duration, Muted);
            };
            string label = Lang.Get(player == null ? "Создать профиль" : active ? "Активный профиль" : "Выбрать профиль");
            var pick = new PixelButton(label, Gold)
            {
                Bounds = Royal.Part(r, 5, player == null ? 74 : 78, 90, 11),
                AccessibleName = player == null ? label : label + " · " + player.Name,
                Enabled = profiles.Available,
                Tip = player?.Name
            };
            if (active) { pick.SelectionAccent = Mint; RoyalPage.StyleChoice(pick); }
            else pick.BattleFace = player == null && profiles.Active != null ? Purple : Gold;
            pick.Click += delegate
            {
                if (player == null)
                {
                    string name = ProfileNameWindow.Pick(this, profiles);
                    if (name == null) return;
                    if (!profiles.Create(name)) { notice.Text = Lang.Get("Не удалось создать профиль."); return; }
                }
                else if (!profiles.Select(player)) { notice.Text = Lang.Get("Не удалось выбрать профиль."); return; }
                DialogResult = DialogResult.OK;
            };
            card.Controls.Add(pick);
            if (player == null) continue;
            var delete = new PixelButton(Lang.Get("Удалить"), Negative)
            {
                Bounds = Royal.Part(r, 18, 89, 64, 9),
                AccessibleName = Lang.Get("Удалить профиль ") + player.Name
            };
            delete.RoyalPaint = (g, box, over) =>
            {
                if (over) Royal.TileBox(g, box, false, true);
                Glyph(g, DialogArt.Delete, Royal.Part(box, 8, 18, 20, 64), Royal.Rose);
                Title(g, delete.Text, Royal.Part(box, 27, 0, 65, 100), TextSize - 3, Royal.Rose);
            };
            delete.Click += delegate
            {
                if (!ActionConfirmationWindow.ConfirmProfileDeletion(this, player.Name)) return;
                if (!profiles.Delete(player)) { notice.Text = Lang.Get("Не удалось удалить профиль."); return; }
                notice.Text = Lang.Get("Профиль удалён.");
                UpdateCards();
                cards[0].Controls[0].Focus();
            };
            card.Controls.Add(delete);
        }
        if (!profiles.Available) notice.Text = Lang.Get("Не удалось открыть данные профилей.");
        if (notice.Text == "") notice.Text = profiles.Active == null ? Lang.Get("Создать профиль") : Lang.Get("Активный профиль: ") + profiles.Active.Name;
        Invalidate(true);
    }

    private static void Portrait(Graphics g, Rectangle area, int slot, bool active)
    {
        int u = Math.Max(2, area.Height / 20), x = area.X + area.Width / 2, y = area.Y;
        var edge = active ? Mint : Gold;
        Color cloth = slot switch { 0 => RGB(0x872745), 1 => RGB(0x294375), _ => RGB(0x633879) };
        Box(g, new(x - 11 * u, y, 22 * u, u), edge);
        for (int j = 0; j < 18; j++)
        {
            int w = 8 - Math.Max(0, j - 13) * 2;
            int rim = j > 13 ? 2 : 1;
            Box(g, new(x - (w + rim) * u, y + j * u, 2 * (w + rim) * u, u), edge);
            if (w > 0) Box(g, new(x - w * u, y + j * u, w * 2 * u, u), cloth);
        }
        PixelArt.DrawPiece(g, new(x - 7 * u, y, 14 * u, 14 * u), (int)Portraits[slot]);
        foreach (int d in new[] { -1, 1 }) Star(g, x + 13 * d * u, y + 8 * u, 2 * u, edge);
    }

    public static void Open(Form owner, PlayerProfiles profiles)
    {
        using var dialog = new ProfileWindow(profiles);
        dialog.ShowDialog(owner);
    }

    internal sealed class ProfileNameWindow : RoyalDialog
    {
        private readonly Font inputFont = new("BoldPixels", 24, FontStyle.Regular, GraphicsUnit.Pixel);
        private string selectedName;

        internal ProfileNameWindow(PlayerProfiles profiles) : base("Создать профиль", new Size(604, 326), DialogArt.Profile)
        {
            var caption = new RoyalLabel(Lang.Get("Имя профиля"), new(28, 78, 470, 34), Ink, 17);
            var name = new TextBox
            {
                Bounds = new(28, 121, 548, 50),
                MaxLength = 22,
                Font = inputFont,
                BackColor = Royal.Tile,
                ForeColor = Ink,
                AccessibleName = caption.Text
            };
            var length = new RoyalLabel("0 / 22", new(492, 78, 84, 34), Muted, 14, 1);
            var error = new RoyalCopy("", 15, Royal.Rose) { Bounds = new(28, 178, 548, 64) };
            var cancel = new PixelButton(Lang.Get("Отмена"), Purple)
            { Bounds = new(28, 252, 238, 50), BattleFace = Purple, DialogResult = DialogResult.Cancel };
            var create = new PixelButton(Lang.Get("Создать"), Gold) { Bounds = new(338, 252, 238, 50), BattleFace = Gold };
            name.TextChanged += delegate { length.Text = name.Text.Length + " / 22"; error.Text = ""; };
            create.Click += delegate
            {
                string value = name.Text.Trim();
                if (!PlayerProfiles.ValidName(value)) { error.Text = Lang.Get("Введите имя профиля."); name.Focus(); return; }
                if (profiles.Entries.Any(p => string.Equals(p.Name, value, StringComparison.OrdinalIgnoreCase)))
                { error.Text = Lang.Get("Такое имя уже используется."); name.Focus(); return; }
                selectedName = value;
                DialogResult = DialogResult.OK;
            };
            Controls.AddRange([caption, name, length, error, create, cancel]);
            AcceptButton = create;
            ActiveControl = name;
            Shown += delegate { name.Focus(); };
        }

        public static string Pick(Form owner, PlayerProfiles profiles)
        {
            using var dialog = new ProfileNameWindow(profiles);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.selectedName : null;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) inputFont.Dispose();
        }
    }
}
