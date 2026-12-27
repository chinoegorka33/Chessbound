using System;
using System.Drawing;
using System.Linq;

namespace ClassicChess
{
    internal sealed class RogueSetupWindow : RoyalPage
    {
        protected override bool FullPage { get { return true; } }
        private readonly PixelButton[] difficulties = new PixelButton[RogueDifficulty.MaxLevel];
        private readonly PixelButton[] opponents = new PixelButton[(int)RogueAi.Grandmaster];
        private readonly Label total, factors, mutatorTotal;
        private readonly Font body;

        private readonly Panel preview, content, details;
        private readonly RunSideCard allies, enemies;
        private readonly SetupSlotPicker saves;
        private readonly bool developerMode;
        private readonly PermanentUpgrade upgrades;
        private readonly HeroPath hero;
        private readonly int heroLevel, forgeRanks;
        private bool expanded;
        private readonly RogueMutatorsPane mutatorPane;
        private readonly PixelButton mutatorTab;
        private readonly Control[] setupControls;
        private bool showingMutators;

        public int Difficulty { get; private set; }
        public RogueAi Opponent { get; private set; }
        public int SlotIndex { get { return saves.SelectedIndex; } }
        public RunMutator Mutators => Difficulty < RunMutatorRule.MinimumDifficulty
            ? RunMutator.None : mutatorPane.Selected;
        protected override bool DimOwner { get { return false; } }
        internal RogueSetupWindow(SaveSlot[] slots, int unlocked, Size screen, bool developerMode = false,
            PermanentUpgrade upgrades = 0, HeroPath hero = HeroPath.None, int heroLevel = 0, int forgeRanks = 0)
            : base(Lang.Get("Настройка забега"), screen,0)
        {
            this.developerMode = developerMode;
            this.upgrades = developerMode ? (PermanentUpgrade)Progression.UpgradeMask : upgrades;
            this.hero = hero;
            this.heroLevel = heroLevel;
            this.forgeRanks = forgeRanks;
            if (developerMode) unlocked = RogueDifficulty.MaxLevel;
            Difficulty = 1;
            Opponent = RogueAi.Beginner;
            body = new Font("BoldPixels",Math.Max(14,U*6/5),FontStyle.Regular,GraphicsUnit.Pixel);
            int gap=Area(0,0,16,16).Width;
            content=new Panel { BackColor=Color.Transparent,Bounds=Area(16,116,1888,814) };
            Controls.Add(content);
            int width=content.Width;
            preview=new DialogArtPanel(Area(16,116,752,948),DialogArt.Gold){RoyalFrame=true};
            preview.Paint+=DrawPreview;
            var bounds=preview.ClientRectangle;
            total=new RoyalLabel("",Royal.Part(bounds,62,36,35,11),BattleArt.Gold,U*3/2,1);
            factors=new RoyalLabel("",Royal.Part(bounds,4,43,59,5),BattleArt.Muted,Math.Max(9,U*7/10));
            details=new Panel{AutoScroll=true,BackColor=Color.Transparent,Bounds=Royal.Part(bounds,3,51,94,36)};
            details.KeyDown+=(_,e)=>{
                int step=e.KeyCode switch { Keys.Up=>-body.Height, Keys.Down=>body.Height,
                    Keys.PageUp=>-details.Height, Keys.PageDown=>details.Height, _=>0 };
                if(step==0)return;
                details.AutoScrollPosition=new(0,step-details.AutoScrollPosition.Y);
                e.Handled=true;
            };
            int sideWidth=(details.Width-10-gap)/2;
            allies=new RunSideCard(true,sideWidth,body);
            enemies=new RunSideCard(false,sideWidth,body);
            details.Controls.AddRange([allies,enemies]);
            var more=new PixelButton(Lang.Get("Бонусы профиля"),BattleArt.Purple) {
                Bounds=Royal.Part(bounds,4,89,92,8),BattleFace=BattleArt.Purple };
            more.Click+=delegate
            {
                expanded=!expanded;
                more.Text=Lang.Get(expanded?"Сводка":"Бонусы профиля");
                details.Bounds=Royal.Part(bounds,3,expanded?11:51,94,expanded?76:36);
                UpdateChoices();
            };
            preview.Controls.AddRange([total,factors,details,more]);
            Controls.Add(preview);
            preview.BringToFront();

            var settings=new DialogArtPanel(Area(768,0,536,814),DialogArt.Mint){RoyalFrame=true};
            content.Controls.Add(settings);
            settings.Paint+=(_,e)=>{
                Section(e.Graphics,Lang.Get("Сложность забега"),Royal.Part(settings.ClientRectangle,5,3,90,7));
                Section(e.Graphics,Lang.Get("Сложность ИИ"),Royal.Part(settings.ClientRectangle,5,64,90,7));
            };
            int requiredBoss = RogueDifficulty.RequiredBossForNext(unlocked);
            string locked = requiredBoss > 0 ? Lang.Format("Чтобы открыть «{0}», победи Чёрного маршала №{1} на сложности «{2}» в бою {3}.",
                RogueDifficulty.Name(unlocked + 1), requiredBoss, RogueDifficulty.Name(unlocked), RogueRun.FightForBoss(requiredBoss)) : "";
            for (int i = 0; i < difficulties.Length; i++)
            {
                int level = i + 1;
                string name = RogueDifficulty.Name(level);
                string bonus = "×" + RogueDifficulty.ScoreMultiplier(level).ToString("0.##", Lang.Culture);
                var button = new PixelButton(name + "  " + bonus, Positive)
                {
                    Bounds = Royal.Part(settings.ClientRectangle,5,12+i*10,90,9),
                    Enabled = level <= unlocked, AccessibleName = name,
                    Tip = string.Join("\n", new[] { name + "  " + bonus, MarketLine(level) }
                        .Concat(Restrictions(level)).Concat(level <= unlocked ? Array.Empty<string>() : [locked]))
                };
                button.Click += delegate
                {
                    Difficulty = level;
                    if (!developerMode) Opponent = RogueDifficulty.CapOpponent(Difficulty, Opponent);
                    UpdateChoices();
                };
                button.RoyalPaint=(g,r,hover)=>PaintDifficulty(g,r,level,button.Enabled,hover);
                difficulties[i] = button;
                settings.Controls.Add(button);
            }

            for (int i = 0; i < opponents.Length; i++)
            {
                var ai = (RogueAi)(i + 1);
                var button = new PixelButton(RogueDifficulty.AiTitle(ai), Positive)
                {
                    AccessibleName = RogueDifficulty.AiName(ai),
                    Bounds = Royal.Part(settings.ClientRectangle,5+(i%2)*46,72+(i/2)*9,44,8)
                };
                button.Click += delegate { Opponent = ai; UpdateChoices(); };
                button.RoyalPaint=(g,r,hover)=>PaintOpponent(g,r,ai,button.Enabled,hover);
                opponents[i] = button;
                settings.Controls.Add(button);
            }

            saves = new SetupSlotPicker(slots,Area(1320,0,568,814),body);
            content.Controls.Add(saves);
            setupControls = new Control[] { settings, saves, preview };
            mutatorPane = new RogueMutatorsPane(width - SystemInformation.VerticalScrollBarWidth,U) { Visible = false };
            mutatorPane.Changed += UpdateChoices;
            content.Controls.Add(mutatorPane);
            mutatorTab=new PixelButton(Lang.Get("Модификаторы"),BattleArt.Purple) {
                Bounds=Area(784,963,536,82),BattleFace=BattleArt.Purple };
            mutatorTab.Click+=delegate {SetMutatorPage(!showingMutators);};
            mutatorTotal=new RoyalLabel("",Area(16,956,752,100),BattleArt.Gold,U,0){Visible=false};
            Controls.AddRange([mutatorTab,mutatorTotal]);
            var start=new PixelButton(Lang.Get("Начать забег"),BattleArt.Gold) {
                Bounds=Area(1336,963,568,82),BattleFace=BattleArt.Gold,Enabled=saves.CanStart };
            Controls.Add(start);
            saves.SelectionChanged += delegate { start.Enabled = saves.CanStart; };
            start.Click += delegate { if (saves.CanStart) DialogResult = DialogResult.OK; };
            AcceptButton = start;
            UpdateChoices();
        }

