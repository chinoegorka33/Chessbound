using System;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed class ArmyReels : RoyalDialog
{
    private readonly RogueRun run;
    private ArmyDraft draft => run.Draft;
    private readonly PixelButton reroll;
    private readonly PixelButton ready;
    private readonly Timer timer = new() { Interval = 16 };
    private readonly Stopwatch clock = new();
    private readonly bool motion;
    private string roster => string.Join("   ·   ", draft.Pieces.Select(k => RogueRun.PieceName(k) + " " + ArmyDraft.Price(k)));
    private int locked;
    private int elapsed;
    private static int StopTime(int index) => 1050 + index * 340;
    private int rivalLocks;
    private int Count => run.RolledChallenges.Length;
    private bool Finished => locked==4 && rivalLocks==Count;
    private static int RivalStop(int index) => 2240+index*360;
    private int Settle => Count==0 ? StopTime(3) : RivalStop(Count-1);

    public ArmyReels(RogueRun run, Size size, bool motion, Func<bool> save) : base("Сбор отряда", size, UiGlyph.Crown)
    {
        this.run = run;
        this.motion = motion;
        ready = new PixelButton(Lang.Get("Пропустить"), Gold)
        {
            BattleFace = Gold, Bounds = new(Width / 3, Height - Pad - ActionHeight, Width / 3, ActionHeight)
        };
        ready.Click += (_, _) =>
        {
            if (Finished) DialogResult = DialogResult.OK;
            else Reveal();
        };
        reroll = new PixelButton("", Royal.Selected)
        {
            BattleFace = Royal.Selected, Visible = false,
            Bounds = new(Width / 8, ready.Top, Width * 3 / 8 - Gap, ActionHeight)
        };
        if (run.RollsLeft > 0) ready.Left = Width / 2 + Gap;
        reroll.Click += (_, _) =>
        {
            if (run.RollsLeft <= 0 || !Finished) return;
            if (!run.RerollDraft(save))
            {
                reroll.Text = Lang.Get("Не удалось сохранить");
                GameAudio.Play(AudioCue.Invalid);
                return;
            }
            locked = rivalLocks = elapsed = 0;
            AccessibleDescription = ready.Tip = "";
            reroll.Visible = false;
            ready.Text = Lang.Get("Пропустить");
            ready.Focus();
            if (!motion) Reveal();
            else { clock.Restart(); timer.Start(); Invalidate(); }
        };
        Controls.Add(reroll);
        Controls.Add(ready);
        AcceptButton = ready;
        timer.Tick += (_, _) => Step((int)clock.ElapsedMilliseconds);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ready.Focus();
        if (!motion) { Reveal(); return; }
        clock.Restart();
        timer.Start();
    }

    private void ShowRoster()
    {
        reroll.Visible = run.DraftRolls > 0;
        reroll.Enabled = run.RollsLeft > 0;
        reroll.Text = Lang.Format("Сменить отряд · {0}",run.RollsLeft);
        ready.Text = Lang.Get("В бой");
        AccessibleDescription = draft.Name + " · " + roster +
            string.Concat(run.RolledChallenges.Select(rule=>"\n"+rule.Name+" · "+rule.Description));
        ready.Tip=string.Join("\n",run.RolledChallenges.Select(rule=>rule.Name+" · "+rule.Description));
    }

    private void Reveal()
    {
        timer.Stop();
        elapsed = Settle + 500;
        locked = 4;
        rivalLocks = Count;
        ShowRoster();
        Invalidate();
    }

    internal void Step(int milliseconds)
    {
        elapsed = milliseconds;
        while (locked < 4 && elapsed >= StopTime(locked))
        {
            locked++;
            GameAudio.Play(Finished ? AudioCue.Reward : AudioCue.Move);
            if (Finished) ShowRoster();
        }
        while (rivalLocks<Count && elapsed>=RivalStop(rivalLocks))
        {
            rivalLocks++;
            GameAudio.Play(Finished ? AudioCue.Reward : AudioCue.Move);
            if(Finished) ShowRoster();
        }
        if (elapsed >= Settle + 440) timer.Stop();
        Invalidate();
    }

    private void DrawRivals(Graphics g,Rectangle header,Rectangle row)
    {
        int n=TextSize;
        var rose=Royal.Rose;
        var wine=RGB(0x482135);
        foreach(int x in new[]{1,73})
        {
            Box(g,Royal.Part(header,x,48,26,4),Royal.Border);
            Star(g,header.Left+header.Width*(x==1?27:73)/100,header.Top+header.Height/2,n/4,rose,true);
        }
        Title(g,Lang.Get("Рулетка соперника"),Royal.Part(header,29,0,42,100),n+1,rose);
        int width=Math.Min(row.Width/Count,row.Width*45/100);
        for(int i=0;i<Count;i++)
        {
            int stop=RivalStop(i);
            var r=new Rectangle(row.Left+(row.Width-width*Count)/2+width*i,row.Y,width,row.Height);
            r.Inflate(-Math.Max(3,Gap/3),-2);
            bool done=i<rivalLocks;
            int age=elapsed-stop;
            Box(g,r,done ? wine : Night,5,done?rose:Royal.Border,2);
            var slot=Royal.Part(r,3,11,23,78);
            Box(g,slot,Night,3,done?Gold:Royal.Border);
            var state=g.Save();
            g.SetClip(Rectangle.Inflate(slot,-2,-2));
            double progress=Math.Clamp((elapsed-680.0)/(stop-680),0,1);
            double distance=done ? 0 : (11+i*3)*Math.Pow(1-progress,1.9);
            int center=(int)Math.Round(distance);
            var pool=RunMutatorRule.Challenges;
            var rule=run.RolledChallenges[i];
            int index=Array.IndexOf(pool,rule);
            for(int j=center-1;j<=center+1;j++)
            {
                var art=Royal.Part(slot,11,10,78,80);
                art.Y+=(int)Math.Round((j-distance)*slot.Height);
                var next=pool[(index+j+pool.Length)%pool.Length];
                Glyph(g,MutatorArt.Glyph(next.Icon),art,done ? Gold : Muted);
            }
            g.Restore(state);
            if(done)
            {
                Title(g,rule.Name,Royal.Part(r,29,10,68,42),n+2,Gold);
                Title(g,rule.Caption,Royal.Part(r,29,52,68,36),n,Ink);
                using var edge=new SolidBrush(rose);
                PixelArt.Corners(g,r,edge,Math.Max(4,n/2));
                if(age is >=0 and <420)
                {
                    Box(g,Rectangle.Inflate(r,-2,-2),Color.FromArgb((420-age)/5,Gold),4);
                    Burst(g,Royal.Part(r,13,0,19,45),age/30);
                }
            }
            else
            {
                int dots=(elapsed/190+i)%4;
                Title(g,"?"+new string('.',dots),Royal.Part(r,30,10,65,56),n+6,Muted);
                var bar=Royal.Part(r,33,73,58,4);
                Box(g,bar,Royal.Border);
                Box(g,new(bar.X,bar.Y,(int)(bar.Width*progress),bar.Height),rose);
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int n = TextSize;
        var body = Rectangle.FromLTRB(Pad, Head + Gap, Width - Pad, ready.Top - Gap);
        Rectangle Part(int x, int y, int w, int h) => Royal.Part(body, x, y, w, h);
        Title(g, Lang.Get("Пешка 1   ·   Конь 2   ·   Слон 3   ·   Ладья 4"), Part(4,0,92,9), n + 1, Ink);
        bool rivals=Count>0;
        var frame = rivals ? Part(4,9,92,42) : Part(7,11,86,65);
        Royal.Frame(g, frame, n, RGB(0x301834));
        var track = Rectangle.Inflate(frame, -Gap * 2, -Gap);
        int row = track.Height * 40 / 100, cy = track.Top + track.Height / 2;
        for (int i = 0; i < 4; i++)
        {
            var reel = Royal.Part(track, 25 * i, 0, 25, 100);
            reel.Inflate(-Math.Max(3,Gap / 3), -3);
            int cx = reel.Left + reel.Width / 2;
            Box(g, reel, Night, 4, Royal.Border);
            bool stopped = i < locked;
            var cell = new Rectangle(reel.X + 3, cy - row / 2, reel.Width - 6, row);
            Box(g, cell, stopped ? Royal.Selected : Royal.Panel, 3, stopped ? Mint : Royal.Border);
            var state = g.Save();
            g.SetClip(Rectangle.Inflate(reel, -2, -2));
            double t = Math.Clamp(elapsed / (double)StopTime(i), 0, 1);
            double distance = (9 + i * 3) * Math.Pow(1 - t, 1.8);
            int center = (int)Math.Round(distance);
            for (int k = center - 2; k <= center + 2; k++)
            {
                int y = cy + (int)Math.Round((k - distance) * row);
                int count = (run.Upgrades & PermanentUpgrade.QueenDraft) != 0 ? 5 : 4;
                int kind = 1 + ((int)draft.Pieces[i] - 1 + 20 + k * (i % 2 == 0 ? 1 : -1)) % count;
                int side = Math.Min(row * 82 / 100, reel.Width * 7 / 10);
                PixelArt.DrawPiece(g, new(cx - side/2,y - side/2,side,side),kind);
            }
            Box(g,new(reel.Left,reel.Top,reel.Width,cell.Top-reel.Top),Color.FromArgb(166,Night));
            Box(g,new(reel.Left,cell.Bottom,reel.Width,reel.Bottom-cell.Bottom),Color.FromArgb(166,Night));
            g.Restore(state);
            if (!stopped) continue;
            using var brush = new SolidBrush(Gold);
            PixelArt.Corners(g,cell,brush,n);
            int age = elapsed - StopTime(i);
            if (age < 420) Burst(g,new(cell.Right-row/3,cell.Top-row/5,row/2,row/2),age/30);
        }
        foreach (int dir in new[] {-1,1})
        {
            int x = Width / 2 + dir * (track.Width / 2 + Gap);
            Star(g,x,cy,n,Gold,true);
            Star(g,x,cy,Math.Max(2,n/2),Royal.Panel,true);
            for (int j=0;j<4;j++)
                if(!rivals) Star(g,Width/2 + dir*(n*2+j*n*2),body.Y+body.Height*79/100, n/4, j < locked ? Mint : Royal.Border,true);
        }
        Title(g, locked == 4 ? draft.Name + "   ·   " + Lang.Format("Лимит {0}/{1}",draft.Cost,run.ArmyLimit) :
            Lang.Get("Собираем отряд…"), rivals ? Part(2,51,96,11) : Part(2,81,96,11), n+8, Gold);
        Title(g, locked == 4 ? roster : Lang.Get((run.Upgrades & PermanentUpgrade.QueenDraft) != 0 ? "Шанс получить ферзя · 15%" : "Король не занимает лимит. Ферзь не выпадает."), Part(1,rivals?62:92,98,8), n, Muted);
        if(rivals) DrawRivals(g,Part(0,70,100,8),Part(1,78,98,22));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}
