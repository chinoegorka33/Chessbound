using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal abstract class RoyalPage : PixelDialog
{
    protected override bool FullPage => true;
    protected int U => Math.Max(11,Height/52);
    protected Rectangle Area(int x,int y,int width,int height) => Rectangle.FromLTRB(
        x*Width/1920,y*Height/1080,(x+width)*Width/1920,(y+height)*Height/1080);
    protected RoyalPage(string text, Size size, int current) : base(text,size.Width,size.Height)
    {
        BackColor=Night;
        int head=Area(0,0,1920,98).Height;
        int close=Math.Min(Width/20,Math.Max(32,head*3/5));
        Royal.CloseButton((PixelButton)CancelButton,new(Width-(Width/16+close)/2,(head-close)/2,close,close));
        string[] names = ["Забег","Классика","Продолжить"];
        for(int i=0;i<names.Length;i++)
        {
            int target=i;
            var tab=new PixelButton(Lang.Get(names[i]),Night) { Bounds=Area(1116+i*224,10,218,87) };
            tab.RoyalPaint=(g,r,hover)=>{
                if(current==target || hover) Box(g,r,RGB(0x392040));
                if(current==target) Box(g,new(0,r.Height-3,r.Width,3),Gold);
                Title(g,tab.Text,Rectangle.Inflate(r,-5,0),Math.Max(9,U*4/5),current==target?Gold:Muted);
            };
            tab.Click+=delegate
            {
                if(current==target || Owner is not ChessWindow window)return;
                DialogResult=DialogResult.Cancel;
                window.SwitchSetup(target);
            };
            Controls.Add(tab);
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g=e.Graphics;
        Box(g,ClientRectangle,Night);
        Box(g,Area(0,0,1920,98),RGB(0x27132f));
        Box(g,Area(0,96,1920,2),Royal.Border);
        using var flag=new SolidBrush(Gold);
        foreach (int k in new[]{0,3})
        {
            var p=Area(34+k,9+2*k,72-2*k,80-3*k);
            flag.Color=k==0?Gold:RGB(0x75284e);
            g.FillPolygon(flag,[p.Location,new(p.Right,p.Top),new(p.Right,p.Bottom-p.Height/5),
                new(p.X+p.Width/2,p.Bottom),new(p.Left,p.Bottom-p.Height/5)]);
        }
        PixelArt.DrawPiece(g,Area(43,13,54,54),(int)Kind.Rook);
        Title(g,Text,Area(128,8,926,80),U*3/2,Gold,-1);
    }
    protected override void OnPaint(PaintEventArgs e) { }

    internal static void Section(Graphics g, string title, Rectangle r)
    {
        int h=Math.Max(10,r.Height*37/100);
        Title(g,title, Royal.Part(r,0,0,86,100),h,Ink,-1);
        Star(g,r.Right-h/3,r.Y+r.Height/2,Math.Max(2,h/4),Gold,true);
    }
    internal static void StyleChoice(PixelButton button)
    {
        button.RoyalPaint=(g,r,hover)=>{
            bool active=button.SelectionAccent.HasValue;
            Royal.TileBox(g,r,active,hover);
            Royal.Selection(g,r,button.Text,active);
        };
    }
}

internal sealed class RoyalLabel : Label
{
    internal int Align=-1;
    internal int Pixels;
    internal RoyalLabel(string text,Rectangle bounds,Color color,int pixels,int align=-1)
    {
        Text=text; Bounds=bounds; ForeColor=color; Pixels=pixels; Align=align;
        BackColor=Color.Transparent;
    }
    protected override void OnPaint(PaintEventArgs e) => Title(e.Graphics,Text,ClientRectangle,Pixels,ForeColor,Align);
}