        internal void ReturnFromDraft()
        {
            DialogResult=DialogResult.None;
            saves.ResetConsent();
            if(showingMutators) SetMutatorPage(false);
            UpdateChoices();
        }

        private void SetMutatorPage(bool enabled)
        {
            content.SuspendLayout();
            showingMutators = enabled;
            content.AutoScrollPosition = Point.Empty;
            foreach (var control in setupControls) control.Visible = !enabled;
            mutatorPane.Visible = enabled;
            mutatorTotal.Visible = enabled;
            mutatorTab.Text = Lang.Get(enabled ? "Назад к настройке" : "Модификаторы");
            mutatorTab.Face = enabled ? Positive : DialogArt.Inactive;
            content.AutoScroll = enabled;
            content.AutoScrollMinSize = enabled ? new Size(0, mutatorPane.Height + 8) : Size.Empty;
            content.ResumeLayout(true);
            content.Invalidate(true);
        }

        private void DrawPreview(object sender, PaintEventArgs e)
        {
            var g=e.Graphics;
            var b=preview.ClientRectangle;
            Section(g,Lang.Get(expanded?"Бонусы профиля":"Сводка забега"),Royal.Part(b,4,3,92,6));
            if(!expanded)
            {
                DrawConditions(g, Royal.Part(b,3,11,94,23));
                BattleArt.Title(g,Lang.Get("Итоговый множитель"),Royal.Part(b,4,36,57,7),U,BattleArt.Ink,-1);
                BattleArt.Box(g,new Rectangle(b.Width/2-1,b.Height*52/100,2,b.Height/3),Royal.Border);
            }
        }

