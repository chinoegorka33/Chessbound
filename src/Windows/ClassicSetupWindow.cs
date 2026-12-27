using System;
using System.Drawing;
using System.Linq;
using System.Net;

namespace ClassicChess
{
    internal enum ClassicSetupMode { Shared, Computer, Lan }
    internal enum LanSetupAction { Browse, Host, Direct }

    internal sealed class ClassicSetupWindow : RoyalPage
    {
        protected override bool FullPage { get { return true; } }

        private static readonly Color Choice = Color.FromArgb(72, 62, 100);
        private static readonly Color Field = BattleArt.Night;
        private readonly RoyalCopy lanGuide;
        private readonly Font body, fieldFont;
        private readonly PixelButton[] modeButtons, aiButtons, lanButtons;
        private readonly Panel rules, network, hostFields, directFields, aiFields;
        private readonly Control sharedArt, networkArt;
        private readonly SetupSlotPicker saves;
        private readonly ComboBox timer, hostTimer;
        private readonly TextBox lobbyName, hostAddress;
        private readonly NumericUpDown rounds;
        private readonly Label cheaterNote, notice;
        private readonly PixelButton submit;
        private LanSetupAction lanAction;
        private AiLevel aiLevel = AiLevel.Easy;

        public ClassicSetupMode Mode { get; private set; }
        public int SlotIndex { get { return saves.SelectedIndex; } }
        public int Minutes { get { return ClassicMatch.TimeControls[timer.SelectedIndex]; } }
        public AiLevel Level { get { return Mode == ClassicSetupMode.Computer ? aiLevel : AiLevel.None; } }
        public LanSettings NetworkSettings { get; private set; }
        public IPAddress NetworkAddress { get; private set; }

