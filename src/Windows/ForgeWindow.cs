using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess
{
    internal sealed class ForgeWindow : PixelDialog
    {
        internal static readonly Color Copper = Color.FromArgb(245, 163, 105);
        internal static readonly string[] Anvil =
            { "........", "........", "#######.", ".######.", "..####..", "...##...", "..####..", ".######." };

        private readonly Dictionary<(string, Size, bool), Font> fittedFonts = new();
        private readonly List<ArmyPicker.FloatingPiece> figures = new();
        private readonly Stopwatch time = new();
        private readonly MotionLayer motion = new();
        private readonly Panel smith = new() { BackColor = Color.Transparent, Cursor = Cursors.Hand };
        private readonly Button[] choices = [new Button(), new Button()];
        private readonly PixelButton purchase, undo, awaken, before, after;
        private readonly PixelButton[] queenStages = new PixelButton[3];
        private readonly bool doubleRolled;
        private bool compareOriginal;
        private int secondSquare = -1, secondId;
        private int stage;
        private readonly RogueRun run;
        private readonly Position position;
        private readonly Rectangle workshop, detail, roster, actions, diagram, info, speech;
        private readonly int unit, pad;
        private int square, choice, shown, pendingId, pendingSquare, saying;
        private long strike = -1, selection = -1, look = -1;
        private float attentionFrom;
        private bool watching, tempering;
        private float Attention => look < 0 ? 0 :
            attentionFrom + ((watching ? 1 : 0)-attentionFrom)*UiMotion.Ease(motion.Age(look)/200f);
        private bool failed;
        private readonly string[] sayings = {"Медь звенит. Сталь поёт.","Держи строй, я придержу искры.","Хороший клинок помнит каждый удар."};

        public ForgeWindow(RogueRun run, Size size, Func<int,bool> leave, ProfileProgress progress=null, bool developerMode=false)
            : base(Lang.Get("Закалочная"), size.Width, size.Height)
        {
            this.run = run;
            doubleRolled = run.DoubleTemper;
            position = run.Game.InitialPosition;
            unit = Math.Clamp(Height / 52, 11, 28);
            pad = unit + 2;
            int edge = unit / 2 + 3, gap = unit, split = Height * 61 / 100;
            workshop = new(edge, edge, Width * 26 / 100, split - gap - edge);
            detail = Rectangle.FromLTRB(workshop.Right + gap, edge, Width - edge, workshop.Bottom);
            actions = Rectangle.FromLTRB(Width - edge - Math.Max(185, Width * 23 / 100), split, Width - edge, Height - edge);
            roster = Rectangle.FromLTRB(edge, split, actions.Left - gap, actions.Bottom);
            int grid = Math.Min(detail.Width * 34 / 100, detail.Height - 6 * pad);
            diagram = new(detail.Right - pad - grid, detail.Y + (detail.Height - grid)/2, grid, grid);
            info = Rectangle.FromLTRB(detail.X + pad, detail.Y + pad, diagram.X - pad, detail.Bottom - pad);
            int close = Math.Clamp(2 * unit, 32, 50);
            Royal.CloseButton((PixelButton)CancelButton,new(detail.Right-pad/2-close,detail.Top+pad/2,close,close));
            int title = workshop.Height / 8;
            smith.SetBounds(workshop.X + pad, workshop.Top + title, workshop.Width - 2*pad, workshop.Height * 56 / 100);
            speech = Rectangle.FromLTRB(smith.Left, smith.Bottom + gap/2, smith.Right, workshop.Bottom - pad);
            int half = (CancelButton.Left - diagram.X - gap/2) / 2;
            int top = detail.Y + gap/2;
            int tabHeight = Math.Min(4*unit, diagram.Top - top - gap/3);
            before = CompareButton(true, new(diagram.X, top, half - 2, tabHeight));
            after = CompareButton(false, new(diagram.X + half, top, half - 2, tabHeight));
            smith.Paint += DrawSmith;
            smith.MouseEnter += delegate { Look(true); };
            smith.MouseLeave += delegate { Look(false); };
            smith.Click += delegate
            {
                saying = (saying + 1) % sayings.Length;
                if (strike < 0 || motion.Age(strike) > 1370)
                {
                    tempering = false;
                    strike = motion.Play(1370);
                }
                Invalidate();
            };
            Controls.Add(smith);
            int step = info.Height * 39 / 100;
            for (int i = 0; i < choices.Length; i++)
            {
                int n = i;
                var card = choices[i];
                card.SetBounds(info.X, info.Y + info.Height * 22 / 100 + i*step, info.Width, step - gap/2);
                card.Paint += (_,e) => DrawChoice(e.Graphics, card, First+n);
                card.Click += delegate { choice = First+n; stage = 0; compareOriginal = false; RefreshSelection(); };
                card.MouseEnter += delegate { ShowRule(First+n); };
                card.MouseLeave += delegate { ShowRule(choice); };
                card.GotFocus += delegate { if (ShowFocusCues) ShowRule(First+n); };
                card.LostFocus += delegate { ShowRule(choice); };
                Controls.Add(card);
            }
            awaken = new PixelButton("", Purple) { BattleFace = Purple };
            awaken.SetBounds(info.Right-info.Width*43/100,info.Top,info.Width*43/100, Math.Max(29,info.Height/8));
            awaken.Click += delegate
            {
                compareOriginal = false;
                stage = (stage + 1) % (choice == 9 ? 3 : 2);
                selection = motion.Play(540);
                ShowRule(choice);
                GameAudio.Play(AudioCue.ForgeSelect);
            };
            Controls.Add(awaken);
            var track = choices[1].Bounds;
            int width = (track.Width + gap/3) / queenStages.Length;
            for (int i = 0; i < queenStages.Length; i++)
            {
                int n = i;
                var form = QueenStage(n);
                var tile = new PixelButton("", Purple)
                {
                    Bounds = new(track.X+n*width,track.Y,width-gap/3,track.Height),
                    AccessibleName = Lang.Get(form.Name)
                };
                tile.RoyalPaint = (g, r, hot) =>
                {
                    bool active = !compareOriginal && stage == n;
                    Royal.TileBox(g, Rectangle.Inflate(r,-2,-2), active, hot, true);
                    int size = Math.Min(r.Width-12, r.Height/2);
                    if (active) UiMotion.Glow(g,r.Width/2,unit/2+size/2,size,Gold,.2f);
                    DrawFigure(g,new((r.Width-size)/2,unit/2,size,size),(int)Kind.Queen,form);
                    int label = r.Height/5;
                    Title(g,Lang.Get(form.Name),new(6,r.Height*55/100,r.Width-12,label),unit,active ? Gold : Ink);
                    Title(g,Lang.Get(n == 0 ? "После закалки" : n == 1 ? "7 ходов" : "Ещё 4 взятия"),
                        new(6,r.Height*74/100,r.Width-12,label),Math.Max(9,unit*4/5),Muted);
                };
                tile.Click += delegate
                {
                    compareOriginal = false;
                    stage = n;
                    selection = motion.Play(540);
                    ShowRule(choice);
                    GameAudio.Play(AudioCue.ForgeSelect);
                };
                queenStages[n] = tile;
                Controls.Add(tile);
            }
            var allies = Enumerable.Range(0,position.SquareCount).Where(i => position[i] > 0 && position[i] < (int)Kind.King).OrderBy(i => position[i]);
            foreach (int sq in allies)
            {
                var kind = (Kind)position[sq];
                var f = new ArmyPicker.FloatingPiece(sq,kind,sq,figures.Count,time,position.Size) { ShowTemper = true };
                f.Click += delegate { SelectPiece(sq); };
                figures.Add(f);
                Controls.Add(f);
            }

            var area = Rectangle.Inflate(actions,-pad,-pad);
            PixelButton Action(string label, Color face, int start, int height)
            {
                var button = new PixelButton(Lang.Get(label),face) { BattleFace = face };
                button.SetBounds(area.X, area.Y + area.Height*start/100, area.Width, area.Height*height/100);
                Controls.Add(button);
                return button;
            }
            purchase = Action("Закалить", RGB(0x24735e), 19, 23);
            undo = Action("Отменить закалку", Purple, 46, 22);
            var next = Action("К бою", Gold, 76, 23);
            purchase.Click += delegate
            {
                if (pendingId == 0) { pendingSquare = square; pendingId = choice; }
                else { secondSquare = square; secondId = choice; }
                compareOriginal = false;
                tempering = true;
                strike = motion.Play(1370);
                RefreshSelection();
                GameAudio.Play(AudioCue.Upgrade);
            };
            undo.Click += delegate
            {
                if (secondId != 0) { strike = -1; secondId = 0; SelectPiece(secondSquare); }
                else if (pendingId != 0) { strike = -1; pendingId = 0; SelectPiece(pendingSquare); }
                GameAudio.Play(AudioCue.Refund);
            };
            next.Click += delegate
            {
                if (run.ForgeCheckout(pendingSquare,pendingId,()=>leave(run.ForgeRanks),
                    secondSquare,secondId)) DialogResult = DialogResult.OK;
                else { failed = true; Invalidate(); }
            };
            SelectPiece(figures.Count > 0 ? figures[0].Square : position.KingSquare(1));
            Controls.Add(motion);
            motion.BringToFront();
            motion.Paint += (_,e) => DrawEffects(e.Graphics);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            GameAudio.Play(AudioCue.ForgeEnter);
            motion.SetAmbient(HasDialogGraphic(GraphicEffects.Ambient));
            if (motion.Ambient) time.Start();
            selection = motion.Play(540);
        }

        private void Look(bool over)
        {
            attentionFrom = Attention;
            watching = over;
            look = motion.Play(220);
        }

        private int SelectedKind => position[square];
        private int First => SelectedKind <= 5 ? 2*SelectedKind-1 : 0;
        private Temper Current(int sq) => secondId != 0 && secondSquare == sq ? new Temper(secondId) :
            pendingId != 0 && pendingSquare == sq ? new Temper(pendingId) : position.Form(sq);

        private int Load => run.ForgeCost(pendingSquare, pendingId, secondSquare, secondId);
        private int TemperedCount => run.TemperedCount +
            (pendingId != 0 && position.Form(pendingSquare) == null ? 1 : 0) +
            (secondId != 0 && position.Form(secondSquare) == null ? 1 : 0);
        private static Temper QueenStage(int index) => new(9,Moves:index > 0 ? 7 : 0,Takes:index == 2 ? 4 : 0);
        private int Count => secondId != 0 ? 2 : pendingId != 0 ? 1 : 0;

        private PixelButton CompareButton(bool original, Rectangle bounds)
        {
            string label = Lang.Get(original ? "До" : "После");
            var tab = new PixelButton(label, Purple) { Bounds = bounds };
            tab.RoyalPaint = (g,r,hot) =>
            {
                bool current = original == compareOriginal;
                Royal.TileBox(g,Rectangle.Inflate(r,-2,-2),current,hot);
                var form = original ? position.Form(square) : PreviewForm();
                int side = Math.Min(r.Height-8,r.Width/3);
                DrawFigure(g,new(4,(r.Height-side)/2,side,side),SelectedKind,form);
                int price = ArmyDraft.Price((Kind)SelectedKind,form);
                Title(g,label + (run.DraftRoute ? " · " + price : ""),
                    new(side+5,0,r.Width-side-10,r.Height),unit,current ? Gold : Ink);
            };
            tab.Click += delegate
            {
                compareOriginal = original;
                selection = motion.Play(540);
                ShowRule(choice);
                GameAudio.Play(AudioCue.ForgeSelect);
            };
            Controls.Add(tab);
            return tab;
        }

        private void SelectPiece(int sq)
        {
            if (square != sq) selection = motion.Play(540);
            square = sq;
            compareOriginal = false;
            var form = Current(sq);
            stage = form switch { { Id:4, Takes:>=2 } => 1, { Id:9, Takes:>=4 } => 2, { Id:9, Moves:>=7 } => 1, _ => 0 };
            choice = form?.Id ?? First;
            RefreshSelection();
        }

        private void RefreshSelection()
        {
            failed = false;
            int count = figures.Count;
            int width = roster.Width - 2*pad;
            int cols = Math.Max(1, Math.Min(count, width / Math.Max(52,unit*5)));
            int rows = Math.Max(1, (count + cols - 1) / cols);
            int tile = width / cols, height = (roster.Height - 5*unit) / rows;
            for (int i = 0; i < count; i++)
            {
                var f = figures[i];
                f.Temper = Current(f.Square);
                f.Present(f.Original, f.Square == square, 0, true);
                int inRow = Math.Min(cols,count - i/cols*cols);
                f.SetBounds(roster.X + (roster.Width - inRow*tile)/2 + i%cols*tile + 2,
                    roster.Y + 3*unit + i/cols*height, tile-4, height-4);
            }
            for (int i = 0; i < choices.Length; i++)
            {
                int id = First+i;
                choices[i].Visible = First > 0 && id <= 9;
                if (First > 0 && id <= 9)
                {
                    choices[i].Text = Lang.Get(Temper.Names[id]);
                    choices[i].AccessibleName = choices[i].Text + " · " + Lang.Get(Temper.Lore[id]);
                }
            }
            bool staged = pendingId != 0 && pendingSquare == square || secondId != 0 && secondSquare == square;
            int cost = run.ForgeCost(square,choice,pendingSquare,pendingId);
            bool fits = !run.DraftRoute || cost <= run.ArmyLimit;
            bool available = Count < (doubleRolled ? 2 : 1);
            bool temporary = run.TemporaryForgeTarget(square);
            bool atLimit = TemperedCount >= run.TemperLimit && position.Form(square) == null;
            purchase.Enabled = fits && choice > 0 && available && !staged && !temporary && !atLimit && choice != position.Form(square)?.Id;
            int delta = cost - Load;
            purchase.Text = temporary ? Lang.Get("Временная фигура") :
                staged || !available ? Lang.Get("Закалено") : atLimit ? Lang.Get("Лимит закалки") :
                !fits ? Lang.Get("Не хватает лимита") :
                run.DraftRoute && delta != 0 ? Lang.Get("Закалить") + " · " + (delta > 0 ? "+" : "") + delta : Lang.Get("Закалить");
            undo.Enabled = pendingId != 0;
            ShowRule(choice);
        }

        private void ShowRule(int id)
        {
            if (id != shown) selection = motion.Play(540);
            shown = id;
            if (id != choice) compareOriginal = false;
            before.Visible = after.Visible = First != 0;
            foreach (var tile in queenStages)
            {
                tile.Visible = First == 9;
                if (tile.Visible) tile.Invalidate();
            }
            before.Invalidate();
            after.Invalidate();
            awaken.Visible = choice is 4 or 8 or 9;
            awaken.Text = Lang.Get(stage == 0 ? choice == 8 ? "Гарнизон" : "Пробуждение" :
                choice == 9 && stage == 1 ? "Императрица" : "Исходная форма");
            Invalidate();
        }

        private Temper PreviewForm()
        {
            if (shown == 0) return null;
            if (shown == choice && stage > 0)
                return shown switch
                {
                    4 => new Temper(4,Takes:2),
                    8 => new Temper(8,Passenger:Kind.Knight),
                    9 => QueenStage(stage),
                    _ => new Temper(shown)
                };
            return new Temper(shown);
        }

        private void Words(Graphics g, string text, Rectangle box, Color color, bool center = true, bool large = false)
        {
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter;
            if (center) flags |= TextFormatFlags.HorizontalCenter;
            var key = (text, box.Size, large);
            if (!fittedFonts.TryGetValue(key, out var font))
            {
                int start = large ? Math.Clamp(Height / 29, 17, 40) : Math.Clamp(Height / 42, 12, 24);
                for (int size = start; ; size--)
                {
                    font = new Font("BoldPixels",size,FontStyle.Regular,GraphicsUnit.Pixel);
                    if (size == 9 || TextRenderer.MeasureText(text,font,box.Size,flags).Height <= box.Height) break;
                    font.Dispose();
                }
                fittedFonts.Add(key,font);
            }
            TextRenderer.DrawText(g,text,font,box,color,flags);
        }

        private void DrawChoice(Graphics g, Button card, int id)
        {
            bool selected = id == choice;
            var r = Rectangle.Inflate(card.ClientRectangle,-2,-2);
            Royal.TileBox(g,r,selected,shown == id && (!selected || card.Focused && ShowFocusCues));
            int inset = Math.Max(6,unit*2/3);
            int side = Math.Min(r.Height/3, unit*3);
            var form = Current(square)?.Id == id ? Current(square) : new Temper(id);
            DrawFigure(g, new(inset,inset,side,side), SelectedKind, form);
            bool applied = Current(square)?.Id == id;
            string state = applied ? Lang.Get("Закалено") : selected ? Lang.Get("Выбрано") : "";
            int badge = state.Length == 0 ? 0 : r.Width / 4;
            Title(g, Lang.Get(form.Name), new(inset*2+side,inset,r.Width-inset*3-side-badge,side), unit+2, selected ? Gold : Ink,-1);
            if (badge > 0) Title(g,state,new(r.Right-inset-badge,inset,badge,side),Math.Max(9,unit*3/4),applied ? Gold : Mint,1);
            Words(g, Lang.Get(Temper.Lore[id]), Rectangle.FromLTRB(inset+3,inset+side,r.Right-inset-3,r.Bottom-3),Ink,false,true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            Box(g,ClientRectangle,Night);
            bool pattern = HasDialogGraphic(GraphicEffects.Background);
            Frame(g,workshop,0xd18a56,unit,pattern);
            Frame(g,detail,0x9660c0,unit,pattern);
            Frame(g,roster,0x588ed6,unit,pattern);
            Frame(g,actions,0xeec73f,unit,pattern);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Title(g,Text,new(smith.Left,workshop.Y,smith.Width,smith.Top-workshop.Y),unit*3/2,Gold);
            Box(g,smith.Bounds,RGB(0x302032),3,Copper);
            Box(g,speech,Night,3,RGB(0x78548b));
            Words(g,Lang.Get(sayings[saying]),Rectangle.Inflate(speech,-unit/2,-3),Ink,true,true);
            string heading = RogueRun.PieceName((Kind)SelectedKind);
            if (square >= 0) heading += " " + Position.Name(square,position.Size).ToUpperInvariant();
            Title(g,heading,new(info.X,info.Y,awaken.Visible ? info.Width*55/100 : info.Width,info.Height/9),unit*3/2,Gold,-1);
            var preview = PreviewForm();
            string origin = Lang.Get(position.Form(square)?.Name ?? Temper.Names[0]);
            string result = shown == 8 && stage > 0 && choice == 8 ? Lang.Get("Цитадель с конём") :
                Lang.Get(preview?.Name ?? Temper.Names[0]);
            string description = origin == result ? Lang.Get("Сейчас") + " · " + origin : origin + "  >  " + result;
            Title(g,description,new(info.X,info.Y+info.Height/9,info.Width,info.Height/10),unit,compareOriginal ? Muted : Mint,-1);
            if (First == 0)
                Words(g,Lang.Get("Короля нельзя закалить. Выберите другую фигуру."), choices[0].Bounds,Ink,false,true);
            DrawDiagram(g);
            string load = run.DraftRoute ? "   ·   " + Lang.Format("Лимит {0}/{1}",Load,run.ArmyLimit) : "";
            Title(g,Lang.Get("Твои фигуры") + load,new(roster.Left+pad,roster.Top,roster.Width*2/3-pad,3*unit),unit+2,Ink,-1);
            Title(g,Lang.Format("Закалки {0}/{1}",Count,doubleRolled ? 2 : 1),
                new(roster.Left+roster.Width*2/3,roster.Top,roster.Width/3-pad,3*unit),unit,doubleRolled ? Mint : Gold,1);
            Words(g,Lang.Get("Закалка бесплатна. Все улучшения действуют до конца забега."),
                new(roster.Left+pad,roster.Bottom-2*unit,roster.Width-2*pad,unit*2-3),Muted,false);
            var area = Rectangle.Inflate(actions,-pad,-pad);
            Title(g,failed ? Lang.Get("Не удалось сохранить") :
                Lang.Format("Закалено фигур {0}/{1}",TemperedCount,run.TemperLimit),
                new(area.X,area.Y,area.Width,area.Height*15/100),unit+1,failed ? DialogArt.Rose : Gold);
        }

        // A shared plinth and stepped shadows keep each silhouette in the board's pixel style.
        private static readonly string[][] Sprites={
            Array.Empty<string>(),
            new[]{
                "............#...",
                "...........#a#..",
                ".....###..#*ab#.",
                "....#*aa#.#aab#.",
                "...#*ooab#.#b#..",
                "...#o####+##o#..",
                "...#+#*#*#.#o#..",
                "....#+++###ao#..",
                "...#aaabb#*oo#..",
                "...#*oo+#o##o#..",
                "....#oo+#..#o#..",
                "...#*ooo+###o#..",
                "..###########...",
                "..#**oooo+++#...",
                ".#############..",
                "................"},
            // Hood, crescent blade and staff.
            new[]{
                ".......#######..",
                ".....##******##.",
                "....#**######o#.",
                "...#*##.....#o#.",
                "...##.####..#o#.",
                ".....#*aab#.#o#.",
                "....#*a##ab##o#.",
                "....#a#a#a#b#o#.",
                "....#ab###b##o#.",
                ".....#*oob##*o#.",
                "....#aabbb#*#o#.",
                "...#*aabba#+#o#.",
                "...##########o#.",
                "..#**oooo++##+#.",
                ".#############..",
                "................"},
            // A knight with a trailing flame mane.
            new[]{
                "................",
                "......##....#...",
                ".....#*##..#a#..",
                "....#**oo##*b#..",
                "...#**ooo+aab##.",
                "..#*#oo#oo+baaa#",
                ".#**oooooo+#bb#.",
                ".#*+##*oo+#*a#..",
                "..##.#oo+#*ab##.",
                "....#*oo+##baa#.",
                "...#**ooo+##b#..",
                "...#*ooooo+##...",
                "..###########...",
                "..#**oooo+++#...",
                ".#############..",
                "................"},
            // Armoured horse with a swept crest and a bright visor.
            new[]{
                ".......#........",
                ".....##a####....",
                "....#*aaaaab#...",
                "....#**##bbb##..",
                "...#**ooo##ba#..",
                "..#*ooo##o+###..",
                ".#*o##aa#oo+b#..",
                ".#*oo###ooo+b#..",
                "..###.#*oo+#b#..",
                ".....#*oo+##b#..",
                "....#*ooo+####..",
                "...#*aaabb++#...",
                "..###########...",
                "..#**oooo+++#...",
                ".#############..",
                "................"},
            new[]{
                "......#.........",
                ".....#a#...###..",
                "....#*oo#.#***#.",
                "...#*oo#+##aaa#.",
                "...#oo#o+#*#b#*#",
                "...#o#oo+#a#*#a#",
                "....#oo+#.##b##.",
                "...#aabb#..#o#..",
                "....#*o+###*o#..",
                "...#*oo+oo##o#..",
                "...#ooo++#.#o#..",
                "..#*ooab++##o#..",
                "..###########...",
                "..#**oooo+++#...",
                ".#############..",
                "................"},
            new[]{
                "...##.....##....",
                "..#a*#...#*a#...",
                "..#*oo###oo+#...",
                "..#*oaaooao+#...",
                "..#o#ooaoo#+#...",
                "..#oa##o##a+#...",
                "...#oo*#*o+#....",
                "....#+ooo+#..##.",
                "...#aaabbb#.#a#.",
                "....#*oo+#.#ab#.",
                "...#*oao++#ab#..",
                "..#*oaao++bb#...",
                "..###########...",
                "..#**oooo+++#...",
                ".#############..",
                "................"},
            new[]{
                ".............###",
                "...........##*a#",
                "..........#**aa#",
                ".........#*aaa#.",
                "...##.####ab##..",
                "..#*o#*oo#*b#...",
                "..#oooooooo+####",
                "...#aaabbb+##*a#",
                "....#*ooo+##ab#.",
                "....#*ooo+#bb#..",
                "...#*oooo++##...",
                "..#*ooaaa+++#...",
                "..###########...",
                "..#**oooo+++#...",
                ".#############..",
                "................"},
            new[]{
                ".......#........",
                "......#a#.......",
                ".....#*ab#......",
                "..##.#####.##...",
                ".#*o#*o#*o#*o#..",
                ".#oooooooooo+#..",
                "..#++aabb+++#...",
                "..#*o#oo#oo+#...",
                "..#oo####oo+#...",
                "..#o#*aa+#o+#...",
                ".#*o#aaab#oo+#..",
                ".#oo#abb+#oo+#..",
                "..###########...",
                "..#**oooo+++#...",
                ".#############..",
                "................"},
            new[]{
                ".......#........",
                "......#a#.......",
                "..##..#b#..##...",
                ".#*a##*o*##a*#..",
                "..#oaaoooaao#...",
                "..#*oooaooo+#...",
                "...#aabbabb#....",
                "....#*ooo+#.....",
                ".....#*o+#......",
                "....#*aaa+#.....",
                "...#*oaba++#....",
                "..#*oooaoo++#...",
                "..###########...",
                "..#**oooo+++#...",
                ".#############..",
                "................"}};

        private static readonly Bitmap[] TemperedPieces = Enumerable.Range(0,22).Select(index =>
        {
            int id = index >= 18 ? 9 : index % 9 + 1;
            var (light, shadow) = id switch
            {
                3 or 5 or 6 => (0xffc448, 0xe15d35),
                7 or 9 => (0xf9a8eb, 0x9c5eb8),
                _ => (0x80eace, 0x377a87)
            };
            if (index >= 18)
                (light, shadow) = index % 2 == 0 ? (0xffdf67, 0xd3812a) : (0xe3bdff, 0x9f66ee);
            return PixelArt.TemperSprite(Sprites[id], light, shadow, index is >= 9 and < 18 or >= 20);
        }).ToArray();

        internal static void DrawFigure(Graphics g,Rectangle bounds,int piece,Temper f,RogueMark mark=RogueMark.None)
        {
            if(f==null){PixelArt.DrawPiece(g,bounds,piece,mark:mark);return;}
            int side = Math.Min(bounds.Width,bounds.Height);
            var dest = new Rectangle(bounds.X+(bounds.Width-side)/2,bounds.Y+(bounds.Height-side)/2,side,side);
            int index = f.Id == 9 && f.Moves >= 7 ? 18 + (piece < 0 ? 2 : 0) + (f.Takes >= 4 ? 1 : 0)
                : f.Id - 1 + (piece < 0 ? 9 : 0);
            g.DrawImage(TemperedPieces[index],dest,new Rectangle(0,0,16,16),GraphicsUnit.Pixel);
        }
        private void DrawDiagram(Graphics g)
        {
            var form = compareOriginal ? position.Form(square) : PreviewForm();
            TemperDiagram.Draw(g, diagram, SelectedKind, form, shown is 7 or 9 ? 10 : 9, motion.Age(selection));
            int h = (detail.Bottom - diagram.Bottom - 4)/2;
            Words(g,Lang.Get("Точка — ход"),new(diagram.X,diagram.Bottom,diagram.Width,h),Gold);
            Words(g,Lang.Get("Крест — взятие"),new(diagram.X,diagram.Bottom+h,diagram.Width,h),DialogArt.Rose);
        }
        private void DrawSmith(object sender, PaintEventArgs e)
        {
            long age = motion.Age(strike);
            if (age >= 1370) age = -1;
            long ms = motion.Ambient ? time.ElapsedMilliseconds : age >= 0 || Attention > 0 ? 0 : -1;
            RoyalScenes.Draw(e.Graphics, smith.ClientRectangle, Royal.Smith, ms, age, attention: Attention);
        }

        private void DrawEffects(Graphics g)
        {
            long change = motion.Age(selection);
            if (change is >= 0 and < 540)
            {
                int slot = shown - First;
                if (slot >= 0 && slot < choices.Length && choices[slot].Visible)
                    UiMotion.Shine(g,Rectangle.Inflate(choices[slot].Bounds,-5,-5),change/450f,Mint,50);
                var piece = figures.Find(f => f.Square == square);
                if (piece != null) UiMotion.Shine(g,Rectangle.Inflate(piece.Bounds,-4,-4),change/470f,Gold);
            }
            long age = motion.Age(strike)-RoyalScenes.Strike;
            if (!tempering || pendingId == 0 || age is < 0 or >= 980) return;
            var tempered = figures.Find(f => f.Square == (secondId != 0 ? secondSquare : pendingSquare));
            if (tempered == null || !tempered.Visible) return;
            var finish = UiMotion.Center(tempered.Bounds);
            finish.Y -= tempered.Height/10;
            float scale = Math.Min(smith.Width/116f,smith.Height/93f);
            var anvil = new Point(smith.Left+smith.Width/2-(int)(7*scale),
                smith.Top+smith.Height/2+(int)(13.5f*scale));
            UiMotion.Trace(g,anvil,finish,Math.Max(2,unit/3),age/380f,Copper);
            UiMotion.Sparks(g,finish.X,finish.Y,Math.Min(tempered.Width,tempered.Height)*2/3,
                (age-340)/640f,Gold,20);
            UiMotion.Shine(g,Rectangle.Inflate(tempered.Bounds,-4,-4),(age-330)/540f,Ink,92);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) foreach (var font in fittedFonts.Values) font.Dispose();
            base.Dispose(disposing);
        }
    }
}
