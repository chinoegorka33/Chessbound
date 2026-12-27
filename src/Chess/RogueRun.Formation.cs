using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClassicChess;

internal sealed partial class RogueRun
{
    // Use the same keys as the forge. Duplicate pieces keep their own temper and square.
    private Dictionary<int,int> formation = new();
    private readonly Stack<Dictionary<int,int>> formationHistory = new();
    private readonly Dictionary<int,bool> formationTargets = new();
    internal bool HasFormation => formation.Count > 0;
    internal bool FormationActive { get; private set; }
    internal bool CanUndoFormation => EditingCouncil && formationHistory.Count > 0;
    internal int CouncilHires { get; private set; }

    internal const int CouncilCapacity = 15;
    internal static int CouncilPrice(Kind kind) => 5 * ArmyDraft.Price(kind);
    internal bool CanHire(Kind kind) =>
        EditingCouncil && kind is >= Kind.Pawn and <= Kind.Queen &&
        CouncilRoster().Length < CouncilCapacity && (DeveloperMode || Coins >= CouncilPrice(kind)) &&
        DeploymentCost + ArmyDraft.Price(kind) <= ArmyLimit;

    internal bool Hire(Kind kind, Func<bool> save)
    {
        if (!CanHire(kind)) return false;
        int cost = DeveloperMode ? 0 : CouncilPrice(kind);
        var oldHand = Draft.Pieces;
        var oldShop = Shop;
        var oldForms = rosterForms.ToArray();
        var oldPins = formation;
        int key = (int)kind * 100 + oldHand.Count(k => k == kind);
        // Insert before recruits and temporary allies of the same kind.
        int Shift(int k) => k >= key && k / 100 == (int)kind && k < 590 ? k + 1 : k;
        formation = formation.ToDictionary(p => Shift(p.Key), p => p.Value);
        rosterForms.Clear();
        foreach (var pair in oldForms)
        {
            int newKey = Shift(pair.Key);
            rosterForms.Add(newKey, pair.Value with { Key = newKey });
        }
        Draft.SetPieces(oldHand.Append(kind));
        CouncilHires++;
        Coins -= cost;
        Shop = null;
        SetRound();
        if (cardKeys.ContainsValue(key) && DeploymentCost <= ArmyLimit && ArmyDraft.Load(Game.InitialPosition) <= ArmyLimit && save())
        {
            formationHistory.Clear();
            return true;
        }
        CouncilHires--;
        Coins += cost;
        Draft.SetPieces(oldHand);
        formation = oldPins;
        rosterForms.Clear();
        foreach (var pair in oldForms) rosterForms.Add(pair.Key, pair.Value);
        Shop = oldShop;
        SetRound();
        return false;
    }

    private string FormationData => CouncilHires.ToString(CultureInfo.InvariantCulture) + ":" +
        (HasFormation ? string.Join(",", formation.OrderBy(p=>p.Key).Select(p => FormattableString.Invariant($"{p.Key}.{p.Value}"))) : "-");

