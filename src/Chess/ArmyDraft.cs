using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassicChess;

// The seed fixes both the hand and its order. Keep the table stable for saved runs.
internal sealed class ArmyDraft
{
    private static readonly (string Name, string Pieces, int Weight)[] Hands =
    [
        ("Королевский строй", "PNBR", 15),
        ("Передовой дозор", "PPNR", 16),
        ("Стражи ворот", "PPBR", 11),
        ("Кавалерия", "PNNR", 12),
        ("Диагональный удар", "PPNB", 10),
        ("Конная гвардия", "NNNR", 6),
        ("Перекрёстный огонь", "PPBB", 5),
        ("Двойной бастион", "PNRR", 8),
        ("Пешее ополчение", "PPPP", 4),
        ("Цитадель", "PPRR", 12),
        ("Три башни", "PRRR", 1)
    ];

    private readonly string name;
    public string Name => Lang.Get(name);
    public IReadOnlyList<Kind> Pieces { get; private set; }
    internal void SetPieces(IEnumerable<Kind> pieces) => Pieces = Array.AsReadOnly(pieces.ToArray());

    internal const int Limit = 10;
    internal static int StartingLimit(PermanentUpgrade upgrades) => (upgrades & PermanentUpgrade.ArmyLimit) != 0 ? 15 : Limit;
    public int Cost => Pieces.Sum(k => Price(k));
    internal static int Price(Kind kind, bool tempered = false)
    {
        int value = kind switch
        {
            Kind.Pawn => 1, Kind.Knight => 2, Kind.Rook => 4, Kind.Bishop => 3, Kind.Queen => 6, _ => 0
        };
        return value > 0 && kind != Kind.Queen && tempered ? value + 1 : value;
    }

    internal static int Price(Kind kind, Temper form) => form?.Id == 8 ? 7 : Price(kind, form != null);

    internal static int Load(Position board)
    {
        int total = 0;
        for (int i = 0; i < board.SquareCount; i++)
        {
            if (board[i] <= 0) continue;
            var form = board.Form(i);
            total += Price((Kind)board[i], form);
            if (form != null) total += Price(form.Passenger, form.Guest);
        }
        return total;
    }

    public ArmyDraft(int seed, PermanentUpgrade upgrades = 0, bool legacy = false)
    {
        var random = new Random(unchecked(seed ^ 0x37521CD));
        int roll = random.Next(100);
        foreach (var hand in Hands)
        {
            if ((roll -= hand.Weight) >= 0) continue;
            string lineup = hand.Pieces;
            name = hand.Name;
            if (!legacy && (upgrades & PermanentUpgrade.QueenDraft) != 0 &&
                new Random(unchecked(seed ^ 0x571BA3)).Next(100) < 15)
            {
                lineup = "QPPN";
                name = "Свита ферзя";
            }
            else if (!legacy && (upgrades & PermanentUpgrade.ArmyLimit) == 0)
            {
                // Two of the original draws would now exceed ten points.
                if (lineup == "PNRR") { lineup = "PNNB"; name = "Конный эскорт"; }
                if (lineup == "PRRR") { lineup = "PBBB"; name = "Три слона"; }
            }
            var pieces = new Kind[4];
            for (int i = 0; i < pieces.Length; i++)
            {
                int j = random.Next(i + 1);
                pieces[i] = pieces[j];
                pieces[j] = lineup[i] switch
                {
                    'P' => Kind.Pawn, 'N' => Kind.Knight, 'B' => Kind.Bishop, 'R' => Kind.Rook, 'Q' => Kind.Queen,
                    _ => throw new InvalidOperationException()
                };
            }
            Pieces = Array.AsReadOnly(pieces);
            if (!legacy && Cost > StartingLimit(upgrades)) throw new InvalidOperationException("Overweight army");
            return;
        }
        throw new InvalidOperationException("Army weights must total 100.");
    }
}
