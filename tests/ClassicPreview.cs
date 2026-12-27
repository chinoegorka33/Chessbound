using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using SkiaSharp;

namespace ClassicChess;

internal static class ClassicPreview
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Field<T>(object target, string name) =>
        (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static void Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    private static void Check(bool test, string message)
    {
        if (!test) throw new InvalidOperationException(message);
    }

    private static void CheckTarget(Control root, Control button)
    {
        var p = button.PointToScreen(new Point(button.Width / 2, button.Height / 2));
        Check(button.Visible && root.Hit(p) == button, $"Hit target {button.GetType().Name} '{button.Text}' covered by {root.Hit(p)?.GetType().Name}");
    }

    private static void Capture(Control view, string name)
    {
        using var frame = new Bitmap(view.Width,view.Height);
        using (var g = Graphics.FromImage(frame)) view.Render(g);
        using var file = frame.Pixels.Encode(SKEncodedImageFormat.Png, 95);
        File.WriteAllBytes($"{name}-{Lang.Code}-{view.Width}.png", file.ToArray());
    }

    internal static void Run()
    {
        var temp = Directory.CreateTempSubdirectory("chessbound-classic-");
        try
        {
            foreach (var language in Lang.Codes)
            {
                Lang.Select(language);
                var path = Path.Combine(temp.FullName,language);
                using var window = new ChessWindow(new GameSave(path));
                window.Show();
                Call(window, "OpenSlot", 0, false, 5, AiLevel.None);
                var board = Field<BoardView>(window,"board");
                foreach (int square in new[] { 12, 28, 51, 35, 28, 35 })
                    Call(window,"ClickSquare",square);
                var game = Field<Game>(window,"game");
                Check(game.Moves.Count == 3, "Classic moves");
                Thread.Sleep(320);
                foreach (var size in new Size[] { new(1920,1080), new(770,590), new(1366,768) })
                {
                    window.Size = size;
                    var frame = window.BoardFrameBounds;
                    Check(frame.Contains(board.Bounds) && board.Width == board.Height && board.Width % 8 == 0,
                        "Invalid board geometry");
                    Call(window,"InspectSquare",-1);
                    Capture(window, "classic");
                    Call(window,"InspectSquare",35);
                    Capture(window,"inspect");
                    var slots = Field<SaveSlot[]>(window, "slots");
                    foreach (var mode in Enum.GetValues<LanSetupAction>())
                    {
                        using var form = new ClassicSetupWindow(slots, size, mode);
                        form.Show();
                        CheckTarget(form, (Control)form.AcceptButton);
                        if (mode == LanSetupAction.Host)
                            Field<TextBox>(form, "lobbyName").Text = Lang.Code == "ru" ? "Шахматный клуб «Король»" : "The Royal Chess Society";
                        Capture(form, "setup-" + mode);
                        if (mode == LanSetupAction.Host)
                        {
                            var timer = Field<ComboBox>(form, "hostTimer");
                            CheckTarget(form, timer);
                            var rounds = Field<NumericUpDown>(form, "rounds");
                            CheckTarget(form, rounds);
                            rounds.Release(new MouseEventArgs(MouseButtons.Left, 1, rounds.Width - 8, 8, 0), true);
                            Check(rounds.Value == 2, "Increment hit target");
                            timer.SendKey(Keys.Right);
                            Check(ClassicMatch.TimeControls[timer.SelectedIndex] == 5, "Timer order");
                            timer.SendKey(Keys.Left);
                            Check(ClassicMatch.TimeControls[timer.SelectedIndex] == 0, "Untimed setting");
                        }
                        if (mode == LanSetupAction.Direct)
                        {
                            Field<TextBox>(form,"hostAddress").Text = "192.168.300.2";
                            ((PixelButton)form.AcceptButton).PerformClick();
                            Check(form.DialogResult == DialogResult.None, "Invalid address accepted");
                            Capture(form, "invalid");
                        }
                    }
                    Lobby(size, path);
                }
                game.Resign(-1);
                Call(window,"RefreshView");
                Capture(window, "finished");
                window.Size = window.MinimumSize;
                Capture(window,"finished");
            }
        }
        finally { Lang.Select(Lang.Default); temp.Delete(true); }
        Console.WriteLine("Classic and LAN screens passed.");
    }

    private static void Lobby(Size size, string path)
    {
        using var host = new LanLobbyView { Size = size };
        using var guest = new LanLobbyView { Size = size };
        Capture(host, "empty");
        var settings = new LanSettings(Lang.Code == "ru" ? "Шахматный клуб «Король»" : "The Royal Chess Society", 5, 3);
        var list = Field<ListBox>(host, "list");
        for (int i = 0; i < 13; i++)
            list.Items.Add(new LanListing(Guid.NewGuid(), IPAddress.Loopback,
                i == 0 ? settings : new LanSettings("Chess " + i, 0, 1), i % 2 + 1, 0));
        Call(host, "ShowListingInfo");
        CheckTarget(host, list);
        list.Release(new MouseEventArgs(MouseButtons.Left, 1, 15, list.ItemHeight + 3, 0), true);
        Check(!Field<PixelButton>(host,"join").Enabled, "Full lobby selectable");
        list.Release(new MouseEventArgs(MouseButtons.Left, 1, 15, 5, 0), true);
        Check(Field<PixelButton>(host,"join").Enabled, "Free lobby unavailable");
        foreach (var name in new[] { "join", "create", "direct", "back" })
            CheckTarget(host, Field<PixelButton>(host, name));
        Field<PixelButton>(host, "join").SetHover(true);
        Capture(host, "browser");
        Call(host,"ReleaseLobby");
        Call(guest,"ReleaseLobby");
        Call(host,"ShowWaiting",settings,true);
        Field<TextBox>(host, "hostingAddress").Text = "IPv4  192.168.1.10";
        Capture(host,"waiting");
        Call(guest,"ShowWaiting",null,false);
        Capture(guest,"connecting");
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var deadline = new CancellationTokenSource(5000);
        typeof(LanLobbyView).GetField("pending", Hidden).SetValue(host, LanConnection.HostAsync(listener, settings, deadline.Token));
        typeof(LanLobbyView).GetField("pending", Hidden).SetValue(guest, LanConnection.JoinAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port, deadline.Token));
        void Until(Func<bool> done) => Check(SpinWait.SpinUntil(() =>
        {
            Call(host,"Pulse");
            Call(guest,"Pulse");
            return done();
        }, 4000), "LAN view timed out");
        var start = Field<PixelButton>(host,"start");
        Until(() => start.Enabled && Field<TextBox>(guest,"message").Enabled);
        Field<PixelButton[]>(host,"colors")[0].PerformClick();
        Field<PixelButton[]>(guest,"colors")[1].PerformClick();
        Field<TextBox>(guest,"message").Text = "e4 e5";
        Field<PixelButton>(guest,"send").PerformClick();
        Until(() => Field<RichTextBox>(host,"chat").Text.Contains("e4 e5") &&
            Field<LanSeat>(host,"seat").PeerPreference == -1);
        Capture(host, "host");
        Capture(guest, "guest");
        start.PerformClick();
        Until(() => Field<LanSeat>(guest,"seat").Counting);
        Check(!start.Enabled && !Field<PixelButton>(guest,"start").Visible, "Invalid guest or countdown controls");
        Capture(guest, "countdown");

        var hostSeat = Field<LanSeat>(host, "seat");
        var guestSeat = Field<LanSeat>(guest, "seat");
        long now = Field<System.Diagnostics.Stopwatch>(host, "clock").ElapsedMilliseconds + 5000;
        using var hostMatch = hostSeat.Tick(now, _ => { });
        NetworkMatch remote = null;
        Check(hostMatch != null && SpinWait.SpinUntil(() =>
            (remote = guestSeat.Tick(now, _ => { })) != null, 3000), "LAN match not started");
        using var guestMatch = remote;
        using var window = new ChessWindow(new GameSave(path + ".remote")) { Size = size };
        window.Show();
        window.StartNetworkMatch(guestMatch);
        Check(guestMatch.LocalSide == -1, "Guest should be black");
        Capture(window, "black");
        hostMatch.Dispose();
        Check(SpinWait.SpinUntil(() =>
        {
            Call(window, "UpdateClock");
            return !guestMatch.Connected;
        }, 3000), "Guest should see lost connection");
        Capture(window, "offline");
        CheckTarget(window, Field<PixelButton>(window, "nextRound"));
        guest.Back();
        Check(Field<Panel>(guest, "browser").Visible, "Lobby back");
        bool closed = false;
        guest.Closed += () => closed = true;
        guest.Back();
        Check(closed, "Browser back");
    }
}
