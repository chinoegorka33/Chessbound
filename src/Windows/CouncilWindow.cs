using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed class CouncilWindow : RoyalDialog
{
    internal static readonly string[] TableGlyph =
        { "...##...", ".#....#.", "..####..", "#.####.#", "#.####.#", "..####..", ".#....#.", "...##..." };
    private static readonly string[] Arrow =
        { "....#...", ".....#..", "......#.", "########", "......#.", ".....#..", "....#..." };
    private readonly RogueRun run;
    private readonly Func<bool> save;
    private readonly Rectangle hall, details, deck, treasury;
    private readonly int u;
    private readonly PixelButton raise, lower, dismiss, expand, hire, pin, reset, undo;
    private readonly CouncilBoard board;
    private readonly Rectangle left;
    private enum Page { Deck, Recruit, Formation }
    private Page page;
    private int recruit;
    private static readonly Kind[] Recruits = [Kind.Pawn, Kind.Knight, Kind.Bishop, Kind.Rook, Kind.Queen];
    private Kind Candidate => Recruits[recruit];
    private readonly PixelButton[] slots;
    private readonly MotionLayer motion = new();
    private CouncilPiece[] cards;
    private int selected;
    private bool confirming;
    private string notice = "";
    private Color noticeColor;
    private long flash = -1;

    private CouncilPiece Current => selected >= 0 && selected < cards.Length ? cards[selected] : null;
    private static Rectangle Part(Rectangle area, int x, int y, int w, int h) => Royal.Part(area,x,y,w,h);

    internal CouncilWindow(RogueRun run, Size size, Func<bool> save)
        : base("Совет короны",size,TableGlyph)
    {
        this.run = run;
        this.save = save;
        u = Math.Clamp(Math.Min(Height/49,Width/82),10,32);
        var area = Content with { Height = Height - Pad - Content.Top };
        int x = area.Left + area.Width * 61 / 100, y = area.Top + area.Height * 56 / 100;
        left = Rectangle.FromLTRB(area.Left,area.Top,x-u,area.Bottom);
        hall = left with { Height = y-u-area.Top };
        details = Rectangle.FromLTRB(x,area.Top,area.Right,y-u);
        deck = Rectangle.FromLTRB(area.Left,y,x-u,area.Bottom);
        treasury = Rectangle.FromLTRB(x,y,area.Right,area.Bottom);
        board = new CouncilBoard(run, MovePiece)
        {
            Bounds = Part(left,3,3,94,83), AccessibleName = Lang.Get("Расстановка")
        };
        Controls.Add(board);
        slots = new PixelButton[Math.Max(RogueRun.CouncilCapacity,run.CouncilRoster().Length)];
        for (int i=0;i<slots.Length;i++)
        {
            int index = i;
            var slot = slots[i] = new PixelButton("", Purple);
            slot.RoyalPaint = (g,r,over) => DrawSlot(g,r,index,over);
            slot.Click += delegate
            {
                if (page == Page.Recruit) recruit = index;
                else selected = index;
                RefreshCards();
                GameAudio.Play(AudioCue.ForgeSelect);
            };
            Controls.Add(slot);
        }
        PixelButton AddAction(Rectangle bounds, Color color, Action click)
        {
            var button = new PixelButton("",color) { Bounds=bounds, BattleFace=color };
            button.Click += delegate { click(); };
            Controls.Add(button);
            return button;
        }
        raise = AddAction(Part(details,6,51,88,13),RGB(0x24735e),Promote);
        lower = AddAction(Part(details,6,66,88,13),RGB(0x385985),Demote);
        dismiss = AddAction(Part(details,6,81,88,13),RGB(0x8c4052),Dismiss);
        hire = AddAction(Part(details,6,69,88,21), RGB(0x24735e), Hire);
        pin = AddAction(raise.Bounds, RGB(0x24735e), () => SetLayout(run.PinFormation, "Строй закреплён."));
        pin.Text = Lang.Get("Закрепить весь строй");
        undo = AddAction(lower.Bounds, RGB(0x385985), () => SetLayout(run.UndoFormation, "Перестановка отменена."));
        undo.Text = Lang.Get("Отменить действие");
        reset = AddAction(dismiss.Bounds, Purple, () => SetLayout(run.ResetFormation, "Включена авторасстановка."));
        reset.Text = Lang.Get("Авторасстановка");
        expand = AddAction(Part(treasury,6,44,88,21),Purple,Expand);
        var leave = AddAction(Part(treasury,6,71,88,22),Gold,FinishVisit);
        leave.Text = Lang.Get(run.InShop ? "В торговую лавку" : "К бою");
        if(run.OnMarch)
        {
            var flags=AddAction(new Rectangle(Width*45/100,(Head-ActionHeight)/2,Width/5,ActionHeight),Purple,()=>
            {
                using var layout=new StandardsWindow(run,PixelDialog.ReadingSize(this,1240,780),save);
                layout.ShowDialog(this);
                RefreshCards();
            });
            flags.Text=RogueRun.L("Знамёна","Banners");
        }
        Controls.Add(motion);
        motion.BringToFront();
        var roster = run.CouncilRoster();
        selected = Array.FindIndex(roster,p => RogueRun.NextRank(p.Kind) != Kind.None);
        for (int i=0;i<roster.Length;i++)
            if (run.CanPromote(i)) { selected = i; break; }
        Tabs(["Колода","Набор","Расстановка"],0,index =>
        {
            page = (Page)index;
            RefreshCards();
            if (page == Page.Formation) board.Focus();
        });
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        GameAudio.Play(AudioCue.ForgeEnter);
        motion.SetAmbient(HasDialogGraphic(GraphicEffects.Ambient));
    }

    private void RefreshCards(string message = "", bool error = false)
    {
        confirming = false;
        notice = message;
        noticeColor = error ? Royal.Rose : Mint;
        cards = run.CouncilRoster();
        selected = cards.Length == 0 ? -1 : Math.Clamp(selected,0,cards.Length-1);
        bool hiring = page == Page.Recruit;
        raise.Visible = lower.Visible = dismiss.Visible = page == Page.Deck;
        hire.Visible = hiring;
        motion.SetAmbient(page != Page.Formation && HasDialogGraphic(GraphicEffects.Ambient));
        pin.Visible = reset.Visible = undo.Visible = board.Visible = page == Page.Formation;
        undo.Enabled = run.CanUndoFormation;
        reset.Enabled = run.HasFormation;
        if (page == Page.Formation)
        {
            board.RefreshPosition();
            pin.Enabled = board.CanPin;
        }
        hire.Enabled = run.CanHire(Candidate);
        hire.Text = Lang.Get(hire.Enabled ? "Нанять" : cards.Length >= RogueRun.CouncilCapacity ? "Колода заполнена" :
            run.DeploymentCost + ArmyDraft.Price(Candidate) > run.ArmyLimit ? "Не хватает лимита" : "Не хватает монет");
        var field = Part(deck,4,22,92,60);
        int total = hiring ? Recruits.Length : page == Page.Deck ? cards.Length : 0;
        int rows = total > 6 ? 2 : 1;
        int cols = Math.Max(1,(total+rows-1)/rows);
        int width = Math.Min(field.Width/cols,field.Height/rows*9/10);
        int height = field.Height/rows;
        for (int i=0;i<slots.Length;i++)
        {
            var slot = slots[i];
            slot.Visible = i < total;
            if (i >= total) continue;
            int row = i / cols, count = Math.Min(cols,total-row*cols);
            slot.SetBounds(field.X+(field.Width-count*width)/2+(i%cols)*width+2,
                field.Y+height*row+2,width-4,height-4);
            slot.Text = slot.AccessibleName = hiring ? RogueRun.PieceName(Recruits[i]) : NameOf(cards[i]) + " · " + cards[i].Cost;
            slot.Invalidate();
        }

        bool maxed = Current != null && RogueRun.NextRank(Current.Kind)==Kind.None;
        raise.Enabled = run.CanPromote(selected);
        raise.Text = run.CouncilAttempted ? Lang.Get("Попытка использована") :
            maxed ? Lang.Get("Высший ранг") : Current != null && !raise.Enabled ? Lang.Get("Не хватает лимита") :
            Lang.Format("Повысить ранг · {0}%",RogueRun.PromotionChance);
        lower.Enabled = run.CanDemote(selected);
        lower.Text = run.DemotionAttempted ? Lang.Get("Понижение использовано") :
            !lower.Enabled ? Lang.Get("Понижение недоступно") :
            Lang.Format("Понизить до «{0}» · {1}%",NameOf(Current.ChangeRank(RogueRun.PreviousRank(Current.Kind))),RogueRun.DemotionChance);
        dismiss.Enabled = Current != null && run.Coins >= RogueRun.DismissPrice;
        dismiss.Text = Lang.Format("Удалить за {0} монет",RogueRun.DismissPrice);
        expand.Enabled = run.LimitPrice > 0 && run.Coins >= run.LimitPrice;
        expand.Text = run.LimitPrice == 0 ? Lang.Get("Максимальный лимит") :
            Lang.Format("Лимит +1 за {0} монет",run.LimitPrice);
        Invalidate();
    }

    private static string NameOf(CouncilPiece p) => p.Form == null ?
        RogueRun.PieceName(p.Kind) : Lang.Get(p.Form.Name);

    private void Hire()
    {
        if (!run.CanHire(Candidate)) return;
        if (!run.Hire(Candidate,save)) { SaveError(); return; }
        selected = run.Draft.Pieces.Count - 1;
        RefreshCards(Lang.Format("В отряде теперь есть ещё одна фигура · {0}", RogueRun.PieceName(Candidate)));
        flash = motion.Play(820);
        GameAudio.Play(AudioCue.Purchase);
    }

    private void MovePiece(int from,int to) =>
        SetLayout(write => run.Arrange(from,to,write), "Позиция сохранена.");

    private void SetLayout(Func<Func<bool>,bool> change, string message)
    {
        if (!change(save)) { SaveError(); return; }
        RefreshCards(Lang.Get(message));
        GameAudio.Play(AudioCue.ForgeSelect);
    }

    private void Promote()
    {
        if (!run.CanPromote(selected)) return;
        var result = run.TryPromote(selected, save);
        if (result == CouncilResult.SaveFailed) { SaveError(); return; }
        if (result == CouncilResult.Blocked) return;
        bool success = result == CouncilResult.Promoted;
        RefreshCards(Lang.Get(success ? "Ранг повышен!" : "Неудача. Фигура осталась в колоде."), !success);
        flash = motion.Play(820);
        GameAudio.Play(success ? AudioCue.Promotion : AudioCue.Invalid);
    }

    private void Demote()
    {
        var result = run.TryDemote(selected, save);
        if (result == CouncilResult.SaveFailed) { SaveError(); return; }
        if (result == CouncilResult.Blocked) return;
        bool success = result == CouncilResult.Demoted;
        RefreshCards(Lang.Get(success ? "Ранг понижен. Лимит освобождён." : "Неудача. Фигура осталась в колоде."), !success);
        flash = motion.Play(820);
        GameAudio.Play(success ? AudioCue.Promotion : AudioCue.Invalid);
    }

    private void Dismiss()
    {
        if (!dismiss.Enabled || Current == null) return;
        if (!confirming)
        {
            confirming = true;
            dismiss.Text = Lang.Format("Подтвердить · {0} монет",RogueRun.DismissPrice);
            notice = Lang.Format("«{0}» покинет отряд до конца забега.",NameOf(Current));
            noticeColor = Royal.Rose;
            Invalidate();
            return;
        }
        if (!run.Dismiss(selected, save)) { SaveError(); return; }
        RefreshCards(Lang.Get("Фигура удалена из колоды."));
        GameAudio.Play(AudioCue.Purchase);
    }

    private void Expand()
    {
        if (!expand.Enabled) return;
        if (!run.BuyArmyLimit(save)) { SaveError(); return; }
        RefreshCards(Lang.Format("Новый лимит отряда · {0}",run.ArmyLimit));
        GameAudio.Play(AudioCue.Upgrade);
    }

    private void SaveError()
    {
        RefreshCards(Lang.Get("Не удалось сохранить"),true);
        GameAudio.Play(AudioCue.Invalid);
    }

    private void FinishVisit()
    {
        if (run.LeaveCouncil(save)) DialogResult = DialogResult.OK;
        else SaveError();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        base.OnPaintBackground(e);
        Title(g,Lang.Format("Бой {0}",run.Round),new(Width/2,0,CancelButton.Left-Gap-Width/2,Head),TextSize+2,Mint,1);
        bool pattern = HasDialogGraphic(GraphicEffects.Background);
        if (page == Page.Formation) Frame(g,left,0x3da996,u,pattern);
        else Frame(g,hall,0x3da996,u,pattern);
        Frame(g,details,0xb077d4,u,pattern);
        if (page != Page.Formation) Frame(g,deck,0x588ed6,u,pattern);
        Frame(g,treasury,0xeec73f,u,pattern);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (page == Page.Formation) DrawFormation(g);
        else
        {
            bool hiring = page == Page.Recruit;
            DrawTable(g,Part(hall,4,7,92,72));
            Title(g,notice.Length > 0 ? notice : Lang.Get("Изменения действуют до конца забега."),
                Part(hall,4,82,92,11),u+2,notice.Length > 0 ? noticeColor : Ink);
            if (hiring) DrawRecruit(g);
            else DrawRanks(g);
            Title(g,Lang.Get(hiring ? "Нанять в отряд" : "Твоя колода"),Part(deck,5,4,53,14),u*3/2,Ink,-1);
            Title(g,Lang.Format("Лимит {0}/{1}",run.DeploymentCost,run.ArmyLimit),
                Part(deck,59,4,36,14),u+2,Mint,1);
            if (cards.Length == 0 && !hiring)
                Title(g,Lang.Get("Выбери «Набор», чтобы нанять фигуры."),Part(deck,5,34,90,26),u,Muted);
            Title(g,Lang.Get(hiring ? "На картах указана цена в монетах." : "Цифра на карте показывает вес фигуры."),
                Part(deck,4,84,92,11),u,Muted);
        }
        DrawTreasury(g);
    }

    private void DrawRecruit(Graphics g)
    {
        int load = run.DeploymentCost + ArmyDraft.Price(Candidate);
        int cost = run.DeveloperMode ? 0 : RogueRun.CouncilPrice(Candidate);
        Title(g,RogueRun.PieceName(Candidate),Part(details,6,7,88,15),u*2,Gold,-1);
        Title(g,Lang.Format("Вес фигуры · {0}",ArmyDraft.Price(Candidate)),Part(details,6,25,88,10),u+2,Ink,-1);
        Title(g,Lang.Format("После найма · {0}/{1}",load,run.ArmyLimit),Part(details,6,38,88,10),u+2,
            load <= run.ArmyLimit ? Mint : Royal.Rose,-1);
        Title(g,Lang.CoinAmount(cost),Part(details,6,51,88,12),u*3/2,run.Coins >= cost ? Gold : Royal.Rose,-1);
    }

    private void DrawFormation(Graphics g)
    {
        Title(g,Lang.Get(run.FormationActive ? "Свой строй" : "Авторасстановка"),Part(details,6,6,88,12),u*3/2,Gold,-1);
        Title(g,Lang.Get("Первые четыре ряда · пешки со второго"),Part(details,6,21,88,9),u,Ink,-1);
        Title(g,Lang.Get("Перенос и обмен местами бесплатны"),Part(details,6,31,88,9),u,Ink,-1);
        Title(g,Lang.Get("Звезда отмечает закреплённую позицию"),Part(details,6,41,88,8),u,Muted,-1);
        bool fallback = run.HasFormation && !run.FormationActive;
        string hint = board.Selected >= 0 ? Lang.Get("Выбери подсвеченную клетку для переноса или обмена.") :
            notice.Length > 0 ? notice : Lang.Get(fallback ? "Строй недоступен в этом бою. Позиции сохранены." :
            "Перетащи фигуру или выбери её и укажи клетку.");
        Title(g,hint,Part(left,4,88,92,8),u+2,board.Selected>=0 ? Mint : notice.Length>0 ? noticeColor : fallback ? Gold : Ink);
    }

    private void DrawRanks(Graphics g)
    {
        Title(g,Lang.Get("Ранг фигуры"),Part(details,6,6,76,12),u*3/2,Gold,-1);
        Title(g,Lang.Get("По одной бесплатной попытке каждого вида"),Part(details,6,19,88,9),u,Muted,-1);
        var piece = Current;
        Kind next = piece == null ? Kind.None : RogueRun.NextRank(piece.Kind);
        string label = piece == null ? Lang.Get("Колода пуста") : NameOf(piece);
        string cost = "";
        bool preview = next != Kind.None && !run.CouncilAttempted;
        if (preview)
        {
            label += "  →  " + NameOf(piece.Promoted());
            int load = run.DeploymentCost - piece.Cost + piece.Promoted().Cost;
            cost = Lang.Format("После успеха · {0}/{1}",load,run.ArmyLimit);
        }
        else if (piece != null) cost = Lang.Format("Вес фигуры · {0}",piece.Cost);
        Title(g,label,Part(details,6,30,88,12),u*3/2,Ink,-1);
        Title(g,cost,Part(details,6,41,88,8),u,preview && !raise.Enabled ? Royal.Rose : Mint,-1);

    }

    private void DrawTreasury(Graphics g)
    {
        var coin = Part(treasury,6,7,10,16);
        int side = Math.Min(coin.Width,coin.Height);
        Token(g,new(coin.X,coin.Y,side,side));
        Title(g,Lang.CoinAmount(run.Coins),Part(treasury,18,6,76,17),u*3/2,Gold,-1);
        var meter = Part(treasury,6,28,88,8);
        for (int i=0;i<run.MaxArmyLimit;i++)
        {
            int w = meter.Width/run.MaxArmyLimit;
            bool open = i < run.ArmyLimit;
            Box(g,new(meter.X+i*w,meter.Y,w-2,meter.Height),i < run.DeploymentCost ? Mint : open ? RGB(0x355466) : Night,
                2,open ? Mint : Royal.Border);
        }
    }

    private void DrawSlot(Graphics g, Rectangle r, int index, bool over)
    {
        if (page == Page.Recruit)
        {
            Kind kind = Recruits[index];
            Royal.TileBox(g,r,index==recruit,over);
            int size = Math.Min(r.Width*72/100,r.Height*57/100);
            PixelArt.DrawPiece(g,new((r.Width-size)/2,r.Height/12,size,size),(int)kind);
            int price = run.DeveloperMode ? 0 : RogueRun.CouncilPrice(kind);
            Title(g,price.ToString(),Part(r,5,66,90,29),u,run.CanHire(kind) ? Gold : Muted);
            return;
        }
        if (index >= cards.Length) return;
        var card = cards[index];
        Royal.TileBox(g,r,index==selected,over);
        int d = Math.Min(r.Width*72/100,r.Height*57/100);
        ForgeWindow.DrawFigure(g,new((r.Width-d)/2,r.Height/12,d,d),(int)card.Kind,card.Form);
        Title(g,card.Cost.ToString(),Part(r,5,66,90,29),u,index==selected ? Gold : Ink);
    }

    private void DrawTable(Graphics g, Rectangle r)
    {
        int cx = r.X + r.Width/2, cy = r.Y + r.Height*66/100;
        int w = Math.Min(r.Width*75/100,r.Height*23/10), h = r.Height*47/100;
        if (HasDialogGraphic(GraphicEffects.Background))
        {
            Royal.Art(g,r,Royal.Hall,false);
            Box(g,r,Color.FromArgb(52,Night));
        }
        void Oval(int width,int height,int offset,Color color)
        {
            using var brush = new SolidBrush(color);
            int step = Math.Max(1,r.Height/114);
            int rows = Math.Max(1,height/(2*step));
            for (int i=-rows;i<=rows;i++)
            {
                int half = (int)Math.Round(width*.5*Math.Sqrt(1.0-i*i/(double)(rows*rows))/step)*step;
                if (half > 0) g.FillRectangle(brush,cx-half,cy+i*step+offset,half*2,step);
            }
        }
        // Inlaid tabletop with a raised wooden edge and candlelight.
        Oval(w,h,u,RGB(0x54283a));
        Oval(w,h,u/2,RGB(0xad613d));
        Oval(w,h,0,Gold);
        Oval(w-u,h-u/2,0,RGB(0x183738));
        Oval(w-2*u,h-u,0,RGB(0x257469));
        Oval(w-3*u,h-2*u,0,RGB(0x154e4c));
        for (int sign=-1;sign<=1;sign+=2)
        {
            int x = cx+sign*w*37/100;
            float wave = motion.Ambient ? MathF.Sin(motion.Now*.004f+sign) : 0;
            Box(g,new(x-u/2,cy-u,u,u*2),Gold,2,Night);
            Box(g,new(x-u/3,cy-u*2,u*2/3,u*2),Ink);
            UiMotion.Glow(g,x,cy-u*2,3*u,Gold,.52f+.1f*wave);
            Star(g,x,cy-u*2,u*2/3,Gold);
        }
        var display = page == Page.Recruit ? new CouncilPiece(Candidate,0,null) : Current;
        if (display == null)
        {
            DialogArt.Glyph(g,UiGlyph.Crown,new Point(cx-2*u,cy-2*u),Math.Max(1,u/2),Gold);
            return;
        }
        int size = Math.Min(w/4,r.Height*48/100);
        void Draw(int x,CouncilPiece p)
        {
            using var shadow = new SolidBrush(RGB(0x102e33));
            g.FillEllipse(shadow,x-size/2,cy+size/7,size,size/6);
            ForgeWindow.DrawFigure(g,new(x-size/2,cy-size*3/4,size,size),(int)p.Kind,p.Form);
        }
        bool preview = page == Page.Deck && !run.CouncilAttempted && RogueRun.NextRank(display.Kind)!=Kind.None;
        Draw(preview ? cx-w/6 : cx,display);
        if (preview)
        {
            Draw(cx+w/6,display.Promoted());
            int scale = Math.Max(1,u/4);
            DialogArt.Glyph(g,Arrow,new Point(cx-4*scale,cy-u-3*scale),scale,Gold);
        }
        if (flash>=0) UiMotion.Sparks(g,cx,cy-u,6*u,motion.Age(flash)/820f,noticeColor,14);
    }
}
