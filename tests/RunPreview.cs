using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using SkiaSharp;

namespace ClassicChess;

internal static class RunPreview
{
    internal static void Run()
    {
        foreach (string language in Lang.Codes)
        {
            Lang.Select(language);
            var temp = Directory.CreateTempSubdirectory("chessbound-records-");
            try { Preview(temp.FullName); }
            finally { temp.Delete(true); }
        }
        Lang.Select(Lang.Default);
        Console.WriteLine("Archive, summary, standings, shop fit and animated scenes passed.");
    }

    private static void Preview(string folder)
    {
        var prefix = Lang.Code == Lang.Default ? "" : Lang.Code + "-";
        void Capture(Control view, string name)
        {
            using var frame = new Bitmap(view.Width, view.Height);
            using (var g = Graphics.FromImage(frame)) view.Render(g);
            using var file = frame.Pixels.Encode(SKEncodedImageFormat.Png, 95);
            File.WriteAllBytes(prefix + name + ".png", file.ToArray());
        }
        void Click(Form window, string label)
        {
            var target = window.Controls.OfType<PixelButton>().Single(b => b.Text == Lang.Get(label));
            var p = target.PointToScreen(new(target.Width / 2, target.Height / 2));
            if (!target.Enabled || window.Hit(p) != target) throw new Exception("Unavailable: " + label);
            Application.PointerInput(window, p, MouseButtons.Left, false, 0);
            Application.PointerInput(window, p, MouseButtons.None, true, 0);
            Application.PointerInput(window, new(-1, -1), MouseButtons.None, false, 0);
        }
        var profiles = new PlayerProfiles(folder);
        var first = profiles.Active;
        profiles.Create(Lang.Code == Lang.Default ? "Странствующий рыцарь" : "Wandering knight");
        var archive = profiles.Active.Storage.Archive();
        var now = new DateTime(2026, 12, 24, 16, 50, 0, DateTimeKind.Local).ToUniversalTime();
        using var menu = new RunLeaderboard { Size = new(430, 508) };
        menu.Load(profiles, null);
        Capture(menu, "no-records");
        var example = new ArchiveEntry(Guid.NewGuid(), now, new RogueStats(29, 24, 0, 5, 3412.5m, 440));
        for (int i = 1; i <= 16; i++)
        {
            var entry = new ArchiveEntry(Guid.NewGuid(), now.AddHours(-2 * i),
                new RogueStats(40 - i, 36 - i, 1, 3, 37854.75m - 1923 * i, 174 - i), developerRun: i == 9);
            if (!(i % 3 == 0 ? first.Storage.Archive() : archive).Store(entry)) throw new Exception("Test archive");
        }
        archive.Store(new ArchiveEntry(Guid.NewGuid(), now.AddMinutes(-14), new ClassicStats
        {
            FirstWins = 3,
            SecondWins = 2,
            Draws = 1,
            FirstPoints = 2760,
            SecondPoints = 1840,
            Plies = 232,
            Milliseconds = 1247000
        }, 2));
        menu.Load(profiles, archive);
        if (!archive.Store(example)) throw new Exception("New record");
        menu.Load(profiles, archive);
        if (!menu.AccessibleDescription.Contains("16. ") || !menu.AccessibleDescription.Contains(Lang.Score(example.Run.Value.Points)))
            throw new Exception("A new result outside the first five is missing");
        Capture(menu, "records");
        var ranked = archive.Load(out _).Where(r => r.Run.HasValue && !r.DeveloperRun).OrderByDescending(e => e.Run.Value.Points)
            .Select((e, i) => new RunLeaderboard.Record(profiles.Active.Name, e, i + 1)).ToArray();
        var testing = first.Storage.Archive().Load(out _).Where(e => e.DeveloperRun).Select(e => new RunLeaderboard.Record(first.Name, e)).ToArray();
        foreach (bool small in new[] { false, true })
        {
            string tag = small ? "small-" : "";
            var size = small ? new Size(700, 470) : new Size(1370, 824);
            using (var window = new MatchResultsWindow(null, size))
            {
                window.Show();
                var task = window.LoadArchive(archive);
                if (!SpinWait.SpinUntil(() => { Application.DoEvents(); return task.IsCompleted; }, 4000)) throw new Exception("Archive timeout");
                task.GetAwaiter().GetResult();
                var list = window.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<ListBox>()).Single();
                if ((list.SelectedItem as ArchiveEntry)?.Id != example.Id) throw new Exception("Latest record");
                Capture(window, tag + "archive");
                Click(window, "Классика");
                if (list.Items.Count != 1 || ((ArchiveEntry)list.SelectedItem).Run.HasValue) throw new Exception("Classic filter");
                Capture(window, tag + "classic");
                Click(window, "Рогалик");
                if (list.Items.Count != ranked.Length) throw new Exception("Run filter");
                Click(window, "Закрыть");
            }
            using (var window = new MatchResultsWindow(example, small ? size : new(936, 680),
                Lang.Format("Последний бой · {0}", Lang.Get("Лимит ходов исчерпан."))))
            {
                window.Show();
                Capture(window, tag + "summary");
                Click(window, "Закрыть");
            }
            using (var window = new RunRecordsWindow(ranked, testing, false, size))
            {
                window.Show();
                var list = window.Controls.OfType<ListBox>().Single();
                if (list.Items.Count != ranked.Length) throw new Exception("Rank count");
                Capture(window, tag + "leaderboard");
                Click(window, "По дате");
                if (((RunLeaderboard.Record)list.SelectedItem).Entry.Id != example.Id) throw new Exception("Date sort");
                Capture(window, tag + "dates");
                Click(window, "Режим разработчика");
                if (list.Items.Count != 1) throw new Exception("Developer filter");
                Capture(window, tag + "developer");
                Click(window, "Закрыть");
            }
        }
        var run = Enumerable.Range(1, 150).Select(seed => new RogueRun(seed, round: 5, inShop: true, coins: 180, difficulty: 5, lives: 2))
            .First(r => r.Shop.Stock.Count() == 6 && r.Shop.Stock.Count(r.CanBuy) >= 4);
        foreach (var offer in run.Shop.Stock.ToArray())
        {
            if (!run.CanBuy(offer)) continue;
            run.Buy(offer, () => true, offer.RequiresChoice ? run.ShopChoices(offer).First().Value : -1);
            if (ShopCatalog.Items.Count(run.Has) == 3) break;
        }
        foreach (var size in new[] { new Size(1920, 1080), new Size(1920, 990), new Size(1280, 720), new Size(770, 590) })
        {
            using var shop = new RogueShopView { Size = size };
            shop.Show();
            shop.ShowRun(run);
            var tray = shop.Controls.OfType<RelicTray>().Single();
            if (tray.CardHeight < size.Width / 14) throw new Exception("Small shop cards");
            var product = shop.Controls.OfType<PixelButton>().First(b => b.ArcRank == 3);
            product.SetHover(true);
            Capture(shop, "shop-" + size.Height);
            if (size.Width == 770)
            {
                var middle = new MouseEventArgs(MouseButtons.None, 0, tray.Width / 4, tray.Height / 2, 0);
                tray.Motion(middle);
                var card = tray.Current;
                tray.Motion(new(MouseButtons.None, 0, middle.X, middle.Y, -120));
                if (card == null || tray.Current == null || tray.Current == card) throw new Exception("Card scroll");
                tray.Release(new(MouseButtons.Left, 1, 10, middle.Y, 0), true);
                tray.Motion(middle);
                if (tray.Current != card) throw new Exception("Card scroll back");
            }
        }
        using var sheet = new Panel { Size = new Size(116 * 3 * 3, 93 * 2 * 3) };
        sheet.Paint += (_, e) =>
        {
            int col = 0;
            foreach (long ms in new long[] { 40, 810, 1010 })
            {
                RoyalScenes.Draw(e.Graphics, new(348 * col, 0, 348, 279), Royal.Trader, ms);
                RoyalScenes.Draw(e.Graphics, new(348 * col, 279, 348, 279), Royal.Smith, ms);
                col++;
            }
        };
        Capture(sheet, "scenes");
    }
}