    private void ReadFormation(string hires, string pins)
    {
        if (!int.TryParse(hires, NumberStyles.None, CultureInfo.InvariantCulture, out int count) ||
            count > 10000000 || Draft.Pieces.Count > 4 + count || count > 0 && Round < BossInterval / 2)
            throw new FormatException();
        CouncilHires = count;
        if (pins == "-") return;
        var cards = CouncilRoster();
        if (Round < BossInterval / 2 || pins.Length > 8 * CouncilCapacity) throw new FormatException();
        foreach (var pair in pins.Split(','))
        {
            var fields = pair.Split('.');
            if (fields.Length != 2 || !int.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out int key) ||
                !int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out int square) ||
                key >= 590 || !cards.Any(c=>c.Key == key) || !HomeSquare(key, square) ||
                formation.ContainsValue(square) || !formation.TryAdd(key,square)) throw new FormatException();
        }
    }

    private bool HomeSquare(int key, int square) => (uint)square < BoardSize * 4 &&
        (key / 100 != (int)Kind.Pawn || square >= BoardSize);

    internal bool IsPinned(int square) => FormationActive && formation.ContainsValue(square);

    internal bool CanArrange(int square) => EditingCouncil && cardKeys.TryGetValue(square, out int key) &&
        key < 590 && CouncilRoster().Any(p => p.Key == key);

    internal bool CanArrange(int from, int to)
    {
        if (!EditingCouncil || from == to || !cardKeys.TryGetValue(from, out int sourceKey) || !HomeSquare(sourceKey,to)) return false;
        int cache = from * Game.InitialPosition.SquareCount + to;
        if (formationTargets.TryGetValue(cache, out bool ok)) return ok;
        if (!CanArrange(from)) return false;
        var pos = Game.InitialPosition;
        if (!pos.IsEmpty(to) && (!CanArrange(to) || !HomeSquare(cardKeys[to],from))) return formationTargets[cache] = false;
        var cells = Enumerable.Range(0,pos.SquareCount).Select(i=>pos[i]).ToArray();
        var forms = Enumerable.Range(0,pos.SquareCount).Select(pos.Form).ToArray();
        (cells[from],cells[to]) = (cells[to],cells[from]);
        (forms[from],forms[to]) = (forms[to],forms[from]);
        return formationTargets[cache] = SafeOpening(new Position(cells,1,Castling.None,-1,0)) &&
            SafeOpening(new Position(cells,1,Castling.None,-1,0, forms:forms,training:ForgeRanks));
    }

    internal bool Arrange(int from, int to, Func<bool> save)
    {
        if (!CanArrange(from,to)) return false;
        var next = FormationActive ? new Dictionary<int,int>(formation) : new Dictionary<int,int>();
        next[cardKeys[from]] = to;
        if (cardKeys.TryGetValue(to,out int other)) next[other] = from;
        return ChangeFormation(next, save, false);
    }

    internal bool PinFormation(Func<bool> save)
    {
        if (!EditingCouncil) return false;
        var next = cardKeys.Where(p => CanArrange(p.Key) && HomeSquare(p.Value, p.Key))
            .ToDictionary(p => p.Value, p => p.Key);
        return next.Count > 0 && (!FormationActive || next.Count != formation.Count) && ChangeFormation(next, save, false);
    }

    internal bool ResetFormation(Func<bool> save) =>
        EditingCouncil && HasFormation && ChangeFormation(new(), save, false);

    internal bool UndoFormation(Func<bool> save) =>
        CanUndoFormation && ChangeFormation(formationHistory.Peek(), save, true);

    private bool ChangeFormation(Dictionary<int,int> next, Func<bool> save, bool undo)
    {
        var old = formation;
        var oldShop = Shop;
        formation = next;
        Shop = null;
        SetRound();
        if ((undo || !HasFormation || FormationActive) && save())
        {
            if (undo) formationHistory.Pop();
            else formationHistory.Push(old);
            return true;
        }
        formation = old;
        Shop = oldShop;
        SetRound();
        return false;
    }

    private static bool SafeOpening(Position p) =>
        !p.InCheck(1) && !p.InCheck(-1) && p.LegalMoves().Count > 0;

    // Apply all pins simultaneously before generating shop targets. A card already on a
    // requested square trades places with the card at the start of the displacement chain.
    private void ApplyCouncilFormation()
    {
        formationTargets.Clear();
        FormationActive = false;
        if (!HasFormation || !UseCardKeys) return;
        var board = encounter.Position;
        var moves = new Dictionary<int,int>();
        foreach (var item in cardKeys)
            if (formation.TryGetValue(item.Value, out int target)) moves.Add(item.Key,target);
        if (moves.Count != formation.Count) return;
        var taken = moves.Values.ToHashSet();
        foreach (int start in moves.Keys.Where(k=>!taken.Contains(k)).ToArray())
        {
            int end = moves[start];
            while (moves.TryGetValue(end,out int next)) end = next;
            if (board[end] == 0) continue;
            if (!cardKeys.TryGetValue(end,out int key) || !HomeSquare(key,start)) return;
            moves[end] = start;
        }
        var cells = Enumerable.Range(0, board.SquareCount).Select(i=>board[i]).ToArray();
        foreach (int source in moves.Keys) cells[source] = 0;
        foreach (var m in moves) cells[m.Value] = board[m.Key];
        var preview = new Position(cells,1,Castling.None,-1,0,training:ForgeStartRanks);
        if (!SafeOpening(preview)) return;

        int Remap(int sq) => moves.GetValueOrDefault(sq,sq);
        void Transfer<T>(Dictionary<int,T> map)
        {
            var entries = map.ToArray();
            map.Clear();
            foreach (var p in entries) map.Add(Remap(p.Key),p.Value);
        }
        var oldKeys = cardKeys.ToArray();
        Transfer(cardKeys);
        if (!SafeOpening(DeployForms(preview, new List<int>())))
        {
            cardKeys.Clear();
            foreach (var p in oldKeys) cardKeys.Add(p.Key,p.Value);
            return;
        }
        Transfer(encounter.Marks);
        Transfer(deployedRecruits);
        Transfer(strategicRecruits);
        reservePawn = Remap(reservePawn);
        var recruits = encounter.Recruits.Select(Remap).ToArray();
        encounter.Recruits.Clear();
        encounter.Recruits.UnionWith(recruits);
        encounter.Replace(preview);
        FormationActive = true;
    }
}
