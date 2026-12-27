using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess;

internal static class TacticalSchool
{
    private static bool Threat(Position p,int from,int to)
    {
        if(from<0 || to<0 || p[from]<=0 || p[to]>=0) return false;
        int dx=Math.Abs(from%p.Size-to%p.Size),dy=Math.Abs(from/p.Size-to/p.Size);
        return p.Reach(from,to,true) || p[from]==(int)Kind.King && p.MountedKing && dx*dy==2;
    }

    private static bool Pin(Position p,int from)
    {
        if(from<0 || p[from]<=0 || p.Form(from)!=null) return false;
        int king=p.KingSquare(-1);
        if(king<0 || p.Form(king)?.Passenger==Kind.King) return false;
        int dx=king%p.Size-from%p.Size,dy=king/p.Size-from/p.Size;
        bool straight=dx==0 || dy==0, diagonal=Math.Abs(dx)==Math.Abs(dy);
        Kind kind=Position.PieceKind(p[from]);
        if(!(straight && kind is Kind.Queen or Kind.Rook || diagonal && kind is Kind.Bishop or Kind.Queen)) return false;
        int step=Math.Sign(dx)+Math.Sign(dy)*p.Size;
        bool enemy=false;
        for(int s=from+step;s!=king;s+=step)
        {
            if(p.ObstacleAt(s)!=Obstacle.None || p[s]>0) return false;
            if(p[s]>=0) continue;
            if(enemy) return false;
            enemy=true;
        }
        return enemy;
    }

    private static bool Surrounded(Position p,int king)
    {
        for(int y=Math.Max(0,king/p.Size-1);y<=Math.Min(p.RankCount-1,king/p.Size+1);y++)
        for(int x=Math.Max(0,king%p.Size-1);x<=Math.Min(p.Size-1,king%p.Size+1);x++)
            if(p[x+y*p.Size]>=0) return false;
        return true;
    }

    // Evaluate the immediate position, before a duck, a die or another royal action can alter it.
    internal static IEnumerable<int> Recognize(Position before,Move move,Position after,bool concealed,bool mate)
    {
        int at=before.Landing(move),king=after.KingSquare(-1);
        bool direct=Threat(after,at,king);
        if(move.Promotion!=Kind.None) yield return 5;
        if(!concealed && at>=0 && after[at]>0)
        {
            int threats=0;
            bool queen=false;
            for(int s=0;s<after.SquareCount;s++)
            {
                if(after[s]>=-(int)Kind.Pawn || !Threat(after,at,s)) continue;
                threats++;
                queen|=after[s]==-(int)Kind.Queen;
            }
            if(threats>=2) yield return queen && direct ? 1:0;
            if(Pin(after,at) && !Pin(before,move.From)) yield return 2;
        }
        if(!after.InCheck(-1)) yield break;
        bool opened=false;
        for(int s=0;s<after.SquareCount && !opened;s++)
            opened=s!=at && Threat(after,s,king) && !Threat(before,s,king);
        if(opened) yield return direct?4:3;
        if(mate && direct)
        {
            if(after[at]==(int)Kind.Pawn) yield return 6;
            if(after[at]==(int)Kind.Knight && after.Form(at)==null && Surrounded(after,king)) yield return 8;
        }
    }
}

internal sealed partial class RogueRun
{
    private Game measuredGame;
    private int measuredPly=-1;
    private bool measuredMate;
    private readonly List<Feat> feats=[];
    private readonly HashSet<int> seenTechniques=[];
    internal IReadOnlyList<Feat> Feats
    {
        get
        {
            if(!OnMarch) return Array.Empty<Feat>();
            bool mate=Game.Checkmate && Game.Position.Side==-1;
            if(measuredGame!=Game || measuredPly>Game.Moves.Count || measuredPly==Game.Moves.Count && measuredMate!=mate)
            {
                measuredGame=Game;
                measuredPly=0;
                feats.Clear();
                seenTechniques.Clear();
            }
            measuredMate=mate;
            for(;measuredPly<Game.Moves.Count;measuredPly++)
            {
                int i=measuredPly;
                if(!WhiteMove(i)) continue;
                var before=Game.BeforeMoves[i];
                var move=Game.Moves[i];
                int at=before.Landing(move);
                void Award(int id)
                {
                    if(seenTechniques.Add(id)) feats.Add(new(id,at>=0?at:move.To,i));
                }
                bool last=mate && i==Game.Moves.Count-1;
                bool hidden=(RoyalFog || RoyalMask) && !usedDice.Any(d=>d.Id==9 && d.Ply<=i);
                foreach(int id in TacticalSchool.Recognize(before,move,before.Apply(move),hidden,last)) Award(id);
                if(i>0 && !WhiteMove(i-1) && Game.CapturingMoves[i-1] && Game.CapturingMoves[i] &&
                    Game.BeforeMoves[i-1].Landing(Game.Moves[i-1])==move.To) Award(7);
                if(last && !hidden && BattleLog.Losses.Any(m=>m.Captured is Kind.Queen or Kind.Rook && Played-m.Turn is 1 or 2))
                    Award(9);
            }
            return feats;
        }
    }

    private IEnumerable<RoundScore> MarchScores()
    {
        if(!OnMarch) yield break;
        foreach(var feat in Feats)
        {
            if(feat.Id is 6 or 8 or 9 && !WonRound) continue;
            yield return new(Kind.Knight,TechniqueScore(feat.Id),Technique(feat.Id));
        }
        if(Road==3 && !Clean) yield return new(Kind.Rook,-40*BattleLog.Losses.Length,Roads()[2].Name);
        foreach(var group in march.Print.Where(e=>e>=Edition.Blood).GroupBy(e=>e))
        {
            int add=group.Key switch
            {
                Edition.Blood=>60*BattleLog.Captures.Length-90*BattleLog.Losses.Length,
                Edition.Candle when WonRound=>240,
                Edition.Veil when WonRound && !Revealed=>300,
                Edition.Vow=>!Clean?-120:WonRound?350:0,
                Edition.LastStand=>90*Math.Min(3,Checks),
                _=>0
            };
            if(add!=0) yield return new(Kind.Queen,group.Count()*add,Inscription(group.Key).Name);
        }
        foreach(var item in FlagScores()) yield return item;
    }
}
