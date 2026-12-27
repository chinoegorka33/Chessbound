using System;
using System.Diagnostics;
using System.Drawing;

namespace ClassicChess
{
    internal sealed class RunMoveBudget : Control
    {
        private readonly Stopwatch clock = new Stopwatch();
        private readonly Timer timer = new Timer { Interval = 16 };
        private Game game;
        private int remaining, limit, expected;
        private double shown, start, target, shine;
        private bool motion = true;

        internal RunMoveBudget()
        {
            BackColor = Color.Transparent;
            AccessibleName = Lang.Get("Лимит ходов");
            timer.Tick += delegate
            {
                double time = Math.Min(1, clock.Elapsed.TotalMilliseconds / 230);
                shown = start + (target - start) * (1 - Math.Pow(1 - time, 3));
                double phase = Math.Min(1,clock.Elapsed.TotalMilliseconds / 420);
                shine = Math.Sin(Math.PI * phase);
                if (phase == 1) timer.Stop();
                Invalidate();
            };
        }

        public void SetMotion(bool enabled)
        {
            motion = enabled;
            if (!motion) Settle();
        }

        public void UpdateRun(RogueRun run)
        {
            if (game == run.Game && remaining == run.Remaining && limit == run.MoveLimit && expected == run.ExpectedMoves) return;
            bool sameRound = game == run.Game;
            game = run.Game;
            remaining = run.Remaining;
            limit = run.MoveLimit;
            expected = run.ExpectedMoves;
            AccessibleDescription = Lang.Get("Осталось") + " " + remaining + " / " + limit +
                " · " + Lang.Format("Цель: {0} ходов", expected);
            double fill = limit > 0 ? Math.Min(1, remaining / (double)limit) : 0;
            if (sameRound && target == fill) { Invalidate(); return; }
            start = shown;
            target = fill;
            if (sameRound && Visible && motion && SystemInformation.IsMenuAnimationEnabled)
            {
                clock.Restart();
                timer.Start();
            }
            else Settle();
        }

        private void Settle()
        {
            timer.Stop();
            shine = 0;
            shown = target;
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible && timer != null) Settle();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 40 || Height < 8) return;
            var accent = target <= .25 ? DialogArt.Rose : target <= .50 ? BattleArt.Gold : BattleArt.Mint;
            int size = Math.Max(9,Height*37/100);
            BattleArt.Title(e.Graphics,Lang.Get("Ходы"),new Rectangle(0,0,Width/3,Height*3/5),size,accent,-1);
            BattleArt.Title(e.Graphics,remaining + " / " + limit,new Rectangle(Width/3,0,Width*2/3,Height*3/5),size,accent,1);
            var rail = new Rectangle(0,Height*4/5,Width,Height-Height*4/5);
            BattleArt.Box(e.Graphics,rail,BattleArt.Night);
            rail.Width = (int)Math.Round(Width * shown);
            BattleArt.Box(e.Graphics,rail,accent);
            if (shine > .01 && rail.Width > 0)
            {
                // A short glint follows the new boundary. Refunds get a wider mint highlight.
                bool gain = target > start;
                int width = Math.Min(rail.Width, Math.Max(2, Height * (gain ? 2 : 1) / 3));
                var edge = new Rectangle(rail.Right-width,rail.Top,width,rail.Height);
                BattleArt.Box(e.Graphics,edge,Color.FromArgb((int)(210*shine),gain ? BattleArt.Mint : BattleArt.Ink));
                BattleArt.Box(e.Graphics,new Rectangle(rail.Right-2,rail.Top,2,rail.Height),
                    Color.FromArgb((int)(255*shine),BattleArt.Ink));
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) timer.Dispose();
        }
    }

}
