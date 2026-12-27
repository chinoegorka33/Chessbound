using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;

namespace ClassicChess
{
    internal sealed class BoardView : Control
    {
        private static readonly Color Light = BattleArt.RGB(0xedd4a7);
        private static readonly Color Dark = BattleArt.RGB(0x6556a0);
        private static readonly Color LightLast = Color.FromArgb(255, 223, 114);
        private static readonly Color DarkLast = Color.FromArgb(200, 166, 69);
        private static readonly Color SelectedColor = Color.FromArgb(255, 173, 54);
        private static readonly Color CheckColor = Color.FromArgb(252, 96, 115);
        private static readonly Color Marker = Color.FromArgb(141, 40, 32, 54);

        private static readonly Color WhiteTrail = Color.FromArgb(28, 83, 111);
        private static readonly Color BlackTrail = Color.FromArgb(91, 49, 27);
        private const int TravelMilliseconds = 245;
        private readonly Timer animationTimer = new Timer { Interval = 15 };
        private readonly Stopwatch animationClock = new Stopwatch();
        private readonly Queue<MoveFrame> animationQueue = new Queue<MoveFrame>();
        private MoveFrame animation;
        private bool ReturnsAfterHit => animation != null && animation.Before.Form(animation.Move.From)?.Id == 2 &&
            animation.Before.Landing(animation.Move) == animation.Move.From;
        private bool Returning => ReturnsAfterHit && animationClock.ElapsedMilliseconds >= TravelMilliseconds;
        private Position observedPosition;
        private int observedMoves, shownMoves;
        private bool classicPresentation, showTrails;
        private bool effects = true, animateMoves = true;
        private Func<int, RogueMark[]> marks;
        private bool heroTargets;
        private List<Move> available = new List<Move>();
        private Game game;
        private int selected = -1;
        internal RogueRun Standards { get; set; }
        internal MotionLayer EffectsLayer { get; set; }
        private long selectedAt = -1, impactAt = -1;
        private int impactSquare = -1;
        private Color impactColor;
        private int queuedFrom = -1, queuedTo = -1;
        public void MarkPremove(int from, int to)
        {
            queuedFrom = from;
            queuedTo = to;
            Invalidate();
        }
        private int inspected = -1;
        private int hovered = -1;
        private bool pressed;
        private bool showCoordinates = true, showHints = true;
        private bool disguised;
        private bool[] visibility;
        private int duckSelection = -1;
        private bool[] duckTargets;
        private readonly Timer duckTimer = new Timer { Interval = 15 };
        private readonly Stopwatch duckClock = new Stopwatch();
        private DuckAction? duckFlight;
        private bool flipped;
        public event Action<int> SquareClicked;
        public event Action<int> SquareInspected;
        public bool Animating { get { return animation != null || duckFlight.HasValue; } }
        public bool DuckAnimating { get { return duckFlight.HasValue; } }
        private int BoardSize { get { return game == null ? Position.ClassicSize : game.Position.Size; } }
        private int RankCount => Position.RankCountFor(BoardSize);
        private int LastSquare { get { return BoardSize * RankCount - 1; } }
        public int CoordinateWidth { get { return CoordinateWidthFor(BoardSize); } }
        internal static int CoordinateWidthFor(int size) { return Position.RankCountFor(size) >= 10 ? 22 : 12; }
        public bool ShowsCoordinates { get { return showCoordinates; } }

        internal static bool IsLightSquare(int square, int size) { return (square % size + square / size) % 2 == 1; }

        internal static Color TileColor(int square, int size, bool classic, bool fogged)
        {
            bool light = IsLightSquare(square, size);
            if (fogged) return light ? Color.FromArgb(106, 107, 118) : Color.FromArgb(77, 78, 89);
            return light ? Light : Dark;
        }

