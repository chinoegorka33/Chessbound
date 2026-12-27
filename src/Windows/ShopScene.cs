using System;
using System.Drawing;

namespace ClassicChess;

internal sealed class ShopScene : Control
{
    private int merchant;
    private long gesture = -1, hoverStart = -1;
    private bool paid, hover;
    private float from;
    internal MotionLayer EffectsLayer { get; set; }
    private float Attention => hoverStart < 0 ? 0 :
        from + ((hover ? 1 : 0)-from)*UiMotion.Ease((EffectsLayer.Now-hoverStart)/200f);

    public ShopScene()
    {
        AccessibleName = Lang.Get("Торговец за стойкой");
        MouseEnter += (_,_) => Look(true);
        MouseLeave += (_,_) => Look(false);
    }

    private void Look(bool over)
    {
        from = Attention;
        hover = over;
        hoverStart = EffectsLayer.Play(220);
    }

    internal void React(bool purchase)
    {
        paid = purchase;
        gesture = EffectsLayer.Play(1200);
    }

    public void ShowMerchant(int piece)
    {
        merchant = piece;
        ResetMotion();
        Invalidate();
    }

    internal void ResetMotion()
    {
        paid = false;
        gesture = hoverStart = -1;
        from = 0;
        hover = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        long age = gesture < 0 ? -1 : EffectsLayer.Now-gesture;
        if (age >= 1200) age = -1;
        long ms = EffectsLayer.Ambient ? EffectsLayer.Now+Math.Abs(merchant)*157 :
            age>=0 || Attention>0 ? 1200 : -1;
        RoyalScenes.Draw(e.Graphics,ClientRectangle,Royal.Trader,ms,age,paid && age>=0,Attention);
    }
}
