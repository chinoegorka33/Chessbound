namespace ClassicChess
{
    // Runs on one game thread. A LAN host or a server can feed requests from either color.
    internal sealed class MatchAuthority
    {
        private readonly ClassicMatch match;
        public Game Game { get { return match.Game; } }
        public long Elapsed { get { return match.Elapsed; } }

        public MatchAuthority(int minutes, int round = 1) { match = new ClassicMatch(minutes, round); }

        public void Start(long now) { match.Resume(now); }

        public long TimeFor(int side) { return side == 1 ? match.WhiteTime : match.BlackTime; }

        public MatchPacket? Tick(long now)
        {
            return match.Update(now) ? (MatchPacket?)Snapshot(MatchMessage.TimedOut) : null;
        }

        public bool Accept(int side, MatchPacket request, out MatchPacket? response)
        {
            response = null;
            if ((side != 1 && side != -1) || request.Round != match.Round) return false;
            if (request.Type == MatchMessage.ResignRequest)
            {
                if (!Game.Finished)
                {
                    Game.Resign(side);
                    response = Snapshot(MatchMessage.Resigned, side);
                }
                return true;
            }
            if (request.Type != MatchMessage.MoveRequest || request.Ply != Game.Moves.Count) return false;
            // The clock might expire while an otherwise valid request is in flight.
            if (Game.Finished) return true;
            if (Game.Position.Side != side) return false;
            Move? move = FindLegalMove(Game, request);
            if (!move.HasValue) return false;
            Game.Play(move.Value);
            response = Snapshot(MatchMessage.Move, request.From, request.To, request.Promotion);
            return true;
        }

        private MatchPacket Snapshot(MatchMessage type, int from = 0, int to = 0, int promotion = 0)
        {
            return new MatchPacket(type, Game.Moves.Count, from, to, promotion, match.WhiteTime, match.BlackTime, match.Round);
        }

        internal static Move? FindLegalMove(Game game, MatchPacket packet)
        {
            foreach (Move move in game.Legal)
                if (move.From == packet.From && move.To == packet.To && (int)move.Promotion == packet.Promotion) return move;
            return null;
        }
    }
}
