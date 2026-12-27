using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClassicChess;

internal enum CouncilResult { Blocked, SaveFailed, Missed, Promoted, Demoted }
internal sealed record CouncilPiece(Kind Kind, int Key, Temper Form)
{
    internal int Cost => ArmyDraft.Price(Kind, Form);
    internal CouncilPiece Promoted() => ChangeRank(RogueRun.NextRank(Kind));
    internal CouncilPiece ChangeRank(Kind next)
    {
        int id = next == ClassicChess.Kind.Queen ? 9 : 2 * (int)next - (Form?.Id ?? 0) % 2;
        return new CouncilPiece(next, Key, Form == null ? null : new Temper(id, Key: Key));
    }
}

internal sealed partial class RogueRun
{
    internal const int DismissPrice = 15, PromotionChance = 25, DemotionChance = 90;
    internal int MaxArmyLimit => HasPermanent(PermanentUpgrade.ArmyLimit) ? 30 : 15;
    internal int ArmyLimit { get; private set; } = ArmyDraft.Limit;
    internal int LimitPrice => ArmyLimit < MaxArmyLimit ? 30 + 5 * (ArmyLimit - ArmyDraft.StartingLimit(Upgrades)) : 0;
    internal int LegacyThrough { get; private set; }
    internal bool CouncilVisited { get; private set; }
    internal bool DemotionAttempted { get; private set; }
    internal bool CouncilAttempted { get; private set; }
    internal static bool IsCouncilLevel(int round) => round > 0 && round % BossInterval == BossInterval / 2;
    internal bool CouncilLevel => DraftRoute && Round > LegacyThrough && IsCouncilLevel(Round);
    internal bool PendingCouncil => CouncilLevel && !CouncilVisited;
    internal bool CouncilNext => DraftRoute && IsCouncilLevel(Round + 1);
    private bool EditingCouncil => PendingCouncil && Purchased == ShopItem.None && Equipment.ShopRefreshes == 0 &&
        Game.Moves.Count == 0 && Game.HeroActionPly < 0 && !Game.DeveloperWin && !Game.Resigned;

    // The part of an upgraded save already played on the old 9,17,... calendar stays intact.
    internal int PossibleBossWins
    {
        get
        {
            int old = Math.Min(Round - 1, LegacyThrough);
            return Math.Max(0, (old - 1) / 8) + (Round - 1) / BossInterval - old / BossInterval;
        }
    }

