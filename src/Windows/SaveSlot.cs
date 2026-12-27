using System;
using System.Drawing;
using System.Linq;

namespace ClassicChess
{
    internal sealed class SaveSlot
    {
        private readonly GameSave storage;
        public ClassicMatch Classic;
        public RogueRun Run;
        public bool Occupied { get { return Classic != null || Run != null; } }
        public bool Failed { get { return storage.Failed; } }
        public Game Current { get { return Run == null ? Classic.Game : Run.Game; } }

        public SaveSlot(GameSave storage, ClassicMatch classic, RogueRun run)
        {
            this.storage = storage;
            Classic = storage.Exists ? storage.LoadClassic() : classic;
            Run = storage.Exists ? storage.LoadRun() : run;
            if (!storage.Exists && Occupied) Save();
        }

        public void Start(bool rogue, int minutes = 0, AiLevel level = AiLevel.None, PermanentUpgrade upgrades = 0,
            HeroPath hero = HeroPath.None, int heroLevel = 0, int difficulty = 0, RogueAi opponent = RogueAi.Automatic, bool developerMode = false,
            RunMutator mutators = RunMutator.None, int forgeRanks = 0)
        {
            Classic = rogue ? null : new ClassicMatch(minutes, level: level);
            Run = rogue ? CreateRun(upgrades, hero, heroLevel, difficulty, opponent, developerMode, mutators, forgeRanks) : null;
        }

        internal static RogueRun CreateRun(PermanentUpgrade upgrades, HeroPath hero, int heroLevel, int difficulty,
            RogueAi opponent, bool developerMode, RunMutator mutators, int forgeRanks)
        {
            return new RogueRun(new Random().Next(), coins: ((upgrades & PermanentUpgrade.Purse) != 0 ? 8 : 0) +
                ((mutators & RunMutator.StartingMoney) != 0 ? 15 : 0),
                upgrades: upgrades, hero: hero, heroLevel: heroLevel, difficulty: difficulty,
                opponent: developerMode ? opponent : RogueDifficulty.CapOpponent(difficulty, opponent), developerLoadout: developerMode,
                tutorialLesson: !developerMode && difficulty == 1 && opponent == RogueAi.Beginner ? RogueTutorial.First : 0,
                boardSize: Position.BattleSize, mutators: mutators, usesProfileUnlocks: true,
                forgeRanks: difficulty == 0 ? ForgeTraining.Legacy : forgeRanks, draftRoute: difficulty > 0, graduatedDifficulty: true,enableCrown:true);
        }

        // Prepare the transition on a replay. A failed write must leave the result and wallet untouched.
        public bool VisitShop()
        {
            if (Run?.CanVisitShop != true || !Save()) return false;
            var next = storage.LoadRun();
            if (next == null || next.Id != Run.Id || next.Round != Run.Round) return false;
            next.DeveloperMode = Run.DeveloperMode;
            next.Advance(visitShop: true);
            if (!next.InShop) return false;
            storage.WriteRun(next);
            if (storage.Failed) return false;
            Run = next;
            return true;
        }

        public bool ClearArchived()
        {
            if (!Occupied) return false;
            if (storage.Exists)
            {
                if (Run != null)
                {
                    var saved = storage.LoadRun();
                    if (saved == null || saved.Id != Run.Id) return false;
                }
                else
                {
                    var saved = storage.LoadClassic();
                    if (saved == null || saved.Id != Classic.Id) return false;
                }
            }
            return Delete();
        }

        public bool Delete()
        {
            if (!Occupied) return false;
            storage.MarkSlotEmpty();
            if (storage.Failed) return false;
            Classic = null;
            Run = null;
            return true;
        }

        public bool Save()
        {
            if (Run == null) storage.WriteClassic(Classic);
            else storage.WriteRun(Run);
            return !storage.Failed;
        }

        public string Title
        {
            get { return Run != null ? Lang.Get("Рогалик") + (Run.Difficulty > 0 ? " · " + RogueDifficulty.Name(Run.Difficulty) : "") :
                Classic == null ? Lang.Get("Пусто") : Classic.Level == AiLevel.None
                ? Lang.Get("Классика") : Lang.Get("ИИ · ") + ChessAi.Name(Classic.Level); }
        }

        public string Statistics
        {
            get
            {
                if (Run != null) return Lang.Format("{0}  ·  Жизни {1}/{2}\nОчки {3:0.#####}  ·  Монеты {4}",
                    Run.PendingCouncil ? Lang.Get("Совет короны") + " · " + Run.Round : Run.InShop ? Lang.Get("Лавка ") + Run.Room : Lang.Get("Раунд ") + Run.Round, Run.Lives, Run.MaxHealth, Run.Points, Run.TotalCoins);
                if (Classic == null) return "";
                var game = Classic.Game;
                return Lang.Format("Раунд {0}  ·  Ходов {1}  ·  {2}\n{3}", Classic.Round, game.Moves.Count,
                    Classic.Timed ? Classic.Minutes + Lang.Get(" мин") : Lang.Get("Без таймера"),
                    game.Result ?? Game.ColorName(game.Position.Side) + Lang.Get(" ходят"));
            }
        }
    }

