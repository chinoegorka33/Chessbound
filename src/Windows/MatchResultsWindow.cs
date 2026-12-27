using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using static ClassicChess.BattleArt;
using static ClassicChess.Royal;

namespace ClassicChess;

internal sealed class MatchResultsWindow : RoyalDialog
{
    private readonly Panel report, archivePanel;
    private readonly ListBox list;
    private readonly RoyalCopy score, message;
    private readonly string notice;
    private ArchiveEntry selected;
    private ArchiveEntry[] entries = [];
    private bool failed, loaded;
    private int filter;

    internal MatchResultsWindow(ArchiveEntry entry, Size size, string notice = null)
        : base(entry == null ? "Завершённые партии" : entry.Run.HasValue ? "Итоги забега" : "Итоги партии",
            size, entry == null ? DialogArt.Book : DialogArt.Trophy)
    {
        this.notice = notice;
        var body = Content;
        if (entry == null)
        {
            int w = body.Width * 39 / 100;
            archivePanel = new Panel { Bounds = new(body.X, body.Y, w, body.Height), BackColor = Royal.Panel };
            archivePanel.Paint += (_, e) => Royal.Frame(e.Graphics, archivePanel.ClientRectangle, TextSize);
            int rows = Math.Clamp((body.Height - 2 * Gap) / 73, 5, 8);
            int step = (body.Height - 2 * Gap) / rows;
            list = new ListBox
            {
                ItemHeight = step,
                BackColor = Royal.Panel,
                AccessibleName = Lang.Get("Завершённые партии"),
                Bounds = new(Gap, Gap, w - 2 * Gap, step * rows)
            };
            list.DrawItem += DrawEntry;
            list.MouseMove += delegate { list.Invalidate(); };
            list.MouseLeave += delegate { list.Invalidate(); };
            list.SelectedIndexChanged += delegate { if (list.SelectedItem is ArchiveEntry item) Display(item); };
            archivePanel.Controls.Add(list);
            Controls.Add(archivePanel);
            body = Rectangle.FromLTRB(body.X + w + Gap, body.Y, body.Right, body.Bottom);
        }
        else body = Rectangle.FromLTRB(Pad, Head + Gap, Width - Pad, body.Bottom);

        report = new Panel { Bounds = body, BackColor = Royal.Panel };
        report.Paint += DrawReport;
        var r = report.ClientRectangle;
        score = new RoyalCopy("", TextSize * 2, Gold, 0) { Bounds = Part(r, 28, 21, 66, 15) };
        message = new RoyalCopy("", TextSize - 2, Muted, 0) { Bounds = Part(r, 4, 82, 92, 15) };
        report.Controls.AddRange([score, message]);
        Controls.Add(report);
        Footer();
        if (entry == null) Tabs(["Все партии", "Рогалик", "Классика"], 0, Filter);
        else Display(entry);
    }