        public BoardView()
        {
            Cursor = Cursors.Hand;
            AccessibleName = Lang.Get("Шахматная доска");
            animationTimer.Tick += delegate
            {
                if (animationClock.ElapsedMilliseconds >= TravelMilliseconds * (ReturnsAfterHit && animateMoves ? 2 : 1)) ShowNextAnimation();
                Invalidate();
            };
            duckTimer.Tick += delegate
            {
                if (animation != null) return;
                if (!duckClock.IsRunning) duckClock.Start();
                if (duckClock.ElapsedMilliseconds >= TravelMilliseconds) StopDuckFlight();
                Invalidate();
            };
        }

        public void ShowPosition(Game game, int selected, List<Move> moves)
        {
            UpdateMotion(game);
            if (this.game != game) { hovered = -1; impactAt = selectedAt = -1; StopDuckFlight(); }
            if (this.selected != selected)
                selectedAt = selected >= 0 && !classicPresentation && EffectsLayer != null
                    ? EffectsLayer.Play(420) : -1;
            this.game = game;
            this.selected = selected;
            available = moves;
            Invalidate();
        }

        public void SetMutatorView(bool[] visible, bool disguise, int duckSquare, bool[] targets = null)
        {
            visibility = visible;
            disguised = disguise;
            duckSelection = duckSquare;
            duckTargets = targets;
        }

        public static bool IsDisguised(int piece)
        {
            return piece < 0 && Position.PieceKind(piece) < Kind.Queen;
        }

        public void AnimateDuck(int from, int to)
        {
            if (!animateMoves || !Visible || !SystemInformation.IsMenuAnimationEnabled) return;
            duckFlight = new DuckAction(from, to);
            duckClock.Reset();
            if (animation == null) duckClock.Start();
            duckTimer.Start();
        }

        private void StopDuckFlight()
        {
            duckFlight = null;
            duckClock.Reset();
            duckTimer.Stop();
        }

        public void SetRogueMarks(Func<int, RogueMark[]> provider) { marks = provider; }
        public void SetHeroTargets(bool visible) { heroTargets = visible; }
        public void SetInspected(int square) { inspected = square; Invalidate(); }
        public void SetEffects(bool motion, bool battle)
        {
            if (!battle) impactAt = -1;
            if (!DialogArt.HasGraphic(this, GraphicEffects.Transitions)) selectedAt = -1;
            if (animateMoves != motion || effects != battle) { FinishAnimation(); StopDuckFlight(); }
            animateMoves = motion;
            effects = battle && SystemInformation.IsMenuAnimationEnabled;
            Invalidate();
        }

        public void SetClassicPresentation(bool enabled)
        {
            classicPresentation = enabled;
            observedPosition = null;
            observedMoves = 0;
            FinishAnimation();
            StopDuckFlight();
            showTrails = false;
        }

        private void UpdateMotion(Game next)
        {
            int count = next.Moves.Count;
            if (game != next || observedPosition == null || observedMoves > count)
            {
                observedMoves = count;
                FinishAnimation();
                showTrails = count > 0;
            }
            else if (observedMoves < count)
            {
                for (int i = observedMoves; i < count; i++)
                {
                    Move move = next.Moves[i];
                    var before = next.BeforeMoves[i];
                    // Opponent moves must not reveal squares hidden by fog.
                    if (visibility != null && before.Side < 0 && (!visibility[move.From] || !visibility[move.To])) continue;
                    if (animateMoves || (effects && before.IsCapture(move)))
                        animationQueue.Enqueue(new MoveFrame(before, move, i + 1));
                }
                observedMoves = count;
                showTrails = true;
                if (!Visible) FinishAnimation();
                else if (animation == null) ShowNextAnimation();
            }
            observedPosition = next.Position;
        }

