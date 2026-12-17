using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using VPNConnect.Core;
using static VPNConnect.S;

namespace VPNConnect.Ui
{
    /// <summary>What the panel shows. VpnController provides the live values; the snapshot harness provides fixed ones.</summary>
    interface IVpnView
    {
        Phase Phase { get; }
        string FailMessage { get; }
        IList<RateSample> Samples { get; }
        ulong TotalDown { get; }
        ulong TotalUp { get; }
        DateTime? ConnectedAt { get; }
        string LocalIp { get; }
        string LastEvent { get; }
    }

    static class PhaseText
    {
        public static string Title(Phase p)
        {
            switch (p)
            {
                case Phase.Preparing: return L("Menyiapkan", "Preparing");
                case Phase.Connecting: return L("Menyambungkan", "Connecting");
                case Phase.Connected: return L("Tersambung", "Connected");
                case Phase.Reconnecting: return L("Menyambung ulang", "Reconnecting");
                case Phase.Disconnecting: return L("Memutuskan", "Disconnecting");
                case Phase.AuthFailed: return L("Login ditolak", "Login rejected");
                case Phase.Failed: return L("Gagal tersambung", "Connection failed");
                default: return L("Terputus", "Disconnected");
            }
        }

        public static bool IsOn(Phase p) => p == Phase.Preparing || p == Phase.Connecting || p == Phase.Connected || p == Phase.Reconnecting;
    }

    /// <summary>The tray panel: status, the connect switch, live traffic, session details. Same layout as the Mac menu bar panel.</summary>
    sealed class PanelView : Grid
    {
        public event Action Toggle;
        public event Action<bool> OpenSettings;
        /// <summary>Fired after the active profile changes so the session can reconnect to it.</summary>
        public event Action ProfileSwitched;

        readonly Backdrop backdrop = new Backdrop();
        readonly IVpnView vpn;
        TextBlock title, detail, hint, rxValue, rxUnit, txValue, txUnit, server, tunnel, totalDown, totalUp;
        PowerToggle toggle;
        Border updateHolder;
        InstallingOverlay installing;
        StackPanel content;
        HeaderLogo logo;
        TrafficChart chart;
        UIElement placeholder;
        TextBlock placeholderText;
        StackPanel rxBox, txBox;
        readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

        public PanelView(IVpnView vpn)
        {
            this.vpn = vpn;
            Width = 360;
            clock.Tick += (s, e) => UpdateDetail();
            Build();
        }

