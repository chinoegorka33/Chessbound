using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess
{
    internal sealed class RogueBattleLog
    {
        internal struct Entry
        {
            public readonly int Figure, Turn, Side;
            public readonly Kind Captured;

            public Entry(int figure, int turn, int side, Kind captured)
            { Figure = figure; Turn = turn; Side = side; Captured = captured; }
        }

        private readonly int[] figures;
        public readonly Entry[] Actions;
        public readonly Entry[] White, Captures, Losses;

        public RogueBattleLog(Game game)
        {
            figures = Enumerable.Range(0, game.InitialPosition.SquareCount).ToArray();
            Actions = new Entry[game.Moves.Count];
            int turn = 0;
            for (int i = 0; i < Actions.Length; i++)
            {
                var before = game.BeforeMoves[i];
                var move = game.Moves[i];
                int side = before.Side;
                if (game.InitialPosition.SpendsHeroTurn && game.HeroActionPly == i) turn++;
                if (side == 1 && before.BonusSquare < 0 && !before.QuietStep) turn++;
                int capture = move.Special == Special.EnPassant ? move.To - side * before.Size : move.To;
                Actions[i] = new Entry(figures[move.From], turn, side,
                    before.CapturedKind(move));
                int moving = figures[move.From];
                figures[capture] = -1;
                figures[move.From] = -1;
                int landing = before.Landing(move);
                if (landing>=0) figures[landing]=moving;
                if (move.Special == Special.CastleShort) Transfer(move.From + 3, move.From + 1);
                if (move.Special == Special.CastleLong) Transfer(move.From - 4, move.From - 1);
            }
            White = Actions.Where(move => move.Side == 1).ToArray();
            Captures = White.Where(move => move.Captured != Kind.None).ToArray();
            Losses = Actions.Where(move => move.Side == -1 && move.Captured != Kind.None).ToArray();
        }

        private void Transfer(int from, int to)
        { figures[to] = figures[from]; figures[from] = -1; }

        public bool Survived(int figure) { return Array.IndexOf(figures, figure) >= 0; }
        public bool LastMoveBy(int figure)
        { return Actions.Length > 0 && Actions[Actions.Length - 1].Side == 1 && Actions[Actions.Length - 1].Figure == figure; }
    }
}
