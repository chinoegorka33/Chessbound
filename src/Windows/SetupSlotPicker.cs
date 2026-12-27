using System;
using System.Drawing;
using static ClassicChess.BattleArt;

namespace ClassicChess;

internal sealed class SetupSlotPicker : DialogArtPanel
{
    private readonly SaveSlot[] slots;
    private readonly PixelButton[] buttons;
    private readonly Label summary;
    private readonly CheckBox overwrite;
    private readonly RogueLivesView heart = new();
    private readonly ToolTip hint = new();
    public event Action SelectionChanged;
    public int SelectedIndex { get; private set; }
    private bool Occupied => SelectedIndex >= 0 && slots[SelectedIndex].Occupied;
    public bool CanStart => SelectedIndex >= 0 && (!Occupied || overwrite.Checked);

    public SetupSlotPicker(SaveSlot[] slots,Rectangle area,Font body) : base(area,Gold)
    {
        this.slots=slots;
        RoyalFrame=true;
        SelectedIndex=Array.FindIndex(slots,s=>!s.Occupied);
        if(SelectedIndex<0 && slots.Length>0) SelectedIndex=0;
        buttons=new PixelButton[slots.Length];
        int step=Height*58/100/Math.Max(1,slots.Length);
        for(int i=0;i<slots.Length;i++)
        {
            int index=i;
            var slot=slots[i];
            string title=(i+1)+" · "+slot.Title;
            var button=new PixelButton(title,Night) {
                Bounds=new(Width/20,Height*12/100+i*step,Width*9/10,step*9/10),
                Tip=title+(slot.Occupied?"\n"+slot.Statistics:""),AccessibleName=title
            };
            button.RoyalPaint=(g,r,hover)=>DrawSlot(g,r,slot,index,SelectedIndex==index,hover);
            button.Click+=delegate
            {
                if(index==SelectedIndex)return;
                SelectedIndex=index;
                if(overwrite.Checked)overwrite.Checked=false;
                else UpdateSelection();
            };
            buttons[i]=button;
            Controls.Add(button);
        }
        summary=new Label { Bounds=Royal.Part(ClientRectangle,5,71,90,16),Font=body,
            ForeColor=Ink,BackColor=Color.Transparent,TextAlign=ContentAlignment.MiddleLeft };
        overwrite=new CheckBox { Bounds=Royal.Part(ClientRectangle,5,88,90,9),Font=body,
            ForeColor=RGB(0xffc0b0),BackColor=RGB(0x381b32),Text=Lang.Get("Заменить сохранение в этой ячейке") };
        overwrite.CheckedChanged+=delegate{UpdateSelection();};
        heart.Bounds=Royal.Part(ClientRectangle,84,75,10,9);
        Controls.AddRange([summary,overwrite,heart]);
        UpdateSelection();
    }
    public void ResetConsent() => overwrite.Checked=false;
    private static void DrawSlot(Graphics g,Rectangle r,SaveSlot slot,int index,bool active,bool hover)
    {
        Royal.TileBox(g,r,active,hover);
        int n=Math.Max(9,r.Height/5);
        Title(g,(index+1).ToString("00"),Royal.Part(r,1,0,14,100),n+1,active?Mint:Muted);
        Box(g,Royal.Part(r,16,20,1,60),active?RGB(0x337268):RGB(0x593654));
        if(slot.Run is { } run)
        {
            Title(g,Lang.Get("Рогалик"),Royal.Part(r,21,6,45,46),n,active?Mint:Ink,-1);
            Title(g,run.Difficulty>0?RogueDifficulty.Name(run.Difficulty):Lang.Get("Базовый"),Royal.Part(r,21,51,46,40),n-1,Muted,-1);
            Title(g,run.InShop?Lang.Get("Лавка ")+run.Room:Lang.Get("Раунд ")+run.Round,Royal.Part(r,67,0,29,100),n-1,Ink,1);
        }
        else Title(g,slot.Title,Royal.Part(r,21,0,73,100),n,slot.Occupied?Ink:Muted,-1);
    }
    private void UpdateSelection()
    {
        var slot=Occupied?slots[SelectedIndex]:null;
        summary.Text=slot?.Statistics??Lang.Get("Прогресс сохранится здесь.");
        summary.Visible=slot?.Run==null;
        heart.Visible=slot?.Run!=null;
        if(slot?.Run is { } run)
        {
            heart.UpdateLives(run.Lives,false,run.MaxHealth,run.ExtraHeart);
            hint.SetToolTip(heart,heart.AccessibleDescription);
        }
        overwrite.Visible=Occupied;
        Invalidate(true);
        SelectionChanged?.Invoke();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        RoyalPage.Section(g,Lang.Get("Ячейка сохранения"),Royal.Part(ClientRectangle,5,3,90,7));
        if(!Occupied || slots[SelectedIndex].Run is not { } run)return;
        int n=Math.Max(9,Height/55);
        Title(g,Lang.Get("Очки"),Royal.Part(ClientRectangle,5,71,44,6),n,Muted,-1);
        Title(g,Lang.Score(run.Points),Royal.Part(ClientRectangle,5,77,44,9),n+3,Gold,-1);
        Title(g,Lang.Get("Монеты"),Royal.Part(ClientRectangle,55,71,28,6),n,Muted,-1);
        Token(g,Royal.Part(ClientRectangle,55,78,7,7));
        Title(g,run.TotalCoins.ToString(),Royal.Part(ClientRectangle,64,77,18,9),n+3,Gold,-1);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing)hint.Dispose();
        base.Dispose(disposing);
    }
}
