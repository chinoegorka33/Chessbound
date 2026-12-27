using System;
using System.Linq;
using System.Collections.Generic;

namespace ClassicChess
{
    internal sealed partial class RogueRun
    {
        public readonly bool UsesProfileUnlocks;
        public bool ForgeVisited { get; private set; }
        public int ForgeRanks { get; private set; }
        public int ForgeStartRanks { get; private set; }
        public bool UsesForgeTraining { get { return ForgeRanks != ForgeTraining.Legacy; } }
        public bool ForgeUnlocked => (DraftRoute || UsesProfileUnlocks) && HasPermanent(PermanentUpgrade.Forge);
        public static bool AfterBossWin(int round, RoundOutcome previous) =>
            previous == RoundOutcome.Win && IsBossLevel(round - 1);
        internal bool ForgeDue => Round - 1 <= LegacyThrough
            ? LastOutcome == RoundOutcome.Win && IsLegacyBossRound(Round - 1, 0)
            : AfterBossWin(Round, LastOutcome);
        public bool PendingForge => ForgeUnlocked && !ForgeVisited && !InShop && !PendingStrategy &&
            (DraftRoute ? ForgeDue : IsForgeBattle(Round));
        public bool ForgeBeforeNextRound => ForgeUnlocked && (DraftRoute ? IsBoss && WonRound : IsForgeBattle(Round + 1));

        internal int QueensBought {get; private set;}
        private readonly Dictionary<int,Temper> rosterForms=new Dictionary<int,Temper>();
        internal const int TwinChance = 20;
        internal static int TemperCapacity(PermanentUpgrade upgrades) =>
            (upgrades & PermanentUpgrade.TemperLimit) != 0 ? 4 : 3;
        internal int TemperLimit => TemperCapacity(Upgrades);
        internal int TemperedCount => rosterForms.Count;

        internal string ForgeData => string.Join(";", new[] { QueensBought.ToString() }.Concat(rosterForms.Select(k =>
            string.Join(",", k.Key, k.Value.Id, k.Value.Moves, k.Value.Takes))));

        private void ReadForgeData(string data)
        {
            if(string.IsNullOrEmpty(data))return;
            var rows=data.Split(';');
            var header = rows[0].Split(',');
            if (header.Length > 2) throw new FormatException();
            QueensBought = int.Parse(header[0]);
            // Legacy runs keep their hired queens. Shop perks are no longer sold or applied.
            if (header.Length == 2 && int.Parse(header[1]) is < 0 or > 3) throw new FormatException();
            if(QueensBought<0 || QueensBought>3)throw new FormatException();
            foreach(var row in rows.Skip(1)){
                var v=row.Split(',').Select(int.Parse).ToArray();
                if(v.Length!=4 || v[1]<1 || v[1]>9 || v[0]/100!=(v[1]+1)/2 || v[2]<0 || v[2]>7 || v[3]<0 || v[3]>4)throw new FormatException();
                if(rosterForms.ContainsKey(v[0]))throw new FormatException();
                rosterForms.Add(v[0],new Temper(v[1],v[2],v[3],Key:v[0]));
            }
        }

        // Existing battles may need the old movement rules to replay already recorded moves.
        // On transition keep the first forms in save order, without removing any pieces.
        private void LimitTemperedRoster()
        {
            if (rosterForms.Count <= TemperLimit) return;
            foreach (int key in rosterForms.Keys.Skip(TemperLimit).ToArray()) rosterForms.Remove(key);
        }

        private readonly List<int> boughtQueenSquares=new List<int>();
        // Tie each card to its own forge key even when a bonus pawn or a recruit
        // is placed on an earlier square than an otherwise identical starter.
        private readonly Dictionary<int,int> cardKeys = new();
        private readonly int[] bonusCounts = new int[6];
        private bool UseCardKeys => DraftRoute && Round > LegacyThrough;

        private void MapStartingCards()
        {
            cardKeys.Clear();
            Array.Clear(bonusCounts,0,bonusCounts.Length);
            if (!UseCardKeys) return;
            var board = encounter.Position;
            var seen = new int[6];
            for (int i=0;i<board.SquareCount;i++)
            {
                int k = board[i];
                if (k is >= 1 and <= 5) cardKeys[i] = k*100 + seen[k]++;
            }
        }

        private void MapBonus(int square, Kind kind)
        {
            if (!UseCardKeys || square<0 || kind < Kind.Pawn || kind > Kind.Queen) return;
            int count = Draft.Pieces.Count(k=>k==kind) + Equipment.Recruits.Count(k=>k==kind);
            cardKeys[square] = (int)kind*100 + count + bonusCounts[(int)kind]++;
        }

