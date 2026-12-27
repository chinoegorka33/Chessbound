using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed partial class ChessWindow
{
    private Rectangle classicFrame, clockPanel, pointsPanel, inspectionPanel;
    private int ClassicUnit => Math.Clamp(Math.Min(sidebar.Width / 17, sidebar.Height / 43), 10, 28);
    private int ClassicHead => Math.Clamp(ClientSize.Height / 12, 52, 112);

    private void PlaceClassic(int files)
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        int gap = Math.Clamp(h / 60, 8, 24), head = ClassicHead;
        int room = w - 4 * gap - 2 * Math.Clamp(w / 5, 170, 360);
        int height = Math.Min(h - head - 2 * gap, room * 15 / 16);
        if (height < 100) return;
        int width = height * 16 / 15;
        int top = head + (h - head - height) / 2;
        classicFrame = new((w - width) / 2, top, width, height);
        int column = classicFrame.Left - gap * 2;
        sidebar.SetBounds(gap, top, column, height);
        history.SetBounds(w - gap - column, top, column, height);
        int grid = height * 87 / 100 / files * files;
        board.SetBounds((w - grid) / 2, top + (height - grid) / 2, grid, grid);

        int n = ClassicUnit;
        clockPanel = new(0, 0, column, height * 36 / 100);
        pointsPanel = new(0, clockPanel.Bottom + gap, column, height * 29 / 100);
        inspectionPanel = Rectangle.FromLTRB(0, pointsPanel.Bottom + gap, column, height);
        status.Bounds = Royal.Part(clockPanel, 6, 5, 88, 21);
        status.Pixels = n * 5 / 4;
        foreach (RoyalLabel label in new[] { whiteClock, blackClock })
        {
            label.Bounds = Royal.Part(ClockRow(label), 52, 0, 43, 100);
            label.Pixels = n * 3 / 2;
        }
        score.Bounds = Royal.Part(pointsPanel, 6, 24, 88, 30);
        score.Pixels = n * 7 / 4;
        roundValue.Bounds = Royal.Part(pointsPanel, 6, 72, 42, 21);
        moveValue.Bounds = Royal.Part(pointsPanel, 52, 72, 42, 21);
        roundValue.Pixels = moveValue.Pixels = n * 6 / 5;
        coins.Parent.Hide();
        LayoutPiecePreview();

        int button = Math.Max(34, head * 2 / 3), bw = Math.Min(w / 7, button * 7 / 2);
        gear.SetBounds(w - 20 - bw, (head - button) / 2, bw, button);
        book.SetBounds(gear.Left - gap - bw * 4 / 5, gear.Top, bw * 4 / 5, button);
        gameMode.SetBounds(head + gap, 0, classicFrame.Left - head - gap, head);
        gameMode.Pixels = n * 3 / 2;
        int center = Math.Min(classicFrame.Width, 2 * (book.Left - w / 2 - gap));
        resultBanner.SetBounds((w - center) / 2, 1, center, head - 2);
        hint.Pixels = Math.Clamp(n, 11, 22);
        hint.Bounds = Royal.Part(resultBanner.Bounds, 9, 0, 82, 100);
        developerWin.SetBounds((w - bw) / 2, gear.Top, bw, button);
        developerWin.BattleFace = Purple;
        Invalidate();
    }

    private Rectangle ClockRow(RoyalLabel label) =>
        Royal.Part(clockPanel, 6, label == whiteClock ? 29 : 61, 88, 29);

    private void PlaceClassicDetails()
    {
        int n = ClassicUnit;
        var area = Rectangle.Inflate(inspectionPanel, -n, -n);
        if (area.Height < 1) return;
        if (roundCard.Visible)
        {
            int height = piecePreview.Visible ? area.Height / 2 : area.Height;
            roundCard.SetBounds(area.X, area.Bottom - height, area.Width, height);
            resultTitle.Pixels = n;
            resultTitle.Bounds = Royal.Part(roundCard.ClientRectangle, 0, 0, 100, 38);
            bool pair = CanArchive && CanContinueResult;
            int w = pair ? (area.Width - n / 2) / 2 : area.Width;
            int bh = Math.Min(n * 3, height * 56 / 100);
            nextRound.SetBounds(0, height - bh, w, bh);
            archiveRound.SetBounds(area.Width - w, height - bh, w, bh);
            area.Height -= height;
        }
        if (piecePreview.Visible) piecePreview.Bounds = area;
    }

    private void PaintClassicHeader(Graphics g)
    {
        Royal.Banner(g, ClientRectangle, ClassicHead);
        if (developerWin.Visible || !hint.Visible) return;
        int n = ClassicUnit;
        foreach (int side in new[] { -1, 1 })
            Star(g, Width / 2 + side * (hint.Width / 2 + n), ClassicHead / 2, n / 3, Gold, true);
    }

    private void PaintClassicStats(Graphics g)
    {
        int n = ClassicUnit;
        foreach (var panel in new[] { clockPanel, pointsPanel, inspectionPanel })
            Royal.Frame(g, panel, n);
        foreach (var label in new[] { whiteClock, blackClock })
        {
            var row = ClockRow(label);
            int side = label == whiteClock ? 1 : -1;
            bool active = !roundCard.Visible && game.Position.Side == side;
            Box(g, row, active ? Royal.Selected : Royal.Tile, 4, active ? Mint : Royal.Border, Math.Max(1, n / 12));
            int k = Math.Min(row.Width / 5, row.Height * 3 / 4);
            var icon = new Rectangle(row.Left + n / 2, row.Y + (row.Height - k) / 2, k, k);
            Box(g, icon, RGB(side == 1 ? 0x64436f : 0xb69ac8), 3);
            PixelArt.DrawPiece(g, icon, side * (int)Kind.King);
            Title(g, Game.ColorName(side), Rectangle.FromLTRB(icon.Right + n / 2, row.Top,
                label.Left - 2, row.Bottom), n * 4 / 5, active ? Mint : Ink, -1);
        }
        Title(g, Lang.Get(network == null ? "Очки белых / чёрных" : "Счёт хоста / гостя"),
            Royal.Part(pointsPanel, 5, 6, 90, 20), n, Muted);
        Box(g, new Rectangle(n, score.Bottom, sidebar.Width - 2 * n, 1), Royal.Border);
        Title(g, Lang.Get("Раунд"), Royal.Part(pointsPanel, 6, 57, 42, 17), n * 4 / 5, Muted);
        Title(g, Lang.Get("Ход"), Royal.Part(pointsPanel, 52, 57, 42, 17), n * 4 / 5, Muted);
        if (piecePreview.Visible || roundCard.Visible) return;
        if (HasGraphic(GraphicEffects.Background))
            Royal.Art(g, Royal.Part(inspectionPanel, 5, 9, 90, 54), network == null ? Royal.Hall : Royal.Network);
        Title(g, Lang.Get("Осмотр доски"), Royal.Part(inspectionPanel, 6, 63, 88, 14), n, Gold);
        Title(g, Lang.Get("ПКМ по фигуре или клетке"), Royal.Part(inspectionPanel, 6, 77, 88, 14), Math.Max(9, n * 4 / 5), Muted);
    }
}
