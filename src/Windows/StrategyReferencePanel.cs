using System;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;
namespace ClassicChess
{
    internal sealed class StrategyReferencePanel : Panel
    {
        private readonly RogueStrategy[] entries = RogueStrategy.Catalog.OrderBy(card => card.Rarity).ThenBy(card => card.Name).ToArray();
        private readonly ListBox index;
        private readonly ComboBox rarity;
        private RogueStrategy[] shown;
        private readonly Rectangle detailBounds;
        private StrategyCard detail;

        public StrategyReferencePanel(Rectangle area)
        {
            Bounds = area;
            int width = area.Width * 34 / 100;
            int gap = Math.Max(8, Height / 36), h = Math.Clamp(Height / 11, 30, 48);
            var frame = new DialogArtPanel(new(0, 0, width, area.Height), Gold) { RoyalFrame = true };
            index = new ListBox
            {
                Bounds = new Rectangle(gap, 2 * gap + h, width - 2 * gap, Height - 3 * gap - h),
                BackColor = Royal.Panel,
                ForeColor = Ink,
                ItemHeight = Math.Clamp(Height / 13, 25, 44),
                AccessibleName = Lang.Get("Все стратегии забега")
            };
            rarity = new ComboBox
            {
                Bounds = new Rectangle(gap, gap, width - gap * 2, h),
                AccessibleName = Lang.Get("Редкость стратегии")
            };
            RoyalDialog.StyleCombo(rarity);
            index.MouseMove += delegate { index.Invalidate(); };
            index.MouseLeave += delegate { index.Invalidate(); };
            rarity.Items.Add(Lang.Get("Все редкости"));
            foreach (ShopRarity tier in Enum.GetValues(typeof(ShopRarity))) rarity.Items.Add(ShopCatalog.RarityName(tier));
            index.DrawItem += DrawEntry;
            index.SelectedIndexChanged += delegate { SelectEntry(); };
            detailBounds = new Rectangle(width + gap, 0, area.Width - width - gap, area.Height);
            frame.Controls.AddRange(new Control[] { rarity, index });
            Controls.Add(frame);
            rarity.SelectedIndexChanged += delegate { FilterEntries(); };
            rarity.SelectedIndex = 0;
        }

        private void FilterEntries()
        {
            shown = entries.Where(card => rarity.SelectedIndex == 0 || (int)card.Rarity + 1 == rarity.SelectedIndex).ToArray();
            index.Items.Clear();
            foreach (var card in shown) index.Items.Add(card.Name);
            if (shown.Length != 0) index.SelectedIndex = 0;
        }

        private void SelectEntry()
        {
            if (detail != null) { Controls.Remove(detail); detail.Dispose(); }
            detail = null;
            if (index.SelectedIndex < 0) return;
            detail = new StrategyCard(shown[index.SelectedIndex], detailBounds, null, reference: true);
            Controls.Add(detail);
        }

        private void DrawEntry(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var card = shown[e.Index];
            bool active = (e.State & DrawItemState.Selected) != 0;
            var r = RoyalDialog.ListRow(index, e);
            if (DialogArt.HasGraphic(this, GraphicEffects.Icons))
            {
                int s = Math.Max(14, r.Height / 2);
                RoyalDialog.Glyph(e.Graphics, StrategyCard.Emblem(card), new(r.X, r.Y, s, r.Height), ShopCardArt.Accent(card.Rarity));
                r = Rectangle.FromLTRB(r.X + s + 9, r.Y, r.Right, r.Bottom);
            }
            Title(e.Graphics, card.Name, r, Math.Clamp(r.Height * 36 / 100, 11, 17), active ? Mint : Ink, -1);
        }
    }
}
