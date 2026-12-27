namespace ClassicChess
{
    internal static class RogueTutorial
    {
        internal const int First = 1, SelectPiece = 2, Capture = 3, Lives = 4, MoveLimit = 5, Score = 6,
            FirstResult = 7, FirstShop = 8, RefreshShop = 9, Buffs = 10, AfterShop = 11,
            BossShop = 12, Boss = 13, BossResult = 14, Completed = 15;

        internal static int Current(RogueRun run)
        {
            int lesson = run.TutorialLesson;
            if (lesson <= 0 || lesson >= Completed || run.PendingCouncil || run.Finished) return 0;
            if (run.BossNumber == 1 && run.Outcome != RoundOutcome.None) return run.WonRound ? 0 : BossResult;
            if (run.IsBoss && run.BossNumber == 1) return lesson <= Boss ? Boss : 0;
            if (run.DraftRoute && run.InShop)
                return lesson < AfterShop ? System.Math.Max(FirstShop, lesson) : 0;
            if (run.BossShop && run.Round == 9) return lesson <= BossShop ? BossShop : 0;
            if (run.Round > (run.DraftRoute ? RogueRun.FightForBoss(1) : 9)) return 0;
            if (run.InShop && run.Round == 5 && lesson < AfterShop) return System.Math.Max(FirstShop, lesson);
            if (run.InShop) return 0;
            if ((run.DraftRoute ? run.ShopVisits > 0 : run.Round >= 5) && lesson <= AfterShop) return AfterShop;
            if (lesson < FirstResult && run.Round == 1 && run.Outcome == RoundOutcome.None) return lesson;
            if (lesson <= FirstResult && run.Round == 1 && run.Outcome != RoundOutcome.None) return FirstResult;
            return 0;
        }

        internal static void CompleteOnVictory(RogueRun run)
        {
            if (run.TutorialLesson > 0 && run.TutorialLesson < Completed && run.BossNumber == 1 && run.WonRound)
                run.TutorialLesson = Completed;
        }
    }
}
