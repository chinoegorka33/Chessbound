using System;
using System.Drawing;

namespace ClassicChess
{
    internal sealed class RoomStrip : Control
    {
        internal const int VisibleRooms = 8;
        internal int FirstRoom => round + (complete ? 1 : 0);
        private readonly Font font = PixelArt.Font(13);
        private int round = 1;
        private bool complete, bossFight, shopping, hasForge, forging, draft, currentCouncil;
        private bool BossAt(int room) => draft ? RogueRun.IsBossLevel(room) : room == 10 || room >= 19 && room % 10 == 9;
        private bool CouncilAt(int room) => draft && (room == round ? currentCouncil : RogueRun.IsCouncilLevel(room));
        private bool ForgeAt(int room) => !draft && hasForge && RogueRun.IsForgeRoom(room);
        private bool MarketAt(int room) => !draft && room % 5 == 0;
        private readonly Timer pulse = new Timer { Interval = 16 };
        private readonly ToolTip roomTip = new ToolTip();
        private int currentBattle = 1, hoveredRoom = -1;
        private long pulseStart = -1, hoverStart = -1;
        private int pulseFrame => pulseStart < 0 ? 18 : (int)Math.Min(18,(UiMotion.Now-pulseStart)/35);
        internal bool BattleLayout,Forks;
        private Rectangle Tile(int i)
        {
            int gap = Math.Max(4, Width/30), step = (Width + gap)/4;
            int row = Height * 34/100;
            return new Rectangle(1 + i%4*step, row + i/4*(Height-row+gap)/2,
                step-gap-2,(Height-row-gap)/2-2);
        }

        private void DrawRoute(Graphics g)
        {
            BattleArt.Title(g,Lang.Get("Ваш путь"),new Rectangle(0,0,Width,Height/3), Math.Max(10,Height/8),null,-1);
            for (int i=0; i<VisibleRooms; i++)
            {
                int room = FirstRoom+i;
                bool boss = room==round ? bossFight : BossAt(room);
                bool forge = room==round ? forging : ForgeAt(room);
                bool shop = MarketAt(room) && !forge && !boss;
                bool council = CouncilAt(room);
                bool fork=Forks && room%10 is 3 or 7;
                bool strategy = draft && Array.IndexOf(RogueStrategy.DraftMilestones,room) >= 0;
                var r = Tile(i);
                Color line = i==0 ? BattleArt.Gold : fork ? BattleArt.RGB(0xcea0ff) : council ? BattleArt.Mint : boss || forge ? BattleArt.RGB(0xff9371) : Royal.Border;
                BattleArt.Box(g,r,i==0 ? BattleArt.RGB(0x583929) : BattleArt.Night,Math.Max(3,r.Height/6),line,Math.Max(1,Height/60));
                if (i==0 && pulse.Enabled)
                {
                    BattleArt.Box(g,r,Color.FromArgb(Math.Max(0,86-pulseFrame*5),line),4);
                    UiMotion.Shine(g,r,pulseFrame/18f,BattleArt.Gold,92);
                }
                if (hoveredRoom==room)
                {
                    BattleArt.Box(g,r,Color.FromArgb(38,BattleArt.Gold),3,BattleArt.Gold);
                    if (motion && hoverStart>=0) UiMotion.Shine(g,r,(UiMotion.Now-hoverStart)/340f,BattleArt.Ink);
                }
                if (icons && (fork || shop || boss || forge || strategy || council) && r.Width>=33)
                {
                    var icon = fork ? DialogArt.Flag : council ? CouncilWindow.TableGlyph : boss ? UiGlyph.Crown : forge ? ForgeWindow.Anvil : strategy ? DialogArt.Spark : UiGlyph.Stall;
                    int k = Math.Max(1,r.Width/34);
                    DialogArt.Glyph(g,icon,new Point(r.Left+r.Width/6,r.Top+(r.Height-icon.Length*k)/2),k,BattleArt.Ink);
                    r.X+=r.Width/3;
                    r.Width-=r.Width/3;
                }
                BattleArt.Title(g,room.ToString(),Rectangle.Inflate(r,-2,-2),Math.Max(9,Height/9),i==0 ? BattleArt.Gold : BattleArt.Ink);
            }
        }
        private bool motion = true, icons = true;