    internal sealed class SlotWindow : RoyalPage
    {
        private readonly SaveSlot[] slots;
        private readonly PixelButton[] deletes;
        private readonly PixelButton load;
        private readonly Label notice;
        
        private int Index { get; set; }
        internal SlotWindow(SaveSlot[] slots,Size? screen=null)
            :base(Lang.Get("Продолжить"),screen??Screen.PrimaryScreen.WorkingArea.Size,2)
        {
            this.slots=slots;
            Index=Array.FindIndex(slots,s=>s.Occupied);
            deletes=new PixelButton[slots.Length];
            var left=new DialogArtPanel(Area(16,116,1208,948),BattleArt.Gold){RoyalFrame=true};
            var right=new Panel{ Bounds=Area(1240,116,664,948),BackColor=Color.Transparent };
            Controls.AddRange([left,right]);
            left.Paint+=(_,e)=>{
                var b=left.ClientRectangle;
                Section(e.Graphics,Lang.Get("Сохранённые партии"),Royal.Part(b,3,3,94,7));
                var row=Royal.Part(b,2,12,96,6);
                string[] titles=["Ячейка","Режим","Раунд","Очки","Жизни","Монеты"];
                for(int i=0;i<titles.Length;i++)
                    BattleArt.Title(e.Graphics,Lang.Get(titles[i]),Column(row,i),Math.Max(9,U*7/10),BattleArt.Muted);
            };
            right.Paint+=(_,e)=>{
                var b=right.ClientRectangle;
                Royal.Frame(e.Graphics,b,U);
                Section(e.Graphics,Index<0?Lang.Get("Продолжить"):Lang.Get("Ячейка")+" "+(Index+1).ToString("00"),Royal.Part(b,4,3,92,7));
                Royal.Art(e.Graphics,Royal.Part(b,4,12,92,39),Royal.Archive);
                if(Index<0)return;
                var s=slots[Index];
                string progress = !s.Occupied ? Lang.Get("Свободная ячейка") : s.Run?.PendingCouncil==true ? Lang.Get("Совет короны") + " · " + s.Run.Round : s.Run?.InShop==true ? Lang.Get("Лавка ")+s.Run.Room :
                    Lang.Get("Раунд ")+(s.Run?.Round??s.Classic.Round);
                BattleArt.Title(e.Graphics,progress,Royal.Part(b,4,53,92,10),U*3/2,BattleArt.Gold);
                if(s.Occupied)BattleArt.Title(e.Graphics,s.Title,Royal.Part(b,4,63,92,6),U,BattleArt.Muted);
            };
            var viewport=new Panel {Bounds=Royal.Part(left.ClientRectangle,2,19,96,79),BackColor=Color.Transparent};
            left.Controls.Add(viewport);
            var body=new Font("BoldPixels",Math.Max(10,U*3/4),FontStyle.Regular,GraphicsUnit.Pixel);
            Disposed+=delegate{body.Dispose();};
            load=new PixelButton(Lang.Get("Продолжить"),BattleArt.Gold) {Bounds=Royal.Part(right.ClientRectangle,4,73,92,9),BattleFace=BattleArt.Gold};
            load.Click+=delegate { if(Index>=0 && slots[Index].Occupied)DialogResult=DialogResult.OK; };
            AcceptButton=load;
            notice=new RoyalLabel("",Royal.Part(right.ClientRectangle,4,82,92,7),Royal.Rose,Math.Max(9,U*3/4),0);
            right.Controls.AddRange([load,notice]);
            int step=viewport.Height/Math.Max(1,slots.Length);
            for(int i=0;i<slots.Length;i++)
            {
                int index=i;
                var slot=slots[i];
                var card=new DialogArtPanel(new Rectangle(0,i*step,viewport.Width,step*9/10),BattleArt.Muted){Bare=true};
                viewport.Controls.Add(card);
                var button=new PixelButton(slot.Title,BattleArt.Night) {
                    Bounds=card.ClientRectangle,AccessibleName=(index+1)+" · "+slot.Title,Tip=slot.Statistics };
                button.RoyalPaint=(g,b,hover)=>Royal.TileBox(g,b,index==Index,hover);
                button.Click+=delegate{Index=index;notice.Text="";RefreshRows();};
                var summary=new SaveRow {Text=slot.Statistics,Font=body,Bounds=card.ClientRectangle,
                    BackColor=Color.Transparent, Draw=(g,b)=>PaintRow(g,b,slot,index)};
                card.Controls.AddRange([summary,button]);
                var delete=new PixelButton(Lang.Get("Удалить сохранение?").TrimEnd('?'),Negative) {
                    Bounds=Royal.Part(right.ClientRectangle,16,89,68,7),BattleFace=Negative,
                    AccessibleName=Lang.Get("Удалить сохранение ")+(index+1) };
                delete.Click+=delegate
                {
                    if(!slot.Occupied || !Confirm(this,Lang.Get("Удалить сохранение?"),Lang.Get("Слот ")+(index+1)+
                        Lang.Get(" будет очищен.\nТекущую партию восстановить нельзя."),Lang.Get("Удалить"),Lang.Get("Отмена"),danger:true)) return;
                    if(!slot.Delete()){notice.Text=Lang.Get("Не удалось удалить сохранение.");return;}
                    button.Text=slot.Title;button.Tip=summary.Text="";
                    button.AccessibleName=(index+1)+" · "+slot.Title;
                    notice.Text=Lang.Get("Сохранение удалено.");
                    RefreshRows();
                };
                deletes[i]=delete;
                right.Controls.Add(delete);
            }
            RefreshRows();
        }

