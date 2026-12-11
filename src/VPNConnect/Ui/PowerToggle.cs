using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using static VPNConnect.S;

namespace VPNConnect.Ui
{
    /// <summary>The big connect switch: a glass pill that fills with the accent gradient while the knob slides across.</summary>
    sealed class PowerToggle : Grid
    {
        public event Action Clicked;
        const double W = 176, H = 92, Knob = 76, Travel = 42;

        readonly Border lit;
        readonly Path glyph, spinner;
        readonly TranslateTransform knobMove = new TranslateTransform();
        readonly ScaleTransform press = new ScaleTransform(1, 1);
        readonly RotateTransform spin = new RotateTransform();
        bool on, busy, first = true;

        public PowerToggle()
        {
            Width = W;
            Height = H;
            Focusable = true;
            FocusVisualStyle = null;
            Cursor = Cursors.Hand;
            Background = Brushes.Transparent;
            RenderTransformOrigin = new Point(0.5, 0.5);
            RenderTransform = press;
            AutomationProperties.SetName(this, L("Sambungan VPN", "VPN connection"));

            var p = Theme.P;
            Children.Add(Theme.Glass(H / 2));
            lit = new Border
            {
                CornerRadius = new CornerRadius(H / 2),
                Background = Theme.AccentGradient(),
                BorderBrush = Theme.Vertical(Color.FromArgb(0x99, 255, 255, 255), Color.FromArgb(0x1A, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Opacity = 0,
            };
            Children.Add(lit);

            var knob = new Grid { Width = Knob, Height = Knob, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransform = knobMove };
            // The knob is the one raised element: it is the part you press.
            knob.Children.Add(new Ellipse { Fill = Theme.Brush(p.Knob), Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 3, Direction = 270, Opacity = 0.28 } });
            glyph = new Path
            {
                Data = Geometry.Parse("M 8.26,6.81 A 10,10 0 1 0 19.74,6.81 M 14,2.5 L 14,13.5"),
                Stroke = Theme.Brush(p.TrackOff),
                StrokeThickness = 3,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 28,
                Height = 28,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            knob.Children.Add(glyph);
            var r = Knob / 2 - 5;
            var end = new Point(Knob / 2 + r * Math.Sin(0.28 * 2 * Math.PI), Knob / 2 - r * Math.Cos(0.28 * 2 * Math.PI));
            spinner = new Path
            {
                Data = new PathGeometry(new[] { new PathFigure(new Point(Knob / 2, Knob / 2 - r), new[] { new ArcSegment(end, new Size(r, r), 0, false, SweepDirection.Clockwise, true) }, false) }),
                Stroke = Theme.Brush(p.Accent),
                StrokeThickness = 3,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = Knob,
                Height = Knob,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = spin,
                Visibility = Visibility.Collapsed,
            };
            knob.Children.Add(spinner);
            Children.Add(knob);

            MouseLeftButtonDown += (s, e) =>
            {
                if (!IsEnabled) return;
                Focus();
                CaptureMouse();
                Scale(0.96);
                e.Handled = true;
            };
            MouseLeftButtonUp += (s, e) =>
            {
                if (!IsMouseCaptured) return;
                ReleaseMouseCapture();
                Scale(1);
                if (IsMouseOver) Clicked?.Invoke();
                e.Handled = true;
            };
            KeyDown += (s, e) =>
            {
                if (e.Key != Key.Space && e.Key != Key.Enter) return;
                Clicked?.Invoke();
                e.Handled = true;
            };
            IsEnabledChanged += (s, e) => Opacity = IsEnabled ? 1 : 0.5;
        }

        void Scale(double to)
        {
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(120)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            press.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            press.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }

        public void Set(bool isOn, bool isBusy)
        {
            var animate = !first && !Theme.ReduceMotion;
            first = false;
            if (isOn != on || animate == false)
            {
                on = isOn;
                var x = on ? Travel : -Travel;
                if (animate)
                {
                    // A light spring: settles with a small overshoot, like the other apps.
                    knobMove.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, TimeSpan.FromMilliseconds(500)) { EasingFunction = new BackEase { Amplitude = 0.22, EasingMode = EasingMode.EaseOut } });
                    lit.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(300)));
                }
                else
                {
                    knobMove.BeginAnimation(TranslateTransform.XProperty, null);
                    knobMove.X = x;
                    lit.BeginAnimation(OpacityProperty, null);
                    lit.Opacity = on ? 1 : 0;
                }
                glyph.Stroke = Theme.Brush(on ? Theme.P.AccentStrong : Theme.P.TrackOff);
            }
            AutomationProperties.SetItemStatus(this, on ? L("Menyala", "On") : L("Mati", "Off"));
            if (isBusy == busy) return;
            busy = isBusy;
            spinner.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            if (busy) spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(900)) { RepeatBehavior = RepeatBehavior.Forever });
            else spin.BeginAnimation(RotateTransform.AngleProperty, null);
        }
    }
}
