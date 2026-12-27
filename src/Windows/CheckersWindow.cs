using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;
namespace ClassicChess
{
    internal sealed partial class CheckersWindow : RoyalDialog
    {
        private enum Page { Upgrades, Heroism, Forge }

        private static readonly UpgradeNode[] Map = Progression.Levels.SelectMany(level => level).ToArray();
        private static readonly PermanentUpgrade[] Sections = [PermanentUpgrade.None, PermanentUpgrade.Heroism, PermanentUpgrade.Forge];
        private readonly MotionLayer effects = new();
        private long activated = -1, focused = -1;
        private int purchased = -1;
        private readonly ProfileProgress progress;
        private readonly bool developerMode;
        private readonly AchievementToast toast;
        private readonly PixelButton[] nodes = new PixelButton[Map.Length];
        private readonly Panel graph, details, heroes, forge, training;
        private readonly RoyalCopy footer;
        private Page page;
        private int selected;
        private bool failed;

        public HeroPath DeveloperHero { get; private set; }

        public CheckersWindow(ProfileProgress progress, bool developerMode = false, HeroPath developerHero = HeroPath.None, Size? size = null)
            : base("Шашечная", size ?? ReadingSize(null, 1580, 922), DialogArt.Token)
        {
            this.progress = progress;
            this.developerMode = developerMode;
            DeveloperHero = developerHero == HeroPath.None ? HeroPath.Defense : developerHero;
            toast = new AchievementToast(this);
            SectionTabs();
            var area = Content;
            int width = (area.Width - Gap) * 67 / 100;
            graph = new Panel { Bounds = new(area.X, area.Y, width, area.Height) };
            BuildTree();
            details = new Panel { Bounds = Rectangle.FromLTRB(graph.Right + Gap, area.Y, area.Right, area.Bottom) };
            Purchase(details);
            heroes = new Panel { Bounds = area };
            BuildCourt();
            int forgeWidth = (area.Width - Gap) * 36 / 100;
            forge = new Panel { Bounds = new(area.X, area.Y, forgeWidth, area.Height) };
            training = new Panel { Bounds = Rectangle.FromLTRB(forge.Right + Gap, area.Y, area.Right, area.Bottom) };
            BuildTemperGuide();
            Controls.AddRange([graph, details, heroes, forge, training]);
            var close = new PixelButton(Lang.Get("Закрыть"), Purple)
            {
                Bounds = new(area.Right - area.Width / 5, area.Bottom + Gap, area.Width / 5, ActionHeight),
                DialogResult = DialogResult.OK,
                BattleFace = Purple
            };
            footer = new RoyalCopy("", TextSize - 3, Muted) { Bounds = new(Pad, close.Top, area.Width * 4 / 5 - Gap, ActionHeight) };
            Controls.AddRange([footer, close, effects]);
            effects.BringToFront();
            selected = Math.Max(0, Array.FindIndex(Map, n => !HasUpgrade(n.Id)));
            Shown += delegate
            {
                effects.SetAmbient(page == Page.Upgrades && HasDialogGraphic(GraphicEffects.Ambient));
                viewport.Reveal(nodes[selected], true);
            };
            RefreshPage();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            int w = Math.Min(Width / 3, 300);
            var purse = new Rectangle(CancelButton.Left - w - Gap, CancelButton.Top, w, CancelButton.Height);
            Box(e.Graphics, purse, Royal.Panel, 4, Royal.Border);
            Glyph(e.Graphics, DialogArt.Token, Royal.Part(purse, 4, 18, 16, 64), Gold);
            Title(e.Graphics, Lang.Get("Шашки  ") + (developerMode ? "∞" : progress.Checkers.ToString()),
                Royal.Part(purse, 22, 0, 72, 100), TextSize + 1, Gold);
        }