        private static string MarketLine(int level) =>
            Lang.Format("Товары ×{0}", RogueDifficulty.PriceFactor(level));

        private string[] Restrictions(int level) => RunMutatorRule.DrawCount(level,mutatorPane?.Selected ?? 0) switch
        {
            0=>[],
            int n=>[Lang.Get(n==1?"1 случайное осложнение":n==2?"2 случайных осложнения":"3 случайных осложнения"),
                Lang.Get("Розыгрыш при сборе отряда")]
        };

        private void DrawConditions(Graphics g, Rectangle area)
        {
            var lines = Restrictions(Difficulty);
            Royal.Art(g, area, Royal.Road);
            var strip = Royal.Part(area,0,0,100,23);
            BattleArt.Box(g,strip,Color.FromArgb(224, BattleArt.Night));
            BattleArt.Title(g,MarketLine(Difficulty),Royal.Part(strip,3,0,43,100),U,BattleArt.Gold,-1);
            BattleArt.Title(g,Lang.Get(lines.Length == 0 ? "Без случайных модификаций" : "Рулетка соперника"),
                Royal.Part(strip,46,0,51,100), U*9/10,lines.Length == 0 ? BattleArt.Mint : Royal.Rose,1);
            if (lines.Length == 0) return;
            var panel=Royal.Part(area,0,23,100,77);
            BattleArt.Box(g,panel,Color.FromArgb(178, BattleArt.Night));
            int count=RunMutatorRule.DrawCount(Difficulty,Mutators);
            for(int i=0;i<count;i++)
            {
                var cell=Royal.Part(panel,50-count*6+i*12,6,10,40);
                BattleArt.Box(g,cell,BattleArt.RGB(0x492337),3,Royal.Rose,1);
                BattleArt.Title(g,"?",cell,U*5/4,BattleArt.Gold);
            }
            BattleArt.Title(g,lines[0],Royal.Part(panel,2,48,96,28),U,BattleArt.Ink);
            BattleArt.Title(g,lines[1],Royal.Part(panel,2,76,96,22),Math.Max(9,U*4/5),BattleArt.Muted);
        }

