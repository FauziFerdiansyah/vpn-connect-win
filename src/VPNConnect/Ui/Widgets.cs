using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VPNConnect.Ui
{
    /// <summary>Capsule button, either glass or filled with the accent gradient. Keyboard focus shows a ring.</summary>
    sealed class PillButton : Border
    {
        public event Action Clicked;
        readonly bool accent;

        public PillButton(UIElement content, bool accent = false, string name = null)
        {
            this.accent = accent;
            var p = Theme.P;
            // WPF does not clamp corner radii to half the height the way CSS does; an oversized radius turns a
            // wide button into an ellipse. Follow the real height instead.
            SizeChanged += (s, e) => CornerRadius = new CornerRadius(ActualHeight / 2);
            MinHeight = 34;
            Padding = new Thickness(14, 6, 14, 6);
            Focusable = true;
            Cursor = Cursors.Hand;
            Child = content;
            if (accent)
            {
                Background = Theme.AccentGradient();
                BorderBrush = Brushes.Transparent;
                BorderThickness = new Thickness(1);
            }
            else
            {
                Background = Theme.Vertical(p.GlassTop, p.GlassBottom);
                BorderBrush = Theme.Vertical(p.EdgeHigh, p.EdgeLow);
                BorderThickness = new Thickness(1);
            }
            if (name != null) AutomationProperties.SetName(this, name);
            KeyboardNavigation.SetIsTabStop(this, true);
            MouseLeftButtonDown += (s, e) =>
            {
                CaptureMouse();
                Opacity = 0.75;
                e.Handled = true;
            };
            MouseLeftButtonUp += (s, e) =>
            {
                if (!IsMouseCaptured) return;
                ReleaseMouseCapture();
                Opacity = 1;
                if (IsMouseOver && IsEnabled) Clicked?.Invoke();
                e.Handled = true;
            };
            KeyDown += (s, e) =>
            {
                if (e.Key != Key.Space && e.Key != Key.Enter) return;
                Clicked?.Invoke();
                e.Handled = true;
            };
            GotKeyboardFocus += (s, e) => { BorderBrush = Theme.Brush(p.AccentStrong); BorderThickness = new Thickness(1); };
            LostKeyboardFocus += (s, e) =>
            {
                BorderBrush = accent ? (Brush)Brushes.Transparent : Theme.Vertical(p.EdgeHigh, p.EdgeLow);
                BorderThickness = new Thickness(1);
            };
            IsEnabledChanged += (s, e) => Opacity = IsEnabled ? 1 : 0.45;
        }

        public static PillButton OfText(string text, bool accent = false)
        {
            var label = Theme.Text(text, 13, accent ? Theme.P.OnAccent : Theme.P.Ink, FontWeights.SemiBold);
            label.TextWrapping = TextWrapping.NoWrap;
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Center;
            return new PillButton(label, accent, text);
        }
    }

    /// <summary>
    /// One glass row showing the current choice; clicking it opens a small menu with the options, like the
    /// language picker in the Android app.
    /// </summary>
    sealed class Dropdown : Border
    {
        readonly System.Windows.Controls.Primitives.Popup popup;

        public Dropdown(IList<KeyValuePair<string, string>> options, string selected, string name, Action<string> pick)
        {
            var p = Theme.P;
            CornerRadius = new CornerRadius(12);
            Background = Theme.Brush(p.Field);
            BorderBrush = Theme.Brush(p.Hairline);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(12, 8, 12, 8);
            MinHeight = 40;
            Focusable = true;
            Cursor = Cursors.Hand;
            AutomationProperties.SetName(this, name);
            var row = new DockPanel();
            var chevron = new Path
            {
                Data = Geometry.Parse("M 2,5 L 7,10 L 12,5"),
                Stroke = Theme.Brush(p.InkMuted),
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 14,
                Height = 14,
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(chevron, Dock.Right);
            row.Children.Add(chevron);
            var current = options.FirstOrDefault(o => o.Key == selected);
            var label = Theme.Text(current.Value ?? selected, 13.5, p.Ink);
            label.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(label);
            Child = row;

            var list = new StackPanel { Margin = new Thickness(4) };
            popup = new System.Windows.Controls.Primitives.Popup
            {
                PlacementTarget = this,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
                Child = new Border
                {
                    CornerRadius = new CornerRadius(12),
                    Background = Theme.Brush(p.BgTop),
                    BorderBrush = Theme.Brush(p.EdgeHigh),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 4, 0, 0),
                    Child = list,
                },
            };
            foreach (var option in options)
            {
                var isOn = option.Key == selected;
                var item = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Background = Brushes.Transparent, Cursor = Cursors.Hand, Focusable = true };
                var itemRow = new DockPanel();
                var check = new Border { Width = 22, Child = isOn ? Glyphs.Check(p.AccentStrong, 14) : null, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(check, Dock.Left);
                itemRow.Children.Add(check);
                itemRow.Children.Add(Theme.Text(option.Value, 13.5, p.Ink, isOn ? FontWeights.SemiBold : FontWeights.Normal));
                item.Child = itemRow;
                AutomationProperties.SetName(item, option.Value);
                var key = option.Key;
                Action choose = () =>
                {
                    popup.IsOpen = false;
                    if (key != selected) pick(key);
                };
                item.MouseEnter += (s, e) => item.Background = Theme.Brush(p.Hairline);
                item.MouseLeave += (s, e) => item.Background = Brushes.Transparent;
                item.MouseLeftButtonUp += (s, e) => choose();
                item.KeyDown += (s, e) => { if (e.Key == Key.Enter || e.Key == Key.Space) { choose(); e.Handled = true; } };
                list.Children.Add(item);
            }
            SizeChanged += (s, e) => list.MinWidth = ActualWidth - 10;
            MouseLeftButtonUp += (s, e) => Open();
            KeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter && e.Key != Key.Space && e.Key != Key.Down) return;
                Open();
                e.Handled = true;
            };
            GotKeyboardFocus += (s, e) => BorderBrush = Theme.Brush(p.AccentStrong);
            LostKeyboardFocus += (s, e) => BorderBrush = Theme.Brush(p.Hairline);
        }

        void Open()
        {
            popup.IsOpen = true;
            var first = ((StackPanel)((Border)popup.Child).Child).Children.OfType<UIElement>().FirstOrDefault();
            first?.Focus();
        }
    }

    /// <summary>Small on/off switch for settings rows.</summary>
    sealed class MiniSwitch : Grid
    {
        public event Action<bool> Toggled;
        readonly Border track;
        readonly Ellipse knob;
        bool on;

        public MiniSwitch(bool initial, string name)
        {
            Width = 44;
            Height = 24;
            Focusable = true;
            Cursor = Cursors.Hand;
            AutomationProperties.SetName(this, name);
            track = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1) };
            knob = new Ellipse { Width = 18, Height = 18, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(3, 0, 0, 0) };
            Children.Add(track);
            Children.Add(knob);
            Set(initial);
            MouseLeftButtonUp += (s, e) => Flip();
            KeyDown += (s, e) =>
            {
                if (e.Key != Key.Space && e.Key != Key.Enter) return;
                Flip();
                e.Handled = true;
            };
            GotKeyboardFocus += (s, e) => track.BorderBrush = Theme.Brush(Theme.P.AccentStrong);
            LostKeyboardFocus += (s, e) => Set(on);
        }

        void Flip()
        {
            Focus();
            Set(!on);
            Toggled?.Invoke(on);
        }

        public void Set(bool value)
        {
            on = value;
            var p = Theme.P;
            track.Background = on ? (Brush)Theme.AccentGradient() : Theme.Brush(Color.FromArgb(0x66, p.TrackOff.R, p.TrackOff.G, p.TrackOff.B));
            track.BorderBrush = on ? Brushes.Transparent : Theme.Brush(p.Hairline);
            knob.Margin = new Thickness(on ? 23 : 3, 0, 0, 0);
            AutomationProperties.SetItemStatus(this, on ? "on" : "off");
        }
    }

    /// <summary>Row of capsules where exactly one is selected, like a segmented picker.</summary>
    sealed class Segmented : StackPanel
    {
        public Segmented(IList<KeyValuePair<string, string>> options, string selected, Action<string> pick)
        {
            Orientation = Orientation.Horizontal;
            foreach (var option in options)
            {
                var isOn = option.Key == selected;
                var label = Theme.Text(option.Value, 12.5, isOn ? Theme.P.OnAccent : Theme.P.Ink, isOn ? FontWeights.SemiBold : FontWeights.Normal);
                label.TextWrapping = TextWrapping.NoWrap;
                var button = new PillButton(label, isOn, option.Value) { Margin = new Thickness(0, 0, 6, 0), MinHeight = 30, Padding = new Thickness(12, 4, 12, 4) };
                var key = option.Key;
                button.Clicked += () => pick(key);
                Children.Add(button);
            }
        }
    }

    static class Glyphs
    {
        static Path Stroked(string data, Color color, double thickness = 1.8) => new Path
        {
            Data = Geometry.Parse(data),
            Stroke = Theme.Brush(color),
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Width = 18,
            Height = 18,
            Stretch = Stretch.None,
        };

        public static UIElement Sliders(Color c)
        {
            var g = new Grid { Width = 18, Height = 18 };
            g.Children.Add(Stroked("M 1,4 L 17,4 M 1,9 L 17,9 M 1,14 L 17,14", c));
            g.Children.Add(new Path { Data = Geometry.Parse("M 12,4 m -2.6,0 a 2.6,2.6 0 1 0 5.2,0 a 2.6,2.6 0 1 0 -5.2,0 M 6,9 m -2.6,0 a 2.6,2.6 0 1 0 5.2,0 a 2.6,2.6 0 1 0 -5.2,0 M 11,14 m -2.6,0 a 2.6,2.6 0 1 0 5.2,0 a 2.6,2.6 0 1 0 -5.2,0"), Fill = Theme.Brush(c) });
            return g;
        }

        public static UIElement ThemeIcon(string mode, Color c)
        {
            var g = new Grid { Width = 18, Height = 18 };
            switch (mode)
            {
                case "light":
                    g.Children.Add(new Path { Data = Geometry.Parse("M 9,9 m -3.6,0 a 3.6,3.6 0 1 0 7.2,0 a 3.6,3.6 0 1 0 -7.2,0"), Fill = Theme.Brush(c) });
                    g.Children.Add(Stroked("M 9,1 L 9,2.8 M 9,15.2 L 9,17 M 1,9 L 2.8,9 M 15.2,9 L 17,9 M 3.3,3.3 L 4.6,4.6 M 13.4,13.4 L 14.7,14.7 M 3.3,14.7 L 4.6,13.4 M 13.4,4.6 L 14.7,3.3", c));
                    break;
                case "dark":
                    g.Children.Add(new Path { Data = Geometry.Parse("M 11.5,1.6 A 7.6,7.6 0 1 0 16.4,11.8 A 6,6 0 0 1 11.5,1.6 Z"), Fill = Theme.Brush(c) });
                    break;
                default:
                    g.Children.Add(Stroked("M 9,9 m -7,0 a 7,7 0 1 0 14,0 a 7,7 0 1 0 -14,0", c));
                    g.Children.Add(new Path { Data = Geometry.Parse("M 9,2 A 7,7 0 0 1 9,16 Z"), Fill = Theme.Brush(c) });
                    break;
            }
            return g;
        }

        /// <summary>Check mark drawn as a path, so it renders the same in every font.</summary>
        public static FrameworkElement Check(Color c, double size = 14)
        {
            var path = Stroked("M 2.5,8.5 L 6.5,12.5 L 15.5,3.5", c, 2.2);
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.HorizontalAlignment = HorizontalAlignment.Left;
            path.VerticalAlignment = VerticalAlignment.Center;
            return path;
        }

        /// <summary>Vertical line with two wings at the tip, same glyph as the rate tiles in the other apps.</summary>
        public static UIElement Arrow(bool up, Color c)
        {
            var data = up ? "M 7.5,14 L 7.5,1 M 2.4,6.1 L 7.5,1 L 12.6,6.1" : "M 7.5,1 L 7.5,14 M 2.4,8.9 L 7.5,14 L 12.6,8.9";
            var path = Stroked(data, c, 2);
            path.Width = 15;
            path.Height = 15;
            return path;
        }
    }
}
