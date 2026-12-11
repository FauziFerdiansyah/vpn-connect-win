using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using VPNConnect.Core;
using static VPNConnect.S;

namespace VPNConnect.Ui
{
    /// <summary>
    /// The last minute as a strip that slides left at a steady pace, same design as the Android and Mac apps:
    /// download rises from the baseline, upload hangs below it, and a mild fish-eye lens spreads the middle.
    /// A sharp copy carries the middle, a blurred copy fades in at both ends.
    /// </summary>
    sealed class TrafficChart : StackPanel
    {
        readonly Layer sharp, soft;
        readonly TextBlock peakLabel;
        IList<RateSample> samples = new List<RateSample>();
        bool sweeping, hooked;
        double displayedPeak = 1024;
        TimeSpan lastFrame = TimeSpan.Zero;
        /// <summary>Set by the snapshot harness so a still render has a fixed right edge.</summary>
        public DateTime? FixedNow;

        public TrafficChart()
        {
            var grid = new Grid { Height = 96 };
            sharp = new Layer(this) { OpacityMask = Mask(SharpStops) };
            soft = new Layer(this) { OpacityMask = Mask(SoftStops), Effect = new BlurEffect { Radius = 4 } };
            grid.Children.Add(sharp);
            grid.Children.Add(soft);
            Children.Add(grid);

            var labels = new DockPanel { Margin = new Thickness(20, 6, 20, 0), LastChildFill = false };
            var left = Theme.Text(L("60 detik terakhir", "Last 60 seconds"), 11.5, Theme.P.InkMuted);
            peakLabel = Theme.Text("", 11.5, Theme.P.InkMuted);
            Typography.SetNumeralAlignment(peakLabel, FontNumeralAlignment.Tabular);
            DockPanel.SetDock(left, Dock.Left);
            DockPanel.SetDock(peakLabel, Dock.Right);
            labels.Children.Add(left);
            labels.Children.Add(peakLabel);
            Children.Add(labels);

            IsVisibleChanged += (s, e) => UpdateHook();
            Unloaded += (s, e) => Unhook();
        }

        static readonly double[,] SharpStops = { { 0, 0 }, { 0.03, 0 }, { 0.15, 1 }, { 0.89, 1 }, { 0.985, 0 }, { 1, 0 } };
        static readonly double[,] SoftStops = { { 0, 0 }, { 0.07, 0.75 }, { 0.2, 0 }, { 0.84, 0 }, { 0.95, 0.75 }, { 1, 0 } };

        static Brush Mask(double[,] stops)
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (int i = 0; i < stops.GetLength(0); i++) b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(stops[i, 1] * 255), 0, 0, 0), stops[i, 0]));
            b.Freeze();
            return b;
        }

        double Peak => Math.Max(samples.Count == 0 ? 0 : samples.Max(s => Math.Max(s.Down, s.Up)), 1024);

        public void Update(IList<RateSample> data, bool isSweeping)
        {
            samples = data.ToList();
            sweeping = isSweeping;
            var peak = Peak;
            if (!hooked) displayedPeak = peak;
            peakLabel.Text = L("puncak ", "peak ") + Format.Rate(peak);
            AutomationProperties.SetName(this, L("Grafik laju unduh dan unggah 60 detik terakhir, puncak ", "Download and upload rate chart for the last 60 seconds, peak ") + Format.Rate(peak));
            UpdateHook();
            Redraw();
        }

        void Redraw()
        {
            sharp.InvalidateVisual();
            soft.InvalidateVisual();
        }

        void UpdateHook()
        {
            if (sweeping && IsVisible && !hooked)
            {
                hooked = true;
                CompositionTarget.Rendering += Tick;
            }
            else if ((!sweeping || !IsVisible) && hooked) Unhook();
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
            // About 30 frames a second is enough for a strip that moves one bar per second.
            if (lastFrame != TimeSpan.Zero && (now - lastFrame).TotalMilliseconds < 30) return;
            var dt = lastFrame == TimeSpan.Zero ? 0 : Math.Min((now - lastFrame).TotalSeconds, 0.1);
            lastFrame = now;
            displayedPeak += (Peak - displayedPeak) * Math.Min(1, dt / 0.25);
            Redraw();
        }

        sealed class Layer : FrameworkElement
        {
            readonly TrafficChart owner;

            public Layer(TrafficChart owner)
            {
                this.owner = owner;
                IsHitTestVisible = false;
            }

            protected override void OnRender(DrawingContext dc) => owner.Draw(dc, ActualWidth, ActualHeight);
        }

        void Draw(DrawingContext dc, double width, double height)
        {
            if (width <= 0 || height <= 0) return;
            var p = Theme.P;
            var downBrush = Theme.Brush(p.AccentStrong);
            var upBrush = Theme.Brush(p.InkMuted);
            var baseline = Math.Round(height * 0.62);
            const double gap = 1, line = 2, space = 1.5;
            dc.DrawRectangle(Theme.Brush(p.Hairline), null, new Rect(0, baseline - 0.5, width, 1));
            if (samples.Count == 0) return;
            var first = samples[0];
            var last = samples[samples.Count - 1];
            var now = FixedNow ?? (sweeping ? DateTime.UtcNow : last.Time);
            var edge = now.AddSeconds(-ChartMath.DelaySecs);
            Func<double, double> xOf = f => width * ChartMath.Lens(f);
            // Solid lines along the baseline: an idle tunnel is one unbroken line, only real traffic shows as bars.
            var lineStart = Math.Min(Math.Max(xOf(ChartMath.Position(first.Time.AddSeconds(-first.Period), edge)), 0), width);
            var lineEnd = sweeping ? width : Math.Min(Math.Max(xOf(ChartMath.Position(last.Time, edge)), 0), width);
            if (lineEnd > lineStart)
            {
                dc.DrawRectangle(downBrush, null, new Rect(lineStart, baseline - gap - line, lineEnd - lineStart, line));
                dc.DrawRectangle(upBrush, null, new Rect(lineStart, baseline + gap, lineEnd - lineStart, line));
            }
            var roomDown = baseline - gap - line;
            var roomUp = height - baseline - gap - line;
            // Square-root heights keep ordinary traffic visible next to a single burst.
            Func<double, double, double, double> barHeight = (rate, room, shape) => Math.Sqrt(Math.Max(rate, 0) / displayedPeak) * room * shape;
            foreach (var s in samples)
            {
                var f0 = ChartMath.Position(s.Time.AddSeconds(-s.Period), edge);
                var f1 = ChartMath.Position(s.Time, edge);
                if (f1 <= 0 || f0 >= 1) continue;
                var mid = (f0 + f1) / 2;
                var shape = ChartMath.Envelope(mid) * ChartMath.Gain(mid) / ChartMath.MaxGain;
                var x = xOf(f0);
                var barWidth = Math.Max(xOf(f1) - x - space, 1);
                var down = Math.Min(barHeight(s.Down, roomDown, shape), roomDown);
                var up = Math.Min(barHeight(s.Up, roomUp, shape), roomUp);
                if (down > 0.5) dc.DrawRoundedRectangle(downBrush, null, new Rect(x, baseline - gap - line - down, barWidth, down + line), 1.5, 1.5);
                if (up > 0.5) dc.DrawRoundedRectangle(upBrush, null, new Rect(x, baseline + gap, barWidth, up + line), 1.5, 1.5);
            }
        }
    }
}
