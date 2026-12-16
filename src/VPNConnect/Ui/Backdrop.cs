using System;
using System.Windows;
using System.Windows.Media;

namespace VPNConnect.Ui
{
    /// <summary>
    /// Warm blobs behind the glass, same motion as the Android and Mac apps. While moving, each blob wanders on its
    /// own path (two sine waves per axis with random phases, so it never visibly repeats); otherwise they hold still.
    /// Speed ramps up over 1.5 s when the VPN connects and coasts down when it stops.
    /// </summary>
    sealed class Backdrop : FrameworkElement
    {
        static readonly Point[] Homes = { new Point(0.85, 0.10), new Point(0.08, 0.42), new Point(0.80, 0.88), new Point(0.25, 0.70) };
        readonly double[] seeds = new double[21];
        double glow = 0.45, glowTarget = 0.45, speed, phase, paint;
        bool moving, hooked;
        TimeSpan last = TimeSpan.Zero;

        public Backdrop()
        {
            var rnd = new Random();
            for (int i = 0; i < seeds.Length; i++) seeds[i] = rnd.NextDouble() * 2 * Math.PI;
            IsHitTestVisible = false;
            Unloaded += (s, e) => Unhook();
            Loaded += (s, e) => Hook();
        }

        public void Set(double glowValue, bool isMoving, bool animate = true)
        {
            glowTarget = glowValue;
            moving = isMoving && !Theme.ReduceMotion;
            if (!animate)
            {
                glow = glowTarget;
                speed = moving ? 1 : 0;
            }
            Hook();
            InvalidateVisual();
        }

        void Hook()
        {
            if (hooked || !IsLoaded) return;
            if (!moving && speed <= 0 && Math.Abs(glow - glowTarget) < 0.001) return;
            hooked = true;
            last = TimeSpan.Zero;
            CompositionTarget.Rendering += Tick;
        }

        void Unhook()
        {
            if (!hooked) return;
            hooked = false;
            CompositionTarget.Rendering -= Tick;
        }

        void Tick(object sender, EventArgs e)
        {
            var now = ((RenderingEventArgs)e).RenderingTime;
            // A long gap (window was hidden) must not show up as a jump.
            var dt = last == TimeSpan.Zero ? 0 : Math.Min((now - last).TotalSeconds, 0.05);
            if (now == last) return;
            last = now;
            var target = moving ? 1.0 : 0.0;
            speed += Math.Max(Math.Min(target - speed, dt / 1.5), -dt / 1.5);
            phase += dt * speed;
            glow += Math.Max(Math.Min(glowTarget - glow, dt / 0.7), -dt / 0.7);
            // The drift is slow; repainting at roughly 30 fps keeps scrolling the settings window cheap.
            paint += dt;
            if (paint >= 0.033)
            {
                paint = 0;
                InvalidateVisual();
            }
            if (!moving && speed <= 0 && Math.Abs(glow - glowTarget) < 0.001) Unhook();
        }

        double Wander(int i, double rate) => (Math.Sin(phase * rate + seeds[i]) + 0.45 * Math.Sin(phase * rate * 1.63 + seeds[i + 1])) / 1.45;

        protected override void OnRender(DrawingContext dc)
        {
            var p = Theme.P;
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            dc.DrawRectangle(new LinearGradientBrush(p.BgTop, p.BgBottom, 90), null, new Rect(0, 0, w, h));
            for (int i = 0; i < Homes.Length; i++)
            {
                var center = new Point(w * (Homes[i].X + 0.34 * Wander(i * 5, 0.36 + 0.06 * i)), h * (Homes[i].Y + 0.20 * Wander(i * 5 + 2, 0.31 + 0.05 * i)));
                var radius = w * (0.80 + 0.14 * Wander(i * 5 + 4, 0.27));
                var c = p.Blobs[i % p.Blobs.Length];
                var lit = Color.FromArgb((byte)(c.A * glow), c.R, c.G, c.B);
                var brush = new RadialGradientBrush(lit, Color.FromArgb(0, c.R, c.G, c.B));
                dc.DrawEllipse(brush, null, center, radius, radius);
            }
            dc.Pop();
        }
    }
}