        private void PaintDifficulty(Graphics g,Rectangle b,int level,bool enabled,bool hover)
        {
            bool active=level==Difficulty;
            Royal.TileBox(g,b,active,hover,true);
            int n=Math.Max(10,U*9/10);
            PixelArt.DrawPiece(g,Royal.Part(b,2,12,12,76),level switch { 1=>1,2=>2,3=>4,4=>5,_=>6 },mark:level switch { 2=>RogueMark.Recruit,3=>RogueMark.Enemy,4=>RogueMark.Enhanced,5=>RogueMark.Boss,_=>RogueMark.None });
            Color color=active?BattleArt.Gold:enabled?BattleArt.Ink:BattleArt.RGB(0x9c819f);
            BattleArt.Title(g,RogueDifficulty.Name(level),Royal.Part(b,17,0,57,100),n,color,-1);
            BattleArt.Title(g,"×"+RogueDifficulty.ScoreMultiplier(level).ToString("0.##",Lang.Culture),Royal.Part(b,74,0,21,100),n,color,1);
        }

        private void PaintOpponent(Graphics g,Rectangle b,RogueAi ai,bool enabled,bool hover)
        {
            bool active=Opponent==ai;
            Royal.TileBox(g,b,active,hover);
            int n=Math.Max(9,U*3/4);
            Color color=active?BattleArt.Mint:enabled?BattleArt.Ink:BattleArt.RGB(0x9c819f);
            BattleArt.Title(g,RogueDifficulty.AiTitle(ai),Royal.Part(b,6,6,63,46),n,color,-1);
            BattleArt.Title(g,RogueDifficulty.AiElo(ai)+" Elo",Royal.Part(b,6,51,60,40),n-2,BattleArt.Muted,-1);
            BattleArt.Title(g,"×"+RogueDifficulty.AiMultiplier(ai).ToString("0.##",Lang.Culture),Royal.Part(b,69,0,26,100),n-1,color,1);
        }