        public RoomStrip()
        {
            BackColor = Color.Transparent;
            AccessibleName = Lang.Get("Маршрут забега");
            pulse.Tick += delegate
            {
                if (pulseFrame >= 18 && (hoverStart < 0 || UiMotion.Now-hoverStart >= 340)) pulse.Stop();
                Invalidate();
            };
        }

        public void SetMotion(bool enabled)
        {
            motion = enabled;
            if (!enabled) pulse.Stop();
            Invalidate();
        }

        public void SetIcons(bool enabled) { icons = enabled; Invalidate(); }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) pulse.Stop();
        }

        public void ShowRound(int value, bool finished, bool boss = false, bool shop = false, bool forgeUnlocked = false,
            bool forging = false, int battle = 1, bool draft = false, bool council = false)
        {
            if (Visible && motion && SystemInformation.IsMenuAnimationEnabled &&
                (round != value || complete != finished || bossFight != boss || shopping != shop || this.forging != forging))
            { pulseStart = UiMotion.Now; pulse.Start(); }
            this.draft = draft;
            currentCouncil = council;
            round = value;
            complete = finished;
            bossFight = boss;
            shopping = shop;
            hasForge = forgeUnlocked;
            this.forging = forging;
            if (currentBattle != battle || hoveredRoom >= 0)
            {
                hoveredRoom = -1;
                roomTip.SetToolTip(this, "");
            }
            currentBattle = battle;
            AccessibleName = Lang.Get("Маршрут забега. Комната ") + round + " · " + Lang.Format("Бой {0}", battle) +
                (council ? " · " + Lang.Get("Совет короны") : forging ? Lang.Get(", закалочная.") : shop ? Lang.Get(", магазин.") :
                boss ? Lang.Get(", босс.") : finished ? Lang.Get(" завершена.") : ".");
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int step = Math.Max(1, Width / VisibleRooms);
            int tileWidth = Math.Max(1, step - Math.Min(15, Math.Max(3, step / 7)));
            int left = (Width - ((VisibleRooms - 1) * step + tileWidth)) / 2;
            int offset = e.X - left;
            int index = offset >= 0 && e.Y >= 9 && e.Y <= 40 && offset % step < tileWidth ? offset / step : -1;
            if (BattleLayout)
            {
                index = -1;
                for (int i=0; i<VisibleRooms; i++) if (Tile(i).Contains(e.Location)) index=i;
            }
            int room = index >= 0 && index < VisibleRooms ? FirstRoom + index : -1;
            if (room == hoveredRoom) return;
            hoveredRoom = room;
            Invalidate();
            if (room >= 0 && motion && SystemInformation.IsMenuAnimationEnabled)
            {
                hoverStart = UiMotion.Now;
                pulse.Start();
            }
            if (room < 0) { roomTip.SetToolTip(this, ""); return; }
            bool current = room == round;
            bool forge = current ? forging : ForgeAt(room);
            bool boss = current ? bossFight : BossAt(room);
            bool shop = current ? shopping : MarketAt(room) && !forge && !boss;
            int offsetAfterBoss = room - 11;
            int battle = current ? currentBattle : draft ? room : room <= 10 ? room - (room > 5 ? 1 : 0) :
                10 + offsetAfterBoss - offsetAfterBoss / 5;
            string kind = Forks && room%10 is 3 or 7 ? RogueRun.L("Развилка","Crossroads") : CouncilAt(room) ? "Совет короны" : forge ? "Закалочная" : shop ? "Лавка" : boss ? "Босс" :
                draft && Array.IndexOf(RogueStrategy.DraftMilestones, room) >= 0 ? "Стратегия" : "Бой";
            roomTip.SetToolTip(this, Lang.Format("{0} · бой {1}", Lang.Get(kind), battle));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoveredRoom = -1;
            Invalidate();
            roomTip.SetToolTip(this, "");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (BattleLayout) { DrawRoute(e.Graphics); return; }
            int first = FirstRoom;
            int step = Math.Max(1, Width / VisibleRooms);
            int gap = Math.Min(15, Math.Max(3, step / 7));
            int width = Math.Max(1, step - gap);
            int left = (Width - ((VisibleRooms - 1) * step + width)) / 2;
            var graphics = e.Graphics;
            if (Width < 40 || Height < 40) return;
            Color frame = forging ? ForgeWindow.Copper : shopping ? DialogArt.Gold : bossFight ? DialogArt.Rose : DialogArt.Lilac;
            var tray = new Rectangle(0, 0, Width - 1, Height - 2);
            using (var fill = new SolidBrush(Color.FromArgb(34, 26, 51)))
            using (var border = new Pen(Color.FromArgb(105, frame)))
            using (var corner = new SolidBrush(Color.FromArgb(158, frame)))
            {
                graphics.FillRectangle(fill, new Rectangle(0, 0, Width, Height - 1));
                graphics.DrawRectangle(border, tray);
                PixelArt.Corners(graphics, new Rectangle(0, 0, Width, Height - 1), corner, 6);
            }
            using (var rail = new SolidBrush(Color.FromArgb(75, 60, 88)))
            using (var shadow = new SolidBrush(Color.FromArgb(16, 12, 26)))
            using (var dimInk = new SolidBrush(Color.FromArgb(169, 153, 181)))
            using (var currentInk = new SolidBrush(Color.FromArgb(255, 219, 146)))
            using (var shopInk = new SolidBrush(Color.FromArgb(204, 153, 88)))
            using (var bossInk = new SolidBrush(Color.FromArgb(232, 119, 110)))
            using (var detail = new SolidBrush(Color.White))
            using (var tile = new SolidBrush(Color.White))
            using (var edge = new Pen(Color.White, 2))
            {
                for (int i = 0; i < VisibleRooms - 1; i++)
                    graphics.FillRectangle(rail, left + i * step + width, 24, gap, 3);
                for (int i = 0; i < VisibleRooms; i++)
                {
                    int room = first + i;
                    bool current = i == 0;
                    bool here = room == round;
                bool forge = here ? forging : ForgeAt(room);
                bool boss = here ? bossFight && !shopping : BossAt(room);
                bool shop = here ? shopping : MarketAt(room) && !forge && !boss;
                    bool council = CouncilAt(room);
                    bool marked = icons && (shop || boss || forge || council);
                    var box = new Rectangle(left + i * step, 9, width, 31);
                    tile.Color = current ? complete ? Color.FromArgb(62, 80, 75) : Color.FromArgb(83, 59, 58)
                        : shop ? Color.FromArgb(67, 49, 52) : Color.FromArgb(48, 40, 63);
                    edge.Color = current ? Color.FromArgb(215, 168, 99) :
                        forge ? ForgeWindow.Copper : boss ? Color.FromArgb(166, 86, 102) :
                        shop ? Color.FromArgb(133, 98, 74) : Color.FromArgb(86, 70, 103);
                    graphics.FillRectangle(shadow, box.X, box.Y + 4, box.Width, box.Height);
                    graphics.FillRectangle(tile, box);
                    if (current && pulse.Enabled)
                    {
                        tile.Color = Color.FromArgb(Math.Max(0, 86 - pulseFrame * 5), boss ? Color.Coral : Color.Gold);
                        graphics.FillRectangle(tile, box);
                    }
                    graphics.DrawRectangle(edge, box.X, box.Y, box.Width - 1, box.Height - 1);
                    if (current)
                    {
                        detail.Color = complete ? DialogArt.Mint : DialogArt.Gold;
                        PixelArt.Corners(graphics, Rectangle.Inflate(box, -1, -1), detail, 5);
                        graphics.FillRectangle(detail, box.X + (box.Width - 12) / 2, box.Bottom + 3, 12, 3);
                    }
                    bool stack = marked && width < 43;
                    PixelArt.DrawCaption(graphics, room.ToString(), font,
                        new Rectangle(box.X + 3, box.Y + (stack ? 2 : 8),
                            box.Width - (marked && !stack ? 19 : 6), stack ? 13 : 16),
                        (current ? currentInk : dimInk).Color, ContentAlignment.MiddleCenter);
                    if (marked)
                    {
                        int iconX = stack ? box.X + (box.Width - 9) / 2 : box.Right - 16;
                        int iconY = box.Top + (stack ? 17 : 11);
                        if (council) DialogArt.Glyph(graphics, CouncilWindow.TableGlyph, new Point(iconX, iconY), 1, BattleArt.Mint);
                        else if (forge) DialogArt.Glyph(graphics, ForgeWindow.Anvil, new Point(iconX, iconY), 1, ForgeWindow.Copper);
                        else UiGlyph.Draw(graphics, boss ? bossInk : shopInk, boss ? UiGlyph.Crown : UiGlyph.Stall, iconX, iconY);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { pulse.Dispose(); font.Dispose(); roomTip.Dispose(); }
        }
    }
}
