using System;
using System.Windows;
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
    /// Asks for the .vpnc passphrase in one field with a show/hide eye, styled like the rest of the app.
    /// Runs the slow key derivation off the UI thread.
    /// </summary>
    sealed class PassphraseDialog : Window
    {
        readonly PasswordBox hidden = new PasswordBox();
        readonly TextBox shown = new TextBox { Visibility = Visibility.Collapsed };
        readonly Border field;
        readonly TextBlock error, requirement, okLabel;
        readonly Path requirementIcon;
        readonly PillButton ok;
        readonly Spinner spinner = new Spinner(14) { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 8, 0) };
        readonly bool export;
        bool working;
        Border glassCard, progressCard;
        StackPanel buttonsRow, progressBody;
        public Func<string, string> Work;

        string Text => hidden.Visibility == Visibility.Visible ? hidden.Password : shown.Text;

        public PassphraseDialog(Window owner, bool export)
        {
            this.export = export;
            Owner = owner;
            Title = export ? L("Ekspor cadangan", "Export backup") : L("Impor cadangan", "Import backup");
            Width = 384;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            var p = Theme.P;

            var frame = new Grid { Margin = new Thickness(12), Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 4, Direction = 270, Opacity = 0.35 } };
            var backdrop = new Backdrop();
            backdrop.Set(0.8, false, false);
            frame.Children.Add(backdrop);
            frame.SizeChanged += (s, e) => frame.Clip = new RectangleGeometry(new Rect(0, 0, frame.ActualWidth, frame.ActualHeight), 20, 20);
            var stack = new StackPanel { Margin = new Thickness(24) };
            TextElement.SetFontFamily(stack, Theme.Font);

            // Same look as the "update complete" popup: snail on top, centered title, a glass card, centered buttons.
            var snail = new TurboSnail(88) { HorizontalAlignment = HorizontalAlignment.Center, Effect = new DropShadowEffect { Color = p.Accent, BlurRadius = 24, ShadowDepth = 0, Opacity = 0.4 } };
            stack.Children.Add(snail);
            var heading = Theme.Text(Title, 20, p.Ink, FontWeights.Bold);
            heading.HorizontalAlignment = HorizontalAlignment.Center;
            heading.Margin = new Thickness(0, 12, 0, 2);
            stack.Children.Add(heading);
            var sub = Theme.Text(export ? L("Kunci berkas .vpnc dengan kata sandi", "Lock the .vpnc file with a passphrase") : L("Buka berkas .vpnc dari perangkat lain", "Open a .vpnc file from another device"), 13, p.InkMuted, FontWeights.Medium);
            sub.HorizontalAlignment = HorizontalAlignment.Center;
            sub.TextAlignment = TextAlignment.Center;
            stack.Children.Add(sub);
            var card = new StackPanel();
            // Field: key glyph, the input, and an eye button that switches between hidden and visible text.
            var row = new DockPanel();
            var key = new Path { Data = Geometry.Parse("M 8,12 m -4,0 a 4,4 0 1 0 8,0 a 4,4 0 1 0 -8,0 M 12,12 L 21,12 M 18,12 L 18,15 M 15,12 L 15,14"), Stroke = Theme.Brush(p.InkMuted), StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 22, Height = 22, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(key, Dock.Left);
            row.Children.Add(key);
            var eye = new Path { Data = Geometry.Parse(EyeOpen), Stroke = Theme.Brush(p.InkMuted), StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 22, Height = 22 };
            var eyeButton = new Border { Child = eye, Background = Brushes.Transparent, Cursor = Cursors.Hand, Padding = new Thickness(6), Focusable = true, ToolTip = L("Tampilkan", "Show") };
            System.Windows.Automation.AutomationProperties.SetName(eyeButton, L("Tampilkan kata sandi", "Show passphrase"));
            DockPanel.SetDock(eyeButton, Dock.Right);
            row.Children.Add(eyeButton);
            var inputs = new Grid { VerticalAlignment = VerticalAlignment.Center };
            foreach (var box in new Control[] { hidden, shown })
            {
                box.Background = Brushes.Transparent;
                box.BorderThickness = new Thickness(0);
                box.Foreground = Theme.Brush(p.Ink);
                box.FontSize = 15;
                box.VerticalContentAlignment = VerticalAlignment.Center;
                inputs.Children.Add(box);
            }
            hidden.CaretBrush = Theme.Brush(p.Ink);
            shown.CaretBrush = Theme.Brush(p.Ink);
            shown.FontFamily = Theme.Mono;
            var placeholder = Theme.Text(export ? L("Buat kata sandi", "Create a passphrase") : L("Kata sandi berkas", "File passphrase"), 15, p.InkMuted);
            placeholder.IsHitTestVisible = false;
            placeholder.Margin = new Thickness(2, 0, 0, 0);
            placeholder.VerticalAlignment = VerticalAlignment.Center;
            inputs.Children.Add(placeholder);
            row.Children.Add(inputs);
            field = new Border { CornerRadius = new CornerRadius(12), Background = Theme.Brush(p.GlassTop), BorderBrush = Theme.Brush(p.Hairline), BorderThickness = new Thickness(1), Padding = new Thickness(14, 0, 8, 0), Height = 46, Margin = new Thickness(0, 0, 0, 10), Child = row };
            card.Children.Add(field);

            Action changed = () =>
            {
                placeholder.Visibility = Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                error.Visibility = Visibility.Collapsed;
                Validate();
            };
            hidden.PasswordChanged += (s, e) => changed();
            shown.TextChanged += (s, e) => changed();
            foreach (UIElement box in new UIElement[] { hidden, shown })
            {
                box.GotKeyboardFocus += (s, e) => { field.BorderBrush = Theme.AccentGradient(); field.BorderThickness = new Thickness(2); key.Stroke = Theme.Brush(p.AccentStrong); };
                box.LostKeyboardFocus += (s, e) => { field.BorderBrush = Theme.Brush(p.Hairline); field.BorderThickness = new Thickness(1); key.Stroke = Theme.Brush(p.InkMuted); };
            }
            Action toggle = () =>
            {
                var show = hidden.Visibility == Visibility.Visible;
                if (show) shown.Text = hidden.Password; else hidden.Password = shown.Text;
                hidden.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
                shown.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                eye.Data = Geometry.Parse(show ? EyeClosed : EyeOpen);
                eyeButton.ToolTip = show ? L("Sembunyikan", "Hide") : L("Tampilkan", "Show");
                if (show) { shown.Focus(); shown.CaretIndex = shown.Text.Length; } else hidden.Focus();
            };
            eyeButton.MouseLeftButtonUp += (s, e) => toggle();
            eyeButton.KeyDown += (s, e) => { if (e.Key == Key.Space || e.Key == Key.Enter) { toggle(); e.Handled = true; } };

            var hint = new DockPanel();
            requirementIcon = new Path { Width = 14, Height = 14, Margin = new Thickness(0, 1, 6, 0), VerticalAlignment = VerticalAlignment.Top, StrokeThickness = 1.6 };
            DockPanel.SetDock(requirementIcon, Dock.Left);
            if (export) hint.Children.Add(requirementIcon);
            else
            {
                var dot = new Ellipse { Width = 6, Height = 6, Fill = Theme.Brush(p.AccentStrong), Margin = new Thickness(0, 6, 8, 0), VerticalAlignment = VerticalAlignment.Top };
                DockPanel.SetDock(dot, Dock.Left);
                hint.Children.Add(dot);
            }
            requirement = Theme.Text(export
                ? L("Minimal " + Backup.MinPassphrase + " karakter. Catat kata sandinya; tanpa itu berkas tidak bisa dibuka.", "At least " + Backup.MinPassphrase + " characters. Write it down; the file cannot be opened without it.")
                : L("Pakai kata sandi yang dibuat saat ekspor. Pengaturan di PC ini akan diganti isi cadangan.", "Use the passphrase made when exporting. The settings on this PC will be replaced by the backup."), 12, p.InkMuted);
            hint.Children.Add(requirement);
            card.Children.Add(hint);
            var glass = Theme.Glass(16, card, new Thickness(14));
            glass.Margin = new Thickness(0, 14, 0, 0);
            stack.Children.Add(glass);
            glassCard = glass;
            progressBody = new StackPanel();
            progressCard = Theme.Glass(16, progressBody, new Thickness(16));
            progressCard.Margin = new Thickness(0, 14, 0, 0);
            progressCard.Visibility = Visibility.Collapsed;
            stack.Children.Add(progressCard);

            error = Theme.Text("", 12.5, p.Danger);
            error.Margin = new Thickness(0, 10, 0, 0);
            error.TextAlignment = TextAlignment.Center;
            error.Visibility = Visibility.Collapsed;
            stack.Children.Add(error);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) };
            var cancel = PillButton.OfText(L("Batal", "Cancel"));
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Clicked += () => { if (!working) DialogResult = false; };
            buttons.Children.Add(cancel);
            var okContent = new StackPanel { Orientation = Orientation.Horizontal };
            okContent.Children.Add(spinner);
            okLabel = Theme.Text(export ? L("Ekspor", "Export") : L("Impor", "Import"), 13, p.OnAccent, FontWeights.SemiBold);
            okLabel.TextWrapping = TextWrapping.NoWrap;
            okLabel.VerticalAlignment = VerticalAlignment.Center;
            okContent.Children.Add(okLabel);
            ok = new PillButton(okContent, true, okLabel.Text) { Padding = new Thickness(22, 6, 22, 6) };
            ok.Clicked += Run;
            buttons.Children.Add(ok);
            stack.Children.Add(buttons);
            buttonsRow = buttons;

            frame.Children.Add(stack);
            Content = frame;
            Opacity = AppSettings.Current.Opacity;
            Loaded += (s, e) => hidden.Focus();
            MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch (InvalidOperationException) { } };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && ok.IsEnabled) { Run(); e.Handled = true; }
                if (e.Key == Key.Escape && !working) DialogResult = false;
            };
            Validate();
        }

        const string EyeOpen = "M 2,12 C 5,6 19,6 22,12 C 19,18 5,18 2,12 Z M 12,12 m -3,0 a 3,3 0 1 0 6,0 a 3,3 0 1 0 -6,0";
        const string EyeClosed = "M 2,12 C 5,6 19,6 22,12 C 19,18 5,18 2,12 Z M 4,20 L 20,4";

        void Validate()
        {
            var p = Theme.P;
            var long_ = Text.Length >= Backup.MinPassphrase;
            ok.IsEnabled = !working && (export ? long_ : Text.Length > 0);
            requirementIcon.Data = Geometry.Parse(long_ ? "M 7,7 m -6,0 a 6,6 0 1 0 12,0 a 6,6 0 1 0 -12,0 M 4,7.2 L 6.2,9.4 L 10,5" : "M 7,7 m -6,0 a 6,6 0 1 0 12,0 a 6,6 0 1 0 -12,0");
            requirementIcon.Stroke = Theme.Brush(long_ ? p.AccentStrong : p.InkMuted);
        }

        async void Run()
        {
            if (!ok.IsEnabled || Work == null) return;
            var secret = Text;
            working = true;
            Validate();
            error.Visibility = Visibility.Collapsed;
            ShowProgress(false);
            // Keep the animation on screen long enough to read, even when the work is quick.
            var minimum = System.Threading.Tasks.Task.Delay(900);
            var problem = await System.Threading.Tasks.Task.Run(() => Work(secret));
            await minimum;
            working = false;
            if (problem == null)
            {
                ShowProgress(true);
                await System.Threading.Tasks.Task.Delay(1000);
                DialogResult = true;
                return;
            }
            progressCard.Visibility = Visibility.Collapsed;
            glassCard.Visibility = Visibility.Visible;
            buttonsRow.Visibility = Visibility.Visible;
            error.Text = problem;
            error.Visibility = Visibility.Visible;
            Validate();
        }

        /// <summary>The turbo snail racing a shimmering bar while working, then a check mark that pops in.</summary>
        void ShowProgress(bool done)
        {
            var p = Theme.P;
            glassCard.Visibility = Visibility.Collapsed;
            buttonsRow.Visibility = Visibility.Collapsed;
            progressCard.Visibility = Visibility.Visible;
            progressBody.Children.Clear();
            if (!done)
            {
                var track = new SnailTrack(34) { Margin = new Thickness(0, 6, 0, 10) };
                track.Set(null);
                progressBody.Children.Add(track);
                var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                row.Children.Add(new Spinner(14) { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(Theme.Text(export ? L("Mengenkripsi cadangan", "Encrypting the backup") : L("Membuka dan memeriksa cadangan", "Opening and checking the backup"), 13, p.InkMuted, FontWeights.Medium));
                progressBody.Children.Add(row);
                return;
            }
            var badge = new Grid { Width = 54, Height = 54, HorizontalAlignment = HorizontalAlignment.Center, RenderTransformOrigin = new Point(0.5, 0.5), Effect = new DropShadowEffect { Color = p.Accent, BlurRadius = 16, ShadowDepth = 0, Opacity = 0.45 } };
            var pop = new ScaleTransform(0.4, 0.4);
            badge.RenderTransform = pop;
            badge.Children.Add(new Ellipse { Fill = Theme.AccentGradient() });
            var tick = Glyphs.Check(Colors.White, 24);
            tick.HorizontalAlignment = HorizontalAlignment.Center;
            badge.Children.Add(tick);
            progressBody.Children.Add(badge);
            var label = Theme.Text(export ? L("Cadangan terkunci", "Backup locked") : L("Cadangan dipasang", "Backup restored"), 13.5, p.Ink, FontWeights.SemiBold);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.Margin = new Thickness(0, 10, 0, 0);
            progressBody.Children.Add(label);
            var spring = new System.Windows.Media.Animation.DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(500))
            { EasingFunction = new System.Windows.Media.Animation.BackEase { Amplitude = 0.5, EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } };
            if (Theme.ReduceMotion) { pop.ScaleX = pop.ScaleY = 1; }
            else
            {
                pop.BeginAnimation(ScaleTransform.ScaleXProperty, spring);
                pop.BeginAnimation(ScaleTransform.ScaleYProperty, spring);
            }
        }

        /// <summary>For the snapshot harness: the dialog's content without opening a window.</summary>
        internal static FrameworkElement ContentForSnapshot(bool export, int stage = 0)
        {
            var dialog = new PassphraseDialog(null, export);
            if (stage > 0) dialog.ShowProgress(stage == 2);
            var content = (FrameworkElement)dialog.Content;
            dialog.Content = null;
            return content;
        }
    }
}