        private void UpdateChoices()
        {
            Color inactive = DialogArt.Inactive;
            for (int i = 0; i < difficulties.Length; i++)
            {
                bool selected = i + 1 == Difficulty;
                difficulties[i].Face = selected ? Color.FromArgb(148, 79, 14) : inactive;
                difficulties[i].SelectionAccent = selected ? (Color?)DialogArt.Gold : null;
                difficulties[i].Invalidate();
            }
            for (int i = 0; i < opponents.Length; i++)
            {
                var ai = (RogueAi)(i + 1);
                opponents[i].Enabled = developerMode || RogueDifficulty.CapOpponent(Difficulty, ai) == ai;
                opponents[i].Tip = RogueDifficulty.AiTitle(ai) + " · " + RogueDifficulty.AiElo(ai) + " Elo · ×" +
                    RogueDifficulty.AiMultiplier(ai).ToString("0.##", Lang.Culture);
                if (!opponents[i].Enabled) opponents[i].Tip += "\n" +
                    Lang.Get("Рыцарь и капитан доступны со 2‑й сложности.\nВоевода и полководец доступны с 3‑й сложности.");
                opponents[i].Face = ai == Opponent ? Color.FromArgb(105, 57, 160) : inactive;
                opponents[i].SelectionAccent = ai == Opponent ? (Color?)DialogArt.Lilac : null;
                opponents[i].Invalidate();
            }
            string discount = RogueDifficulty.PriceFactor(Difficulty);
            var active = Mutators;
            bool betterShop = (active & RunMutator.BetterShop) != 0;
            string rarity = ShopCatalog.RarityName(developerMode ? ShopRarity.Legendary :
                (ShopRarity)Math.Min((int)ShopRarity.Legendary, Difficulty - 1 + (betterShop ? 1 : 0))).ToLower(Lang.Culture);
            string draft = Lang.Format("Король + 4 фигуры · лимит {0}",ArmyDraft.StartingLimit(upgrades));
            int black = RogueDifficulty.StartingArmySize(Difficulty, -1) - CountActive(active, RunMutator.EnemyThin);
            int lives = (active & RunMutator.OneLife) == 0 ? RogueRun.MaxLives : 1;
            var whiteInfo = expanded ? new[]
            {
                draft + " · " + Lang.Get("Жизни") + " " + lives,
                Lang.Format("Цена в магазине ×{0} · Редкость до: {1}", discount, rarity),
                PlayerBenefits(active)
            } : new[]
            {
                draft,
                Lang.Get("Жизни")+" · "+lives,
                Lang.Get("Цена")+" ×"+discount,
                Lang.Format("Редкость до: {0}",rarity),
                PlayerBenefits(active)
            };
            string enemyReserves = Difficulty == 1 ? Lang.Get("В боях с боссами чёрные получают подкрепление.") :
                Difficulty == 2 ? Lang.Get("После каждой комнаты босса в резерв чёрных добавляется пешка.") :
                    Lang.Get("После победы над боссом чёрные получают фигуру до конца забега.");
            details.AutoScrollPosition = Point.Empty;
            allies.SetDetails(string.Join("\n", whiteInfo.Where(line => line.Length != 0)), active);
            enemies.Location = new Point(details.Width-enemies.Width-9,0);
            enemies.SetDetails(string.Join("\n", new[] { Lang.Format(Difficulty>=3 ? "Базовый состав · {0} фигур" : "До {0} фигур в первом бою", black), RogueDifficulty.AiName(Opponent)+" Elo", enemyReserves,
                expanded && Difficulty>=3 ? string.Join("\n",Restrictions(Difficulty)) : "",
                !expanded ? "" :
                Lang.Format("За каждого побеждённого босса +1 закалка. Доступны: {0}.",
                    string.Join(", ", Enumerable.Range(1, Difficulty).Select(i => RogueRun.PieceName((Kind)i).ToLower(Lang.Culture)))),
                expanded && Difficulty >= 3 ? Lang.Get("В резерв могут попасть кони, слоны, ладьи и ферзи. На высоких сложностях сильные фигуры встречаются чаще.") : "",
                Difficulty == 5 ? Lang.Get("У чёрных два ферзя уже в первом бою.") : "" }.Where(line => line.Length != 0)), active);
            details.AutoScrollMinSize = new Size(0, Math.Max(allies.Bottom, enemies.Bottom));
            details.TabStop = details.AutoScrollMinSize.Height > details.Height;
            decimal mutatorFactor = RunMutatorRule.Multiplier(Mutators);
            total.Text = "×" + (RogueDifficulty.TotalMultiplier(Difficulty, Opponent) * mutatorFactor).ToString("0.####", Lang.Culture);
            total.AccessibleName = Lang.Get("Итоговый множитель") + " " + total.Text;
            factors.Text = Lang.Format("Забег ×{0:0.##} · ИИ ×{1:0.##}", RogueDifficulty.ScoreMultiplier(Difficulty),
                RogueDifficulty.AiMultiplier(Opponent));
            if (Mutators != RunMutator.None) factors.Text += " · " + Lang.Format("Правила ×{0:0.###}", mutatorFactor);
            mutatorTotal.Text = Lang.Get("Итоговый множитель") + " " + total.Text;
            mutatorTab.Enabled = Difficulty >= RunMutatorRule.MinimumDifficulty;
            if (!showingMutators)
                mutatorTab.Text = Lang.Get(mutatorTab.Enabled ? "Модификаторы" : "Модификаторы · со сложного");
            if (!showingMutators && mutatorTab.Width < 320)
                mutatorTab.Text = Lang.Get("Модификаторы");
            mutatorTab.AccessibleDescription = Lang.Get("Доступно со сложности «Сложный».");
            mutatorTab.Tip = mutatorTab.Enabled ? "" : mutatorTab.AccessibleDescription;
            total.Visible=factors.Visible=!expanded;
            preview.Invalidate();
        }

