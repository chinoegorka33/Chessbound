using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace ClassicChess
{
    internal sealed class LanListing
    {
        public readonly IPAddress Address;
        public readonly Guid Id;
        public readonly LanSettings Settings;
        public readonly int Players;
        public readonly long Seen;

        public LanListing(Guid id, IPAddress address, LanSettings settings, int players, long seen)
        {
            Id = id; Address = address; Settings = settings; Players = players; Seen = seen;
        }

        public override string ToString() { return Settings.Name; }
    }

    internal sealed class LanDiscovery : IDisposable
    {
        public const int Port = 47843;
        private readonly UdpClient udp;
        private readonly LanSettings host;
        private readonly IPEndPoint[] targets;
        private readonly Dictionary<Guid, LanListing> listings = new Dictionary<Guid, LanListing>();
        private readonly byte[] lobbyId = Guid.NewGuid().ToByteArray();
        private readonly byte[] query = { 0x43, 0x48, 0x53, (byte)MatchPacket.ProtocolVersion };
        private long nextProbe;

        public LanDiscovery(LanSettings host = null, int port = Port, IPAddress[] addresses = null)
        {
            this.host = host;
            var endpoints = host == null ? addresses ?? BroadcastAddresses() : new IPAddress[0];
            targets = endpoints.Select(ip => new IPEndPoint(ip, port)).ToArray();
            udp = new UdpClient(AddressFamily.InterNetwork);
            try
            {
                udp.EnableBroadcast = host == null;
                udp.ExclusiveAddressUse = true;
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, host == null ? 0 : port));
            }
            catch { udp.Close(); throw; }
        }

        public IEnumerable<LanListing> Listings { get { return listings.Values; } }

        public bool Tick(long now, int occupancy = 0)
        {
            bool changed = false;
            if (host == null && now >= nextProbe)
            {
                nextProbe = now + 1400;
                foreach (IPEndPoint target in targets) Send(query, target);
            }
            var source = new IPEndPoint(IPAddress.Any, 0);
            for (int i = 0; i < 32; i++)
            {
                try
                {
                    if (!udp.Client.Poll(0, SelectMode.SelectRead)) break;
                    byte[] bytes = udp.Receive(ref source);
                    if (host != null)
                    {
                        if (bytes.SequenceEqual(query))
                        {
                            byte[] reply = new MatchPacket(MatchMessage.Lobby, MatchPacket.ProtocolVersion, MatchPacket.Magic,
                                host.Minutes, host.Rounds, BitConverter.ToInt64(lobbyId, 0), BitConverter.ToInt64(lobbyId, 8),
                                occupancy, host.Name).Encode();
                            Send(reply, source);
                        }
                    }
                    else if (ReadListing(source.Address, bytes, now)) changed = true;
                }
                catch (SocketException) { break; }
            }
            foreach (var address in listings.Where(pair => now - pair.Value.Seen > 5000).Select(pair => pair.Key).ToArray())
                changed |= listings.Remove(address);
            return changed;
        }

        private bool ReadListing(IPAddress address, byte[] bytes, long now)
        {
            if (bytes.Length < 39 || bytes.Length > 135) return false;
            try
            {
                using (var stream = new MemoryStream(bytes, false))
                {
                    var frame = MatchPacket.ReadAsync(stream).GetAwaiter().GetResult();
                    if (stream.Position != stream.Length || frame.Type != MatchMessage.Lobby || frame.From != MatchPacket.Magic ||
                        frame.Ply != MatchPacket.ProtocolVersion || (frame.Round != 1 && frame.Round != 2)) return false;
                    var settings = new LanSettings(frame.Text, frame.To, frame.Promotion);
                    var id = new Guid(BitConverter.GetBytes(frame.White).Concat(BitConverter.GetBytes(frame.Black)).ToArray());
                    if (id == Guid.Empty) return false;
                    LanListing previous;
                    bool changed = !listings.TryGetValue(id, out previous) || previous.Players != frame.Round ||
                        previous.Settings.Name != settings.Name || previous.Settings.Minutes != settings.Minutes ||
                        previous.Settings.Rounds != settings.Rounds;
                    if (previous == null && listings.Count >= 64) return false;
                    if (previous != null && IPAddress.IsLoopback(previous.Address)) address = previous.Address;
                    listings[id] = new LanListing(id, address, settings, frame.Round, now);
                    if (previous != null && !previous.Address.Equals(address)) changed = true;
                    return changed;
                }
            }
            catch (IOException) { return false; }
            catch (InvalidDataException) { return false; }
        }

        private void Send(byte[] bytes, IPEndPoint destination)
        {
            try { udp.Send(bytes, bytes.Length, destination); }
            catch (SocketException) { }
        }

        private static IPAddress[] BroadcastAddresses()
        {
            var addresses = new HashSet<IPAddress> { IPAddress.Broadcast, IPAddress.Loopback };
            foreach (var entry in LocalInterfaces())
            {
                if (entry.IPv4Mask == null) continue;
                byte[] ip = entry.Address.GetAddressBytes(), mask = entry.IPv4Mask.GetAddressBytes();
                for (int index = 0; index < ip.Length; index++) ip[index] = (byte)(ip[index] | ~mask[index]);
                addresses.Add(new IPAddress(ip));
            }
            return addresses.ToArray();
        }

        public static string HostAddresses()
        {
            return string.Join(" / ", LocalInterfaces().Select(entry => entry.Address).Distinct().DefaultIfEmpty(IPAddress.Loopback));
        }

        private static UnicastIPAddressInformation[] LocalInterfaces()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up && adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses)
                    .Where(entry => entry.Address.AddressFamily == AddressFamily.InterNetwork).ToArray();
            }
            catch (NetworkInformationException) { return new UnicastIPAddressInformation[0]; }
        }

        public void Dispose() { udp.Close(); }
    }
}
