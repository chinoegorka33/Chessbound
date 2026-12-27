using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess;

internal readonly record struct FieldRules(bool Promotions, int Edict=0);

internal sealed partial class Position
{
    internal readonly FieldRules Rules;
    internal bool QuietStep => Side==1 && Rules.Edict==1;

    internal Temper PromotionForm(Move move)
    {
        if (!Rules.Promotions || move.Promotion==Kind.None || Form(move.From) is not { Id:1 or 2 } pawn) return null;
        // A temporary form must never write counters into the forge's permanent roster.
        return new Temper(2*(int)move.Promotion - (pawn.Id==1 ? 1 : 0));
    }

    private bool Restricted(Move m) => Rules.Edict switch
    {
        2 => IsCapture(m),
        4 => PieceKind(board[m.From])==Kind.Knight,
        5 => PieceKind(board[m.From]) is Kind.Rook or Kind.Queen,
        6 => ApplyCore(m).InCheck(1),
        _ => false
    };

    internal Position Field(FieldRules rules,int square=-1,int die=0)
    {
        var cells=board;
        var layout=obstacles;
        var tempered=forms;
        if (square>=0)
        {
            if (die==7)
            {
                layout=(Obstacle[])obstacles.Clone();
                layout[square]=Obstacle.None;
            }
            else
            {
                if (die==3)
                {
                    cells=(int[])board.Clone();
                    cells[square]=0;
                }
                if (forms!=null)
                {
                    tempered=(Temper[])forms.Clone();
                    tempered[square]=null;
                }
            }
        }
        int ep = die==3 && enPassant>=0 && square==enPassant-Size ? -1 : enPassant;
        return new Position(cells,Side,rights,ep,QuietPly,Hero,HeroLevel,HeroReady,HeroTarget,BonusSquare,
            blackQueenLimit,layout,Training,tempered,armyLimit,LegacyHero,rules);
    }
}

internal sealed partial class RogueRun
{
    internal bool MayRoll => DraftRoute && !Game.Finished && Outcome==RoundOutcome.None &&
        !InShop && !PendingCouncil && !PendingForge && !PendingStrategy && Game.Position.Side==1 &&
        Game.DuckTurn==0 && Game.HeroActionPly!=Game.Moves.Count && Game.Position.BonusSquare<0 && !Game.Position.OrderedMove &&
        usedDice.Count<Bazaar.MaxUses && !usedDice.Any(d=>d.Turn==Played);

    internal IEnumerable<int> DieTargets(int id)
    {
        if (id is not (3 or 7 or 8)) yield break;
        var p=Game.Position;
        if (id is 3 or 8 && !Revealed && RoyalMask) yield break;
        var visible=!Revealed && RoyalFog ? p.WhiteVisibility(Game.Legal) : null;
        for(int i=0;i<p.SquareCount;i++)
        {
            if (visible?[i]==false) continue;
            if (id==7 ? p.ObstacleAt(i) is not (Obstacle.StoneAlong or Obstacle.StoneAcross) :
                id==3 ? p[i]!=-(int)Kind.Pawn :
                p[i]>=0 || p.Form(i)==null || p.Form(i).Passenger!=Kind.None) continue;
            var test=p.Field(p.Rules,i,id);
            if (!test.InCheck(-1) && test.LegalMoves().Count>0 && !test.InsufficientMaterial()) yield return i;
        }
    }

    internal bool CanRoll(int id)
    {
        if (!MayRoll || !bag.Contains(id)) return false;
        var p=Game.Position;
        bool Enemy(Kind k) => Enumerable.Range(0,p.SquareCount).Any(i=>p[i]==-(int)k);
        return id switch
        {
            1 => p.Field(p.Rules with { Edict=1 }).LegalMoves().Count>0,
            3 or 7 or 8 => DieTargets(id).Any(),
            4 => Enemy(Kind.Knight),
            5 => Enemy(Kind.Queen) || Enemy(Kind.Rook),
            9 => RoyalFog || RoyalMask,
            11 => Remaining<=8,
            12 => LivesBeforeRound==1,
            13 => IsBoss,
            14 => PawnMovesAward()>0,
            17 => BattleLog.Captures.Length>0,
            22 => LostMovesAward()>0,
            27 => Hero!=HeroPath.None && p.HeroReady && !HeroUsed &&
                (Hero!=HeroPath.Attack || Game.Legal.Any(m=>m.Special==Special.HeroAttack)),
            28 => LostMovesAward()>0,
            _ => true
        };
    }

    private int PawnMovesAward() => Math.Min(5,Enumerable.Range(0,Game.Position.SquareCount)
        .Count(i=>Game.Position[i]==(int)Kind.Pawn));
    private int LostMovesAward() => Math.Min(6,2*Game.ScoreHistory.Count(s=>s.Side<0 && s.Reason==ScoreReason.Capture));

    internal bool Roll(int id,Func<bool> save,int target=-1)
    {
        if (!CanRoll(id)) return false;
        var old=Game.Position;
        if (id is 3 or 7 or 8)
        {
            if (target==-1) target=DieTargets(id).First();
            else if (!DieTargets(id).Contains(target)) return false;
        }
        else if (target!=-1) return false;
        int amount=id switch { 14=>PawnMovesAward(),17=>Math.Min(300,50*BattleLog.Captures.Length),22=>LostMovesAward(),_=>0 };
        int index=bag.IndexOf(id);
        bag.RemoveAt(index);
        usedDice.Add(new(id,Game.Moves.Count,Played,amount,target));
        if (id<=8)
        {
            int edict=target<0 ? id : 0;
            Game.ChangeField(old.Field(old.Rules with {Edict=edict},target,id));
        }
        if (save()) return true;
        Game.ChangeField(old);
        bag.Insert(index,id);
        usedDice.RemoveAt(usedDice.Count-1);
        return false;
    }
}
