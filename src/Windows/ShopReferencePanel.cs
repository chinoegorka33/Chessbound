using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed class ShopReferencePanel : Panel
{
    private readonly ShopItem[] items = ShopCatalog.Items.ToArray();
    private readonly ListBox list;
    private readonly RoyalLabel heading, price, riskHeading;
    private readonly RoyalCopy effect, risks;
    private readonly WrappedTextPanel text;
    private readonly int[] itemPieces;
    private readonly PixelButton[] tiers = new PixelButton[RogueDifficulty.MaxLevel];
    private ShopRarity rarity;
    private Ware[] wares;
    private bool dice;
    private readonly RoyalLabel wareTitle, warePrice;
    private readonly RoyalCopy wareEffect, wareRule;

    public ShopReferencePanel(Rectangle bounds)
    {
        Bounds = bounds;
        int n = Math.Clamp(Height / 31, 12, 18), gap = Math.Max(8, n - 2), indexWidth = Width * 29 / 100;
        var index = new DialogArtPanel(new(0, 0, indexWidth, Height), Gold) { RoyalFrame = true };
        int h = Math.Clamp(Height / 11, 30, 50);
        var section = new ComboBox
        {
            Bounds=new(gap,gap,indexWidth-2*gap,h),
            AccessibleName=Lang.Get("Отдел лавки")
        };
        RoyalDialog.StyleCombo(section);
        foreach (string name in new[]{"Арканы","Гамбиты","Кубики"}) section.Items.Add(Lang.Get(name));
        section.SelectedIndex=0;
        index.Controls.Add(section);
        list = new ListBox
        {
            Bounds = new(gap,2*gap+h,indexWidth-2*gap,Height-3*gap-h),
            BackColor = Royal.Panel,
            ForeColor = Ink,
            ItemHeight = Math.Max(23, (Height - 3*gap - h) / items.Length),
            AccessibleName = Lang.Get("Товары лавки")
        };
        itemPieces = items.Select(item => (int)ShopCatalog.ReferenceOffer(item, ShopCatalog.Rarity(item, 0)).Icon).ToArray();
        foreach (var item in items) list.Items.Add(ShopCatalog.ItemName(item));
        list.DrawItem += DrawItem;
        list.MouseMove += delegate { list.Invalidate(); };
        list.MouseLeave += delegate { list.Invalidate(); };
        index.Controls.Add(list);
        var details = new DialogArtPanel(new(indexWidth + gap, 0, Width - indexWidth - gap, Height), Gold) { RoyalFrame = true };
        var r = Rectangle.Inflate(details.ClientRectangle, -gap, -gap);
        bool compact = r.Width < 630;
        int cols = compact ? 3 : 5;
        int top = r.Y + h * (compact ? 2 : 1) + gap;
        var content = Rectangle.FromLTRB(r.X, top, r.Right, r.Bottom);
        var card = Royal.Part(content, 1, 3, 30, 94);
        var info = Royal.Part(content, 34, 0, 65, 100);
        heading = new RoyalLabel("", Royal.Part(info, 0, 2, 100, 15), Ink, n + 4);
        price = new RoyalLabel("", Royal.Part(info, 0, 17, 100, 11), Gold, n - 2);
        details.Paint += (_, e) =>
        {
            if (wares!=null || list.SelectedIndex < 0) return;
            var g = e.Graphics;
            int w = Math.Min(card.Width, card.Height * 210 / 274), height = w * 274 / 210;
            var art = new Rectangle(card.X + (card.Width - w) / 2, card.Y + (card.Height - height) / 2, w, height);
            Royal.Arc(g, art, items[list.SelectedIndex], heading.Text, list.SelectedIndex, rarity:rarity);
            Box(g, new(info.X, info.Top + info.Height * 30 / 100, info.Width, 1), Royal.Border);
        };
        details.Controls.AddRange([heading, price]);
        for (int i = 0; i < tiers.Length; i++)
        {
            var tier = (ShopRarity)i;
            int step = r.Width / cols;
            var button = new PixelButton(ShopCatalog.RarityName(tier), Royal.Tile)
            { Bounds = new(r.X + i % cols * step, r.Y + i / cols * h, step - 3, h - 3) };
            button.RoyalPaint = (g, box, over) =>
            {
                bool active = button.SelectionAccent.HasValue;
                Royal.TileBox(g, box, active, over);
                if (active) Royal.Selection(g, box, button.Text, true);
                else Title(g, button.Text, Rectangle.Inflate(box, -5, 0), Math.Max(10, n - 3),
                    button.Enabled ? ShopCardArt.Accent(tier) : RGB(0x92778d));
            };
            button.Click += delegate { rarity = tier; ShowOffer(); };
            tiers[i] = button;
            details.Controls.Add(button);
        }
        var benefit = new RoyalLabel(Lang.Get("Эффект"), Rectangle.Empty, Mint, n);
        effect = new RoyalCopy("", n, Ink);
        riskHeading = new RoyalLabel("", Rectangle.Empty, Royal.Rose, n);
        risks = new RoyalCopy("", n - 1, Royal.Rose);
        text = new WrappedTextPanel(benefit, effect, riskHeading, risks) { Bounds = Royal.Part(info, 0, 35, 100, 64) };
        details.Controls.Add(text);
        var other = new DialogArtPanel(details.Bounds,Gold) { RoyalFrame=true,Visible=false };
        var illustration=Royal.Part(r,3,7,24,51);
        other.Paint+=(_,e)=>
        {
            if (wares==null || list.SelectedIndex<0) return;
            var w=wares[list.SelectedIndex];
            int x=illustration.X+illustration.Width/2, y=illustration.Y+illustration.Height/2;
            int side=Math.Min(illustration.Width,illustration.Height);
            var accent=ShopCardArt.Accent(w.Rarity);
            if (dice) BazaarWindow.DrawDie(e.Graphics,x,y,side,w.Id,accent);
            else
            {
                Star(e.Graphics,x,y,side/2,Color.FromArgb(85,accent),true);
                PixelArt.DrawPiece(e.Graphics,new(x-side/3,y-side/3,side*2/3,side*2/3),(int)w.Icon);
            }
            Title(e.Graphics,ShopCatalog.RarityName(w.Rarity),Royal.Part(r,1,58,28,10),n,accent);
            Box(e.Graphics,Royal.Part(r,4,70,92,1) with {Height=1},Royal.Border);
        };
        wareTitle=new RoyalLabel("",Royal.Part(r,32,5,65,13),Gold,n+6);
        wareEffect=new RoyalCopy("",n+1,Ink) {Bounds=Royal.Part(r,32,21,65,32)};
        warePrice=new RoyalLabel("",Royal.Part(r,32,54,65,14),Mint,n);
        wareRule=new RoyalCopy("",n,Ink,0) {Bounds=Royal.Part(r,4,73,92,24)};
        other.Controls.AddRange([wareTitle,wareEffect,warePrice,wareRule]);
        section.SelectedIndexChanged+=delegate
        {
            list.Items.Clear();
            dice=section.SelectedIndex==2;
            wares=section.SelectedIndex==0 ? null : dice ? Bazaar.Dice : Bazaar.Gambits;
            details.Visible=wares==null;
            other.Visible=wares!=null;
            if (wares==null) foreach(var item in items) list.Items.Add(ShopCatalog.ItemName(item));
            else foreach(var ware in wares) list.Items.Add(ware.Name);
            list.SelectedIndex=0;
        };
        Controls.AddRange([index,details,other]);
        list.SelectedIndexChanged += delegate { ShowOffer(); };
        list.SelectedIndex = 0;
    }

    private void ShowOffer()
    {
        if (list.SelectedIndex < 0) return;
        if (wares!=null)
        {
            var w=wares[list.SelectedIndex];
            wareTitle.Text=w.Name;
            wareTitle.Parent.Invalidate();
            wareEffect.Text=w.Text;
            int cost=Bazaar.BasePrice(w,dice,1);
            warePrice.Text=dice ? Lang.Format("Базовая цена · {0}",Lang.CoinAmount(cost)) :
                Lang.Format("Цены · {0} / {1} / {2}",cost,Bazaar.BasePrice(w,false,3),Bazaar.BasePrice(w,false,0));
            wareRule.Text=Lang.Get(dice ?
                "Сумка вмещает 6 разных кубиков. Играй до хода фигурой. Лимит — один кубик за ход и три за бой." :
                "Цены указаны за один бой, три боя и весь забег. Условие проверяется в каждом бою. Срок идёт даже без бонуса.");
            return;
        }
        var item = items[list.SelectedIndex];
        bool variants = ShopTiers.HasVariants(item);
        if (!variants) rarity = ShopCatalog.Rarity(item, 0);
        var offer = ShopCatalog.ReferenceOffer(item, rarity);
        heading.Text = offer.Name;
        heading.Parent.Invalidate();
        price.Text = Lang.Format("{0} · базовая цена {1} монет", ShopCatalog.RarityName(offer.Rarity), offer.Price);
        for (int i = 0; i < tiers.Length; i++)
        {
            tiers[i].Enabled = variants || i == (int)offer.Rarity;
            tiers[i].SelectionAccent = i == (int)rarity ? Mint : null;
            tiers[i].Invalidate();
        }
        effect.Text = offer.Effect;
        risks.Text = offer.CostText ?? "";
        riskHeading.Text = risks.Text.Length == 0 ? "" : Lang.Get("Условия и риски");
        text.Fit();
    }

    private void DrawItem(object sender, DrawItemEventArgs e)
    {
        var r = RoyalDialog.ListRow(list, e);
        if (DialogArt.HasGraphic(this, GraphicEffects.Icons))
        {
            int s = Math.Min(34, r.Height - 2);
            PixelArt.DrawPiece(e.Graphics, new(r.X, r.Y + (r.Height - s) / 2, s, s), wares==null ? itemPieces[e.Index] : (int)wares[e.Index].Icon);
            r = Rectangle.FromLTRB(r.X + s + 5, r.Y, r.Right, r.Bottom);
        }
        Title(e.Graphics, (string)list.Items[e.Index], r, Math.Clamp(r.Height / 3, 10, 17),
            e.State.HasFlag(DrawItemState.Selected) ? Mint : Ink, -1);
    }
}
