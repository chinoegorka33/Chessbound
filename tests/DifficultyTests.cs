using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace ClassicChess;

internal static class DifficultyTests
{
    private static void Check(bool success, string reason)
    {
        if (!success) throw new InvalidOperationException("Run difficulty: " + reason);
    }

    private static IEnumerable<Control> Controls(Control parent)
    {
        foreach (var control in parent.Controls)
        {
            yield return control;
            foreach (var child in Controls(control)) yield return child;
        }
    }

    private static void CheckRolls(GameSave storage)
    {
        var seen=new HashSet<RunMutator>();
        const RunMutator manual=RunMutator.WinTax|RunMutator.AllyPawn;
        var all=RunMutatorRule.Challenges.Aggregate(RunMutator.None,(mask,r)=>mask|r.Id);
        Check(RunMutatorRule.Draw(1,5,all,0).Length==0 && RunMutatorRule.Draw(1,5,all&~RunMutator.SecondDuck,0)
            .Single().Id==RunMutator.SecondDuck,"no duplicates in a depleted pool");
        for(int i=0;i<256;i++)
        {
            var draw=RunMutatorRule.Draw(i,5,0,0);
            Check(draw.Length==3 && draw.Distinct().Count()==3 && draw.All(r=>r.Challenge),"challenge column");
            foreach(var r in draw)seen.Add(r.Id);
            var mask=draw.Aggregate(RunMutator.None,(m,r)=>m|r.Id);
            Check(RunMutatorRule.Valid(mask,5),"duck dependency");
            Check(!draw.ToHashSet().SetEquals(RunMutatorRule.Draw(i,5,0,1)),"reroll updates challenges");
        }
        Check(seen.SetEquals(RunMutatorRule.Challenges.Select(r=>r.Id)),"all challenges reachable");
        int seed=Enumerable.Range(1,5000).First(s=>
            RunMutatorRule.Draw(s,5,manual,0).Any(r=>r.Id==RunMutator.OneLife) &&
            RunMutatorRule.Draw(s,5,manual,1).All(r=>r.Id!=RunMutator.OneLife) &&
            RunMutatorRule.Draw(s,5,manual,1).Any(r=>r.Id==RunMutator.Duck));
        var run=new RogueRun(seed,difficulty:5,boardSize:Position.BattleSize,draftRoute:true,
            usesProfileUnlocks:true,forgeRanks:0,upgrades:PermanentUpgrade.DraftRoll,graduatedDifficulty:true,mutators:manual);
        var draft=run.Draft;
        var saved=run.Mutators;
        Check(!run.RerollDraft(()=>false)&&run.Mutators==saved&&run.Draft==draft&&run.Lives==1&&run.RollsLeft==1,"rollback");
        bool Save(){storage.WriteRun(run);return !storage.Failed;}
        Check(run.RerollDraft(Save)&&run.Lives==3&&run.MaxHealth==3&&run.HasMutator(RunMutator.Duck)&&
            run.ChosenMutators==manual&&(run.MandatoryRules&manual)==0&&run.MutatorMultiplier==RunMutatorRule.Multiplier(manual),"one life and manual choices");
        var copy=storage.LoadRun();
        Check(copy!=null && copy.RollsLeft==0 && !copy.RerollDraft(()=>true) && copy.Mutators==run.Mutators &&
            copy.Draft.Pieces.SequenceEqual(run.Draft.Pieces) && copy.RolledChallenges.SequenceEqual(run.RolledChallenges),"both draws saved");
        var p=run.Game.Position;
        Check(Enumerable.Range(0,p.SquareCount).Count(i=>p.ObstacleAt(i)==Obstacle.Duck)==RunMutatorRule.Ducks(run.Mutators),"ducks on board");
        run.Game.Play(run.Game.Legal.First(m=>p.Apply(m).LegalMoves().Count!=0));
        Check(run.Game.DuckTurn==1 && run.Game.TryDuckAction(-1,-1) && Save() &&
            storage.LoadRun()?.Game.Moves.Count==1,"real duck action and replay");
    }

