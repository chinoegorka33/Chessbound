using System;

namespace ClassicChess
{
    internal sealed class NetworkMatch : IDisposable
    {
        private const int PingInterval = 3000, SilenceLimit = 12000;
        private readonly IMatchLink link;
        private MatchAuthority authority;
        private long? lastPacket;
        private long nextPing, clockAt, white, black, roundStarted;
        private Move? requestedMove;
        private bool requestedResignation;
        private bool resultCounted;
        private readonly int initialSide;

        public Game Game { get; private set; }
        public int LocalSide { get; private set; }
        public int Minutes { get; private set; }
        public int Round { get; private set; }
        public int Rounds { get; private set; }
        public Guid Id { get; private set; }
        public ClassicStats Results { get; private set; }
        public decimal HostScore { get { return Results.FirstWins + Results.Draws * .5m; } }
        public decimal GuestScore { get { return Results.SecondWins + Results.Draws * .5m; } }
        public bool Host { get { return authority != null; } }
        public bool MoreRounds { get { return Connected && Game.Finished && Round < Rounds; } }
        public bool Connected { get; private set; }
        public bool CanMove { get { return CanResign && Game.Position.Side == LocalSide; } }
        public bool CanResign { get { return Connected && !WaitingForConfirmation && !Game.Finished; } }
        public bool WaitingForConfirmation { get { return requestedMove.HasValue || requestedResignation; } }

        public NetworkMatch(IMatchLink link, int localSide, int minutes, MatchAuthority authority = null, int rounds = 1)
        {
            this.link = link;
            this.authority = authority;
            Id = Guid.NewGuid();
            Game = authority == null ? new Game() : authority.Game;
            Minutes = minutes;
            LocalSide = initialSide = localSide;
            Rounds = rounds;
            Round = 1;
            white = black = minutes * 60000L;
            Connected = true;
        }

        public void Tick(long now)
        {
            if (!Connected) return;
            if (!lastPacket.HasValue)
            {
                lastPacket = clockAt = roundStarted = now;
                nextPing = now + PingInterval;
                if (authority != null) authority.Start(now);
            }
            MatchPacket packet;
            for (int i = 0; Connected && i < 64 && link.TryReceive(out packet); i++)
            {
                lastPacket = now;
                if (packet.Type == MatchMessage.Ping || packet.Type == MatchMessage.Chat || packet.Type == MatchMessage.ColorChoice) continue;
                if (authority != null) UpdateAuthorityClock(now);
                if (!Receive(packet, now)) { Disconnect(now); return; }
            }
            if (!link.Connected || now - lastPacket.Value >= SilenceLimit) { Disconnect(now); return; }
            if (authority != null) UpdateAuthorityClock(now);
            if (now >= nextPing)
            {
                nextPing = now + PingInterval;
                Send(new MatchPacket(MatchMessage.Ping), now);
            }
        }

        public void Play(Move move, long now)
        {
            Tick(now);
            if (!CanMove || !Game.Legal.Contains(move)) return;
            var request = new MatchPacket(MatchMessage.MoveRequest, Game.Moves.Count, move.From, move.To,
                (int)move.Promotion, round: Round);
            if (authority != null) Accept(LocalSide, request, now);
            else if (Send(request, now)) requestedMove = move;
        }

        public void Resign(long now)
        {
            Tick(now);
            if (!CanResign) return;
            var request = new MatchPacket(MatchMessage.ResignRequest, round: Round);
            if (authority != null) Accept(LocalSide, request, now);
            else requestedResignation = Send(request, now);
        }

        public void NextRound(long now)
        {
            Tick(now);
            if (Host && MoreRounds && Send(new MatchPacket(MatchMessage.NextRound, round: Round + 1), now))
                ResetRound(now);
        }

        private void ResetRound(long now)
        {
            CountResult(now);
            Round++;
            LocalSide = Round % 2 == 1 ? initialSide : -initialSide;
            if (Host) { authority = new MatchAuthority(Minutes, Round); authority.Start(now); }
            Game = Host ? authority.Game : new Game();
            white = black = Minutes * 60000L;
            clockAt = roundStarted = now;
            resultCounted = false;
            ClearRequests();
        }

        private void CountResult(long now)
        {
            if (!Game.Finished || resultCounted) return;
            resultCounted = true;
            int hostColor = Host ? LocalSide : -LocalSide;
            Results = Results.Add(Game, hostColor, Host ? authority.Elapsed : Math.Max(0, now - roundStarted));
        }

        public long TimeFor(int side, long now)
        {
            if (authority != null) return authority.TimeFor(side);
            long time = side == 1 ? white : black;
            return !Game.Finished && Connected && Game.Position.Side == side
                ? Math.Max(0, time - Math.Max(0, now - clockAt)) : time;
        }

        private bool Receive(MatchPacket packet, long now)
        {
            if (!Host && packet.Type == MatchMessage.NextRound && MoreRounds && packet.Round == Round + 1)
            {
                ResetRound(now);
                return true;
            }
            if (Host && packet.Round == Round - 1 && (packet.Type == MatchMessage.MoveRequest || packet.Type == MatchMessage.ResignRequest))
                return true;
            if (packet.Round != Round) return false;
            if (Host) return Accept(-LocalSide, packet, now);

            if (Game.Finished || !ValidClocks(packet)) return false;
            switch (packet.Type)
            {
                case MatchMessage.Move:
                    if (packet.Ply != Game.Moves.Count + 1) return false;
                    Move? move = MatchAuthority.FindLegalMove(Game, packet);
                    if (!move.HasValue || (Game.Position.Side == LocalSide &&
                        (!requestedMove.HasValue || !move.Value.Equals(requestedMove.Value)))) return false;
                    if (Game.Position.Side == LocalSide) requestedMove = null;
                    Game.Play(move.Value);
                    break;
                case MatchMessage.Resigned:
                    if (packet.Ply != Game.Moves.Count || (packet.From != 1 && packet.From != -1)) return false;
                    Game.Resign(packet.From);
                    break;
                case MatchMessage.TimedOut:
                    if (Minutes == 0 || packet.Ply != Game.Moves.Count ||
                        (Game.Position.Side == 1 ? packet.White : packet.Black) != 0) return false;
                    Game.Flag();
                    break;
                default: return false;
            }
            if (Game.Finished) ClearRequests();
            white = packet.White;
            black = packet.Black;
            clockAt = now;
            CountResult(now);
            return true;
        }

        private bool ValidClocks(MatchPacket packet)
        {
            return packet.White >= 0 && packet.White <= white && packet.Black >= 0 && packet.Black <= black;
        }

        private bool Accept(int side, MatchPacket request, long now)
        {
            MatchPacket? response;
            if (!authority.Accept(side, request, out response)) return false;
            CountResult(now);
            if (response.HasValue) Send(response.Value, now);
            return true;
        }

        private void UpdateAuthorityClock(long now)
        {
            MatchPacket? result = authority.Tick(now);
            CountResult(now);
            if (result.HasValue) Send(result.Value, now);
        }

        private void ClearRequests()
        {
            requestedMove = null;
            requestedResignation = false;
        }

        private bool Send(MatchPacket packet, long now)
        {
            if (Connected && link.Send(packet)) return true;
            Disconnect(now);
            return false;
        }

        private void Disconnect(long now)
        {
            if (!Connected) return;
            white = TimeFor(1, now);
            black = TimeFor(-1, now);
            Dispose();
        }

        public void Dispose()
        {
            Connected = false;
            ClearRequests();
            link.Dispose();
        }
    }
}
