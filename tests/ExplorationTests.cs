using System;
using System.IO;
using System.Linq;

namespace ClassicChess;

internal static class ExplorationTests
{
    internal static void Run()
    {
        static void Check(bool state, string message)
        {
            if (!state) throw new InvalidOperationException(message);
        }
        var goals = Progression.Achievements;
        Check(goals.Length >= 100 && goals.Select(a=>a.Id).Distinct().Count() == goals.Length, "Distinct exploration goals");
        var dir = Directory.CreateTempSubdirectory("chess-journal-");
        try
        {
            var path = Path.Combine(dir.FullName,"progress.txt");
            File.WriteAllLines(path, ["chess-progress:6", $"7 0 0 0 0 1 {Guid.Empty:N} 0", "A victory"]);
            var profile = new ProfileProgress(dir.FullName);
            Check(profile.Available && profile.Checkers == 7 && profile.Discoveries == default, "Load pre-journal profile");
            RogueRun Example(int card, bool dev = false)
            {
                var run = new RogueRun(84, difficulty:1, round:2, draftRoute:true, boardSize:Position.BattleSize,
                    upgrades:PermanentUpgrade.CommonStrategy, selectedStrategies:[RogueStrategy.Find(card),null,null],
                    usedDeveloperMode:dev);
                run.Game.Play(run.Game.Legal.First());
                return run;
            }
            var test = Example(1,true);
            profile.Observe(test.Game,test,1);
            Check(profile.Discoveries.Strategies == 0, "Developer battles are not research");
            for (int i = 1; i <= 6; i++)
            {
                var run = Example(i);
                profile.Observe(run.Game,run,1);
                profile = new ProfileProgress(dir.FullName);
                Check(profile.Available && profile.Discoveries.Count("strategies6").Count == i &&
                    profile.Unlocked(goals.Single(a=>a.Id=="victory")) && profile.Checkers==7, "Persist collection across runs");
                Check(profile.Observe(run.Game,run,1)==null, "Do not double count the same card");
            }
            Check(profile.Unlocked(goals.Single(a=>a.Id=="strategies6")) && !profile.Unlocked(goals.Single(a=>a.Id=="strategies18")) &&
                profile.Discoveries.Next("strategies18")==RogueStrategy.Find(7).Name, "Exact milestone and next hint");
            foreach (var a in Exploration.Collections)
                Check(new Journal().Next(a.Id).Length > 0, "A new collection must offer a hint");
            var completed = new Journal((1UL<<36)-1,511,4095,15,1023,31,31,15);
            Check(Journal.TryRead(completed.Encode().Split(' '),out var decoded) && decoded == completed,
                "Full journal round trip");
            var earned = new System.Collections.Generic.HashSet<string>();
            completed.CompleteCollections(earned);
            Check(earned.SetEquals(Exploration.Collections.Select(a=>a.Id)) &&
                earned.All(id=>completed.Next(id) == ""), "No hints after finishing all collections");
            var visit = new RogueRun(84, difficulty:1, round:5, coins:100, draftRoute:true,
                boardSize:Position.BattleSize,councilData:"0:10:0:0:1111:0");
            Check(visit.Hire(Kind.Pawn,()=>true) && visit.Hire(Kind.Pawn,()=>true) &&
                visit.Hire(Kind.Pawn,()=>true) && visit.PinFormation(()=>true), "Recruit and pin a formation");
            profile.Observe(visit.Game,visit,1);
            profile = new ProfileProgress(dir.FullName);
            bool Has(string id) => profile.Unlocked(goals.Single(a=>a.Id==id));
            Check(Has("conscript") && Has("retinue") && Has("orders") && !Has("ordered"),
                "Council milestones persist before the fight without awarding a win");
            var classic = new Game();
            void Move(int from,int to) => classic.Play(classic.Legal.Single(m=>m.From==from && m.To==to));
            Move(13,21); Move(52,36); Move(14,30); Move(59,31);
            profile.Observe(classic,null,1);
            Check(!profile.Unlocked(goals.Single(a=>a.Id=="earlymate")), "Do not reward a loss in classic");
            profile.Observe(classic,null,-1);
            Check(profile.Unlocked(goals.Single(a=>a.Id=="earlymate")), "Winner gets the opening achievement");
            File.AppendAllLines(path, ["J FFFFFFFFFFFFFFFF 0 0 0 0 0 0 0"]);
            Check(!new ProfileProgress(dir.FullName).Available, "Invalid progress cannot silently overwrite a collection");
        }
        finally { dir.Delete(true); }
    }
}