        private void ShowNextAnimation()
        {
            if (animationQueue.Count == 0) { FinishAnimation(); return; }
            animation = animationQueue.Dequeue();
            if (!classicPresentation && effects && EffectsLayer != null && animation.Before.IsCapture(animation.Move))
            {
                long start = EffectsLayer.Play(720,GraphicEffects.Battle);
                impactAt = start < 0 ? -1 : start + (animateMoves ? 185 : 0);
                impactSquare = animation.Move.To;
                impactColor = animation.Before.Side == 1 ? BattleArt.Gold : Royal.Rose;
            }
            shownMoves = animation.Number;
            animationClock.Restart();
            animationTimer.Start();
        }

        private void FinishAnimation()
        {
            animation = null;
            animationQueue.Clear();
            animationTimer.Stop();
            animationClock.Reset();
            shownMoves = observedMoves;
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible && Animating) { FinishAnimation(); StopDuckFlight(); }
            if (!Visible) selectedAt = impactAt = -1;
        }

        public void SetOptions(bool coordinates, bool hints)
        {
            showCoordinates = coordinates;
            showHints = hints;
            Invalidate();
        }

        public void SetOrientation(bool black)
        {
            flipped = black;
            hovered = -1;
            Invalidate();
        }

        private int SquareAt(int file, int row)
        {
            int square = (RankCount - 1 - row) * BoardSize + file;
            return flipped ? LastSquare - square : square;
        }

        private Rectangle Grid
        {
            get
            {
                int tile = Math.Min(Width / BoardSize, Height / RankCount);
                int width = tile * BoardSize, height = tile * RankCount;
                return new Rectangle((Width - width) / 2, (Height - height) / 2, width, height);
            }
        }

