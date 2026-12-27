using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess;

internal sealed partial class RogueRun
{
    internal string SquareName(int square) => ""+(char)('a'+square%BoardSize)+(square/BoardSize+1);
    internal static string FlagName(Standard t) => t switch
    {
        Standard.Treasury=>L("Казна","Treasury"),Standard.War=>L("Война","War"),Standard.Time=>L("Время","Time"),
        Standard.Glory=>L("Слава","Glory"),Standard.Sacrifice=>L("Жертва","Sacrifice"),Standard.Guard=>L("Защита","Guard"),
        Standard.Magic=>L("Магия","Magic"),_=>L("Командование","Command")
    };
    internal static string FlagText(Standard t,int level) => t switch
    {
        Standard.Treasury=>L("Займи клетку. Монеты +","Land here. Coins +")+level,
        Standard.War=>L("Возьми на клетке. Очки +","Capture here. Points +")+level*45,
        Standard.Time=>L("Займи клетку. Ходы +","Land here. Moves +")+level,
        Standard.Glory=>L("Дай шах с клетки. Очки +","Give check here. Points +")+level*60,
        Standard.Sacrifice=>L("Потеря на клетке. Очки +","Lose a piece here. Points +")+level*70,
        Standard.Guard=>L("Потеря на клетке. Верни до ","Lose a piece here. Refund up to ")+level*35+L(" очков штрафа."," penalty points."),
        Standard.Magic=>L("Займи после броска кубика. Очки +","Land here after a die. Points +")+level*55,
        _=>L("Удержи при победе. Очки +","Hold on victory. Points +")+level*50
    };
    internal static readonly (Standard A,Standard B,string Ru,string En)[] Links=
    [
        (Standard.Treasury,Standard.War,"Казна и Война · +2 монеты","Treasury + War · +2 coins"),
        (Standard.Time,Standard.Magic,"Время и Магия · +1 ход","Time + Magic · +1 move"),
        (Standard.Glory,Standard.Command,"Слава и Командование · +120 очков","Glory + Command · +120 points"),
        (Standard.Sacrifice,Standard.Guard,"Жертва и Защита · +150 очков","Sacrifice + Guard · +150 points")
    ];
    internal static string LinkText(int pair)=>L(Links[pair].Ru,Links[pair].En);
    internal int PairOf(Standard t)=>Array.FindIndex(Links,x=>x.A==t || x.B==t);
    internal bool Linked(int pair)
    {
        var p=Links[pair];
        var a=Flag(p.A);var b=Flag(p.B);
        return a.Level>0 && b.Level>0 && Math.Abs(a.Square%BoardSize-b.Square%BoardSize)+
            Math.Abs(a.Square/BoardSize-b.Square/BoardSize)==1;
    }
    internal Ensign Flag(Standard type)=>Flags.FirstOrDefault(f=>f.Type==type);
    internal bool MayPlant=>OnMarch && (!InShop || PendingCouncil) && !Game.Finished && Game.Moves.Count==0 && !HeroUsed && usedDice.Count==0 &&
        !PendingStrategy && !PendingForge && (PendingCouncil || PendingDecree==Decree.None);
    internal int FlagPrice(Standard t,int square)
    {
        if(!MayPlant || !Enum.IsDefined(t) || square<0 || square>=Game.InitialPosition.SquareCount ||
            Game.InitialPosition.ObstacleAt(square)!=Obstacle.None || Flags.Any(f=>f.Square==square && f.Type!=t)) return -1;
        var f=Flag(t);
        if(f.Level==0) return Flags.Count>=FlagCapacity?-1:Flags.Count==0?0:8;
        if(f.Square!=square) return PendingCouncil || Game.InitialPosition.ObstacleAt(f.Square)!=Obstacle.None?0:3;
        return f.Level==1?12:f.Level==2?20:-1;
    }
    internal bool Plant(Standard t,int square,Func<bool> save)
    {
        int cost=FlagPrice(t,square);
        if(cost<0 || !CanAfford(cost)) return false;
        if(DeveloperMode) cost=0;
        var f=Flag(t);
        int index=march.Flags.IndexOf(f);
        var next=new Ensign(t,square,f.Level==0?1:f.Square==square?f.Level+1:f.Level);
        if(index<0) march.Flags.Add(next); else march.Flags[index]=next;
        Coins-=cost;
        flagGame=null;
        if(save()) return true;
        Coins+=cost;
        if(index<0) march.Flags.RemoveAt(march.Flags.Count-1); else march.Flags[index]=f;
        flagGame=null;
        return false;
    }

