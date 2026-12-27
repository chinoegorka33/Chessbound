using System;
using System.Linq;

namespace ClassicChess
{
    internal sealed partial class RogueRun
    {
        internal bool SharedChallenges { get; }
        internal RunMutator ChosenMutators { get; }
        internal RunMutatorRule[] RolledChallenges { get; private set; } = [];
        internal RunMutator MandatoryRules { get; private set; }
        public RunMutator Mutators => ChosenMutators | MandatoryRules;
        internal int DraftRollsUsed { get; private set; }
        internal int RollsLeft => DraftRolls - DraftRollsUsed;

        private void SetChallenges(int rolls)
        {
            DraftRollsUsed=rolls;
            if(!SharedChallenges) return;
            RolledChallenges=RunMutatorRule.Draw(Seed,Difficulty,ChosenMutators,rolls);
            MandatoryRules=RolledChallenges.Aggregate(RunMutator.None,(mask,rule)=>mask|rule.Id);
        }
        public readonly bool PreviousMutatorRules;
        public readonly decimal MutatorMultiplier;
        public bool HasMutator(RunMutator rule) { return (Mutators & rule) != 0; }

        private int MutatorReward(int coins)
        {
            if (Outcome != RoundOutcome.Win) return coins;
            if (HasRival(Rival.Toll)) coins = Math.Max(0,coins-2);
            if (HasMutator(RunMutator.WinTax)) coins = Math.Max(0, coins - 4);
            return coins + (HasMutator(RunMutator.VictoryMoney) ? 4 : 0);
        }

        private void ApplyMutatorFormation()
        {
            AddRivalArmy();
            var guard = GraduatedDifficulty && !NewCourt ? RogueDifficulty.BlackGuard(Difficulty) : Kind.None;
            if (guard != Kind.None) AddMutatorPiece(guard, -1, 4);
            if (Mutators == RunMutator.None) return;
            if (HasMutator(RunMutator.EnemyThin) && UpcomingBossNumber == 0) encounter.EditEnemy(false, Kind.None);
            if (HasMutator(RunMutator.EnemyKnight))
            {
                if (PreviousMutatorRules) AddMutatorPiece(Kind.Knight, -1, 0);
                else if (UpcomingBossNumber > 0 && !AddMutatorPiece(Kind.DecoyKing, -1, 0))
                    encounter.EditEnemy(false, Kind.DecoyKing);
            }
            if (PreviousMutatorRules && HasMutator(RunMutator.EnemyPawns))
            {
                AddMutatorPiece(Kind.Pawn, -1, 2);
                AddMutatorPiece(Kind.Pawn, -1, 5);
            }
            if (DraftRoute && Round == 1) return; // Reinforcements join after the four-piece opening.
            if (HasMutator(RunMutator.AllyPawn)) AddMutatorPiece(Kind.Pawn, 1, 0);
            if (HasMutator(RunMutator.AllyKnight)) AddMutatorPiece(PreviousMutatorRules ? Kind.Bishop : Kind.Knight, 1, 2);
            if (HasMutator(RunMutator.AllyRook)) AddMutatorPiece(Kind.Rook, 1, 5);
        }

        private bool AddMutatorPiece(Kind kind, int side, int offset)
        {
            if (Enumerable.Range(0, encounter.Position.SquareCount).Count(square =>
                Math.Sign(encounter.Position[square]) == side) >= 16) return false;
            if (side == 1) return PlaceAlly(kind, (Seed % BoardSize + offset) % BoardSize) >= 0;
            return encounter.Place(kind, side, (Seed % BoardSize + offset) % BoardSize,
                kind == Kind.DecoyKing ? RogueMark.Elite : RogueMark.Enemy) >= 0;
        }

        private Position AddObstacles(Position initial)
        {
            int stones = Lord==6 ? 6 : HasMutator(RunMutator.Stones) ? 4 : 0;
            int ducks = RunMutatorRule.Ducks(Mutators);
            int neutral = !PreviousMutatorRules && HasMutator(RunMutator.EnemyPawns) ? 2 : 0;
            if (stones == 0 && ducks == 0 && neutral == 0) return initial;
            var layout = new Obstacle[initial.SquareCount];
            var random = new Random(unchecked(Seed ^ Round * 251011));
            var candidates = Enumerable.Range(0, layout.Length).Where(square => initial.IsEmpty(square) &&
                square / BoardSize >= 2 && square / BoardSize < Position.RankCountFor(BoardSize) - 2)
                .OrderBy(square => random.Next()).ToArray();
            int placed = 0;
            foreach (int square in candidates)
            {
                layout[square] = placed < ducks ? Obstacle.Duck : placed >= ducks + stones ? Obstacle.NeutralPawn :
                    (placed - ducks) % 2 == 0 ? Obstacle.StoneAcross : Obstacle.StoneAlong;
                var test = initial.WithObstacles(layout);
                if (test.LegalMoves().Count == 0) layout[square] = Obstacle.None;
                else if (++placed >= stones + ducks + neutral) break;
            }
            return placed == 0 ? initial : initial.WithObstacles(layout);
        }

        public static DuckAction ChooseBlackDuck(Position position)
        {
            var action = new DuckAction(-1, -1);
            int best = DuckValue(position);
            int king = position.KingSquare(1), size = position.Size;
            var candidates = Enumerable.Range(0, position.SquareCount).Where(position.IsEmpty)
                .OrderBy(square => Math.Max(Math.Abs(square % size - king % size), Math.Abs(square / size - king / size)))
                .ToArray();
            for (int from = 0; from < position.SquareCount; from++)
            {
                if (position.ObstacleAt(from) != Obstacle.Duck) continue;
                foreach (int to in candidates.Take(22))
                {
                    var next = position.MoveDuck(from, to);
                    if (next == null) continue;
                    int score = DuckValue(next);
                    if (score <= best) continue;
                    best = score;
                    action = new DuckAction(from, to);
                }
            }
            return action;
        }

        private static int DuckValue(Position position)
        {
            int replies = position.LegalMoves().Count;
            if (replies == 0) return position.InCheck(1) ? 500 : -500;
            return (position.InCheck(1) ? 40 : 0) - replies;
        }
    }
}
