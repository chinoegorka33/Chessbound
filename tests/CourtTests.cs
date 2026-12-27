using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace ClassicChess;

internal static class CourtTests
{
    private static void Check(bool success,string what)
    {
        if(!success) throw new InvalidOperationException("Court: "+what);
    }

    private static bool Accept()=>true;

    internal static void Run()
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt");
        try
        {
            var storage=new GameSave(path);
            var gear=new RogueEquipment { ShopRefreshes=1 };
            gear.PinnedOffers.Add(ShopItem.Command,ShopRarity.Rare);
            gear.PinnedOffers.Add(ShopItem.RuneCircle,ShopRarity.Rare);
            var run=new RogueRun(84, round:2, previousMoves:4, wins:1, lastOutcome:RoundOutcome.Win,
                coins:300, difficulty:3, draftRoute:true, graduatedDifficulty:true, boardSize:Position.BattleSize,
                inShop:true,shopVisits:1,usesProfileUnlocks:true,forgeRanks:0,equipment:gear,
                hero:HeroPath.Defense,heroLevel:3,upgrades:PermanentUpgrade.Heroism|PermanentUpgrade.Resonance);
            void Reload()
            {
                storage.WriteRun(run);
                var copy=storage.LoadRun();
                Check(copy!=null && copy.Purchased==run.Purchased && copy.RolledChallenges.SequenceEqual(run.RolledChallenges) &&
                    copy.Gambits.SequenceEqual(run.Gambits) && copy.UsedDice.SequenceEqual(run.UsedDice) &&
                    copy.MoveLimit==run.MoveLimit && copy.RoundPoints==run.RoundPoints,"replay");
                run=copy;
            }
            foreach(var item in new[]{ShopItem.Command,ShopItem.RuneCircle})
                Check(run.Buy(run.Shop.Stock.Single(o=>o.Item==item),Accept),"buy "+item);
            Check(run.RefreshShop(Accept),"refresh");
            Reload();
            Check(run.LeaveShop(Accept) && run.ReadMarket("market 1 18.3,20.0 27,26,28"),"loadout");
            int moves=run.MoveLimit;
            Check(!run.CanRoll(28) && run.Roll(27,Accept) && run.MoveLimit==moves,"before power");
            Check(Enumerable.Range(0,run.Game.Position.SquareCount).Any(run.Game.ActivateHero) &&
                run.MoveLimit==moves+3,"spark and gambit");
            Reload();
            void Step()
            {
                run.Game.Play(run.Game.Legal.First(m=>run.Game.Position.Apply(m).LegalMoves().Count>0));
                if(run.Game.DuckTurn!=0) Check(run.Game.TryDuckAction(-1,-1),"duck action");
            }
            Step(); Step();
            Check(run.Roll(26,Accept),"second die");
            Reload();
            run.Game.WinForTesting();
            decimal Bonus(string name)=>run.RoundScores().Where(x=>x.ShopLabel==Lang.Get(name)).Sum(x=>x.Points);
            Check(Bonus("Королевский приказ")==200 && Bonus("Рунный круг")==190 &&
                Bonus("Искра")==180 && Bonus("След короля")==90 && Bonus("Костяной ключ")==75 &&
                Bonus("Резонанс")==75,"stack once per battle");
            Check(run.RoundReward==(run.HasMutator(RunMutator.WinTax)?16:20),"coin stack");
            run.Advance();
            Check(run.Gambits[18]==2 && run.Gambits[20]==0 && !run.GambitReady(20) &&
                run.Bag.Single()==28 && Bonus("Резонанс")==0,"expiration");
            Reload();
            var attack = new RogueRun(84, difficulty:5, draftRoute:true, graduatedDifficulty:true,
                boardSize:Position.BattleSize,hero:HeroPath.Attack,heroLevel:3,upgrades:PermanentUpgrade.Heroism);
            Check(attack.ReadMarket("market 1 - 27") && attack.MayRoll &&
                !attack.Game.Legal.Any(m=>m.Special==Special.HeroAttack) &&
                !attack.Roll(27,Accept) && attack.Bag.Single()==27,"keep spark until a valid strike");
            foreach(bool expanded in new[]{false,true})
            {
                var picks=new RogueStrategy[3];
                for(int stage=0;stage<3;stage++)
                    picks[stage]=RogueStrategy.Draft(193,stage,picks,expanded:expanded)[0];
                var selected="2:"+string.Join(",",picks.Select(card=>card.Id));
                Check(RogueRun.ReadStrategies(selected,193,31,out _,out var cards,draftRoute:true,expanded:expanded) &&
                    cards.SequenceEqual(picks) && (expanded ? picks[0].Id==40 : picks.All(c=>c.Id<=36)),
                    "replay on the right strategy table");
            }
            var vault=new RogueRun(45,round:26,coins:900,boardSize:Position.BattleSize,difficulty:5,
                draftRoute:true,graduatedDifficulty:true,upgrades:PermanentUpgrade.Savings);
            vault.Game.WinForTesting();
            Check(vault.SavingsIncome==8,"savings ceiling");
        }
        finally { if(File.Exists(path)) File.Delete(path); }
    }

    internal static void Preview()
    {
        foreach(string language in Lang.Codes)
        foreach(bool small in new[]{true,false})
        {
            Lang.Select(language);
            string prefix=(language==Lang.Default?"":language+"-")+(small?"small-":"");
            Size size=small ? new(770,490) : new(1120,700);
            void Capture(Control view,string name)
            {
                using var frame=new Bitmap(view.Width,view.Height);
                using(var g=Graphics.FromImage(frame)) view.Render(g);
                using var file=frame.Pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png,95);
                File.WriteAllBytes(prefix+name+".png",file.ToArray());
            }
            using var setup=new RogueSetupWindow(Array.Empty<SaveSlot>(),5,size);
            setup.Show();
            static System.Collections.Generic.IEnumerable<Control> Children(Control c) =>
                c.Controls.Cast<Control>().SelectMany(child=>Children(child).Prepend(child));
            Children(setup).OfType<PixelButton>().Single(b=>b.AccessibleName==RogueDifficulty.Name(5)).PerformClick();
            Capture(setup,"court-start");
            foreach(int level in new[]{3,4,5})
            {
                var run=new RogueRun(84,difficulty:level,boardSize:Position.BattleSize,draftRoute:true,
                    graduatedDifficulty:true,upgrades:PermanentUpgrade.DraftRoll);
                using var reels=new ArmyReels(run,size,true,Accept);
                reels.Show();
                reels.Step(2340);
                if(level==5) Capture(reels,"court-spinning");
                reels.Step(4000);
                Check(run.RolledChallenges.Length==level-2 && run.RolledChallenges.All(rule=>reels.AccessibleDescription.Contains(rule.Name)),"rival descriptions");
                Capture(reels,"court-"+level);
                var previous=run.MandatoryRules;
                Children(reels).OfType<PixelButton>().Single(b=>b.Text==Lang.Format("Сменить отряд · {0}",1)).PerformClick();
                Check(run.MandatoryRules!=previous && reels.AcceptButton.Text==Lang.Get("Пропустить"),"reroll started");
                reels.Step(2120);
                Check(reels.AcceptButton.Text==Lang.Get("Пропустить") && string.IsNullOrEmpty(reels.AccessibleDescription),
                    "opponent still rolling after the squad stops");
                if(level==5) Capture(reels,"court-rerolling");
                reels.AcceptButton.PerformClick();
                Check(run.RolledChallenges.All(r=>reels.AccessibleDescription.Contains(r.Name)),"skip reveals new rules");
                if(level==5) Capture(reels,"court-rerolled");
                using var still=new ArmyReels(run,size,false,Accept);
                still.Show();
                Check(still.AccessibleDescription==reels.AccessibleDescription,"instant reveal");
            }
        }
        Lang.Select(Lang.Default);
    }
}