        internal Rectangle SquareBounds(int square)
        {
            var grid = Grid;
            int cellWidth = grid.Width / BoardSize, cellHeight = grid.Height / RankCount;
            if (flipped) square = LastSquare - square;
            return new Rectangle(grid.Left + square % BoardSize * cellWidth, grid.Top + (RankCount - 1 - square / BoardSize) * cellHeight, cellWidth, cellHeight);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            Rectangle grid = Grid;
            if (!grid.Contains(e.Location)) return;
            var action = e.Button == MouseButtons.Left ? SquareClicked : e.Button == MouseButtons.Right ? SquareInspected : null;
            if (action == null) return;
            if (animation != null) FinishAnimation();
            if (classicPresentation && e.Button == MouseButtons.Left) showTrails = false;
            Invalidate();
            action(SquareAt((e.X - grid.X) / (grid.Width / BoardSize), (e.Y - grid.Y) / (grid.Height / RankCount)));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var grid = Grid;
            int square = grid.Contains(e.Location)
                ? SquareAt((e.X - grid.X) / (grid.Width / BoardSize), (e.Y - grid.Y) / (grid.Height / RankCount)) : -1;
            if (square == hovered) return;
            hovered = square;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovered = -1;
            pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            pressed = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (game == null) return;
            Graphics graphics = e.Graphics;
            Rectangle grid = Grid;
            int cellWidth = grid.Width / BoardSize, cellHeight = grid.Height / RankCount;
            int cell = Math.Min(cellWidth,cellHeight);
            if (cell == 0) return;
            bool travelling = animation != null && animateMoves;
            bool flying = !travelling && duckFlight.HasValue && duckClock.IsRunning;
            int checkedKing = !travelling && game.Check ? game.Position.KingSquare(game.Position.Side) : -1;
            Move? last = classicPresentation || shownMoves == 0 ? (Move?)null : game.Moves[shownMoves - 1];
            Position position = travelling ? animation.Before : game.Position;
            var markings = marks == null ? null : marks(travelling ? animation.Number - 1 : game.Moves.Count);
            using (var marker = new SolidBrush(classicPresentation ? Marker : BattleArt.RGB(0x195332)))
            using (var bright = new SolidBrush(Color.FromArgb(255, 244, 204)))
            using (var bevel = new SolidBrush(Color.FromArgb(45, 32, 24, 49)))
            using (var shine = new SolidBrush(Color.FromArgb(36, 255, 235, 196)))

            using (var targetFrame = new Pen(BattleArt.Gold, Math.Max(3,cell/14)))
            using (var squareBrush = new SolidBrush(Light))
            using (var whiteTrail = new SolidBrush(WhiteTrail))
            using (var blackTrail = new SolidBrush(BlackTrail))
            using (var heroFrame = new Pen(Color.FromArgb(113, 228, 210), 3))
            using (var inspectInk = new SolidBrush(Color.FromArgb(249, 224, 160)))
            using (var duckMove = new SolidBrush(Color.FromArgb(145, 80, 52)))
            using (var checkInk = new SolidBrush(Color.FromArgb(255, 218, 170)))
            {
                for (int row = 0; row < RankCount; row++)
                for (int file = 0; file < BoardSize; file++)
                {
                    int square = SquareAt(file, row);
                    bool light = IsLightSquare(square, BoardSize);
                    Rectangle bounds = new Rectangle(grid.X + file * cellWidth, grid.Y + row * cellHeight, cellWidth, cellHeight);
                    bool fogged = visibility != null && !visibility[square];
                    Color color = TileColor(square, BoardSize, classicPresentation, fogged);
                    if (!fogged && selected < 0 && last.HasValue && (last.Value.From == square || last.Value.To == square))
                        color = light ? LightLast : DarkLast;
                    if (classicPresentation && square == selected) color = SelectedColor;
                    if (square == queuedFrom || square == queuedTo)
                        color = light ? Color.FromArgb(230, 141, 156) : Color.FromArgb(166, 75, 111);
                    if (square == checkedKing && !fogged) color = CheckColor;
                    squareBrush.Color = color;
                    graphics.FillRectangle(squareBrush, bounds);
                    if (square == position.HeroTarget || square == position.BonusSquare || position.ProtectedByHero(square) ||
                        (!travelling && heroTargets && game.CanTargetHero(square)))
                        graphics.DrawRectangle(heroFrame, Rectangle.Inflate(bounds, -3, -3));
                    if (classicPresentation)
                    {
                        graphics.FillRectangle(shine, bounds.X, bounds.Y, bounds.Width, 1);
                        graphics.FillRectangle(bevel, bounds.X, bounds.Bottom - 2, bounds.Width, 2);
                    }
                    else if (square == selected)
                    {
                        targetFrame.Color = BattleArt.RGB(0xffcf39);
                        graphics.DrawRectangle(targetFrame,Rectangle.Inflate(bounds,-cell/28-1,-cell/28-1));
                        if (selectedAt >= 0)
                        {
                            float pulse = UiMotion.Pulse(EffectsLayer.Age(selectedAt)/420f);
                            UiMotion.Glow(graphics,bounds.X+cell/2,bounds.Y+cell/2,cell,BattleArt.Gold,.65f*pulse);
                        }
                    }
                    if (pressed && hovered == square) graphics.FillRectangle(bevel, bounds);

                    int piece = position[square];
                    var obstacle = position.ObstacleAt(square);
                    if (!fogged && obstacle != Obstacle.None && (!flying || square != duckFlight.Value.To))
                        MutatorArt.DrawObstacle(graphics, bounds, obstacle);
                    else if (!fogged && piece != 0 && (!travelling || !animation.MovesFrom(square) && !(Returning && square == animation.Move.To)))
                    {
                        if (disguised && IsDisguised(piece)) MutatorArt.DrawChecker(graphics, bounds);
                        else {
                            DrawBoardFigure(graphics,bounds,piece,position.Form(square),markings == null ? RogueMark.None : markings[square]);
                        }
                    }
                    if(!classicPresentation && Standards!=null)
                        foreach(var flag in Standards.Flags)
                            if(flag.Square==square)
                                FlagArt.Marker(graphics,bounds,flag,Standards.Lit(flag),EffectsLayer?.Ambient==true);
                    if (square == duckSelection)
                        PixelArt.Corners(graphics, Rectangle.Inflate(bounds, -3, -3), bright, Math.Max(4, cell / 5));
                    if (!travelling && duckTargets != null && !fogged && duckTargets[square])
                    {
                        int size = Math.Max(5, cell / 7);
                        graphics.FillRectangle(hovered == square ? bright : duckMove,
                            bounds.X + (bounds.Width - size) / 2, bounds.Y + (bounds.Height - size) / 2, size, size);
                        if (hovered == square) PixelArt.Corners(graphics, Rectangle.Inflate(bounds, -3, -3), bright);
                    }
                    if (classicPresentation && showTrails)
                    {
                        for (int i = Math.Max(0, shownMoves - 2); i < shownMoves; i++)
                        {
                            Move trace = game.Moves[i];
                            if (trace.From != square && trace.To != square) continue;
                            int side = game.BeforeMoves[i].Side;
                            DrawTrail(graphics, bounds, side == 1 ? whiteTrail : blackTrail,
                                i == shownMoves - 1, trace.To == square);
                        }
                    }
                    if (!travelling && showHints && available.Exists(move => move.From == selected && move.To == square))
                    {
                        bool capture = available.Exists(move => move.From == selected && move.To == square && position.IsCapture(move));
                        if (!capture)
                        {
                            int dot = Math.Max(6, cell / (classicPresentation ? 6 : 5));
                            graphics.FillEllipse(marker, bounds.X + (bounds.Width - dot) / 2, bounds.Y + (bounds.Height - dot) / 2, dot, dot);
                        }
                        else if (classicPresentation) PixelArt.Corners(graphics, Rectangle.Inflate(bounds, -8, -8), marker, Math.Max(5, cell / 5));
                        else
                        {
                            targetFrame.Color = BattleArt.RGB(0xff314c);
                            graphics.DrawRectangle(targetFrame,Rectangle.Inflate(bounds,-cell/28-1,-cell/28-1));
                        }
                    }
                    if (square == hovered)
                        PixelArt.Corners(graphics, Rectangle.Inflate(bounds, classicPresentation ? -1 : -3, classicPresentation ? -1 : -3), bright);
                    if (!travelling && square == inspected && square != selected && square != duckSelection)
                        PixelArt.Corners(graphics, Rectangle.Inflate(bounds, -5, -5), inspectInk, 6);
                    if (effects && !fogged && square == checkedKing)
                        PixelArt.Corners(graphics, Rectangle.Inflate(bounds, -3, -3), checkInk, Math.Max(5, cell / 6));
                }
            }
            if (flying)
            {
                var flight = duckFlight.Value;
                MutatorArt.DrawObstacle(graphics, TravelBounds(flight.From, flight.To, duckClock), Obstacle.Duck);
            }
            if (animation != null)
            {
                double progress = Math.Min(1, animationClock.Elapsed.TotalMilliseconds / TravelMilliseconds);
                if (effects && (classicPresentation || EffectsLayer == null) && animation.Before.IsCapture(animation.Move) && progress > .35)
                    DrawCaptureFlash(graphics, cell, (progress - .35) / .65);
                if (travelling)
                {
                    DrawTravel(graphics, animation.Move.From, animation.Move.To, markings);
                    if (animation.RookFrom >= 0) DrawTravel(graphics, animation.RookFrom, animation.RookTo, markings);
                }
            }
            if (effects && !classicPresentation && impactAt >= 0 && (visibility == null || visibility[impactSquare]))
            {
                float t = EffectsLayer.Age(impactAt)/520f;
                var p = UiMotion.Center(SquareBounds(impactSquare));
                UiMotion.Sparks(graphics,p.X,p.Y,cell,t,impactColor,17);
                if (t is >= 0 and < .34f)
                    BattleArt.Star(graphics,p.X,p.Y,(int)(cell*.44f*(1-t/.34f)),BattleArt.Ink);
            }
            if (showCoordinates && !(Parent is ChessWindow)) DrawCoordinates(graphics, grid, false);
        }