    private static void CheckCancel()
    {
        var folder=Directory.CreateTempSubdirectory("chessbound-reels-");
        try
        {
            string options=Path.Combine(folder.FullName,"options.txt");
            Check(new ViewOptions { DeveloperMode=true,Graphics=0 }.Save(options),"test settings");
            var file=new GameSave(Path.Combine(folder.FullName,"save.txt"));
            var slot=file.ForSlot(1);
            var original=new RogueRun(71,round:4);
            slot.WriteRun(original);
            using var window=new ChessWindow(file,options);
            window.Show();
            using var timer=new Timer { Interval=5 };
            int stage=0;
            long timeout=Environment.TickCount64+8000;
            timer.Tick+=delegate
            {
                if(Environment.TickCount64>timeout) throw new Exception("Draft flow timeout "+stage);
                if(Application.OpenForms.Last() is RogueSetupWindow setup)
                {
                    var buttons=Controls(setup).OfType<PixelButton>().ToArray();
                    var confirm=Controls(setup).OfType<CheckBox>().Single(b=>b.Text==Lang.Get("Заменить сохранение в этой ячейке"));
                    if(stage==0)
                    {
                        buttons.Single(b=>b.AccessibleName==RogueDifficulty.Name(5)).PerformClick();
                        buttons.Single(b=>b.AccessibleName==RogueDifficulty.AiName(RogueAi.Skilled)).PerformClick();
                        buttons.Single(b=>b.AccessibleName?.StartsWith("1 · ")==true).PerformClick();
                    }
                    else
                    {
                        Check(stage==2 && setup.SlotIndex==0 && setup.Difficulty==5 && setup.Opponent==RogueAi.Skilled &&
                            !confirm.Checked && slot.LoadRun()?.Id==original.Id,"cancel preserves setup and disk slot");
                    }
                    confirm.Checked=true;
                    stage++;
                    setup.AcceptButton.PerformClick();
                }
                else if(Application.OpenForms.Last() is ArmyReels reels)
                {
                    Check(slot.LoadRun()?.Id==original.Id,"original remains while rolling");
                    Controls(reels).OfType<PixelButton>().Single(b=>b.Text==Lang.Format("Сменить отряд · {0}",5)).PerformClick();
                    Check(slot.LoadRun()?.Id==original.Id,"reroll cannot overwrite a slot");
                    if(stage==1) {stage++;reels.CancelButton.PerformClick();}
                    else {stage++;reels.AcceptButton.PerformClick();}
                }
                else if(Application.OpenForms.Last() is CrownWindow contracts)
                {
                    Check(stage==4 && slot.LoadRun()?.PendingDecree==Decree.Contract,"contract after confirmation");
                    var options=Controls(contracts).OfType<PixelButton>().Where(b=>b.Text==RogueRun.L("Принять","Accept")).ToArray();
                    Check(options.Length==3,"three contract cards");
                    timer.Stop();
                    stage++;
                    options[0].PerformClick();
                }
            };
            timer.Start();
            typeof(ChessWindow).GetMethod("ChooseRogueSetup",System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).Invoke(window,null);
            Check(stage==5 && slot.LoadRun() is { PendingDecree:Decree.None,Difficulty:5,DraftRollsUsed:1,Opponent:RogueAi.Skilled } saved &&
                saved.Id!=original.Id && saved.RolledChallenges.Length==3,"confirmation saves the final run");
        }
        finally {folder.Delete(true);}
    }