        private static int CountActive(RunMutator active, params RunMutator[] flags)
        { return flags.Count(flag => (active & flag) != 0); }

        private string PlayerBenefits(RunMutator active)
        {
            var lines = new System.Collections.Generic.List<string>();
            int coins = ((upgrades & PermanentUpgrade.Purse) != 0 ? 8 : 0) +
                ((active & RunMutator.StartingMoney) != 0 ? 15 : 0);
            lines.Add(expanded ? Lang.Format("Монеты на старте — {0}", coins) : Lang.Get("Монеты")+" · "+coins);
            int level = developerMode || (upgrades & PermanentUpgrade.Heroism) != 0 ? heroLevel : 0;
            if (level > 0 && hero != HeroPath.None)
                lines.Add(Heroism.Name(hero) + " " + level + (expanded || Width>=1200 ? " · " + Heroism.Ability(hero) : ""));
            if (Progression.StrategyCap(upgrades).HasValue) lines.Add(Lang.Get("Стратегии · 2, 16, 31"));
            if (expanded) lines.Add(Lang.Get("Совет на 5, 15, 25… Босс на 10, 20, 30…"));
            if(!expanded) return string.Join("\n",lines);
            foreach (var piece in ForgeTraining.Pieces)
            {
                int rank = ForgeTraining.Level(forgeRanks, piece);
                if (rank > 1 || (piece == Kind.Queen && rank > 0))
                    lines.Add(Lang.Get(piece == Kind.Bishop ? "Слон" : piece == Kind.Rook ? "Ладья" : "Ферзь") +
                        " " + rank + " · " + ForgeTraining.Describe(piece, rank));
            }
            // Display tiers of the same reward together. Encounter-specific effects remain separate.
            bool Has(PermanentUpgrade id) => (upgrades & id)==id;
            var merged=(PermanentUpgrade)0;
            void Combine(PermanentUpgrade a,PermanentUpgrade b,string text)
            {
                if(!Has(a|b))return;
                merged|=a|b;
                lines.Add("• "+Lang.Get(text));
            }
            Combine(PermanentUpgrade.Capture,PermanentUpgrade.CaptureMore,"+10 очков за каждое взятие.");
            Combine(PermanentUpgrade.Guard,PermanentUpgrade.GuardMore,"Штраф за потерю фигуры меньше на 10 очков.");
            Combine(PermanentUpgrade.Coin,PermanentUpgrade.CoinMore,"+3 монеты за победу.");
            if(Has(PermanentUpgrade.Move|PermanentUpgrade.BossTempo|PermanentUpgrade.SafeOpening))
            {
                merged|=PermanentUpgrade.Move|PermanentUpgrade.BossTempo|PermanentUpgrade.SafeOpening;
                lines.Add("• "+Lang.Get("+2 хода в каждом бою."));
            }
            foreach (var node in Progression.ActiveEffects(upgrades))
            {
                if ((merged & node.Id) != 0 || node.Id == PermanentUpgrade.Purse) continue;
                if (node.Id == PermanentUpgrade.Pawn && !developerMode && Difficulty < 3) continue;
                lines.Add("• " + node.Effect);
            }
            if ((upgrades & PermanentUpgrade.Forge) != 0)
                lines.Add(Progression.Unlocks.First(node => node.Id == PermanentUpgrade.Forge).Effect);
            var cap = Progression.StrategyCap(upgrades);
            if (cap.HasValue) lines.Add(Lang.Format("Стратегии до редкости «{0}»", ShopCatalog.RarityName(cap.Value)));
            if (Has(PermanentUpgrade.CommonStrategy))
                lines.Add(Progression.Unlocks.First(node => node.Id == PermanentUpgrade.CommonStrategy).Effect);
            return string.Join("\n", lines);
        }