        private void MapRecruit(int square, int index)
        {
            if (!UseCardKeys || square<0) return;
            Kind kind = Equipment.Recruits[index];
            int count = Draft.Pieces.Count(k=>k==kind) + Equipment.Recruits.Take(index).Count(k=>k==kind);
            cardKeys[square] = (int)kind*100 + count;
        }

        private int RosterKey(Position pos,int sq,List<int> queens=null)
        {
            queens ??= boughtQueenSquares;
            int bought=queens.IndexOf(sq);
            if (bought>=0) return 590+bought;
            if (UseCardKeys && cardKeys.TryGetValue(sq,out int key))
            {
                if (key/100 == pos[sq]) return key;
                // A one-battle promotion cannot borrow the temper of a permanent card.
                // Keep the old square mapping only while replaying pre-update moves.
                if (!LegacyHero) return -1;
            }
            return pos[sq]*100+Enumerable.Range(0,sq).Count(i=>pos[i]==pos[sq] && !queens.Contains(i));
        }
        internal bool TemporaryForgeTarget(int sq) => RosterKey(Game.InitialPosition, sq) < 0;

        private void PrepareEnemyArmy()
        {
            // Basic rooms have no pawns. Advanced reserves normally contain only pawns.
            var board = encounter.Position;
            var enemies = Enumerable.Range(0, board.SquareCount).Where(i => board[i] < 0).ToArray();
            int eligible = enemies.Count(i => -board[i] <= Difficulty);
            if (Difficulty == 2 && eligible > 1 && enemies.All(i => board[i] != -(int)Kind.Knight))
                encounter.EditEnemy(false, Kind.Knight);
            int missing = Math.Min(BossWins - eligible, RogueDifficulty.MaxEnemies - enemies.Length);
            for (int i = 0; i < missing; i++)
                encounter.Place(Kind.Pawn, -1, (Seed % BoardSize + i + Round) % BoardSize, RogueMark.Enemy);
        }

        private Position DeployForms(Position pos,List<int> queens=null)
        {
            int count = Difficulty > 0 && !LegacyEnemyRoom ? BossWins : 0;
            if(rosterForms.Count==0 && count==0)return pos;
            var layout=new Temper[pos.SquareCount];
            for(int i=0;i<layout.Length;i++) if(rosterForms.Count>0 && pos[i]>0)rosterForms.TryGetValue(RosterKey(pos,i,queens),out layout[i]);
            if (count > 0)
            {
                var rng = new Random(unchecked(Seed * 397 + Round * 7919));
                var groups = Enumerable.Range(0, pos.SquareCount)
                    .Where(i => pos[i] < 0 && -pos[i] <= Math.Min(5, Difficulty))
                    .GroupBy(i => -pos[i]).ToDictionary(g => g.Key, g => g.ToList());
                // Roll the pair before picking its first member, even if only one kind has duplicates.
                var pairs = groups.Keys.Where(k => groups[k].Count >= 2).ToArray();
                bool samePair = count >= 2 && pairs.Length > 0 && (groups.Count == 1 || rng.Next(4) == 0);
                var used = new HashSet<int>();
                for (int n = 0; n < count && groups.Count > 0; n++)
                {
                    var fresh = groups.Keys.Where(k => !used.Contains(k)).ToArray();
                    var repeat = groups.Keys.Where(used.Contains).ToArray();
                    var pool = n == 0 && samePair ? pairs :
                        fresh.Length == 0 || (n == 1 ? samePair : repeat.Length > 0 && rng.Next(4) == 0) ? repeat : fresh;
                    int kind = pool[rng.Next(pool.Length)];
                    var candidates = groups[kind];
                    int sq = candidates[rng.Next(candidates.Count)];
                    layout[sq] = new Temper(kind == 5 ? 9 : kind * 2 - rng.Next(2));
                    used.Add(kind);
                    candidates.Remove(sq);
                    if (candidates.Count == 0) groups.Remove(kind);
                }
            }
            return pos.WithForms(layout);
        }
        internal Position ShopArmy(out int recruit)
        {
            recruit = -1;
            if (!Has(ShopItem.Reinforce) && !Has(ShopItem.Recruit)) return Game.InitialPosition;
            var board = Shop.Preview;
            if (Has(ShopItem.Reinforce))
                board = (Equipment.ForgePlan >= 0 ? RogueShop.ApplyForge(board, Equipment.ForgePlan) :
                    Equipment.Forge >= 0 ? RogueShop.Upgrade(board, Equipment.Forge, out _) : Shop.Upgraded) ?? board;
            var preview = new RogueEncounter(board);
            if (Has(ShopItem.Recruit))
            {
                int index = Equipment.Recruits.Count-1;
                recruit = preview.Place(Equipment.Recruits[index],1,(Seed%BoardSize+index*3)%BoardSize,RogueMark.Recruit);
            }
            var queens = new List<int>();
            for (int i=0;i<QueensBought;i++)
                queens.Add(preview.Place(Kind.Queen,1,(Seed%BoardSize+i)%BoardSize,RogueMark.Recruit));
            return DeployForms(preview.Position,queens);
        }

