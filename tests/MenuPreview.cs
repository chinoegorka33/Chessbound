using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using SkiaSharp;

namespace ClassicChess;

internal static class MenuPreview
{
    internal static void Run()
    {
        foreach (var language in Lang.Codes)
        {
            Lang.Select(language);
            var temp = Directory.CreateTempSubdirectory("chessbound-menu-");
            try { Preview(temp.FullName); }
            finally { temp.Delete(true); }
        }
        Lang.Select(Lang.Default);
        Console.WriteLine("Menu sizes, button bounds, hover, motion, keyboard focus and profile states passed.");
    }

    private static void Preview(string path)
    {
        var profiles = new PlayerProfiles(path);
        string name = Lang.Code == Lang.Default ? "Странствующий рыцарь" : "Wandering knight";
        profiles.Create(name);
        var save = profiles.Active.Storage;
        using var window = (ChessWindow)Activator.CreateInstance(typeof(ChessWindow), BindingFlags.Instance | BindingFlags.NonPublic,
            null, [save, null, profiles], null);
        window.Show();
        var menu = window.Controls.OfType<MenuView>().Single();
        PixelButton Get(string key) => menu.Controls.OfType<PixelButton>().Single(b => b.Text == Lang.Get(key));
        byte[] Capture(string key)
        {
            var controls = menu.Controls.Where(c => c.Visible).ToArray();
            foreach (var b in controls)
            {
                if (!menu.ClientRectangle.Contains(b.Bounds) || controls.Any(other => b != other && b.Bounds.IntersectsWith(other.Bounds)))
                    throw new Exception($"Menu overlap: {key}, {b.Text} {b.Bounds}");
                if (b is PixelButton && menu.Hit(b.PointToScreen(new(b.Width / 2, b.Height / 2))) != b)
                    throw new Exception("Missed target " + b.Text);
            }
            using var frame = new Bitmap(menu.Width, menu.Height);
            using (var g = Graphics.FromImage(frame)) menu.Render(g);
            using var file = frame.Pixels.Encode(SKEncodedImageFormat.Png, 95);
            var bytes = file.ToArray();
            File.WriteAllBytes((Lang.Code == Lang.Default ? "" : Lang.Code + "-") + key + ".png", bytes);
            return bytes;
        }

        window.Size = new(1920, 1080);
        menu.SetGraphics(true, true, true, true);
        menu.SetState(false, "", true, name, true);
        if (!Get("Рогалик").Focused || Get("Продолжить").Visible) throw new Exception("New profile default");
        Capture("new");
        for (int i = 1; i <= 7; i++)
        {
            var record = new ArchiveEntry(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(i),
                new RogueStats(39 - i, 36 - i, 0, 3, 38250 - 3919 * i, 180 - i));
            (i % 2 == 1 ? save : profiles.Entries.First().Storage).Archive().Store(record);
        }
        menu.UpdateLeaderboard(profiles, save.Archive());
        menu.SetState(true, "", true, name, true, Lang.Get("Рогалик") + " · " + Lang.Get("Испытание") + " · " + Lang.Format("Раунд {0}", 24));
        if (!Get("Продолжить").Focused) throw new Exception("Resume focus");
        foreach (var size in new Size[] { new(1920, 1080), new(1920, 990), new(1280, 720), new(770, 590), new(1024, 768), new(2560, 1080) })
        {
            window.Size = size;
            Capture("menu-" + size.Width + "x" + size.Height);
        }
        window.Size = new(1280, 720);
        var mode = Get("Рогалик");
        var p = mode.PointToScreen(new(mode.Width / 2, mode.Height / 2));
        Application.PointerInput(window, p, MouseButtons.None, false, 0);
        if (!SpinWait.SpinUntil(() => { Application.DoEvents(); return mode.HoverAmount == 1; }, 1000)) throw new Exception("No hover");
        var first = Capture("hover");
        Thread.Sleep(125);
        Application.DoEvents();
        if (SystemInformation.IsMenuAnimationEnabled && Capture("motion").SequenceEqual(first)) throw new Exception("Frozen menu");
        Application.PointerInput(window, new(-10, -10), MouseButtons.None, false, 0);
        menu.SetGraphics(false, false, false, false);
        var low = Capture("low");
        Thread.Sleep(90);
        Application.DoEvents();
        if (!Capture("still").SequenceEqual(low)) throw new Exception("Movement with effects disabled");
        window.Size = window.MinimumSize;
        menu.SetGraphics(false, true, true, true);
        menu.SetState(false, Lang.Get("Создайте игровой профиль."), false);
        if (!Get("Профиль").Focused || Get("Классика").Enabled) throw new Exception("No-profile state");
        Capture("empty");
    }
}