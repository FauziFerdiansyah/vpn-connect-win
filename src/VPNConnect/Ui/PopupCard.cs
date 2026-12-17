using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using VPNConnect.Core;
using static VPNConnect.S;

namespace VPNConnect.Ui
{
    /// <summary>
    /// The shared popup look: a soft rounded card with the warm backdrop, a small badge top left, a round close
    /// button top right, a left-aligned title and description, optional content, and a wide white button with an arrow.
    /// The caller drops the card into a transparent borderless window frame with a drop shadow.
    /// </summary>
    sealed class PopupCard : Border
    {
        /// <summary>The wide white button at the bottom of the card.</summary>
        public sealed class Action
        {
            public string Title;
            public string Icon = "arrowright";
            public bool Enabled = true;
            public bool Busy;
            public System.Action Act;
        }

        /// <summary>The primary button, so callers can flip Enabled/Busy after building.</summary>
        public readonly Border Primary;
        /// <summary>The round close button, or null without one.</summary>
        public readonly Border CloseButton;

        public PopupCard(string badge, string badgeIcon, string title, string subtitle, UIElement content, Action primary, System.Action close)
        {
            var p = Theme.P;
            var dark = Theme.IsDark;
            var badgeInk = dark ? Color.FromRgb(0xFF, 0xD9, 0x8C) : Color.FromRgb(0x6B, 0x38, 0x05);
            var badgeBg = dark ? Color.FromArgb(0x38, p.Accent.R, p.Accent.G, p.Accent.B) : Color.FromRgb(0xFF, 0xE0, 0x9E);
            CornerRadius = new CornerRadius(30);
            BorderThickness = new Thickness(1);
            BorderBrush = Theme.Brush(dark ? Color.FromArgb(0x1A, 255, 255, 255) : Color.FromArgb(0xB3, 255, 255, 255));

            var grid = new Grid();
            var backdrop = new Backdrop();
            backdrop.Set(0.85, false, false);
            grid.Children.Add(backdrop);
            var stack = new StackPanel { Margin = new Thickness(22) };
            TextElement.SetFontFamily(stack, Theme.Font);
            TextElement.SetForeground(stack, Theme.Brush(p.Ink));

            var top = new DockPanel { Height = 36 };
            if (close != null)
            {
                var x = new Border
                {
                    Width = 36,
                    Height = 36,
                    CornerRadius = new CornerRadius(18),
                    Cursor = Cursors.Hand,
                    Focusable = true,
                    Background = Theme.Brush(dark ? Color.FromArgb(0x1F, 255, 255, 255) : Colors.White),
                };
                var xg = Glyphs.Icon("x", dark ? Color.FromArgb(0xC0, 255, 255, 255) : Color.FromArgb(0xC0, p.Ink.R, p.Ink.G, p.Ink.B), 13);
                xg.HorizontalAlignment = HorizontalAlignment.Center;
                xg.VerticalAlignment = VerticalAlignment.Center;
                x.Child = xg;
                DockPanel.SetDock(x, Dock.Right);
                Clickable(x, close);
                CloseButton = x;
                x.KeyDown += (s, e) => { if (e.Key == Key.Enter || e.Key == Key.Space) { close(); e.Handled = true; } };
                AutomationProperties.SetName(x, L("Tutup", "Close"));
                top.Children.Add(x);
            }
            if (badge != null)
            {
                var badgeRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                if (badgeIcon != null)
                {
                    var gi = Glyphs.Icon(badgeIcon, badgeInk, 12);
                    gi.Margin = new Thickness(0, 0, 5, 0);
                    badgeRow.Children.Add(gi);
                }
                var badgeText = Theme.Text(badge, 12.5, badgeInk, FontWeights.Medium);
                badgeText.VerticalAlignment = VerticalAlignment.Center;
                badgeRow.Children.Add(badgeText);
                var pill = new Border
                {
                    CornerRadius = new CornerRadius(13),
                    Padding = new Thickness(11, 5, 11, 5),
                    Background = Theme.Brush(badgeBg),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = badgeRow,
                };
                top.Children.Add(pill);
            }
            stack.Children.Add(top);

            var heading = Theme.Text(title, 21, p.Ink, FontWeights.SemiBold);
            heading.Margin = new Thickness(0, 14, 0, 0);
            stack.Children.Add(heading);
            if (subtitle != null)
            {
                var sub = Theme.Text(subtitle, 14, p.InkMuted);
                sub.TextWrapping = TextWrapping.Wrap;
                sub.Margin = new Thickness(0, 8, 0, 0);
                stack.Children.Add(sub);
            }
            if (content != null)
            {
                var host = new ContentControl { Content = content, Margin = new Thickness(0, 16, 0, 0) };
                stack.Children.Add(host);
            }
            if (primary != null)
            {
                Primary = PrimaryButton(primary);
                stack.Children.Add(Primary);
            }

            grid.Children.Add(stack);
            Child = grid;
            // A corner radius alone does not clip children; the backdrop must stay inside the card.
            SizeChanged += (s, e) => grid.Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), 30, 30);
        }

        /// <summary>
        /// Click on release, with the press marked handled and the mouse captured. The popup windows call DragMove on
        /// any unhandled press, and DragMove's move loop swallows the release, so an unhandled press never clicks.
        /// </summary>
        internal static void Clickable(UIElement element, System.Action act)
        {
            element.MouseLeftButtonDown += (s, e) =>
            {
                element.CaptureMouse();
                e.Handled = true;
            };
            element.MouseLeftButtonUp += (s, e) =>
            {
                if (!element.IsMouseCaptured) return;
                element.ReleaseMouseCapture();
                e.Handled = true;
                if (element.IsMouseOver && element.IsEnabled) act();
            };
        }

        static Border PrimaryButton(Action a)
        {
            var dark = Theme.IsDark;
            var ink = dark ? Colors.White : Color.FromRgb(0x1F, 0x14, 0x0A);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            if (a.Busy)
                row.Children.Add(new Spinner(16) { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            var label = Theme.Text(a.Title, 15, ink, FontWeights.Medium);
            label.VerticalAlignment = VerticalAlignment.Center;
            label.TextWrapping = TextWrapping.NoWrap;
            row.Children.Add(label);
            if (!a.Busy && a.Icon != null)
            {
                var gi = Glyphs.Icon(a.Icon, ink, 14);
                gi.Margin = new Thickness(10, 0, 0, 0);
                row.Children.Add(gi);
            }
            var button = new Border
            {
                Height = 50,
                CornerRadius = new CornerRadius(25),
                Margin = new Thickness(0, 18, 0, 0),
                Background = Theme.Brush(dark ? Color.FromArgb(0x24, 255, 255, 255) : Colors.White),
                Cursor = Cursors.Hand,
                Focusable = true,
                IsEnabled = a.Enabled,
                Child = row,
            };
            if (!dark) button.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 6, ShadowDepth = 2, Opacity = 0.08 };
            AutomationProperties.SetName(button, a.Title);
            KeyboardNavigation.SetIsTabStop(button, true);
            Clickable(button, () => a.Act?.Invoke());
            button.KeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter && e.Key != Key.Space) return;
                if (button.IsEnabled) a.Act?.Invoke();
                e.Handled = true;
            };
            button.MouseEnter += (s, e) => { if (button.IsEnabled) button.Opacity = 0.85; };
            button.MouseLeave += (s, e) => button.Opacity = button.IsEnabled ? 1 : 0.5;
            button.IsEnabledChanged += (s, e) => button.Opacity = button.IsEnabled ? 1 : 0.5;
            if (!a.Enabled) button.Opacity = 0.5;
            return button;
        }
    }
}
