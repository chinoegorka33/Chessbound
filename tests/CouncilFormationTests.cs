using System;
using System.IO;
using System.Linq;

namespace ClassicChess;

internal static class CouncilFormationTests
{
    private static void Check(bool success, string label)
    {
        if (!success) throw new InvalidOperationException("Formation: " + label);
    }

    private static RogueRun Visit(int seed, string hand = "112", int coins = 130, bool shopping = false,
        string forms = null, RogueEquipment gear = null, int difficulty = 1) =>
        new(seed, round:5, previousMoves:12, wins:4, coins:coins, lastOutcome:RoundOutcome.Win,
            difficulty:difficulty, boardSize:Position.BattleSize, usesProfileUnlocks:true, forgeRanks:0,
            draftRoute:true, councilData:"0:15:0:0:"+hand+":0", equipment:gear, upgrades:PermanentUpgrade.ArmyLimit,
            forgeData:forms, inShop:shopping, shopVisits:shopping ? 1 : 0, graduatedDifficulty:true);

    internal static void Run(string path)
    {
        var file = new GameSave(path);
        RogueRun current = Visit(7);
        bool Save() { file.WriteRun(current); return !file.Failed; }
        static string Signature(Position p) => string.Join("/",Enumerable.Range(0,p.SquareCount)
            .Select(i=>$"{p[i]},{p.Form(i)?.Id},{p.Form(i)?.Key},{p.ObstacleAt(i)}"));
        void Reload()
        {
            string before = Signature(current.Game.InitialPosition);
            current = file.LoadRun();
            Check(current != null && current.GraduatedDifficulty && Signature(current.Game.InitialPosition) == before,
                "same position, rule set and tempers after reload");
        }
        try
        {
            Check(!current.CanHire(Kind.King) && !current.CanHire(Kind.None) && !current.CanHire(Kind.DecoyKing), "only normal cards");
            foreach (var k in new[]{Kind.Pawn,Kind.Knight,Kind.Bishop,Kind.Rook,Kind.Queen})
            {
                current = Visit(7);
                int price = RogueRun.CouncilPrice(k);
                Check(!current.Hire(k,()=>false) && current.CouncilHires==0 && current.Coins==130 && current.CouncilRoster().Length==3, "rollback hire");
                Check(current.Hire(k,Save), "hire "+k);
                Reload();
                Check(current.Coins==130-price && current.CouncilHires==1 && current.CouncilRoster().Last().Kind==k, "permanent hire");
            }
            current = Visit(21, coins:4);
            Check(!current.CanHire(Kind.Pawn), "never overspend");
            current = Visit(7, "553");
            Check(!current.CanHire(Kind.Pawn), "respect capacity");

            var gear = new RogueEquipment();
            gear.Recruits.Add(Kind.Pawn);
            gear.RecruitTiers.Add(ShopRarity.Rare);
            current = Visit(58,shopping:true,forms:"0;102,2,0,0",gear:gear);
            int Sq(Kind kind) => Enumerable.Range(0,current.Game.InitialPosition.SquareCount)
                .First(s=>current.CanArrange(s) && current.Game.InitialPosition[s]==(int)kind);
            int first = Sq(Kind.Pawn);
            int knight = Sq(Kind.Knight);
            Check(!current.CanArrange(first,0) && !current.CanArrange(first,52) &&
                !current.CanArrange(current.Game.InitialPosition.KingSquare(1)), "zone and king restrictions");
            string original = Signature(current.Game.InitialPosition);
            Check(!current.Arrange(first,knight,()=>false) && !current.HasFormation && !current.CanUndoFormation &&
                original==Signature(current.Game.InitialPosition), "formation rollback");
            Check(current.Arrange(first,knight,Save) && current.IsPinned(first) && current.IsPinned(knight) &&
                current.Game.InitialPosition[first]==(int)Kind.Knight, "swap two cards");
            Check(current.UndoFormation(Save) && !current.HasFormation && original==Signature(current.Game.InitialPosition), "undo swap");
            int open = Enumerable.Range(13,39).First(s=>current.Game.InitialPosition.IsEmpty(s) && current.CanArrange(first,s));
            Check(current.Arrange(first,open,Save), "move into an open cell");
            Reload();
            Check(current.IsPinned(open) && current.Game.InitialPosition[open]==1 && current.Game.InitialPosition[first]==0, "pin persists");
            Check(current.ResetFormation(Save) && original==Signature(current.Game.InitialPosition), "automatic layout");
            Check(current.UndoFormation(Save) && current.IsPinned(open), "undo reset");
            Check(current.Hire(Kind.Pawn,Save), "insert matching card before a shop recruit");
            Reload();
            Check(current.CouncilRoster().Last().Form?.Key==103 && current.CouncilRoster().Last().Form.Id==2, "recruit temper stays on its owner");
            Check(current.Dismiss(0,Save) && current.CouncilRoster().Last().Form?.Key==102, "duplicate reindex");
            Check(current.PinFormation(Save) && current.FormationActive, "pin all");
            Reload();
            Check(current.LeaveCouncil(Save) && !current.CanHire(Kind.Pawn) && !current.CanArrange(open) &&
                current.InShop && current.LeaveShop(Save), "resume queued shop");
            Reload();
            Check(current.HasFormation && current.FormationActive, "formation on shop exit");
            current.Game.WinForTesting();
            current.Advance();
            Check(current.Round==6 && current.HasFormation && Save(), "formation on following battle");
            Reload();

            current = Visit(7,"1111");
            Check(current.Hire(Kind.Knight,Save) && current.Hire(Kind.Rook,Save), "multiple hires");
            Reload();
            Check(current.Draft.Pieces.Count == 6 && current.CouncilHires==2 && current.DeploymentCost==10, "expanded hand persistence");
            var lines = File.ReadAllLines(path);
            lines[1] = lines[1][..lines[1].LastIndexOf(':')] + ":100.16,101.16";
            File.WriteAllLines(path,lines);
            Check(file.LoadRun()==null, "duplicate pins rejected");
            current = Visit(38,"12");
            int king = current.Game.InitialPosition.KingSquare(1);
            var blocked = new RogueRun(38,round:5,difficulty:1,boardSize:Position.BattleSize,draftRoute:true,
                councilData:$"0:10:0:0:12:0:0:200.{king}");
            Check(blocked.HasFormation && !blocked.FormationActive &&
                blocked.Game.InitialPosition.KingSquare(1)==king && blocked.Game.Legal.Count>0,
                "The king keeps its square when it blocks a saved pin");
            Check(blocked.ResetFormation(()=>true) && blocked.UndoFormation(()=>true) &&
                blocked.HasFormation && !blocked.FormationActive, "Can restore a temporarily blocked plan");
            current = Visit(27,"1111");
            for (int i=4;i<RogueRun.CouncilCapacity;i++) Check(current.Hire(Kind.Pawn,Save),"Fill the deck");
            Reload();
            Check(!current.CanHire(Kind.Pawn) && current.PinFormation(Save),"Full formation");
            Reload();
            Check(current.FormationActive && Enumerable.Range(0,52).Count(current.IsPinned)==15,
                "Every pawn retains its own square");
            for (int level=1;level<=5;level++)
            {
                current = Visit(29+level, "1234", difficulty:level);
                Check(current.PinFormation(Save), "pin initial field on difficulty "+level);
                Check(current.LeaveCouncil(Save), "council exit");
                for (int battle=5;battle<=11;battle++)
                {
                    Check(Save(), "write formation");
                    Reload();
                    Check(!current.Game.InitialPosition.InCheck(1) && !current.Game.InitialPosition.InCheck(-1) &&
                        current.Game.Legal.Count > 0 && current.HasFormation, "legal initial field");
                    current.Game.WinForTesting();
                    current.Advance();
                }
            }
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
