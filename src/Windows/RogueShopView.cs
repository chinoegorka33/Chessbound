using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed class RogueShopView : Panel
{
    private readonly Panel details = new() { BackColor = Color.Transparent };
    private readonly Label merchantWords = new() { TextAlign = ContentAlignment.MiddleCenter, ForeColor = Ink };
    private readonly Label effect = new() { ForeColor = Ink }, tradeoff = new() { ForeColor = DialogArt.Rose };
    private readonly RoyalLabel wallet = new("",Rectangle.Empty,Gold,18,0);
    private readonly Label health = DialogArt.Caption("", 13, DialogArt.Rose, Rectangle.Empty, ContentAlignment.MiddleCenter);
    private readonly RogueLivesView heart = new();
    private readonly WrappedTextPanel offerText;
    private readonly ToolTip tips = new();
    private readonly PixelButton[] products = new PixelButton[6];
    private readonly Font small = new("BoldPixels", 14, FontStyle.Regular, GraphicsUnit.Pixel);
    private readonly Font body = new("BoldPixels", 16, FontStyle.Regular, GraphicsUnit.Pixel);
    private readonly Font wide = new("BoldPixels", 27, FontStyle.Regular, GraphicsUnit.Pixel);
    private readonly Font large = new("BoldPixels", 20, FontStyle.Regular, GraphicsUnit.Pixel);
    private readonly PixelButton buy = ActionButton("Купить", RGB(0x24735e));
    private readonly PixelButton leave = ActionButton("В бой", Gold);
    private readonly PixelButton refresh = ActionButton("", Purple);
    private readonly PixelButton pin = ActionButton("Закрепить до обновления", RGB(0x263e79));
    private readonly RoyalLabel oddsHeading = new("",Rectangle.Empty,Muted,12,0);
    private readonly RelicTray owned = new(shop:true) { Visible = true };
    private readonly ShopScene scene = new();
    internal MotionLayer EffectsLayer { get; } = new();
    private long paidAt = -1;
    private ShopOffer purchase;
    private int source, spent;
    internal TutorialDialogue Tutorial { get; } = new(shop: true);
    private RogueRun run;
    private RogueShop shop;
    private ShopOffer[] stock;
    private int selected;
    private bool icons = true;
    private Rectangle merchant, display, shelf, actions, army;
    private int unit, pad;
    private readonly System.Collections.Generic.List<ArmyRow> rows = new();
    private int armyCount, saying;
    private static readonly string[] Sayings =
    [
        "Добро пожаловать! Каждая монета может изменить ход битвы.",
        "Золото звенит громко. Конь заходит тихо.",
        "Присмотрись к пешкам. У каждой свои планы на корону.",
        "Нашёл что-то ценное? Закрепи карту перед обновлением.",
        "Кузнец берёт плату за ферзя. А за разговор с ним пока не берёт."
    ];
    internal ShopOffer Reserved { get; private set; }
    internal Control[] Counters { get; } = [new Panel { BackColor = Night }, new Panel { BackColor = Night }];
    private ArmyPicker picker;
    private int? singleRecruit;
    internal int? Choice => singleRecruit ?? picker?.Selection?.Value;
    internal PixelButton BuyButton => buy;
    internal Control TutorialItem => products.FirstOrDefault(product => product.Visible) ?? buy;
    public event Action<ShopOffer> Buy;
    public event Action Checkout;
    internal event Action<int> Browse;
    private readonly PixelButton gambits = ActionButton("Гамбиты",RGB(0x684190));
    private readonly PixelButton dice = ActionButton("Кубики",RGB(0x235754));
    public event Action RefreshStock;

    private static PixelButton ActionButton(string text, Color color) => new(Lang.Get(text), color) { BattleFace = color };

    public RogueShopView()
    {
        BackColor = Night;
        Visible = false;
        offerText = new WrappedTextPanel(effect, tradeoff) { BackColor = Color.Transparent };
        details.Controls.Add(offerText);
        Counters[0].Controls.Add(wallet);
        Counters[1].Controls.AddRange([heart, health]);
        Counters[0].Paint += (_, e) =>
        {
            if (icons) Token(e.Graphics,new(4,heart.Top,heart.Width,heart.Height));
        };
        scene.EffectsLayer = EffectsLayer;
        Controls.Add(EffectsLayer);
        EffectsLayer.Paint += (_,e) => DrawExchange(e.Graphics);
        scene.Cursor = merchantWords.Cursor = Cursors.Hand;
        scene.Click += Speak;
        merchantWords.Click += Speak;
        tips.SetToolTip(scene, Lang.Get("Нажмите на торговца, чтобы поговорить"));
        owned.Inspect+=show=>tips.SetToolTip(owned,show?owned.Current?.Tip??"":"");
        Controls.AddRange(Counters);
        Controls.AddRange([owned, scene, merchantWords, Tutorial, details, buy, pin, refresh, oddsHeading, leave]);
        gambits.Click += delegate { Browse?.Invoke(0); };
        dice.Click += delegate { Browse?.Invoke(1); };
        Controls.AddRange([gambits,dice]);
        buy.Click += delegate { if (stock != null) Buy?.Invoke(stock[selected]); };
        leave.Click += delegate { Checkout?.Invoke(); };
        refresh.Click += delegate { RefreshStock?.Invoke(); };
        pin.Click += delegate
        {
            Reserved = Reserved == stock[selected] ? null : stock[selected];
            UpdateSelection();
        };
        tips.SetToolTip(pin, Lang.Get("Можно сохранить одну карту при следующем обновлении. Покупки сохраняются всегда."));
        for (int i = 0; i < products.Length; i++)
        {
            int index = i;
            var product = new PixelButton("", Night, 10);
            product.Click += delegate { selected = index; UpdateSelection(); };
            products[i] = product;
            Controls.Add(product);
        }
    }

    internal void ShowTutorial(string text, bool last = false)
    {
        scene.Visible = merchantWords.Visible = text == null;
        if (text == null) Tutorial.Hide();
        else Tutorial.Present(text, last);
        PlaceContents();
    }

    public void ShowRun(RogueRun current)
    {
        if (run != current) Reserved = null;
        run = current;
        gambits.Visible = dice.Visible = run.DraftRoute;
        dice.Text = Lang.Format("Кубики · {0}/6",run.Bag.Count);
        gambits.Text = Lang.Format("Гамбиты · {0}",run.Gambits.Count);
        leave.Text = Lang.Get(run.DraftRoute && run.ForgeDue
            ? "В закалочную" : "В бой");
        if (shop != run.Shop)
        {
            paidAt = -1;
            owned.SettleArrival();
            var held = Reserved;
            bool restock = shop != null && scene.Visible;
            shop = run.Shop;
            stock = shop.Stock.OrderBy(o => o.Category).ToArray();
            selected = Reserved == null ? -1 : Array.FindIndex(stock, o => o.Item == Reserved.Item);
            if (selected < 0) selected = Math.Max(0, Array.FindIndex(stock, run.CanBuy));
            Reserved = null;
            scene.ShowMerchant(shop.Merchant);
            saying = 0;
            merchantWords.Text = Lang.Get(Sayings[0]);
            merchantWords.ForeColor = Ink;
            long deal = EffectsLayer.Play(850);
            for (int i = 0; i < products.Length; i++)
            {
                products[i].Visible = i < stock.Length;
                if (i < stock.Length)
                    products[i].Deal(deal < 0 || restock && (stock[i].Item == held?.Item || run.Has(stock[i].Item))
                        ? -1 : deal + i*55);
            }
        }
        if (Reserved != null && (run.Has(Reserved.Item) || !stock.Any(o => o != Reserved && !run.Has(o.Item)))) Reserved = null;
        owned.Bind(run);
        heart.UpdateLives(run.Lives, run.DeveloperMode, run.MaxHealth, run.ExtraHeart);
        wallet.Text = run.DeveloperMode ? "∞" : run.Coins.ToString(Lang.Culture);
        health.Text = run.DeveloperMode ? "∞" : run.Lives + "/" + run.MaxHealth + (run.ExtraHeart ? " +1" : "");
        wallet.AccessibleName = Lang.Get("Монеты") + " " + wallet.Text;
        health.AccessibleName = Lang.Get("Жизни") + " " + health.Text;
        PlaceContents();
        UpdateSelection();
    }

    private void Speak(object sender, EventArgs e)
    {
        scene.React(false);
        saying = (saying + 1) % Sayings.Length;
        merchantWords.ForeColor = Ink;
        merchantWords.Text = Lang.Get(Sayings[saying]);
    }

    private void BindArmy()
    {
        foreach (var row in rows) row.Dispose();
        rows.Clear();
        var gear = run.Equipment;
        var board = run.ShopArmy(out int recruit);
        var forge = picker?.Forge == true ? picker : null;
        string Bonus(int sq)
        {
            var labels = new System.Collections.Generic.List<string>();
            if (sq == recruit) labels.Add(ShopCatalog.ItemName(ShopItem.Recruit));
            if (run.Has(ShopItem.Reinforce) && shop.Preview[sq] > 0 && board[sq] != shop.Preview[sq])
                labels.Add(ShopCatalog.ItemName(ShopItem.Reinforce));
            if (sq == gear.Crest || run.Has(ShopItem.Crest) && gear.Crest < 0 &&
                (stock.First(o => o.Item == ShopItem.Crest).Tiered || board[sq] == (int)shop.Featured))
                labels.Add(ShopCatalog.ItemName(ShopItem.Crest));
            if (sq == gear.Bounty) labels.Add(ShopCatalog.ItemName(ShopItem.Bounty));
            return string.Join(" · ", labels);
        }
        var armySquares = Enumerable.Range(0,board.SquareCount).Where(s => board[s] > 0).ToArray();
        armyCount = armySquares.Length;
        var groups = armySquares.GroupBy(s => (Kind: Position.PieceKind(board[s]), Form: board.Form(s)?.Name,
            Bonus: Bonus(s), Target: forge?.Result(s) ?? "")).OrderByDescending(group => group.Key.Kind);
        foreach (var group in groups)
        {
            var squares = group.ToArray();
            var form = board.Form(squares[0]);
            string caption = Lang.Get(group.Key.Form ?? RogueRun.PieceName(group.Key.Kind)) + " × " + squares.Length;
            bool marked = group.Key.Target.Length > 0;
            string detail = marked ? group.Key.Target : group.Key.Bonus;
            bool available = forge != null && squares.Any(forge.CanChoose);
            var row = new ArmyRow
            {
                Enabled = available, TabStop = available, Cursor = available ? Cursors.Hand : Cursors.Default,
                AccessibleName = caption + (detail.Length == 0 ? "" : " · " + detail)
            };
            row.Click += delegate { forge?.ChooseGroup(squares); };
            row.Paint += (_,e) =>
            {
                var g = e.Graphics;
                Color edge = marked ? Mint : row.Hover && available ? Gold :
                    detail.Length > 0 ? Gold : available ? RGB(0x9b7ec9) : RGB(0x513a73);
                Box(g,Rectangle.Inflate(row.ClientRectangle,-1,-1),marked ? RGB(0x20463f) : Night,4,edge,marked ? 2 : 1);
                int side = Math.Min(row.Height - 4, unit*3);
                ForgeWindow.DrawFigure(g,new(5,(row.Height-side)/2,side,side),(int)group.Key.Kind,form);
                var name = new Rectangle(side+10,0,row.Width-side-16,row.Height);
                if (detail.Length > 0) name.Height /= 2;
                Title(g,caption,name,Math.Max(10,unit*4/5),forge != null && !available && !marked ? Muted : Ink,-1);
                name.Y += name.Height;
                Title(g,detail,name,Math.Max(9,unit*2/3),marked ? Mint : Gold,-1);
            };
            rows.Add(row);
            Controls.Add(row);
        }
        PlacePicker();
    }

    internal sealed class ArmyRow : Button
    {
        internal bool Hover { get; private set; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hover = false; Invalidate(); }
    }

    public void ShowNotice(string text)
    {
        bool bought = text == Lang.Get("Куплено"), refreshed = text == Lang.Get("Ассортимент обновлён.");
        merchantWords.ForeColor = bought || refreshed ? Mint : DialogArt.Rose;
        merchantWords.Text = bought ? Lang.Get("Хороший выбор. Пусть удача будет на вашей стороне!") :
            refreshed ? Lang.Get("Свежие товары! Посмотрим, что приглянется.") : text;
    }

    public void SetMotion(bool enabled)
    {
        EffectsLayer.SetAmbient(enabled);
        if (!DialogArt.HasGraphic(this,GraphicEffects.Transitions))
        {
            paidAt = -1;
            owned.SettleArrival();
            foreach (var product in products) product.Deal(-1);
            scene.ResetMotion();
        }
    }

    // Called only after the save succeeds and the tray has rebound to the new inventory.
    internal void Exchange(ShopOffer item, int cost)
    {
        scene.React(true);
        paidAt = EffectsLayer.Play(1080);
        purchase = item;
        spent = cost;
        if (paidAt < 0 || item == null) return;
        source = selected;
        products[source].Deal(-1);
        owned.Receive(item.Item,paidAt+660);
    }

    private void DrawExchange(Graphics g)
    {
        if (paidAt < 0) return;
        long age = EffectsLayer.Now-paidAt;
        if (age >= 1080) return;
        var counter = Counters[0];
        var walletPoint = new Point(counter.Left+4+heart.Width/2,counter.Top+counter.Height/2);
        if (spent>0 && icons)
        {
            var target = scene.Visible ? new Point(scene.Left+scene.Width*83/100,scene.Top+scene.Height*70/100)
                                       : new Point(counter.Left+counter.Width/2,counter.Bottom);
            if (scene.Visible) UiMotion.Coins(g,walletPoint,target,unit+3,age,Math.Min(4,spent));
            UiMotion.Sparks(g,walletPoint.X,walletPoint.Y,unit*2,age/490f,Gold,9);
            if (scene.Visible) UiMotion.Sparks(g,target.X,target.Y,unit*3,(age-450)/560f,Gold);
        }
        if (purchase == null)
        {
            UiMotion.Shine(g,Rectangle.Inflate(refresh.Bounds,-3,-4),age/470f,Mint);
            return;
        }
        var card = products[source];
        var artwork = card.ShopCardBounds();
        var from = UiMotion.Center(artwork);
        from.Offset(card.Location);
        var landing = owned.Landing;
        var to = new Point(owned.Left+landing.X,owned.Top+landing.Y);
        var tint = ShopCardArt.Accent(purchase.Rarity);
        UiMotion.Sparks(g,from.X,from.Y,unit*5,age/540f,tint);
        if (age < 660)
        {
            float t = UiMotion.Ease((age-60)/600f);
            int x = from.X+(int)((to.X-from.X)*t);
            int y = from.Y+(int)((to.Y-from.Y)*t-Height*.125f*4*t*(1-t));
            int h = (int)(artwork.Height*(1-t) + owned.CardHeight*t);
            int w = h*210/274;
            var state = g.Save();
            g.TranslateTransform(x,y);
            g.RotateTransform(-11*UiMotion.Pulse(t));
            UiMotion.Glow(g,0,0,h,tint,.45f);
            var r = new Rectangle(-w/2,-h/2,w,h);
            Royal.Arc(g,r,purchase.Item,purchase.Name,source,rarity:purchase.Rarity);
            UiMotion.Shine(g,r,age/560f,Ink,100);
            g.Restore(state);
        }
        UiMotion.Sparks(g,to.X,to.Y,owned.CardHeight*2/3,(age-625)/455f,Mint,19);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible)
        {
            paidAt = -1;
            scene?.ResetMotion();
        }
    }

    public void SetIcons(bool enabled)
    {
        icons = heart.Visible = enabled;
        PlaceContents();
    }

    private void UpdateSelection()
    {
        var offer = stock[selected];
        pin.Enabled = Reserved == offer || !run.Has(offer.Item) && stock.Count(o => !run.Has(o.Item)) > 1 && run.CanRefreshShop;
        pin.Text = Lang.Get(Reserved == offer ? "Снять закрепление" : "Закрепить до обновления");
        pin.BattleFace = Reserved == offer ? RGB(0x24735e) : RGB(0x263e79);
        refresh.Enabled = run.CanRefreshShop && stock.Any(o => o != Reserved && !run.Has(o.Item));
        refresh.Text = run.RefreshPrice == 0 ? Lang.Get("Обновить бесплатно") : Lang.Format("Обновить · {0}", run.RefreshPrice);
        refresh.AccessibleName = run.RefreshPrice == 0 ? refresh.Text : Lang.Format("Обновить лавку за {0} монеты", run.RefreshPrice);
        var chances = shop.RarityOdds(run.Purchased | (Reserved?.Item ?? ShopItem.None));
        string odds = string.Join("\n", chances.Select((chance, i) => ShopCatalog.RarityName((ShopRarity)i) + " · " +
            (chance * 100).ToString("0.#", Lang.Culture) + "%"));
        refresh.AccessibleDescription = Lang.Get("Обновляет непроданные карточки. Купленные усиления сохраняются.") +
            (chances.Any(c => c > 0) ? "\n" + Lang.Get("Шансы выпадения") + "\n" + odds : "");
        string summary = string.Join("    ", chances.Select((c,i) => c>0 ? ShopCatalog.RarityName((ShopRarity)i)+" "+(c*100).ToString("0.#",Lang.Culture)+"%" : "").Where(s=>s.Length>0));
        oddsHeading.Text = summary.Length == 0 ? Lang.Get("Раунд") + " " + run.Round : Lang.Get("Шансы выпадения") + "     " + summary;
        tips.SetToolTip(oddsHeading, odds);
        tips.SetToolTip(refresh, refresh.AccessibleDescription);
        effect.Text = offer.Effect;
        tradeoff.Text = offer.CostText ?? "";
        offerText.Fit();
        buy.Enabled = run.CanBuy(offer);
        singleRecruit = null;
        if (buy.Enabled && offer.Item == ShopItem.Recruit)
        {
            var options = run.ShopChoices(offer).Take(2).ToArray();
            if (options.Length == 1) singleRecruit = options[0].Value;
        }
        bool choose = offer.RequiresChoice && !singleRecruit.HasValue;
        buy.Text = run.Has(offer.Item) ? Lang.Get("Куплено") : !buy.Enabled && offer.Item == ShopItem.Rest && run.Lives == run.MaxHealth &&
                (!offer.Tiered || (int)offer.Rarity < 3) ? Lang.Get("Жизни полны")
            : !run.CanAfford(offer.Price) ? Lang.Get("Не хватает монет")
            : run.DraftRoute && !buy.Enabled && (offer.Item == ShopItem.Recruit || offer.Item == ShopItem.Reinforce) &&
                run.Shop.Choices(offer).Any() ? Lang.Get("Не хватает лимита")
            : !buy.Enabled && offer.Item == ShopItem.Recruit ? Lang.Get("Отряд укомплектован")
            : !buy.Enabled ? Lang.Get("Недоступно") : choose
                ? Lang.Get("Выбрать фигуру") : run.DeveloperMode ? Lang.Get("Бесплатно") : Lang.Format("Купить за {0}", offer.Price);
        var target = choose && buy.Enabled ? offer : null;
        if (picker?.Offer != target)
        {
            if (picker != null) { Controls.Remove(picker); picker.Dispose(); }
            picker = null;
            if (target != null)
            {
                picker = new ArmyPicker(offer, run);
                picker.Changed += delegate
                {
                    if (picker.Forge) BindArmy();
                    UpdatePurchase();
                };
                Controls.Add(picker);
            }
        }
        BindArmy();
        if (picker != null) UpdatePurchase();
        for (int i = 0; i < stock.Length; i++)
        {
            var item = stock[i];
            var card = products[i];
            card.ArcRank = i;
            card.PieceIcon = (int)item.Icon;
            card.Text = run.Has(item.Item) ? Lang.Get("Куплено") :
                run.DeveloperMode ? Lang.Get("Бесплатно") : Lang.CoinAmount(item.Price);
            card.AccessibleName = item.Name + " · " + ShopCatalog.RarityName(item.Rarity) + " · " + card.Text;
            card.SetShopCard(item, i == selected, run.CanBuy(item), item == Reserved);
            tips.SetToolTip(card, card.AccessibleName + "\n" + item.Effect +
                (!run.CanAfford(item.Price) ? "\n" + Lang.Get("Не хватает монет") : ""));
        }
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        PlaceContents();
    }


    private void PlaceContents()
    {
        if (Width < 300 || Height < 300) return;
        unit = Math.Clamp(Height / 52, 12, 32);
        pad = unit + 2;
        int gap = Math.Max(9,unit*4/5), edge = gap;
        int split = Height * 48 / 100, right = Width * 75 / 100;
        merchant = Rectangle.FromLTRB(edge,edge,Width*26/100,split-gap);
        display = Rectangle.FromLTRB(merchant.Right+gap,edge,right-gap,split-gap);
        shelf = Rectangle.FromLTRB(edge,split,right-gap,Height-edge);
        actions = Rectangle.FromLTRB(right,edge,Width-edge,Height-edge);
        int heading = merchant.Height/7;
        int sw = merchant.Width-2*pad;
        int sh = Math.Min(merchant.Height*2/3,sw*76/116);
        scene.SetBounds(merchant.Left+pad,edge+heading,sw,sh);
        merchantWords.SetBounds(scene.Left,scene.Bottom+2,sw,merchant.Bottom-scene.Bottom-gap);
        merchantWords.Font = Height >= 850 ? large : Width < 1050 ? small : body;
        Tutorial.Bounds = Rectangle.Inflate(merchant,-pad,-pad);
        int bar = Math.Max(32, Height/17);
        int inner = actions.Width - 2*gap, half = (inner-gap)/2;
        int side = Math.Min(bar-6,half/3);
        Counters[0].SetBounds(right+gap,edge+gap,half,bar);
        Counters[1].SetBounds(actions.Right-gap-half,edge+gap,half,bar);
        heart.SetBounds((half-side)/2,(bar-side)/2,side,side);
        health.Visible = !icons;
        health.Bounds = Counters[1].ClientRectangle;
        tips.SetToolTip(heart,health.AccessibleName);
        wallet.Pixels=unit+3;
        int inset = icons ? side+gap/2 : 0;
        wallet.SetBounds(inset,0,half-inset,bar);
        army = Rectangle.FromLTRB(right+gap,Counters[0].Bottom+gap,actions.Right-gap,Height*56/100);
        int bh = Math.Max(31,Height/19);
        int by = display.Bottom - gap - bh;
        int bw = (display.Width-2*pad-gap)/2;
        buy.SetBounds(display.Left+pad,by,bw,bh);
        pin.SetBounds(buy.Right+gap,by,bw,bh);
        details.Bounds = Rectangle.FromLTRB(display.Left+pad,display.Top+pad,display.Right-pad,by-gap/2);
        PlacePicker();
        int count = stock?.Length ?? products.Length;
        int span = Math.Min(shelf.Width-gap, count*shelf.Height*9/20);
        int start = shelf.Left+(shelf.Width-span)/2;
        int shelfTop = shelf.Top+gap+bh;
        refresh.SetBounds(shelf.Right-pad-shelf.Width/5,shelf.Top+gap,shelf.Width/5,bh);
        int tab = (refresh.Left - shelf.Left - pad - gap*3)/3;
        gambits.SetBounds(shelf.Left+pad+tab+gap,refresh.Top,tab,bh);
        dice.SetBounds(gambits.Right+gap,refresh.Top,tab,bh);
        oddsHeading.SetBounds(shelf.Left+gap,shelf.Bottom-gap-bar,shelf.Width-2*gap,bar);
        oddsHeading.Pixels = Math.Max(9,unit*3/4);
        for (int i=0;i<count;i++)
            products[i].SetBounds(start+i*span/count,shelfTop,(i+1)*span/count-i*span/count,oddsHeading.Top-shelfTop);
        leave.SetBounds(right+gap,actions.Bottom-gap-bar,inner,bar);
        owned.SetBounds(right+gap,army.Bottom+bar,inner,leave.Top-army.Bottom-bar-gap);
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        if (stock == null || unit == 0) return;
        var g = e.Graphics;
        bool pattern = DialogArt.HasGraphic(this, GraphicEffects.Background);
        var offer = stock[selected];
        Color accent = ShopCardArt.Accent(offer.Rarity);
        Frame(g, merchant, 0xd29768, unit, pattern);
        Frame(g, display, accent.ToArgb(), unit, pattern);
        Frame(g, shelf, 0x9660c0, unit, pattern);
        Frame(g, actions, 0xeec73f, unit, pattern);
        if (!Tutorial.Visible)
        {
            Title(g, Lang.Get(run.BossShop ? "Лавка перед боссом" : "Торговая лавка"),
                new(merchant.X + pad, merchant.Y, merchant.Width - 2*pad, merchant.Height / 7), unit * 3 / 2, Gold);
            Box(g, Rectangle.Inflate(merchantWords.Bounds, 3, 0), Night, 4, RGB(0x664a90));
        }
        var d = details.Bounds;
        Title(g, ShopCatalog.RarityName(offer.Rarity) + " · " + ShopCatalog.CategoryName(offer.Category),
            new(d.X, d.Y, d.Width, d.Height/12), unit, accent, -1);
        Title(g, offer.Name, new(d.X, d.Y + d.Height/12, d.Width, d.Height/7), unit * 2, Ink, -1);
        Title(g,Lang.Get(run.DraftRoute ? "Арканы" : "Витрина арканов"),
            new(shelf.X+pad,refresh.Top,run.DraftRoute ? gambits.Width : shelf.Width/2,refresh.Height),unit+2,Gold);
        if (run.DraftRoute) Box(g,new(shelf.X+pad,refresh.Bottom-3,gambits.Width,2),Gold);
        Title(g,Lang.Get("Ваши арканы"),new(army.X,army.Bottom,army.Width,owned.Top-army.Bottom),unit,Ink,-1);
        PaintArmy(g);
    }

    private void UpdatePurchase()
    {
        buy.Enabled = Choice.HasValue;
        buy.Text = !buy.Enabled ? Lang.Get("Выберите фигуру") : run.DeveloperMode ? Lang.Get("Бесплатно") :
            Lang.Format("Купить за {0}", picker.Selection.Price);
    }

    private void PlacePicker()
    {
        int heading = army.Height / 9;
        bool grid = picker != null && !picker.Forge;
        int footer = picker?.Forge == true ? Math.Max(32,details.Height/7) : 0;
        if (picker != null)
            picker.Bounds = grid ? Rectangle.FromLTRB(army.Left,army.Top+heading,army.Right,army.Bottom) :
                new Rectangle(details.Left,details.Bottom-footer,details.Width,footer);
        int textTop = details.Height * 26 / 100;
        effect.Font = tradeoff.Font = Height >= 970 ? wide : Width < 1040 ? body : large;
        offerText.SetBounds(0,textTop,details.Width,Math.Max(1,details.Height-textTop-footer));
        offerText.Fit();
        int columns = rows.Count * 28 > army.Height - heading ? 2 : 1;
        int n = (rows.Count + columns - 1)/columns;
        int step = (army.Height-heading)/Math.Max(5,n);
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].Visible = !grid;
            rows[i].SetBounds(army.Left + i/n * army.Width/columns, army.Top+heading+i%n*step+2,
                army.Width/columns-2, step-3);
        }
    }

    private void PaintArmy(Graphics g)
    {
        Title(g, run.DraftRoute ? Lang.Get("Ваша армия") + " · " + Lang.Format("Лимит {0}/{1}",run.DeploymentCost,run.ArmyLimit) :
            Lang.Get("Ваша армия") + "  " + armyCount,
            new(army.X, army.Y, army.Width, army.Height/9), unit + 1, Ink, -1);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) { tips.Dispose(); small.Dispose(); body.Dispose(); large.Dispose(); wide.Dispose(); }
    }
}
