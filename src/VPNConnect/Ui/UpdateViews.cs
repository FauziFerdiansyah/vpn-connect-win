using System;
using System.Windows;
using System.Threading.Tasks;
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
            var band = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            band.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0));
            band.GradientStops.Add(new GradientStop(Color.FromArgb(0xB3, 255, 255, 255), 0.5));
            band.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
            band.Freeze();
            sweep = new Border { Background = band, HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = sweepMove, Visibility = Visibility.Collapsed };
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
                fill.Visibility = Visibility.Visible;
                fill.BeginAnimation(WidthProperty, null);
                fill.Width = width;
                sweep.Visibility = Visibility.Visible;
                sweep.Width = width * 0.35;
                sweepMove.BeginAnimation(TranslateTransform.XProperty, Theme.ReduceMotion ? null
                    : new DoubleAnimation(-width * 0.35, width, TimeSpan.FromSeconds(1.2)) { RepeatBehavior = RepeatBehavior.Forever });
                if (Theme.ReduceMotion || !IsLoaded) Move(snailMove, width - snailSize, TimeSpan.Zero, ease);
                else
                {
                    // Laps: the snail races to the finish, fading in at the start and out at the end of each run.
                    snailMove.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, width - snailSize, TimeSpan.FromSeconds(1.5))
                    { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, RepeatBehavior = RepeatBehavior.Forever });
                    var fade = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(1.5), RepeatBehavior = RepeatBehavior.Forever };
                    fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)));
                    fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromPercent(0.12)));
                    fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromPercent(0.88)));
                    fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)));
                    snail.BeginAnimation(OpacityProperty, fade);
                }
                return;
            }
            sweepMove.BeginAnimation(TranslateTransform.XProperty, null);
            snail.BeginAnimation(OpacityProperty, null);
            snail.Opacity = 1;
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

    /// <summary>Spinning accent arc for steps without a percentage.</summary>
    sealed class Spinner : Grid
    {
        public Spinner(double size)
        {
            Width = size;
            Height = size;
            var p = Theme.P;
            var r = size / 2 - size / 12;
            var c = size / 2;
            Func<double, Point> at = deg => new Point(c + r * Math.Sin(deg * Math.PI / 180), c - r * Math.Cos(deg * Math.PI / 180));
            var arc = new PathFigure(at(20), new[] { new ArcSegment(at(290), new Size(r, r), 0, true, SweepDirection.Clockwise, true) }, false);
            var brush = new LinearGradientBrush(Color.FromArgb(0x30, p.Accent.R, p.Accent.G, p.Accent.B), p.AccentEnd, 0);
            var spin = new RotateTransform(0, c, c);
            Children.Add(new System.Windows.Shapes.Path
            {
                Data = new PathGeometry(new[] { arc }),
                Stroke = brush,
                StrokeThickness = Math.Max(2, size / 7),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = spin,
            });
            AutomationPropertiesHelper.Name(this, L("Memuat", "Loading"));
            if (!Theme.ReduceMotion) spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.85)) { RepeatBehavior = RepeatBehavior.Forever });
        }
    }

    static class AutomationPropertiesHelper
    {
        public static void Name(DependencyObject d, string name) => System.Windows.Automation.AutomationProperties.SetName(d, name);
    }

    /// <summary>Panel card for a newer version: offer, live download with percentage, verification, then install.</summary>
    sealed class UpdateCard : Border
    {
        readonly TextBlock title, detail, percent;
        readonly PillButton action;
        readonly Spinner spinner = new Spinner(22) { Visibility = Visibility.Collapsed };
        readonly System.Windows.Shapes.Path check;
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
                else ConfirmUpdateWindow.Ask(Updater.Shared.Release?.Version ?? "", () => Updater.Shared.UpdateNow());
            };
            check = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 12,1 A 11,11 0 1 1 11.99,1 Z M 6.5,12.5 L 10.5,16.2 L 17.5,8.5"),
                Stroke = Theme.Brush(p.AccentStrong),
                StrokeThickness = 2.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 24,
                Height = 24,
                Visibility = Visibility.Collapsed,
            };
            right.Children.Add(percent);
            right.Children.Add(action);
            right.Children.Add(spinner);
            right.Children.Add(check);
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
            percent.Visibility = downloading && !u.Verifying && !u.DownloadDone && u.Progress != null ? Visibility.Visible : Visibility.Collapsed;
            spinner.Visibility = downloading && u.Verifying ? Visibility.Visible : Visibility.Collapsed;
            check.Visibility = downloading && u.DownloadDone ? Visibility.Visible : Visibility.Collapsed;
            if (downloading)
            {
                track.Set(u.Verifying ? null : u.DownloadDone ? 1 : u.Progress);
                percent.Text = u.Progress.HasValue ? (int)Math.Round(u.Progress.Value * 100) + "%" : "";
                if (u.DownloadDone)
                {
                    title.Text = L("Unduhan selesai", "Download complete");
                    detail.Text = Format.Bytes((ulong)Math.Max(u.TotalBytes, u.ReceivedBytes));
                    return;
                }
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

    /// <summary>Popup shown once after the app starts on a newer version: what changed.</summary>
    sealed class UpdatedWindow : Window
    {
        static UpdatedWindow open;
        readonly StackPanel list = new StackPanel();
        readonly Border listCard;
        readonly Spinner waiting = new Spinner(18) { Margin = new Thickness(0, 6, 0, 6) };

        UpdatedWindow(string version)
        {
            var p = Theme.P;
            Title = L("Berhasil diperbarui ke versi ", "Updated to version ") + version;
            Width = 360;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            using (var icon = typeof(UpdatedWindow).Assembly.GetManifestResourceStream("app.ico"))
                Icon = System.Windows.Media.Imaging.BitmapFrame.Create(icon, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);

            var frame = new Grid { Margin = new Thickness(12) };
            frame.Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 4, Direction = 270, Opacity = 0.35 };
            var inner = new StackPanel();
            inner.Children.Add(Theme.Text(L("Yang baru", "What's new"), 11.5, p.InkMuted, FontWeights.SemiBold));
            inner.Children.Add(list);
            listCard = Theme.Glass(16, inner, new Thickness(14));
            listCard.Visibility = Visibility.Collapsed;
            var body = new Grid();
            body.Children.Add(listCard);
            waiting.HorizontalAlignment = HorizontalAlignment.Left;
            body.Children.Add(waiting);
            frame.Children.Add(new PopupCard(
                L("Versi " + version, "Version " + version), "sparkle",
                L("Berhasil diperbarui", "Update complete"),
                L("Pengaturan dan akun kamu tetap seperti sebelumnya.", "Your settings and account are unchanged."),
                body,
                new PopupCard.Action { Title = L("Lanjutkan", "Continue"), Act = Close },
                Close));
            Content = frame;
            MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch (InvalidOperationException) { } };
            PreviewKeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape || e.Key == System.Windows.Input.Key.Enter) Close(); };
            Closed += (s, e) =>
            {
                open = null;
                Updater.Shared.DismissUpdated();
            };
            Opacity = AppSettings.Current.Opacity;
        }

        void SetHighlights(string[] highlights)
        {
            var p = Theme.P;
            list.Children.Clear();
            foreach (var line in highlights)
            {
                var item = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
                var check = Glyphs.Icon("checkcircle", p.AccentStrong, 13);
                check.Margin = new Thickness(0, 2, 8, 0);
                check.VerticalAlignment = VerticalAlignment.Top;
                DockPanel.SetDock(check, Dock.Left);
                item.Children.Add(check);
                item.Children.Add(Theme.Text(Updates.Localized(line, !S.English), 13, p.Ink));
                list.Children.Add(item);
            }
            listCard.Visibility = highlights.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            waiting.Visibility = highlights.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>For the snapshot harness: the popup's content without opening a window.</summary>
        internal static FrameworkElement ContentForSnapshot(string version, string[] highlights)
        {
            var window = new UpdatedWindow(version);
            window.SetHighlights(highlights);
            var content = (FrameworkElement)window.Content;
            window.Content = null;
            return content;
        }

        /// <summary>Opens the popup, or refreshes it when the highlights arrive from GitHub.</summary>
        public static void ShowOrUpdate()
        {
            var updater = Updater.Shared;
            if (updater.JustUpdatedVersion == null) return;
            if (open == null)
            {
                open = new UpdatedWindow(updater.JustUpdatedVersion);
                open.Show();
                open.Activate();
            }
            open.SetHighlights(updater.JustUpdatedHighlights);
        }
    }

    /// <summary>Covers the panel between "Install" and the restart.</summary>
    sealed class InstallingOverlay : Grid
    {
        readonly Grid holder = new Grid();
        readonly ScaleTransform pop = new ScaleTransform(0.6, 0.6);

        public InstallingOverlay()
        {
            var p = Theme.P;
            Background = Theme.Brush(Color.FromArgb(0xB8, p.BgTop.R, p.BgTop.G, p.BgTop.B));
            Visibility = Visibility.Collapsed;
            holder.RenderTransformOrigin = new Point(0.5, 0.5);
            holder.RenderTransform = pop;
            Children.Add(holder);
        }

        void Build(string version)
        {
            var p = Theme.P;
            var content = new StackPanel();
            var installTrack = new SnailTrack(30) { Margin = new Thickness(0, 4, 0, 10) };
            installTrack.Set(null);
            content.Children.Add(installTrack);
            var bar = new StackPanel { Orientation = Orientation.Horizontal };
            bar.Children.Add(new Spinner(14) { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            bar.Children.Add(Theme.Text(L("Mengganti app", "Replacing the app"), 12.5, p.InkMuted, FontWeights.Medium));
            content.Children.Add(bar);
            var card = new PopupCard(
                L("Versi " + version, "Version " + version), "download",
                L("Memasang pembaruan terbaru", "Installing the latest update"),
                L("Windows meminta izin sekali, lalu app dibuka ulang otomatis dan VPN tersambung lagi.", "Windows asks for permission once, then the app restarts by itself and the VPN reconnects."),
                content, null, null)
            {
                Width = 320,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 4, Direction = 270, Opacity = 0.35 },
            };
            holder.Children.Clear();
            holder.Children.Add(card);
        }

        public void Show(string version)
        {
            Build(version);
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

    /// <summary>The release history, opened from the Changelog section at the bottom of Settings.</summary>
    sealed class ChangelogWindow : Window
    {
        static ChangelogWindow open;

        ChangelogWindow(string version)
        {
            var p = Theme.P;
            Title = L("Catatan perubahan", "Changelog");
            Width = 400;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ShowInTaskbar = false;
            Owner = Application.Current != null ? Application.Current.MainWindow : null;
            using (var icon = typeof(ChangelogWindow).Assembly.GetManifestResourceStream("app.ico"))
                Icon = System.Windows.Media.Imaging.BitmapFrame.Create(icon, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);

            var entries = new StackPanel();
            foreach (var entry in Changelog.Entries)
            {
                entries.Children.Add(Theme.Text("v" + entry.Version, 13, p.Ink, FontWeights.SemiBold));
                foreach (var line in entry.Lines(S.English))
                {
                    var item = new DockPanel { Margin = new Thickness(0, 5, 0, 0) };
                    var check = Glyphs.Icon("checkcircle", p.AccentStrong, 12);
                    check.Margin = new Thickness(0, 2, 8, 0);
                    check.VerticalAlignment = VerticalAlignment.Top;
                    DockPanel.SetDock(check, Dock.Left);
                    item.Children.Add(check);
                    item.Children.Add(Theme.Text(line, 12.5, p.Ink));
                    entries.Children.Add(item);
                }
                entries.Children.Add(new Border { Height = 12 });
            }
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 380, Content = entries };
            var frame = new Grid { Margin = new Thickness(12) };
            frame.Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 4, Direction = 270, Opacity = 0.35 };
            frame.Children.Add(new PopupCard(
                L("Versi " + version, "Version " + version), "sparkle",
                L("Yang baru", "What's new"), null,
                Theme.Glass(16, scroll, new Thickness(14)),
                new PopupCard.Action { Title = L("Tutup", "Close"), Act = Close },
                Close));
            Content = frame;
            MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch (InvalidOperationException) { } };
            PreviewKeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape || e.Key == System.Windows.Input.Key.Enter) Close(); };
            Closed += (s, e) => open = null;
            Opacity = AppSettings.Current.Opacity;
        }

        /// <summary>For the snapshot harness: the popup's content without opening a window.</summary>
        internal static FrameworkElement ContentForSnapshot(string version)
        {
            var window = new ChangelogWindow(version);
            var content = (FrameworkElement)window.Content;
            window.Content = null;
            return content;
        }

        public static void ShowPopup(string version)
        {
            if (open == null) open = new ChangelogWindow(version);
            open.Show();
            open.Activate();
        }
    }

    /// <summary>Asks once before an update starts downloading and installing.</summary>
    sealed class ConfirmUpdateWindow : Window
    {
        static ConfirmUpdateWindow open;
        internal PopupCard Card;

        ConfirmUpdateWindow(string version, Func<Task> act)
        {
            var p = Theme.P;
            Title = L("Perbarui ke versi ", "Update to version ") + version;
            Width = 360;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ShowInTaskbar = false;
            using (var icon = typeof(ConfirmUpdateWindow).Assembly.GetManifestResourceStream("app.ico"))
                Icon = System.Windows.Media.Imaging.BitmapFrame.Create(icon, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            var frame = new Grid { Margin = new Thickness(12) };
            frame.Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 4, Direction = 270, Opacity = 0.35 };
            frame.Children.Add(Card = new PopupCard(
                L("Versi " + version, "Version " + version), "download",
                L("Perbarui ke versi " + version + "?", "Update to version " + version + "?"),
                L("Versi baru diunduh, diperiksa keamanannya, lalu dipasang. Windows meminta izin sekali, lalu app dibuka ulang otomatis dan VPN tersambung lagi.", "The new version is downloaded, verified, then installed. Windows asks for permission once, then the app restarts by itself and the VPN reconnects."),
                null,
                new PopupCard.Action { Title = L("Perbarui", "Update"), Icon = "download", Act = async () => { Close(); await act(); } },
                Close));
            Content = frame;
            MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch (InvalidOperationException) { } };
            PreviewKeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
            Closed += (s, e) => open = null;
            Opacity = AppSettings.Current.Opacity;
        }

        /// <summary>Shows the confirm popup, then runs the update if accepted.</summary>
        public static ConfirmUpdateWindow Ask(string version, Func<Task> act)
        {
            if (open == null) open = new ConfirmUpdateWindow(version, act);
            open.Show();
            open.Activate();
            return open;
        }
    }
}
