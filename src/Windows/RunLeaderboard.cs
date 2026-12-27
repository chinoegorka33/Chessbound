using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;
using static ClassicChess.Royal;

namespace ClassicChess;

internal sealed class RunLeaderboard : Panel
{
    internal sealed record Record(string Name, ArchiveEntry Entry, int Rank = 0)
    {
        internal RogueStats Stats => Entry.Run.Value;
        internal string Score => Lang.Score(Stats.Points);
    }

    private const int Rows = 5;
    private readonly PixelButton browse;
    private Record[] records = [], testing = [];
    private Record latest;
    private int hovered = -1, first;
    private bool partial;
    private int Header => Height / 6;
    private int Step => Height * 56 / 500;
    private int FontSize => Math.Clamp(Width / 22, 10, 19);
    internal bool HasRecords => records.Length + testing.Length > 0;

    internal RunLeaderboard()
    {
        BackColor = Night;
        AccessibleName = Lang.Get("Лучшие забеги");
        browse = new PixelButton(Lang.Get("Все забеги"), Purple) { BattleFace = Purple };
        browse.Click += delegate
        {
            using var dialog = new RunRecordsWindow(records, testing, partial, PixelDialog.ReadingSize(FindForm(), 1340, 820));
            dialog.ShowDialog(FindForm());
        };
        Controls.Add(browse);
    }

    internal void Load(PlayerProfiles profiles, MatchArchive currentArchive)
    {
        partial = false;
        var all = new List<Record>();
        void Read(MatchArchive archive, string name)
        {
            if (archive == null) return;
            var data = archive.Load(out bool failed);
            partial |= failed;
            foreach (var entry in data)
                if (entry.Run.HasValue) all.Add(new(name, entry));
        }
        if (profiles?.Available == true)
            foreach (var profile in profiles.Entries) Read(profile.Storage.Archive(), profile.Name);
        else Read(currentArchive, Lang.Get("Игрок"));

        records = all.Where(r => !r.Entry.DeveloperRun).OrderByDescending(r => r.Stats.Points)
            .ThenByDescending(r => r.Stats.Rounds).ThenByDescending(r => r.Entry.SavedAt)
            .Select((r, i) => r with { Rank = i + 1 }).ToArray();
        testing = all.Where(r => r.Entry.DeveloperRun).OrderByDescending(r => r.Entry.SavedAt).ToArray();
        latest = records.Concat(testing).MaxBy(r => r.Entry.SavedAt);
        first = 0;
        SetHovered(-1);
        browse.Text = Lang.Get("Все забеги") + "   " + all.Count;
        browse.Enabled = HasRecords;
        AccessibleDescription = records.Length == 0 ? Lang.Get("Здесь появятся результаты завершённых забегов.") :
            string.Join("; ", records.Select(r => r.Rank + ". " + r.Name + " " + r.Score));
        Invalidate(true);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int p = Math.Max(8, Width / 22);
        browse?.SetBounds(p, Height - p - Height / 9, Width - 2 * p, Height / 9);
    }

    private Rectangle Row(int i) => new(Width / 26, Header + i * Step, Width - 2 * (Width / 26), Step - 2);
    private int LatestIndex => Math.Min(Rows, records.Length);
    private bool ShowLatest => latest != null && (latest.Rank < 1 || latest.Rank > first + Rows || latest.Rank <= first);
    private int RowAt(Point p)
    {
        for (int i = 0; i < LatestIndex; i++) if (Row(i).Contains(p)) return i;
        return ShowLatest && Row(LatestIndex).Contains(p) ? LatestIndex : -1;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        SetHovered(RowAt(e.Location));
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); SetHovered(-1); }
    private void SetHovered(int i)
    {
        if (i == hovered) return;
        hovered = i;
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        first = Math.Clamp(first - Math.Sign(e.Delta), 0, Math.Max(0, records.Length - Rows));
        SetHovered(RowAt(e.Location));
        Invalidate();
    }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = RowAt(e.Location);
        if (e.Button != MouseButtons.Left || i < 0 || FindForm() == null) return;
        var record = i == LatestIndex ? latest : records[first + i];
        SetHovered(-1);
        GameAudio.Play(AudioCue.Button);
        MatchResultsWindow.Summary(FindForm(), record.Entry);
    }

    internal static Color Medal(int rank) => rank switch { 1 => Gold, 2 => RGB(0xcedbff), 3 => RGB(0xf19a69), _ => Muted };

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        int n = FontSize;
        Royal.Frame(g, ClientRectangle, n);
        RoyalDialog.Glyph(g, DialogArt.Trophy, new(Width / 18, 4, Width / 9, Header - 8), Gold);
        Title(g, AccessibleName, new(Width / 5, 4, Width * 3 / 4, Header - 8), n + 3, Gold, -1);
        if (records.Length == 0)
        {
            if (ShowLatest) DrawRow(g, latest, 0, true);
            RoyalMedal.Draw(g, Part(ClientRectangle, 20, 30, 60, 30), (int)Kind.King, Gold, false);
            string hint = partial ? "Часть записей недоступна." : HasRecords ? "Нет обычных забегов." : "Пока нет завершённых забегов.";
            Title(g, Lang.Get(hint), Part(ClientRectangle, 7, 60, 86, 13), n, Muted);
            return;
        }
        for (int i = 0; i < LatestIndex; i++) DrawRow(g, records[first + i], i, false);
        if (ShowLatest) DrawRow(g, latest, LatestIndex, true);
        else if (partial) Title(g, Lang.Get("Часть записей недоступна."), Row(Rows), n - 2, Rose);
        else
        {
            var r = Row(Rows);
            Box(g, Part(r, 10, 49, 80, 2), Royal.Border);
            Star(g, Width / 2, r.Y + r.Height / 2, Math.Max(4, n / 3), Gold, true);
        }
    }

    private void DrawRow(Graphics g, Record row, int i, bool recent)
    {
        var r = Row(i);
        TileBox(g, r, false, hovered == i);
        var color = recent ? Mint : Medal(row.Rank);
        int n = FontSize;
        if (!recent)
        {
            Title(g, row.Rank.ToString(), Part(r, 1, 7, 14, 86), n, color);
            Title(g, row.Name, Part(r, 16, 5, 45, 90), n, Ink, -1);
        }
        else Title(g, Lang.Get(row.Entry.DeveloperRun ? "Режим разработчика" : "Последний забег"), Part(r, 4, 7, 57, 86), n - 1, color, -1);
        Title(g, row.Score, Part(r, 63, 4, 33, 92), n + 1, recent || row.Rank <= 3 ? color : Ink, 1);
    }
}