        private sealed class RunSideCard : DialogArtPanel
        {
            private readonly Font body;
            
            private readonly bool player;
            private string detail = "";
            private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
            public RunSideCard(bool player, int width, Font body)
                : base(new Rectangle(0, 0, width, 105), player ? DialogArt.Mint : DialogArt.Rose)
            {
                this.player = player;
                detailTop = Math.Max(32,body.Height*2);
                Bare = true;
                this.body = body;
                BackColor=Color.Transparent;
                AccessibleName = Lang.Get(player ? "Твоя сторона" : "Сторона противника");
            }

            private readonly System.Collections.Generic.List<Label> rules = new System.Collections.Generic.List<Label>();
            private int detailHeight;
            private readonly int detailTop;

            private void AddLine(string text, Color color, ref int y)
            {
                var label = DialogArt.Label(text, body, color, new Rectangle(14, y, Width - 28, 1));
                label.Height = label.GetPreferredSize(new Size(label.Width, 0)).Height + 3;
                Controls.Add(label);
                rules.Add(label);
                y += label.Height;
            }

            public void SetDetails(string text, RunMutator active)
            {
                SuspendLayout();
                foreach (var label in rules) label.Dispose();
                rules.Clear();
                detail = text;
                detailHeight = TextRenderer.MeasureText(text, body, new Size(Width - 18, int.MaxValue), Wrap).Height + 3;
                int y = detailTop + detailHeight;
                var selected = RunMutatorRule.Catalog.Where(rule => rule.Challenge != player && (active & rule.Id) != 0);
                if (selected.Any())
                {
                    y += 8;
                    AddLine(Lang.Get(player ? "Помощь игроку" : "Осложнения").ToUpper(Lang.Culture),
                        player ? DialogArt.Mint : DialogArt.Rose, ref y);
                    foreach (var rule in selected)
                    {
                        y += 6;
                        string status = "×" + rule.Factor.ToString("0.##", Lang.Culture);
                        AddLine(rule.Name + "   " + status, DialogArt.Gold, ref y);
                        AddLine(rule.Description, ProgressArt.Ink, ref y);
                        if (rule.Id == RunMutator.Duck && RunMutatorRule.Ducks(active) == 2)
                        {
                            AddLine(Lang.Get("Вторая утка") + "   ×" + RunMutatorRule.SecondDuckFactor.ToString("0.##", Lang.Culture), DialogArt.Gold, ref y);
                            AddLine(Lang.Get("На доске две утки. За один ход можно переставить любую из них."), ProgressArt.Ink, ref y);
                        }
                    }
                }
                AccessibleDescription = string.Join("\n", new[] { detail }.Concat(rules.Select(label => label.Text)));
                Height = y;
                ResumeLayout();
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Color ink = player ? DialogArt.Mint : DialogArt.Rose;
                bool icons = DialogArt.HasGraphic(this, GraphicEffects.Icons);
                int side=icons ? Math.Min(detailTop-6,Width/5) : 0;
                if(icons) PixelArt.DrawPiece(e.Graphics,new Rectangle(5,(detailTop-side)/2,side,side),player?(int)Kind.Knight:-(int)Kind.King);
                BattleArt.Title(e.Graphics,Lang.Get(player?"Твоя сторона":"Противник"),
                    new Rectangle(12+side,0,Width-side-18,detailTop),Math.Max(10,detailTop/3),ink,-1);
                TextRenderer.DrawText(e.Graphics, detail, body, new Rectangle(9, detailTop, Width - 18, detailHeight),
                    Color.FromArgb(247, 232, 224), Wrap);
            }


        }
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { body.Dispose(); }
        }

    }
}
