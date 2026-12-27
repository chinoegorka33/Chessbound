using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ClassicChess
{
    internal enum MatchMessage : byte
    {
        Hello = 1, Lobby, Chat, ColorChoice, Countdown, Start, MoveRequest, Move, ResignRequest, Resigned, TimedOut, Ping, NextRound
    }

    internal struct MatchPacket
    {
        public const int ProtocolVersion = 2;
        public const int Magic = 0x32485343;
        private const int HeaderSize = 39, MaxPayload = 480;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        public readonly MatchMessage Type;
        public readonly int Ply, From, To, Promotion, Round;
        public readonly long White, Black;
        public readonly string Text;

        public MatchPacket(MatchMessage type, int ply = 0, int from = 0, int to = 0, int promotion = 0,
            long white = 0, long black = 0, int round = 1, string text = null)
        {
            Type = type;
            Ply = ply;
            From = from;
            To = to;
            Promotion = promotion;
            White = white;
            Black = black;
            Round = round;
            Text = text;
        }

        public byte[] Encode()
        {
            byte[] payload = Text == null ? new byte[0] : Utf8.GetBytes(Text);
            if (payload.Length > MaxPayload) throw new InvalidDataException("Message too long");
            using (var bytes = new MemoryStream(HeaderSize + payload.Length))
            using (var writer = new BinaryWriter(bytes))
            {
                writer.Write((byte)Type);
                writer.Write(Ply);
                writer.Write(From);
                writer.Write(To);
                writer.Write(Promotion);
                writer.Write(White);
                writer.Write(Black);
                writer.Write(Round);
                writer.Write((ushort)payload.Length);
                writer.Write(payload);
                return bytes.ToArray();
            }
        }

        public static async Task<MatchPacket> ReadAsync(Stream stream)
        {
            var buffer = new byte[HeaderSize];
            await FillAsync(stream, buffer).ConfigureAwait(false);
            using (var reader = new BinaryReader(new MemoryStream(buffer)))
            {
                var type = (MatchMessage)reader.ReadByte();
                int ply = reader.ReadInt32(), from = reader.ReadInt32(), to = reader.ReadInt32(), promotion = reader.ReadInt32();
                long white = reader.ReadInt64(), black = reader.ReadInt64();
                int round = reader.ReadInt32(), size = reader.ReadUInt16();
                if (size > MaxPayload || (size != 0 && type != MatchMessage.Lobby && type != MatchMessage.Chat))
                    throw new InvalidDataException("Invalid message length");
                var text = new byte[size];
                await FillAsync(stream, text).ConfigureAwait(false);
                try { return new MatchPacket(type, ply, from, to, promotion, white, black, round, Utf8.GetString(text)); }
                catch (DecoderFallbackException) { throw new InvalidDataException("Invalid text encoding"); }
            }
        }

        private static async Task FillAsync(Stream stream, byte[] buffer)
        {
            for (int offset = 0; offset < buffer.Length;)
            {
                int count = await stream.ReadAsync(buffer, offset, buffer.Length - offset).ConfigureAwait(false);
                if (count == 0) throw new EndOfStreamException();
                offset += count;
            }
        }
    }

    // Implementations deliver ordered packets. All match state is owned by the game thread.
    internal interface IMatchLink : IDisposable
    {
        bool Connected { get; }
        bool Send(MatchPacket packet);
        bool TryReceive(out MatchPacket packet);
    }

    internal sealed class TcpMatchLink : IMatchLink
    {
        private readonly TcpClient client;
        private readonly BlockingCollection<MatchPacket> incoming = new BlockingCollection<MatchPacket>(64);
        private readonly BlockingCollection<MatchPacket> outgoing = new BlockingCollection<MatchPacket>(64);
        private volatile bool connected = true;
        private int closed;
        public bool Connected { get { return connected; } }

        public TcpMatchLink(TcpClient client)
        {
            this.client = client;
            client.NoDelay = true;
            NetworkStream stream = client.GetStream();
            Task.Run(() => ReadLoop(stream));
            Task.Factory.StartNew(() => WriteLoop(stream), CancellationToken.None,
                TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        public bool Send(MatchPacket packet)
        {
            if (!Connected) return false;
            try { if (outgoing.TryAdd(packet)) return true; }
            catch (InvalidOperationException) { }
            Dispose();
            return false;
        }

        public bool TryReceive(out MatchPacket packet) { return incoming.TryTake(out packet); }

        private async Task ReadLoop(NetworkStream stream)
        {
            try
            {
                while (Connected && incoming.TryAdd(await MatchPacket.ReadAsync(stream).ConfigureAwait(false))) { }
            }
            catch (IOException) { }
            catch (InvalidDataException) { }
            catch (ObjectDisposedException) { }
            finally { Dispose(); }
        }

        private void WriteLoop(NetworkStream stream)
        {
            try
            {
                foreach (MatchPacket packet in outgoing.GetConsumingEnumerable())
                {
                    if (!Connected) return;
                    byte[] bytes = packet.Encode();
                    stream.Write(bytes, 0, bytes.Length);
                }
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            finally { Dispose(); }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref closed, 1) != 0) return;
            connected = false;
            outgoing.CompleteAdding();
            client.Close();
        }
    }
}
