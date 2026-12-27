using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;

namespace ClassicChess
{
    internal sealed class ArmyPicker : Panel
    {
        internal readonly ShopOffer Offer;
        private readonly ShopChoice[] choices;
        private readonly Position position;
        private readonly PixelButton reset;
        private readonly RoyalLabel forgeStatus;
        internal ShopChoice Selection => selected;
        internal event Action Changed;
        private readonly List<FloatingPiece> figures = new List<FloatingPiece>();
        private readonly Dictionary<int, int> steps = new Dictionary<int, int>();
        private readonly Stopwatch time = new Stopwatch();
        private readonly bool stagedForge;
        private readonly int stepLimit;
        private ShopChoice selected;
        internal bool Forge => Offer.Item == ShopItem.Reinforce;

        internal ArmyPicker(ShopOffer offer, RogueRun run)
        {
            Offer = offer;
            choices = run.ShopChoices(offer).ToArray();
            position = offer.Item == ShopItem.Recruit ? null : run.Shop.Preview;
            stagedForge = offer.Tiered && offer.Item == ShopItem.Reinforce && offer.Rarity >= ShopRarity.Epic;
            stepLimit = offer.Rarity == ShopRarity.Legendary ? 3 : 2;
            BackColor = Color.Transparent;
            var units = position == null ? choices.Select(choice => new { Key = choice.Value, Piece = choice.Icon, Square = -1 }) :
                Enumerable.Range(0, position.SquareCount).Where(square => position[square] > 0 && (position[square] < (int)Kind.King || choices.Any(c => c.Square == square)))
                    .OrderBy(square => position[square]).ThenBy(square => square)
                    .Select(square => new { Key = square, Piece = (Kind)position[square], Square = square });
            var available = Forge ? [] : units.ToArray();
            for (int i = 0; i < available.Length; i++)
            {
                var unit = available[i];
                var figure = new FloatingPiece(unit.Key, unit.Piece, unit.Square, i, time, run.BoardSize);
                if (position != null) figure.Temper = run.Game.InitialPosition.Form(unit.Square);
                figure.Click += delegate { ChooseFigure(figure.Key); };
                figures.Add(figure);
                Controls.Add(figure);
            }

            forgeStatus = new RoyalLabel("",new Rectangle(322,376,224,40),BattleArt.Gold,12);
            reset = new PixelButton(Lang.Get("Сбросить"), Color.FromArgb(72, 58, 95), 10)
            {
                BattleFace = BattleArt.Purple,
                AccessibleName = Lang.Get("Сбросить шаги кузницы"), Visible = Forge
            };
            reset.Click += delegate
            {
                steps.Clear();
                selected = null;

                RefreshFigures();
            };
            Controls.AddRange(new Control[] { forgeStatus, reset });
            RefreshFigures();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (reset == null) return;
            int footer = Forge ? Height : Math.Max(30, Height / 6);
            int columns = figures.Count > 12 ? 5 : Width < Height && figures.Count <= 9 ? 3 : 4;
            int cols = Math.Clamp(figures.Count, 1, columns);
            int rows = Math.Max(1, (figures.Count + cols - 1) / cols);
            int w = Width / cols, h = Math.Min((Height - footer) / rows, w * 4 / 3);
            for (int i = 0; i < figures.Count; i++)
            {
                int count = Math.Min(cols, figures.Count - i / cols * cols);
                figures[i].SetBounds((Width - count*w)/2 + i%cols*w + 2, i/cols*h, w-4, h-4);
            }
            reset.SetBounds(Width*2/3, Height-footer, Width/3, footer);
            forgeStatus.Pixels = Math.Clamp(footer/3,11,20);
            forgeStatus.SetBounds(0, Forge ? 0 : rows*h, Forge ? Width*2/3 : Width, footer);
        }

        internal bool CanChoose(int sq) => stagedForge ? CanAddStep(sq) : ChoiceFor(sq) != null;

        internal bool Marked(int sq) => stagedForge ? steps.ContainsKey(sq) : selected?.Square == sq;

        internal void ChooseGroup(int[] squares)
        {
            var legal = squares.Where(CanChoose).ToArray();
            if (legal.Length != 0) ChooseFigure(legal[Random.Shared.Next(legal.Length)]);
        }

        private void ChooseFigure(int key)
        {
            if (stagedForge)
            {
                if (!CanAddStep(key)) return;
                steps[key] = StepsAt(key) + 1;
                selected = choices.FirstOrDefault(choice => ExtendsPlan(choice, key, StepsAt(key)) &&
                    RogueShop.ForgeStepCount(choice.Value) == steps.Values.Sum());
            }
            else selected = ChoiceFor(key);
            RefreshFigures();
        }

        internal string Result(int sq)
        {
            if (!Marked(sq)) return "";
            if (!stagedForge) return selected.Label;
            var kind = RogueShop.Improve(position[sq],StepsAt(sq));
            return Position.Name(sq,position.Size).ToUpperInvariant() + " -> " + RogueRun.PieceName(kind);
        }

        private int StepsAt(int square)
        {
            int value;
            return steps.TryGetValue(square, out value) ? value : 0;
        }