        internal void DrawBattleCoordinates(Graphics g, Rectangle frame)
        {
            int cell = Width/BoardSize;
            int side = Math.Max(10, Math.Min((Left-frame.Left)*3/(classicPresentation ? 7 : 8),cell/2));
            int top = Math.Max(10, Math.Min((Top-frame.Top)*(classicPresentation ? 4 : 5)/8,cell*7/10));
            int size = Math.Max(8, Math.Min(cell/4, classicPresentation ? Math.Min(top, side)*3/4 : side/2));
            BattleArt.Box(g,Rectangle.Inflate(Bounds,2,2),BattleArt.RGB(0x140b1b));
            for (int i=0;i<RankCount;i++)
            {
                string rank = (SquareAt(0,i)/BoardSize+1).ToString();
                foreach (int x in new[]{Left-side,Right})
                    BattleArt.Title(g,rank,new Rectangle(x,Top+i*cell,side,cell),size);
            }
            for (int i=0;i<BoardSize;i++)
            {
                string file = ((char)('a'+SquareAt(i,0)%BoardSize)).ToString();
                foreach (int y in new[]{Top-top,Bottom})
                    BattleArt.Title(g,file,new Rectangle(Left+i*cell,y,cell,top),size+1);
            }
        }

        internal void DrawCoordinates(Graphics graphics, Rectangle grid, bool outside)
        {
            int cellWidth = grid.Width / BoardSize, cellHeight = grid.Height / RankCount;
            int cell = Math.Min(cellWidth,cellHeight);
            int side = outside ? 12 : Math.Max(12, cell / 6 + 1);
            int rankWidth = Math.Max(side, CoordinateWidth);
            using (var coordinate = PixelArt.Font(outside ? 9 : Math.Max(8, cell / 9)))
            using (var backing = new SolidBrush(Color.FromArgb(224, 34, 27, 48)))
            using (var ink = new SolidBrush(Color.FromArgb(255, 238, 201)))
            using (var align = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                for (int i = 0; i < RankCount; i++)
                {
                    int rankX = outside ? grid.Left - rankWidth - 2 : grid.Left + 2;
                    int rankY = grid.Top + i * cellHeight + (outside ? (cellHeight - side) / 2 : 2);
                    var rank = new Rectangle(rankX, rankY, rankWidth, side);
                    graphics.FillRectangle(backing, rank);
                    graphics.DrawString((SquareAt(0, i) / BoardSize + 1).ToString(), coordinate, ink, rank, align);
                }
                for (int i = 0; i < BoardSize; i++)
                {
                    int fileX = grid.Left + i * cellWidth + (outside ? (cellWidth - side) / 2 : cellWidth - side - 2);
                    int fileY = outside ? grid.Bottom + 1 : grid.Bottom - side - 2;
                    var file = new Rectangle(fileX, fileY, side, side);
                    graphics.FillRectangle(backing, file);
                    graphics.DrawString(((char)('a' + SquareAt(i, RankCount - 1) % BoardSize)).ToString(), coordinate, ink, file, align);
                }
            }
        }

