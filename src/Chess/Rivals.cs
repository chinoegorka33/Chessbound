using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess;

internal enum Rival { Rider, Bishop, Infantry, Pretender, Toll, Mourning, Deadline, Armor }

internal sealed record RivalRule(Rival Id, MutatorIcon Icon, string Title, string Detail, string Short,
    RunMutator Conflicts = RunMutator.None)
{
    internal string Name => Lang.Get(Title);
    internal string Description => Lang.Get(Detail);
    internal string Caption => Lang.Get(Short);

    // Keep this table and draw order stable for +court saves. Roster rerolls use a separate seed.
    internal static readonly RivalRule[] Pool =
    [
        new(Rival.Rider,MutatorIcon.Sword,"Чёрный дозор","В каждом бою у чёрных дополнительный конь, если есть место.","+1 конь"),
        new(Rival.Bishop,MutatorIcon.Mask,"Тёмный прелат","В каждом бою у чёрных дополнительный слон, если есть место.","+1 слон"),
        new(Rival.Infantry,MutatorIcon.Wall,"Второй эшелон","К чёрным присоединяются до двух пешек, если есть место.","+2 пешки"),
        new(Rival.Pretender,MutatorIcon.Flag,"Самозванец","Если есть место, в обычном бою к чёрным приходит пешка, у босса — король-двойник.","У босса двойник",RunMutator.EnemyKnight),
        new(Rival.Toll,MutatorIcon.Coin,"Дорожная пошлина","За победу получаешь на 2 монеты меньше.","−2 монеты за победу",RunMutator.WinTax),
        new(Rival.Mourning,MutatorIcon.Heart,"Траурный звон","Потеря фигуры стоит ещё 20 очков до применения защиты.","−20 за потерю",RunMutator.CostlyLoss),
        new(Rival.Deadline,MutatorIcon.Clock,"Быстрый натиск","В каждом бою у тебя на 3 хода меньше.","−3 хода",RunMutator.ShortClock|RunMutator.LongClock),
        new(Rival.Armor,MutatorIcon.Stone,"Железная броня","Взятия приносят на 15 очков меньше, минимум 0.","−15 за взятие")
    ];

    internal static int Count(int level) => Math.Clamp(level-2,0,3);
    internal static string Summary(int level) => Lang.Get(Count(level) switch
    {
        1=>"1 случайная модификация",
        2=>"2 случайные модификации",
        3=>"3 случайные модификации",
        _=>"Без случайных модификаций"
    });

    internal static RivalRule[] Draw(int seed,int level,RunMutator chosen)
    {
        int count=Count(level);
        if(count==0) return [];
        var rng=new Random(unchecked(seed*7919 ^ 0x419C3DE));
        var result=new List<RivalRule>();
        bool army=false;
        foreach(var rule in Pool.Where(r=>(r.Conflicts&chosen)==0).OrderBy(_=>rng.Next()))
        {
            // At most one extra detachment. Later rooms already have permanent reserves.
            bool addsPieces=rule.Id is Rival.Rider or Rival.Bishop or Rival.Infantry or Rival.Pretender;
            if(army && addsPieces) continue;
            army |= addsPieces;
            result.Add(rule);
            if(result.Count==count) break;
        }
        // With all voluntary penalties selected, allow a second distinct reinforcement.
        if(result.Count<count)
            result.Add(Pool.First(r=>(r.Id is Rival.Rider or Rival.Bishop or Rival.Infantry) && !result.Contains(r)));
        return result.ToArray();
    }
}

internal sealed partial class RogueRun
{
    internal bool NewCourt { get; }
    internal IReadOnlyList<RivalRule> Rivals { get; }
    internal bool HasRival(Rival id) => Rivals.Any(r=>r.Id==id);

    private void AddRivalArmy()
    {
        foreach(var rule in Rivals)
            switch(rule.Id)
            {
                case Rival.Rider: AddMutatorPiece(Kind.Knight,-1,4); break;
                case Rival.Bishop: AddMutatorPiece(Kind.Bishop,-1,4); break;
                case Rival.Infantry: AddMutatorPiece(Kind.Pawn,-1,3); AddMutatorPiece(Kind.Pawn,-1,8); break;
                case Rival.Pretender: AddMutatorPiece(UpcomingBossNumber>0 ? Kind.DecoyKing : Kind.Pawn,-1,6); break;
            }
    }
}
