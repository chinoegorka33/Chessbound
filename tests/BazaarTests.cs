using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace ClassicChess;

internal static class BazaarTests
{
    private static void Check(bool success, string reason)
    {
        if (!success) throw new InvalidOperationException("Bazaar: "+reason);
    }

    private static RogueRun Visit(bool shop=true, int seed=84) =>
        new RogueRun(seed, round:2, previousMoves:4, wins:1, coins:300,
            lastOutcome:RoundOutcome.Win, difficulty:3, boardSize:Position.BattleSize,
            usesProfileUnlocks:true, forgeRanks:0, draftRoute:true, inShop:shop,
            shopVisits:1, graduatedDifficulty:true);

    private static void Promotions()
    {
        foreach (int side in new[]{1,-1})
        foreach (int id in new[]{0,1,2})
        {
            int from=side==1 ? 48 : 8, to=from+8*side+(id==1 ? 1:0);
            var b=new int[64];
            b[4]=6; b[63]=-6; b[from]=side;
            var forms=new Temper[64];
            if (id!=0) forms[from]=new Temper(id,Key:42);
            var p=new Position(b,side,Castling.None,-1,0,forms:forms);
            if(id==0) Check(p.LegalMoves().Count(m=>m.From==from)==4,"classic promotion");
            p=p.Field(new(true));
            var choices=p.LegalMoves().Where(m=>m.From==from && m.To==to).ToArray();
            Check(choices.Select(m=>(int)m.Promotion).Order().SequenceEqual(new[]{2,3,4}),"three promotion options "+id);
            foreach (var m in choices)
            {
                var next=p.Apply(m);
                Check(next[to]==side*(int)m.Promotion && next.Form(from)==null,"promotion applied");
                Check(id==0 ? next.Form(to)==null :
                    next.Form(to)==new Temper(2*(int)m.Promotion+(id==1?-1:0)), "temporary form only");
            }
            if (id==2)
            {
                b[to+1]=-2*side;
                p=new Position(b,side,Castling.None,-1,0,forms:forms,rules:new(true));
                var hit=p.LegalMoves().Single(m=>m.From==from && m.To==to+1);
                Check(hit.Promotion==Kind.None && p.Apply(hit).Form(from)?.Id==2,"returning Reaper");
            }
        }
    }