        public ClassicSetupWindow(SaveSlot[] slots, Size screen, LanSetupAction? initialLanAction = null)
            : base(Lang.Get("Настройка классики"), screen,1)
        {
            body=new Font("BoldPixels",Math.Max(14,U*6/5),FontStyle.Regular,GraphicsUnit.Pixel);
            fieldFont = new Font("BoldPixels", Math.Max(18, U * 7 / 4), FontStyle.Regular, GraphicsUnit.Pixel);
            Mode=initialLanAction.HasValue ? ClassicSetupMode.Lan : ClassicSetupMode.Shared;
            lanAction=initialLanAction??LanSetupAction.Browse;
            var stage=new DialogArtPanel(Area(16,116,1304,948),BattleArt.Gold){RoyalFrame=true};
            Controls.Add(stage);
            var b=stage.ClientRectangle;
            stage.Paint+=(_,e)=>{
                Section(e.Graphics,Lang.Get("Режим игры"),Royal.Part(b,3,3,94,6));
                if (Mode != ClassicSetupMode.Lan)
                    Royal.Art(e.Graphics,Royal.Part(b,2,21,96,39),Royal.Hall);
            };
            modeButtons=new[]{Lang.Get("На одном компьютере"),Lang.Get("Против ИИ"),Lang.Get("Локальная игра")}
                .Select((name,i)=>PickButton(stage,name,Royal.Part(b,2+i*32,11,31,7),
                    ()=>{Mode=(ClassicSetupMode)i;saves.ResetConsent();UpdateSelection();})).ToArray();
            saves=new SetupSlotPicker(slots,Area(1336,116,568,814),body);
            saves.SelectionChanged+=UpdateSelection;
            Controls.Add(saves);
            var lower=Royal.Part(b,2,63,96,34);
            rules=new Panel{Bounds=lower,BackColor=Color.Transparent};
            stage.Controls.Add(rules);
            var r=rules.ClientRectangle;
            rules.Paint+=(_,e)=>Section(e.Graphics,Lang.Get("Время на игрока"),Royal.Part(r,0,0,100,16));
            timer = TimeField(rules, Royal.Part(r,0,20,100,21));
            sharedArt=new Panel{Bounds=Royal.Part(r,0,52,100,47),BackColor=Color.Transparent};
            sharedArt.Paint+=(_,e)=>{
                var g=e.Graphics;var rect=sharedArt.ClientRectangle;
                PixelArt.DrawPiece(g,Royal.Part(rect,1,18,6,56),(int)Kind.King);
                PixelArt.DrawPiece(g,Royal.Part(rect,7,18,6,56),-(int)Kind.King);
                BattleArt.Title(g,Lang.Get("Два игрока за одной доской"),Royal.Part(rect,16,7,81,39),U,BattleArt.Gold,-1);
                BattleArt.Title(g,Lang.Get("Ходите по очереди. Первыми ходят белые."),Royal.Part(rect,16,47,81,40),Math.Max(9,U*4/5),BattleArt.Muted,-1);
            };
            aiFields=new Panel{Bounds=sharedArt.Bounds,BackColor=Color.Transparent};
            rules.Controls.AddRange([sharedArt,aiFields]);
            var aiBox=aiFields.ClientRectangle;
            aiFields.Paint+=(_,e)=>Section(e.Graphics,Lang.Get("Сила соперника"),Royal.Part(aiBox,0,0,34,32));
            aiButtons=Enumerable.Range(1,(int)AiLevel.Cheater).Select((value,i)=>
                PickButton(aiFields,ChessAi.Name((AiLevel)value),Royal.Part(aiBox,i*20,42,19,45),
                ()=>{aiLevel=(AiLevel)value;UpdateSelection();})).ToArray();
            cheaterNote=new RoyalLabel(Lang.Get("В режиме «Читер» ИИ побеждает,\nесли его фигур осталось вдвое меньше.").Replace('\n',' '),
                Royal.Part(aiBox,37,0,62,32),Royal.Rose,Math.Max(9,U*7/10),1);
            aiFields.Controls.Add(cheaterNote);

            network = new Panel { Bounds = Royal.Part(b, 2, 22, 96, 75), BackColor = Color.Transparent };
            stage.Controls.Add(network);
            var n = network.ClientRectangle;
            networkArt = new DialogArtPanel(Area(1336,116,568,814),BattleArt.Gold) { RoyalFrame = true };
            Controls.Add(networkArt);
            var info = networkArt.ClientRectangle;
            networkArt.Paint += (_,e) =>
            {
                Section(e.Graphics, Lang.Get("Локальная игра"), Royal.Part(info,5,3,90,7));
                Royal.Art(e.Graphics, Royal.Part(info,5,13,90,33), Royal.Network);
                BattleArt.Title(e.Graphics, lanButtons[(int)lanAction].Text, Royal.Part(info,5,48,90,10), U*5/4, BattleArt.Gold);
            };
            lanGuide = new RoyalCopy("", U, BattleArt.Ink, 0) { Bounds = Royal.Part(info,7,59,86,24) };
            notice = new RoyalCopy("", U, Royal.Rose, 0) { Bounds = Royal.Part(info,6,83,88,14) };
            networkArt.Controls.AddRange([lanGuide, notice]);
            lanButtons = new[] { "Список игр", "Создать игру", "По IP" }
                .Select((text,i) => PickButton(network, Lang.Get(text), Royal.Part(n,i*33,0,32,10),
                    () => { lanAction = (LanSetupAction)i; UpdateSelection(); })).ToArray();
            network.Paint += (_, e) =>
            {
                if (lanAction == LanSetupAction.Host) return;
                Royal.Art(e.Graphics, Royal.Part(n, 0, 15, 99, 52), Royal.Hall);
                if (lanAction == LanSetupAction.Direct) return;
                RoyalDialog.Glyph(e.Graphics, DialogArt.Screen, Royal.Part(n, 0, 74, 9, 15), BattleArt.Mint);
                BattleArt.Title(e.Graphics, Lang.Get("Поиск игр в локальной сети…").TrimEnd('…'), Royal.Part(n, 11, 72, 87, 10), U, BattleArt.Gold, -1);
                BattleArt.Title(e.Graphics, Lang.Get("Для партии нужна одинаковая версия игры."), Royal.Part(n, 11, 83, 87, 10), U*4/5, BattleArt.Muted, -1);
            };
            hostFields = new Panel { Bounds = Royal.Part(n,0,14,100,85), BackColor = Color.Transparent };
            directFields = new Panel { Bounds = Royal.Part(n,0,70,99,29), BackColor = Color.Transparent };
            network.Controls.AddRange([hostFields,directFields]);
            var form = hostFields.ClientRectangle;
            string nameLabel = Lang.Get("Название игры"), roundsLabel = Lang.Get("Количество раундов"),
                addressLabel = Lang.Get("IPv4 компьютера создателя");
            hostFields.Paint += (_,e) =>
            {
                Section(e.Graphics, nameLabel, Royal.Part(form,0,0,99,12));
                Section(e.Graphics, Lang.Get("Время на игрока"), Royal.Part(form,0,35,99,12));
                Section(e.Graphics, roundsLabel, Royal.Part(form,0,75,60,14));
            };
            lobbyName = TextField(hostFields, nameLabel, Royal.Part(form,0,14,99,14), LanSettings.NameLimit);
            lobbyName.Text = Lang.Get("Шахматная партия");
            hostTimer = TimeField(hostFields, Royal.Part(form,0,49,100,15));
            rounds = new RoundPicker
            {
                Bounds = Royal.Part(form,66,73,33,18), Minimum = 1, Maximum = LanSettings.RoundLimit, Value = 1,
                BackColor = Color.Transparent, ForeColor = BattleArt.Gold, Font = fieldFont, AccessibleName = roundsLabel
            };
            hostFields.Controls.Add(rounds);
            var address = directFields.ClientRectangle;
            directFields.Controls.Add(new RoyalLabel(addressLabel, Royal.Part(address,0,0,100,32), BattleArt.Ink, U));
            hostAddress = TextField(directFields, addressLabel, Royal.Part(address,0,39,100,43), 15);
            lobbyName.TextChanged += delegate { notice.Text = ""; };
            hostAddress.TextChanged += delegate { notice.Text = ""; };
            submit=PickButton(this,Lang.Get("Начать игру"),Area(1336,963,568,82),Submit);
            submit.RoyalPaint=null;
            submit.BattleFace=BattleArt.Gold;
            AcceptButton=submit;
            UpdateSelection();
        }

