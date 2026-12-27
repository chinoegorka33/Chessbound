using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using SkiaSharp;

namespace ClassicChess;

internal static class ProgressPreview
{
    internal static void Run()
    {
        foreach (string language in Lang.Codes)
            foreach (bool compact in new[] { false, true })
            {
                Lang.Select(language);
                var temp = Directory.CreateTempSubdirectory("chessbound-ui-");
                try { Preview(temp.FullName, compact); }
                finally { temp.Delete(true); }
            }
        Lang.Select(Lang.Default);
    }

    private static IEnumerable<Control> Children(Control c)
    {
        foreach (var child in c.Controls.Where(item => item.Visible))
        {
            yield return child;
            foreach (var nested in Children(child)) yield return nested;
        }
    }

    private static void Click(Form window, Control target)
    {
        var p = target.PointToScreen(new(target.Width / 2, target.Height / 2));
        if (!target.Enabled || window.Hit(p) != target) throw new Exception("Unavailable: " + target.Text);
        Application.PointerInput(window, p, MouseButtons.Left, false, 0);
        Application.PointerInput(window, p, MouseButtons.None, true, 0);
        Application.PointerInput(window, new(-1, -1), MouseButtons.None, false, 0);
    }

    private static void ClickText(Form window, string text)
    {
        var button = Children(window).OfType<PixelButton>().First(b => b.Text == Lang.Get(text));
        Click(window, button);
    }

