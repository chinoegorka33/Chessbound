using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using static ClassicChess.BattleArt;

namespace ClassicChess
{
    internal sealed class LanLobbyView : UserControl
    {
        private int Unit => Math.Clamp(Math.Min(Height / 52, Width / 78), 10, 28);
        private int Head => Math.Max(52, Height / 11);
        private int Gap => Math.Max(8, Unit * 4 / 5);
        private Font readingFont;
        private string browserError;
        private readonly Panel details;
        private readonly RoyalCopy listingInfo, empty, chatHint;
        private int hostSide, guestSide;
        private readonly Timer timer = new Timer { Interval = 100 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly RoyalLabel title, notice, name, rules, hostPlayer, guestPlayer, lobbyState, countdown, chatTitle, colorTitle;
        private readonly TextBox hostingAddress;
        private readonly RoyalLabel[] headers;
        private readonly Panel browser, waiting, table, roster, conversation;
        private readonly ListBox list;
        private readonly RichTextBox chat;
        private readonly TextBox message;
        private readonly PixelButton[] colors;
        private readonly PixelButton back, create, join, direct, send, start;
        private readonly string[] chatLines = new string[80];
        private int lineCount;
        private LanDiscovery discovery;
        private TcpListener listener;
        private CancellationTokenSource operation;
        private Task<LanSeat> pending;
        private LanSeat seat;
        private LanSettings settings;
        private bool hosting, inLobby, changingView;
        private int selectedColor;

        public event Action Closed;
        public event Action<LanSetupAction> SetupRequested;
        public event Action<NetworkMatch> MatchStarted;

        public LanLobbyView()
        {
            Dock = DockStyle.Fill;
            BackColor = Night;
            ForeColor = Ink;
            title = Caption(Lang.Get("Локальная игра"), Gold, -1);
            back = Button(Lang.Get("Назад"), Purple, Back);
            browser = new Panel { BackColor = Color.Transparent };
            waiting = new Panel { BackColor = Color.Transparent };
            table = Card();
            roster = Card();
            details = Card();
            conversation = Card();
            notice = Caption("", Mint, -1);
            listingInfo = new RoyalCopy("", 18, Ink, 0) { BackColor = Color.Transparent };
            headers = new[] { "Название игры", "Игроки", "Таймер", "Раунды", "Статус" }
                .Select(text => Caption(Lang.Get(text), Muted)).ToArray();
            table.Controls.AddRange(headers);
            list = new ListBox
            {
                BackColor = Royal.Tile, ForeColor = Ink, ItemHeight = 38,
                AccessibleName = Lang.Get("Лобби в локальной сети")
            };
            list.DrawItem += DrawListing;
            list.SelectedIndexChanged += delegate { if (!changingView) ShowListingInfo(); };
            list.DoubleClick += delegate { JoinSelected(); };
            list.KeyDown += delegate(object sender, KeyEventArgs args)
            {
                if (args.KeyCode == Keys.Enter) { args.SuppressKeyPress = true; JoinSelected(); }
            };
            table.Controls.Add(list);
            empty = new RoyalCopy(Lang.Get("Пока нет доступных игр. Создай лобби или подключись по IP."), 19, Ink, 0)
                { BackColor = Royal.Tile };
            table.Controls.AddRange([empty, notice]);
            empty.BringToFront();
            create = Button(Lang.Get("Создать игру"), Gold, () => SetupRequested?.Invoke(LanSetupAction.Host));
            join = Button(Lang.Get("Войти в лобби"), Gold, JoinSelected);
            direct = Button(Lang.Get("По IP"), Purple, () => SetupRequested?.Invoke(LanSetupAction.Direct));
            details.Controls.AddRange([listingInfo, create, join, direct]);
            details.Paint += PaintSelection;
            browser.Controls.AddRange([table, details]);

            name = Caption("", Gold, -1);
            rules = Caption("", Muted, -1);
            hostPlayer = Caption("", Ink, -1);
            guestPlayer = Caption("", Ink, -1);
            lobbyState = Caption("", Mint);
            countdown = Caption("", Gold);
            hostingAddress = new TextBox
            {
                BackColor = Royal.Tile, ForeColor = Gold, ReadOnly = true,
                AccessibleName = Lang.Get("IPv4 создателя")
            };
            colorTitle = Caption(Lang.Get("Ваш цвет"), Muted, -1);
            colors = new[] { 1, -1, 0 }.Select(side => Button(ColorName(side), Purple, delegate
            {
                selectedColor = side;
                if (seat != null) seat.SelectColor(side);
                UpdateRoster();
            })).ToArray();
            foreach (var color in colors) RoyalPage.StyleChoice(color);
            start = Button(Lang.Get("Начать игру"), Gold, delegate
            {
                Pulse();
                if (seat != null) { seat.BeginCountdown(clock.ElapsedMilliseconds); UpdateRoster(); }
            });
            roster.Controls.AddRange(new Control[] { name, rules, hostPlayer, guestPlayer, colorTitle, lobbyState, countdown, hostingAddress, start });
            roster.Controls.AddRange(colors);
            roster.Paint += PaintSeats;
            chatTitle = Caption(Lang.Get("Чат лобби"), Gold, -1);
            chat = new RichTextBox
            {
                ReadOnly = true, BackColor = Royal.Tile, ForeColor = Ink,
                AccessibleName = Lang.Get("Чат лобби")
            };
            message = new TextBox
            {
                BackColor = Night, ForeColor = Ink, MaxLength = LanSettings.ChatLimit,
                AccessibleName = Lang.Get("Сообщение чата")
            };
            message.KeyDown += delegate(object sender, KeyEventArgs args)
            {
                if (args.KeyCode == Keys.Enter) { args.SuppressKeyPress = true; SendMessage(); }
            };
            send = Button(Lang.Get("Отправить"), Purple, SendMessage);
            message.TextChanged += delegate { UpdateSend(); };
            chatHint = new RoyalCopy("", 18, Muted, 0) { BackColor = Royal.Tile };
            conversation.Controls.AddRange([chatTitle, chat, message, send, chatHint]);
            chatHint.BringToFront();
            waiting.Controls.AddRange(new Control[] { roster, conversation });
            Controls.AddRange(new Control[] { title, back, browser, waiting });
            timer.Tick += delegate { Pulse(); };
            ShowBrowser();
            timer.Start();
        }

        public void Back()
        {
            if (inLobby) ShowBrowser();
            else if (Closed != null) Closed();
        }

        private static PixelButton Button(string text, Color fill, Action action)
        {
            var button = new PixelButton(text, fill) { BattleFace = fill };
            button.Click += delegate { action(); };
            return button;
        }

        private static RoyalLabel Caption(string text, Color color, int align = 0) =>
            new(text, Rectangle.Empty, color, 16, align);

        private Panel Card()
        {
            var panel = new Panel { BackColor = Color.Transparent };
            panel.Paint += (_, e) => Royal.Frame(e.Graphics, panel.ClientRectangle, Unit);
            return panel;
        }

        private void ShowBrowser(string error = null)
        {
            ReleaseLobby();
            inLobby = false;
            title.Text = Lang.Get("Локальная игра");
            list.Items.Clear();
            browserError = error;
            try { discovery = new LanDiscovery(); }
            catch (SocketException) { browserError ??= Lang.Get("Поиск недоступен. Можно подключиться по IP."); }
            notice.Text = Lang.Get("Поиск игр в локальной сети…");
            waiting.Hide();
            browser.Show();
            ShowListingInfo();
            Place();
        }

        public void CreateLobby(LanSettings chosen)
        {
            ReleaseLobby();
            try
            {
                listener = new TcpListener(IPAddress.Any, LanConnection.Port) { ExclusiveAddressUse = true };
                listener.Start(1);
                try { discovery = new LanDiscovery(chosen); }
                catch (SocketException) { }
                ShowWaiting(chosen, true);
                AcceptGuest();
            }
            catch (SocketException) { ShowBrowser(Lang.Get("Не удалось создать лобби. Возможно, порт уже занят.")); }
        }

        private void AcceptGuest()
        {
            if (operation != null) operation.Dispose();
            operation = new CancellationTokenSource();
            pending = LanConnection.HostAsync(listener, settings, operation.Token);
        }

        private void JoinSelected()
        {
            var entry = list.SelectedItem as LanListing;
            if (entry != null && entry.Players == 1) JoinLobby(entry.Address, entry.Settings);
        }

        public void JoinLobby(IPAddress address, LanSettings selected = null)
        {
            ReleaseLobby();
            ShowWaiting(selected, false);
            operation = new CancellationTokenSource();
            pending = LanConnection.JoinAsync(address, LanConnection.Port, operation.Token);
        }

        private void ShowWaiting(LanSettings current, bool isHost)
        {
            inLobby = true;
            hosting = isHost;
            settings = current;
            title.Text = Lang.Get("Лобби локальной игры");
            selectedColor = 0;
            hostingAddress.Text = isHost ? "IPv4  " + LanDiscovery.HostAddresses() : "";
            ClearChat();
            browser.Hide();
            waiting.Show();
            UpdateRoster();
            Place();
        }

        private void Pulse()
        {
            long now = clock.ElapsedMilliseconds;
            if (discovery != null && discovery.Tick(now, seat != null && seat.Connected ? 2 : 1) && !inLobby)
                RefreshListings();
            if (!inLobby)
            {
                if (SearchPulse) details.Invalidate();
                return;
            }
            if (pending != null && pending.IsCompleted)
            {
                var completed = pending;
                pending = null;
                if (completed.Status == TaskStatus.RanToCompletion)
                {
                    seat = completed.Result;
                    settings = seat.Settings;
                    seat.SelectColor(selectedColor);
                }
                else
                {
                    var failure = completed.Exception;
                    if (hosting) AcceptGuest();
                    else
                    {
                        ShowBrowser(failure != null && failure.GetBaseException() is System.IO.InvalidDataException
                            ? Lang.Get("Для партии нужна одинаковая версия игры.") : Lang.Get("Лобби недоступно. Проверьте сеть и повторите вход."));
                        return;
                    }
                }
            }
            if (seat != null)
            {
                NetworkMatch match = seat.Tick(now, text => AddChat(Lang.Get("Игрок"), text));
                if (match != null)
                {
                    if (MatchStarted != null) MatchStarted(match);
                    else match.Dispose();
                    return;
                }
                if (!seat.Connected)
                {
                    seat.Dispose();
                    seat = null;
                    if (!hosting) { ShowBrowser(Lang.Get("Создатель закрыл лобби или связь прервалась.")); return; }
                    ClearChat();
                    AcceptGuest();
                }
            }
            UpdateRoster();
        }

        private static string ColorName(int side) { return side == 0 ? Lang.Get("Случайно") : Game.ColorName(side); }

        private void UpdateRoster()
        {
            bool connected = seat != null && seat.Connected;
            bool counting = connected && seat.Counting;
            name.Text = settings == null ? Lang.Get("Локальная игра") : settings.Name;
            rules.Text = settings == null ? Lang.Get("Подключаемся…") : settings.TimeLabel + Lang.Get("  ·  Раундов ") + settings.Rounds;
            int own = connected ? (counting ? seat.AssignedSide : seat.Preference) : selectedColor;
            int other = connected ? (counting ? -seat.AssignedSide : seat.PeerPreference) : 0;
            hostSide = hosting ? own : other;
            guestSide = hosting ? other : own;
            hostPlayer.Text = !connected && !hosting ? Lang.Get("Подключаемся…") :
                Lang.Get("Хост: ") + Lang.Get("Игрок") + (hosting ? Lang.Get(" (вы)") : "") + " · " + ColorName(hostSide);
            guestPlayer.Text = connected || !hosting ? Lang.Get("Гость: ") + Lang.Get("Игрок") +
                (hosting ? "" : Lang.Get(" (вы)")) + " · " + ColorName(guestSide) : Lang.Get("Гость: свободно");
            lobbyState.Text = counting ? Lang.Get("Игра начнётся через") : !connected ? (hosting ? Lang.Get("1/2 · Ищем соперника") : Lang.Get("Подключаемся к хосту…"))
                : hosting ? Lang.Get("2/2 · Можно начинать") : Lang.Get("2/2 · Ждём начала от хоста");
            countdown.Text = counting ? seat.Seconds(clock.ElapsedMilliseconds).ToString() : "";
            hostingAddress.Visible = hosting && !connected;
            for (int i = 0; i < colors.Length; i++)
            {
                int side = i == 0 ? 1 : i == 1 ? -1 : 0;
                colors[i].SelectionAccent = side == (counting ? own : selectedColor) ? Mint : null;
                colors[i].Enabled = !counting && (hosting || connected);
                colors[i].AccessibleDescription = colors[i].SelectionAccent.HasValue ? Lang.Get("Выбрано") : "";
            }
            start.Visible = hosting;
            start.Enabled = connected && !counting;
            message.Enabled = connected;
            UpdateSend();
            chatHint.Visible = lineCount == 0;
            chatHint.Text = Lang.Get(connected ? "Обсудите партию с соперником." : "Чат откроется, когда оба игрока войдут в лобби.");
        }
        private void UpdateSend() =>
            send.Enabled = seat is { Connected: true } && !string.IsNullOrWhiteSpace(message.Text);


        private void SendMessage()
        {
            string text = message.Text.Trim();
            if (seat == null || !seat.SendChat(text)) return;
            AddChat(Lang.Get("Вы"), text);
            message.Clear();
            message.Focus();
        }

        private void AddChat(string player, string text)
        {
            chatHint.Hide();
            string line = player + ": " + text + "\n";
            if (lineCount == chatLines.Length)
            {
                chat.Select(0, chatLines[0].Length);
                chat.SelectedText = "";
                Array.Copy(chatLines, 1, chatLines, 0, --lineCount);
            }
            chatLines[lineCount++] = line;
            chat.AppendText(line);
            chat.SelectionStart = chat.TextLength;
            chat.ScrollToCaret();
        }

        private void ClearChat()
        {
            Array.Clear(chatLines, 0, chatLines.Length);
            lineCount = 0;
            chat.Clear();
            message.Clear();
        }

        private void RefreshListings()
        {
            var selected = list.SelectedItem as LanListing;
            int first = list.TopIndex;
            changingView = true;
            list.Items.Clear();
            foreach (var entry in discovery.Listings.OrderBy(row => row.Players).ThenBy(row => row.Settings.Name))
            {
                int index = list.Items.Add(entry);
                if (selected != null && entry.Id == selected.Id) list.SelectedIndex = index;
            }
            list.TopIndex = first;
            changingView = false;
            notice.Text = browserError ?? (list.Items.Count == 0
                ? Lang.Get("Ожидаем игры в локальной сети…") : Lang.Get("Лобби в сети: ") + list.Items.Count);
            ShowListingInfo();
        }

        private void ShowListingInfo()
        {
            empty.Visible = list.Items.Count == 0;
            var row = list.SelectedItem as LanListing;
            if (row != null && browserError != null)
            {
                browserError = null;
                notice.Text = Lang.Get("Лобби в сети: ") + list.Items.Count;
                notice.ForeColor = Mint;
            }
            join.Enabled = row is { Players: 1 };
            create.BattleFace = join.Enabled ? Purple : Gold;
            listingInfo.Text = row == null ? Lang.Get("Выберите лобби или создайте своё.") :
                row.Address + "\n" + (join.Enabled ? Lang.Get("Есть свободное место") : Lang.Get("Мест нет"));
            listingInfo.ForeColor = row == null ? Ink : join.Enabled ? Mint : Royal.Rose;
            details.Invalidate();
        }

        private static int[] Columns(int width) =>
            [0, width * 32 / 100, width * 44 / 100, width * 60 / 100, width * 72 / 100, width];

        private void DrawListing(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;
            var row = (LanListing)list.Items[e.Index];
            bool active = (e.State & DrawItemState.Selected) != 0;
            var box = Rectangle.Inflate(e.Bounds, -2, -2);
            Royal.TileBox(e.Graphics, box, active, active && list.Focused);
            var cols = Columns(e.Bounds.Width);
            var cells = new[] { row.Settings.Name, row.Players + " / 2", row.Settings.TimeLabel,
                row.Settings.Rounds.ToString(), row.Players == 1 ? Lang.Get("Ищет соперника") : Lang.Get("Лобби заполнено") };
            for (int i = 0; i < cells.Length; i++)
            {
                Color color = i == 4 ? row.Players == 1 ? Mint : Royal.Rose : active ? Gold : Ink;
                var cell = new Rectangle(cols[i] + 5, box.Top, cols[i + 1] - cols[i] - (i == 4 ? 15 : 10), box.Height);
                Title(e.Graphics, cells[i], cell, Math.Max(10, Unit * 9 / 10), color);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            Royal.Banner(e.Graphics, ClientRectangle, Head);
        }

        private bool SearchPulse => discovery != null && browserError == null && list.Items.Count == 0 &&
            DialogArt.HasGraphic(this, GraphicEffects.Ambient) && SystemInformation.IsMenuAnimationEnabled;

        private void PaintSelection(object sender, PaintEventArgs e)
        {
            var r = details.ClientRectangle;
            var g = e.Graphics;
            var row = list.SelectedItem as LanListing;
            Title(g, row?.Settings.Name ?? Lang.Get("Локальная сеть"), Royal.Part(r, 6, 4, 88, 8), Unit * 5 / 4, Gold);
            Royal.Art(g, Royal.Part(r, 6, 14, 88, 28), Royal.Network);
            int y = r.Height * 61 / 100;
            Box(g, new Rectangle(Unit, y, r.Width - 2 * Unit, 1), Royal.Border);
            for (int i = -1; i <= 1; i++)
            {
                double pulse = SearchPulse ? Math.Sin(clock.Elapsed.TotalSeconds * 3 - i) : 0;
                int radius = Math.Max(2, (int)Math.Round(Unit * (.25 + .10 * pulse)));
                Star(g, r.Width / 2 + i * Unit, y, radius, i == 0 || pulse > .6 ? Gold : Royal.Border, true);
            }
        }

        private void PaintSeats(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            foreach (var label in new[] { hostPlayer, guestPlayer })
            {
                bool host = label == hostPlayer;
                bool present = seat is { Connected: true } || host == hosting;
                int side = host ? hostSide : guestSide;
                var row = new Rectangle(Unit, label.Top, roster.Width - 2 * Unit, label.Height);
                Box(g, row, present ? Royal.Selected : Royal.Tile, 4, present ? Mint : Royal.Border);
                var tile = new Rectangle(row.Left + Unit / 2, row.Y + Unit / 2, row.Height - Unit, row.Height - Unit);
                if (present && side != 0)
                {
                    Box(g, tile, RGB(side < 0 ? 0xb9a0be : 0x684968), 3);
                    PixelArt.DrawPiece(g, tile, side * (int)Kind.King);
                }
                else RoyalDialog.Glyph(g, present ? DialogArt.Profile : DialogArt.Plus, Rectangle.Inflate(tile, -Unit / 3, -Unit / 3), present ? Gold : Muted);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (waiting != null && start != null) Place();
        }

        private void Place()
        {
            int n = Unit, gap = Gap;
            int w = Width - gap * 2, h = Height - Head - gap * 2;
            if (w < 250 || h < 190) return;
            int fontSize = Math.Max(16, n * 8 / 5);
            if (readingFont?.Size != fontSize)
            {
                var old = readingFont;
                readingFont = new Font("BoldPixels", fontSize, FontStyle.Regular, GraphicsUnit.Pixel);
                message.Font = chat.Font = hostingAddress.Font = readingFont;
                old?.Dispose();
            }
            title.Pixels = n * 3 / 2;
            empty.Pixels = listingInfo.Pixels = chatHint.Pixels = Math.Max(12, n);
            title.SetBounds(Head + gap, 0, w * 2 / 3, Head);
            int bh = Math.Max(32, n * 3);
            back.SetBounds(Width - gap - n * 10, (Head - bh) / 2, n * 10, bh);
            browser.SetBounds(gap, Head + gap, w, h);
            waiting.Bounds = browser.Bounds;
            int right = w * 31 / 100;
            table.SetBounds(0, 0, w - right - gap, h);
            details.SetBounds(w - right, 0, right, h);
            int pad = n * 6 / 5;
            int inner = table.Width - 2 * pad;
            notice.SetBounds(pad, pad, inner, 3 * n);
            notice.Pixels = n;
            if (browserError != null) notice.Text = browserError;
            notice.ForeColor = browserError == null ? Mint : Royal.Rose;
            int top = notice.Bottom + n * 3;
            int available = h - top - pad;
            int count = Math.Max(1, available / Math.Max(36, n * 7 / 2));
            list.ItemHeight = Math.Max(1, available / count);
            list.SetBounds(pad, top, inner, list.ItemHeight * count);
            empty.Bounds = Royal.Part(list.Bounds, 6, 33, 88, 28);
            var cols = Columns(inner);
            for (int i = 0; i < headers.Length; i++)
            {
                headers[i].Pixels = Math.Max(9, n * 4 / 5);
                headers[i].SetBounds(pad + cols[i] + 3, notice.Bottom, cols[i + 1] - cols[i] - 6, 3 * n);
            }
            var detail = details.ClientRectangle;
            listingInfo.Bounds = Royal.Part(detail, 5, 43, 90, 16);
            direct.SetBounds(pad, h - pad - bh, right - 2 * pad, bh);
            create.SetBounds(pad, direct.Top - gap - bh, direct.Width, bh);
            join.SetBounds(pad, create.Top - gap - bh, direct.Width, bh);

            int left = w * 43 / 100;
            roster.SetBounds(0, 0, left, h);
            conversation.SetBounds(left + gap, 0, w - left - gap, h);
            inner = left - 2 * pad;
            name.Pixels = chatTitle.Pixels = n * 5 / 4;
            rules.Pixels = colorTitle.Pixels = hostPlayer.Pixels = guestPlayer.Pixels = lobbyState.Pixels = n;
            countdown.Pixels = n * 2;
            name.SetBounds(pad, pad, inner, 3 * n);
            rules.SetBounds(pad, name.Bottom, inner, n * 2);
            int row = h / 9;
            hostPlayer.SetBounds(pad + row, h * 18 / 100, inner - row, row);
            guestPlayer.SetBounds(pad + row, hostPlayer.Bottom + gap, inner - row, row);
            colorTitle.SetBounds(pad, guestPlayer.Bottom + gap, inner, 2 * n);
            int step = (inner + gap) / 3;
            for (int i = 0; i < colors.Length; i++)
                colors[i].SetBounds(pad + i * step, colorTitle.Bottom + n / 2, step - gap, bh);
            lobbyState.SetBounds(pad, h * 64 / 100, inner, 3 * n);
            countdown.SetBounds(pad, lobbyState.Bottom, inner, bh);
            hostingAddress.Bounds = countdown.Bounds;
            start.SetBounds(pad, h - pad - bh, inner, bh);

            int body = conversation.Width - 2 * pad;
            chatTitle.SetBounds(pad, pad, body, 3 * n);
            send.SetBounds(conversation.Width - pad - 10 * n, h - pad - bh, 10 * n, bh);
            message.SetBounds(pad, send.Top, send.Left - pad - gap, bh - 3);
            chat.SetBounds(pad, chatTitle.Bottom + gap, body, message.Top - chatTitle.Bottom - gap * 2);
            chatHint.Bounds = Royal.Part(chat.Bounds, 6, 30, 88, 40);
        }

        private void ReleaseLobby()
        {
            if (operation != null) { operation.Cancel(); operation.Dispose(); operation = null; }
            if (listener != null) { listener.Stop(); listener = null; }
            if (pending != null)
            {
                pending.ContinueWith(task =>
                {
                    if (task.Status == TaskStatus.RanToCompletion) task.Result.Dispose();
                    else if (task.IsFaulted) task.Exception.Handle(error => true);
                }, TaskScheduler.Default);
                pending = null;
            }
            if (seat != null) { seat.Dispose(); seat = null; }
            if (discovery != null) { discovery.Dispose(); discovery = null; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); ReleaseLobby(); }
            base.Dispose(disposing);
            if (disposing) readingFont?.Dispose();
        }
    }
}