    private static void ShopBalance()
    {
        for (int level=1;level<=5;level++)
        {
            var shop=new RogueRun(84, round:2, coins:300, difficulty:level, draftRoute:true,
                inShop:true, boardSize:Position.BattleSize, graduatedDifficulty:true);
            foreach (var (id,reward) in new[]{ (16,10), (21,6) })
                Check(shop.WarePrice(Bazaar.Dice[id-1],true,1)<reward,"profitable money die on level "+level);
            foreach (var w in Bazaar.Gambits)
            {
                int one=shop.WarePrice(w,false,1), three=shop.WarePrice(w,false,3), all=shop.WarePrice(w,false,0);
                Check(one<three && three<one*3 && three<all && all<three*3,"duration discounts");
            }
        }

        var plain=Visit();
        var special=new RogueRun(84, round:2, coins:300, difficulty:3, draftRoute:true, inShop:true,
            boardSize:Position.BattleSize, upgrades:PermanentUpgrade.Forge|PermanentUpgrade.ArmyLimit|PermanentUpgrade.Heroism, hero:HeroPath.Defense, heroLevel:1,
            mutators:RunMutator.Stones|RunMutator.Fog, graduatedDifficulty:true);
        var dice=new System.Collections.Generic.HashSet<int>();
        var gambits=new System.Collections.Generic.HashSet<int>();
        for (int i=0;i<96;i++)
        {
            Check(plain.Shelf(true).All(w=>w.Id is not (7 or 9 or 23)) &&
                plain.Shelf(false).All(w=>w.Id is not (6 or 16)), "impossible stock");
            foreach (var run in new[]{plain,special})
                Check(run.Shelf(true).Distinct().Count()==6 && run.Shelf(false).Distinct().Count()==4,"full shelves");
            dice.UnionWith(special.Shelf(true).Select(w=>w.Id));
            gambits.UnionWith(special.Shelf(false).Select(w=>w.Id));
            Check(plain.RefreshShop(()=>true) && special.RefreshShop(()=>true),"refresh for coverage");
        }
        Check(dice.Count==28 && gambits.Count==20,"conditional items still available with prerequisites");

        RogueRun Fixture(int seed,ShopItem item,ShopRarity rarity,string roster)
        {
            var gear=new RogueEquipment();
            gear.PinnedOffers.Add(item,rarity);
            return new RogueRun(seed, round:2, coins:300, difficulty:5, draftRoute:true, inShop:true,
                boardSize:Position.BattleSize, equipment:gear, graduatedDifficulty:true,
                councilData:"0:10:0:0:"+roster+":0");
        }
        var hire=Fixture(41,ShopItem.Recruit,ShopRarity.Uncommon,"1124");
        var stock=hire.Shelf(false);
        Check(!hire.GambitReady(1) && hire.Buy(hire.Shop.Stock.Single(o=>o.Item==ShopItem.Recruit),()=>true,(int)Kind.Knight)
            && hire.GambitReady(1) && hire.Shelf(false).SequenceEqual(stock) && hire.LeaveShop(()=>true)
            && hire.GambitReady(1),"the second knight activates the gambit in the shop preview and in battle");

        bool TestedCapture(ShopRarity rarity, int bounty)
        {
            for (int seed=1;seed<=64;seed++)
            {
                var run=Fixture(seed,ShopItem.Bounty,rarity,"1234");
                var hit=run.Game.Legal.Where(m=>run.Game.Position[m.From] is 2 or 3 && run.Game.Position.IsCapture(m)).ToArray();
                if (hit.Length==0) continue;
                var offer=run.Shop.Stock.Single(o=>o.Item==ShopItem.Bounty);
                Check(run.Buy(offer,()=>true,hit[0].From) && run.LeaveShop(()=>true) &&
                    run.ReadMarket("market 1 5.1,14.1 16") && run.Roll(16,()=>true),"capture loadout");
                int limit=run.MoveLimit;
                run.Game.Play(hit[0]);
                decimal Bonus(string name) => run.RoundScores().Where(x=>x.ShopLabel==Lang.Get(name)).Sum(x=>x.Points);
                Check(run.MoveLimit==limit+1 && Bonus("Награда за взятие")==bounty && Bonus("Косой дождь")==80,
                    "first bounty hit and bishop/knight synergy");
                run.Game.WinForTesting();
                Check(run.RoundReward==(run.HasMutator(RunMutator.WinTax)?6:10)+3+10 && Bonus("Пустой трон")==100,"victory tax, throne and single ransom");
                return true;
            }
            return false;
        }
        Check(TestedCapture(ShopRarity.Common,50) && TestedCapture(ShopRarity.Rare,75),"live capture fixtures");

        var stake=Fixture(12,ShopItem.DoubleStake,ShopRarity.Legendary,"1124");
        Check(stake.Buy(stake.Shop.Stock.Single(o=>o.Item==ShopItem.DoubleStake),()=>true) && stake.LeaveShop(()=>true) &&
            stake.ReadMarket("market 1 15.1 10,14") && stake.Roll(10,()=>true),"stake with dice");
        for (int i=0;i<2;i++)
        {
            stake.Game.Play(stake.Game.Legal.First());
            if(stake.Game.DuckTurn!=0) Check(stake.Game.TryDuckAction(-1,-1),"stake duck");
        }
        Check(stake.Roll(14,()=>true) && stake.RoundScores().Any(x=>x.ShopLabel==Lang.Get("Чёт и нечёт")),"earned dice synergy");
        stake.Game.Resign(1);
        Check(stake.RoundScores().All(x=>x.Points<=0),"legendary loss also forfeits market points");
    }

