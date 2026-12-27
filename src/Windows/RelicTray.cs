using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed class RelicTray : Control
{
    internal record Card(Kind Piece, string Label, string Tip, ShopItem Item, ShopRarity Rarity);
    internal Card Current => hover >= 0 && hover < cards.Count ? cards[hover] : null;
    internal event Action<bool> Inspect;
    private static readonly Color[] Faces = [RGB(0x223e81), RGB(0x691779), RGB(0x226172), RGB(0x77372b)];

    private readonly List<Card> cards = new();
    private readonly Timer motion = new() { Interval = 16 };
    private Game battle;
    private ShopItem purchased;
    private int recruits;
    private int hover = -1, scroll, tick;
    private float[] lift = [];
    private readonly bool shop;
    private bool floating;
    private int arriving = -1;
    private long arrival, lastFrame;
    internal void SettleArrival() => arriving = -1;
    internal void Receive(ShopItem item, long until)
    {
        arriving = cards.FindLastIndex(c => c.Item == item);
        if (arriving >= 0 && (arriving < scroll || arriving >= scroll + Count))
            scroll = Math.Clamp(arriving - Capacity/2,0,Math.Max(0,cards.Count-Capacity));
        arrival = until;
    }
    internal Point Landing => arriving >= scroll && arriving < scroll + Count
        ? new(X(arriving),Y(arriving)) : new(Width/2,Height/2);

    private int Margin => shop ? 48 : 32;
    private int Places => !shop ? 6 : Width < 255 ? 2 : 3;
    internal int CardHeight => Math.Max(1, Math.Min(Height * 81 / 100, (Width - Margin) * 274 / (Places * 210)));
    private int CardWidth => CardHeight * 210 / 274;
    private int Step => Math.Max(1, CardWidth * 99 / 100);
    private int Capacity => Math.Max(1, (Width - CardWidth - Margin) / Step + 1);
    private int Count => Math.Min(cards.Count, Capacity);
    private int X(int i) => (Width + (2 * (i - scroll) - Count + 1) * Step) / 2;
    private int Y(int i) => Height * 49 / 100 + (int)(Math.Min(3, Math.Abs(i - scroll - (Count - 1) / 2f)) * Height * .016f);

    internal RelicTray(bool shop = false)
    {
        this.shop = shop;
        Visible = false;
        BackColor = Color.Transparent;
        motion.Tick += delegate
        {
            bool moving = false;
            long now = UiMotion.Now;
            float dt = Math.Clamp(now - lastFrame,1,160) / 145f;
            lastFrame = now;
            for (int i = 0; i < lift.Length; i++)
            {
                lift[i] = Math.Clamp(lift[i] + (i == hover ? dt : -dt), 0, 1);
                moving |= lift[i] > 0 && lift[i] < 1;
            }
            tick++;
            if (!moving && (hover < 0 || tick >= 20))
            {
                if (floating) motion.Interval = 32;
                else motion.Stop();
            }
            Invalidate();
        };
    }

    internal void SetMotion(bool enabled)
    {
        floating = !shop && enabled && SystemInformation.IsMenuAnimationEnabled;
        if (!DialogArt.HasGraphic(this,GraphicEffects.Transitions)) SettleArrival();
        motion.Enabled = Visible && floating && cards.Count > 0;
        if (!motion.Enabled)
        {
            Array.Clear(lift);
            if (Current != null) lift[hover] = 1;
        }
        Invalidate();
    }

    internal Point? Source(string label)
    {
        int i=cards.FindIndex(c=>c.Label==label);
        return i>=scroll && i<scroll+Count ? new Point(Left+X(i),Top+Y(i)) : null;
    }

    internal void Bind(RogueRun run)
    {
        if (battle == run.Game && purchased == run.Purchased && recruits == run.Equipment.Recruits.Count) return;
        var acquired = run.Purchased & ~purchased;
        bool recruited = run.Equipment.Recruits.Count > recruits;
        purchased = run.Purchased;
        recruits = run.Equipment.Recruits.Count;
        battle = run.Game;
        Reset();
        arriving = -1;
        cards.Clear();
        scroll = 0;
        foreach (var item in ShopCatalog.Items.Where(item => item != ShopItem.Recruit && run.Has(item)))
        {
            var offer = run.Shop?.Stock.FirstOrDefault(o => o.Item == item) ?? ShopCatalog.ReferenceOffer(item, ShopRarity.Common);
            Kind piece = offer.Item switch
            {
                ShopItem.Sprint => Kind.Knight,
                ShopItem.CaptureSeal => Kind.Bishop,
                ShopItem.DoubleStake => Kind.Queen,
                ShopItem.Shield => Kind.Bishop,
                ShopItem.Reinforce => Kind.Rook,
                _ => offer.Icon == Kind.None ? Kind.King : offer.Icon
            };
            cards.Add(new(piece, offer.Name, ShopCatalog.RarityName(offer.Rarity) + " · " + offer.Effect, item,offer.Rarity));
        }
        for (int i = 0; i < run.Equipment.Recruits.Count; i++)
        {
            Kind piece = run.Equipment.Recruits[i];
            cards.Add(new(piece, ShopCatalog.ItemName(ShopItem.Recruit), RogueRun.PieceName(piece) + " · " +
                ShopCatalog.RarityName(run.Equipment.RecruitTiers[i]) + "\n" + Lang.Get("До конца забега"), ShopItem.Recruit,run.Equipment.RecruitTiers[i]));
        }
        lift = new float[cards.Count];
        if (shop && cards.Count > Capacity)
        {
            int added = recruited ? cards.Count - 1 : cards.FindIndex(c => (acquired & c.Item) != 0);
            scroll = Math.Clamp(added - Capacity / 2, 0, cards.Count - Capacity);
        }
        if (floating && Visible && cards.Count > 0) motion.Start();
        Invalidate();
    }

    private void SelectCard(int index)
    {
        if (hover == index) return;
        hover = index;
        AccessibleDescription = Current is Card c ? c.Label + " · " + c.Tip : "";
        Cursor = index < 0 ? Cursors.Default : Cursors.Hand;
        if (DialogArt.HasGraphic(this, GraphicEffects.Transitions) && SystemInformation.IsMenuAnimationEnabled)
        {
            tick = 0;
            lastFrame = UiMotion.Now;
            motion.Interval = 16;
            motion.Start();
        }
        else
        {
            if (!floating) motion.Stop();
            Array.Clear(lift);
            if (index >= 0) lift[index] = 1;
        }
        Inspect?.Invoke(index >= 0);
        Invalidate();
    }

    private void Reset()
    {
        SelectCard(-1);
        motion.Stop();
        Array.Clear(lift);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (motion == null) return;
        if (!Visible) { arriving = -1; Reset(); }
        else if (floating && cards.Count > 0) motion.Start();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (cards == null) return;
        Reset();
        scroll = Math.Min(scroll, Math.Max(0, cards.Count - Capacity));
        if (floating && Visible && cards.Count > 0) motion.Start();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int target = -1, best = CardWidth / 2 + 1;
        for (int i = scroll; i < scroll + Count; i++)
        {
            int dx = Math.Abs(e.X - X(i)), dy = e.Y - Y(i);
            if (dx >= best || dy < -CardHeight / 2 - (i == hover ? Height / 9 : 0) || dy > CardHeight / 2) continue;
            best = dx;
            target = i;
        }
        SelectCard(target);
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); SelectCard(-1); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left || Count == cards.Count) return;
        int dir = e.X < 21 ? -1 : e.X >= Width - 21 ? 1 : 0;
        if (dir == 0) return;
        scroll = Math.Clamp(scroll + dir, 0, cards.Count - Count);
        SelectCard(-1);
        Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        scroll = Math.Clamp(scroll - Math.Sign(e.Delta), 0, Math.Max(0, cards.Count - Capacity));
        OnMouseMove(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Height < 50 || Width < 70) return;
        var g = e.Graphics;
        if (cards.Count == 0)
        {
            // Three engraved recesses distinguish an empty collection from acquired cards.
            for (int i = 0; i < 3; i++)
            {
                var state = g.Save();
                g.TranslateTransform(Width / 2 + (i - 1f) * Math.Min(Step, (Width - CardWidth - 12) / 2), Height * .54f);
                g.RotateTransform((i - 1f) * 4);
                float scale = CardHeight / 204f;
                g.ScaleTransform(scale, scale);
                var edge = Color.FromArgb(125, i == 1 ? RGB(0xdf97fa) : RGB(0x89b2ec));
                Box(g, new(-67, -99, 134, 198), RGB(0x1c1236), 7, edge, 2);
                Box(g, new(-61, -93, 122, 186), Color.FromArgb(70, Faces[i]), 4, RGB(0x594677));
                Star(g, 0, -55, 14, edge);
                Star(g, 0, 55, 14, edge);
                g.Restore(state);
            }
            int labelWidth = Math.Min(Width - 10, CardWidth * 3);
            var label = new Rectangle((Width - labelWidth) / 2, Height * 54 / 100 - Height / 10, labelWidth, Height / 5);
            Box(g, label, Night, 5, RGB(0x796599), 2);
            Title(g, Lang.Get("Пусто"), label, Math.Max(11, Height / 12), Muted);
            return;
        }
        int spare = (Width - CardWidth - (Count - 1) * Step) / 2;
        if (spare > Height / 3 && Count == cards.Count)
        {
            foreach (int x in new[] { spare / 2, Width - spare / 2 })
            {
                Box(g, new Rectangle(x - spare / 4, Height / 2, spare / 2, 2), Royal.Border);
                Star(g, x, Height / 2, Math.Max(3, Height / 32), Gold, true);
            }
        }
        for (int i = scroll; i < scroll + Count; i++) if (i != hover) DrawCard(g, i);
        if (Current != null) DrawCard(g, hover);
        if (scroll > 0) Title(g, "<", new(2, 0, 20, Height), 16, Gold);
        if (scroll + Count < cards.Count) Title(g, ">", new(Width - 22, 0, 20, Height), 16, Gold);
    }

    private void DrawCard(Graphics g, int i)
    {
        long now = UiMotion.Now;
        if (i == arriving && now < arrival) return;
        var card = cards[i];
        var saved = g.Save();
        float t = UiMotion.Ease(lift[i]);
        float offset = Math.Clamp(i - scroll - (Count - 1) / 2f, -2, 2);
        float spread = hover < 0 || Capacity == Count ? 0 : Math.Sign(i - hover) * lift[hover] * CardWidth * .08f;
        float drift = floating ? Height * .016f * (1 - t) * (float)Math.Sin(now * .00135 + i * .85) : 0;
        g.TranslateTransform(X(i) + spread, Y(i) - t * Height * .052f + drift);
        g.RotateTransform(offset * 2.7f * (1 - t));
        float scale = CardHeight / 204f * (1 + .03f * t);
        g.ScaleTransform(scale, scale);
        Royal.Arc(g, new(-78, -102, 156, 204), card.Item, card.Label, i, fan: true, rarity:card.Rarity);
        if (i == arriving)
        {
            long age = now - arrival;
            UiMotion.Shine(g,new(-74,-98,148,196),age/380f,Gold,90);
        }
        if (shop && i == hover && motion.Enabled && DialogArt.HasGraphic(this, GraphicEffects.Battle))
            Burst(g, new(-57, -56, 114, 114), tick - 4);
        g.Restore(saved);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) motion.Dispose();
        base.Dispose(disposing);
    }
}
