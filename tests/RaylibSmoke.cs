using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using R = Raylib_cs.Raylib;

namespace ClassicChess;

internal static class RaylibSmoke
{
    private static void Click(Form window, Control target, Rectangle area)
    {
        Point p = target.PointToScreen(new Point(area.Left+area.Width/2, area.Top+area.Height/2));
        if (window.Hit(p)!=target) throw new Exception("Click intercepted: " + target.Text);
        Application.PointerInput(window,p,MouseButtons.Left,false,0);
        Application.PointerInput(window,p,MouseButtons.None,true,0);
    }

    private static void ClickButton(Form form, Control parent, string text)
    {
        var b = parent.Controls.OfType<PixelButton>().Single(c=>c.Text==text && c.Visible && c.Enabled);
        Click(form,b,b.ClientRectangle);
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint hwnd, int index);

    private static unsafe void CheckWindowIcon()
    {
        const uint WM_GETICON = 0x7f;
        nint handle = (nint)R.GetWindowHandle();
        if (SendMessage(handle, WM_GETICON, 0, 0) == 0 || SendMessage(handle, WM_GETICON, 1, 0) == 0)
            throw new Exception("Windows did not receive both window icons");
    }

    private static unsafe void CheckMonitorFit()
    {
        const int GWL_EXSTYLE = -20, WS_EX_TOPMOST = 8;
        if ((GetWindowLong((nint)R.GetWindowHandle(), GWL_EXSTYLE) & WS_EX_TOPMOST) != 0)
            throw new Exception("Game is pinned above other applications");
        CheckWindowIcon();
        int monitor = R.GetCurrentMonitor();
        if (R.IsWindowFullscreen() || R.IsWindowState(Raylib_cs.ConfigFlags.TopmostWindow) ||
            R.GetScreenWidth() != R.GetMonitorWidth(monitor) || R.GetScreenHeight() != R.GetMonitorHeight(monitor) ||
            R.GetWindowPosition() != R.GetMonitorPosition(monitor))
            throw new Exception($"Incorrect desktop coverage: {R.GetWindowPosition()} {R.GetScreenWidth()}x{R.GetScreenHeight()}");
    }

    private static void Capture(string name)
    {
        var frame = R.LoadImageFromScreen();
        try
        {
            Console.WriteLine($"Frame {name}: {frame.Width} x {frame.Height}");
            if (frame.Width<770 || frame.Height<590 || !R.ExportImage(frame,name+".png"))
                throw new Exception("Failed to capture raylib frame");
        }
        finally { R.UnloadImage(frame); }
    }

