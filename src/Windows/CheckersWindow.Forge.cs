using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed partial class CheckersWindow
{
    private int shownTemper = 1, shownStage;
    private readonly PixelButton[] stages = new PixelButton[4];
    private RoyalCopy temperText;
    private Temper previewForm;

    private void BuildTemperGuide()
    {
        var left = forge.ClientRectangle;
        var right = training.ClientRectangle;
        int side = Math.Min(left.Width * 90 / 100, left.Height * 63 / 100);
        var board = new Rectangle((left.Width - side) / 2, left.Height * 42 / 100 - side / 2, side, side);
        forge.Paint += (_, e) =>
        {
            var g = e.Graphics;
            Royal.Frame(g, left, TextSize);
            Title(g, Lang.Get(previewForm?.Name ?? "Исходная форма"), Royal.Part(left, 4, 2, 92, 8), TextSize + 2, Gold);
            TemperDiagram.Draw(g, board, (shownTemper + 1) / 2, previewForm, shownTemper is 7 or 9 ? 10 : 9);
            Title(g, Lang.Get("Точка — ход"), Royal.Part(left, 3, 74, 42, 9), TextSize - 2, Gold);
            Title(g, Lang.Get("Крест — взятие"), Royal.Part(left, 46, 74, 51, 9), TextSize - 2, DialogArt.Rose);
        };
        for (int i = 0; i < stages.Length; i++)
        {
            int stage = i;
            var button = new PixelButton("", Royal.Tile);
            button.RoyalPaint = (g, r, over) =>
            {
                bool active = stage == shownStage;
                Royal.TileBox(g, Rectangle.Inflate(r, -2, -1), active, over);
                Title(g, button.Text, Royal.Part(r, 4, 0, 92, 100), TextSize - 2, active ? Mint : Ink);
            };
            button.Click += delegate { SetStage(stage); };
            stages[i] = button;
            forge.Controls.Add(button);
        }

        // Both counters double as shortcuts to their exact nodes in the upgrade tree.
        void Counter(PermanentUpgrade id, Rectangle bounds, int align)
        {
            int index = Array.FindIndex(Map, node => node.Id == id);
            var button = new PixelButton(Map[index].Name, Royal.Tile)
            {
                Bounds = bounds, Tip = Map[index].Effect, AccessibleDescription = Map[index].Effect
            };
            button.RoyalPaint = (g, r, over) =>
            {
                bool capacity = id == PermanentUpgrade.TemperLimit;
                string label = capacity
                    ? Lang.Format("Лимит закалки · {0}", RogueRun.TemperCapacity(developerMode ? id : progress.Upgrades))
                    : Lang.Format("Вторая закалка · {0}%", HasUpgrade(id) ? RogueRun.TwinChance : 0);
                if (over) Box(g, r, Royal.Tile, 3);
                Title(g, label, r, TextSize, over ? Ink : HasUpgrade(id) ? Mint : capacity ? Gold : Muted, align);
            };
            button.Click += delegate { ShowPage(Page.Upgrades); Inspect(index); };
            training.Controls.Add(button);
        }
        Counter(PermanentUpgrade.TemperLimit, Royal.Part(right, 3, 2, 44, 7), -1);
        Counter(PermanentUpgrade.TwinTemper, Royal.Part(right, 48, 2, 49, 7), 1);
        training.Paint += (_, e) =>
        {
            var g = e.Graphics;
            Royal.Frame(g, right, TextSize);
            Box(g, Royal.Part(right, 3, 67, 94, 30), Royal.Tile, 4);
            string piece = RogueRun.PieceName((Kind)((shownTemper + 1) / 2));
            Title(g, piece + " · " + Lang.Get(Temper.Names[shownTemper]), Royal.Part(right, 5, 68, 90, 8), TextSize + 1, Mint, -1);
        };
        temperText = new RoyalCopy("", TextSize, Ink) { Bounds = Royal.Part(right, 5, 76, 90, 20) };
        training.Controls.Add(temperText);
        for (int i = 0; i < Temper.Names.Length - 1; i++)
        {
            int id = i + 1;
            var form = new Temper(id);
            var tile = new PixelButton(Lang.Get(Temper.Names[id]), Royal.Tile)
            {
                Bounds = Royal.Part(right, 3 + i % 3 * 32, 10 + i / 3 * 19, 30, 17),
                AccessibleDescription = Lang.Get(Temper.Lore[id])
            };
            tile.RoyalPaint = (g, r, over) =>
            {
                bool current = shownTemper == id;
                Royal.TileBox(g, r, current, over);
                ForgeWindow.DrawFigure(g, Royal.Part(r, 18, 4, 64, 61), (id + 1) / 2, form);
                Title(g, tile.Text, Royal.Part(r, 4, 65, 92, 29), Math.Max(10, TextSize - 2), current ? Mint : Ink);
                if (current) Glyph(g, DialogArt.Check, Royal.Part(r, 79, 8, 15, 28), Mint);
            };
            tile.Click += delegate { ShowTemper(id); };
            training.Controls.Add(tile);
        }
        ShowTemper(1);
    }

    private void ShowTemper(int id)
    {
        shownTemper = id;
        temperText.Text = Lang.Get(Temper.Lore[id]);
        int count = id switch { 9 => 4, 4 or 8 => 3, _ => 2 };
        var row = Royal.Part(forge.ClientRectangle, 3, 84, 94, 12);
        for (int i = 0; i < stages.Length; i++)
        {
            var button = stages[i];
            button.Visible = i < count;
            if (i >= count) continue;
            button.Text = Lang.Get(i switch
            {
                0 => "До", 1 => "После", 2 when id == 4 => "2 взятия",
                2 when id == 8 => "С конём", 2 => "7 ходов", _ => "Ещё 4 взятия"
            });
        }
        int weight = stages.Take(count).Sum(button => button.Text.Length + 4);
        int start = row.Left, used = 0;
        for (int i = 0; i < count; i++)
        {
            used += stages[i].Text.Length + 4;
            int end = row.Left + row.Width * used / weight;
            stages[i].Bounds = Rectangle.FromLTRB(start, row.Top, end, row.Bottom);
            start = end;
        }
        SetStage(1);
    }

    private void SetStage(int stage)
    {
        shownStage = stage;
        previewForm = stage switch
        {
            0 => null,
            1 => new Temper(shownTemper),
            _ when shownTemper == 4 => new Temper(4, Takes: 2),
            _ when shownTemper == 8 => new Temper(8, Passenger: Kind.Knight),
            _ => new Temper(9, Moves: 7, Takes: stage == 3 ? 4 : 0)
        };
        Invalidate(true);
    }
}