        public void Build()
        {
            Children.Clear();
            var p = Theme.P;
            Children.Add(backdrop);
            var root = new StackPanel { Margin = new Thickness(16) };
            TextElement.SetFontFamily(root, Theme.Font);

            var header = new DockPanel { LastChildFill = true };
            var sliders = (FrameworkElement)Glyphs.Sliders(p.Ink);
            sliders.HorizontalAlignment = HorizontalAlignment.Center;
            sliders.VerticalAlignment = VerticalAlignment.Center;
            // Square, so the capsule radius makes it a circle like the icon buttons in the other apps.
            var settingsButton = new PillButton(sliders, false, L("Pengaturan", "Settings")) { Width = 38, Height = 38, MinHeight = 0, Padding = new Thickness(0), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            settingsButton.Clicked += () => OpenSettings?.Invoke(false);
            var mode = AppSettings.Current.Theme;
            var themeLabel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            themeLabel.Children.Add(Glyphs.ThemeIcon(mode, p.Ink));
            var themeText = Theme.Text(mode == "light" ? L("Terang", "Light") : mode == "dark" ? L("Gelap", "Dark") : "Auto", 12.5, p.Ink, FontWeights.Medium);
            themeText.Margin = new Thickness(6, 0, 0, 0);
            themeText.VerticalAlignment = VerticalAlignment.Center;
            themeLabel.Children.Add(themeText);
            var themeButton = new PillButton(themeLabel, false, L("Tema: ", "Theme: ") + themeText.Text) { ToolTip = L("Ganti tema", "Change theme"), Height = 38, VerticalAlignment = VerticalAlignment.Center };
            themeButton.Clicked += () =>
            {
                var s = AppSettings.Current;
                s.Theme = s.Theme == "system" ? "light" : s.Theme == "light" ? "dark" : "system";
                s.Save();
            };
            DockPanel.SetDock(settingsButton, Dock.Right);
            DockPanel.SetDock(themeButton, Dock.Right);
            header.Children.Add(settingsButton);
            header.Children.Add(themeButton);
            var brand = new StackPanel { Orientation = Orientation.Horizontal };
            logo = new HeaderLogo(40);
            brand.Children.Add(logo);
            var name = Theme.Text("VPN Connect", 17, p.Ink, FontWeights.SemiBold);
            name.VerticalAlignment = VerticalAlignment.Center;
            name.Margin = new Thickness(8, 0, 0, 0);
            name.TextWrapping = TextWrapping.NoWrap;
            brand.Children.Add(name);
            header.Children.Add(brand);
            root.Children.Add(header);
            var profiles = AppSettings.Current.Profiles;
            if (profiles.Count > 1) root.Children.Add(ProfileSelector(profiles));
            updateHolder = new Border { Margin = new Thickness(0, 12, 0, 0), Visibility = Visibility.Collapsed };
            root.Children.Add(updateHolder);

            title = Theme.Text("", 30, p.Ink, FontWeights.Bold);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(0, 24, 0, 0);
            root.Children.Add(title);
            // Fixed height so the panel does not jump while the status line changes.
            detail = Theme.Text("", 13, p.InkMuted);
            detail.TextAlignment = TextAlignment.Center;
            detail.Height = 52;
            detail.Margin = new Thickness(8, 4, 8, 0);
            detail.TextTrimming = TextTrimming.CharacterEllipsis;
            Typography.SetNumeralAlignment(detail, FontNumeralAlignment.Tabular);
            root.Children.Add(detail);

            toggle = new PowerToggle { Margin = new Thickness(0, 12, 0, 0) };
            toggle.Clicked += () => Toggle?.Invoke();
            root.Children.Add(toggle);
            hint = Theme.Text("", 12, p.InkMuted);
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            hint.Margin = new Thickness(0, 12, 0, 0);
            root.Children.Add(hint);

            var traffic = new StackPanel();
            var tiles = new Grid { Margin = new Thickness(14, 0, 14, 12) };
            tiles.ColumnDefinitions.Add(new ColumnDefinition());
            tiles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            tiles.ColumnDefinitions.Add(new ColumnDefinition());
            var rx = RateTile(L("Unduh", "Download"), p.AccentStrong, false, out rxValue, out rxUnit, out rxBox);
            var tx = RateTile(L("Unggah", "Upload"), p.InkMuted, true, out txValue, out txUnit, out txBox);
            Grid.SetColumn(tx, 2);
            tiles.Children.Add(rx);
            tiles.Children.Add(tx);
            traffic.Children.Add(tiles);
            chart = new TrafficChart();
            traffic.Children.Add(chart);
            var empty = new StackPanel { Height = 96, Margin = new Thickness(20, 0, 20, 0) };
            empty.Children.Add(new Border { Height = 1, Background = Theme.Brush(p.Hairline), Margin = new Thickness(0, 30, 0, 12) });
            placeholderText = Theme.Text("", 12, p.InkMuted);
            placeholderText.TextAlignment = TextAlignment.Center;
            empty.Children.Add(placeholderText);
            placeholder = empty;
            traffic.Children.Add(empty);
            root.Children.Add(new Border { Margin = new Thickness(0, 20, 0, 0), Child = Theme.Glass(22, traffic, new Thickness(0, 14, 0, 14)) });

            var details = new StackPanel();
            server = Row(details, "Server");
            tunnel = Row(details, "IP tunnel");
            totalDown = Row(details, L("Total unduh", "Total download"));
            totalUp = Row(details, L("Total unggah", "Total upload"));
            root.Children.Add(new Border { Margin = new Thickness(0, 12, 0, 0), Child = Theme.Glass(22, details, new Thickness(16, 6, 16, 6)) });

            var log = PillButton.OfText(L("Log aplikasi", "App log"));
            log.Margin = new Thickness(0, 12, 0, 0);
            log.MinHeight = 40;
            log.Clicked += () => OpenSettings?.Invoke(true);
            root.Children.Add(log);

            Children.Add(root);
            content = root;
            installing = new InstallingOverlay();
            Children.Add(installing);
            Refresh(false);
        }

        /// <summary>Card under the header listing the active profile; opens a menu to switch. Only exists with 2+ profiles.</summary>
        FrameworkElement ProfileSelector(IList<VpnProfile> profiles)
        {
            var p = Theme.P;
            var settings = AppSettings.Current;
            var card = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = Theme.Brush(p.Field),
                BorderBrush = Theme.Brush(p.Hairline),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 12, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Focusable = true,
            };
            var row = new DockPanel();
            var chevron = new Path
            {
                Data = Geometry.Parse("M 2,5 L 7,10 L 12,5"),
                Stroke = Theme.Brush(p.AccentStrong),
                StrokeThickness = 2.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 15,
                Height = 15,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0),
            };
            DockPanel.SetDock(chevron, Dock.Right);
            row.Children.Add(chevron);
            var icon = new Grid { Width = 30, Height = 30, Margin = new Thickness(0, 0, 10, 0) };
            icon.Children.Add(new Border { CornerRadius = new CornerRadius(15), Background = Theme.Brush(Color.FromArgb(0x30, p.Accent.R, p.Accent.G, p.Accent.B)) });
            var iconGlyph = Glyphs.Icon("person", p.AccentStrong, 15);
            iconGlyph.HorizontalAlignment = HorizontalAlignment.Center;
            icon.Children.Add(iconGlyph);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var active = settings.ActiveProfile;
            texts.Children.Add(Theme.Text(active.DisplayName, 13.5, p.Ink, FontWeights.SemiBold));
            texts.Children.Add(Theme.Text(active.Subtitle, 11, p.InkMuted));
            row.Children.Add(texts);
            card.Child = row;
            AutomationProperties.SetName(card, L("Profil VPN", "VPN profile"));

