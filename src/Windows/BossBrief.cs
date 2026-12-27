using System;
using System.Drawing;

namespace ClassicChess
{
    internal sealed class BossBrief : Panel
    {
        private readonly Label reward, rules;
        private readonly WrappedTextPanel text;
        private Font body = new Font("PT Sans", 14, FontStyle.Regular, GraphicsUnit.Pixel);
        private static int Inset(int width) => Math.Max(10,width/28);
        private static int TextTop(int width) => Math.Max(34,width/8);
        private static int BottomInset(int width) => Inset(width)+5;
        private bool icons = true, motion = true;
        private readonly Timer entrance = new Timer { Interval = 35 };
        private int pulse;

        public BossBrief()
        {
            BackColor = Color.Transparent;
            AccessibleName = Lang.Get("О боссе");
            reward = new Label { ForeColor = BattleArt.Gold, Font = body, BackColor = Color.Transparent };
            rules = new Label { ForeColor = BattleArt.Ink, Font = body, BackColor = Color.Transparent,
                Text = Lang.Get("Резерв: ладья.\nПотеря фигуры: ещё −25 очков.") };
            text = new WrappedTextPanel(reward, rules) { BackColor = Color.Transparent };
            Controls.Add(text);
            entrance.Tick += delegate
            {
                if (--pulse <= 0) entrance.Stop();
                Invalidate();
            };
        }

        public void ShowBoss(int number, bool testing,RogueRun run=null)
        {
            string message = testing ? Lang.Get("Тестовый бой") : Lang.Format("Шашки за победу: {0}", number);
            string detail=Lang.Get("Резерв: ладья.\nПотеря фигуры: ещё −25 очков.");
            AccessibleName=Lang.Get("О боссе");
            if(run?.Lord>0)
            {
                var boss=RogueRun.Boss(run.Lord);
                AccessibleName=boss.Name;
                detail=boss.Rule+"\n"+RogueRun.L("Цель: ","Goal: ")+boss.Goal;
                if(run.Lord is 4 or 12) detail+="\n"+RogueRun.L("До налога: ","Next tax in ")+(4-run.Played%4);
            }
            if (reward.Text == message && rules.Text==detail) return;
            rules.Text=detail;
            reward.Text = message;
            AccessibleDescription = message + ". " + rules.Text;
            text.Fit();
            if (Visible) AnimateEntrance();
        }

        private void ScaleBody(int width)
        {
            int size = Math.Clamp(width/17,14,24);
            if (body.Size == size) return;
            var old = body;
            body = new Font("PT Sans",size,FontStyle.Regular,GraphicsUnit.Pixel);
            reward.Font = rules.Font = body;
            old.Dispose();
        }

        public int MeasureHeight(int width)
        {
            ScaleBody(width);
            return TextTop(width) + text.MeasureContent(width - 2*Inset(width)) + BottomInset(width);
        }

        public void SetIcons(bool enabled)
        {
            icons = enabled;
            Invalidate();
        }

        public void SetMotion(bool enabled)
        {
            motion = enabled;
            if (!enabled) { entrance.Stop(); pulse = 0; Invalidate(); }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (entrance == null || IsDisposed) return;
            if (Visible) AnimateEntrance();
            else { entrance.Stop(); pulse = 0; }
        }

        private void AnimateEntrance()
        {
            if (!motion || !SystemInformation.IsMenuAnimationEnabled) return;
            pulse = 14;
            entrance.Start();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (text == null) return;
            ScaleBody(Width);
            int inset = Inset(Width), top = TextTop(Width);
            text.SetBounds(inset,top,Math.Max(1,Width-2*inset),Math.Max(1,Height-top-BottomInset(Width)));
            text.Fit();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width > 12 && Height > 12)
            {
                int inset = Inset(Width), top = TextTop(Width), unit = Math.Max(10,Width/23);
                var frame = Rectangle.FromLTRB(2,2,Width-3,Height-Math.Max(5,unit/2+1));
                BattleArt.Frame(e.Graphics,frame,0xc98e66,unit,false);
                int scale = Math.Max(1,Width/135), left = inset;
                if (icons)
                {
                    DialogArt.Glyph(e.Graphics,UiGlyph.Crown,new Point(inset,Math.Max(5,(top-7*scale)/2)),scale,BattleArt.Gold);
                    left += 8*scale+6;
                }
                BattleArt.Title(e.Graphics,AccessibleName,new Rectangle(left,4,Math.Max(1,Width-left-inset),top-10),Math.Max(12,Width/16),BattleArt.Gold,-1);
                BattleArt.Box(e.Graphics,new Rectangle(inset,top-5,Math.Max(1,Width-2*inset),1),BattleArt.RGB(0x87638e));
                if (pulse > 0) using (var glow = new SolidBrush(Color.FromArgb(pulse * 12, 255, 172, 124)))
                    PixelArt.Corners(e.Graphics,frame,glow);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { entrance.Dispose(); body.Dispose(); }
        }
    }
}