    internal static void Run()
    {
        string path = Path.Combine(Path.GetTempPath(), "tier-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var storage = new GameSave(path);
            int[] prices = [5, 7, 10, 13, 15];
            for (int level = 1; level <= RogueDifficulty.MaxLevel; level++)
            {
                var slot = new SaveSlot(storage, null, null);
                slot.Start(true, difficulty:level);
                var run = slot.Run;
                Check(run.NewCourt && run.SharedChallenges && run.ChosenMutators == RunMutator.None &&
                    run.MutatorMultiplier == 1m, "no forced voluntary penalties");
                Check(run.RolledChallenges.Length == Math.Max(0,level-2) &&
                    run.RolledChallenges.Distinct().Count()==run.RolledChallenges.Length && run.Rivals.Count==0,
                    "one, two or three distinct challenges");
                Check(RogueDifficulty.Price(10, level, true) == prices[level - 1], "rounded shop price");
                var start = run.Game.InitialPosition;
                Check(Enumerable.Range(0,start.SquareCount).Count(i => start[i] < 0) ==
                    RogueDifficulty.StartingArmySize(level,-1), "no extra legacy troops");
                run.Game.WinForTesting();
                Check(run.RoundReward == (run.HasMutator(RunMutator.WinTax) ? 6 : 10), "rolled victory tax");
                Check(slot.Save() && storage.LoadRun() is { GraduatedDifficulty:true } loaded &&
                    loaded.RolledChallenges.SequenceEqual(run.RolledChallenges) && loaded.Mutators==run.Mutators && loaded.RoundReward == run.RoundReward,
                    "difficulty survives reload");

                var shop = new RogueRun(51, round:2, previousMoves:4, wins:1, coins:150,
                    lastOutcome:RoundOutcome.Win, difficulty:level, boardSize:Position.BattleSize,
                    usesProfileUnlocks:true, forgeRanks:0, draftRoute:true, inShop:true, shopVisits:1,
                    graduatedDifficulty:true);
                bool Save() { storage.WriteRun(shop); return !storage.Failed; }
                foreach (var offer in shop.Shop.Stock)
                {
                    int price = RogueDifficulty.Price(ShopTiers.BasePrice(offer.Item, offer.Rarity),level,true);
                    Check(offer.Price == price, "tiered shop price");
                    if (offer.RequiresChoice) Check(shop.ShopChoices(offer).All(c => c.Price == price), "choice prices");
                }
                var pin = shop.Shop.Stock[0];
                Check(shop.RefreshShop(Save, pin) && storage.LoadRun().Shop.Stock.Any(o=>o.Item==pin.Item &&
                    o.Price == pin.Price && o.Rarity == pin.Rarity), "pinned prices after refresh and reload");
            }
            var boss = new RogueRun(19,round:10,difficulty:4,boardSize:Position.BattleSize,draftRoute:true,
                mutators:RunMutator.WinTax | RunMutator.EnemyKnight, graduatedDifficulty:true);
            Check(boss.MutatorMultiplier == 1.61m && !boss.HasRival(Rival.Pretender) && !boss.HasRival(Rival.Toll) && Enumerable.Range(0,boss.Game.Position.SquareCount)
                .Count(i=>boss.Game.Position[i] == -(int)Kind.DecoyKing)==1, "boss decoy and voluntary tax");
            var oldRun=new RogueRun(25,difficulty:5,boardSize:Position.BattleSize,draftRoute:true,
                usesProfileUnlocks:true,forgeRanks:0,graduatedDifficulty:true,newCourt:false);
            storage.WriteRun(oldRun);
            Check(storage.LoadRun() is { NewCourt:false, GraduatedDifficulty:true } saved &&
                saved.Mutators==RogueDifficulty.RequiredRules(5) && saved.Rivals.Count==0,"legacy tiered save");
            var prior=new RogueRun(17,difficulty:5,boardSize:Position.BattleSize,draftRoute:true,
                usesProfileUnlocks:true,forgeRanks:0,graduatedDifficulty:true,sharedChallenges:false);
            storage.WriteRun(prior);
            Check(storage.LoadRun() is { SharedChallenges:false } legacy && legacy.Rivals.Count==3 &&
                legacy.Rivals.SequenceEqual(prior.Rivals), "saved legacy roulette");
            CheckRolls(storage);
            CheckCancel();
            var seen=new HashSet<Rival>();
            var conflict=RunMutator.EnemyKnight|RunMutator.WinTax|RunMutator.CostlyLoss|RunMutator.ShortClock;
            for(int i=0;i<256;i++)
            {
                foreach(var rule in RivalRule.Draw(i,5,0)) seen.Add(rule.Id);
                var draw=RivalRule.Draw(i,5,conflict);
                Check(draw.Distinct().Count()==3 && draw.All(r=>(r.Conflicts&conflict)==0),"conflict resolution");
            }
            Check(seen.Count==RivalRule.Pool.Length,"varied draw");
            var classic = new RogueRun(25,difficulty:5,boardSize:Position.BattleSize,draftRoute:true,
                usesProfileUnlocks:true,forgeRanks:0);
            storage.WriteRun(classic);
            Check(storage.LoadRun() is { GraduatedDifficulty:false, Mutators:RunMutator.None } &&
                RogueDifficulty.Price(10,5)==10, "older runs do not inherit new penalties");

            using var setup = new RogueSetupWindow(Array.Empty<SaveSlot>(),5,new Size(770,590));
            setup.Show();
            var buttons = Controls(setup).OfType<PixelButton>().ToArray();
            var checks = Controls(setup).OfType<CheckBox>().ToDictionary(c=>c.Text);
            void Select(int level) => buttons.Single(b => b.AccessibleName == RogueDifficulty.Name(level)).PerformClick();
            var levy = checks[Lang.Get("Военный сбор")];
            var costly = checks[Lang.Get("Дорогие потери")];
            Select(3);
            Check(!costly.Checked && costly.Enabled && !levy.Checked && levy.Enabled, "unlocked challenges");
            levy.Checked = true;
            Select(5);
            Check(levy.Checked && levy.Enabled && setup.Mutators == RunMutator.WinTax, "voluntary penalty");
            Select(3);
            Check(levy.Enabled && levy.Checked && setup.Mutators == RunMutator.WinTax, "restored voluntary selection");
            Select(1);
            Check(!costly.Checked && setup.Mutators == RunMutator.None, "lower tier disables optional rules");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}