    private void Filter(int mode)
    {
        filter = mode;
        var previous = selected;
        list.Items.Clear();
        list.Items.AddRange(entries.Where(e => mode == 0 || e.Run.HasValue == (mode == 1)).ToArray());
        bool any = list.Items.Count > 0;
        archivePanel.Visible = report.Visible = any;
        if (any) list.SelectedIndex = previous != null && list.Items.Contains(previous) ? list.Items.IndexOf(previous) : 0;
        Invalidate(true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        if (list == null || list.Items.Count != 0) return;
        var r = Content;
        if (HasDialogGraphic(GraphicEffects.Icons)) Art(e.Graphics, Part(r, 26, 6, 48, 59), Royal.Archive);
        string text = !loaded ? "Загрузка архива…" : failed ? "Не удалось прочитать архив." :
            entries.Length == 0 ? "Архив пока пуст." : "В этом разделе пока нет партий.";
        Title(e.Graphics, Lang.Get(text), Part(r, 4, 66, 92, 20), TextSize + 3, failed ? Rose : Muted);
    }

    private void DrawEntry(object sender, DrawItemEventArgs e)
    {
        var item = (ArchiveEntry)list.Items[e.Index];
        var r = ListRow(list, e);
        var g = e.Graphics;
        bool run = item.Run.HasValue;
        int n = Math.Min(TextSize, Math.Max(11, r.Height / 4));
        if (HasDialogGraphic(GraphicEffects.Icons))
        {
            int side = Math.Min(r.Height - 6, r.Width / 6);
            PixelArt.DrawPiece(g, new(r.X, r.Y + (r.Height - side) / 2, side, side), (int)(run ? Kind.Knight : item.Mode < 0 ? Kind.Rook : Kind.King));
            r = Rectangle.FromLTRB(r.Left + side + 6, r.Top, r.Right, r.Bottom);
        }
        string value = run ? Lang.Score(item.Run.Value.Points) : item.Stats.FirstWins + " – " + item.Stats.SecondWins;
        Title(g, item.ModeName, Part(r, 0, 4, run ? 48 : 71, 48), n, Ink, -1);
        Title(g, value, Part(r, run ? 50 : 73, 4, run ? 50 : 27, 48), n, run ? Gold : Mint, 1);
        Title(g, Date(item), Part(r, 0, 52, 100, 42), Math.Max(10, n - 3), Muted, -1);
    }

    private static string Date(ArchiveEntry e) => e.SavedAt.ToLocalTime().ToString("g", Lang.Culture);

    private void Display(ArchiveEntry entry)
    {
        selected = entry;
        score.Visible = entry.Run.HasValue;
        score.Text = entry.Run.HasValue ? Lang.Score(entry.Run.Value.Points) : "";
        message.Text = string.Join("\n", new[]{failed?Lang.Get("Часть записей недоступна."):null,
            notice,entry.PartialHistory?Lang.Get("В старом сохранении часть данных отсутствует."):null}
            .Where(s => !string.IsNullOrEmpty(s)));
        message.ForeColor = failed ? Gold : Muted;
        report.AccessibleName = entry.ToString();
        report.Invalidate(true);
    }

    private void DrawReport(object sender, PaintEventArgs e)
    {
        if (selected == null) return;
        var g = e.Graphics;
        var r = report.ClientRectangle;
        Royal.Frame(g, r, TextSize);
        Title(g, selected.DeveloperRun ? Lang.Get("Режим разработчика") : selected.ModeName,
            Part(r, 5, 4, 49, 10), TextSize, selected.DeveloperRun ? Rose : Ink, -1);
        Title(g, Date(selected), Part(r, 55, 4, 40, 10), TextSize - 2, Muted, 1);
        if (selected.Run.HasValue) DrawRun(g, r, selected.Run.Value);
        else DrawClassic(g, r, selected.Stats);
    }

    private void Metric(Graphics g, Rectangle r, string name, string value, Color accent)
    {
        Box(g, r, Royal.Tile, 4);
        Title(g, name, Part(r, 4, 8, 92, 37), TextSize - 2, Muted);
        Title(g, value, Part(r, 4, 47, 92, 41), TextSize + 5, accent);
    }

    private void DrawRun(Graphics g, Rectangle r, RogueStats stats)
    {
        int n = TextSize;
        if (HasDialogGraphic(GraphicEffects.Icons))
            RoyalMedal.Draw(g, Part(r, 4, 13, 25, 34), (int)Kind.King, Gold, true);
        Title(g, Lang.Get("Набранные очки"), Part(r, 28, 14, 66, 9), n, Muted);
        var coin = Part(r, 43, 36, 14, 9);
        Art(g, coin, Royal.Coin);
        Title(g, stats.Coins.ToString(), Part(r, 57, 36, 36, 9), n + 3, Gold, -1);
        Title(g, Lang.Get("Раундов сыграно"), Part(r, 5, 46, 68, 10), n, Ink, -1);
        Title(g, stats.Rounds.ToString(), Part(r, 74, 46, 21, 10), n + 2, Gold, 1);
        var track = Part(r, 5, 57, 90, 3);
        Box(g, track, Night);
        int start = 0;
        void Segment(int count, Color c)
        {
            int left = start * track.Width / stats.Rounds;
            start += count;
            int width = start * track.Width / stats.Rounds - left;
            if (width > 0) Box(g, new(track.X + left, track.Y, width, track.Height), c);
        }
        if (stats.Rounds > 0) { Segment(stats.Wins, Mint); Segment(stats.Stalemates, Gold); Segment(stats.Losses, Rose); }
        int h = message.Text.Length == 0 ? 30 : 18;
        Metric(g, Part(r, 5, 64, 29, h), Lang.Get("Победы"), stats.Wins.ToString(), Mint);
        Metric(g, Part(r, 36, 64, 28, h), Lang.Get("Паты"), stats.Stalemates.ToString(), Gold);
        Metric(g, Part(r, 66, 64, 29, h), Lang.Get("Поражения"), stats.Losses.ToString(), Rose);
    }

    private void DrawClassic(Graphics g, Rectangle r, ClassicStats s)
    {
        int n = TextSize;
        void Player(int x, int side, string name, int wins, long points)
        {
            var b = Part(r, x, 16, 30, 39);
            bool leads = wins > Math.Min(s.FirstWins, s.SecondWins);
            TileBox(g, b, leads);
            RoyalMedal.Draw(g, Part(b, 20, 1, 60, 37), side * (int)Kind.King, leads ? Mint : Gold, true, false);
            Title(g, name, Part(b, 4, 38, 92, 15), n, leads ? Mint : Ink);
            Title(g, wins.ToString(), Part(b, 4, 55, 92, 21), n + 5, leads ? Mint : Ink);
            Title(g, points.ToString(), Part(b, 4, 76, 92, 20), n + 1, Gold);
        }
        Player(5, 1, selected.First, s.FirstWins, s.FirstPoints);
        Player(65, -1, selected.Second, s.SecondWins, s.SecondPoints);
        Title(g, Lang.Get("Победы в раундах"), Part(r, 36, 37, 28, 9), n - 2, Muted);
        Title(g, Lang.Get("Набранные очки"), Part(r, 36, 46, 28, 9), n - 2, Muted);
        int h = message.Text.Length == 0 ? 18 : 12;
        Metric(g, Part(r, 5, 57, 44, h), Lang.Get("Раундов сыграно"), s.Rounds.ToString(), Ink);
        Metric(g, Part(r, 51, 57, 44, h), Lang.Get("   ·   Ничьих ").Trim(' ', '·'), s.Draws.ToString(), Ink);
        Metric(g, Part(r, 5, 58 + h, 44, h), Lang.Get("Ходов обоих игроков ").Trim(), s.Plies.ToString(), Ink);
        Metric(g, Part(r, 51, 58 + h, 44, h), Lang.Get("Общее время ").Trim(), s.Duration, Ink);
    }

    internal async Task LoadArchive(MatchArchive archive)
    {
        bool error = false;
        var data = await Task.Run(() => archive.Load(out error));
        if (IsDisposed || !Visible) return;
        entries = data;
        failed = error;
        loaded = true;
        Filter(filter);
        if (list.Visible && Application.OpenForms.LastOrDefault() == this) list.Focus();
    }

    public static void Summary(Form owner, ArchiveEntry entry, string notice = null)
    {
        using var dialog = new MatchResultsWindow(entry, ReadingSize(owner, 936, 680), notice);
        dialog.ShowDialog(owner);
    }

    public static void Browse(Form owner, MatchArchive archive)
    {
        using var dialog = new MatchResultsWindow(null, ReadingSize(owner, 1370, 824));
        dialog.Shown += async delegate { await dialog.LoadArchive(archive); };
        dialog.ShowDialog(owner);
    }
}
