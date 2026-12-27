using System;
using System.Linq;

namespace ClassicChess;

internal sealed partial class Position
{
    // A reinforcement is a field action. It cannot consume an en passant square or reset the active edict.
    internal Position Reinforced(int square)
    {
        if(square<0 || square>=SquareCount/2 || square==enPassant || board[square]!=0 || ObstacleAt(square)!=Obstacle.None)
            return null;
        var next=(int[])board.Clone();
        next[square]=(int)Kind.Pawn;
        return new Position(next,Side,rights,enPassant,QuietPly,Hero,HeroLevel,HeroReady,HeroTarget,BonusSquare,
            blackQueenLimit,obstacles,Training,forms,armyLimit,LegacyHero,Rules);
    }
}

internal sealed partial class RogueRun
{
    internal int ReservePly {get;private set;}=-1;
    internal int ReserveSquare {get;private set;}=-1;
    internal bool ReserveReady=>OnMarch && !InShop && ReservePly<0 && Game.Moves.Count>0 && !Clean &&
        Outcome==RoundOutcome.None && Game.Position.Side==1 && Game.DuckTurn==0 && !Game.Check &&
        Game.Position.BonusSquare<0 && !Game.Position.OrderedMove && Game.HeroActionPly!=Game.Moves.Count &&
        usedDice.All(d=>d.Ply!=Game.Moves.Count) && ArmyDraft.Load(Game.Position)+ArmyDraft.Price(Kind.Pawn)<=ArmyLimit;

    internal bool CanRally(int square)
    {
        if(!ReserveReady || !Flags.Any(f=>f.Square==square)) return false;
        var p=Game.Position;
        if(RoyalFog && !Revealed && !p.WhiteVisibility(Game.Legal)[square]) return false;
        var next=p.Reinforced(square);
        return next!=null && !next.InCheck(-1) && next.LegalMoves().Count>0;
    }
    internal bool Rally(int square,Func<bool> save)
    {
        if(!CanRally(square)) return false;
        var old=Game.Position;
        ReservePly=Game.Moves.Count;
        ReserveSquare=square;
        Game.ChangeField(old.Reinforced(square));
        if(save()) return true;
        Game.ChangeField(old);
        ReservePly=ReserveSquare=-1;
        return false;
    }
}
