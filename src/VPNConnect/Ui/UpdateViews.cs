using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using VPNConnect.Core;
using static VPNConnect.S;

namespace VPNConnect.Ui
{
    /// <summary>The animated turbo snail at any size, running while visible.</summary>
    sealed class TurboSnail : Image
    {
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.041) };
        readonly DateTime started = DateTime.UtcNow;

        public TurboSnail(double size)
        {
            Width = size;
            Height = size;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            timer.Tick += (s, e) => Advance();
            IsVisibleChanged += (s, e) => { if (IsVisible && !Theme.ReduceMotion) timer.Start(); else timer.Stop(); };
            Unloaded += (s, e) => timer.Stop();
            Advance();
        }

        void Advance()
        {
            var frames = HeaderLogo.Frames;
            if (frames.Length == 0)
            {
                Source = Theme.Snail;
                return;
            }
            Source = frames[Theme.ReduceMotion ? 0 : (int)((DateTime.UtcNow - started).TotalSeconds / 0.041) % frames.Length];
        }
    }

    /// <summary>A progress track the turbo snail races along. Without a value it shows a sweeping shimmer.</summary>
    sealed class SnailTrack : Grid
    {
        readonly Border fill, sweep;
        readonly TurboSnail snail;
        readonly TranslateTransform snailMove = new TranslateTransform();
        readonly TranslateTransform sweepMove = new TranslateTransform();
        readonly double snailSize;
        double? progress = 0;

        public SnailTrack(double snailSize = 30)
        {
            this.snailSize = snailSize;
            var p = Theme.P;
            Height = snailSize * 0.62 + 8;
            var track = new Grid { Height = 8, VerticalAlignment = VerticalAlignment.Bottom, ClipToBounds = true };
            track.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = Theme.Brush(p.Hairline) });
            fill = new Border
            {
                CornerRadius = new CornerRadius(4),
                Background = Theme.AccentGradient(),
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 8,
                Effect = new DropShadowEffect { Color = p.Accent, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.5 },
            };
            track.Children.Add(fill);
            sweep = new Border { CornerRadius = new CornerRadius(4), Background = Theme.AccentGradient(), HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = sweepMove, Visibility = Visibility.Collapsed };
            track.Children.Add(sweep);
            track.SizeChanged += (s, e) => track.Clip = new RectangleGeometry(new Rect(0, 0, track.ActualWidth, track.ActualHeight), 4, 4);
            Children.Add(track);
            snail = new TurboSnail(snailSize) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, RenderTransform = snailMove };
            if (snailSize > 0) Children.Add(snail);
            SizeChanged += (s, e) => Layout(false);
        }

        public void Set(double? value)
        {
            var wasIndeterminate = progress == null;
            progress = value;
            Layout(!wasIndeterminate && value != null && !Theme.ReduceMotion);
        }

        void Layout(bool animate)
        {
            var width = ActualWidth;
            if (width <= 0) return;
            var duration = TimeSpan.FromMilliseconds(animate ? 300 : 0);
            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            if (progress == null)
            {
                fill.Visibility = Visibility.Collapsed;
                sweep.Visibility = Visibility.Visible;
                sweep.Width = width * 0.32;
                sweepMove.BeginAnimation(TranslateTransform.XProperty, Theme.ReduceMotion ? null
                    : new DoubleAnimation(-width * 0.32, width, TimeSpan.FromSeconds(1.4)) { RepeatBehavior = RepeatBehavior.Forever });
                Move(snailMove, (width - snailSize) / 2, animate ? TimeSpan.FromMilliseconds(300) : TimeSpan.Zero, ease);
                return;
            }
            sweepMove.BeginAnimation(TranslateTransform.XProperty, null);
            sweep.Visibility = Visibility.Collapsed;
            fill.Visibility = Visibility.Visible;
            var fraction = Math.Min(Math.Max(progress.Value, 0), 1);
            if (animate) fill.BeginAnimation(WidthProperty, new DoubleAnimation(Math.Max(8, width * fraction), duration) { EasingFunction = ease });
            else
            {
                fill.BeginAnimation(WidthProperty, null);
                fill.Width = Math.Max(8, width * fraction);
            }
            Move(snailMove, (width - snailSize) * fraction, duration, ease);
        }

        /// <summary>Animates, or jumps straight there for a zero duration (also keeps still renders correct).</summary>
        static void Move(TranslateTransform t, double x, TimeSpan duration, IEasingFunction ease)
        {
            if (duration > TimeSpan.Zero)
            {
                t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, duration) { EasingFunction = ease });
                return;
            }
            t.BeginAnimation(TranslateTransform.XProperty, null);
            t.X = x;
        }
    }

    /// <summary>Panel card for a newer version: offer, live download with percentage, verification, then install.</summary>
    sealed class UpdateCard : Border
    {
        readonly TextBlock title, detail, percent;
        readonly PillButton action;
        readonly TurboSnail icon = new TurboSnail(38) { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly SnailTrack track = new SnailTrack(30) { Margin = new Thickness(0, 10, 0, 0) };

        public UpdateCard()
        {
            var p = Theme.P;
            CornerRadius = new CornerRadius(18);
            Background = Theme.Vertical(p.GlassTop, p.GlassBottom);
            BorderBrush = Theme.Vertical(p.EdgeHigh, p.EdgeLow);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(14, 12, 12, 12);
            var stack = new StackPanel();
            var row = new DockPanel();
            var right = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            percent = Theme.Text("", 22, p.AccentStrong, FontWeights.Bold);
            percent.TextWrapping = TextWrapping.NoWrap;
            Typography.SetNumeralAlignment(percent, FontNumeralAlignment.Tabular);
            action = PillButton.OfText(L("Perbarui", "Update"), true);
            action.Clicked += async () =>
            {
                if (Updater.Shared.State == UpdateState.Ready) Updater.Shared.Install();
                else await Updater.Shared.UpdateNow();
            };
            right.Children.Add(percent);
            right.Children.Add(action);
            DockPanel.SetDock(right, Dock.Right);
            row.Children.Add(right);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            title = Theme.Text("", 13, p.Ink, FontWeights.SemiBold);
            detail = Theme.Text("", 11.5, p.InkMuted);
            Typography.SetNumeralAlignment(detail, FontNumeralAlignment.Tabular);
            text.Children.Add(title);
            text.Children.Add(detail);
            row.Children.Add(text);
            stack.Children.Add(row);
            stack.Children.Add(track);
            Child = stack;
        }

        public void Update()
        {
            var u = Updater.Shared;
            var version = u.Release?.Version ?? "";
            var downloading = u.State == UpdateState.Downloading;
            track.Visibility = downloading ? Visibility.Visible : Visibility.Collapsed;
            icon.Visibility = downloading ? Visibility.Collapsed : Visibility.Visible;
            action.Visibility = downloading ? Visibility.Collapsed : Visibility.Visible;
            percent.Visibility = downloading && !u.Verifying && u.Progress != null ? Visibility.Visible : Visibility.Collapsed;
            if (downloading)
            {
                track.Set(u.Verifying ? null : u.Progress);
                percent.Text = u.Progress.HasValue ? (int)Math.Round(u.Progress.Value * 100) + "%" : "";
                title.Text = u.Verifying ? L("Memeriksa keamanan unduhan", "Checking the download") : L("Mengunduh versi " + version, "Downloading version " + version);
                detail.Text = u.Verifying ? L("Hash SHA-256 dari GitHub", "SHA-256 hash from GitHub")
                    : u.TotalBytes > 0 ? Format.Bytes((ulong)u.ReceivedBytes) + " / " + Format.Bytes((ulong)u.TotalBytes) : Format.Bytes((ulong)Math.Max(u.ReceivedBytes, 0));
                return;
            }
            var ready = u.State == UpdateState.Ready;
            ((TextBlock)action.Child).Text = ready ? L("Pasang", "Install") : L("Perbarui", "Update");
            title.Text = ready ? L("Versi " + version + " siap dipasang", "Version " + version + " is ready") : L("Versi " + version + " tersedia", "Version " + version + " available");
            detail.Text = u.Error ?? (ready ? L("App dibuka ulang sendiri, lalu VPN tersambung lagi.", "The app restarts by itself, then the VPN reconnects.") : L("Tanpa instal ulang manual", "No manual reinstall needed"));
        }
    }

    /// <summary>Covers the panel between "Install" and the restart.</summary>
    sealed class InstallingOverlay : Grid
    {
        readonly TextBlock title;
        readonly ScaleTransform pop = new ScaleTransform(0.6, 0.6);

        public InstallingOverlay()
        {
            var p = Theme.P;
            Background = Theme.Brush(Color.FromArgb(0xB8, p.BgTop.R, p.BgTop.G, p.BgTop.B));
            Visibility = Visibility.Collapsed;
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(24) };
            var snail = new TurboSnail(110) { RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = pop, Effect = new DropShadowEffect { Color = p.Accent, BlurRadius = 30, ShadowDepth = 0, Opacity = 0.45 } };
            stack.Children.Add(snail);
            title = Theme.Text("", 19, p.Ink, FontWeights.Bold);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(0, 14, 0, 12);
            stack.Children.Add(title);
            stack.Children.Add(new SnailTrack(0) { Width = 200 });
            var caption = Theme.Text(L("Windows meminta izin sekali, lalu app dibuka ulang otomatis dan VPN tersambung lagi.", "Windows asks for permission once, then the app restarts by itself and the VPN reconnects."), 12.5, p.InkMuted);
            caption.TextAlignment = TextAlignment.Center;
            caption.Margin = new Thickness(0, 12, 0, 0);
            caption.MaxWidth = 260;
            stack.Children.Add(caption);
            Children.Add(stack);
        }

        public void Show(string version)
        {
            title.Text = L("Memasang versi " + version, "Installing version " + version);
            if (Visibility == Visibility.Visible) return;
            Visibility = Visibility.Visible;
            if (Theme.ReduceMotion || !IsLoaded)
            {
                pop.ScaleX = pop.ScaleY = 1;
                return;
            }
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)));
            var spring = new DoubleAnimation(0.6, 1, TimeSpan.FromMilliseconds(550)) { EasingFunction = new BackEase { Amplitude = 0.35, EasingMode = EasingMode.EaseOut } };
            pop.BeginAnimation(ScaleTransform.ScaleXProperty, spring);
            pop.BeginAnimation(ScaleTransform.ScaleYProperty, spring);
        }

        public void HideOverlay() => Visibility = Visibility.Collapsed;
    }
}
