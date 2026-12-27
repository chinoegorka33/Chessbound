using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

// The forge and the checker shop use the same empty position and the actual movement rules.
internal static class TemperDiagram
{
    internal static void Draw(Graphics g, Rectangle diagram, int kind, Temper form, int span, long age = -1)
    {
        var cells = new int[100];
        cells[44] = kind;
        var forms = new Temper[100];
        forms[44] = form;
        var demo = new Position(cells,1,Castling.None,-1,0).WithForms(forms);
        int tile = diagram.Width/span, edge = (diagram.Width-tile*span)/2;
        Box(g,Rectangle.Inflate(diagram,1,1),Night,0,RGB(0x705193));
        using var brush = new SolidBrush(Gold);
        using var cross = new Pen(DialogArt.Rose,Math.Max(2,tile/12));
        for (int row = 0; row < span; row++)
        for (int col = 0; col < span; col++)
        {
            int i = row*10 + col;
            int x = diagram.X + edge + col*tile, y = diagram.Y + edge + (span-1-row)*tile;
            bool walk = demo.Reach(44,i,false), hit = demo.Reach(44,i,true);
            brush.Color = i == 44 ? RGB(0x286955) : walk ? RGB(0x86612d) : hit ? RGB(0x71273d) :
                (row+col)%2 == 0 ? RGB(0x382b5c) : RGB(0x292047);
            g.FillRectangle(brush,x,y,tile,tile);
            int cx = x+tile/2, cy = y+tile/2, d = Math.Max(2,tile/8);
            if (i == 44) ForgeWindow.DrawFigure(g,new(x,y,tile,tile),kind,forms[44]);
            if ((walk || hit || i == 44) && age >= 0)
            {
                int distance = Math.Max(Math.Abs(row-4), Math.Abs(col-4));
                float wave = UiMotion.Pulse((age-distance*44)/260f);
                if (wave > 0) Box(g,new(x+1,y+1,tile-2,tile-2),
                    Color.FromArgb((int)(85*wave),walk ? Gold : hit ? Royal.Rose : Mint));
            }
            if (walk)
            {
                brush.Color = Ink;
                g.FillEllipse(brush,cx-d,cy-d,d*2,d*2);
            }
            if (hit)
            {
                if (walk) { cx += tile/4; cy -= tile/4; d = Math.Max(2,tile/10); }
                g.DrawLine(cross,cx-d,cy-d,cx+d,cy+d);
                g.DrawLine(cross,cx-d,cy+d,cx+d,cy-d);
            }
        }
    }
}