        private void SectionTabs()
        {
            string[] names = ["Улучшения", "Героизм", "Закалочная"];
            int step = (Width - Pad * 2 + Gap) / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                Page target = (Page)i;
                var id = Sections[i];
                var tab = new PixelButton(Lang.Get(names[i]), Royal.Tile)
                    { Bounds = new(Pad + step * i, Head + Gap, step - Gap, ActionHeight) };
                Bitmap chain = null;
                tab.Disposed += delegate { chain?.Dispose(); };
                tab.RoyalPaint = (g, r, over) =>
                {
                    if (!HasUpgrade(id))
                    {
                        if (over || tab.HoverAmount > 0 || tab.PressAmount > 0)
                            ChainTab.Draw(g, r, tab.Text, TextSize, over, tab.HoverAmount, tab.PressAmount);
                        else
                        {
                            if (chain == null)
                            {
                                chain = new Bitmap(r.Width, r.Height);
                                using (var layer = Graphics.FromImage(chain))
                                    ChainTab.Draw(layer, r, tab.Text, TextSize, false);
                                chain.Pixels.SetImmutable();
                            }
                            g.DrawImageUnscaled(chain, 0, 0);
                        }
                        return;
                    }
                    bool active = target == page;
                    Royal.TileBox(g, r, active, over);
                    if (active) Glyph(g, DialogArt.Check, Royal.Part(r, 4, 26, 12, 48), Mint);
                    Title(g, tab.Text, Royal.Part(r, 15, 0, 70, 100), TextSize, active ? Mint : Ink);
                    if (id == PermanentUpgrade.None || purchased < 0 || Map[purchased].Id != id) return;
                    UiMotion.Shine(g, r, effects.Age(activated)/620f, Gold, 105);
                    UiMotion.Sparks(g, r.Width/2, r.Height/2, r.Height/2, effects.Age(activated)/580f, Gold);
                };
                tab.MouseEnter += delegate { if (!HasUpgrade(id)) effects.Play(550); };
                tab.Click += delegate
                {
                    if (HasUpgrade(id)) ShowPage(target);
                    else
                    {
                        ShowPage(Page.Upgrades);
                        Inspect(Array.FindIndex(Map, n => n.Id == id));
                    }
                };
                Controls.Add(tab);
            }
        }

        // Map is in tier order, including all unbought prerequisites from legacy profiles.
        private int Prerequisite(UpgradeNode n) => HasUpgrade(n.Requires) ? -1 :
            Array.FindIndex(Map, p => (p.Id & n.Requires) != 0 && !progress.Has(p.Id));