    internal string CouncilData => string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2}:{3}:{4}:{5}",
        LegacyThrough, ArmyLimit, CouncilVisited ? 1 : 0, CouncilAttempted ? 1 : 0,
        Draft.Pieces.Count == 0 ? "-" : string.Concat(Draft.Pieces.Select(k => (char)('0' + (int)k))), DemotionAttempted ? 1 : 0) + ":" + FormationData;

    private void ReadCouncilData(string data, bool oldDraft)
    {
        if (oldDraft) { LegacyThrough = Round; return; }
        if (data == null) return;
        var f = data.Split(':');
        if (f.Length is not (5 or 6 or 8) || f.Length >= 6 && f[5] is not ("0" or "1") ||
            !int.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out int legacy) ||
            legacy < 0 || legacy > Round ||
            !int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out int limit) ||
            limit < ArmyDraft.StartingLimit(Upgrades) || limit > MaxArmyLimit ||
            f[2] is not ("0" or "1") || f[3] is not ("0" or "1") ||
            f[4] != "-" && (f[4].Length < 1 || f[4].Length > (f.Length == 8 ? CouncilCapacity : 4) || f[4].Any(c => c < '1' || c > '5')))
            throw new FormatException();
        LegacyThrough = legacy;
        ArmyLimit = limit;
        CouncilVisited = f[2] == "1";
        CouncilAttempted = f[3] == "1";
        DemotionAttempted = f.Length >= 6 && f[5] == "1";
        if (!CouncilLevel && (CouncilVisited || CouncilAttempted || DemotionAttempted) ||
            PendingCouncil && (Purchased != ShopItem.None || Equipment.ShopRefreshes != 0))
            throw new FormatException();
        Draft.SetPieces(f[4] == "-" ? Array.Empty<Kind>() : f[4].Select(c => (Kind)(c - '0')));
        if (f.Length == 8) ReadFormation(f[6],f[7]);
    }

    internal static Kind NextRank(Kind kind) => kind switch
    {
        Kind.Pawn => Kind.Knight,
        Kind.Knight => Kind.Bishop,
        Kind.Bishop => Kind.Rook,
        Kind.Rook => Kind.Queen,
        _ => Kind.None
    };

    internal static Kind PreviousRank(Kind kind) => kind switch
    {
        Kind.Queen => Kind.Rook, Kind.Rook => Kind.Bishop,
        Kind.Bishop => Kind.Knight, Kind.Knight => Kind.Pawn, _ => Kind.None
    };

    internal bool CanDemote(int index)
    {
        if (!EditingCouncil || DemotionAttempted) return false;
        var roster = CouncilRoster();
        return (uint)index < (uint)roster.Length && PreviousRank(roster[index].Kind) != Kind.None &&
            (roster[index].Key < 590 || Equipment.Recruits.Count < 15);
    }

    internal CouncilResult TryDemote(int index, Func<bool> save)
    {
        if (!CanDemote(index)) return CouncilResult.Blocked;
        bool success = new Random(unchecked(Seed ^ Round * 108301 ^ 0x34A9621)).Next(100) < DemotionChance;
        DemotionAttempted = true;
        bool written = success ? EditPiece(index, PreviousRank(CouncilRoster()[index].Kind), save) : save();
        if (written) return success ? CouncilResult.Demoted : CouncilResult.Missed;
        DemotionAttempted = false;
        return CouncilResult.SaveFailed;
    }

    // Only the permanent cards can be edited. The king and temporary allies never get a slot.
    internal CouncilPiece[] CouncilRoster()
    {
        if (!DraftRoute) return Array.Empty<CouncilPiece>();
        var pieces = new List<CouncilPiece>();
        var index = new int[6];
        void Add(Kind kind, int key)
        {
            rosterForms.TryGetValue(key, out var form);
            pieces.Add(new CouncilPiece(kind, key, form));
        }
        foreach (var kind in Draft.Pieces.Concat(Equipment.Recruits))
            Add(kind, (int)kind * 100 + index[(int)kind]++);
        for (int i = 0; i < QueensBought; i++) Add(Kind.Queen, 590 + i);
        return pieces.ToArray();
    }

    internal bool CanPromote(int index)
    {
        if (!EditingCouncil || CouncilAttempted) return false;
        var roster = CouncilRoster();
        if ((uint)index >= (uint)roster.Length) return false;
        var piece = roster[index];
        Kind next = NextRank(piece.Kind);
        return next != Kind.None && DeploymentCost - piece.Cost +
            piece.Promoted().Cost <= ArmyLimit;
    }

    internal CouncilResult TryPromote(int index, Func<bool> save)
    {
        if (!CanPromote(index)) return CouncilResult.Blocked;
        // A reload cannot reroll the same visit. Commit the attempt before showing its outcome.
        var random = new Random(unchecked(Seed ^ Round * 486187739 ^ 0x612DEC5));
        bool success = random.Next(100) < PromotionChance;
        CouncilAttempted = true;
        bool written = success ? EditPiece(index, NextRank(CouncilRoster()[index].Kind), save) : save();
        if (written) return success ? CouncilResult.Promoted : CouncilResult.Missed;
        CouncilAttempted = false;
        return CouncilResult.SaveFailed;
    }

    internal bool Dismiss(int index, Func<bool> save)
    {
        if (!EditingCouncil || Coins < DismissPrice || (uint)index >= (uint)CouncilRoster().Length) return false;
        Coins -= DismissPrice;
        if (EditPiece(index, Kind.None, save)) return true;
        Coins += DismissPrice;
        return false;
    }

    private bool EditPiece(int index, Kind next, Func<bool> save)
    {
        var before = CouncilRoster();
        var originalDraft = Draft.Pieces;
        var originalGear = Equipment;
        var originalShop = Shop;
        var originalQueens = QueensBought;
        var forms = rosterForms.ToArray();
        var previousPins = formation;
        formation = new();
        Equipment = originalGear.Copy();
        bool remove = next == Kind.None;
        int recruit = index - originalDraft.Count;
        if (recruit < 0)
        {
            var hand = originalDraft.ToList();
            if (remove) hand.RemoveAt(index); else hand[index] = next;
            Draft.SetPieces(hand);
        }
        else if (recruit < Equipment.Recruits.Count)
        {
            if (remove)
            {
                Equipment.Recruits.RemoveAt(recruit);
                Equipment.RecruitTiers.RemoveAt(recruit);
            }
            else Equipment.Recruits[recruit] = next;
        }
        else
        {
            QueensBought--;
            if (!remove)
            {
                Equipment.Recruits.Add(next);
                Equipment.RecruitTiers.Add(ShopRarity.Common);
            }
        }

        // Forge keys use kind and ordinal. Keep every other card's own temper and counters.
        var after = CouncilRoster();
        rosterForms.Clear();
        foreach (var item in forms)
        {
            if (before.Any(p => p.Key == item.Key)) continue;
            // Shift any trailing bonus allies of that kind along with the edited permanent cards.
            int delta = (int)next == item.Key / 100 ? 1 : 0;
            if ((int)before[index].Kind == item.Key / 100 && before[index].Key < 590) delta--;
            int shifted = item.Key + delta;
            rosterForms[shifted] = item.Value with { Key = shifted };
        }
        for (int i = 0; i < before.Length; i++)
        {
            if (i == index && remove) continue;
            int slot = remove && i > index ? i - 1 : i;
            if (!remove && before[index].Key >= 590)
            {
                int firstHired = originalDraft.Count + originalGear.Recruits.Count;
                if (i == index) slot = firstHired;
                else if (i >= firstHired && i < index) slot++;
            }
            int key = after[slot].Key;
            if (previousPins.TryGetValue(before[i].Key, out int square) && HomeSquare(key, square)) formation[key] = square;
            if (before[i].Form == null) continue;
            var form = i == index ? before[i].ChangeRank(next).Form : before[i].Form;
            rosterForms[key] = form with { Key = key };
        }
        Shop = null;
        SetRound();
        if (DeploymentCost <= ArmyLimit && ArmyDraft.Load(Game.InitialPosition) <= ArmyLimit && save())
        {
            formationHistory.Clear();
            return true;
        }
        formation = previousPins;
        Draft.SetPieces(originalDraft);
        Equipment = originalGear;
        QueensBought = originalQueens;
        rosterForms.Clear();
        foreach (var item in forms) rosterForms.Add(item.Key, item.Value);
        Shop = originalShop;
        SetRound();
        return false;
    }

    internal bool BuyArmyLimit(Func<bool> save)
    {
        int price = LimitPrice;
        if (!EditingCouncil || price == 0 || Coins < price) return false;
        var originalShop = Shop;
        Coins -= price;
        ArmyLimit++;
        Shop = null;
        SetRound();
        if (save()) { formationHistory.Clear(); return true; }
        ArmyLimit--;
        Coins += price;
        Shop = originalShop;
        SetRound();
        return false;
    }

    internal bool LeaveCouncil(Func<bool> save)
    {
        if (!EditingCouncil) return false;
        CouncilVisited = true;
        if (save()) return true;
        CouncilVisited = false;
        return false;
    }
}