    private Game flagGame;
    private int flagPly;
    private readonly int[] activated=new int[8];
    // Activation does not depend on victory; the budget must never call Outcome.
    private void ReadFlags()
    {
        if(flagGame!=Game || flagPly>Game.Moves.Count)
        {
            flagGame=Game;
            flagPly=0;
            Array.Fill(activated,-1);
        }
        for(;flagPly<Game.Moves.Count;flagPly++)
        {
            int i=flagPly;
            var p=Game.BeforeMoves[i];
            var m=Game.Moves[i];
            int at=p.Landing(m);
            foreach(var f in Flags)
            {
                if(activated[(int)f.Type]>=0 || p.ObstacleAt(f.Square)!=Obstacle.None) continue;
                bool landed=at==f.Square && m.From!=at;
                bool hit=p.Side==1 ? f.Type switch
                {
                    Standard.Treasury or Standard.Time=>landed,
                    Standard.War=>m.To==f.Square && Game.CapturingMoves[i],
                    Standard.Glory=>landed && p.Apply(m).InCheck(-1),
                    Standard.Magic=>landed && usedDice.Any(d=>d.Ply<=i),
                    _=>false
                } : f.Type is Standard.Sacrifice or Standard.Guard && Game.CapturingMoves[i] &&
                    p[f.Square]>0 && f.Square==(m.Special==Special.EnPassant?m.To+p.Size:m.To);
                if(hit) activated[(int)f.Type]=i;
            }
        }
    }
    internal int FlagTrigger(Standard t)
    {
        if(!OnMarch || Flags.Count==0) return -1;
        ReadFlags();
        return activated[(int)t];
    }
    internal bool Lit(Ensign f)=>f.Type==Standard.Command?WonRound && Game.Position[f.Square]>0:FlagTrigger(f.Type)>=0;
    private int Power(Standard t)=>FlagTrigger(t)>=0?Flag(t).Level:0;
    private int MarchTime()
    {
        if(!OnMarch || InShop) return 0;
        int time=Power(Standard.Time);
        return RoadTime+PrintTime+time+(time>0 && Power(Standard.Magic)>0 && Linked(1)?1:0);
    }
    internal int GreedCoins=>WonRound?5*Copies(Edition.Greed):0;
    internal bool PairTriggered(int pair)=>Linked(pair) && Power(Links[pair].A)>0 && Power(Links[pair].B)>0;
    private int MarchCoins()
    {
        if(!OnMarch) return 0;
        int cash=Power(Standard.Treasury);
        return cash+(cash>0 && Power(Standard.War)>0 && Linked(0)?2:0)+
            GreedCoins+RoadCoins;
    }
    private IEnumerable<RoundScore> FlagScores()
    {
        foreach(var f in Flags)
        {
            if(!Lit(f)) continue;
            int value=f.Level*(f.Type switch
            {
                Standard.War=>45,Standard.Glory=>60,Standard.Sacrifice=>70,
                Standard.Command=>50,Standard.Magic=>55,_=>0
            });
            if(f.Type==Standard.Guard)
            {
                int i=FlagTrigger(f.Type);
                var loss=BattleLog.Actions[i];
                int tier=Tier(ShopItem.Shield);
                int number=Array.IndexOf(BattleLog.Losses,loss);
                decimal refund=Math.Min(35*f.Level,LossPenalty(loss,number,tier));
                if(refund>0) yield return new(Kind.Rook,refund,FlagName(f.Type));
            }
            if(value>0) yield return new(Kind.Rook,value,FlagName(f.Type)+" · "+SquareName(f.Square));
        }
        if(Linked(2) && Power(Standard.Glory)>0 && WonRound && Game.Position[Flag(Standard.Command).Square]>0)
            yield return new(Kind.King,120,L("Парад славы","Victory parade"));
        if(Linked(3) && Power(Standard.Guard)>0 && Power(Standard.Sacrifice)>0)
            yield return new(Kind.King,150,L("Клятва стражи","Guard's oath"));
    }
}