        private sealed class RoundPicker : NumericUpDown
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                var r = ClientRectangle;
                var g = e.Graphics;
                Royal.TileBox(g, r, false, Focused);
                int y = Math.Max(11, Height / 3);
                BattleArt.Title(g, "-", Royal.Part(r, 2, 0, 25, 100), y,
                    Value > Minimum ? BattleArt.Ink : Royal.Border);
                BattleArt.Title(g, Value.ToString(), Royal.Part(r, 28, 0, 44, 100), y, BattleArt.Gold);
                BattleArt.Title(g, "+", Royal.Part(r, 73, 0, 25, 100), y,
                    Value < Maximum ? BattleArt.Ink : Royal.Border);
            }
        }

        private sealed class ClockRow : ComboBox
        {
            private static readonly int[] Order=Enumerable.Range(0,ClassicMatch.TimeControls.Count()).OrderBy(i=>ClassicMatch.TimeControls[i]).ToArray();
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.Handled = true; return; }
                int delta = e.KeyCode switch
                {
                    Keys.Left or Keys.Up => -1,
                    Keys.Right or Keys.Down => 1,
                    _ => 0
                };
                if (delta == 0) { base.OnKeyDown(e); return; }
                SelectedIndex = Order[Math.Clamp(Array.IndexOf(Order, SelectedIndex) + delta, 0, Order.Length - 1)];
                e.Handled = true;
            }
            protected override void OnMouseClick(MouseEventArgs e)
            {
                SelectedIndex=Order[Math.Clamp(e.X*Order.Length/Width,0,Order.Length-1)];
                Invalidate();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                for(int i=0;i<Order.Length;i++)
                {
                    bool active=SelectedIndex==Order[i];
                    var rect=Royal.Part(ClientRectangle,i*20,0,19,100);
                    Royal.TileBox(e.Graphics,rect,active,active&&Focused);
                    Royal.Selection(e.Graphics,rect,(string)Items[Order[i]],active);
                }
            }
        }

        private void UpdateSelection()
        {
            bool lan = Mode == ClassicSetupMode.Lan;
            rules.Visible = saves.Visible = !lan;
            network.Visible = lan;
            aiFields.Visible = Mode == ClassicSetupMode.Computer;
            sharedArt.Visible = Mode == ClassicSetupMode.Shared;
            networkArt.Visible = lan;
            cheaterNote.Visible = aiLevel == AiLevel.Cheater;
            hostFields.Visible = lanAction == LanSetupAction.Host;
            directFields.Visible = lanAction == LanSetupAction.Direct;
            lanGuide.Text = Lang.Get(lanAction switch
            {
                LanSetupAction.Host => "После создания лобби сообщите сопернику название игры или свой IPv4.",
                LanSetupAction.Direct => "Попросите у создателя адрес из лобби. Введите четыре числа через точку.",
                _ => "Подключитесь к одной сети и откройте список игр. Выберите лобби со свободным местом."
            });
            networkArt.Invalidate();
            network.Invalidate();
            notice.Text = "";
            Mark(modeButtons, (int)Mode);
            Mark(aiButtons, (int)aiLevel - 1);
            Mark(lanButtons, (int)lanAction);
            submit.Enabled = lan || saves.CanStart;
            submit.Text = !lan ? Lang.Get("Начать игру") : lanAction == LanSetupAction.Host ? Lang.Get("Создать лобби") :
                lanAction == LanSetupAction.Direct ? Lang.Get("Подключиться") : Lang.Get("Открыть список игр");
        }

        private void Submit()
        {
            if (Mode != ClassicSetupMode.Lan)
            {
                if (!saves.CanStart) return;
            }
            else if (lanAction == LanSetupAction.Host)
            {
                string name = lobbyName.Text.Trim();
                if (!LanSettings.ValidText(name, LanSettings.NameLimit))
                {
                    notice.Text = Lang.Get("Введите название игры.");
                    lobbyName.Focus();
                    return;
                }
                NetworkSettings = new LanSettings(name, ClassicMatch.TimeControls[hostTimer.SelectedIndex], (int)rounds.Value);
            }
            else if (lanAction == LanSetupAction.Direct)
            {
                string text = hostAddress.Text.Trim();
                var parts = text.Split('.');
                byte octet;
                IPAddress address;
                if (parts.Length != 4 || parts.Any(part => part.Length == 0 || part.Length > 3 ||
                    (part.Length > 1 && part[0] == '0') || !part.All(c => c >= '0' && c <= '9') || !byte.TryParse(part, out octet)) ||
                    !IPAddress.TryParse(text, out address) || address.GetAddressBytes()[0] == 0 || address.GetAddressBytes()[0] >= 224)
                {
                    notice.Text = Lang.Get("Введите адрес в виде 192.168.1.10.");
                    hostAddress.Focus();
                    return;
                }
                NetworkAddress = address;
            }
            DialogResult = DialogResult.OK;
        }

        private static void Mark(PixelButton[] buttons, int selected)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].Face = i == selected ? Positive : Choice;
                buttons[i].SelectionAccent = i == selected ? (Color?)DialogArt.Gold : null;
                buttons[i].Invalidate();
            }
        }

        private static PixelButton PickButton(Control parent, string text, Rectangle area, Action onClick)
        {
            var button = new PixelButton(text, Choice, 12) { Bounds = area };
            button.Click += delegate { onClick(); };
            RoyalPage.StyleChoice(button);
            parent.Controls.Add(button);
            return button;
        }

        private TextBox TextField(Control parent, string caption, Rectangle area, int limit)
        {
            var field = new TextBox { Bounds = area, MaxLength = limit, AccessibleName = caption,
                BackColor = Field, ForeColor = ForeColor, Font = fieldFont };
            parent.Controls.Add(field);
            return field;
        }

        private static ComboBox TimeField(Control parent, Rectangle area)
        {
            var pick = new ClockRow { Bounds = area, BackColor = Color.Transparent,
                AccessibleName = Lang.Get("Время на игрока") };
            pick.Items.AddRange(ClassicMatch.TimeControls.Select(value => value == 0
                ? Lang.Get("Без таймера") : value + Lang.Get(" мин")).ToArray());
            pick.SelectedIndex = 0;
            parent.Controls.Add(pick);
            return pick;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { fieldFont.Dispose(); body.Dispose(); }
        }
    }
}