    internal static void Run()
    {
        Promotions();
        ShopBalance();
        var folder=Directory.CreateTempSubdirectory("chessbound-market-");
        try
        {
            string path=Path.Combine(folder.FullName,"save.txt");
            var storage=new GameSave(path);
            var run=Visit();
            bool Save() {storage.WriteRun(run); return !storage.Failed;}
            void Load()
            {
                Check(Save(),"write");
                var copy=storage.LoadRun();
                Check(copy!=null && copy.MarketData==run.MarketData && copy.UsedDice.SequenceEqual(run.UsedDice)
                    && copy.Game.Position.RepetitionKey(copy.Game.Legal)==run.Game.Position.RepetitionKey(run.Game.Legal)
                    && copy.Coins==run.Coins && copy.MoveLimit==run.MoveLimit && copy.RoundPoints==run.RoundPoints,"replay");
                run=copy;
            }
            foreach (var list in new[]{Bazaar.Dice,Bazaar.Gambits})
                Check(list.Select(w=>w.Id).SequenceEqual(Enumerable.Range(1,list.Length)) &&
                    list.Select(w=>w.Title).Distinct().Count()==list.Length,"catalog identity");
            var stock=run.Shelf(false);
            var dice=run.Shelf(true);
            Check(stock.Length==4 && dice.Length==6 && stock.Distinct().Count()==4 && dice.Distinct().Count()==6,"stock");
            Check(!run.Purchase(stock[0],false,1,()=>false) && run.Coins==300 && run.Gambits.Count==0,"purchase rollback");
            for (int i=0;i<3;i++)
            {
                var item=stock[i];
                int term=new[]{1,3,0}[i];
                Check(run.WarePrice(item,false,1)<run.WarePrice(item,false,3) &&
                    run.WarePrice(item,false,3)<run.WarePrice(item,false,0),"prices");
                Check(run.Purchase(item,false,term,Save) && !run.CanPurchase(item,false,3),"buy once");
            }
            foreach (var die in dice) Check(run.Purchase(die,true,1,Save),"buy die");
            Check(!run.CanPurchase(dice[0],true,1),"capacity");
            Load();
            Check(run.Shelf(false).SequenceEqual(stock) && run.Shelf(true).SequenceEqual(dice),"stable stock");
            Check(!run.DiscardDie(dice[0].Id,()=>false) && run.Bag[0]==dice[0].Id &&
                run.DiscardDie(dice[0].Id,Save) && run.Bag.Count==5 && run.Purchase(dice[0],true,1,Save),"discard");
            Check(run.LeaveShop(Save),"checkout");
            Load();
            run.Game.WinForTesting();
            run.Advance();
            Check(!run.Gambits.ContainsKey(stock[0].Id) && run.Gambits[stock[1].Id]==2 &&
                run.Gambits[stock[2].Id]==0 && run.Bag.Count==6,"durations");
            Load();
            for(int i=0;i<2;i++) {run.Game.WinForTesting(); run.Advance(); Load();}
            Check(run.Gambits.Count==1 && run.Gambits[stock[2].Id]==0,"third round expires, permanent survives");
            run=Visit(false);
            Check(run.ReadMarket("market 1 15.0 1,2,10,21") && run.MayRoll,"pouch");
            Check(!run.Roll(1,()=>false) && !run.Game.Position.QuietStep && run.Bag[0]==1 && run.MayRoll,"roll rollback");
            Check(run.Roll(1,Save) && !run.Roll(10,Save),"first use");
            Load();
            Check(run.Game.Position.QuietStep && run.Game.Legal.All(m=>!run.Game.Position.IsCapture(m) &&
                !run.Game.Position.Apply(m).InCheck(-1)),"free move rules");
            run.Game.Play(run.Game.Legal.First());
            Load();
            Check(run.Played==0 && !run.MayRoll && run.Game.Position.Side==1 && !run.Game.Position.QuietStep,"free move");
            void Step()
            {
                run.Game.Play(run.Game.Legal.First(m=>run.Game.Position.Apply(m).LegalMoves().Count!=0));
                if(run.Game.DuckTurn!=0) Check(run.Game.TryDuckAction(-1,-1),"pouch duck");
            }
            Step(); Check(!run.MayRoll,"black turn"); Step();
            int moves=run.MoveLimit;
            Check(run.Roll(2,Save) && run.MoveLimit==moves+3,"second die synergy");
            Step();
            Check(run.Game.Legal.All(m=>!run.Game.Position.IsCapture(m)),"no captures");
            Load();
            Step();
            Check(run.Game.Position.Rules.Edict==0 && run.Roll(10,Save) && run.MoveLimit==moves+5,"one reply expiry");
            Step(); Step();
            Check(!run.Roll(21,Save),"three per battle");
            Load();
            run.Game.WinForTesting();
            run.Advance();
            Check(run.UsedDice.Count==0 && run.Bag.SequenceEqual(new[]{21}),"unused item carried over");
            Load();
            Check(!Visit(false).ReadMarket("market 1 - 1,1") && !Visit(false).ReadMarket("market 1 3.4 -") &&
                !Visit(false).ReadMarket("market 1 - 1,2,3,4,5,6,7"),"invalid inventories");
            run=Visit(false);
            Check(run.ReadMarket("market 1 - 3"),"target test");
            var targets=run.DieTargets(3).ToArray();
            if (targets.Length==0)
            {
                for (int seed=1;seed<30 && targets.Length==0;seed++)
                {
                    run=Visit(false,seed);
                    run.ReadMarket("market 1 - 3");
                    targets=run.DieTargets(3).ToArray();
                }
            }
            Check(targets.Length>0 && !run.Roll(3,Save,run.Game.Position.KingSquare(-1)),"invalid target");
            int picked=targets.Last();
            Check(run.Roll(3,Save,picked) && run.Game.Position[picked]==0 && run.Game.WhitePoints==0,"chosen pawn");
            Load();
            Check(run.Game.Position[picked]==0 && run.UsedDice.Single().Target==picked,"target persisted");
            int[] field=new int[64];
            field[0]=6; field[63]=-6; field[55]=4; field[6]=4;
            var forced=new Position(field,-1,Castling.None,-1,0,rules:new(true,2));
            Check(forced.LegalMoves().Single().To==55,"edict cannot manufacture mate");
            // Play a pawn through a live encounter, reload, then rebuild the roster.
            bool promoted=false;
            for (int seed=1;seed<=25 && !promoted;seed++)
            {
                run=Visit(false,seed);
                Check(run.ReadMarket("market 1 7.0 -"),"promotion gambit");
                int budget=run.MoveLimit;
                int load=run.DeploymentCost;
                int pawns=Enumerable.Range(0,run.Game.Position.SquareCount).Count(i=>run.Game.Position[i]==1);
                for (int i=0;i<20 && run.Outcome==RoundOutcome.None;i++)
                {
                    var p=run.Game.Position;
                    var plans=p.Side==1 ? run.Game.Legal.Where(m=>p[m.From]==1)
                        .OrderByDescending(m=>m.To/p.Size).ThenByDescending(m=>(int)m.Promotion) :
                        run.Game.Legal.Where(m=>!p.IsCapture(m) && !p.Apply(m).InCheck(1)).OrderBy(m=>m.From);
                    if (!plans.Any()) break;
                    Move m=plans.First();
                    run.Game.Play(m);
                    if(run.Game.DuckTurn!=0) Check(run.Game.TryDuckAction(-1,-1),"promotion duck");
                    if (p.Side<0 || m.Promotion==Kind.None) continue;
                    promoted=true;
                    Check(run.MoveLimit==budget+4 && run.GambitReady(7) && run.DeploymentCost==load,"temporary promotion budget");
                    Load();
                    Check(run.Game.Position[m.To]==(int)Kind.Rook && run.DeploymentCost==load,"promoted state restored");
                    if (!run.Game.Finished) run.Game.WinForTesting();
                    run.Advance();
                    Load();
                    Check(!run.GambitReady(7) && run.DeploymentCost==load &&
                        Enumerable.Range(0,run.Game.Position.SquareCount).Count(k=>run.Game.Position[k]==1)==pawns,"original army restored");
                    break;
                }
            }
            Check(promoted,"live promotion");
            run=Visit(false);
            run.Game.Play(run.Game.Legal.First());
            Check(Save(),"old save fixture");
            var lines=File.ReadAllLines(path);
            lines[0]=lines[0].Replace("+bazaar","");
            File.WriteAllLines(path,lines.Where(l=>!l.StartsWith("market ")));
            run=storage.LoadRun();
            Check(run is {FieldPromotion:false} && run.Game.Moves.Count==1,"pre-market replay");
            run.Game.WinForTesting();
            run.Advance();
            Check(run.FieldPromotion,"upgraded on next battle");
            var baseRun=Visit(false);
            baseRun.Game.WinForTesting();
            run=Visit(false);
            Check(run.ReadMarket("market 1 10.1 21") && run.Roll(21,Save),"win bonuses");
            run.Game.WinForTesting();
            Check(run.RoundReward==baseRun.RoundReward+10 &&
                run.RoundPoints==baseRun.RoundPoints+12*run.Remaining,"coin and score payout");
            Load();
            foreach (var die in Bazaar.Dice)
            {
                run=Visit(false);
                Check(run.ReadMarket("market 1 - "+die.Id),"load single die");
                bool can=run.CanRoll(die.Id);
                Check(run.Roll(die.Id,Save)==can && run.Bag.Count==(can?0:1),"conditional use "+die.Id);
                Load();
            }
        }
        finally {folder.Delete(true);}
    }

