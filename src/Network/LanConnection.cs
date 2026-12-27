using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ClassicChess
{
    internal sealed class LanSettings
    {
        public const int NameLimit = 24, RoundLimit = 9, ChatLimit = 120;
        public readonly string Name;
        public readonly int Minutes, Rounds;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        public LanSettings(string name, int minutes, int rounds)
        {
            if (!ValidText(name, NameLimit) || !ClassicMatch.TimeControls.Contains(minutes) || rounds < 1 || rounds > RoundLimit)
                throw new InvalidDataException("Invalid lobby settings");
            Name = name; Minutes = minutes; Rounds = rounds;
        }

        public static bool ValidText(string text, int limit)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > limit || text.Any(c => char.IsControl(c))) return false;
            try { Utf8.GetByteCount(text); return true; }
            catch (EncoderFallbackException) { return false; }
        }

        public string TimeLabel { get { return Minutes == 0 ? Lang.Get("Без таймера") : Minutes + Lang.Get(" мин"); } }
    }

    internal sealed class LanSeat : IDisposable
    {
        private const int CountdownMilliseconds = 5000;
        private IMatchLink link;
        private long? deadline, lastPacket;
        private long nextPing;
        private readonly Random random = new Random();
        private int hostSide;
        public readonly LanSettings Settings;
        public readonly bool Host;
        public bool Connected { get { return link != null && link.Connected; } }
        public bool Counting { get { return deadline.HasValue; } }
        public int Preference { get; private set; }
        public int PeerPreference { get; private set; }
        public int AssignedSide { get { return Host ? hostSide : -hostSide; } }

        public LanSeat(IMatchLink link, LanSettings settings, bool host)
        {
            this.link = link; Settings = settings; Host = host;
        }

        public bool BeginCountdown(long now)
        {
            if (!Host || !Connected || Counting) return false;
            hostSide = Preference == PeerPreference ? (random.Next(2) == 0 ? 1 : -1)
                : Preference != 0 ? Preference : -PeerPreference;
            if (!link.Send(new MatchPacket(MatchMessage.Countdown, from: hostSide))) return false;
            deadline = now + CountdownMilliseconds;
            return true;
        }

        public void SelectColor(int side)
        {
            if (!Connected || Counting || side < -1 || side > 1 || Preference == side) return;
            if (link.Send(new MatchPacket(MatchMessage.ColorChoice, from: side))) Preference = side;
        }

        public int Seconds(long now)
        {
            return !Counting ? 0 : (int)Math.Max(1, (deadline.Value - now + 999) / 1000);
        }

        public bool SendChat(string message)
        {
            return Connected && LanSettings.ValidText(message, LanSettings.ChatLimit) &&
                link.Send(new MatchPacket(MatchMessage.Chat, text: message));
        }

        public NetworkMatch Tick(long now, Action<string> receiveChat)
        {
            if (!Connected) return null;
            if (!lastPacket.HasValue) { lastPacket = now; nextPing = now + 3000; }
            MatchPacket packet;
            for (int i = 0; i < 64 && link.TryReceive(out packet); i++)
            {
                lastPacket = now;
                if (packet.Type == MatchMessage.Ping) continue;
                if (packet.Type == MatchMessage.Chat && LanSettings.ValidText(packet.Text, LanSettings.ChatLimit))
                    receiveChat(packet.Text);
                else if (packet.Type == MatchMessage.ColorChoice && packet.From >= -1 && packet.From <= 1)
                {
                    if (!Counting) PeerPreference = packet.From;
                }
                else if (!Host && packet.Type == MatchMessage.Countdown && !Counting && (packet.From == 1 || packet.From == -1))
                {
                    hostSide = packet.From;
                    deadline = now + CountdownMilliseconds;
                }
                else if (!Host && packet.Type == MatchMessage.Start && Counting)
                    return StartMatch();
                else { Dispose(); return null; }
            }
            if (now - lastPacket.Value >= 12000) { Dispose(); return null; }
            if (Host && Counting && now >= deadline.Value && link.Send(new MatchPacket(MatchMessage.Start)))
                return StartMatch();
            if (now >= nextPing)
            {
                nextPing = now + 3000;
                link.Send(new MatchPacket(MatchMessage.Ping));
            }
            return null;
        }

        private NetworkMatch StartMatch()
        {
            var match = new NetworkMatch(link, AssignedSide, Settings.Minutes,
                Host ? new MatchAuthority(Settings.Minutes) : null, Settings.Rounds);
            link = null;
            return match;
        }

        public void Dispose()
        {
            if (link == null) return;
            link.Dispose();
            link = null;
        }
    }

    internal static class LanConnection
    {
        public const int Port = 47842;

        public static async Task<LanSeat> HostAsync(TcpListener listener, LanSettings settings, CancellationToken token)
        {
            try
            {
                using (token.Register(listener.Stop))
                {
                    token.ThrowIfCancellationRequested();
                    TcpClient client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    return await HandshakeAsync(client, settings, token).ConfigureAwait(false);
                }
            }
            catch { token.ThrowIfCancellationRequested(); throw; }
        }

        public static async Task<LanSeat> JoinAsync(IPAddress address, int port, CancellationToken token)
        {
            var client = new TcpClient(AddressFamily.InterNetwork);
            try
            {
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    timeout.CancelAfter(8000);
                    using (timeout.Token.Register(client.Close))
                        await client.ConnectAsync(address, port).ConfigureAwait(false);
                }
                return await HandshakeAsync(client, null, token).ConfigureAwait(false);
            }
            catch { client.Close(); token.ThrowIfCancellationRequested(); throw; }
        }

        private static async Task<LanSeat> HandshakeAsync(TcpClient client, LanSettings hostSettings, CancellationToken token)
        {
            bool handedOff = false;
            try
            {
                LanSettings settings = hostSettings;
                client.NoDelay = true;
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    timeout.CancelAfter(8000);
                    using (timeout.Token.Register(client.Close))
                    {
                        var stream = client.GetStream();
                        if (hostSettings != null)
                        {
                            Validate(await MatchPacket.ReadAsync(stream).ConfigureAwait(false), MatchMessage.Hello);
                            await WriteAsync(stream, MatchMessage.Lobby, settings).ConfigureAwait(false);
                        }
                        else
                        {
                            await WriteAsync(stream, MatchMessage.Hello, null).ConfigureAwait(false);
                            var lobby = await MatchPacket.ReadAsync(stream).ConfigureAwait(false);
                            Validate(lobby, MatchMessage.Lobby);
                            settings = new LanSettings(lobby.Text, lobby.To, lobby.Promotion);
                        }
                        timeout.Token.ThrowIfCancellationRequested();
                    }
                }
                var seat = new LanSeat(new TcpMatchLink(client), settings, hostSettings != null);
                handedOff = true;
                return seat;
            }
            finally { if (!handedOff) client.Close(); }
        }

        private static void Validate(MatchPacket packet, MatchMessage expected)
        {
            if (packet.Type != expected || packet.Ply != MatchPacket.ProtocolVersion || packet.From != MatchPacket.Magic)
                throw new InvalidDataException("Incompatible chess protocol");
        }

        private static Task WriteAsync(Stream stream, MatchMessage type, LanSettings settings)
        {
            var bytes = new MatchPacket(type, MatchPacket.ProtocolVersion, MatchPacket.Magic,
                settings == null ? 0 : settings.Minutes, settings == null ? 0 : settings.Rounds,
                text: settings == null ? null : settings.Name).Encode();
            return stream.WriteAsync(bytes, 0, bytes.Length);
        }
    }
}