        private Action refreshPurchases;
        private void Purchase(Panel panel)
        {
            var r = panel.ClientRectangle;
            var action = new PixelButton("", Gold)
            {
                BattleFace = Gold,
                Bounds = new(Gap, r.Bottom - ActionHeight - Gap, r.Width - 2 * Gap, ActionHeight)
            };
            var body = Rectangle.FromLTRB(Gap, Gap, r.Right - Gap, action.Top - 5);
            var effect = new RoyalCopy("", TextSize - 1, Ink, 0) { Bounds = Royal.Part(body, 3, 54, 94, 28) };
            var state = new RoyalCopy("", TextSize - 2, Muted, 0) { Bounds = Royal.Part(body, 0, 82, 100, 18) };
            refreshPurchases = () =>
            {
                var node = Map[selected];
                bool owned = HasUpgrade(node.Id);
                bool redirect = owned ? Sections.Contains(node.Id) : Prerequisite(node) >= 0;
                action.Enabled = redirect || !owned && progress.CanBuy(node);
                action.BattleFace = redirect ? Positive : Gold;
                action.Text = owned ? Lang.Get(redirect ? "Перейти в раздел" : "Куплено") :
                    redirect ? Lang.Get("К доступному узлу") : Lang.Format("Купить за {0}", node.Price);
                effect.Text = effect.Tip = node.Effect;
                state.Text = PurchaseState(node);
                state.ForeColor = failed ? Royal.Rose : owned ? Mint : Gold;
                action.AccessibleDescription = state.Text;
            };
            panel.Paint += (_, e) =>
            {
                var g = e.Graphics;
                Royal.Frame(g, r, TextSize, RGB(0x291832));
                var node = Map[selected];
                var accent = Accent(selected);
                string category = Progression.Unlocks.Contains(node) ? Lang.Get("Открытие") :
                    Lang.Get(node.Major ? "Большое улучшение" : "Малое улучшение");
                var tier = Lang.Format("Ярус {0} из {1}", tiers[selected] + 1, Progression.Levels.Length);
                Title(g, tier + "  ·  " + category, Royal.Part(body, 0, 0, 100, 9), TextSize - 2, accent);
                Title(g, node.Name, Royal.Part(body, 0, 9, 100, 12), TextSize + 4, Ink);
                var art = Royal.Part(body, 3, 21, 94, 32);
                var c = UiMotion.Center(art);
                int radius = art.Height * 36 / 100;
                int age = (int)effects.Age(focused);
                radius += (int)(UiMotion.Pulse(age / 340f) * radius * .1f);
                PreviewSeal(g, c, radius);
                if (purchased == selected)
                    UiMotion.Sparks(g, c.X, c.Y, radius * 2, effects.Age(activated)/700f, Gold, 24);
                int y = art.Bottom;
                Box(g, new(body.Width/10 + body.X, y, body.Width*4/5, 1), Royal.Border);
                Star(g, c.X, y, TextSize/3, accent, true);
            };
            action.Click += delegate
            {
                var node = Map[selected];
                if (HasUpgrade(node.Id))
                {
                    int section = Array.IndexOf(Sections, node.Id);
                    if (section > 0) ShowPage((Page)section);
                }
                else if (Prerequisite(node) >= 0) Inspect(Prerequisite(node));
                else BuyNode(node);
            };
            panel.Controls.AddRange([effect, state, action]);
        }
        private void ShowPage(Page target)
        {
            if (page == target) return;
            SuspendLayout();
            page = target;
            effects.SetAmbient(page == Page.Upgrades && HasDialogGraphic(GraphicEffects.Ambient));
            failed = false;
            if (page == Page.Heroism)
                selectedHero = developerMode ? DeveloperHero : progress.Hero == HeroPath.None ? selectedHero : progress.Hero;
            RefreshPage();
            ResumeLayout();
            GameAudio.Play(AudioCue.ForgeSelect);
        }

        private void BuyNode(UpgradeNode node)
        {
            bool bought;
            var achievement = progress.Buy(node, out bought, developerMode);
            failed = !bought;
            GameAudio.Play(bought ? AudioCue.Purchase : AudioCue.Invalid);
            if (bought)
            {
                purchased = selected;
                ClearTreeCache();
                activated = effects.Play(900);
            }
            if (achievement != null) toast.Push(achievement);
            RefreshPage();
        }

        private string PurchaseState(UpgradeNode node)
        {
            if (failed) return Lang.Get("Не удалось сохранить покупку.");
            if (HasUpgrade(node.Id)) return Lang.Get("Улучшение куплено");
            if (!progress.Has(node.Requires))
                return Lang.Format("Сначала купите «{0}».", Map[Prerequisite(node)].Name);
            if (progress.UnlockedDifficulty < node.MinimumDifficulty)
                return Lang.Format("Нужна сложность «{0}».", RogueDifficulty.Name(node.MinimumDifficulty)) +
                    (progress.Checkers < node.Price ? " " + Lang.Get("Не хватает шашек.") : "");
            return progress.Checkers < node.Price ? Lang.Get("Не хватает шашек.") : "";
        }

        private bool HasUpgrade(PermanentUpgrade id) { return developerMode || progress.Has(id); }
        private void RefreshPage()
        {
            graph.Visible = details.Visible = page == Page.Upgrades;
            heroes.Visible = page == Page.Heroism;
            forge.Visible = training.Visible = page == Page.Forge;
            footer.Text =
                Lang.Get(page == Page.Upgrades ? "Откройте весь ярус, чтобы перейти к следующему." : "Покупки действуют с начала нового забега.") + "\n" +
                Lang.Get("За победу над первым боссом дают 1 шашку, над вторым — 2, и так далее.");
            if (page == Page.Upgrades) refreshPurchases();
            else if (page == Page.Heroism) RefreshCourt();
            Invalidate(true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearTreeCache();
                toast.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