            var list = new StackPanel { Margin = new Thickness(4) };
            var popup = new System.Windows.Controls.Primitives.Popup
            {
                PlacementTarget = card,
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
                    MinWidth = 300,
                    Child = list,
                },
            };
            foreach (var prof in profiles)
            {
                var isOn = prof.Id == settings.ActiveId;
                var item = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand, Focusable = true };
                var itemRow = new DockPanel();
                var check = new Border { Width = 22, Child = isOn ? Glyphs.Check(p.AccentStrong, 14) : null, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(check, Dock.Left);
                itemRow.Children.Add(check);
                var itemTexts = new StackPanel();
                itemTexts.Children.Add(Theme.Text(prof.DisplayName, 13.5, p.Ink, isOn ? FontWeights.SemiBold : FontWeights.Normal));
                itemTexts.Children.Add(Theme.Text(prof.Subtitle, 11, p.InkMuted));
                itemRow.Children.Add(itemTexts);
                item.Child = itemRow;
                AutomationProperties.SetName(item, prof.DisplayName);
                var id = prof.Id;
                item.MouseLeftButtonUp += (s, e) =>
                {
                    popup.IsOpen = false;
                    if (id == AppSettings.Current.ActiveId) return;
                    AppSettings.Current.SwitchProfile(id);
                    ProfileSwitched?.Invoke();
                };
                item.MouseEnter += (s, e) => item.Background = Theme.Brush(Color.FromArgb(0x14, p.Ink.R, p.Ink.G, p.Ink.B));
                item.MouseLeave += (s, e) => item.Background = Brushes.Transparent;
                item.GotKeyboardFocus += (s, e) => item.Background = Theme.Brush(Color.FromArgb(0x14, p.Ink.R, p.Ink.G, p.Ink.B));
                item.LostKeyboardFocus += (s, e) => item.Background = Brushes.Transparent;
                list.Children.Add(item);
            }
            card.MouseLeftButtonUp += (s, e) => popup.IsOpen = !popup.IsOpen;
            card.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter || e.Key == System.Windows.Input.Key.Space) popup.IsOpen = !popup.IsOpen; };
            return card;
        }

        static UIElement RateTile(string label, Color tint, bool up, out TextBlock value, out TextBlock unit, out StackPanel numbers)
        {
            var p = Theme.P;
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var circle = new Grid { Width = 34, Height = 34 };
            circle.Children.Add(new Border { CornerRadius = new CornerRadius(17), Background = Theme.Brush(Color.FromArgb((byte)(tint.A * 0.2), tint.R, tint.G, tint.B)) });
            var arrow = Glyphs.Arrow(up, tint);
            ((FrameworkElement)arrow).HorizontalAlignment = HorizontalAlignment.Center;
            ((FrameworkElement)arrow).VerticalAlignment = VerticalAlignment.Center;
            circle.Children.Add(arrow);
            row.Children.Add(circle);
            var text = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(Theme.Text(label, 11.5, p.InkMuted));
            numbers = new StackPanel { Orientation = Orientation.Horizontal };
            value = Theme.Text("0", 19, p.Ink, FontWeights.SemiBold);
            value.TextWrapping = TextWrapping.NoWrap;
            Typography.SetNumeralAlignment(value, FontNumeralAlignment.Tabular);
            unit = Theme.Text("B/s", 11.5, p.InkMuted);
            unit.VerticalAlignment = VerticalAlignment.Bottom;
            unit.Margin = new Thickness(4, 0, 0, 3);
            unit.TextWrapping = TextWrapping.NoWrap;
            numbers.Children.Add(value);
            numbers.Children.Add(unit);
            text.Children.Add(numbers);
            row.Children.Add(text);
            AutomationProperties.SetName(row, label);
            return new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = Theme.Brush(Color.FromArgb(0x0F, p.Ink.R, p.Ink.G, p.Ink.B)),
                BorderBrush = Theme.Brush(Color.FromArgb(0x14, p.Ink.R, p.Ink.G, p.Ink.B)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10),
                Child = row,
            };
        }

        static TextBlock Row(StackPanel parent, string label)
        {
            var p = Theme.P;
            var row = new DockPanel { Margin = new Thickness(0, 7, 0, 7) };
            var name = Theme.Text(label, 13, p.InkMuted);
            name.TextWrapping = TextWrapping.NoWrap;
            DockPanel.SetDock(name, Dock.Left);
            var value = Theme.Text("", 13, p.Ink, FontWeights.Medium);
            value.TextAlignment = TextAlignment.Right;
            value.TextTrimming = TextTrimming.CharacterEllipsis;
            value.TextWrapping = TextWrapping.NoWrap;
            value.Margin = new Thickness(12, 0, 0, 0);
            Typography.SetNumeralAlignment(value, FontNumeralAlignment.Tabular);
            row.Children.Add(name);
            row.Children.Add(value);
            parent.Children.Add(row);
            return value;
        }

        public void Refresh(bool animate = true)
        {
            var phase = vpn.Phase;
            var settings = AppSettings.Current;
            var isOn = PhaseText.IsOn(phase);
            var needsSetup = !phase.IsActive() && settings.Missing().Count > 0;
            backdrop.Set(phase == Phase.Connected ? 1 : isOn ? 0.7 : 0.45, phase == Phase.Connected, animate);
            title.Text = PhaseText.Title(phase);
            logo.Set(phase == Phase.Connected, animate);
            toggle.Set(isOn, phase.IsWorking());
            toggle.IsEnabled = phase != Phase.Disconnecting;
            hint.Text = isOn ? L("Klik untuk memutus", "Click to disconnect") : needsSetup ? L("Klik untuk membuka Pengaturan", "Click to open Settings") : L("Klik untuk menyambung", "Click to connect");

            var live = phase == Phase.Connected;
            var samples = vpn.Samples;
            var last = live && samples.Count > 0 ? samples[samples.Count - 1] : null;
            SetRate(rxValue, rxUnit, rxBox, last?.Down);
            SetRate(txValue, txUnit, txBox, last?.Up);
            var hasData = samples.Count > 0;
            chart.Visibility = hasData ? Visibility.Visible : Visibility.Collapsed;
            placeholder.Visibility = hasData ? Visibility.Collapsed : Visibility.Visible;
            placeholderText.Text = live ? L("Menunggu data lalu lintas pertama.", "Waiting for the first traffic data.") : L("Grafik lalu lintas terisi setelah VPN tersambung.", "The traffic chart fills in once the VPN is connected.");
            if (hasData) chart.Update(samples, live || phase == Phase.Reconnecting);

            server.Text = settings.Host.Trim().Length == 0 ? L("Belum diatur", "Not set") : settings.Host.Trim() + ":" + settings.Port;
            tunnel.Text = vpn.LocalIp ?? L("Belum ada", "None yet");
            totalDown.Text = Format.Bytes(vpn.TotalDown);
            totalUp.Text = Format.Bytes(vpn.TotalUp);
            UpdateDetail();
            if (live) clock.Start(); else clock.Stop();
            RefreshUpdate();
        }

        /// <summary>Card under the header while a newer version is available, downloading, or ready; overlay while installing.</summary>
        public void RefreshUpdate()
        {
            var updater = Updater.Shared;
            var show = updater.Release != null && (updater.State == UpdateState.Available || updater.State == UpdateState.Downloading || updater.State == UpdateState.Ready);
            updateHolder.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show)
            {
                if (updateHolder.Child == null) updateHolder.Child = new UpdateCard();
                ((UpdateCard)updateHolder.Child).Update();
            }
            var isInstalling = updater.State == UpdateState.Installing;
            if (isInstalling) installing.Show(updater.Release?.Version ?? ""); else installing.HideOverlay();
            content.Effect = isInstalling ? new System.Windows.Media.Effects.BlurEffect { Radius = 14 } : null;
        }

        public TrafficChart Chart => chart;

        static void SetRate(TextBlock value, TextBlock unit, StackPanel box, double? rate)
        {
            var parts = Format.Rate(rate ?? 0).Split(' ');
            value.Text = parts[0];
            unit.Text = parts.Length > 1 ? parts[1] : "";
            box.Opacity = rate == null ? 0.45 : 1;
        }

        void UpdateDetail()
        {
            var p = Theme.P;
            var settings = AppSettings.Current;
            detail.FontSize = 13;
            detail.Foreground = Theme.Brush(p.InkMuted);
            switch (vpn.Phase)
            {
                case Phase.Connected:
                    var seconds = (int)(DateTime.UtcNow - (vpn.ConnectedAt ?? DateTime.UtcNow)).TotalSeconds;
                    detail.Text = Format.Clock(seconds);
                    detail.FontSize = 20;
                    break;
                case Phase.Disconnected:
                    var missing = settings.Missing();
                    detail.Text = missing.Count == 0
                        ? L("Sakelar menyambungkan ke " + settings.Host.Trim() + ".", "The switch connects to " + settings.Host.Trim() + ".")
                        : L("Lengkapi Pengaturan dulu. Masih kurang: ", "Finish Settings first. Still missing: ") + string.Join(", ", missing.ToArray()) + ".";
                    break;
                case Phase.AuthFailed:
                    detail.Text = L("Server menolak login " + Supervision.MaxAuthFailures + " kali. Periksa nama pengguna, kata sandi, dan seed TOTP di Pengaturan.",
                                    "The server rejected the login " + Supervision.MaxAuthFailures + " times. Check username, password, and TOTP seed in Settings.");
                    detail.Foreground = Theme.Brush(p.Danger);
                    break;
                case Phase.Failed:
                    detail.Text = vpn.FailMessage ?? "";
                    detail.Foreground = Theme.Brush(p.Danger);
                    break;
                default:
                    detail.Text = vpn.LastEvent ?? L("Menyiapkan", "Preparing");
                    break;
            }
            detail.ToolTip = detail.Text.Length > 90 ? detail.Text : null;
        }
    }
}
