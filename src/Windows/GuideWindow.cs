using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed class GuideWindow : RoyalDialog
{
    internal GuideWindow(bool showRogueRules, Size size) : base("Справочник", size, DialogArt.Book)
    {
        Panel[] pages = [Pieces(), Rules(), new ShopReferencePanel(Content), new StrategyReferencePanel(Content), Route()];
        Tabs(["Фигуры", "Рогалик", "Лавка", "Стратегии", "Маршрут"], showRogueRules ? 1 : 0, index =>
        {
            for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == index;
        });
        Controls.AddRange(pages);
        Footer();
    }

    private Panel Route()
    {
        var page = new Panel { Bounds = Content };
        void Step(int index, string title, string copy, string[] glyph)
        {
            var box = Royal.Part(page.ClientRectangle, 0, index * 20, 100, 19);
            var icon = Royal.Part(box, 2, 15, 11, 70);
            page.Paint += (_,e) =>
            {
                Box(e.Graphics, Rectangle.Inflate(box,-1,-1),Royal.Panel,4,Royal.Border);
                if (HasDialogGraphic(GraphicEffects.Icons)) Glyph(e.Graphics,glyph,icon,Gold);
            };
            page.Controls.Add(new RoyalLabel(Lang.Get(title), Royal.Part(box, 15, 5, 82, 35), Gold, TextSize+2));
            page.Controls.Add(new RoyalCopy(Lang.Get(copy), TextSize, Ink)
                { Bounds = Royal.Part(box, 15, 41, 82, 55) });
        }
        Step(0, "Лимит отряда", "Пешка 1, конь 2, слон 3, ладья 4, ферзь 6. Закалка +1, кроме ферзя. Цитадель весит 7.", UiGlyph.Crown);
        Step(1, "Стратегии", "Открой стратегии в Шашечной. Выбор из трёх карт перед боями 2, 16 и 31 действует весь забег.", DialogArt.Spark);
        Step(2, "Лавка", "Один визит за 10 монет. Победа над боссом возвращает визиты. В Шашечной можно открыть ещё два.", UiGlyph.Stall);
        Step(3, "Совет короны · 5, 15, 25…", "Нанимай бойцов, меняй ранг и расставляй фигуры. Закрепи строй для следующих боёв.", CouncilWindow.TableGlyph);
        Step(4, "Босс · 10, 20, 30…", "Открой закалочную в Шашечной. После победы над боссом кузнец ждёт тебя за лавкой.", ForgeWindow.Anvil);
        return page;
    }

    private Panel Pieces()
    {
        var page = new Panel { Bounds = Content };
        var r = page.ClientRectangle;
        int n = TextSize, side = r.Width * 30 / 100;
        var cover = new Rectangle(0, 0, side, r.Height);
        var table = Rectangle.FromLTRB(side + Gap, 0, r.Right, r.Bottom);
        page.Paint += (_, e) =>
        {
            var g = e.Graphics;
            Royal.Frame(g, cover, n);
            Royal.Art(g, Royal.Part(cover, 6, 6, 88, 36), Royal.Archive);
            Box(g, Royal.Part(cover, 10, 60, 80, 1) with { Height = 1 }, Royal.Border);
            Star(g, cover.Width / 2, cover.Height * 60 / 100, n / 3, Gold, true);
            Royal.Frame(g, table, n);
            Title(g, Lang.Get("Взятие"), Royal.Part(table, 51, 1, 23, 11), n, Mint);
            Title(g, Lang.Get("Потеря"), Royal.Part(table, 74, 1, 23, 11), n, Royal.Rose);
        };
        page.Controls.Add(new RoyalCopy(Lang.Get("Базовые очки рогалика"), n + 2, Gold, 0)
        { Bounds = Royal.Part(cover, 6, 42, 88, 17) });
        page.Controls.Add(new RoyalCopy(Lang.Get("Штрафы, усиления и множитель забега меняют итоговый счёт."), n, Ink, 0)
        { Bounds = Royal.Part(cover, 8, 62, 84, 34) });
        for (int i = 0; i < 6; i++)
        {
            var kind = (Kind)(i + 1);
            string name = RogueRun.PieceName(kind) + (kind == Kind.King ? Lang.Get(" (мат)") : "");
            string value = (Game.PiecePoints(kind) / 2).ToString();
            var row = new Panel { Bounds = Royal.Part(table, 2, 12 + i * 12, 96, 12), AccessibleName = name };
            row.MouseEnter += delegate { row.Invalidate(); };
            row.MouseLeave += delegate { row.Invalidate(); };
            row.Paint += (_, e) =>
            {
                var g = e.Graphics;
                var area = Rectangle.Inflate(row.ClientRectangle, 0, -1);
                bool over = area.Contains(row.PointToClient(Application.Pointer));
                Box(g, area, over ? RGB(0x48254c) : (int)kind % 2 == 0 ? Royal.Tile : RGB(0x38203f), 2);
                int s = Math.Min(area.Height - 2, area.Width / 8);
                PixelArt.DrawPiece(g, new(Gap, (row.Height - s) / 2, s, s), (int)kind);
                Title(g, name, new(Gap * 2 + s, 0, area.Width / 2 - 2 * Gap - s, row.Height), n, over ? Gold : Ink, -1);
                Title(g, "+" + value, Royal.Part(area, 51, 0, 24, 100), n + 1, Mint);
                Title(g, "-" + value, Royal.Part(area, 75, 0, 24, 100), n + 1, Royal.Rose);
            };
            page.Controls.Add(row);
        }
        page.Controls.Add(new RoyalCopy(Lang.Get("При победе оставшиеся фигуры соперника\nдают половину цены взятия.").Replace('\n', ' '), n - 2, Gold, 0)
        { Bounds = Royal.Part(table, 3, 84, 94, 15) });
        return page;
    }

    private Panel Rules()
    {
        var page = new Panel { Bounds = Content };
        var r = page.ClientRectangle;
        int n = TextSize;
        void Rule(int y, int height, string title, string detail, string score, string[] icon, Color ink)
        {
            var box = Royal.Part(r, 0, y, 100, height);
            var stat = Royal.Part(box, 1, 6, 21, 88);
            page.Paint += (_, e) =>
            {
                var g = e.Graphics;
                Box(g, Rectangle.Inflate(box, -1, -1), Royal.Panel, 4, Royal.Border);
                Box(g, stat, Royal.Tile, 3);
                if (HasDialogGraphic(GraphicEffects.Icons))
                    Glyph(g, icon, Royal.Part(stat, 30, 8, 40, 44), ink);
                Title(g, score, Royal.Part(stat, 5, 54, 90, 40), n + 4, ink);
            };
            int left = box.Width * 24 / 100, width = box.Width * 73 / 100;
            int titleHeight = Math.Min(2 * n + 2, box.Height / 3);
            int pad = Math.Clamp((box.Height - titleHeight) / 10, 3, Gap);
            page.Controls.Add(new RoyalLabel(Lang.Get(title), new(left, box.Top + pad, width, titleHeight), ink, n + 1));
            page.Controls.Add(new RoyalCopy(detail, n - 1, Ink)
            {
                Bounds = new(left, box.Top + pad + titleHeight, width, box.Height - 2 * pad - titleHeight),
                Tip = detail.Length > 140 && box.Height < 110 ? detail : null
            });
        }
        Rule(0, 22, "Оставшиеся ходы", Lang.Format("В конце раунда каждый оставшийся ход даёт {0} очков.", RogueRun.PointsPerUnusedMove),
            "+" + RogueRun.PointsPerUnusedMove, DialogArt.Clock, Gold);
        Rule(24, 39, "Близко к идеалу", Lang.Format("Победа за идеальное число ходов или на один ход дольше даёт {0} очков.", RogueRun.NearIdealPoints)
            + "\n" + Lang.Get("Игра ищет форсированный мат до трёх ходов. Если поиск его не находит, ориентир — 75% от среднего числа ходов, округлённые вверх."),
            "+" + RogueRun.NearIdealPoints, UiGlyph.Crown, Mint);
        Rule(65, 25, "Лимит ходов", Lang.Get("Когда ходов не остаётся, раунд проигран, даже если последним ходом поставлен мат."),
            "0", DialogArt.Flag, Royal.Rose);
        page.Controls.Add(new RoyalLabel(Lang.Get("Указаны базовые очки до множителей."), Royal.Part(r, 0, 91, 100, 9), Muted, n - 2, 0));
        return page;
    }

    public static void Open(Form owner, bool showRogueRules)
    {
        using var dialog = new GuideWindow(showRogueRules, ReadingSize(owner, 1390, 840));
        dialog.ShowDialog(owner);
    }
}