        private void DrawCaptureFlash(Graphics graphics, int cell, double progress)
        {
            Rectangle target = SquareBounds(animation.Move.To);
            int x = target.Left + target.Width / 2;
            int y = target.Top + target.Height / 2;
            int radius = (int)(cell * (.15 + .40 * progress));
            int dot = Math.Max(2, cell / 12);
            using (var spark = new SolidBrush(Color.FromArgb((int)(230 * (1 - progress)), 255, 221, 147)))
            {
                for (int i = 0; i < 8; i++)
                {
                    double angle = i * (Math.PI / 4);
                    graphics.FillRectangle(spark, x + (int)(Math.Cos(angle) * radius) - dot / 2,
                        y + (int)(Math.Sin(angle) * radius) - dot / 2, dot, dot);
                }
            }
        }

        private static void DrawTrail(Graphics graphics, Rectangle bounds, Brush ink, bool recent, bool destination)
        {
            int inset = recent ? 4 : 8;
            var trace = Rectangle.Inflate(bounds, -inset, -inset);
            PixelArt.Corners(graphics, trace, ink, Math.Max(4, trace.Width / 5));
            if (destination)
                graphics.FillRectangle(ink, trace.Left + trace.Width / 3, trace.Bottom - 2, Math.Max(4, trace.Width / 3), 2);
        }