    internal static void Shop()
    {
        Application.Initialize(true, hidden: true);
        try
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".txt");
            var save = new GameSave(path);
            var fixture = Enumerable.Range(1, 200).Select(seed => new RogueRun(seed, round: 5, difficulty: 5,
                inShop: true, coins: 200, lives: 2, usesProfileUnlocks:true, forgeData: "0;100,2,0,0;200,4,0,2")).First(run =>
                run.Shop.Stock.Any(o => !o.RequiresChoice && run.CanBuy(o)) &&
                run.Shop.Stock.Any(o => o.RequiresChoice && o.Item != ShopItem.Reinforce && run.CanBuy(o)));
            save.ForSlot(1).WriteRun(fixture);
            using var window = new ChessWindow(save);
            using var start = new Timer { Interval = 100 };
            start.Tick += delegate
            {
                start.Stop();
                const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                typeof(ChessWindow).GetMethod("OpenSlot", hidden).Invoke(window, new object[] { 0, null, 0, AiLevel.None });
                var shop = window.Controls.OfType<RogueShopView>().Single();
                var run = (RogueRun)typeof(ChessWindow).GetField("run", hidden).GetValue(window);
                var buy = shop.BuyButton;
                PixelButton Card(ShopOffer offer) => shop.Controls.OfType<PixelButton>()
                    .Single(c => c.Visible && c.AccessibleName?.StartsWith(offer.Name + " · ") == true);
                void Frames() { for (int i = 0; i < 4; i++) Application.Frame(); }
                foreach (var size in new[] { new Size(770,590), new Size(1280,720), new Size(1920,1080) })
                {
                    if (size.Width == 1920) window.SetDisplay(DisplayMode.Fullscreen);
                    else R.SetWindowSize(size.Width, size.Height);
                    Frames();
                    if (R.GetScreenWidth() != size.Width || R.GetScreenHeight() != size.Height)
                        throw new Exception($"Requested {size}, got {R.GetScreenWidth()}x{R.GetScreenHeight()}");
                    if (Application.Area.Size != size || shop.Size != size)
                        throw new Exception($"Shop is scaled from {shop.Size} to {size}");
                    if (window.Controls.OfType<RoomStrip>().Single().Visible || window.Controls.OfType<StrategyStrip>().Single().Visible ||
                        window.Controls.OfType<PixelButton>().Any(b => b.Visible && (b.Text == "Особенности" ||
                            b.Text == "Справочник" || b.AccessibleName == "Настройки")))
                        throw new Exception("Shop should not display bottom navigation");
                    foreach (var offer in run.Shop.Stock)
                    {
                        var card = Card(offer);
                        if (!shop.ClientRectangle.Contains(card.Bounds)) throw new Exception("Clipped product card");
                        Click(window,card,card.ClientRectangle);
                        if (buy.Enabled != (run.CanBuy(offer) && !offer.RequiresChoice)) throw new Exception("Wrong purchase availability");
                    }
                    var target = run.Shop.Stock.First(o => o.RequiresChoice && o.Item != ShopItem.Reinforce && run.CanBuy(o));
                    Click(window, Card(target), Card(target).ClientRectangle);
                    Frames();
                    Capture("shop-" + size.Width);
                    var forge = run.Shop.Stock.FirstOrDefault(o => o.Item == ShopItem.Reinforce && run.CanBuy(o));
                    if (forge != null && size.Width == 1280)
                    {
                        Click(window, Card(forge), Card(forge).ClientRectangle);
                        var roster = shop.Controls.OfType<RogueShopView.ArmyRow>().ToArray();
                        if (!roster.Any(c => c.Visible && c.AccessibleName.StartsWith("Жнец")) ||
                            !roster.Any(c => c.Visible && c.AccessibleName.StartsWith("Грозовой иноходец")))
                            throw new Exception("Missing tempered pieces after save and reload");
                        var tile = roster.First(c => c.Enabled && c.AccessibleName.StartsWith("Пешка"));
                        Click(window, tile, tile.ClientRectangle);
                        Frames();
                        if (!buy.Enabled || !shop.Choice.HasValue) throw new Exception("Army selection failed");
                        var merchant = shop.Controls.OfType<ShopScene>().Single();
                        var speech = shop.Controls.OfType<Label>().Single(l => l.Text.StartsWith("Добро пожаловать"));
                        var greeting = speech.Text;
                        Click(window, merchant, merchant.ClientRectangle);
                        if (speech.Text == greeting) throw new Exception("Merchant did not speak");
                        Frames();
                        Capture("shop-forge");
                    }
                    if (size.Width == 1920)
                    {
                        window.SetDisplay(DisplayMode.Windowed);
                        Frames();
                        if (R.GetScreenWidth() != 1280 || R.GetScreenHeight() != 720)
                            throw new Exception("Window did not restore to 1280x720");
                    }
                }
                var choiceOffer = run.Shop.Stock.First(o => o.RequiresChoice && o.Item != ShopItem.Reinforce && run.CanBuy(o));
                Click(window, Card(choiceOffer), Card(choiceOffer).ClientRectangle);
                var picker = shop.Controls.OfType<ArmyPicker>().Single();
                var figure = picker.Controls.OfType<ArmyPicker.FloatingPiece>().First(c => c.Enabled);
                Click(window, figure, figure.ClientRectangle);
                Click(window, buy, buy.ClientRectangle);
                if (!run.Has(choiceOffer.Item)) throw new Exception("Piece choice did not purchase");
                var upgrade = run.Shop.Stock.Single(o => o.Item == ShopItem.Reinforce);
                Click(window,Card(upgrade),Card(upgrade).ClientRectangle);
                var pawn = shop.Controls.OfType<RogueShopView.ArmyRow>().First(c => c.Enabled && c.AccessibleName.StartsWith("Пешка"));
                Click(window,pawn,pawn.ClientRectangle);
                var planned = shop.Choice;
                Click(window,buy,buy.ClientRectangle);
                if (!run.Has(ShopItem.Reinforce) || planned != run.Equipment.ForgePlan)
                    throw new Exception("The purchased upgrade must match the army preview");
                var offerToBuy = run.Shop.Stock.First(o => !o.RequiresChoice && run.CanBuy(o));
                Click(window,Card(offerToBuy),Card(offerToBuy).ClientRectangle);
                Click(window,buy,buy.ClientRectangle);
                if (!run.Has(offerToBuy.Item)) throw new Exception("Purchase failed");
                var refresh = shop.Controls.OfType<PixelButton>().Single(c => c.Text?.StartsWith("Обновить") == true);
                int before = run.Coins;
                if (refresh.Enabled)
                {
                    var kept = run.Shop.Stock.First(o => !run.Has(o.Item));
                    Click(window, Card(kept), Card(kept).ClientRectangle);
                    var pin = shop.Controls.OfType<PixelButton>().Single(b => b.Text.StartsWith("Закрепить"));
                    Click(window, pin, pin.ClientRectangle);
                    if (shop.Reserved != kept) throw new Exception("Pin did not select the current card");
                    Frames();
                    Capture("shop-pinned");
                    Click(window,refresh,refresh.ClientRectangle);
                    if (shop.Reserved != null || run.Shop.Stock.Single(o => o.Item == kept.Item).Rarity != kept.Rarity)
                        throw new Exception("Pin must keep one card through exactly one refresh");
                    if (run.Coins != before - RogueRun.ShopRefreshCost) throw new Exception("Refresh did not debit correctly");
                }
                var poor = new RogueRun(27, round:5, inShop:true, coins:0, difficulty:5);
                shop.ShowRun(poor);
                Click(window, Card(poor.Shop.Stock[0]), Card(poor.Shop.Stock[0]).ClientRectangle);
                if (buy.Enabled || !buy.Text.Contains("монет")) throw new Exception("Unaffordable purchase enabled");
                Frames();
                Capture("shop-no-coins");
                shop.ShowRun(run);
                var original = new Size(R.GetScreenWidth(),R.GetScreenHeight());
                window.SetDisplay(DisplayMode.Fullscreen); Frames();
                CheckMonitorFit();
                window.SetDisplay(DisplayMode.Windowed); Frames();
                if (original != new Size(R.GetScreenWidth(),R.GetScreenHeight())) throw new Exception("Window did not restore");
                var next = shop.Controls.OfType<PixelButton>().Single(c => c.Text == "В бой");
                Click(window,next,next.ClientRectangle);
                for (int i = 0; i < 120 && run.InShop; i++) Application.Frame();
                if (run.InShop || shop.Visible) throw new Exception("Checkout failed");
                Frames();
                Capture("shop-battle-reference");
                save.ForSlot(1).WriteRun(null);
                window.Dispose();
            };
            start.Start();
            Application.Run(window);
            Console.WriteLine("Shop interaction, screenshots and window modes passed.");
        }
        finally { Application.Shutdown(); }
    }

    internal static void Run()
    {
        Application.Initialize(true,hidden:true);
        try
        {
            using var pcm = new MemoryStream();
            string sample = Path.Combine(Path.GetTempPath(), Guid.NewGuid()+".wav");
            try
            {
                using (var input = GameFiles.Open("Audio/Music/quiet-gambit.wav"))
                using (var output = File.Create(sample)) input.CopyTo(output);
                MusicImport.ConvertToPcm(sample,pcm);
            }
            finally { File.Delete(sample); }
            if (pcm.Length<GameAudio.Rate) throw new Exception("Empty PCM audio");
            GameAudio.Start();
            string path = Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt");
            var save = new GameSave(path);
            using var window = new ChessWindow(save);
            using var start = new Timer { Interval=150 };
            using var watchdog = new Timer { Interval=180000 };
            watchdog.Tick += delegate { throw new Exception("Window test timed out"); };
            watchdog.Start();
            start.Tick += delegate
            {
                start.Stop();
                if (R.IsWindowFullscreen() || !R.IsWindowState(Raylib_cs.ConfigFlags.ResizableWindow))
                    throw new Exception("Windowed startup must be resizable");
                CheckWindowIcon();
                Capture("menu");
                var checkersFolder = Directory.CreateTempSubdirectory("chessbound-scroll-");
                try
                {
                    using var tree = new CheckersWindow(new ProfileProgress(checkersFolder.FullName),
                        size: PixelDialog.ReadingSize(window, 1580, 922));
                    using var scroll = new Timer { Interval = 30 };
                    scroll.Tick += delegate
                    {
                        scroll.Stop();
                        Application.Frame();
                        var viewport = tree.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<Panel>())
                            .Single(p => p.AutoScroll && p.AutoScrollMinSize.Height > p.Height);
                        var origin = viewport.AutoScrollPosition;
                        tree.Dispatch(Keys.PageDown, false);
                        var time = System.Diagnostics.Stopwatch.StartNew();
                        int frames = 0;
                        while (time.ElapsedMilliseconds < 320) { Application.Frame(); frames++; }
                        if (viewport.AutoScrollPosition == origin) throw new Exception("Checkers tree did not scroll");
                        Console.WriteLine($"Checkers scroll: {frames} frames in {time.ElapsedMilliseconds} ms");
                        Capture("checkers-scroll");
                        tree.Close();
                    };
                    scroll.Start();
                    tree.ShowDialog(window);
                }
                finally { checkersFolder.Delete(true); }
                var menuSize=window.Size;
                R.SetWindowSize(window.MinimumSize.Width,window.MinimumSize.Height);
                for(int i=0;i<4;i++) Application.Frame();
                if(window.Size!=window.MinimumSize || Application.Area.Size!=window.Size)
                    throw new Exception("Minimum window uses a scaled scene");
                Capture("menu-compact");
                // Switch through all three full-page dialogs using real hit testing.
                int tab=0;
                using var pages=new Timer { Interval=120 };
                pages.Tick+=delegate
                {
                    if(tab==0 && Application.OpenForms.Last() is RogueSetupWindow runPage)
                    {
                        tab++;
                        Capture("run-compact");
                        ClickButton(runPage,runPage,"Продолжить");
                    }
                    else if(tab==1 && Application.OpenForms.Last() is SlotWindow savesPage)
                    {
                        tab++;
                        Capture("saves-compact");
                        ClickButton(savesPage,savesPage,"Классика");
                    }
                    else if(tab==2 && Application.OpenForms.Last() is ClassicSetupWindow classicPage)
                    {
                        pages.Stop(); tab++;
                        Capture("classic-compact");
                        Click(classicPage,classicPage.CancelButton,classicPage.CancelButton.ClientRectangle);
                    }
                };
                pages.Start();
                ClickButton(window,window.Controls.OfType<MenuView>().Single(),"Рогалик");
                var started=Environment.TickCount64;
                while(tab<3 && Environment.TickCount64-started<9000)Application.Frame();
                if(tab!=3)throw new Exception("Full-page tab navigation failed");
                  R.SetWindowSize(menuSize.Width,menuSize.Height);
                  for(int i=0;i<4;i++) Application.Frame();
                using var rogue = new Timer { Interval=150 };
                rogue.Tick += delegate
                {
                    if (Application.OpenForms.Last() is not RogueSetupWindow dialog) return;
                    rogue.Stop();
                    Application.Frame();
                    Capture("rogue");
                    dialog.Dispatch(Keys.Escape,false);
                };
                rogue.Start();
                ClickButton(window,window.Controls.OfType<MenuView>().Single(),"Рогалик");
                using var setup = new Timer { Interval=140 };
                setup.Tick += delegate
                {
                    if (Application.OpenForms.Last() is not ClassicSetupWindow dialog) return;
                    setup.Stop();
                    Capture("classic");
                    ClickButton(dialog,dialog,"Начать игру");
                };
                setup.Start();
                ClickButton(window,window.Controls.OfType<MenuView>().Single(),"Классика");
                while (window.OwnedForms.Length!=0) Application.Frame();
                var board=window.Controls.OfType<BoardView>().Single();
                Click(window,board,board.SquareBounds(12));
                Click(window,board,board.SquareBounds(28));
                for (int i=0;i<3;i++) Application.Frame();
                if (save.ForSlot(1).LoadClassic()?.Game.History.Single()!="e4") throw new Exception("Move did not persist");
                Capture("board");
                int step = 0;
                using var resume = new Timer { Interval=150 };
                resume.Tick += delegate
                {
                    var modal = Application.OpenForms.Last();
                    switch (step++)
                    {
                        case 0:
                            Capture("pause");
                            ClickButton(modal, modal, "Настройки");
                            break;
                        case 1:
                            ClickButton(modal, modal, "Звук");
                            break;
                        case 2:
                            Capture("pause-sound");
                            var page = modal.Controls.OfType<Panel>().Single(p => p.Visible);
                            using (var back = new Timer { Interval=150 })
                            {
                                back.Tick += delegate
                                {
                                    back.Stop();
                                    if (Application.OpenForms.Last() is not MusicWindow music)
                                        throw new Exception("Music settings blocked");
                                    Capture("pause-playlist");
                                    music.Dispatch(Keys.Escape,false);
                                };
                                back.Start();
                                ClickButton(modal,page,"Музыкальные плейлисты");
                            }
                            break;
                        case 3: modal.Dispatch(Keys.Escape,false); break;
                        case 4: ClickButton(modal,modal,"Справочник"); break;
                        case 5: ClickButton(modal,modal,"Стратегии"); break;
                        case 6:
                            Capture("pause-guide");
                            modal.Dispatch(Keys.Escape,false);
                            break;
                        case 7:
                            resume.Stop();
                            ClickButton(modal,modal,"Продолжить");
                            break;
                    }
                };
                resume.Start();
                window.Dispatch(Keys.Escape,false);
                if (step!=8 || !board.Visible || window.OwnedForms.Length!=0) throw new Exception("Failed to resume");
                using var cancel = new Timer { Interval=150 };
                cancel.Tick += delegate
                {
                    var modal = Application.OpenForms.Last();
                    if (modal is PauseWindow) ClickButton(modal,modal,"Сдаться");
                    else if (modal is ActionConfirmationWindow)
                    {
                        cancel.Stop();
                        Capture("pause-confirm");
                        modal.Dispatch(Keys.Enter,false);
                    }
                };
                cancel.Start();
                window.Dispatch(Keys.Escape,false);
                if (cancel.Enabled || !board.Visible || window.OwnedForms.Length!=0 || save.ForSlot(1).LoadClassic()?.Game.Finished!=false)
                    throw new Exception("Surrender cancellation failed");
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                using var reelsTimer = new Timer { Interval=120 };
                bool revealed = false;
                var deadline = Environment.TickCount64 + 15000;
                reelsTimer.Tick += delegate
                {
                    if (Environment.TickCount64 > deadline) throw new Exception("Reel timeout");
                    if(Application.OpenForms.Last() is CrownWindow crown)
                    {
                        if(crown.Opacity<1) return;
                        reelsTimer.Stop();
                        Application.Frame();
                        Capture("decrees");
                        ClickButton(crown,crown,RogueRun.L("Отказаться","Decline"));
                        return;
                    }
                    if (revealed || Application.OpenForms.Last() is not ArmyReels reels || reels.AcceptButton.Text != Lang.Get("В бой")) return;
                    Application.Frame();
                    Capture("army-reels");
                    revealed = true;
                    Click(reels,reels.AcceptButton,reels.AcceptButton.ClientRectangle);
                };
                // Supply the strategy unlock in a temporary profile, keeping user progress untouched.
                string folder = Directory.CreateDirectory(path + ".progress").FullName;
                var progress = new ProfileProgress(folder);
                foreach (var node in Progression.Levels.Take(3).SelectMany(row=>row))
                {
                    progress.Buy(node, out bool bought, true);
                    if (!bought) throw new Exception("Could not unlock strategy test fixture");
                }
                typeof(ChessWindow).GetField("progress", hidden).SetValue(window, progress);
                reelsTimer.Start();
                Action startDraft = () => typeof(ChessWindow).GetMethod("StartRogueSlot", hidden).Invoke(window, new object[] { 1, 1, RogueAi.Beginner });
                var task = (System.Threading.Tasks.Task)typeof(ChessWindow).GetMethod("ShowLoading",hidden)
                    .Invoke(window,new object[] {"test",startDraft,false});
                while(!task.IsCompleted) Application.Frame();
                task.GetAwaiter().GetResult();
                if(!revealed) throw new Exception("Reels were skipped");
            var run = (RogueRun)typeof(ChessWindow).GetField("run", hidden).GetValue(window);
            int square = Enumerable.Range(0,run.Game.Position.SquareCount)
                .Where(s => run.Game.Position[s] > 0 && Position.PieceKind(run.Game.Position[s]) != Kind.King)
                // A legal starting hand can contain only pawns.
                .OrderByDescending(s => ForgeTraining.CanTrain(Position.PieceKind(run.Game.Position[s])))
                .First();
            typeof(ChessWindow).GetMethod("InspectSquare", hidden).Invoke(window, new object[] { square });
            for (int i=0;i<3;i++) Application.Frame();
            Capture("rogue-board");
            var shopping = new RogueRun(27, round:5, inShop:true, coins:500, difficulty:5);
            foreach (var offer in shopping.Shop.Stock.ToArray())
                if (!offer.RequiresChoice) shopping.Buy(offer, () => true);
            if (!shopping.LeaveShop(() => true) || shopping.Purchased == ShopItem.None) throw new Exception("Test purchases missing");
            window.Controls.OfType<RelicTray>().Single().Bind(shopping);
            for (int i=0;i<3;i++) Application.Frame();
            Capture("rogue-cards");
            var tray = window.Controls.OfType<RelicTray>().Single();
            for (int i=0;i<10;i++)
            {
                var point = tray.PointToScreen(new Point(tray.Width/2 + i%2, tray.Height/2));
                if (window.Hit(point) != tray) throw new Exception("Card tray is blocked");
                Application.PointerInput(window, point, MouseButtons.None, false, 0);
                if (string.IsNullOrEmpty(tray.AccessibleDescription)) throw new Exception("Missing card description");
                Application.Frame();
            }
            Capture("rogue-hover");
            Application.PointerInput(window, new Point(2,2), MouseButtons.None, false, 0);
            run.Game.Resign(1);
            typeof(ChessWindow).GetMethod("FinishTurn", hidden).Invoke(window, null);
            for (int i=0;i<35;i++) Application.Frame();
            Capture("rogue-result");
            var popup = window.Controls.OfType<ResultBanner>().Single();
            var timer = (Timer)typeof(ChessWindow).GetField("payoutPulse", hidden).GetValue(window);
            while (timer.Enabled) Application.Frame();
            var counter = (Label)typeof(ChessWindow).GetField("total", hidden).GetValue(window);
            if (counter.Text != Lang.Score(run.TotalPoints))
                throw new Exception("Incorrect score after transfer");
            for (int i = 0; i < 3; i++) Application.Frame();
            Capture("rogue-total");
                using var strategyTimer = new Timer { Interval = 90 };
                deadline = Environment.TickCount64 + 15000;
                strategyTimer.Tick += delegate
                {
                    if (Environment.TickCount64 > deadline) throw new Exception("Strategy timeout");
                    if (Application.OpenForms.Last() is not StrategyWindow choice) return;
                    var card = choice.Controls.OfType<StrategyCard>().First();
                    var button = card.Controls.OfType<PixelButton>().Single();
                    if (!button.Enabled || !button.Visible) return;
                    strategyTimer.Stop();
                    Application.Frame();
                    Capture("strategy-draft");
                    Click(choice,button,button.ClientRectangle);
                };
                // Count distinct intermediate frames, not timer ticks.
                void WaitForBlend(string stage)
                {
                    int steps = 0;
                    double last = 1;
                    while (window.OwnedForms.Length != 0)
                    {
                        Application.Frame();
                        var layer = window.OwnedForms.OfType<LoadingScreen>().SingleOrDefault();
                        if (layer == null || !layer.HasSnapshot || layer.Opacity >= last || layer.Opacity <= 0) continue;
                        last = layer.Opacity;
                        steps++;
                    }
                    if (steps < 3) throw new Exception($"Abrupt transition at {stage}: {steps} frames");
                    Console.WriteLine($"{stage}: {steps} intermediate frames");
                }
                strategyTimer.Start();
                ClickButton(window,popup,"Начать следующий раунд");
                WaitForBlend("strategy to board");
            if (run.Strategies.Count()!=1 || save.ForSlot(2).LoadRun()?.Strategies.Count()!=1)
                    throw new Exception("Strategy was not committed");
                if (run.Round != 2 || popup.Visible) throw new Exception("Popup did not advance to round two");
            Console.WriteLine("Hover, animated score and next round passed.");
                run.Game.WinForTesting();
                typeof(ChessWindow).GetMethod("FinishTurn", hidden).Invoke(window, null);
                while(timer.Enabled) Application.Frame();
                int beforeEntry = run.TotalCoins;
                var entry = popup.Controls.OfType<PixelButton>().Single(b=>b.Text.StartsWith("Лавка"));
                if(!entry.Enabled)throw new Exception("Paid shop disabled after victory");
                Capture("shop-invitation");
                Click(window, entry, entry.ClientRectangle);
                WaitForBlend("board to shop");
                var market = window.Controls.OfType<RogueShopView>().Single();
                var paid = save.ForSlot(2).LoadRun();
                if(!market.Visible || paid is not { InShop:true, ShopVisits:1 } || paid.Coins != beforeEntry-10)
                    throw new Exception("Shop entry failed to charge and save");
                Application.Frame();
                Capture("paid-shop");
                void CheckBazaar(Control parent,string button,string close,string picture)
                {
                    bool seen=false;
                    using var inspect=new Timer { Interval=125 };
                    long end=Environment.TickCount64+10000;
                    inspect.Tick+=delegate
                    {
                        if (Environment.TickCount64>end) throw new Exception("Shop timeout");
                        if (Application.OpenForms.Last() is not BazaarWindow popupShop) return;
                        inspect.Stop();
                        Application.Frame();
                        Capture(picture);
                        seen=true;
                        ClickButton(popupShop,popupShop,close);
                    };
                    inspect.Start();
                    ClickButton(window,parent,button);
                    if (!seen) throw new Exception("Shop section inaccessible: "+button);
                }
                CheckBazaar(market,"Гамбиты · 0","К арканам","gambit-display");
                CheckBazaar(market,"Кубики · 0/6","К арканам","dice-display");
                using var roadTimer=new Timer { Interval=90 };
                long forkDeadline=Environment.TickCount64+15000;
                roadTimer.Tick+=delegate
                {
                    if(Environment.TickCount64>forkDeadline) throw new Exception("Fork timeout");
                    if(Application.OpenForms.Last() is not CrownWindow fork || fork.Opacity<1) return;
                    roadTimer.Stop();
                    Application.Frame();
                    Capture("crossroads");
                    var option=fork.Controls.OfType<Panel>().SelectMany(c=>c.Controls.OfType<PixelButton>()).First();
                    Click(fork,option,option.ClientRectangle);
                };
                roadTimer.Start();
                ClickButton(window,market,"В бой");
                WaitForBlend("shop to board");
                if (market.Visible || save.ForSlot(2).LoadRun() is not { InShop:false, ShopVisits:1, Round:3, Road:>0 })
                    throw new Exception("Paid shop checkout did not start round three");
                using var bannerTimer=new Timer { Interval=125 };
                long bannerDeadline=Environment.TickCount64+15000;
                int bannerFrame=0;
                bannerTimer.Tick+=delegate
                {
                    if(Environment.TickCount64>bannerDeadline) throw new Exception("Banner timeout");
                    if(Application.OpenForms.Last() is not StandardsWindow flags || flags.Opacity<1) return;
                    if(bannerFrame++==0)
                    {
                        ClickButton(flags,flags,RogueRun.FlagName(Standard.Time));
                        var map=flags.Controls.OfType<StandardMap>().Single();
                        int at=run.Game.Legal.Select(m=>m.To).First(s=>run.Game.Position.ObstacleAt(s)==Obstacle.None);
                        Click(flags,map,map.Square(at));
                        var plant=flags.Controls.OfType<PixelButton>().Single(b=>b.Text.StartsWith("Поставить"));
                        Click(flags,plant,plant.ClientRectangle);
                    }
                    if(bannerFrame<4) return;
                    bannerTimer.Stop();
                    Application.Frame();
                    Capture("standard-placement");
                    ClickButton(flags,flags,"К отряду");
                };
                bannerTimer.Start();
                ClickButton(window,window.Controls.OfType<RoomStrip>().Single(),"Знамёна 0/2");
                if(bannerTimer.Enabled || save.ForSlot(2).LoadRun()?.Flag(Standard.Time).Level!=1)
                    throw new Exception("Banner placement failed");
                Application.Frame();
                Capture("standard-battle");
                CheckBazaar(window,"Сумка · 0","К доске","battle-bag");
                Console.WriteLine("Paid shop, gambit shelf, dice, checkout and battle bag passed.");
            // Load both visit types through the real modal loop. The loading screen must remain
            // opaque behind the visit so a partially drawn scene never reveals the board.
            foreach (int round in new[] {5,11})
            {
                var slot = (SaveSlot)typeof(ChessWindow).GetField("activeSlot",hidden).GetValue(window);
                slot.Run = new RogueRun(84, round:round, previousMoves:40, wins:round-1, coins:50,
                    lastOutcome:RoundOutcome.Win, difficulty:1, boardSize:Position.BattleSize,
                    previousBossMoves:round==11?4:0, bossWins:round==11?1:0, usesProfileUnlocks:true,
                    forgeRanks:0, draftRoute:true, upgrades:PermanentUpgrade.Forge);
                using var visit = new Timer { Interval=35 };
                bool checkedVisit = false;
                deadline = Environment.TickCount64 + 15000;
                visit.Tick += delegate
                {
                    if (Environment.TickCount64 > deadline) throw new Exception("Visit timeout");
                    var scene = Application.OpenForms.Last();
                    if (round == 5 ? scene is not CouncilWindow : scene is not ForgeWindow) return;
                    if (!Application.OpenForms.OfType<LoadingScreen>().Any(s=>s.Visible && s.Opacity==1))
                        throw new Exception("Board uncovered during visit");
                    if (scene.Opacity < 1) return;
                    visit.Stop();
                    Application.Frame();
                    Capture(round == 5 ? "council-visit" : "forge-visit");
                    ClickButton(scene,scene,"К бою");
                    checkedVisit = true;
                };
                visit.Start();
                Action open = () => typeof(ChessWindow).GetMethod("OpenActiveSlot",hidden).Invoke(window,new object[] {false});
                var transition = (System.Threading.Tasks.Task)typeof(ChessWindow).GetMethod("ShowLoading",hidden)
                    .Invoke(window,new object[] {"test",open,false});
                bool exitBlend = false;
                while (!transition.IsCompleted)
                {
                    Application.Frame();
                    exitBlend |= checkedVisit && window.OwnedForms.OfType<LoadingScreen>()
                        .Any(s => s.HasSnapshot && s.Opacity is > 0 and < 1);
                }
                if (!exitBlend) throw new Exception("Visit closed without a blend");
                transition.GetAwaiter().GetResult();
                if (!checkedVisit || slot.Run.PendingCouncil || slot.Run.PendingForge) throw new Exception("Visit did not complete");
            }
            var originalSize = window.ClientSize;
            foreach (var mode in new[] { DisplayMode.Borderless, DisplayMode.Fullscreen })
            {
                window.Dispatch(Keys.F11, false);
                if (window.Display != mode) throw new Exception("F11 did not select " + mode);
                for (int i = 0; i < 3; i++) Application.Frame();
                CheckMonitorFit();
                Capture(mode == DisplayMode.Borderless ? "borderless" : "fullscreen");
            }
            window.Dispatch(Keys.F11, false);
            for (int i = 0; i < 3; i++) Application.Frame();
            CheckWindowIcon();
            if (window.Display != DisplayMode.Windowed || R.IsWindowFullscreen() || window.ClientSize != originalSize ||
                !R.IsWindowState(Raylib_cs.ConfigFlags.ResizableWindow) || R.IsWindowState(Raylib_cs.ConfigFlags.UndecoratedWindow)) throw new Exception("Window size did not restore");
            Console.WriteLine("Fullscreen and windowed restore passed.");
            save.ForSlot(2).WriteRun(null);
                save.ForSlot(1).Write(null);
                window.Dispose();
            };
            start.Start();
            Application.Run(window);
            Console.WriteLine("raylib window, audio conversion, menu, classic setup, e4, save and pause passed.");
        }
        finally { GameAudio.Stop(); Application.Shutdown(); }
    }
}