        private void RefreshRows()
        {
            load.Enabled=Index>=0 && slots[Index].Occupied;
            for(int i=0;i<deletes.Length;i++)
            {
                deletes[i].Enabled=slots[i].Occupied;
                deletes[i].Visible=i==Index && deletes[i].Enabled;
            }
            Invalidate(true);
        }
        private static Rectangle Column(Rectangle r,int i)
        {
            int[] edges=[0,11,39,52,74,85,100];
            return Royal.Part(r,edges[i]+1,0,edges[i+1]-edges[i]-2,100);
        }
        internal sealed class SaveRow : Label
        {
            internal override bool PassThrough => true;
            public Action<Graphics,Rectangle> Draw;
            protected override void OnPaint(PaintEventArgs e) => Draw(e.Graphics,ClientRectangle);
        }
        private void PaintRow(Graphics g,Rectangle b,SaveSlot s,int i)
        {
            bool active=i==Index;

            int n=Math.Max(10,U*9/10);
            void Cell(int j,string text,Color color,int h=0) => BattleArt.Title(g,text,Column(b,j),h==0?n:h,color);
            Cell(0,(i+1).ToString("00"),active?BattleArt.Mint:BattleArt.Muted,n+3);
            if(!s.Occupied){Cell(1,s.Title,BattleArt.Muted);return;}
            var name=Column(b,1);
            PixelArt.DrawPiece(g,Royal.Part(name,0,24,21,52),s.Run==null?(int)Kind.King:(int)Kind.Knight);
            if(s.Run is { } run)
            {
                BattleArt.Title(g,Lang.Get("Рогалик"),Royal.Part(name,26,12,74,39),n,active?BattleArt.Mint:BattleArt.Ink,-1);
                BattleArt.Title(g,run.Difficulty>0?RogueDifficulty.Name(run.Difficulty):Lang.Get("Базовый"),Royal.Part(name,26,51,74,37),n-2,BattleArt.Muted,-1);
                Cell(2,run.Round.ToString(),BattleArt.Ink);
                Cell(3,Lang.Score(run.Points),BattleArt.Ink);
                RogueLivesView.DrawHeart(g,Royal.Part(Column(b,4),25,28,50,44),run.Lives,run.MaxHealth,run.ExtraHeart);
                var money=Column(b,5);
                BattleArt.Token(g,Royal.Part(money,1,25,27,50));
                BattleArt.Title(g,run.TotalCoins.ToString(),Royal.Part(money,35,0,65,100),n,BattleArt.Gold,-1);
            }
            else
            {
                BattleArt.Title(g,s.Title,Royal.Part(name,24,0,76,100),n,BattleArt.Ink,-1);
                Cell(2,s.Classic.Round.ToString(),BattleArt.Ink);
                var stats=s.Statistics.Split('\n');
                int sep=stats[0].IndexOf('·');
                if(sep>=0)stats[0]=stats[0][(sep+1)..].Trim();
                for(int j=0;j<stats.Length;j++)BattleArt.Title(g,stats[j],Royal.Part(b,53,14+j*36,45,36),n-1,j==0?BattleArt.Ink:BattleArt.Muted);
            }
        }

        public static int Pick(Form owner, SaveSlot[] slots)
        {
            Size? screen = owner == null ? (Size?)null : Screen.FromControl(owner).WorkingArea.Size;
            using (var dialog = new SlotWindow(slots, screen))
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Index : -1;
        }
    }
}