        private Rectangle TravelBounds(int source, int destination, Stopwatch clock)
        {
            Rectangle from = SquareBounds(source);
            Rectangle to = SquareBounds(destination);
            double elapsed = clock.Elapsed.TotalMilliseconds / TravelMilliseconds;
            double progress = clock == animationClock && ReturnsAfterHit
                ? Math.Clamp(1 - Math.Abs(1 - elapsed), 0, 1) : Math.Min(1, elapsed);
            double eased = progress * progress * (3 - 2 * progress);
            double lift = Math.Sin(progress * Math.PI) * from.Height / 4;
            if (from.Top == Grid.Top && to.Top == Grid.Top) lift = -lift;
            int x = from.X + (int)Math.Round((to.X - from.X) * eased);
            int y = from.Y + (int)Math.Round((to.Y - from.Y) * eased - lift);
            return new Rectangle(x, Math.Max(Grid.Top, y), from.Width, from.Height);
        }

        private void DrawBoardFigure(Graphics g, Rectangle bounds, int piece, Temper form, RogueMark mark)
        {
            ForgeWindow.DrawFigure(g,bounds,piece,form,mark);
        }

        private void DrawTravel(Graphics graphics, int from, int to, RogueMark[] markings)
        {
            Rectangle bounds = TravelBounds(from, to, animationClock);
            if (effects && !classicPresentation)
            {
                float t = Math.Clamp(animationClock.ElapsedMilliseconds/(float)TravelMilliseconds,0,1);
                if (Returning) t = 2-animationClock.ElapsedMilliseconds/(float)TravelMilliseconds;
                int w = bounds.Width;
                float lift = UiMotion.Pulse(t);
                using var shadow = new SolidBrush(Color.FromArgb((int)(96*lift),BattleArt.Night));
                graphics.FillEllipse(shadow,bounds.X+w/8,bounds.Bottom-w/6+(int)(lift*w/5),3*w/4,w/7);
                UiMotion.Glow(graphics,bounds.X+w/2,bounds.Y+w/2,w*2/3,
                    animation.Before.Side > 0 ? BattleArt.Gold : Royal.Rose,lift*.38f);
            }
            int piece = animation.Before[from];
            if (disguised && IsDisguised(piece)) MutatorArt.DrawChecker(graphics, bounds);
            else {DrawBoardFigure(graphics,bounds,piece,animation.Before.Form(from),markings == null ? RogueMark.None : markings[from]);}
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { animationTimer.Dispose(); duckTimer.Dispose(); }
            base.Dispose(disposing);
        }

        private sealed class MoveFrame
        {
            public readonly Position Before;
            public readonly Move Move;
            public readonly int Number, RookFrom = -1, RookTo = -1;

            public MoveFrame(Position before, Move move, int number)
            {
                Before = before;
                Move = move;
                Number = number;
                if (move.Special == Special.CastleShort) { RookFrom = move.From + 3; RookTo = move.From + 1; }
                if (move.Special == Special.CastleLong) { RookFrom = move.From - 4; RookTo = move.From - 1; }
            }

            public bool MovesFrom(int square) { return square == Move.From || square == RookFrom; }
        }

        public static void DrawPiece(Graphics graphics, Rectangle bounds, int piece)
        {
            PixelArt.DrawPiece(graphics, bounds, piece);
        }
    }
}
