using System;
using System.Drawing;
using System.Collections.Generic;
using static ClassicChess.BattleArt;
using static ClassicChess.RogueRun;

namespace ClassicChess;

internal sealed partial class ChessWindow
{
    private readonly record struct Notice(int Square,string Name,Color Tint,long Started);
    private readonly List<Notice> notices=[];
    private int seenMoves,seenFeats,seenReserve;
    private void TrackMarch(bool reset)
    {
        if(reset)
        {
            notices.Clear();
            seenMoves=game.Moves.Count;
            seenFeats=run.Feats.Count;
            seenReserve=run.ReservePly;
        }
        if(!run.OnMarch || reset) return;
        void Add(int square,string text,Color color)
        {
            long start=battleMotion.Play(1290,GraphicEffects.Battle);
            if(start<0) return;
            notices.RemoveAll(n=>battleMotion.Age(n.Started)>=1290 || n.Square==square);
            notices.Add(new(square,text,color,start));
            if(notices.Count>3) notices.RemoveAt(0);
        }
        if(run.ReservePly!=seenReserve && run.ReservePly>=0)
        {
            seenReserve=run.ReservePly;
            Add(run.ReserveSquare,L("Резерв короны","Crown reserve"),Gold);
        }
        foreach(var f in run.Flags)
            if(run.FlagTrigger(f.Type)>=seenMoves)
                Add(f.Square,FlagName(f.Type),FlagArt.Colors[(int)f.Type]);
        while(seenFeats<run.Feats.Count)
        {
            var feat=run.Feats[seenFeats++];
            if(feat.Id is 6 or 8 or 9 && !run.WonRound) continue;
            Add(feat.Square,Technique(feat.Id)+"  +"+run.TechniqueScore(feat.Id),feat.Id is 1 or 4 or 8?Gold:Mint);
        }
        seenMoves=game.Moves.Count;
    }
    private void DrawMarch(Graphics g)
    {
        if(!run.OnMarch || notices.Count==0) return;
        foreach(var notice in notices)
        {
            long age=battleMotion.Age(notice.Started)-140;
            if(age<0 || age>=1130) continue;
            float t=age/1130f,show=UiMotion.Ease(t*7)*(1-UiMotion.Ease((t-.72f)/.28f));
            var cell=board.SquareBounds(notice.Square);
            cell.Offset(board.Left,board.Top);
            var p=UiMotion.Center(cell);
            var tint=notice.Tint;
            int k=Math.Max(2,cell.Width/13);
            UiMotion.Sparks(g,p.X,p.Y,cell.Width,t*1.35f,tint,18);
            using var brush=new SolidBrush(Color.FromArgb((int)(220*show),tint));
            PixelArt.Corners(g,cell,brush,3*k);
            int h=Math.Max(17,Y(39)),w=Math.Min(battleFrame.Width-12,h*7);
            int x=Math.Clamp(p.X-w/2,battleFrame.Left+5,battleFrame.Right-w-5);
            int y=cell.Top-h-(int)(h*.65f*UiMotion.Ease(t));
            if(y<battleFrame.Top+4) y=cell.Bottom+(int)(h*.45f*(1-t));
            var badge=new Rectangle(x,y,w,h);
            Box(g,badge,Color.FromArgb((int)(230*show),Night),k,brush.Color,1);
            Title(g,notice.Name,Rectangle.Inflate(badge,-4,-1),h/2,Color.FromArgb((int)(255*show),tint));
            UiMotion.Shine(g,badge,(t-.15f)*2,tint,65);
            var end=UiMotion.Center(ledger.PointsBox);
            end.Offset(treasury.Left+ledger.Left,treasury.Top+ledger.Top);
            UiMotion.Trace(g,new(badge.Right,y+h/2),end,k,UiMotion.Ease((t-.5f)*2),tint);
        }
    }
}
