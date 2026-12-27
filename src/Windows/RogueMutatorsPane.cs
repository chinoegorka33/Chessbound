using System;
using System.Drawing;
using System.Linq;

namespace ClassicChess
{
    internal sealed class RogueMutatorsPane : UserControl
    {
        private readonly Font body;
        public RunMutator Selected { get; private set; }
        public event Action Changed;

        public RogueMutatorsPane(int width, int unit)
        {
            body = new Font("BoldPixels", Math.Clamp(Math.Min(unit, width/80), 15, 26), FontStyle.Regular, GraphicsUnit.Pixel);
            BackColor = BattleArt.Night;
            int column = (width - 16) / 2;
            int leftHeight = BuildColumn(true, 0, column);
            int rightHeight = BuildColumn(false, column + 16, column);
            Size = new Size(width, Math.Max(leftHeight, rightHeight) + 10);
        }

        private int BuildColumn(bool challenge, int left, int width)
        {
            Color accent = challenge ? DialogArt.Rose : DialogArt.Mint;
            var column = new DialogArtPanel(new Rectangle(left, 2, width, 100), accent){RoyalFrame=true};
            int heading = Math.Max(35,body.Height*2);
            var header = new RoyalLabel(Lang.Get(challenge ? "Осложнения" : "Помощь игроку"),
                new Rectangle(20, 6, width - 40, heading),accent,Math.Max(13,body.Height));
            column.Controls.Add(header);
            int top = header.Bottom + 5;
            foreach (var rule in RunMutatorRule.Catalog.Where(rule => rule.Challenge == challenge))
            {
                var check = AddRow(column, rule.Id, rule.Name, rule.Description, rule.Factor, rule.Icon, RuleColor(rule.Icon), ref top);
                if (rule.Id == RunMutator.Duck)
                {
                    var extra = RunMutatorRule.ExtraDuck;
                    var second = AddRow(column, extra.Id, extra.Name, extra.Description,
                        extra.Factor, extra.Icon, DialogArt.Gold, ref top);
                    second.Enabled = check.Checked;
                    check.CheckedChanged += delegate
                    {
                        second.Enabled = check.Checked;
                        if (!second.Enabled) second.Checked = false;
                    };
                }
            }
            column.Height = top + 8;
            Controls.Add(column);
            return column.Height;
        }

        private static Color RuleColor(MutatorIcon icon)
        {
            switch (icon)
            {
                case MutatorIcon.Eye: return Color.FromArgb(95, 217, 255);
                case MutatorIcon.Mask: return DialogArt.Lilac;
                case MutatorIcon.Stone: return Color.FromArgb(178, 201, 255);
                case MutatorIcon.Duck:
                case MutatorIcon.Coin: return DialogArt.Gold;
                case MutatorIcon.Clock: return Color.FromArgb(255, 164, 94);
                case MutatorIcon.Sword: return DialogArt.Rose;
                case MutatorIcon.Wall: return Color.FromArgb(158, 232, 118);
                case MutatorIcon.Heart: return Color.FromArgb(255, 137, 210);
                default: return DialogArt.Mint;
            }
        }

        private MutatorCheck AddRow(Control parent, RunMutator id, string name, string detail, decimal factor,
            MutatorIcon icon, Color accent, ref int top)
        {
            int width = parent.Width - 20;
            int textHeight = TextRenderer.MeasureText(detail, body, new Size(width - 69, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            var check = new MutatorCheck(name, detail, body, accent, icon, factor);
            check.Bounds = new Rectangle(10, top, width, Math.Max(58, textHeight + check.DetailTop + 7));
            check.CheckedChanged += delegate
            {
                if (check.Checked) Selected |= id;
                else
                {
                    Selected &= ~id;
                    if (id == RunMutator.Duck) Selected &= ~RunMutator.SecondDuck;
                }
                var changed = Changed;
                if (changed != null) changed();
            };
            parent.Controls.Add(check);
            top = check.Bottom + 5;
            return check;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) body.Dispose();
        }

        private sealed class MutatorCheck : CheckBox
        {
            private readonly Font body;
            private readonly string detail, factor;
            private readonly Color accent;
            private readonly MutatorIcon icon;
            private readonly Timer flash = new Timer { Interval = 24 };
            private int pulse;
            private bool hover;
            internal int DetailTop => Math.Max(34,body.Height+17);

            public MutatorCheck(string name, string detail, Font body, Color accent, MutatorIcon icon, decimal factor)
            {
                this.detail = detail;
                this.body = body;
                this.accent = accent;
                this.icon = icon;
                this.factor = "×" + factor.ToString("0.##", Lang.Culture);
                Text = name;
                AccessibleDescription = detail + " " + this.factor;
                Cursor = Cursors.Hand;
                flash.Tick += delegate
                {
                    pulse = Math.Max(0, pulse - 12);
                    Invalidate();
                    if (pulse == 0) flash.Stop();
                };
            }

            protected override void OnCheckedChanged(EventArgs e)
            {
                base.OnCheckedChanged(e);
                if (Checked && Visible && SystemInformation.IsMenuAnimationEnabled && DialogArt.HasGraphic(this, GraphicEffects.Transitions))
                { pulse = 54; flash.Start(); }
                Invalidate();
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Color ink = Checked ? BattleArt.Mint : Enabled ? accent : BattleArt.Muted;
                e.Graphics.Clear(Royal.Panel);
                Royal.TileBox(e.Graphics,ClientRectangle,Checked,Enabled && (hover || Focused && ShowFocusCues));
                using (var edge = new Pen(ink, 2))
                using (var glow = new SolidBrush(Color.FromArgb(pulse, ink)))
                {
                    var box = new Rectangle(12, 12, 18, 18);
                    e.Graphics.FillRectangle(glow, ClientRectangle);
                    e.Graphics.DrawRectangle(edge, box);
                    if (Checked) DialogArt.Glyph(e.Graphics, DialogArt.Check, new Point(box.X + 2, box.Y + 2), 2, ink);
                }
                int labelLeft = DialogArt.HasGraphic(this, GraphicEffects.Icons) ? 58 : 40;
                if (labelLeft == 58) DialogArt.Glyph(e.Graphics, MutatorArt.Glyph(icon), new Point(37, 14), 2, ink);
                int n = Math.Max(11,body.Height*4/5), right = Math.Max(58,5*n);
                int top = DetailTop;
                BattleArt.Title(e.Graphics, Text, new(labelLeft, 6, Width-labelLeft-right-16, top-9), n, ink, -1);
                BattleArt.Title(e.Graphics, factor, new(Width-right-12, 6, right, top-9), n, ink, 1);
                TextRenderer.DrawText(e.Graphics, detail, body, new Rectangle(labelLeft, top, Width-labelLeft-11, Height-top-4),
                    Enabled ? BattleArt.Ink : BattleArt.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing) flash.Dispose();
            }
        }
    }
}
