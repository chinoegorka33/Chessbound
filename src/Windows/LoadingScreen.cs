using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;

namespace ClassicChess
{
    internal sealed class LoadingScreen : Form
    {
        private readonly Form window;
        private readonly string message;
        private readonly bool decoration, animated;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Timer animation = new Timer { Interval = 35 };
        private bool closing;
        private Bitmap snapshot;
        internal bool HasSnapshot => snapshot != null;

        internal bool HoldFrame()
        {
            if (!animated) return false;
            var frame = Application.Snapshot(window);
            if (frame == null) return false;
            snapshot?.Dispose();
            frame.Pixels.SetImmutable();
            snapshot = frame;
            animation.Stop();
            Opacity = 1;
            return true;
        }

        // Blend the captured frame directly, without allocating a full-size
        // transparency layer on each tick of the transition.
        internal bool DrawSnapshot(Graphics g)
        {
            if (snapshot == null) return false;
            using var paint = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.White.WithAlpha((byte)(255 * Opacity)) };
            g.Canvas.DrawBitmap(snapshot.Pixels, Graphics.Rect(ClientRectangle),
                new SkiaSharp.SKSamplingOptions(SkiaSharp.SKFilterMode.Nearest), paint);
            return true;
        }

        public LoadingScreen(Form owner, string message, bool animated, bool initial, bool decoration)
        {
            window = owner;
            this.message = message;
            this.decoration = decoration;
            this.animated = animated;
            AccessibleName = message;
            StartPosition = FormStartPosition.Manual;
            Opacity = animated && !initial ? 0 : 1;
            FollowWindow(null, EventArgs.Empty);
            window.LocationChanged += FollowWindow;
            window.ClientSizeChanged += FollowWindow;
            animation.Tick += delegate { Invalidate(); };
            if (animated) animation.Start();
        }



        // Keep one opaque background for consecutive scenes. ShowDialog drives the
        // same frame loop as the board, so the reveal timer needs no blocking waits.
        internal DialogResult Reveal(PixelDialog scene)
        {
            animation.Stop();
            if (!animated) return scene.ShowDialog(window, dim: false);
            using var reveal = new Timer { Interval = 16 };
            scene.Opacity = 0;
            var opening = Stopwatch.StartNew();
            double elapsed = 0;
            reveal.Tick += delegate
            {
                elapsed += Math.Min(40, opening.Elapsed.TotalMilliseconds);
                opening.Restart();
                scene.Opacity = UiMotion.Ease((float)(elapsed / 210));
                if (scene.Opacity >= 1) reveal.Stop();
            };
            reveal.Start();
            var result = scene.ShowDialog(window, dim: false);
            HoldFrame();
            return result;
        }

        private void FollowWindow(object sender, EventArgs e)
        { Bounds = window.RectangleToScreen(window.ClientRectangle); }

        public async Task FadeTo(double opacity)
        {
            if (closing || IsDisposed) return;
            double start = Opacity;
            if (start == opacity) return;
            var fade = Stopwatch.StartNew();
            double elapsed = 0;
            int duration = snapshot == null ? 155 : 245;
            while (!closing && !IsDisposed)
            {
                // A slow first paint (texture creation, font loading) must not
                // skip the entire transition in one frame.
                elapsed += Math.Min(40, fade.Elapsed.TotalMilliseconds);
                fade.Restart();
                double time = Math.Min(1, elapsed / duration);
                Opacity = start + (opacity - start) * time * time * (3 - 2 * time);
                if (time >= 1) break;
                await Task.Delay(10);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            PixelBackdrop.Paint(e.Graphics, ClientRectangle, Color.FromArgb(48, 36, 66),
                Color.FromArgb(22, 18, 34), Color.FromArgb(140, 107, 164), decoration ? 112 : 0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (closing || IsDisposed || Width < 128 || Height < 176) return;
            base.OnPaint(e);
            if (closing || IsDisposed) return;
            var g = e.Graphics;
            int width = Math.Min(480, Math.Max(1, Width - 32));
            var card = new Rectangle((Width - width) / 2, (Height - 176) / 2, width, 176);
            using (var fill = new SolidBrush(Color.FromArgb(38, 31, 54)))
            using (var text = new SolidBrush(ProgressArt.Ink))
            using (var dot = new SolidBrush(ProgressArt.Gold))
            using (var caption = new Font("PT Sans", 19, FontStyle.Bold))
            using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.FillRectangle(fill, card);
                PixelArt.Frame(g, card);
                PixelArt.DrawPiece(g, new Rectangle(Width / 2 - 31, card.Y + 11, 62, 62), (int)Kind.Knight);
                g.DrawString(message, caption, text, new RectangleF(card.X + 14, card.Y + 80, card.Width - 28, 59), center);
                for (int i = 0; i < 5; i++)
                {
                    int active = animation.Enabled ? (int)(clock.ElapsedMilliseconds / 95 % 5) : 2;
                    dot.Color = i == active ? ProgressArt.Gold : Color.FromArgb(107, 86, 124);
                    g.FillRectangle(dot, Width / 2 - 30 + i * 13, card.Bottom - 24, 7, 7);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (!disposing || closing)
            {
                base.Dispose(disposing);
                return;
            }
            closing = true;
            snapshot?.Dispose();
            snapshot = null;
            window.LocationChanged -= FollowWindow;
            window.ClientSizeChanged -= FollowWindow;
            animation.Stop();
            try { base.Dispose(true); }
            finally { animation.Dispose(); }
        }
    }
}
