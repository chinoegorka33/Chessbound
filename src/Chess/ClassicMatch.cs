using System;

namespace ClassicChess
{
    internal sealed class ClassicMatch
    {
        public static readonly int[] TimeControls = { 0, 20, 15, 10, 5 };
        public readonly Game Game;
        public readonly int Round, Minutes;
        public readonly AiLevel Level;
        public readonly Guid Id;
        public readonly ClassicStats Previous;
        public readonly bool HistoryIncomplete;
        public ClassicStats Results { get { return Previous.Add(Game, 1, Elapsed); } }
        public long Elapsed { get; private set; }
        public long WhiteTime { get; private set; }
        public long BlackTime { get; private set; }
        private long? lastUpdate;
        public bool Timed { get { return Minutes > 0; } }
        public bool Running { get { return Timed && Tracking; } }
        public bool Tracking { get { return lastUpdate.HasValue; } }

        public ClassicMatch(int minutes = 0, int round = 1, Game game = null, long white = -1, long black = -1,
            AiLevel level = AiLevel.None, ClassicStats previous = default(ClassicStats), Guid id = default(Guid), long elapsed = 0,
            bool historyIncomplete = false)
        {
            Minutes = minutes;
            Round = round;
            Level = level;
            Previous = previous;
            HistoryIncomplete = historyIncomplete;
            Id = id == Guid.Empty ? Guid.NewGuid() : id;
            Elapsed = elapsed;
            Game = game ?? new Game(Position.Start(), level == AiLevel.Cheater);
            WhiteTime = white < 0 ? minutes * 60000L : white;
            BlackTime = black < 0 ? minutes * 60000L : black;
        }

        public ClassicMatch NextRound(int minutes)
        {
            return new ClassicMatch(minutes, Round + 1, level: Level, previous: Results, id: Id, historyIncomplete: HistoryIncomplete);
        }

        public void Resume(long now)
        {
            if (!Game.Finished && !Tracking) lastUpdate = now;
        }

        public bool Update(long now)
        {
            if (!Tracking || Game.Finished) return false;
            long delta = Math.Max(0, now - lastUpdate.Value);
            lastUpdate = now;
            if (!Timed) { Elapsed += delta; return false; }
            bool white = Game.Position.Side == 1;
            Elapsed += Math.Min(delta, white ? WhiteTime : BlackTime);
            if (white) WhiteTime = Math.Max(0, WhiteTime - delta);
            else BlackTime = Math.Max(0, BlackTime - delta);
            if ((white ? WhiteTime : BlackTime) != 0) return false;
            Game.Flag();
            lastUpdate = null;
            return true;
        }

        public bool Pause(long now)
        {
            bool flagged = Update(now);
            lastUpdate = null;
            return flagged;
        }

        public static string ClockText(long milliseconds)
        {
            long seconds = (milliseconds + 999) / 1000;
            return string.Format("{0:00}:{1:00}", seconds / 60, seconds % 60);
        }
    }
}