    internal static void Preview()
    {
        foreach (string language in Lang.Codes)
        foreach (bool small in new[]{false,true})
        {
            Lang.Select(language);
            string prefix=(language==Lang.Default ? "" : language+"-")+(small ? "small-":"");
            Size size=small ? new(770,490) : new(1280,720);
            void Capture(Control view,string name)
            {
                using var frame=new Bitmap(view.Width,view.Height);
                using (var g=Graphics.FromImage(frame)) view.Render(g);
                using var file=frame.Pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png,95);
                File.WriteAllBytes(prefix+name+".png",file.ToArray());
            }
            using var reference=new ShopReferencePanel(new Rectangle(Point.Empty,size));
            var controls=reference.Controls.OfType<Panel>().SelectMany(x=>x.Controls);
            var filter=controls.OfType<ComboBox>().Single();
            var items=controls.OfType<ListBox>().Single();
            foreach(int section in new[]{1,2,0})
            {
                filter.SelectedIndex=section;
                Check(items.Items.Count==new[]{14,20,28}[section],"shop reference");
                items.SelectedIndex=items.Items.Count-1;
                Capture(reference,"catalog-"+section);
            }
            var run=Visit();
            using var shop=new RogueShopView {Size=size,Visible=true};
            shop.SetMotion(false);
            shop.ShowRun(run);
            foreach(var button in shop.Controls.OfType<PixelButton>()) button.Deal(-1);
            Capture(shop,"arcana");
            if (!small)
            {
                using var showcase=new Bitmap(1200,365);
                using (var g=Graphics.FromImage(showcase))
                {
                    g.Clear(BattleArt.Night);
                    foreach (ShopRarity tier in Enum.GetValues<ShopRarity>())
                    {
                        var rect=new Rectangle(15+240*(int)tier,20,210,274);
                        var offer=ShopCatalog.ReferenceOffer(ShopItem.Crest,tier);
                        Royal.Arc(g,rect,offer.Item,offer.Name,(int)tier,rarity:tier);
                        BattleArt.Title(g,ShopCatalog.RarityName(tier),new(rect.X,302,210,42),18,ShopCardArt.Accent(tier));
                    }
                }
                using var png=showcase.Pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png,95);
                File.WriteAllBytes(prefix+"rarity.png",png.ToArray());
            }
            using var window=new BazaarWindow(run,size,0,()=>true,()=>run.RefreshShop(()=>true));
            window.Show();
            void Click(string name)
            {
                var b=window.Controls.OfType<PixelButton>().Single(b=>b.Visible && b.Text==name);
                var p=b.PointToScreen(new(b.Width/2,b.Height/2));
                Check(b.Enabled && window.Hit(p)==b,"unreachable "+name);
                Application.PointerInput(window,p,MouseButtons.Left,false,0);
                Application.PointerInput(window,p,MouseButtons.None,true,0);
                Application.PointerInput(window,new(-1,-1),MouseButtons.None,false,0);
            }
            Capture(window,"gambits");
            Click(Bazaar.Duration(0));
            Click(Lang.Format("Купить за {0}",run.WarePrice(run.Shelf(false)[0],false,0)));
            Click(Lang.Get("Кубики"));
            Capture(window,"dice");
            Click(Lang.Format("Купить за {0}",run.WarePrice(run.Shelf(true)[0],true,1)));
            Click(Lang.Get("Сумка"));
            Check(run.Bag.Count==1 && run.Gambits.Count==1,"shop UI");
            window.Close();
            var round=Visit(false);
            round.ReadMarket("market 1 3.0,12.1,14.3 1,3,7,10,15,23");
            using var bag=new BazaarWindow(round,size,2,()=>true,()=>{});
            bag.Show();
            Capture(bag,"pouch");
            bag.Controls.OfType<PixelButton>().Single(b=>b.Text==Lang.Get("Использовать")).PerformClick();
            Check(round.UsedDice.Single().Id==1,"use from bag");
        }
        Lang.Select(Lang.Default);
    }
}
