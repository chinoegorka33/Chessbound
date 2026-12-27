using System;
using System.Linq;

namespace ClassicChess;

internal static class ForgeTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
    }

    internal static void Run(GameSave file)
    {
        const PermanentUpgrade twin = PermanentUpgrade.TwinTemper;
        const PermanentUpgrade limit = PermanentUpgrade.TemperLimit;
        Check(Progression.Tree.Count(n => (n.Id & (twin | limit)) != 0 && n.Major &&
            (n.Requires & PermanentUpgrade.Forge) != 0) == 2, "Both forge perks are major upgrades");

        RogueRun Visit(int seed, PermanentUpgrade bonuses, string data = null, bool replay = false) =>
            new(seed, round:11, wins:10, previousMoves:40, previousBossMoves:4, bossWins:1,
                lastOutcome:RoundOutcome.Win, difficulty:1, boardSize:Position.BattleSize,
                usesProfileUnlocks:true, forgeRanks:0, draftRoute:true, coins:20,
                upgrades:PermanentUpgrade.Forge | bonuses, forgeData:data, forgeVisited:replay, replayForgeForms:replay);
        var seeds = Enumerable.Range(1,5000).Where(i => new ArmyDraft(i).Cost == 4);
        int hit = seeds.First(i => Visit(i,twin).DoubleTemper);
        int miss = seeds.First(i => !Visit(i,twin).DoubleTemper);
        var run = Visit(hit, 0, "0,3");
        int[] pieces = Enumerable.Range(0,run.Game.InitialPosition.SquareCount)
            .Where(i => run.Game.InitialPosition[i] == 1).ToArray();
        bool Save() { file.WriteRun(run); return !file.Failed; }
        bool Leave() => run.LeaveForge(Save);
        bool Pair() => run.ForgeCheckout(pieces[2],1,Leave,pieces[3],2);
        Check(RogueRun.TwinChance == 20 && !run.DoubleTemper && !Pair() && run.TemperLimit == 3,
            "The old discount and double-temper purchases no longer grant a second action");
        run = Visit(miss,twin);
        Check(Save() && !file.LoadRun().DoubleTemper, "Reload cannot reroll a failed chance");
        run = Visit(hit,twin);
        Check(Save() && file.LoadRun().DoubleTemper, "Reload preserves a successful second temper");
        Check(!run.ForgeCheckout(pieces[0],1,Leave,pieces[0],2), "Each temper needs a distinct piece");
        Check(!run.ForgeCheckout(pieces[0],1,()=>run.LeaveForge(()=>false),pieces[1],2) &&
            run.PendingForge && run.TemperedCount == 0 && run.Coins == 20, "Failed checkout rolls back both choices");
        using (var room = new ForgeWindow(run,new System.Drawing.Size(1280,720),_ => false))
        {
            room.Show();
            var roster = room.Controls.OfType<ArmyPicker.FloatingPiece>().ToArray();
            var apply = room.Controls.OfType<PixelButton>().Single(b => b.Text.StartsWith(Lang.Get("Закалить")));
            var undo = room.Controls.OfType<PixelButton>().Single(b => b.Text == Lang.Get("Отменить закалку"));
            apply.PerformClick();
            roster[1].PerformClick();
            Check(apply.Enabled, "The second action can target another piece");
            apply.PerformClick();
            Check(!apply.Enabled && roster.Count(p => p.Temper != null) == 2, "Two free tempers are staged");
            undo.PerformClick();
            undo.PerformClick();
            Check(roster.All(p => p.Temper == null) && run.TemperedCount == 0, "Undo preserves the roster");
        }
        Check(Pair() && run.Coins == 20 && file.LoadRun().CouncilRoster().Count(p=>p.Form!=null)==2,
            "A successful roll grants two independent free tempers");
        const string two = "0;100,1,0,0;101,1,0,0";
        const string three = two + ";102,1,0,0";
        run = Visit(hit,twin,two);
        Check(!Pair() && run.TemperedCount == 2, "A second temper cannot exceed the roster limit");
        Check(run.ForgeCheckout(pieces[2],1,Leave,pieces[0],2) && run.TemperedCount == 3,
            "One new temper and one replacement fit in three slots");
        run = Visit(hit,twin,three);
        Check(!run.ForgeCheckout(pieces[3],1,Leave) && run.ForgeCheckout(pieces[1],2,Leave) &&
            file.LoadRun().TemperedCount == 3, "At the cap only retempering is possible");
        run = Visit(hit,twin | limit,two);
        Check(run.TemperLimit == 4 && Pair() && file.LoadRun().TemperedCount == 4,
            "An expanded roster allows four tempered pieces and persists");
        run = Visit(hit,0,three + ";103,2,0,0");
        Check(run.TemperedCount == 3 && run.CouncilRoster().Length == 4 && run.ForgeData == three,
            "Legacy saves keep every piece and the first three forms");
        run = Visit(hit,0,three + ";103,2,0,0",replay:true);
        run.Game.Play(run.Game.Legal.First(m => m.From == pieces[3]));
        Check(Save(), "Store a legacy battle with a move from its extra tempered piece");
        run = file.LoadRun();
        Check(run?.TemperedCount == 4 && run.Game.Moves.Count == 1, "The old move must replay with its original rules");
        run.Game.WinForTesting();
        run.Advance();
        Check(run.TemperedCount == 3 && run.CouncilRoster().Length == 4 && Save() && file.LoadRun().TemperedCount == 3,
            "The extra legacy temper expires after the replayed battle");

        // A temporary promotion in the shop must not clone the existing knight's temper.
        RogueRun Promotion(int plan, bool legacy) => new(hit, round:11, wins:10, previousMoves:40,
            previousBossMoves:4, bossWins:1, lastOutcome:RoundOutcome.Win, difficulty:1,
            boardSize:Position.BattleSize, usesProfileUnlocks:true, forgeRanks:0, draftRoute:true,
            upgrades:PermanentUpgrade.Forge | PermanentUpgrade.ArmyLimit, forgeData:"0;200,4,0,2",
            councilData:"0:15:0:0:1112:0", equipment:new RogueEquipment { ForgePlan = plan },
            purchased:plan < 0 ? ShopItem.None : ShopItem.Reinforce, shopVisits:1, legacyHero:legacy);
        var board = Promotion(-1,false).Game.InitialPosition;
        int pawn = Enumerable.Range(0,board.SquareCount).First(i => board[i] == 1);
        int plan = RogueShop.EncodeForgePlan(pawn,1);
        run = Promotion(plan,false);
        Check(run.Game.InitialPosition[pawn] == (int)Kind.Knight && run.TemporaryForgeTarget(pawn) &&
            run.Game.InitialPosition.Form(pawn) == null && !run.ForgeCheckout(pawn,3,Leave),
            "Temporary promotions do not copy or overwrite a permanent knight's temper");
        Check(!Promotion(plan,true).TemporaryForgeTarget(pawn), "Legacy battles retain the original card mapping");

    }
}