        private ShopChoice ChoiceFor(int key)
        { return choices.FirstOrDefault(choice => position == null ? choice.Value == key : choice.Square == key); }

        private bool CanAddStep(int square)
        { return choices.Any(choice => ExtendsPlan(choice, square, StepsAt(square) + 1)); }

        private bool ExtendsPlan(ShopChoice choice, int square, int count)
        {
            return RogueShop.ForgeStepsAt(choice.Value, square) >= count &&
                steps.All(step => RogueShop.ForgeStepsAt(choice.Value, step.Key) >= step.Value);
        }

        private void RefreshFigures()
        {
            foreach (var figure in figures)
            {
                bool highlighted = selected != null && (position == null ? selected.Value : selected.Square) == figure.Key;
                figure.Present(figure.Original, highlighted, 0, ChoiceFor(figure.Key) != null);
            }
            reset.Enabled = steps.Count > 0 || selected != null;
            forgeStatus.Text = stagedForge ? Lang.Format("Шаги кузницы: {0}/{1}", steps.Values.Sum(), stepLimit)
                : selected?.Label ?? Lang.Get(Forge ? "Нажмите на фигуру в армии" : "Выберите фигуру");
            Changed?.Invoke();
        }

        internal sealed class FloatingPiece : Button
        {
            private readonly int index;
            private readonly string coordinate;
            private readonly Stopwatch time;
            private Kind piece;
            internal Temper Temper;
            internal bool ShowTemper;
            private bool highlighted, hover;
            private int upgrades;
            public readonly int Key, Square;
            public readonly Kind Original;
            public bool Animated { get { return Enabled || highlighted; } }

            public FloatingPiece(int key, Kind original, int square, int index, Stopwatch time, int boardSize)
            {
                Key = key; Original = piece = original; Square = square;
                this.index = index; this.time = time;
                coordinate = square < 0 ? "" : Position.Name(square, boardSize);
                Cursor = Cursors.Hand;
            }

            public void Present(Kind value, bool selected, int count, bool enabled)
            {
                piece = value;
                highlighted = selected;
                upgrades = count;
                Enabled = enabled;
                AccessibleName = RogueRun.PieceName(piece) + (Square < 0 ? "" : " · " + coordinate);
                if (ShowTemper) AccessibleName += " · " + Lang.Get(Temper?.Name ?? Temper.Names[0]);
                Invalidate();
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                if (ShowTemper)
                {
                    Royal.TileBox(g,ClientRectangle,highlighted,hover || Focused && ShowFocusCues);
                    int label = Math.Clamp(Height/6, 12, 32);
                    int side = Math.Min(Width-8, Height-2*label-8);
                    int top = (Height - side - 2*label)/2;
                    if (time.IsRunning && (highlighted || hover || Focused && ShowFocusCues))
                    {
                        float phase = (float)(time.Elapsed.TotalSeconds*3.4+index*.8);
                        top += (int)Math.Round(Math.Min(3,side*.04)*Math.Sin(phase));
                        UiMotion.Glow(g,Width/2,top+side/2,side*2/3,Temper == null ? BattleArt.Mint : BattleArt.Gold,
                            .17f+.07f*MathF.Cos(phase));
                    }
                    ForgeWindow.DrawFigure(g,new((Width-side)/2,top,side,side), (int)piece, Temper);
                    BattleArt.Title(g,Square < 0 ? Lang.Get("Ферзь") : coordinate.ToUpperInvariant(),
                        new(4,top+side,Width-8,label),Math.Max(9,label*2/3),BattleArt.Ink);
                    BattleArt.Title(g,Lang.Get(Temper?.Name ?? Temper.Names[0]),
                        new(8,top+side+label,Width-16,label),Math.Max(9,label/2),Temper == null ? BattleArt.Muted : BattleArt.Gold);
                    return;
                }
                Royal.TileBox(g,ClientRectangle,highlighted,Enabled && (hover || Focused && ShowFocusCues));
                int offset = time.IsRunning ? (int)Math.Round(4 * Math.Sin(time.Elapsed.TotalSeconds * 3.2 + index * .85)) : 0;
                int caption = Math.Clamp(Height/4,18,40);
                var art = new Rectangle(4, 3 + offset, Width - 8, Height - caption - 3);
                using (var shade = new SolidBrush(Color.FromArgb(105, 22, 17, 33)))
                    g.FillEllipse(shade, Width / 4, Height - caption - 8, Width/2, 6);
                ForgeWindow.DrawFigure(g,art,(int)piece,Temper,highlighted ? RogueMark.Enhanced : RogueMark.None);
                if (!Enabled && !highlighted)
                    using (var veil = new SolidBrush(Color.FromArgb(105, DialogArt.Row))) g.FillRectangle(veil, ClientRectangle);
                string text = Square < 0 ? RogueRun.PieceName(piece) : coordinate;
                if (upgrades > 0) text += " +" + upgrades;
                BattleArt.Title(g,text,new Rectangle(4,Height-caption,Width-8,caption-4),caption*3/5,highlighted || Enabled ? BattleArt.Ink : BattleArt.Muted);
            }


        }

    }
}
