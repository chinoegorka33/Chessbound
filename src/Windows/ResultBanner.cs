using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed class ResultBanner : Panel
{
    private readonly RoyalLabel title = new("", Rectangle.Empty, Gold, 20, 0);
    private readonly RoyalCopy detail = new("", 16, Ink, 0);
    private Button action;
    private readonly PixelButton visit = new("", Royal.Selected) { BattleFace = Royal.Selected, Visible = false };
    internal event Action VisitShop;

    internal void OfferShop(RogueRun run)
    {
        interest = run?.SavingsIncome ?? 0;
        visit.Visible = run != null && run.DraftRoute && !run.Finished;
        if (!visit.Visible) return;
        visit.Enabled = run.CanVisitShop;
        visit.Text = Lang.Format("Лавка · {0} монет · {1}/{2}", run.VisitPrice, run.VisitsAvailable, run.VisitLimit);
        visit.Tip = run.VisitsAvailable == 0 ? Lang.Get("Победи босса, чтобы восстановить визиты.") :
            Lang.Format("Вход стоит {0} монет. Победа над боссом восстанавливает все визиты.",run.VisitPrice);
        visit.AccessibleName = visit.Text;
        visit.AccessibleDescription = visit.Tip;
    }
    private int interest;
    private RoundOutcome tone;
    private string score, factor, total, bonus;
    private Color Accent => tone == RoundOutcome.Win ? Mint : tone == RoundOutcome.Loss ? Royal.Rose : Gold;

    public ResultBanner()
    {
        Visible = false;
        Controls.AddRange([title, detail, visit]);
        visit.Click += (_, _) => VisitShop?.Invoke();
    }

    public void Present(string caption, string explanation, RoundOutcome result)
    {
        tone = result;
        title.Text = caption;
        title.ForeColor = Accent;
        detail.Text = explanation.Replace('\n', ' ');
        AccessibleName = caption + ". " + detail.Text;
        Visible = true;
        Invalidate(true);
    }

    public void SetAction(Button button, decimal points, decimal multiplier, int reward)
    {
        action = button;
        if (action != null)
        {
            if (action.Parent != this) Controls.Add(action);
            if (action is PixelButton next) next.BattleFace = Gold;
            score = Lang.Score(points);
            factor = multiplier.ToString("0.####", Lang.Culture);
            total = Lang.Score(points * multiplier);
            bonus = reward==0 ? "" : reward.ToString("+0;-0",Lang.Culture);
            if (interest > 0 && reward >= interest) bonus += Lang.Format(" (вклад +{0})",interest);
            AccessibleDescription = score + " × " + factor + " = " + total + (reward!=0 ? " · "+(reward>0?"+":"−")+Lang.CoinAmount(Math.Abs(reward)) : "");
        }
        else AccessibleDescription = "";
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (title == null || Width <= 0 || Height <= 0) return;
        Rectangle Part(int x, int y, int w, int h) => Royal.Part(ClientRectangle, x, y, w, h);
        title.Pixels = action == null ? Math.Clamp(Height / 4, 13, 22) : Math.Clamp(Height / 13, 19, 30);
        title.Bounds = action == null ? Part(7, 4, 86, 45) : Part(26, 9, 70, 15);
        detail.Bounds = action == null ? Part(6, 47, 88, 48) : Part(26, 24, 70, bonus.Length > 0 ? 14 : 20);
        if (action != null)
        {
            action.Bounds = visit.Visible ? Part(52, 79, 43, 16) : Part(5, 79, 90, 16);
            if (visit.Visible) visit.Bounds = Part(5, 79, 45, 16);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = ClientRectangle;
        if (Width < 1 || Height < 1) return;
        int n = Math.Clamp(Width / 34, 12, 20);
        Box(g, r, Night);
        Royal.Frame(g, r, n);
        if (action == null) return;
        Rectangle Part(int x, int y, int w, int h) => Royal.Part(r, x, y, w, h);
        var art = Part(3, 5, 24, 41);
        RoyalMedal.Draw(g, art, tone == RoundOutcome.Loss ? -(int)Kind.King : tone == RoundOutcome.Win ? (int)Kind.King : (int)Kind.Rook,
            Accent, tone == RoundOutcome.Win, tone == RoundOutcome.Win);
        if (bonus.Length != 0)
        {
            BattleArt.Token(g, Part(51, 38, 7, 9));
            Title(g, bonus, Part(59, 38, 33, 9), n, Gold, -1);
        }
        Box(g, Part(5, 51, 27, 22), RGB(0x343760), 4, RGB(0x698bc4));
        Box(g, Part(38, 51, 21, 22), RGB(0x59253f), 4, RGB(0xa34b67));
        Title(g, score, Part(6, 51, 25, 22), n + 3, Ink);
        Title(g, "×", Part(32, 51, 6, 22), n, Muted);
        Title(g, factor, Part(39, 51, 19, 22), n + 3, Royal.Rose);
        Title(g, "=", Part(59, 51, 7, 22), n, Muted);
        Title(g, total, Part(66, 51, 30, 22), n + 9, Gold);
    }
}
