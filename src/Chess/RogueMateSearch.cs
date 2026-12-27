namespace ClassicChess
{
    internal static class RogueMateSearch
    {
        private const int SearchDepth = 3, NodeLimit = 3000;

        public static int Estimate(Position start, int expectedMoves)
        {
            int nodesLeft = NodeLimit;
            for (int turns = 1; !start.HasDucks && turns <= SearchDepth && nodesLeft > 0; turns++)
                if (ForcesMate(start, turns, ref nodesLeft)) return turns;
            return System.Math.Max(1, (int)System.Math.Ceiling(expectedMoves * .75m));
        }

        private static bool ForcesMate(Position position, int turns, ref int nodesLeft)
        {
            if (nodesLeft == 0) return false;
            nodesLeft--;
            bool white = position.Side == 1;
            bool bonus = position.BonusSquare >= 0;
            if (turns == 0 && !bonus) return !white && position.InCheck(-1) && position.LegalMoves().Count == 0;

            var moves = position.LegalMoves();
            if (!bonus && moves.Count == 0 && !position.CanRescueWithLeap(moves)) return !white && position.InCheck(-1);
            if (!bonus && position.InsufficientMaterial()) return false;
            if (!white)
            {
                foreach (var move in moves)
                    if (!ForcesMate(position.Apply(move), turns, ref nodesLeft)) return false;
                return true;
            }

            int afterMove = bonus ? turns : turns - 1;
            foreach (var move in moves)
            {
                if (nodesLeft == 0) return false;
                if (ForcesMate(position.Apply(move), afterMove, ref nodesLeft)) return true;
            }
            if (bonus) return ForcesMate(position.EndBonus(), turns, ref nodesLeft);
            if (position.HeroReady && position.Hero != HeroPath.Attack)
                for (int square = 0; nodesLeft > 0 && square < position.SquareCount; square++)
                    if (position.CanTargetHero(square, moves) &&
                        ForcesMate(position.ActivateHero(square), position.SpendsHeroTurn ? turns - 1 : turns, ref nodesLeft))
                        return true;
            return false;
        }
    }
}
