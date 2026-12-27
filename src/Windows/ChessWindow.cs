using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace ClassicChess
{
    internal sealed partial class ChessWindow : Form
    {
        private static readonly Color Background = Color.FromArgb(18, 19, 47);

        private static readonly Color Foreground = Color.FromArgb(244, 238, 222);
        private static readonly Color Accent = Color.FromArgb(255, 209, 91);
        private readonly BoardView board;
        private readonly Panel sidebar, treasury, roundCard;
        private readonly RoyalLabel gameMode, status, score, roundValue, moveValue;
        private readonly RoyalCopy hint;
        private readonly RunMoveBudget moveBudget;
        private readonly RoyalLabel whiteClock, blackClock;
        private readonly MoveHistoryView history;
        private readonly RoundLedger ledger;
        private readonly PiecePreview piecePreview;
        private readonly BossBrief bossBrief;
        private readonly RogueLivesView lives;
        private readonly Label total, factorHeading, factor, coins;
        private Game scoredGame;
        private readonly Timer payoutPulse = new Timer { Interval = 24 };
        private Guid payoutRun;
        private readonly Button gear, book, nextRound, archiveRound;
        private readonly PixelButton heroAction;
        private readonly RoyalLabel resultTitle;
        private readonly RoomStrip rooms;
        private readonly StrategyStrip strategyStrip;
        private readonly PixelButton buffsButton;
        private readonly PixelButton bagButton = new("",BattleArt.Purple,9) { BattleFace=BattleArt.RGB(0x235754), Visible=false };
        private readonly TutorialDialogue tutorial;
        private readonly TutorialArrow tutorialArrow;
        private readonly ResultBanner resultBanner;
        private readonly RelicTray relics = new RelicTray();
        private int queuedFrom = -1, queuedTo = -1;
        private readonly ToolTip gearTip;
        private Game queuedGame;
        private const int TransferDuration = 2650;
        private decimal transferStart, transferGain, transferBase;
        private long transferTime;
        private readonly PixelButton developerWin;
        private readonly RogueShopView shopView;
        private readonly Timer computer = new Timer { Interval = 210 };
        private readonly Timer clockTimer = new Timer { Interval = 100 };
        private readonly Timer profileTimer = new Timer { Interval = 10000 };
        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private readonly MenuView menu;
        private readonly AchievementToast achievementToast;
        private ProfileProgress progress;
        private SaveSlot[] slots;
        private MatchArchive archive;
        private readonly PlayerProfiles profiles;
        private PlayerProfile currentProfile;
        private long? playSince;
        private bool playTimeFailed;
        private readonly string optionsPath;
        private readonly Control[] gameControls;
        private ViewOptions options;
        private Rectangle windowBounds;
        private DisplayMode display;
        private bool optionsSaveFailed;
        private Game game;
        private Game clockWarningGame;
        private int clockWarnings;
        private NetworkMatch network;
        private LanLobbyView lanLobby;
        private RogueRun run;
        private int duckSelection = -1;
        private bool[] boardVisibility;
        private SaveSlot activeSlot;
        private PromotionWindow promotionDialog;
        private bool playingRun;
        private int selected = -1;
        private int inspectedSquare = -1, inspectedPly;
        private Game inspectedGame;
        private bool inspectedFollowsPiece;
        private bool heroPicking;
        private CancellationTokenSource aiSearch;
        private bool runResultPending;
        private long showResultUntil;
        private HeroPath developerHero;
        private Guid offeredDifficultyRun;
        private bool loading;
        private MusicScene visualScene = MusicScene.Classic;
        private Bitmap backdrop;
        public string NextLanguage { get; private set; }
        internal bool IsMainMenuVisible { get { return menu.Visible; } }

        public ChessWindow() : this(GameSave.ForPlayer(), ViewOptions.PlayerPath, PlayerProfiles.ForPlayer(), true) { }

        internal ChessWindow(GameSave save, string optionsPath = null) : this(save, optionsPath, null) { }

        private ChessWindow(GameSave save, string optionsPath, PlayerProfiles profiles) : this(save, optionsPath, profiles, false) { }

        private ChessWindow(GameSave save, string optionsPath, PlayerProfiles profiles, bool deferStorage)
        {
            achievementToast = new AchievementToast(this);
            this.profiles = profiles;
            currentProfile = profiles == null ? null : profiles.Active;
            var storage = profiles == null || !profiles.Available ? save : currentProfile == null ? null : currentProfile.Storage;
            if (deferStorage) slots = new SaveSlot[0];
            else LoadStorage(storage);
            this.optionsPath = optionsPath;
            options = ViewOptions.Load(optionsPath);
            Text = "Chessbound";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(940, 650);
            MinimumSize = new Size(770, 590);
            if (deferStorage) Opacity = 0;
            BackColor = Background;
            ForeColor = Foreground;
            Font = Font.Default;

            board = new BoardView();
            resultBanner = new ResultBanner();
            resultBanner.VisitShop += () => ContinueRound(true);
            developerWin = new PixelButton(Lang.Get("Автопобеда"), Color.FromArgb(93, 58, 106), 10) { Visible = false };
            developerWin.Click += delegate { WinForTesting(); };
            Controls.Add(relics);
            board.SquareClicked += ClickSquare;
            board.SquareInspected += square => { ClearPremove(); InspectSquare(square); };
            Controls.Add(board);
            sidebar = new DialogArtPanel(Rectangle.Empty, DialogArt.Lilac) { Bare = true };
            Controls.Add(sidebar);
            sidebar.Paint += PaintSidebar;
            gameMode = new RoyalLabel("", Rectangle.Empty, BattleArt.Gold, 20);
            hint = new RoyalCopy("", 18, BattleArt.Ink, 0) { BackColor = Color.Transparent };
            Controls.AddRange([gameMode, hint]);
            RoyalLabel Stat(Color ink) => new("", Rectangle.Empty, ink, 16, 0);
            status = Stat(BattleArt.Mint);
            score = Stat(BattleArt.Gold);
            roundValue = Stat(BattleArt.Ink);
            moveValue = Stat(BattleArt.Ink);
            whiteClock = Stat(BattleArt.Ink);
            blackClock = Stat(BattleArt.Ink);
            sidebar.Controls.AddRange([status, score, roundValue, moveValue, whiteClock, blackClock]);
            heroAction = new PixelButton("", PixelDialog.Positive, 9) { Visible = false };
            heroAction.Click += UseHero;
            sidebar.Controls.Add(heroAction);
            lives = new RogueLivesView();
            sidebar.Controls.Add(lives);
            moveBudget = new RunMoveBudget { Visible = false };
            sidebar.Controls.Add(moveBudget);
            roundCard = new Panel { BackColor = Color.Transparent };
            resultTitle = Stat(BattleArt.Gold);
            nextRound = new PixelButton(Lang.Get("Начать следующий раунд"), BattleArt.Gold) { BattleFace = BattleArt.Gold };
            nextRound.Click += delegate { StartNextRound(); };
            archiveRound = new PixelButton(Lang.Get("Завершить"), BattleArt.Purple) { BattleFace = BattleArt.Purple };
            archiveRound.Click += delegate { ArchiveMatch(); };
            roundCard.Controls.AddRange(new Control[] { resultTitle, nextRound, archiveRound });
            sidebar.Controls.Add(roundCard);
            roundCard.BringToFront();
            treasury = new DialogArtPanel(Rectangle.Empty, DialogArt.Gold) { Bare = true };
            total = new Label { Visible = false };
            treasury.Controls.Add(total);
            factorHeading = DialogArt.Caption(Lang.Get("Множитель"), 10, DialogArt.Muted, Rectangle.Empty, ContentAlignment.MiddleCenter);
            factor = DialogArt.Caption("", 16, DialogArt.Mint, Rectangle.Empty, ContentAlignment.MiddleCenter);
            coins = DialogArt.Caption("", 14, Accent, Rectangle.Empty, ContentAlignment.MiddleLeft);
            var coinCard = new Panel { BackColor = DialogArt.Row };
            sidebar.Controls.Add(coinCard);
            coinCard.Controls.Add(coins);
            coinCard.Paint += (_, e) => DialogArt.Glyph(e.Graphics, DialogArt.Token,
                new Point(2, (coinCard.Height - 16) / 2), 2, DialogArt.Gold);
            payoutPulse.Tick += delegate { AnimateScore(); };
            ledger = new RoundLedger();
            treasury.Controls.Add(ledger);
            ledger.Controls.AddRange(new Control[] { factorHeading, factor });
            factorHeading.Visible = factor.Visible = false;
            ledger.Multiplier = factor;
            bossBrief = new BossBrief { Visible = false };
            sidebar.Controls.Add(bossBrief);
            Controls.Add(treasury);
            history = new MoveHistoryView();
            Controls.Add(history);
            piecePreview = new PiecePreview(true) { Visible = false };
            piecePreview.Closed += delegate { InspectSquare(-1); };
            sidebar.Controls.Add(piecePreview);
            shopView = new RogueShopView();
            shopView.Buy += BuyShopOffer;
            shopView.RefreshStock += RefreshShopStock;
            shopView.Checkout += async delegate { await ChangeRound(LeaveShop); };
            shopView.Browse += OpenBazaar;
            bagButton.Click += delegate { OpenBazaar(2); };
            Controls.Add(bagButton);
            Controls.Add(shopView);
            rooms = new RoomStrip();
            strategyStrip = new StrategyStrip { Visible = false };
            strategyStrip.Inspect += OpenBuffs;
            buffsButton = new PixelButton(Lang.Get("Особенности"), Color.FromArgb(63, 55, 91), 9)
                { InlineGlyph = DialogArt.Spark, Visible = false };
            buffsButton.Click += delegate { OpenBuffs(null); };
            Controls.Add(buffsButton);
            Controls.Add(rooms);
            Controls.Add(strategyStrip);
            gear = new PixelButton(Lang.Get("Меню партии (Esc)"), Color.FromArgb(59, 58, 83), gearIcon: true);
            gear.Click += delegate { if (playingRun && !run.InShop) OpenReference(OpenSettings); else PauseGame(); };
            book = new PixelButton(Lang.Get("Справочник"), Color.FromArgb(59, 58, 83), bookIcon: true);
            book.Click += delegate { OpenGuide(); };
            InitBattle();
            gearTip = new ToolTip();
            gearTip.SetToolTip(gear, Lang.Get("Меню партии (Esc)"));
            gearTip.SetToolTip(book, Lang.Get("Справочник"));
            string moveEstimateTip = Lang.Get("Оценка числа ваших ходов до победы. Учитывает сложность и победы в забеге. Боссы считаются отдельно.");
            gearTip.SetToolTip(moveBudget, moveEstimateTip);
            Disposed += delegate
            {
                payoutPulse.Dispose();
                gearTip.Dispose(); StopComputer(); computer.Dispose(); clockTimer.Dispose(); RecordPlayTime(true); profileTimer.Dispose();
                if (backdrop != null) backdrop.Dispose();
                if (network != null) network.Dispose();
            };
            Controls.Add(gear);
            Controls.Add(book);
            tutorial = new TutorialDialogue();
            tutorialArrow = new TutorialArrow();
            tutorial.Dismissed += AdvanceTutorial;
            shopView.Tutorial.Dismissed += AdvanceTutorial;
            sidebar.Controls.Add(tutorial);
            Controls.Add(tutorialArrow);
            rooms.BringToFront();
            strategyStrip.BringToFront();
            buffsButton.BringToFront();
            bagButton.BringToFront();
            book.BringToFront();
            gear.BringToFront();
            Resize += delegate { PlaceControls(); };
            PlaceControls();

            var resume = new PixelButton(Lang.Get("Продолжить"), Color.FromArgb(8, 118, 105), 15);
            resume.InlineGlyph = DialogArt.Back;
            resume.Click += delegate { ResumeSavedGame(); };
            var start = new PixelButton(Lang.Get("Рогалик"), Color.FromArgb(185, 49, 86), 15);
            start.InlinePiece = (int)Kind.Knight;
            start.Click += delegate { ChooseRogueSetup(); };
            var classic = new PixelButton(Lang.Get("Классика"), Color.FromArgb(40, 86, 171), 15);
            classic.InlinePiece = (int)Kind.King;
            classic.Click += delegate { ChooseClassicMode(); };
            var exit = new PixelButton(Lang.Get("Выход"), Color.FromArgb(121, 43, 74), 15);
            exit.InlineGlyph = DialogArt.Door;

            exit.Click += delegate { Close(); };
            var settings = new PixelButton(Lang.Get("Настройки"), Color.FromArgb(65, 58, 117));
            settings.CenteredGlyph = MenuView.GearIcon;
            settings.AccessibleName = settings.Text;
            gearTip.SetToolTip(settings, settings.Text);
            settings.Click += delegate { OpenSettings(); };
            var guide = new PixelButton(Lang.Get("Справочник"), Color.FromArgb(65, 58, 117));
            guide.CenteredGlyph = MenuView.GuideIcon;
            guide.AccessibleName = guide.Text;
            gearTip.SetToolTip(guide, guide.Text);
            guide.Click += delegate { OpenGuide(); };
            var completed = new PixelButton(Lang.Get("Завершённые партии"), Color.FromArgb(51, 65, 125), 15);
            completed.InlineGlyph = DialogArt.Archive;
            completed.Click += delegate
            {
                if (!loading && archive != null) MatchResultsWindow.Browse(this, archive);
            };
            var profile = new PixelButton(Lang.Get("Профиль"), Color.FromArgb(65, 58, 117));
            profile.CenteredGlyph = MenuView.ProfileIcon;
            profile.AccessibleName = profile.Text;
            gearTip.SetToolTip(profile, profile.Text);

            profile.Enabled = profiles != null;
            profile.Click += delegate { OpenProfiles(); };
            var achievements = new PixelButton(Lang.Get("Достижения"), Color.FromArgb(148, 79, 14), 15);
            achievements.InlinePiece = (int)Kind.Queen;
            achievements.Click += delegate
            {
                if (progress == null || !progress.Available) return;
                using (var dialog = new AchievementsWindow(progress, options.DeveloperMode)) dialog.ShowDialog(this);
            };
            var checkers = new PixelButton(Lang.Get("Шашечная"), Color.FromArgb(112, 58, 173), 15);
            checkers.InlinePiece = (int)Kind.Pawn;
            checkers.Click += delegate
            {
                if (progress == null || !progress.Available) return;
                GameAudio.SetScene(MusicScene.Checkers);
                GameAudio.Play(AudioCue.ShopEnter);
                try
                {
                    using (var dialog = new CheckersWindow(progress, options.DeveloperMode, developerHero,
                        PixelDialog.ReadingSize(this, 1580, 922)))
                    {
                        dialog.ShowDialog(this);
                        if (options.DeveloperMode) developerHero = dialog.DeveloperHero;
                    }
                }
                finally { GameAudio.SetScene(MusicScene.Menu); }
            };
            gameControls = new Control[] { board, sidebar, treasury, history, piecePreview, rooms, strategyStrip, gear, book, gameMode, hint, resultBanner, developerWin, buffsButton, bagButton, relics, battleMotion };
            menu = new MenuView(resume, start, classic, exit, settings, guide, completed, profile, achievements, checkers);
            gearTip.SetToolTip(menu.AddLanguageButton(OpenLanguage, Lang.Get("Язык игры")), Lang.Get("Язык игры"));
            Controls.Add(menu);
            Controls.AddRange(new Control[] { resultBanner, developerWin });
            computer.Tick += delegate { ThinkComputer(); };
            clockTimer.Tick += delegate { UpdateClock(); };
            profileTimer.Tick += delegate { RecordPlayTime(false); };
            ApplyOptions();
            OpenMenu();
            Shown += async delegate
            {
                SetDisplay(options.Display);
                if (deferStorage)
                    await ShowLoading(Lang.Get("Загрузка игры…"), () => { LoadStorage(storage); UpdateMenuState(); }, true);
            };
        }

        private Task ShowLoading(string message, Action work, bool initial = false)
            => Transition(message, work, initial, false);

        private Task ChangeRound(Action work)
            => Transition(Lang.Get("Подготовка следующего боя…"), work, false, true);

        private async Task Transition(string message, Action work, bool initial, bool roundChange)
        {
            if (loading || IsDisposed) return;
            if (!Visible || (Opacity == 0 && !initial))
            {
                work();
                return;
            }
            loading = true;
            bool animate = HasGraphic(GraphicEffects.Transitions) && SystemInformation.IsMenuAnimationEnabled;
            try
            {
                using (var cover = new LoadingScreen(this, message, animate, initial, HasGraphic(GraphicEffects.Background)))
                {
                    cover.Show(this);
                    cover.Update();
                    if (initial && Opacity == 0) Opacity = 1;
                    if (animate && !(roundChange && cover.HoldFrame())) await cover.FadeTo(1);
                    if (IsDisposed) return;
                    work();
                    Refresh();
                    // Keep the board covered until every pending visit has been resolved.
                    if (!initial && !IsDisposed && Visible && playingRun && !menu.Visible &&
                        (run.PendingStrategy || run.PendingCouncil || run.PendingForge || run.PendingDecree!=Decree.None))
                    {
                        if (run.PendingStrategy) ChooseRunStrategy(cover);
                        if (!menu.Visible && run.PendingCouncil) ChooseCouncil(cover);
                        if (!menu.Visible && run.PendingForge) ChooseForge(cover);
                        while(!IsDisposed && !menu.Visible && run.PendingDecree!=Decree.None)
                        {
                            using var decree=new CrownWindow(run,PixelDialog.ReadingSize(this,1160,700),animate,
                                id=>run.ChooseDecree(id,PersistGame));
                            if(cover.Reveal(decree)!=DialogResult.OK) { OpenMenu(); break; }
                            RefreshView();
                        }
                    }
                    if (animate && !IsDisposed && Visible)
                    {
                        if (initial) await Task.Delay(110);
                        await cover.FadeTo(0);
                    }
                }
            }
            finally
            {
                loading = false;
                if (!IsDisposed && (board.Visible || shopView.Visible))
                {
                    ResumeClassicClock();
                    BeginPlayTime();
                    if (board.Visible && game != null && aiSearch == null && ((playingRun && run.ComputerTurn) || AiTurn)) computer.Start();
                }
            }
        }

        private void ChooseRunStrategy(LoadingScreen cover)
        {
            bool motion = HasGraphic(GraphicEffects.Transitions) && SystemInformation.IsMenuAnimationEnabled;
            using (var choice = new StrategyWindow(run, PixelDialog.ReadingSize(this, 1270, 720), motion, card =>
            {
                bool saved = run.ChooseStrategy(card, PersistGame);
                game = run.Game;
                return saved;
            }))
            {
                if (cover.Reveal(choice) != DialogResult.OK)
                {
                    OpenMenu();
                    return;
                }
            }
            inspectedGame = null;
            inspectedSquare = -1;
            RefreshView();
            BeginPlayTime();
        }

        private void ChooseCouncil(LoadingScreen cover)
        {
            var area = PixelDialog.FullArea(this);
            using var council = new CouncilWindow(run, area.Size, () =>
            {
                game = run.Game;
                return PersistGame();
            }) { StartPosition = FormStartPosition.Manual, Location = area.Location };
            var result = cover.Reveal(council);
            game = run.Game;
            inspectedGame = null;
            inspectedSquare = -1;
            if (result != DialogResult.OK)
            {
                OpenMenu();
                return;
            }
            RefreshView();
            GameAudio.Play(run.InShop ? AudioCue.ShopEnter : AudioCue.Round);
            BeginPlayTime();
        }

        private void ChooseForge(LoadingScreen cover)
        {
            var area = PixelDialog.FullArea(this);
            using (var forge = new ForgeWindow(run, area.Size, ranks =>
                {
                    bool saved = run.LeaveForge(PersistGame, ranks);
                    game = run.Game;
                    return saved;
                }, progress, options.DeveloperMode)
                { StartPosition = FormStartPosition.Manual, Location = area.Location })
            {
                if (cover.Reveal(forge) != DialogResult.OK)
                {
                    OpenMenu();
                    return;
                }
            }
            RefreshView();
            GameAudio.Play(AudioCue.Round);
            BeginPlayTime();
        }

        private void LoadStorage(GameSave save)
        {
            achievementToast.Clear();
            progress = currentProfile == null ? null : new ProfileProgress(currentProfile.Folder);
            activeSlot = null;
            run = null;
            game = null;
            playingRun = false;
            archive = save == null ? null : save.Archive();
            slots = save == null ? new SaveSlot[0] : Enumerable.Range(1, PlayerProfiles.SaveSlots)
                .Select(i => new SaveSlot(save.ForSlot(i), i == 1 ? save.LoadClassic() : null,
                    i == 2 ? save.ForRun().LoadRun() : null)).ToArray();
            foreach (var slot in slots)
                if ((slot.Classic != null && archive.Contains(slot.Classic.Id)) ||
                    (slot.Run != null && (archive.Contains(slot.Run.Id) ||
                        slot.Run.Finished && archive.Store(RunArchiveEntry(slot.Run))))) slot.ClearArchived();
        }

        private async void OpenProfiles()
        {
            if (profiles == null) return;
            RecordPlayTime(true);
            ProfileWindow.Open(this, profiles);
            if (currentProfile != profiles.Active)
            {
                await ShowLoading(Lang.Get("Загрузка профиля…"), () =>
                {
                    currentProfile = profiles.Active;
                    LoadStorage(currentProfile == null ? null : currentProfile.Storage);
                    playTimeFailed = false;
                    UpdateMenuState();
                });
            }
            UpdateMenuState();
        }

        private void BeginPlayTime()
        {
            if (loading || currentProfile == null || playSince.HasValue || (!board.Visible && !shopView.Visible) ||
                playingRun && (run.PendingStrategy || run.PendingForge || run.PendingCouncil)) return;
            playSince = clock.ElapsedMilliseconds;
            profileTimer.Start();
        }

        private void RecordPlayTime(bool stop)
        {
            if (currentProfile != null && (playSince.HasValue || stop))
            {
                long now = clock.ElapsedMilliseconds;
                playTimeFailed = !currentProfile.AddTime(playSince.HasValue ? now - playSince.Value : 0);
                if (playSince.HasValue) playSince = stop ? (long?)null : now;
            }
            if (stop) profileTimer.Stop();
        }

        protected override bool ProcessCmdKey(Keys keys)
        {
            if (loading) return true;
            if (keys == Keys.Escape && lanLobby != null)
            {
                GameAudio.Play(AudioCue.Button);
                lanLobby.Back();
                return true;
            }
            if (keys == Keys.Escape && (board.Visible || shopView.Visible))
            {
                GameAudio.Play(AudioCue.Button);
                PauseGame();
                return true;
            }
            if (keys != Keys.F11) return base.ProcessCmdKey(keys);
            GameAudio.Play(AudioCue.Button);
            options.Display = ViewOptions.NextDisplay(display);
            SetDisplay(options.Display);
            SaveOptions();
            return true;
        }

        private void OpenSettings()
        {
            var previousMusic = options.Music;
            using (var dialog = new SettingsWindow(options, ViewOptions.MusicFolder(optionsPath)))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                options = dialog.Selection();
            }
            ApplyOptions();
            SetDisplay(options.Display);
            SaveOptions();
            if (!optionsSaveFailed && optionsPath != null && previousMusic != options.Music)
                foreach (var track in previousMusic.Library)
                    if (track.Imported && !options.Music.Library.Any(entry => entry.Id == track.Id))
                        MusicTrack.RemoveFile(track.FilePath);
        }

        private void OpenLanguage(object sender, EventArgs e)
        {
            GameAudio.Play(AudioCue.Button);
            int selection = ActionWindow.Pick(this, Lang.Get("Язык игры"), null, Lang.Names, selected: Lang.CurrentIndex);
            if (selection < 0 || Lang.Codes[selection] == Lang.Code) return;
            string previous = options.Language;
            options.Language = Lang.Codes[selection];
            SaveOptions();
            if (optionsSaveFailed)
            {
                options.Language = previous;
                return;
            }
            NextLanguage = options.Language;
            Close();
        }

        private void OpenGuide()
        {
            OpenReference(() => GuideWindow.Open(this, playingRun && (board.Visible || shopView.Visible)));
        }

        private void OpenBuffs(RogueStrategy selected)
        {
            if (playingRun && run != null) OpenReference(() => BuffsWindow.Open(this, run, selected,
                progress != null && Progression.StrategyCap(progress.Upgrades).HasValue));
        }

        private void OpenReference(Action open)
        {
            var previousFocus = ActiveControl;
            bool recording = playSince.HasValue;
            RecordPlayTime(true);
            StopComputer();
            bool paused = PauseClassicClock();
            open();
            if (board.Visible) RefreshView();
            if (paused) ResumeClassicClock();
            if (recording) BeginPlayTime();
            if (previousFocus != null && previousFocus.CanFocus) previousFocus.Focus();
            if (runResultPending && board.Visible) FinishRunWhenReady();
        }

        private void ApplyOptions()
        {
            bool ambient = HasGraphic(GraphicEffects.Ambient);
            bool icons = HasGraphic(GraphicEffects.Icons);
            tutorialArrow.SetMotion(ambient);
            moveBudget.SetMotion(ambient);
            ledger.ApplyMotion();
            menu.SetGraphics(ambient, HasGraphic(GraphicEffects.Background), icons, HasGraphic(GraphicEffects.Transitions));
            board.SetOptions(options.Coordinates, options.MoveHints);
            board.SetEffects(HasGraphic(GraphicEffects.PieceMotion), HasGraphic(GraphicEffects.Battle));
            shopView.SetMotion(ambient);
            battleMotion.SetAmbient(ambient);
            if (!HasGraphic(GraphicEffects.Transitions)) opened = described = -1;
            if (!HasGraphic(GraphicEffects.Battle)) scored = rewarded = -1;
            relics.SetMotion(ambient);
            shopView.SetIcons(icons);
            rooms.SetMotion(ambient);
            if (!ambient && payoutPulse.Enabled)
            {
                transferTime = clock.ElapsedMilliseconds - TransferDuration;
                AnimateScore();
            }
            rooms.SetIcons(icons);
            bossBrief.SetIcons(icons);
            bossBrief.SetMotion(ambient);
            history.ApplyGraphicOptions();
            PlaceControls();
            if (backdrop != null) { backdrop.Dispose(); backdrop = null; }
            Invalidate(true);
            GameAudio.SetLevels(options.Audio);
            GameAudio.SetMusic(options.Music);
            if (run != null) run.DeveloperMode = options.DeveloperMode;
        }

        internal bool HasGraphic(GraphicEffects effect) { return (options.Graphics & effect) != 0; }

        internal void ToggleSound()
        {
            var live = GameAudio.Levels;
            options.Audio = options.Audio.WithMuted(!live.Muted);
            GameAudio.SetLevels(live.WithMuted(options.Audio.Muted));
            optionsSaveFailed = !options.Save(optionsPath);
        }

        private void SaveOptions()
        {
            optionsSaveFailed = !options.Save(optionsPath);
            if (menu.Visible) UpdateMenuState();
        }

        internal void SetDisplay(DisplayMode mode)
        {
            if (display == mode) return;
            if (display == DisplayMode.Windowed) windowBounds = Bounds;
            Application.SetDisplay(this, display, mode, windowBounds);
            display = mode;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel) return;
            if (loading && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; return; }
            bool recording = playSince.HasValue;
            RecordPlayTime(true);
            StopComputer();
            bool paused = PauseClassicClock();
            if (e.CloseReason == CloseReason.UserClosing && NextLanguage == null)
            {
                e.Cancel = !ActionConfirmationWindow.ConfirmExit(this, NetworkInProgress);
                if (e.Cancel)
                {
                    if (paused) ResumeClassicClock();
                    if (recording) BeginPlayTime();
                    if (board.Visible) RefreshView();
                }
            }
            if (!e.Cancel && network != null) network.Dispose();
        }

        private void PaintSidebar(object sender, PaintEventArgs e)
        {
            if (game == null || status.Width < 1) return;
            if (playingRun) { if (!run.InShop) PaintBattleStats(e.Graphics); return; }
            PaintClassicStats(e.Graphics);
        }

        private void PlaceControls()
        {
            int boardSize = game == null ? Position.ClassicSize : game.Position.Size;
            bool battle = playingRun && !run.InShop;
            ConfigureBattle(battle);
            if (battle)
            {
                PlaceBattle(boardSize);
                if (tutorial.Visible) RefreshTutorial();
                return;
            }
            if (playingRun && run.InShop)
            {
                shopView.Bounds = ClientRectangle;
                if (shopView.Tutorial.Visible) RefreshTutorial();
                return;
            }
            PlaceClassic(boardSize);
        }

        private void AnimateScore()
        {
            double elapsed = (clock.ElapsedMilliseconds - transferTime) / (double)TransferDuration;
            double pulse = Math.Sin(Math.PI * Math.Clamp(elapsed / .35, 0, 1));
            decimal multiply = (decimal)Math.Clamp((elapsed - .12) / .23, 0, 1);
            double t = Math.Clamp((elapsed - .43) / .57, 0, 1);
            decimal amount = transferGain * (decimal)(t * t * (3 - 2 * t));
            total.Text = Lang.Score(transferStart + amount);
            total.ForeColor = t > 0 && t < 1 ? DialogArt.Gold : Foreground;
            factor.ForeColor = elapsed < .43 ? DialogArt.Gold : DialogArt.Mint;
            ledger.ShowTransfer(transferBase + (transferGain - transferBase) * multiply - amount, true);
            ledger.SetPulse(pulse, Math.Sin(Math.PI * t));
            if (t >= 1 || !treasury.Visible)
            {
                payoutPulse.Stop();
                ledger.ShowTransfer(0, false);
                total.Text = Lang.Score(transferStart + transferGain);
            }
        }

        private void UpdatePayout()
        {
            bool start = payoutRun == run.Id && RoundFinished && scoredGame != game &&
                HasGraphic(GraphicEffects.Ambient) && SystemInformation.IsMenuAnimationEnabled;
            if (!RoundFinished || payoutRun != run.Id)
            {
                payoutPulse.Stop();
                factor.ForeColor = DialogArt.Mint;
                total.ForeColor = Foreground;
                ledger.SetPulse(0, 0);
            }
            payoutRun = run.Id;
            if (RoundFinished) scoredGame = game;
            if (start)
            {
                transferBase = run.RoundPoints;
                transferStart = run.PreviousPoints * run.ScoreMultiplier;
                transferGain = run.TotalPoints - transferStart;
                transferTime = clock.ElapsedMilliseconds;
                payoutPulse.Start();
            }
            if (payoutPulse.Enabled) AnimateScore();
        }

        internal Rectangle BoardFrameBounds => playingRun && !run.InShop ? battleFrame : classicFrame;

        private void LayoutPiecePreview()
        {
            if (!board.Visible) return;
            if (playingRun) { if (!run.InShop) LayoutBattleDetails(); return; }
            bossBrief.Hide();
            piecePreview.Visible = inspectedSquare >= 0;
            PlaceClassicDetails();
        }

        private bool CanArchive
        {
            get { return !playingRun && game != null && (network == null ? Classic != null && game.Finished :
                (game.Finished || !network.Connected) && network.Results.Rounds > 0); }
        }

        private bool CanContinueResult
        {
            get { return network == null || (network.MoreRounds ? network.Host : !CanArchive); }
        }


        internal void NewGame()
        {
            OpenSlot(0, false);
        }

        internal void SwitchSetup(int page)
        {
            void Open()
            {
                if (IsDisposed) return;
                if (lanLobby != null) { CloseLocalLobby(); OpenMenu(); }
                if (page == 0) ChooseRogueSetup();
                else if (page == 1) ChooseClassicMode();
                else ResumeSavedGame();
            }
            var context = System.Threading.SynchronizationContext.Current;
            if (context == null) Open();
            else context.Post(_ => Open(), null);
        }

        private async void ChooseClassicMode(LanSetupAction? networkAction = null)
        {
            int slot, minutes;
            AiLevel level;
            var area = PixelDialog.FullArea(this);
            using (var setup = new ClassicSetupWindow(slots, area.Size, networkAction))
            {
                setup.PlaceIn(area);
                if (setup.ShowDialog(this) != DialogResult.OK) return;
                if (setup.Mode == ClassicSetupMode.Lan)
                {
                    OpenLocalLobby(setup.NetworkSettings, setup.NetworkAddress);
                    return;
                }
                slot = setup.SlotIndex;
                minutes = setup.Minutes;
                level = setup.Level;
            }
            await ShowLoading(Lang.Get("Подготовка партии…"), () =>
            {
                if (lanLobby != null) CloseLocalLobby();
                OpenSlot(slot, false, minutes, level);
            });
        }

        private void OpenLocalLobby(LanSettings settings = null, IPAddress address = null)
        {
            if (lanLobby == null)
            {
                OpenMenu();
                lanLobby = new LanLobbyView();
                lanLobby.Closed += delegate { CloseLocalLobby(); OpenMenu(); };
                lanLobby.SetupRequested += action => ChooseClassicMode(action);
                lanLobby.MatchStarted += async delegate(NetworkMatch match)
                {
                    await ShowLoading(Lang.Get("Подготовка партии…"), () => { CloseLocalLobby(); StartNetworkMatch(match); });
                };
                Controls.Add(lanLobby);
                lanLobby.BringToFront();
                menu.Hide();
            }
            if (settings != null) lanLobby.CreateLobby(settings);
            else if (address != null) lanLobby.JoinLobby(address);
        }

        private void CloseLocalLobby()
        {
            var view = lanLobby;
            lanLobby = null;
            Controls.Remove(view);
            view.Dispose();
        }

        internal void StartNetworkMatch(NetworkMatch match)
        {
            network = match;
            activeSlot = null;
            game = match.Game;
            run = null;
            playingRun = false;
            match.Tick(clock.ElapsedMilliseconds);
            OpenGame();
            if (match.Connected) clockTimer.Start();
            GameAudio.Play(AudioCue.Round);
        }

        private async void ChooseRogueSetup()
        {
            var area = PixelDialog.FullArea(this);
            using (var setup = new RogueSetupWindow(slots, progress == null ? 1 : progress.UnlockedDifficulty,
                area.Size, options.DeveloperMode, progress == null ? 0 : progress.Upgrades,
                options.DeveloperMode ? (developerHero == HeroPath.None ? HeroPath.Defense : developerHero) :
                    progress == null ? HeroPath.None : progress.Hero,
                options.DeveloperMode ? Heroism.MaxLevel : progress == null ? 0 : progress.HeroLevel,
                progress == null ? 0 : progress.ForgeRanks))
            {
                setup.PlaceIn(area);
                while (!IsDisposed && setup.ShowDialog(this)==DialogResult.OK)
                {
                    bool started=false;
                    await ShowLoading(Lang.Get("Подготовка партии…"), () =>
                        started=StartConfiguredRogueSlot(setup.SlotIndex,setup.Difficulty,setup.Opponent,setup.Mutators));
                    if(started || IsDisposed) return;
                    setup.ReturnFromDraft();
                }
            }
        }

        internal DisplayMode Display => display;

        private async void ResumeSavedGame()
        {
            int index = SlotWindow.Pick(this, slots);
            UpdateMenuState();
            if (index < 0) return;
            await ShowLoading(Lang.Get("Загрузка партии…"), () => OpenSlot(index, null));
            if (!IsDisposed && playingRun && run.Finished) FinishRun();
            else OfferDifficultyAfterMove();
        }

        private int? ChooseTimeControl()
        {
            int choice = ActionWindow.Pick(this, Lang.Get("Таймер"), Lang.Get("Время каждому игроку."),
                new[] { Lang.Get("Без таймера"), Lang.Get("20 минут"), Lang.Get("15 минут"), Lang.Get("10 минут"), Lang.Get("5 минут") });
            return choice < 0 ? (int?)null : ClassicMatch.TimeControls[choice];
        }

        private void OpenSlot(int index, bool? startRogue, int minutes = 0, AiLevel level = AiLevel.None)
        {
            activeSlot = slots[index];
            if (startRogue.HasValue) activeSlot.Start(startRogue.Value, minutes, level,
                progress == null ? 0 : progress.Upgrades, progress == null ? HeroPath.None : progress.Hero,
                progress == null ? 0 : progress.HeroLevel);
            OpenActiveSlot(startRogue.HasValue);
        }

        private bool StartRogueSlot(int index, int difficulty, RogueAi opponent)
        {
            return StartConfiguredRogueSlot(index, difficulty, opponent, RunMutator.None);
        }

        private bool StartConfiguredRogueSlot(int index, int difficulty, RogueAi opponent, RunMutator mutators)
        {
            bool testing = options.DeveloperMode;
            var upgrades = testing ? (PermanentUpgrade)Progression.UpgradeMask : progress == null ? 0 : progress.Upgrades;
            var hero = testing ? (developerHero == HeroPath.None ? HeroPath.Defense : developerHero) : progress == null ? HeroPath.None : progress.Hero;
            int heroLevel = testing ? Heroism.MaxLevel : progress == null ? 0 : progress.HeroLevel;
            // Until the player confirms, both the selected slot and its disk copy stay intact.
            var pending=SaveSlot.CreateRun(upgrades,hero,heroLevel,difficulty,opponent,testing,mutators,0);
            if (loading && pending.DraftRoute)
            {
                using var reels=new ArmyReels(pending,PixelDialog.ReadingSize(this,940,680),
                    HasGraphic(GraphicEffects.Transitions) && SystemInformation.IsMenuAnimationEnabled,()=>true);
                if(reels.ShowDialog(this)!=DialogResult.OK) return false;
            }
            activeSlot = slots[index];
            activeSlot.Classic=null;
            activeSlot.Run=pending;
            OpenActiveSlot(true);
            return true;
        }

        private void OpenActiveSlot(bool started)
        {
            run = activeSlot.Run;
            if (run != null) run.DeveloperMode = options.DeveloperMode;
            game = activeSlot.Current;
            playingRun = run != null;
            PersistGame();
            OpenGame();
            if (playingRun && run.Finished) { if (!loading) FinishRun(); }
            else if (!playingRun || !run.PendingCouncil) GameAudio.Play(playingRun && run.InShop ? AudioCue.ShopEnter :
                started ? AudioCue.Round : AudioCue.Resume);
        }

        private void OpenGame()
        {
            ClearPremove();
            selected = -1;
            duckSelection = -1;
            inspectedGame = null;
            inspectedSquare = -1;
            heroPicking = false;
            contextSource = null;
            board.SetClassicPresentation(!playingRun);
            board.SetOrientation(network != null && network.LocalSide == -1);
            SuspendLayout();
            try
            {
                history.Visible = !playingRun;
                rooms.Visible = playingRun;
                gameMode.Visible = !playingRun;
                if (!playingRun)
                    gameMode.Text = network != null ? Lang.Get("Локальная сеть") :
                        Classic.Level == AiLevel.None ? Lang.Get("Классика") : Lang.Get("ИИ · ") + ChessAi.Name(Classic.Level);
                gear.Show();
                book.Show();
                PlaceControls();
                RefreshView();
                menu.Hide();
            }
            finally { ResumeLayout(false); }
            ResumeClassicClock();
            BeginPlayTime();
        }

        private void OpenMenu()
        {
            if (runResultPending && activeSlot?.Run == run && run.Finished && archive.Store(RunArchiveEntry(run)))
                activeSlot.ClearArchived();
            menu.Show();
            menu.BringToFront();
            ClearPremove();
            RecordPlayTime(true);
            runResultPending = false;
            StopComputer();
            PauseClassicClock();
            GameAudio.SetScene(MusicScene.Menu);
            if (network != null)
            {
                clockTimer.Stop();
                network.Dispose();
                network = null;
            }
            foreach (Control control in gameControls) control.Hide();
            shopView.Hide();
            shopView.ShowTutorial(null);
            tutorial.Hide();
            tutorialArrow.Hide();
            UpdateMenuState();
        }


        private void UpdateMenuState()
        {
            bool ready = slots.Length != 0;
            string warning = !ready ? Lang.Get("Создайте игровой профиль.")
                : profiles != null && !profiles.Available ? Lang.Get("Не удалось открыть профили.")
                : slots.Any(slot => slot.Failed) ? Lang.Get("Не удалось сохранить партию.")
                : playTimeFailed ? Lang.Get("Не удалось записать игровое время.")
                : optionsSaveFailed ? Lang.Get("Не удалось записать настройки.") : "";
            var occupied = slots.Where(slot => slot.Occupied).ToArray();
            var single = occupied.Length == 1 ? occupied[0] : null;
            string resumeText = single == null ? null : single.Title + " · " +
                Lang.Format("Раунд {0}", single.Run == null ? single.Classic.Round : single.Run.Round);
            menu.SetState(occupied.Length != 0, warning, ready, currentProfile == null ? null : currentProfile.Name,
                progress != null && progress.Available, resumeText);
            menu.UpdateLeaderboard(profiles, archive);
        }

        private bool PersistGame()
        {
            if (playingRun && run != null) RogueTutorial.CompleteOnVictory(run);
            if (activeSlot == null || (currentProfile != null && !System.IO.Directory.Exists(currentProfile.Folder)) || !activeSlot.Save())
                return false;
            ObserveProgress();
            return true;
        }

        private void ObserveProgress()
        {
            if (progress == null) return;
            var notice = progress.Observe(playingRun ? run.Game : game, playingRun ? run : null, ListeningSide);
            if (notice == null) return;
            foreach (var achievement in notice.Achievements) achievementToast.Push(achievement);
            if (notice.Tokens > 0) achievementToast.Push(notice.Tokens);
        }

        private ClassicMatch Classic { get { return activeSlot == null ? null : activeSlot.Classic; } }

        private int ListeningSide
        {
            get
            {
                if (network != null) return network.LocalSide;
                return playingRun || (Classic != null && Classic.Level != AiLevel.None) ? 1 : 0;
            }
        }

        private bool AiTurn
        {
            get { return Classic != null && Classic.Level != AiLevel.None && !game.Finished && game.Position.Side == -1; }
        }

        private void StopComputer()
        {
            computer.Stop();
            if (aiSearch == null) return;
            aiSearch.Cancel();
            aiSearch = null;
        }

        private async void ThinkComputer()
        {
            computer.Stop();
            if (loading || menu.Visible || !board.Visible) return;
            if (playingRun && run.Finished) { FinishRunWhenReady(); return; }
            if (board.DuckAnimating) { computer.Start(); return; }
            bool rogueTurn = playingRun && run.ComputerTurn;
            if (rogueTurn && game.DuckTurn == 0 && run.Opponent == RogueAi.Automatic && run.Threat < 2 && !run.IsBoss)
            { PlayMove(run.ChooseDefense()); return; }
            if ((!rogueTurn && !AiTurn) || aiSearch != null) return;
            var request = new CancellationTokenSource();
            var position = game.Position;
            var opponent = rogueTurn ? run.Opponent : RogueAi.Automatic;
            AiLevel level = rogueTurn ? (run.IsBoss || run.Threat >= 3 ? AiLevel.Hard : AiLevel.Normal) : Classic.Level;
            aiSearch = request;
            try
            {
                if (rogueTurn && game.DuckTurn == -1)
                {
                    var action = await Task.Run(() => RogueRun.ChooseBlackDuck(position), request.Token);
                    if (aiSearch == request && !IsDisposed && board.Visible && game.Position == position && run.ComputerTurn)
                        CompleteDuckAction(action.From, action.To);
                    return;
                }
                Move move = await Task.Run(() => opponent == RogueAi.Automatic ? ChessAi.Choose(position, level, request.Token)
                    : ChessAi.ChooseRogue(position, opponent, request.Token), request.Token);
                if (aiSearch == request && !IsDisposed && board.Visible && game.Position == position &&
                    (rogueTurn ? playingRun && run.ComputerTurn : AiTurn))
                    PlayMove(move);
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (aiSearch == request)
                {
                    aiSearch = null;
                    if (board.Visible && !loading && (playingRun && run.ComputerTurn || AiTurn)) computer.Start();
                }
                request.Dispose();
            }
        }

        private void ResumeClassicClock()
        {
            if (loading || Classic == null || !board.Visible) return;
            Classic.Resume(clock.ElapsedMilliseconds);
            if (Classic.Tracking) clockTimer.Start();
            UpdateClockLabels();
        }

        private bool PauseClassicClock()
        {
            if (Classic == null || !Classic.Tracking) return false;
            clockTimer.Stop();
            if (Classic.Pause(clock.ElapsedMilliseconds)) FinishOnTime();
            else
            {
                UpdateClockLabels();
                PersistGame();
            }
            return true;
        }

        private void UpdateClock()
        {
            if (network != null)
            {
                UpdateNetwork(null, false);
                return;
            }
            if (Classic == null || !Classic.Tracking) return;
            if (Classic.Update(clock.ElapsedMilliseconds)) FinishOnTime();
            else UpdateClockLabels();
        }

        private void UpdateClockLabels()
        {
            var match = Classic;
            if (match == null && network == null) return;
            bool timed = network != null ? network.Minutes > 0 : match.Timed;
            long now = clock.ElapsedMilliseconds;
            bool running = network != null ? network.Connected && timed : match.Running;
            long whiteTime = timed ? (network != null ? network.TimeFor(1, now) : match.WhiteTime) : 0;
            long blackTime = timed ? (network != null ? network.TimeFor(-1, now) : match.BlackTime) : 0;
            string white = timed ? ClassicMatch.ClockText(whiteTime) : "—";
            string black = timed ? ClassicMatch.ClockText(blackTime) : "—";
            if (whiteClock.Text != white) whiteClock.Text = white;
            if (blackClock.Text != black) blackClock.Text = black;
            Color clockColor(int side, long time) => running && !game.Finished && game.Position.Side == side
                ? time <= 10000 ? Royal.Rose : BattleArt.Mint : BattleArt.Ink;
            whiteClock.ForeColor = clockColor(1, whiteTime);
            blackClock.ForeColor = clockColor(-1, blackTime);
            if (clockWarningGame != game)
            {
                clockWarningGame = game;
                clockWarnings = 0;
            }
            int side = game.Position.Side;
            long remaining = side == 1 ? whiteTime : blackTime;
            int warning = side == 1 ? 1 : 2;
            if (running && !game.Finished && remaining > 0 && remaining <= 10000 && (clockWarnings & warning) == 0 &&
                (ListeningSide == 0 || ListeningSide == side))
            {
                clockWarnings |= warning;
                GameAudio.Play(AudioCue.TimeLow);
            }
        }

        private bool NetworkInProgress { get { return network != null && network.Connected && (!game.Finished || network.MoreRounds); } }

        private void UpdateNetwork(Move? move, bool resign)
        {
            int played = game.Moves.Count;
            bool finished = game.Finished, connected = network.Connected, pending = network.WaitingForConfirmation;
            long now = clock.ElapsedMilliseconds;
            if (move.HasValue) network.Play(move.Value, now);
            else if (resign) network.Resign(now);
            else network.Tick(now);
            if (game != network.Game)
            {
                game = network.Game;
                board.SetOrientation(network.LocalSide == -1);
                GameAudio.Play(AudioCue.Round);
                FinishTurn();
                return;
            }
            int outcomeDelay = 0;
            for (int ply = played; ply < game.Moves.Count; ply++) outcomeDelay = PlayMoveSound(ply, (ply - played) * 120);
            if ((!finished && game.Finished) || played != game.Moves.Count) PlayTurnOutcome(outcomeDelay);
            if (connected && !network.Connected)
                GameAudio.Play(AudioCue.Disconnected, !finished && game.Finished ? outcomeDelay + 450 : outcomeDelay);

            if (played != game.Moves.Count || finished != game.Finished || connected != network.Connected ||
                pending != network.WaitingForConfirmation)
            {
                if (promotionDialog != null && (game.Finished || !network.Connected))
                    promotionDialog.DialogResult = DialogResult.Cancel;
                FinishTurn();
            }
            else UpdateClockLabels();
            if (!network.Connected) clockTimer.Stop();
        }

        private void FinishOnTime()
        {
            clockTimer.Stop();
            if (promotionDialog != null) promotionDialog.DialogResult = DialogResult.Cancel;
            PlayTurnOutcome();
            FinishTurn();
        }

        private void FinishTurn()
        {
            selected = -1;
            duckSelection = -1;
            heroPicking = false;
            if (playingRun && game.Moves.Count > 0 &&
                (run.TutorialLesson == RogueTutorial.First || run.TutorialLesson == RogueTutorial.SelectPiece))
                run.TutorialLesson = RogueTutorial.Capture;
            if (Classic != null && game.Finished)
            {
                StopComputer();
                Classic.Pause(clock.ElapsedMilliseconds);
                clockTimer.Stop();
            }
            bool saved = network != null || PersistGame();
            if (network != null) ObserveProgress();
            RefreshView();
            if (!saved) status.Text = Lang.Get("Не удалось сохранить партию.");
            if (TryPremove()) return;
            OfferDifficultyAfterMove();
            if (playingRun && run.Finished)
            {
                // Esc or closing the window can interrupt the score animation. Keep the slot until the archive is safe.
                archive.Store(RunArchiveEntry(run));
                runResultPending = true;
                showResultUntil = clock.ElapsedMilliseconds + (payoutPulse.Enabled ? TransferDuration + 120 : 1400);
                FinishRunWhenReady();
                return;
            }
            if (RoundFinished || (!playingRun && game.Finished))
            {
                if (CanContinueResult) nextRound.Focus();
                else if (CanArchive) archiveRound.Focus();
            }
        }

        private void WinForTesting()
        {
            if (!options.DeveloperMode || network != null || loading || !board.Visible || game.Finished || RoundFinished ||
                playingRun && (run.PendingStrategy || run.PendingForge || run.PendingCouncil)) return;
            StopComputer();
            game.WinForTesting();
            PlayTurnOutcome();
            FinishTurn();
        }

        private void PlayMove(Move move)
        {
            if (playingRun && (run.PendingStrategy || run.PendingForge || run.PendingCouncil)) return;
            if (network != null) { UpdateNetwork(move, false); return; }
            UpdateClock();
            if (game.Finished) return;
            int ply = game.Moves.Count;
            game.Play(move);
            if (game.Moves.Count == ply) return;
            int delay = PlayMoveSound(ply);
            PlayTurnOutcome(delay);
            FinishTurn();
        }

        private int PlayMoveSound(int ply, int start = 0)
        {
            Move move = game.Moves[ply];
            int side = game.BeforeMoves[ply].Side;
            AudioCue action = AudioCue.Move;
            if (game.CapturingMoves[ply])
                action = ListeningSide == -side ? AudioCue.PieceLost :
                    move.Special == Special.EnPassant ? AudioCue.EnPassant : AudioCue.Capture;
            else if (move.Special == Special.CastleShort || move.Special == Special.CastleLong) action = AudioCue.Castle;
            GameAudio.Play(action, start);
            int delay = start + (action == AudioCue.Move ? 95 : 175);
            if (move.Special == Special.HeroAttack) { GameAudio.Play(AudioCue.HeroAttack, delay); delay += 240; }
            if (move.Promotion != Kind.None) { GameAudio.Play(AudioCue.Promotion, delay); delay += 230; }
            if (playingRun && game.Position.BonusSquare >= 0 && run.Outcome == RoundOutcome.None)
            {
                GameAudio.Play(AudioCue.BonusMove, delay);
                delay += 160;
            }
            return delay;
        }

        private void PlayTurnOutcome(int delay = 0)
        {
            if (playingRun && run.Outcome != RoundOutcome.None)
            {
                GameAudio.Play(run.Outcome == RoundOutcome.Win ? AudioCue.Win
                    : run.Outcome == RoundOutcome.Stalemate ? AudioCue.Stalemate : AudioCue.Loss, delay);
                if (run.Lives < run.LivesBeforeRound) GameAudio.Play(AudioCue.LifeLost, delay + 530);
            }
            else if (game.Finished)
            {
                int side = ListeningSide;
                bool lost = side == -game.Winner || game.CheaterWon || (side == 0 && (game.Resigned || game.TimedOut));
                GameAudio.Play(game.Winner == 0 ? AudioCue.Stalemate : lost ? AudioCue.Loss : AudioCue.Win, delay);
            }
            else if (game.Check) GameAudio.Play(AudioCue.Check, delay);
        }

        private void StartNextRound() => ContinueRound(false);

        private async void ContinueRound(bool visitShop)
        {
            if (loading || visitShop && (!playingRun || !run.CanVisitShop)) return;
            if (network != null)
            {
                if (network.MoreRounds)
                {
                    if (network.Host) { network.NextRound(clock.ElapsedMilliseconds); UpdateNetwork(null, false); }
                }
                else OpenLocalLobby();
                return;
            }
            if (playingRun)
            {
                if (run.Finished) { FinishRun(); return; }
                if (run.Outcome == RoundOutcome.None) return;
                if (RogueTutorial.Current(run) == RogueTutorial.BossResult)
                    AdvanceTutorial(false);
                if (progress != null && progress.OwesBossReward(run) && (!PersistGame() || progress.OwesBossReward(run)))
                {
                    GameAudio.Play(AudioCue.Invalid);
                    status.Text = Lang.Get("Награда\nне записана");
                    return;
                }
                if (!visitShop && CanOfferDifficulty())
                {
                    int tier = progress.UnlockedDifficulty;
                    DialogResult choice = DifficultyUnlockWindow.Pick(this, tier);
                    if (choice != DialogResult.Yes && choice != DialogResult.No) return;
                    if (choice == DialogResult.Yes)
                    {
                    if (!archive.Store(RunArchiveEntry(run)))
                        {
                            GameAudio.Play(AudioCue.Invalid);
                            ActionConfirmationWindow.ShowMatchEndError(this, Lang.Get("Архив недоступен. Можно повторить сохранение."));
                            return;
                        }
                        int index = Array.IndexOf(slots, activeSlot);
                        var opponent = run.Opponent;
                        bool started=false;
                        await ShowLoading(Lang.Get("Подготовка партии…"), () => started=StartRogueSlot(index, tier, opponent));
                        if(!started && !IsDisposed) { OpenMenu(); ChooseRogueSetup(); }
                        return;
                    }
                }
                await ChangeRound(() =>
                {
                    if (visitShop)
                    {
                        if (!activeSlot.VisitShop())
                        {
                            GameAudio.Play(AudioCue.Invalid);
                            ActionConfirmationWindow.ShowMatchEndError(this, Lang.Get("Не удалось сохранить вход в лавку."));
                            return;
                        }
                        run = activeSlot.Run;
                    }
                    else run.Advance();
                    game = run.Game;
                    if (!run.PendingForge && !run.PendingCouncil) GameAudio.Play(run.InShop ? AudioCue.ShopEnter : AudioCue.Round);
                    FinishTurn();
                });
            }
            else
            {
                if (!game.Finished || archive.Contains(Classic.Id)) return;
                int? minutes = ChooseTimeControl();
                if (!minutes.HasValue) return;
                await ChangeRound(() =>
                {
                    activeSlot.Classic = Classic.NextRound(minutes.Value);
                    game = Classic.Game;
                    GameAudio.Play(AudioCue.Round);
                    FinishTurn();
                });
            }
        }

        private bool CanOfferDifficulty()
        { return playingRun && progress != null && progress.OffersDifficulty(run); }

        private async void OfferDifficultyAfterMove()
        {
            if (loading || !Visible || Opacity == 0 || run?.DraftRoute == true || !CanOfferDifficulty() || offeredDifficultyRun == run.Id) return;
            offeredDifficultyRun = run.Id;
            await Task.Delay(payoutPulse.Enabled ? TransferDuration + 150 : 1250);
            if (!IsDisposed && !loading && board.Visible && OwnedForms.All(form => form is AchievementToast.Popup) && CanOfferDifficulty() &&
                offeredDifficultyRun == run.Id)
                StartNextRound();
        }

        private void OpenBazaar(int page)
        {
            if (loading || !playingRun || run?.DraftRoute!=true || run.PendingCouncil || run.PendingForge ||
                run.PendingStrategy || run.ComputerTurn || board.Animating || board.DuckAnimating) return;
            OpenReference(() =>
            {
                using var bazaar = new BazaarWindow(run, PixelDialog.ReadingSize(this,1320,800),
                    page, PersistGame, RefreshShopStock);
                if (bazaar.ShowDialog(this)==DialogResult.OK && !run.InShop)
                {
                    ClearPremove();
                    heroPicking=false;
                    selected=inspectedSquare=-1;
                    inspectedGame=null;
                }
                if (run.InShop) shopView.ShowRun(run);
            });
        }

        private void BuyShopOffer(ShopOffer offer)
        {
            if (!playingRun || !run.CanBuy(offer)) return;
            int choice = -1;
            if (offer.RequiresChoice)
            {
                var picked = shopView.Choice;
                if (!picked.HasValue) return;
                choice = picked.Value;
            }
            int before = run.Coins;
            bool bought = run.Buy(offer, PersistGame, choice);
            GameAudio.Play(bought ? AudioCue.Purchase : AudioCue.Invalid);
            shopView.ShowRun(run);
            if (bought) shopView.Exchange(offer,before-run.Coins);
            shopView.ShowNotice(bought ? Lang.Get("Куплено") : Lang.Get("Сохранить покупку не удалось."));
        }

        private void RefreshShopStock()
        {
            if (!playingRun || !run.CanRefreshShop) return;
            int before = run.Coins;
            bool refreshed = run.RefreshShop(PersistGame, shopView.Reserved);
            GameAudio.Play(refreshed ? AudioCue.Purchase : AudioCue.Invalid);
            shopView.ShowRun(run);
            if (refreshed) shopView.Exchange(null,before-run.Coins);
            shopView.ShowNotice(Lang.Get(refreshed ? "Ассортимент обновлён." : "Не удалось сохранить обновление лавки."));
        }

        private void LeaveShop()
        {
            if (!playingRun || !run.InShop) return;
            if (!run.LeaveShop(PersistGame))
            {
                GameAudio.Play(AudioCue.Invalid);
                shopView.ShowNotice(Lang.Get("Записать следующий бой не удалось."));
                return;
            }
            game = run.Game;
            if (!run.PendingForge) GameAudio.Play(AudioCue.Round);
            FinishTurn();
        }

        private void FinishRunWhenReady()
        {
            if (board.Animating || payoutPulse.Enabled || clock.ElapsedMilliseconds < showResultUntil) computer.Start();
            else FinishRun();
        }

        private void FinishRun()
        {
            runResultPending = false;
            ArchiveEntry entry;
            string error = CommitRunArchive(out entry);
            if (error == null)
            {
                OpenMenu();
                activeSlot = null;
            }
            else GameAudio.Play(AudioCue.Invalid);
            string outcome = run.OutOfMoves ? Lang.Get("Закончились ходы.") : game.Result ?? RogueRun.OutcomeLabel(run.Outcome);
            MatchResultsWindow.Summary(this, entry, error ?? Lang.Format("Последний бой · {0}", outcome));
        }

        internal string CommitRunArchive(out ArchiveEntry entry)
        {
            entry = null;
            if (!playingRun || !run.Finished) return Lang.Get("Забег ещё продолжается.");
            entry = RunArchiveEntry(run);
            if (!archive.Store(entry)) return Lang.Get("Архив недоступен. Можно повторить сохранение.");
            if (!activeSlot.ClearArchived()) return Lang.Get("Итоги записаны. Слот пока не освобождён.");
            return null;
        }

        private static ArchiveEntry RunArchiveEntry(RogueRun run)
        {
            return new ArchiveEntry(run.Id, DateTime.UtcNow, run.Results, run.HistoryIncomplete,
                run.UsedDeveloperMode || run.Game.DeveloperWin);
        }

        private void ArchiveMatch()
        {
            if (!CanArchive) return;
            string warning = network == null
                ? Lang.Get("Продолжить эту партию будет нельзя.\nСлот освободится, итоги сохранятся.")
                : Lang.Get("Сетевая серия будет закрыта.\nСохранятся итоги завершённых раундов.");
            if (!ActionConfirmationWindow.ConfirmMatchEnd(this, warning) || !CanArchive) return;
            ArchiveEntry entry;
            string error = CommitArchive(out entry);
            if (error != null)
            {
                GameAudio.Play(AudioCue.Invalid);
                ActionConfirmationWindow.ShowMatchEndError(this, error);
                return;
            }
            OpenMenu();
            activeSlot = null;
            MatchResultsWindow.Summary(this, entry);
        }

        internal string CommitArchive(out ArchiveEntry entry)
        {
            entry = null;
            if (!CanArchive) return Lang.Get("Сначала завершите раунд.");
            var match = Classic;
            entry = network != null
                ? new ArchiveEntry(network.Id, DateTime.UtcNow, network.Results, -1)
                : new ArchiveEntry(match.Id, DateTime.UtcNow, match.Results, (int)match.Level, match.HistoryIncomplete);
            if (!archive.Store(entry)) return Lang.Get("Не удалось сохранить итоги.\nПартию можно завершить позже.");
            if (network == null && !activeSlot.ClearArchived())
                return Lang.Get("Итоги сохранены. Слот не удалось освободить.\nПовторите завершение позже.");
            return null;
        }

        private async void PauseGame()
        {
            if (loading) return;
            var previousFocus = ActiveControl;
            bool recording = playSince.HasValue;
            RecordPlayTime(true);
            StopComputer();
            PauseClassicClock();
            GameAudio.Play(AudioCue.Pause);
            try
            {
                using (var dim = PixelDialog.Dim(this))
                {
                    while (true)
                    {
                        var action = PauseWindow.Pick(this, !shopView.Visible && !RoundFinished && !game.Finished &&
                                (network == null || network.CanResign), null);
                        switch (action)
                        {
                            case PauseAction.MainMenu:
                            if (NetworkInProgress && !ActionConfirmationWindow.ConfirmLeaveNetwork(this))
                                    continue;
                                await ShowLoading(Lang.Get("Загрузка главного меню…"), () =>
                                {
                                    if (dim != null) dim.Dispose();
                                    OpenMenu();
                                });
                                return;
                            case PauseAction.Resign: ConfirmResignation(); return;
                            case PauseAction.Settings: OpenSettings(); continue;
                            case PauseAction.Guide: OpenGuide(); continue;
                            case PauseAction.Exit: Close(); return;
                            default: GameAudio.Play(AudioCue.Resume); return;
                        }
                    }
                }
            }
            finally
            {
                if (!IsDisposed && (board.Visible || shopView.Visible))
                {
                    RefreshView();
                    if (previousFocus != null && previousFocus.CanFocus) previousFocus.Focus();
                    ResumeClassicClock();
                    if (recording) BeginPlayTime();
                    if (runResultPending) FinishRunWhenReady();
                }
            }
        }

        private void ConfirmResignation()
        {
            if (shopView.Visible || RoundFinished || game.Finished || (network != null && !network.CanResign)) return;
            int surrendering = network != null ? network.LocalSide : Classic != null && Classic.Level != AiLevel.None ? 1 : game.Position.Side;
            string message = playingRun ? Lang.Get("Сдача засчитается как поражение.\nЕсли жизней не останется, забег завершится.")
                : Game.ColorName(surrendering) + Lang.Get(" сдаются.\nСоперник выиграет партию.");
            if (!ActionConfirmationWindow.ConfirmResignation(this, message)) return;
            if (network != null) { UpdateNetwork(null, true); return; }
            game.Resign(playingRun ? 1 : surrendering);
            PlayTurnOutcome();
            FinishTurn();
        }

        private void RefreshView()
        {
            bool shopping = playingRun && run.InShop;
            var scene = !playingRun ? MusicScene.Classic : shopping ? MusicScene.Shop : run.IsBoss ? MusicScene.Boss : MusicScene.Rogue;
            GameAudio.SetScene(scene);
            if (visualScene != scene)
            {
                visualScene = scene;
                if (backdrop != null) backdrop.Dispose();
                backdrop = null;
                Invalidate(true);
            }
            if (shopView.Visible != shopping && !menu.Visible) PlaceControls();
            shopView.Visible = shopping;
            if (shopping || !playingRun) battleMotion.Hide();
            relics.Visible = playingRun && !shopping;
            if (relics.Visible) relics.Bind(run);
            gear.AccessibleName = Lang.Get(playingRun ? "Настройки" : "Меню партии (Esc)");
            gearTip.SetToolTip(gear, relics.Visible ? "" : gear.AccessibleName);
            gearTip.SetToolTip(book, relics.Visible ? "" : Lang.Get("Справочник"));
            gear.Visible = book.Visible = !shopping;
            buffsButton.Visible = playingRun && !shopping;
            bagButton.Visible = buffsButton.Visible && run.DraftRoute;
            if (bagButton.Visible)
            {
                bagButton.Enabled = !run.ComputerTurn && !RoundFinished;
                bagButton.Text = Lang.Format("Сумка · {0}",run.Bag.Count);
                bagButton.AccessibleName = bagButton.Text;
                gearTip.SetToolTip(bagButton,Lang.Format("Кубики · {0}/3 за бой",run.UsedDice.Count));
            }
            strategyStrip.ShowRun(playingRun && !shopping ? run : null);
            board.Visible = sidebar.Visible = !shopping;
            board.Enabled = !playingRun || !run.PendingStrategy && !run.PendingForge && !run.PendingCouncil;
            shopView.Enabled = !playingRun || !run.PendingStrategy && !run.PendingCouncil;
            developerWin.Visible = options.DeveloperMode && network == null && !shopping && !game.Finished && !RoundFinished &&
                (!playingRun || !run.PendingStrategy && !run.PendingForge && !run.PendingCouncil);
            if (developerWin.Visible) developerWin.BringToFront();
            RefreshResultBanner(shopping);
            treasury.Visible = playingRun && !shopping;
            if (shopping)
            {
                piecePreview.Hide();
                shopView.ShowRun(run);
                RefreshTutorial();
                return;
            }
            boardVisibility = playingRun && !run.Revealed && run.RoyalFog ?
                game.Position.WhiteVisibility(game.DuckTurn == -1 ? game.Position.LegalMoves() : game.Legal) : null;
            status.Text = RoundFinished ? Lang.Get("Раунд завершён") :
                game.Result ?? Game.ColorName(game.Position.Side) + Lang.Get(" ходят") + (game.Check ? Lang.Get(" · шах") : "");
            if (playingRun && !RoundFinished && game.DuckTurn != 0)
                status.Text = Game.ColorName(game.DuckTurn) + " · " + Lang.Get("ход утки");
            if (playingRun && run.Finished) status.Text = Lang.Get("Забег завершён");

            if (playingRun && game.Position.QuietStep) status.Text = Lang.Get("Бесплатный ход без взятия");
            if (network != null && !network.Connected && !game.Finished) status.Text = Lang.Get("Связь потеряна");
            hint.Text = "";
            score.Visible = !playingRun;
            score.Text = network == null ? game.WhitePoints + " / " + game.BlackPoints : network.HostScore + " / " + network.GuestScore;
            roundValue.Text = playingRun ? run.Round.ToString() : network != null ? network.Round + " / " + network.Rounds : Classic.Round.ToString();
            moveValue.Text = playingRun ? RogueDifficulty.Name(run.Difficulty) :
                (game.Finished ? Math.Max(1, (game.Moves.Count + 1) / 2) : game.Moves.Count / 2 + 1).ToString();
            moveBudget.Visible = playingRun;
            lives.Visible = playingRun;
            whiteClock.Visible = blackClock.Visible = !playingRun;
            roundCard.Visible = !playingRun && (game.Finished || network != null && !network.Connected);
            if (!playingRun && nextRound.Parent != roundCard)
            {
                roundCard.Controls.Add(nextRound);
                ((PixelButton)nextRound).BattleFace = BattleArt.Gold;
            }
            nextRound.Visible = CanContinueResult && (!playingRun || RoundFinished);
            archiveRound.Visible = CanArchive;
            nextRound.Text = playingRun ? (run.Finished ? Lang.Get("Итоги забега") : CanOfferDifficulty() ? Lang.Get("Новая сложность") :
                run.CouncilNext ? Lang.Get("В Совет короны") :
                run.ShopBeforeNextRound ? Lang.Get("В торговую лавку") : run.ForgeBeforeNextRound ? Lang.Get("В закалочную") :
                Lang.Get("Начать следующий раунд")) :
                network != null && !network.MoreRounds ? Lang.Get("К списку лобби") : Lang.Get("Ещё раунд");
            resultBanner.OfferShop(playingRun && RoundFinished ? run : null);
            resultBanner.SetAction(playingRun && RoundFinished ? nextRound : null,
                playingRun && RoundFinished ? run.RoundPoints : 0,
                playingRun ? run.ScoreMultiplier : 1, playingRun && RoundFinished ? run.RoundReward : 0);
            if (playingRun)
            {
                lives.UpdateLives(run.Lives, run.DeveloperMode, run.MaxHealth, run.ExtraHeart);
                gearTip.SetToolTip(lives, lives.AccessibleDescription + "\n" + Lang.Get("Поражение или два пата подряд отнимают одну жизнь."));
                moveBudget.UpdateRun(run);
                gearTip.SetToolTip(moveBudget,moveBudget.AccessibleDescription);
                if (run.IsBoss && !RoundFinished) bossBrief.ShowBoss(run.BossNumber, run.DeveloperLoadout,run);
                total.Text = Lang.Score(run.TotalPoints);
                factor.Text = "× " + run.ScoreMultiplier.ToString("0.####", Lang.Culture);
                factor.AccessibleName = factorHeading.Text + " " + factor.Text;
                coins.Text = run.DeveloperMode ? "∞" : run.TotalCoins.ToString();
                endRound.Enabled = !RoundFinished && !run.ComputerTurn && !run.PendingStrategy && !run.PendingForge && !run.PendingCouncil;
                ledger.UpdateScore(run);
                UpdateCourtButton();
                TrackBattle();
                UpdatePayout();
                gearTip.SetToolTip(moveValue, RogueDifficulty.AiName(run.Opponent));
                rooms.ShowRound(run.Room, RoundFinished, run.IsBoss, forgeUnlocked: run.ForgeUnlocked, forging: run.PendingForge, battle: run.Round, draft: run.DraftRoute, council: run.CouncilLevel);
            }
            else
            {
                status.ForeColor = network is { Connected: false } || game.Check ? Royal.Rose : game.Finished ? BattleArt.Gold : BattleArt.Mint;
                hint.Text = network == null ? (Classic.Timed ? Classic.Minutes + Lang.Get(" мин") + "  ·  " + Lang.Get("Время на игрока") : Lang.Get("Без таймера")) :
                    (network.LocalSide == 1 ? Lang.Get("Вы играете белыми") : Lang.Get("Вы играете чёрными")) + "\n" +
                    (network.WaitingForConfirmation ? Lang.Get("Ждём подтверждения") : network.CanMove ? Lang.Get("Ваш ход") : Lang.Get("Ход соперника"));
                resultTitle.Text = network == null ? (game.Finished ? Lang.Get("Раунд завершён") : "") :
                    network.MoreRounds ? (network.Host ? Lang.Get("Раунд завершён") : Lang.Get("Ждём хоста")) :
                    game.Finished && network.Round == network.Rounds ? Lang.Get("Серия завершена") : Lang.Get("Партия прервана");
                history.UpdateHistory(game);
                UpdateClockLabels();
            }
            bool duckTurn = playingRun && !RoundFinished && game.DuckTurn == 1;
            heroAction.Visible = duckAction.Visible = playingRun;
            heroAction.Enabled = false;
            heroAction.AccessibleDescription = "";
            heroAction.Text = Lang.Get("Способность короля");
            duckAction.Enabled = duckTurn;
            duckAction.Text = Lang.Get("Передвинуть утку");
            duckAction.AccessibleDescription = Lang.Get("После хода выберите утку и свободную клетку. Доступно в боях с утками.");
            if (duckTurn)
            {
                var ducks = Enumerable.Range(0, game.Position.SquareCount).Where(square => game.Position.ObstacleAt(square) == Obstacle.Duck).ToArray();
                if (ducks.Length == 1) duckSelection = ducks[0];
                status.Text = Lang.Get(duckSelection < 0 ? "Выбери утку" : "Выбери клетку");
                duckAction.AccessibleDescription = Lang.Get(duckSelection < 0 ? "Выбери утку на доске." :
                    boardVisibility == null ? "Выбери подсвеченную клетку для утки." : "В тумане клетка проверяется при выборе.");
                duckAction.Text = Lang.Get("Оставить уток");
            }
            if (playingRun && run.Hero != HeroPath.None)
            {
                heroAction.Text = Heroism.Ability(run.Hero);
                if (!RoundFinished && !run.PendingCouncil && game.DuckTurn == 0) RefreshHero();
            }
            hint.Visible = !playingRun && !roundCard.Visible && !developerWin.Visible && hint.Text.Length > 0;
            board.SetRogueMarks(playingRun ? (Func<int, RogueMark[]>)run.PieceMarks : null);
            board.SetHeroTargets(heroPicking);
            bool[] duckTargets = duckTurn && duckSelection >= 0 ? Enumerable.Range(0, game.Position.SquareCount)
                .Select(square => (boardVisibility == null || boardVisibility[square]) &&
                    game.Position.MoveDuck(duckSelection, square) != null).ToArray() : null;
            board.SetMutatorView(boardVisibility, playingRun && !run.Revealed && run.RoyalMask, duckTurn ? duckSelection : -1, duckTargets);
            UpdatePiecePreview();
            board.ShowPosition(game, selected, AvailableMoves());
            sidebar.Invalidate();
            treasury.Invalidate();
            RefreshTutorial();
            if (!loading && board.Visible && aiSearch == null && ((playingRun && run.ComputerTurn) || AiTurn)) computer.Start();
        }

        private void RefreshResultBanner(bool shopping)
        {
            bool finished = !shopping && (playingRun ? RoundFinished : game.Finished);
            rooms.Visible = playingRun && !shopping;
            gameMode.Visible = !playingRun;
            if (!finished) { resultBanner.Hide(); return; }

            string caption, detail;
            RoundOutcome tone;
            if (game.Stalemate && (!playingRun || run.Outcome == RoundOutcome.Stalemate))
            {
                caption = Lang.Get("Пат");
                detail = playingRun && run.PendingStalemate ? Lang.Get("Один пат из двух · жизнь сохранена") :
                    playingRun && run.Lives < run.LivesBeforeRound ? Lang.Get("Два пата подряд · потеряна жизнь") :
                    Lang.Get("Ходов нет, шаха нет.");
                tone = RoundOutcome.Stalemate;
            }
            else if (playingRun)
            {
                tone = run.Outcome;
                caption = run.IsBoss && run.WonRound ? Lang.Get("Босс повержен") : RogueRun.OutcomeLabel(tone);
                detail = run.OutOfMoves ? Lang.Get("Лимит ходов исчерпан.") :
                    run.NearIdealVictory
                        ? Lang.Format("Близко к идеалу · {0} из {1} ходов", run.Played, run.IdealMoves + RogueRun.IdealTolerance)
                        : game.Result ?? Lang.Get("Лимит ходов исчерпан.");
            }
            else
            {
                int side = ListeningSide;
                tone = game.Winner == 0 ? RoundOutcome.Stalemate : game.Winner == -side ? RoundOutcome.Loss : RoundOutcome.Win;
                caption = game.Winner == 0 ? Lang.Get("Ничья") : side != 0
                    ? RogueRun.OutcomeLabel(tone) : Lang.Get(game.Winner == 1 ? "Победа белых" : "Победа чёрных");
                detail = game.Result;
            }
            if(playingRun && run.ContractPay>0) detail+=" · "+run.ContractReceipt;
            resultBanner.Present(caption, detail, tone);
            resultBanner.BringToFront();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        { PaintBackdrop(e.Graphics); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (board != null && board.Visible)
            {
                if (!playingRun) PaintClassicHeader(e.Graphics);
                if (board.ShowsCoordinates) board.DrawBattleCoordinates(e.Graphics, BoardFrameBounds);
            }
        }

        internal void PaintBackdrop(Graphics target)
        {
            if (ClientSize.Width < 1 || ClientSize.Height < 1) return;
            bool battle = playingRun && !run.InShop && !battleFrame.IsEmpty;
            if (backdrop == null || backdrop.Size != ClientSize || battleBackdrop != battle)
            {
                if (backdrop != null) backdrop.Dispose();
                backdrop = new Bitmap(ClientSize.Width, ClientSize.Height);
                battleBackdrop = battle;
                using (var graphics = Graphics.FromImage(backdrop))
                    if (battle) PaintBattleScene(graphics);
                    else
                    {
                        graphics.Clear(BattleArt.Night);
                        if (!classicFrame.IsEmpty) Royal.BoardFrame(graphics, classicFrame);
                    }
                backdrop.Pixels.SetImmutable();
            }
            target.DrawImageUnscaled(backdrop, 0, 0);
        }

        private bool RoundFinished { get { return playingRun && run.Outcome != RoundOutcome.None; } }

        private List<Move> AvailableMoves()
        {
            return game.Finished || RoundFinished || AiTurn || (playingRun && run.ComputerTurn) || (network != null && !network.CanMove)
                ? new List<Move>() : game.Legal;
        }

        private void UseHero(object sender, EventArgs e)
        {
            if (!playingRun || RoundFinished || run.PendingStrategy || run.PendingForge || run.PendingCouncil) return;
            if (game.DuckTurn != 0 || game.Position.Side != 1) return;
            if (game.SkipBonus())
            {
                GameAudio.Play(AudioCue.SkipBonus);
                PlayTurnOutcome(145);
                FinishTurn();
                return;
            }
            if (!game.Position.HeroReady) return;
            if (run.Hero == HeroPath.Attack) selected = game.Position.KingSquare(1);
            else
            {
                heroPicking = !heroPicking;
                selected = -1;
            }
            RefreshView();
        }

        private void RefreshHero()
        {
            var position = game.Position;
            bool bonus = position.BonusSquare >= 0;
            bool waitingForAlly = position.Side == 1 && (position.OrderedMove || position.SpendsHeroTurn && position.HeroTarget >= 0);
            bool canUse = run.Hero == HeroPath.Attack
                ? game.Legal.Any(move => move.Special == Special.HeroAttack)
                : (!position.SpendsHeroTurn || run.Remaining > 1) && Enumerable.Range(0, game.Position.SquareCount).Any(game.CanTargetHero);
            heroAction.Enabled = bonus || heroPicking || (position.Side == 1 && position.HeroReady && canUse);
            heroAction.Text = bonus ? Lang.Get("Пропустить") : heroPicking ? Lang.Get("Отменить выбор") : waitingForAlly ? Lang.Get("Ход союзника") :
                position.HeroReady ? Heroism.Ability(run.Hero) :
                run.Hero == HeroPath.Defense && position.HeroTarget >= 0 ? Lang.Get("Щит активен") : Lang.Get("Потрачено");
            heroAction.AccessibleDescription = bonus ? Lang.Get(position.BonusCanCapture ? "Дополнительный ход со взятием или без него." : "Второй ход\nБез взятия") :
                position.OrderedMove ? Lang.Get(run.Hero == HeroPath.Marshal ? "Прыгните отмеченной фигурой как конём." : "Ходите отмеченной фигурой дважды подряд.") :
                waitingForAlly ? Lang.Get("Ход отмеченной\nфигуры даст ещё ход") : heroPicking ?
                    Lang.Get(position.SpendsHeroTurn ? "Выберите фигуру\nи пропустите ход" : "Выберите фигуру\nна доске") : "";
            if (bonus) selected = position.BonusSquare;
            else if (waitingForAlly)
            {
                if (selected < 0 && game.Legal.Any(move => move.From == position.HeroTarget)) selected = position.HeroTarget;
            }
        }

        private void ClearPremove()
        {
            queuedFrom = queuedTo = -1;
            queuedGame = null;
            board.MarkPremove(-1, -1);
        }

        private void QueuePremove(int square)
        {
            InspectSquare(square);
            if (queuedTo >= 0 || queuedFrom == square) { ClearPremove(); return; }
            if (CanSeeCell(square) && Math.Sign(game.Position[square]) == (network?.LocalSide ?? 1))
            {
                queuedFrom = square;
                queuedGame = game;
            }
            else if (queuedFrom >= 0) queuedTo = square;
            board.MarkPremove(queuedFrom, queuedTo);
        }

        private bool TryPremove()
        {
            if (queuedGame == null) return false;
            if (queuedGame != game || game.Finished || RoundFinished || network != null && !network.Connected)
            { ClearPremove(); return false; }
            int localSide = network?.LocalSide ?? 1;
            if (game.Position.Side != localSide || playingRun && run.ComputerTurn ||
                network != null && !network.CanMove) return false;
            int from = queuedFrom, to = queuedTo;
            ClearPremove();
            if (game.DuckTurn != 0) return false;
            if (to < 0 && game.Legal.Any(m => m.From == from))
            {
                selected = from;
                board.ShowPosition(game, selected, game.Legal);
                return false;
            }
            if (game.Position.Rules.Promotions && game.Legal.Any(m=>m.From==from && m.To==to && m.Promotion!=Kind.None))
            {
                selected=from;
                ClickSquare(to);
                return true;
            }
            foreach (var m in game.Legal)
                if (m.From == from && m.To == to && (m.Promotion == Kind.None || m.Promotion == Kind.Queen))
                {
                    PlayMove(m);
                    return true;
                }
            return false;
        }

        private void ClickSquare(int square)
        {
            UpdateClock();
            // Only pointer input from the local human may enqueue a move, never the AI search.
            if (!game.Finished && !RoundFinished && (AiTurn || playingRun && run.ComputerTurn ||
                network != null && network.Connected && game.Position.Side != network.LocalSide))
            {
                QueuePremove(square);
                return;
            }
            if (board.DuckAnimating) return;
            if (game.Finished || RoundFinished || AiTurn || (playingRun && run.ComputerTurn) || (network != null && !network.CanMove))
            {
                InspectSquare(square);
                return;
            }
            if (playingRun && game.DuckTurn == 1)
            {
                if (game.Position.ObstacleAt(square) == Obstacle.Duck)
                {
                    InspectSquare(square);
                    duckSelection = square;
                    GameAudio.Play(AudioCue.Select);
                    RefreshView();
                }
                else if (duckSelection < 0 || !CompleteDuckAction(duckSelection, square))
                {
                    InspectSquare(square);
                    if (duckSelection < 0) GameAudio.Play(AudioCue.Invalid);
                }
                return;
            }
            if (heroPicking)
            {
                InspectSquare(square);
                if (!game.ActivateHero(square)) { GameAudio.Play(AudioCue.Invalid); return; }
                GameAudio.Play(run.Hero == HeroPath.Defense ? AudioCue.HeroDefense : AudioCue.HeroSupport);
                PlayTurnOutcome(250);
                FinishTurn();
                return;
            }
            var moves = AvailableMoves();
            var candidates = moves.Where(move => move.From == selected && move.To == square).ToList();
            if (candidates.Count > 0)
            {
                Move move = candidates[0];
                if (move.Promotion != Kind.None && candidates.Count > 1)
                {
                    using (var dialog = new PromotionWindow(candidates, game.Position))
                    {
                        promotionDialog = dialog;
                        DialogResult result;
                        try { result = dialog.ShowDialog(this); }
                        finally { promotionDialog = null; }
                        if (result != DialogResult.OK) return;
                        move = dialog.Choice;
                    }
                }
                PlayMove(move);
                return;
            }
            InspectSquare(square);
            if (playingRun && (game.Position.BonusSquare >= 0 || game.Position.OrderedMove)) { GameAudio.Play(AudioCue.Invalid); return; }
            bool invalidTarget = selected >= 0 && Math.Sign(game.Position[square]) != game.Position.Side;
            selected = selected != square && Math.Sign(game.Position[square]) == game.Position.Side ? square : -1;
            if (selected >= 0) GameAudio.Play(AudioCue.Select);
            else if (invalidTarget) GameAudio.Play(AudioCue.Invalid);
            board.ShowPosition(game, selected, moves);
            int lesson = playingRun ? RogueTutorial.Current(run) : 0;
            if (lesson == RogueTutorial.First || lesson == RogueTutorial.SelectPiece) RefreshTutorial();
        }

        private void InspectSquare(int square)
        {
            inspectedGame = game;
            inspectedPly = game.Moves.Count;
            inspectedSquare = square;
            inspectedFollowsPiece = square >= 0 && CanSeeCell(square) && game.Position[square] != 0;
            UpdatePiecePreview();
        }

        private bool CanSeeCell(int square) { return boardVisibility == null || boardVisibility[square]; }

        private void UpdatePiecePreview()
        {
            if (game != inspectedGame || inspectedPly > game.Moves.Count)
                inspectedSquare = -1;
            else if (inspectedSquare >= 0 && inspectedFollowsPiece)
            {
                int current = inspectedSquare;
                for (int i = inspectedPly; current >= 0 && i < game.Moves.Count; i++)
                    current = RogueEncounter.Follow(current, game.Moves[i], game.BeforeMoves[i]);
                if (current >= 0 && !CanSeeCell(current)) inspectedFollowsPiece = false;
                else inspectedSquare = current;
                inspectedPly = game.Moves.Count;
            }
            if (playingRun && !run.InShop) BattleContext();
            else if (inspectedSquare >= 0) ShowInspectedSquare();
            board.SetInspected(inspectedSquare);
            LayoutPiecePreview();
        }

        private void ShowInspectedSquare()
        {
            var position = game.Position;
            int square = inspectedSquare;
            if (!CanSeeCell(square))
            {
                piecePreview.ShowSquare(square, position.Size, fogged: true, classic: !playingRun);
                return;
            }
            var obstacle = position.ObstacleAt(square);
            if (obstacle != Obstacle.None) { piecePreview.ShowObstacle(obstacle, square, position.Size); return; }
            int piece = position[square];
            if (piece == 0) { piecePreview.ShowSquare(square, position.Size, fogged: false, classic: !playingRun); return; }
            bool disguised = playingRun && !run.Revealed && run.RoyalMask && BoardView.IsDisguised(piece);
            var effects = disguised ? new[] { Lang.Get("Настоящий тип скрыт маскировкой.") } :
                playingRun ? run.PieceEffects(square).ToArray() : new string[0];
            var mark = playingRun && !disguised ? run.PieceMarks(game.Moves.Count)[square] : RogueMark.None;
            piecePreview.ShowPiece(piece, square, mark,
                effects.Length > 0 ? effects : new[] { Lang.Get(playingRun && options.MoveHints && piece > 0 ?
                    "Отмеченные клетки доступны для хода. Красная рамка показывает взятие." : "Обычная фигура.") }, position.Size, disguised, disguised ? null : position.Form(square));
        }

        private bool CompleteDuckAction(int from, int to)
        {
            if (!game.TryDuckAction(from, to)) { GameAudio.Play(AudioCue.Invalid); return false; }
            if (from >= 0)
            {
                if (inspectedSquare == from) inspectedSquare = to;
                board.AnimateDuck(from, to);
            }
            GameAudio.Play(from < 0 ? AudioCue.SkipBonus : AudioCue.Move);
            PlayTurnOutcome(130);
            FinishTurn();
            return true;
        }

        private sealed class PromotionWindow : RoyalDialog
        {
            public Move Choice { get; private set; }

            public PromotionWindow(List<Move> moves, Position position)
                : base(position.Rules.Promotions ? "Превращение до конца боя" : "Превращение пешки", new Size(600, 248), DialogArt.Game)
            {
                int side = position.Side;
                string[] names = { "", "", "Конь", "Слон", "Ладья", "Ферзь" };
                int step = (Width - 2 * Pad + Gap) / moves.Count;
                for (int i = 0; i < moves.Count; i++)
                {
                    Move move = moves[i];
                    var form = position.PromotionForm(move);
                    var button = new PixelButton(Lang.Get(form?.Name ?? names[(int)move.Promotion]), Royal.Tile)
                    {
                        Bounds = new Rectangle(Pad + i * step, Head + Gap, step - Gap, Height - Head - Pad - Gap)
                    };
                    button.RoyalPaint = (g, r, over) =>
                    {
                        Royal.TileBox(g, r, false, over);
                        var figure = Royal.Part(r, 18, 8, 64, 60);
                        BattleArt.Box(g, figure, BattleArt.RGB(side < 0 ? 0xb9a0be : 0x684968), 4);
                        ForgeWindow.DrawFigure(g, figure, side * (int)move.Promotion,form);
                        BattleArt.Title(g, button.Text, Royal.Part(r, 6, 70, 88, 24), 16, over ? BattleArt.Gold : BattleArt.Ink);
                    };
                    button.Click += delegate { Choice = move; DialogResult = DialogResult.OK; };
                    Controls.Add(button);
                }
            }
        }
    }
}