internal sealed class RunRecordsWindow : RoyalDialog
{
    private readonly ListBox list;
    private readonly RunLeaderboard.Record[] ranked, developer;
    private readonly PixelButton open;
    private readonly RoyalCopy status;
    private readonly bool partial;
    internal RunRecordsWindow(RunLeaderboard.Record[] ranked, RunLeaderboard.Record[] developer, bool partial, Size size)
        : base("Лучшие забеги", size, DialogArt.Trophy)
    {
        this.ranked = ranked;
        this.developer = developer;
        this.partial = partial;
        var r = Content;
        int step = (r.Height - 2 * Gap - ActionHeight) / Math.Clamp(r.Height / 60, 5, 9);
        list = new ListBox
        {
            ItemHeight = step,
            AccessibleName = Text,
            BackColor = Royal.Panel,
            Bounds = new(r.X + Gap, r.Y + Gap + ActionHeight, r.Width - 2 * Gap, (r.Height - 2 * Gap - ActionHeight) / step * step)
        };
        list.DrawItem += DrawRow;
        list.MouseMove += delegate { list.Invalidate(); };
        list.MouseLeave += delegate { list.Invalidate(); };
        int w = Width / 4, y = r.Bottom + Gap;
        var close = new PixelButton(Lang.Get("Закрыть"), Purple)
        {
            BattleFace = Purple,
            Bounds = new(Pad, y, w, ActionHeight),
            DialogResult = DialogResult.OK
        };
        open = new PixelButton(Lang.Get("Итоги забега"), Gold)
        {
            BattleFace = Gold,
            Bounds = new(Width - Pad - w, y, w, ActionHeight)
        };
        open.Click += delegate
        {
            if (list.SelectedItem is RunLeaderboard.Record record) MatchResultsWindow.Summary(this, record.Entry);
        };
        status = new RoyalCopy("", TextSize - 2, Muted, 0) { Bounds = new(close.Right + Gap, y, open.Left - close.Right - 2 * Gap, ActionHeight) };
        Controls.AddRange([list, close, open, status]);
        Tabs(developer.Length == 0 ? ["По очкам", "По дате"] : ["По очкам", "По дате", "Режим разработчика"], ranked.Length == 0 ? 1 : 0, ShowPage);
        AcceptButton = open;
        ActiveControl = list;
    }

    private void ShowPage(int mode)
    {
        list.Items.Clear();
        list.Items.AddRange(mode == 0 ? ranked : mode == 1 ? ranked.Concat(developer).OrderByDescending(r => r.Entry.SavedAt).ToArray() : developer);
        open.Enabled = list.Visible = list.Items.Count > 0;
        if (open.Enabled) list.SelectedIndex = 0;
        status.Text = partial ? Lang.Get("Часть записей недоступна.") : Lang.Get("Всего забегов") + "   " + list.Items.Count;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var g = e.Graphics;
        Royal.Frame(g, Content, TextSize);
        var row = new Rectangle(list.Left + 8, Content.Y + Gap, list.Width - TextSize * 2, ActionHeight);
        Columns(g, row, null);
        if (!list.Visible) Title(g, Lang.Get("Нет обычных забегов."), Content, TextSize + 3, Muted);
    }
    private void DrawRow(object sender, DrawItemEventArgs e)
    {
        var row = ListRow(list, e);
        Columns(e.Graphics, row, (RunLeaderboard.Record)list.Items[e.Index]);
    }
    private void Columns(Graphics g, Rectangle r, RunLeaderboard.Record item)
    {
        var color = item == null ? Muted : RunLeaderboard.Medal(item.Rank);
        int n = item == null ? TextSize - 2 : TextSize;
        Title(g, item == null ? Lang.Get("Место") : item.Rank == 0 ? "—" : item.Rank.ToString(), Part(r, 0, 0, 8, 100), n, color);
        Title(g, item?.Name ?? Lang.Get("Игрок"), Part(r, 10, 0, 24, 100), n, item == null ? Muted : Ink, -1);
        Title(g, item?.Score ?? Lang.Get("Очки"), Part(r, 35, 0, 16, 100), n, item == null ? Muted : Gold, 1);
        Title(g, item?.Stats.Rounds.ToString() ?? Lang.Get("Раунды"), Part(r, 53, 0, 10, 100), n, item == null ? Muted : Ink);
        Title(g, item?.Stats.Wins.ToString() ?? Lang.Get("Победы"), Part(r, 64, 0, 10, 100), n, item == null ? Muted : Mint);
        Title(g, item?.Entry.SavedAt.ToLocalTime().ToString("g", Lang.Culture) ?? Lang.Get("Дата"), Part(r, 76, 0, 24, 100), n - 1, Muted, 1);
    }
}