        private void KeepProgress()
        {
            if(rosterForms.Count==0)return;
            foreach(var position in Game.BeforeMoves.Concat(new[]{Game.Position}))
            for(int i=0;i<position.SquareCount;i++){
                var f=position.Form(i);
                if(f!=null && f.Key>=0)rosterForms[f.Key]=f with {Passenger=Kind.None,Guest=null};
                if(f?.Guest?.Key>=0)rosterForms[f.Guest.Key]=f.Guest;
            }
            LimitTemperedRoster();
        }
        private static int ExtraLoad(Temper form)
        {
            if (form == null) return 0;
            Kind kind = (Kind)((form.Id + 1) / 2);
            return ArmyDraft.Price(kind, form) - ArmyDraft.Price(kind);
        }

        private int TemperLoad => rosterForms.Values.Sum(ExtraLoad);

        private int ForgeDelta(int square, int id) => id == 0 ? 0 :
            ExtraLoad(new Temper(id)) - ExtraLoad(Game.InitialPosition.Form(square));

        internal int ForgeCost(int square, int id, int secondSquare = -1, int secondId = 0) =>
            DeploymentCost + ForgeDelta(square, id) + ForgeDelta(secondSquare, secondId);

        // The same visit always rolls the same result, including after a reload.
        internal bool DoubleTemper => HasPermanent(PermanentUpgrade.TwinTemper) &&
            new Random(unchecked(Seed ^ Round * 486187739 ^ 0x719A73)).Next(100) < TwinChance;

        internal bool ForgeCheckout(int square, int id, Func<bool> leave, int secondSquare = -1, int secondId = 0)
        {
            if (!PendingForge || secondId != 0 && (id == 0 || square == secondSquare || !DoubleTemper)) return false;
            var pos = Game.InitialPosition;
            var changes = new Dictionary<int, Temper>();
            bool Prepare(int sq, int form)
            {
                if (form == 0) return true;
                if (sq < 0 || sq >= pos.SquareCount || form < 1 || form > 9 ||
                    pos[sq] != (form + 1) / 2 || pos.Form(sq)?.Id == form) return false;
                int key = RosterKey(pos, sq);
                return key >= 0 && changes.TryAdd(key, new Temper(form, Key: key));
            }
            if (!Prepare(square, id) || !Prepare(secondSquare, secondId) ||
                TemperedCount + changes.Keys.Count(key => !rosterForms.ContainsKey(key)) > TemperLimit ||
                DraftRoute && ForgeCost(square, id, secondSquare, secondId) > ArmyLimit) return false;

            var previous = rosterForms.ToArray();
            foreach (var pair in changes) rosterForms[pair.Key] = pair.Value;
            SetRound();
            if ((!DraftRoute || DeploymentCost <= ArmyLimit && ArmyDraft.Load(Game.InitialPosition) <= ArmyLimit) &&
                leave()) return true;

            rosterForms.Clear();
            foreach (var pair in previous) rosterForms.Add(pair.Key, pair.Value);
            SetRound();
            return false;
        }

        public static bool IsForgeBattle(int battle) { return battle > 0 && battle % 6 == 0; }

        public static bool IsForgeRoom(int room)
        {
            if (room <= 10) return room == RoomForBattle(6, false);
            int offset = room - 11;
            return offset % 5 < 4 && IsForgeBattle(10 + offset - offset / 5);
        }

        public bool LeaveForge(Func<bool> save, int ranks = ForgeTraining.Legacy)
        {
            if (!PendingForge || Game.Moves.Count != 0 || Game.HeroActionPly >= 0 || Game.Finished) return false;
            int previous = ForgeRanks;
            ForgeVisited = true;
            if (UsesForgeTraining && ForgeTraining.Valid(ranks) && ranks != previous)
            {
                ForgeRanks = ranks;
                SetRound();
            }
            if (save()) return true;
            ForgeVisited = false;
            if (ForgeRanks != previous)
            {
                ForgeRanks = previous;
                SetRound();
            }
            return false;
        }
    }
}