    private static void Preview(string folder, bool compact)
    {
        var prefix = (Lang.Code == Lang.Default ? "" : Lang.Code + "-") + (compact ? "small-" : "");
        Size Dialog(int w, int h) => compact ? new(700, 470) : new(w, h);
        void Capture(Control window, string name)
        {
            foreach (var c in Children(window).OfType<Button>())
            {
                var area = c.Parent.ClientRectangle;
                if (c.Parent is Panel { AutoScroll: true } panel)
                    area = new(panel.AutoScrollPosition, panel.AutoScrollMinSize);
                if (!area.Contains(c.Bounds)) throw new Exception(name + " overflow: " + c.Text);
            }
            using var frame = new Bitmap(window.Width, window.Height);
            using (var g = Graphics.FromImage(frame)) window.Render(g);
            using var file = frame.Pixels.Encode(SKEncodedImageFormat.Png, 95);
            File.WriteAllBytes(prefix + name + ".png", file.ToArray());
        }
        void Confirm(Form parent, string button, string name, bool accept)
        {
            using var timer = new Timer { Interval = 15 };
            timer.Tick += delegate
            {
                timer.Stop();
                var dialog = Application.OpenForms.OfType<ActionConfirmationWindow>().Last();
                Capture(dialog, name);
                if (accept) Click(dialog, dialog.Controls.OfType<Button>().Single(b => b.DialogResult == DialogResult.Yes));
                else dialog.Dispatch(Keys.Enter, false);
            };
            timer.Start();
            ClickText(parent, button);
            if (timer.Enabled) throw new Exception("Missing confirmation");
        }
        var profiles = new PlayerProfiles(folder);
        var first = profiles.Active;
        first.AddTime(66802300);
        profiles.Create(Lang.Code == Lang.Default ? "Странствующий рыцарь" : "Wandering Knight");
        using (var cards = new ProfileWindow(profiles, Dialog(1260, 734)))
        {
            cards.Show();
            Capture(cards, "profiles");
            Confirm(cards, "Удалить", "delete", false);
            if (profiles.Entries.Count() != 2) throw new Exception("Profile cancelled");
            ClickText(cards, "Выбрать профиль");
            if (profiles.Active != first) throw new Exception("Wrong profile selected");
        }
        using (var create = new ProfileWindow.ProfileNameWindow(profiles))
        {
            create.Show();
            var name = create.Controls.OfType<TextBox>().Single();
            name.Input(first.Name);
            create.Dispatch(Keys.Enter, false);
            if (create.DialogResult != DialogResult.None) throw new Exception("Duplicate profile");
            Capture(create, "duplicate");
            name.Clear();
            name.Select(0, 0);
            name.Input(Lang.Code == Lang.Default ? "Королевский гамбит" : "King's Gambit");
            Capture(create, "create");
            create.Dispatch(Keys.Enter, false);
            if (create.DialogResult != DialogResult.OK) throw new Exception("Profile name");
        }
        using (var cards = new ProfileWindow(profiles, Dialog(1260, 734)))
        {
            cards.Show();
            Confirm(cards, "Удалить", "delete", true);
            if (profiles.Entries.Count() != 1 || profiles.Active == first) throw new Exception("Profile deletion");
            Capture(cards, "one-profile");
        }
        var path = Path.Combine(folder, "progress.txt");
        File.WriteAllLines(path, ["chess-progress:4", "70 0 0 0 0 4 " + Guid.NewGuid().ToString("N"), "A capture", "A five", "A marshal"]);
        var progress = new ProfileProgress(folder);
        var size = Dialog(1580, 922);
        using (var shop = new CheckersWindow(progress, size: size))
        {
            shop.Show();
            ClickText(shop, Lang.Format("Купить за {0}", 1));
            if (!progress.Has(PermanentUpgrade.Capture) || progress.Checkers != 69) throw new Exception("Upgrade purchase");
            ClickText(shop, Progression.Levels[1][0].Name);
            Capture(shop, "upgrades");
            var map = Children(shop).OfType<Panel>().Single(c => c.AutoScroll);
            foreach (var n in Progression.Levels.SelectMany(row => row))
            {
                var tile = map.Controls.OfType<Button>().Single(c => c.Text == n.Name);
                map.ScrollControlIntoView(tile);
                Click(shop, tile);
            }
            map.AutoScrollPosition = new(0, map.AutoScrollMinSize.Height);
            Capture(shop, "upgrades-lower");
            ClickText(shop, "Закалочная");
            if (progress.Has(PermanentUpgrade.Forge)) throw new Exception("Free forge unlock");
            Capture(shop, "prerequisite");
            int expected = 69;
            foreach (var n in Progression.Levels.SelectMany(row => row).Skip(1).TakeWhile(n => n.Id != PermanentUpgrade.Heroism))
            {
                ClickText(shop, "К доступному узлу");
                ClickText(shop, Lang.Format("Купить за {0}", n.Price));
                expected -= n.Price;
                if (!progress.Has(n.Id) || progress.Checkers != expected) throw new Exception("Wrong prerequisite: " + n.Name);
                ClickText(shop, "Героизм");
            }
            Capture(shop, "heroism-unlock");
            ClickText(shop, Lang.Format("Купить за {0}", 3));
            expected -= 3;
            if (!progress.Has(PermanentUpgrade.Heroism) || progress.Checkers != expected) throw new Exception("Heroism unlock");
            ClickText(shop, "Перейти в раздел");
            ClickText(shop, Lang.Format("Выбрать за {0}", Heroism.Price(1)));
            if (progress.HeroLevel != 1) throw new Exception("Hero purchase");
            Capture(shop, "defense");
            ClickText(shop, Heroism.Name(HeroPath.Attack));
            Capture(shop, "attack");
            ClickText(shop, Heroism.Name(HeroPath.Support));
            Capture(shop, "support");
            ClickText(shop, Heroism.Name(HeroPath.Marshal));
            Capture(shop, "marshal");
            Confirm(shop, "Сменить короля", "reset", false);
            if (progress.HeroLevel != 1) throw new Exception("Reset cancelled");
            Confirm(shop, "Сменить короля", "reset", true);
            if (progress.Checkers != expected - Heroism.Price(1) + Heroism.Price(1)*3/4 || progress.HeroLevel != 0) throw new Exception("Refund");
            int balance = progress.Checkers;
            ClickText(shop, "Закалочная");
            ClickText(shop, Lang.Format("Купить за {0}", 3));
            if (progress.Checkers != balance - 3 || !progress.Has(PermanentUpgrade.Forge)) throw new Exception("Forge");
            ClickText(shop, "Закалочная");
            foreach (string name in Temper.Names.Skip(1)) ClickText(shop, name);
            ClickText(shop, Temper.Names[8]);
            Capture(shop, "forge");
            ClickText(shop, "С конём");
            Capture(shop, "garrison");
            ClickText(shop, Temper.Names[4]);
            ClickText(shop, "2 взятия");
            Capture(shop, "strider");
            ClickText(shop, Temper.Names[9]);
            ClickText(shop, "До");
            ClickText(shop, "После");
            ClickText(shop, "7 ходов");
            ClickText(shop, "Ещё 4 взятия");
            Capture(shop, "empress");
            string UpgradeName(PermanentUpgrade id) => Progression.Tree.Single(n => n.Id == id).Name;
            ClickText(shop, UpgradeName(PermanentUpgrade.TwinTemper));
            Capture(shop, "twin-temper");
            ClickText(shop, "Закалочная");
            ClickText(shop, UpgradeName(PermanentUpgrade.TemperLimit));
            Capture(shop, "temper-limit");
            shop.Dispatch(Keys.Escape, false);
            if (shop.DialogResult != DialogResult.Cancel) throw new Exception("Close upgrades");
        }
        using (var shop = new CheckersWindow(progress, true, HeroPath.Attack, size))
        {
            shop.Show();
            Capture(shop, "complete");
            ClickText(shop, "Героизм");
            ClickText(shop, Heroism.Name(HeroPath.Support));
            if (shop.DeveloperHero != HeroPath.Support) throw new Exception("Developer path");
            Capture(shop, "max-level");
            ClickText(shop, Heroism.Name(HeroPath.Marshal));
            if (shop.DeveloperHero != HeroPath.Marshal) throw new Exception("Developer marshal");
            ClickText(shop, "Закалочная");
            Capture(shop, "forge-upgraded");
        }
        var visit = new RogueRun(58,round:5,difficulty:3,coins:75,boardSize:Position.BattleSize,
            draftRoute:true,graduatedDifficulty:true,upgrades:PermanentUpgrade.ArmyLimit,
            councilData:"0:15:0:0:1124:0",forgeData:"0;100,2,0,0");
        using (var council = new CouncilWindow(visit,Dialog(1280,720),()=>true))
        {
            council.Show();
            Capture(council,"council");
            ClickText(council,"Набор");
            ClickText(council,RogueRun.PieceName(Kind.Bishop));
            Capture(council,"recruit");
            ClickText(council,"Нанять");
            if (visit.CouncilHires!=1 || visit.Coins!=60) throw new Exception("Recruit button");
            ClickText(council,"Колода");
            if (!Children(council).Any(c=>c.Text==RogueRun.PieceName(Kind.Bishop)+" · 3"))
                throw new Exception("New card missing from deck");
            ClickText(council,"Расстановка");
            var board = Children(council).OfType<CouncilBoard>().Single();
            void PointAt(int square,MouseButtons down=MouseButtons.None,bool up=false)
            {
                var cell = board.Square(square);
                var point = board.PointToScreen(new(cell.X+cell.Width/2,cell.Y+cell.Height/2));
                if (council.Hit(point)!=board) throw new Exception("Board is covered");
                Application.PointerInput(council,point,down,up,0);
            }
            void Tap(int square) { PointAt(square,MouseButtons.Left); PointAt(square,up:true); }
            int from = Enumerable.Range(0,52).First(i=>visit.CanArrange(i));
            int to = Enumerable.Range(0,52).First(i=>visit.Game.InitialPosition.IsEmpty(i) && visit.CanArrange(from,i));
            Tap(from);
            Capture(council,"arrange");
            Tap(to);
            if (!visit.IsPinned(to)) throw new Exception("Board click");
            ClickText(council,"Отменить действие");
            if (visit.HasFormation) throw new Exception("Board undo");
            PointAt(from,MouseButtons.Left);
            PointAt(to);
            PointAt(to,up:true);
            if (!visit.IsPinned(to)) throw new Exception("Board drag");
            ClickText(council,"Закрепить весь строй");
            Capture(council,"pinned");
            ClickText(council,"Авторасстановка");
            if (visit.HasFormation) throw new Exception("Board reset");
        }
        using (var awards = new AchievementsWindow(progress, false, Dialog(1340, 828)))
        {
            awards.Show();
            Capture(awards, "achievements");
            var list = awards.Controls.OfType<ListBox>().Single();
            ClickText(awards, "Получено");
            if (list.Items.Count != 4) throw new Exception("Earned filter");
            list.SelectedIndex = 2;
            Capture(awards, "earned");
            ClickText(awards, "Не открыто");
            list.SelectedIndex = list.Items.Count - 1;
            Capture(awards, "locked");
            if (list.Items.Cast<Achievement>().Any(a => a.Tier == AchievementTier.Secret || progress.Unlocked(a)))
                throw new Exception("Unrevealed secret");
            ClickText(awards,"Коллекции");
            if (list.Items.Count != Exploration.Collections.Length) throw new Exception("Collections filter");
            Capture(awards,"journal");
            ClickText(awards,"Получено");
            if (list.Items.Count != 0) throw new Exception("Category and status filters");
            ClickText(awards,"Все");
            if (list.Items.Count != 4) throw new Exception("Reset category");
            using var toast = new AchievementToast(awards);
            toast.Push(Progression.Achievements.First(a => a.Id == "major"));
            Capture(Application.OpenForms.OfType<AchievementToast.Popup>().Single(), "toast");
        }
        using (var all = new AchievementsWindow(progress, true, Dialog(1340, 828)))
        {
            all.Show();
            ClickText(all, "Не открыто");
            Capture(all, "empty");
        }
        using var battle = new ChessWindow(new GameSave(Path.Combine(folder, "preview.txt")));
        battle.Show();
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(ChessWindow).GetMethod("StartRogueSlot", hidden).Invoke(battle, [1, 1, RogueAi.Beginner]);
        battle.Size = compact ? new(1024, 640) : new(1920, 1080);
        var result = battle.Controls.OfType<ResultBanner>().Single();
        var next = (PixelButton)typeof(ChessWindow).GetField("nextRound", hidden).GetValue(battle);
        next.Visible = true;
        foreach (var outcome in new[] { RoundOutcome.Loss, RoundOutcome.Win, RoundOutcome.Stalemate })
        {
            result.Present(RogueRun.OutcomeLabel(outcome), outcome switch
            {
                RoundOutcome.Win => Lang.Format("Близко к идеалу · {0} из {1} ходов", 5, 6),
                RoundOutcome.Loss => Lang.Get("Лимит ходов исчерпан."),
                _ => Lang.Get("Один пат из двух · жизнь сохранена")
            }, outcome);
            result.BringToFront();
            result.SetAction(next, 2400, 1.5m, outcome == RoundOutcome.Win ? 10 : 0);
            var p = next.PointToScreen(new(next.Width / 2, next.Height / 2));
            if (battle.Hit(p) != next) throw new Exception("Blocked result action");
            Capture(result, outcome.ToString().ToLowerInvariant());
        }
    }
}
