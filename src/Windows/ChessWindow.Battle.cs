using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed partial class ChessWindow
{
    private readonly PixelButton standards=new("",Purple){BattleFace=Purple,Visible=false};
    private readonly PixelButton duckAction = new("", Purple) { Visible = false, BattleFace = Purple };
    private readonly PixelButton endRound = new(Lang.Get("Завершить раунд"),Gold) { BattleFace = Gold };
    private Rectangle battleFrame;
    private Control contextSource;
    private readonly MotionLayer battleMotion = new() { Visible = false };
    private Game lastBattle;
    private long opened = -1, scored = -1, rewarded = -1, described = -1;
    private decimal lastPoints;
    private int lastCoins;
    private Color pointsTint;
    private bool battleBackdrop;
    private int Y(int y) => (int)Math.Round(ClientSize.Height*y/1080.0);
    private int PaddingX => Math.Max(9,sidebar.Width*6/100);

    private void InitBattle()
    {
        Controls.Add(battleMotion);
        battleMotion.BringToFront();
        battleMotion.Paint += (_,e) => DrawBattleMotion(e.Graphics);
        board.EffectsLayer = battleMotion;
        sidebar.Controls.Add(duckAction);
        sidebar.Controls.Add(courtBook);
        rooms.Controls.Add(standards);
        standards.Click+=delegate
        {
            if(loading || !playingRun || run.ComputerTurn || board.Animating || board.DuckAnimating) return;
            OpenReference(()=>
            {
                using var flags=new StandardsWindow(run,PixelDialog.ReadingSize(this,1240,780),PersistGame);
                int before=run.ReservePly;
                flags.ShowDialog(this);
                if(run.ReservePly!=before)
                {
                    ClearPremove();
                    heroPicking=false;
                    selected=inspectedSquare=-1;
                    inspectedGame=null;
                }
            });
        };
        courtBook.Click+=delegate
        {
            if(loading || !playingRun || run.ComputerTurn || board.Animating || board.DuckAnimating) return;
            OpenReference(()=>
            {
                using var journal=new CourtJournal(run,PixelDialog.ReadingSize(this,1080,680),chains.History());
                journal.ShowDialog(this);
            });
        };
        duckAction.Click += delegate { if (playingRun && game.DuckTurn == 1) CompleteDuckAction(-1,-1); };
        heroAction.BattleFace = RGB(0x215049);
        treasury.Controls.Add(endRound);
        endRound.BringToFront();
        endRound.Click += delegate { if (playingRun && !run.InShop && !RoundFinished) ConfirmResignation(); };
        treasury.Paint += (_,e) =>
        {
            int w = treasury.Width;
            Title(e.Graphics,Lang.Get("Всего очков"),new(6,Y(34),w-12,Y(40)),Math.Max(10,Y(17)),BattleArt.Muted);
            Title(e.Graphics,total.Text,new(PaddingX,Y(73),w-2*PaddingX,Y(62)),Y(32),Gold);
        };
        relics.Inspect += active => SetContext(relics,active);
        foreach (var target in new Control[] { gear,book,buffsButton,endRound,heroAction,duckAction }
            .Concat(strategyStrip.Controls.Cast<Control>()))
        {
            target.MouseEnter += delegate { SetContext(target,true); };
            target.MouseLeave += delegate { SetContext(target,false); };
        }
    }

    private void SetContext(Control source,bool active)
    {
        if (!playingRun || run.InShop || !board.Visible || (!active && contextSource != source)) return;
        contextSource = active ? source : null;
        UpdatePiecePreview();
        if (active) described = battleMotion.Play(320);
    }

    private void TrackBattle()
    {
        TrackChain(lastBattle!=game || !battleMotion.Visible);
        if (lastBattle != game || !battleMotion.Visible)
        {
            battleMotion.Visible = true;
            lastBattle = game;
            opened = battleMotion.Play(980);
            rewarded = scored = described = -1;
        }
        else
        {
            if (run.RoundPoints != lastPoints)
            {
                pointsTint = run.RoundPoints > lastPoints ? Mint : Royal.Rose;
                scored = battleMotion.Play(810,GraphicEffects.Battle);
            }
            if (run.TotalCoins > lastCoins && !run.DeveloperMode)
                rewarded = battleMotion.Play(1070,GraphicEffects.Battle);
        }
        lastPoints = run.RoundPoints;
        lastCoins = run.TotalCoins;
    }

    private void DrawBattleMotion(Graphics g)
    {
        if (!playingRun || run.InShop || battleFrame.IsEmpty) return;
        int k = Math.Max(2,Y(5));
        long start = battleMotion.Age(opened);
        Color tint = run.IsBoss ? Royal.Rose : Gold;
        if (battleMotion.Ambient || start is >= 0 and < 980)
        {
            int cx = battleFrame.Left+battleFrame.Width/2;
            foreach (int d in new[] {-1,1})
            {
                int x = cx+d*battleFrame.Width*512/1056;
                foreach (int y in new[] {battleFrame.Top+Y(16),battleFrame.Bottom-Y(16)})
                {
                    if (battleMotion.Ambient)
                    {
                        float glow = .27f+.15f*MathF.Sin((battleMotion.Now%8000)*MathF.PI/2000f+d+y);
                        UiMotion.Glow(g,x,y,k*7,tint,glow);
                    }
                    if (start is < 0 or >= 980) continue;
                    UiMotion.Trace(g,new(cx,y),new(x,y),k,UiMotion.Ease(start/580f),tint);
                    UiMotion.Sparks(g,x,y,7*k,(start-495)/485f,tint,9);
                }
            }
        }
        if (piecePreview.Visible && described >= 0)
        {
            var bounds = piecePreview.Bounds;
            bounds.Offset(sidebar.Left,sidebar.Top);
            UiMotion.Shine(g,new(bounds.X,bounds.Y,bounds.Width,Y(54)),battleMotion.Age(described)/320f,Gold,38);
        }
        DrawChain(g);
        long scoreAge = battleMotion.Age(scored);
        if (scoreAge is >= 0 and < 810)
        {
            var box = ledger.PointsBox;
            box.Offset(treasury.Left+ledger.Left,treasury.Top+ledger.Top);
            UiMotion.Shine(g,Rectangle.Inflate(box,-3,-3),scoreAge/410f,pointsTint,108);
            UiMotion.Sparks(g,box.Right-k,box.Top+k,k*10,(scoreAge-180)/630f,pointsTint,12);
            using var brush = new SolidBrush(Color.FromArgb((int)(255*UiMotion.Pulse(scoreAge/690f)),pointsTint));
            PixelArt.Corners(g,box,brush,3*k);
        }
        long rewardAge = battleMotion.Age(rewarded);
        if (rewardAge is >= 0 and < 1070)
        {
            var wallet = UiMotion.Center(BattleCoin());
            wallet.Offset(sidebar.Left,sidebar.Top);
            if (HasGraphic(GraphicEffects.Icons))
                UiMotion.Coins(g,new(sidebar.Right,rooms.Top),wallet,6*k,rewardAge,4);
            UiMotion.Sparks(g,wallet.X,wallet.Y,11*k,(rewardAge-445)/625f,Gold);
        }
    }

    private void BattleContext()
    {
        var c = contextSource;
        void Menu(string name,string text) => piecePreview.Describe(Lang.Get(name),Lang.Get("Меню"),Lang.Get(text));
        if (c == relics && relics.Current is { } card)
            piecePreview.Describe(card.Label,Lang.Get("Куплено в лавке"),card.Tip,Lang.Get("Аркан"));
        else if (c == gear) Menu("Настройки","Звук, графика и управление.");
        else if (c == book) Menu("Справочник","Фигуры, предметы и правила.");
        else if (c == buffsButton) Menu("Особенности","Стратегии, покупки и эффекты забега.");
        else if (c == endRound) Menu("Завершить раунд","Сдаться в этом бою. Потребуется подтверждение.");
        else if (c == heroAction)
            Menu(heroAction.Text, !string.IsNullOrEmpty(heroAction.AccessibleDescription) ? heroAction.AccessibleDescription :
                run.Hero == HeroPath.None ? "Способность короля не выбрана." : Heroism.Description(run.Hero, run.HeroLevel, run.LegacyHero, run.NewCourt && run.GraduatedDifficulty));
        else if (c == duckAction || c == null && game.DuckTurn == 1)
            Menu(duckAction.Text,duckAction.AccessibleDescription);
        else if (c is PixelButton slot && slot.Parent == strategyStrip)
        {
            var strategy = run.StrategyAt(slot.BattleIcon);
            if (strategy == null) piecePreview.Describe(Lang.Get("Свободный слот"), Lang.Get("Стратегия"),
                run.StrategyStartRound == 0 ? Lang.Get("Открой обычные стратегии в Шашечной.") :
                Lang.Format("Следующий выбор стратегии перед боем {0}.",run.StrategyRounds[slot.BattleIcon]),Lang.Get("Стратегия"));
            else piecePreview.Describe(strategy.Name,ShopCatalog.RarityName(strategy.Rarity),strategy.Detail,Lang.Get("Стратегия"));
        }
        else if (inspectedSquare >= 0) ShowInspectedSquare();
        else Menu("Свободный слот","Стратегия этого забега.");
    }

    private void ConfigureBattle(bool active)
    {
        rooms.BattleLayout = active;
        piecePreview.SetBattleLayout(true, !active);
        status.Visible = roundValue.Visible = moveValue.Visible = !active;
        ((PixelButton)gear).BattleFace = ((PixelButton)book).BattleFace = buffsButton.BattleFace = Purple;
        ((PixelButton)gear).BattleLabel = Lang.Get(active ? "Настройки" : "Меню партии (Esc)");
        if (!active)
        {
            contextSource = null;
            duckAction.Hide();
            courtBook.Hide();
            standards.Hide();
        }
    }

    private void PlaceBattle(int boardSize)
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        int margin = Math.Max(6,Math.Min(w/120,Y(16))), gap = margin;
        int column = Math.Clamp((int)Math.Round(w*5/24.0),154,Math.Max(154,Y(500)));
        // Keep the frame and banners proportional to the board on ultrawide displays.
        margin = Math.Max(margin,(w-Y(1056))/2-column-gap);
        int pad = Math.Max(9,column*6/100), inner = column-2*pad;
        sidebar.SetBounds(margin,0,column,h);
        treasury.SetBounds(w-margin-column,0,column,h);
        battleFrame = Rectangle.FromLTRB(sidebar.Right+gap,Y(16),treasury.Left-gap,Y(848));
        int ranks = Position.RankCountFor(boardSize);
        int trimX = Math.Min(battleFrame.Width*86/1056,Y(86));
        int trimY = Math.Min(Y(76),battleFrame.Width*76/1056);
        int tile = Math.Max(1,Math.Min((battleFrame.Width-2*trimX)/boardSize,(battleFrame.Height-2*trimY)/ranks));
        int gridWidth = tile*boardSize, gridHeight = tile*ranks;
        board.SetBounds((w-gridWidth)/2,battleFrame.Top+(battleFrame.Height-gridHeight)/2,gridWidth,gridHeight);
        relics.SetBounds(battleFrame.Left,Y(864),battleFrame.Width,Y(1064)-Y(864));
        lives.SetBounds(pad,Y(38),Math.Min(inner/3,Y(70)),Y(56));
        moveBudget.SetBounds(pad,Y(152),inner,Y(44));
        rooms.SetBounds(sidebar.Left+pad,Y(239),inner,Y(150));
        standards.SetBounds(inner*46/100,0,inner*54/100,Y(45));
        heroAction.SetBounds(pad,Y(920),inner,Y(62));
        duckAction.SetBounds(pad,Y(990),inner,Y(62));
        int x = treasury.Left+pad, buttonGap = Math.Max(5,inner/32);
        ledger.SetBounds(pad,Y(185),inner,Y(options.DeveloperMode ? 563 : 642));
        endRound.SetBounds(pad,Y(326),inner,Y(62));
        strategyStrip.SetBounds(x,Y(878),inner,Y(46));
        int half = (inner-buttonGap)/2;
        buffsButton.SetBounds(x,Y(930),run?.DraftRoute==true ? half : inner,Y(62));
        bagButton.SetBounds(x+inner-half,Y(930),half,Y(62));
        book.SetBounds(x,Y(998),half,Y(60));
        gear.SetBounds(x+inner-half,Y(998),half,Y(60));
        developerWin.SetBounds(x,Y(760),inner,Math.Max(32,Y(60)));
        int popupWidth = Math.Min(Math.Clamp(w*37/100,474,680),relics.Width-12);
        int popupHeight = Math.Clamp(h*38/100,268,390);
        resultBanner.SetBounds((w-popupWidth)/2,(h-popupHeight)/2,popupWidth,popupHeight);
        LayoutBattleDetails();
        Invalidate();
    }

    private void LayoutBattleDetails()
    {
        int x = PaddingX, width = sidebar.Width-2*x, y = Y(447), bottom = Y(868);
        if(run.CrownActive)
        {
            courtBook.SetBounds(x,y,width,Y(52));
            y+=Y(62);
        }
        bool boss = run.IsBoss && !RoundFinished;
        bool details = (!boss && !tutorial.Visible) || inspectedSquare >= 0 || contextSource != null;
        if (tutorial.Visible)
        {
            int max = boss || details ? (bottom-y)/(boss && details ? 3 : 2) : bottom-y;
            tutorial.SetBounds(x,y,width,Math.Min(max,Math.Max(Y(185),tutorial.MeasureHeight(width))));
            y = tutorial.Bottom+5;
        }
        if (boss)
        {
            bossBrief.SetBounds(x,y,width,Math.Min(bossBrief.MeasureHeight(width),details ? (bottom-y)/2 : bottom-y));
            y = bossBrief.Bottom+6;
        }
        bossBrief.Visible = boss;
        piecePreview.SetBounds(x,y,width,Math.Max(1,bottom-y));
        piecePreview.Visible = details;
    }

    private void PaintBattleScene(Graphics g)
    {
        g.Clear(Night);
        int unit = Math.Max(10,Y(20));
        void Panel(int left,int y,int end) =>
            Royal.Frame(g,new(left,Y(y),sidebar.Width,Y(end)-Y(y)),unit);
        int l = sidebar.Left, r = treasury.Left;
        Panel(l,16,214);
        Panel(l,230,410);
        Panel(l,426,890);
        Panel(l,906,1064);
        Royal.BoardFrame(g,battleFrame);
        Royal.Frame(g,relics.Bounds,unit,Royal.Tile);
        Panel(r,16,152);
        Panel(r,168,848);
        Panel(r,864,1064);
    }

    private Rectangle BattleCoin()
    {
        int inner = sidebar.Width-2*PaddingX;
        int coin = Math.Min(Y(56),inner/5);
        int digits = Math.Min(inner*2/3-coin, Math.Max(Y(42),coins.Text.Length*Y(27)));
        return new(sidebar.Width-PaddingX-digits-coin-Y(10),Y(37),coin,coin);
    }

    private void PaintBattleStats(Graphics g)
    {
        int pad = PaddingX, inner = sidebar.Width-2*pad, half = inner/2;
        int right = sidebar.Width-pad;
        var coin = BattleCoin();
        int digits = right-coin.Right-Y(10);
        Token(g,coin);
        Title(g,coins.Text,new(right-digits,Y(37),digits,Y(56)),Y(28),Gold,1);
        Title(g,Lang.Get("Раунд")+" "+roundValue.Text,new(pad,Y(110),half,Y(32)),Math.Max(10,Y(19)),Ink,-1);
        Title(g,run.DraftRoute ? Lang.Format("Лимит {0}/{1}",ArmyDraft.Load(game.Position),run.ArmyLimit) : moveValue.Text,
            new(pad+half,Y(110),inner-half,Y(32)),Math.Max(10,Y(17)),Gold,1);
        if (game.Check || run.ComputerTurn || game.DuckTurn!=0 || heroPicking)
            Title(g,heroPicking ? heroAction.Text : status.Text,new(lives.Right+4,Y(91),right-lives.Right-4,Y(19)),
                Math.Max(8,Y(11)),game.Check ? DialogArt.Rose : Ink,1);
    }
}
