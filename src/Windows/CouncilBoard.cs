using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed class CouncilBoard : Control
{
    private readonly RogueRun run;
    private readonly Action<int,int> move;
    private Position Position => run.Game.InitialPosition;
    private int Cell => Math.Max(1,Math.Min(Width/(Position.Size+1),Height/(Position.RankCount+1)));
    private int X0 => (Width-Cell*Position.Size)/2;
    private int Y0 => (Height-Cell*(Position.RankCount+1))/2;
    private bool[] visibleCells, editable, targets;
    private int pressed = -1, hover = -1, cursor;
    private Point pointer;
    private bool dragging;
    internal int Selected { get; private set; } = -1;
    internal bool CanPin { get; private set; }

    internal CouncilBoard(RogueRun run, Action<int,int> move)
    {
        this.run = run;
        this.move = move;
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    internal void RefreshPosition()
    {
        visibleCells = run.HasMutator(RunMutator.Fog) ? Position.WhiteVisibility(run.Game.Legal) : null;
        editable = Enumerable.Range(0,Position.SquareCount).Select(s => run.CanArrange(s)).ToArray();
        CanPin = Enumerable.Range(0,editable.Length).Any(s => editable[s] && !run.IsPinned(s));
        cursor = Math.Max(0,Array.IndexOf(editable,true));
        pressed = hover = -1;
        dragging = false;
        SelectSquare(-1);
    }

    internal Rectangle Square(int id) => new(X0 + id%Position.Size*Cell,
        Y0 + (Position.RankCount-1-id/Position.Size)*Cell,Cell,Cell);

    private int HitSquare(Point point)
    {
        int x = point.X-X0, y = point.Y-Y0;
        if (x < 0 || y < 0 || x >= Cell*Position.Size || y >= Cell*Position.RankCount) return -1;
        return (Position.RankCount-1-y/Cell)*Position.Size + x/Cell;
    }

    private void SelectSquare(int id)
    {
        Selected = id;
        targets = id < 0 ? null : Enumerable.Range(0,Position.SquareCount)
            .Select(s => run.CanArrange(id,s)).ToArray();
        if (id >= 0) GameAudio.Play(AudioCue.ForgeSelect);
        Invalidate();
    }

    private void Activate(int id)
    {
        if (id >= 0 && targets?[id] == true) move(Selected,id);
        else if (id >= 0 && editable[id] && Selected != id) SelectSquare(id);
        else SelectSquare(-1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        pressed = e.Button == MouseButtons.Left ? HitSquare(e.Location) : -1;
        if (pressed < 0) SelectSquare(-1);
        else cursor = pressed;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        pointer = e.Location;
        hover = HitSquare(pointer);
        if (!dragging && pressed >= 0 && editable[pressed] && hover != pressed)
        {
            dragging = true;
            if (Selected != pressed) SelectSquare(pressed);
        }
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        int from = pressed, to = HitSquare(e.Location);
        pressed = -1;
        dragging = false;
        if (from >= 0 && from != to && editable[from])
        {
            if (to >= 0 && run.CanArrange(from,to)) move(from,to);
            else SelectSquare(-1);
        }
        else if (from >= 0 && from == to) Activate(to);
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int w = Position.Size;
        switch (e.KeyCode)
        {
            case Keys.Left: if (cursor%w > 0) cursor--; break;
            case Keys.Right: if (cursor%w < w-1) cursor++; break;
            case Keys.Up: if (cursor+w < Position.SquareCount) cursor+=w; break;
            case Keys.Down: if (cursor>=w) cursor-=w; break;
            case Keys.Space: case Keys.Enter: Activate(cursor); break;
            default: return;
        }
        e.Handled = true;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int n = Cell, w = Position.Size;
        int focus = Focused && ShowFocusCues ? cursor : hover;
        int inset = Math.Max(2,n/12);
        bool masks = run.HasMutator(RunMutator.Disguise);
        for (int id=0;id<Position.SquareCount;id++)
        {
            var r = Square(id);
            int rank=id/w, file=id%w;
            bool light = (rank+file)%2!=0;
            bool target = targets?[id] == true;
            bool fog = visibleCells?[id] == false;
            Color tile = fog ? RGB(light ? 0x40344e : 0x372b47) :
                rank < 4 ? RGB(light ? 0x91b3a5 : 0x567c79) : RGB(light ? 0x977889 : 0x735978);
            Box(g,r,id==Selected ? Gold : target && id==focus ? Mint : tile);
            if (file==0) Title(g,(rank+1).ToString(),new(X0-n/2,r.Y,n/2,n),n/4,rank<4 ? Mint : Muted);
            if (rank==0) Title(g,((char)('a'+file)).ToString(),new(r.X,r.Bottom,n,n/2),n/4,Muted);
            // Fog conceals the enemy, but should not hide legal deployment targets.
            if (fog && !target) continue;
            var inner = Rectangle.Inflate(r,-inset,-inset);
            int piece = Position[id];
            if (Position.ObstacleAt(id) != Obstacle.None) MutatorArt.DrawObstacle(g,inner,Position.ObstacleAt(id));
            if (piece != 0 && !(dragging && id==pressed))
            {
                if (masks && BoardView.IsDisguised(piece)) MutatorArt.DrawChecker(g,inner);
                else ForgeWindow.DrawFigure(g,inner,piece,Position.Form(id));
            }
            if (target && piece==0)
            {
                int d = Math.Max(3,n/5);
                Box(g,new(r.X+(n-d)/2,r.Y+(n-d)/2,d,d),RGB(0x144637),d/2,Mint);
            }
            if (target && piece!=0 || id==focus && (editable[id] || ShowFocusCues))
                Box(g,Rectangle.Inflate(r,-2,-2),Color.Transparent,2,target ? Mint : Gold,Math.Max(2,n/17));
            if (run.IsPinned(id))
            {
                int k = Math.Max(3,n/7);
                Star(g,r.Right-k-1,r.Y+k+1,k+1,Night);
                Star(g,r.Right-k-1,r.Y+k+1,k,Gold);
            }
        }
        Box(g,new(X0,Square(w*3).Top,n*w,2),Mint);
        if (dragging && pressed >= 0)
            ForgeWindow.DrawFigure(g,new(pointer.X-n/2,pointer.Y-n/2,n,n),Position[pressed],Position.Form(pressed));
    }
}
