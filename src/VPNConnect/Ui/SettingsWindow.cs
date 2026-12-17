using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using VPNConnect.Core;
using static VPNConnect.S;

namespace VPNConnect.Ui
{
    /// <summary>The app window: server, account, behavior, appearance, and the log. Closing it keeps the VPN running.</summary>
    sealed class SettingsWindow : Window
    {
        public event Action QuitRequested;
        readonly Grid root = new Grid();
        readonly Backdrop backdrop = new Backdrop();
        ScrollViewer scroller;
        StackPanel setupHolder;
        TextBox logBox;
        TextBlock codeText;
        FrameworkElement logSection;
        readonly DispatcherTimer saveSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        readonly DispatcherTimer ticker = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

        AppSettings Settings => AppSettings.Current;

        public SettingsWindow()
        {
            Title = "VPN Connect";
            Width = 600;
            Height = 760;
            MinWidth = 520;
            MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            using (var icon = typeof(SettingsWindow).Assembly.GetManifestResourceStream("app.ico"))
                Icon = System.Windows.Media.Imaging.BitmapFrame.Create(icon, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            Content = root;
            saveSoon.Tick += (s, e) =>
            {
                saveSoon.Stop();
                Settings.Save();
            };
            ticker.Tick += (s, e) => UpdateCode();
            IsVisibleChanged += (s, e) => { if (IsVisible) ticker.Start(); else ticker.Stop(); };
            Closing += (s, e) =>
            {
                if (saveSoon.IsEnabled)
                {
                    saveSoon.Stop();
                    Settings.Save();
                }
            };
            VpnController.Shared.Logged += line => { if (logBox != null) AppendLog(line); };
            VpnController.Shared.LogCleared += RenderLog;
            // The backdrop drifts while the VPN is connected, matching the tray panel; the bitmap cache
            // only helps while it is still, so swap it out when motion starts.
            VpnController.Shared.Changed += () => Dispatcher.BeginInvoke(new Action(SyncBackdrop));
            Build();
        }

        public void ApplyOpacity() => Opacity = Settings.Opacity;

        public void Build()
        {
            var hadContent = root.Children.Count > 0;
            var offset = scroller?.VerticalOffset ?? 0;
            root.Children.Clear();
            // Clear the cached bitmap first so theme switches repaint the backdrop immediately.
            backdrop.CacheMode = null;
            root.Children.Add(backdrop);
            SyncBackdrop();
            var p = Theme.P;
            var stack = new StackPanel { Margin = new Thickness(20), MaxWidth = 640 };
            TextElement.SetFontFamily(stack, Theme.Font);
            TextElement.SetForeground(stack, Theme.Brush(p.Ink));

            var titleBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 18) };
            titleBar.Children.Add(new Image { Source = Theme.Snail, Width = 42, Height = 42 });
            var heading = Theme.Text(L("Pengaturan", "Settings"), 24, p.Ink, FontWeights.Bold);
            heading.VerticalAlignment = VerticalAlignment.Center;
            heading.Margin = new Thickness(12, 0, 0, 0);
            titleBar.Children.Add(heading);
            stack.Children.Add(titleBar);

            setupHolder = new StackPanel();
            stack.Children.Add(setupHolder);
            RefreshSetup();

            stack.Children.Add(Section(L("Profil", "Profile"), ProfileSection(), "person"));
            stack.Children.Add(Section(L("Bahasa", "Language"), LanguageSection(), "globe"));
            stack.Children.Add(Section("Server", ServerSection(), "server"));
            stack.Children.Add(Section(L("Akun", "Account"), AccountSection(), "person"));
            stack.Children.Add(Section(L("Perilaku", "Behavior"), BehaviorSection(), "gear"));
            stack.Children.Add(Section(L("Cadangan", "Backup"), BackupSection(), "drive"));
            stack.Children.Add(Section(L("Jaringan", "Network"), NetworkSection(), "wifi"));
            stack.Children.Add(Section(L("Tampilan", "Appearance"), AppearanceSection(), "palette"));
            stack.Children.Add(Section(L("Pembaruan", "Updates"), UpdateSection(), "update"));
            logSection = Section("Log", LogSection(), "doc");
            stack.Children.Add(logSection);
            stack.Children.Add(Section(L("Tutup app", "Close the app"), QuitSection(), "power"));
            stack.Children.Add(Section(L("Bantuan", "Help"), HelpSection(), "info"));
            stack.Children.Add(Section(L("Catatan perubahan", "Changelog"), ChangelogSection(), "doc"));

            scroller = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            root.Children.Add(scroller);
            ApplyOpacity();
            if (hadContent && !Theme.ReduceMotion)
            {
                root.BeginAnimation(OpacityProperty, new DoubleAnimation(0.84, 1.0, TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            }
            Dispatcher.BeginInvoke(new Action(() => scroller.ScrollToVerticalOffset(offset)), DispatcherPriority.Loaded);
        }

        void SyncBackdrop()
        {
            var moving = VpnController.Shared.Phase.IsActive();
            // The still backdrop is cached as a bitmap so scrolling only composites; while it drifts the
            // cache is off so every frame repaints.
            backdrop.Set(0.6, moving, false);
            var cache = moving ? null : new BitmapCache();
            if ((cache == null) != (backdrop.CacheMode == null)) backdrop.CacheMode = cache;
            backdrop.InvalidateVisual();
        }

        public void RevealLog()
        {
            Dispatcher.BeginInvoke(new Action(() => logSection?.BringIntoView(new Rect(0, 0, 10, logSection.ActualHeight))), DispatcherPriority.Loaded);
        }

        public void RefreshSetup()
        {
            if (setupHolder == null) return;
            setupHolder.Children.Clear();
            var missing = Settings.Missing();
            if (missing.Count == 0) return;
            var p = Theme.P;
            var body = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(new Image { Source = Theme.Snail, Width = 40, Height = 40 });
            var t = Theme.Text(L("Belum siap tersambung", "Not ready to connect"), 18, p.Ink, FontWeights.SemiBold);
            t.VerticalAlignment = VerticalAlignment.Center;
            t.Margin = new Thickness(10, 0, 0, 0);
            head.Children.Add(t);
            body.Children.Add(head);
            body.Children.Add(Spaced(Theme.Text(L("Masih kurang: ", "Still missing: ") + string.Join(", ", missing.ToArray()) + ".", 13, p.Ink), 10));
            body.Children.Add(Spaced(Theme.Text(L("Minta berkas profil .ovpn, nama pengguna, kata sandi, dan seed TOTP ke admin VPN, lalu isi di bawah. Kata sandi dan seed disimpan terenkripsi untuk akun Windows ini.",
                                                  "Ask the VPN admin for the .ovpn profile, username, password, and TOTP seed, then fill them in below. Password and seed are stored encrypted for this Windows account."), 13, p.InkMuted), 6));
            if (Settings.OpenVpnPath == null)
            {
                body.Children.Add(Spaced(Theme.Text(L("OpenVPN belum terpasang. Installer VPN Connect biasanya memasangnya; jalankan ulang installer, atau unduh OpenVPN Community langsung.",
                                                      "OpenVPN is not installed. The VPN Connect installer normally installs it; run the installer again, or download OpenVPN Community directly."), 13, p.Danger), 6));
                var download = PillButton.OfText(L("Unduh OpenVPN", "Download OpenVPN"), true);
                download.HorizontalAlignment = HorizontalAlignment.Left;
                download.Margin = new Thickness(0, 10, 0, 0);
                download.Clicked += () => Open("https://openvpn.net/community-downloads/");
                body.Children.Add(download);
            }
            setupHolder.Children.Add(new Border { Margin = new Thickness(0, 0, 0, 14), Child = Theme.Glass(22, body, new Thickness(18)) });
        }

        static FrameworkElement Spaced(FrameworkElement e, double top)
        {
            e.Margin = new Thickness(0, top, 0, 0);
            return e;
        }

        FrameworkElement Section(string title, UIElement content, string icon = null)
        {
            var p = Theme.P;
            var holder = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
            var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 8) };
            if (icon != null)
            {
                var badge = new Border
                {
                    Width = 28,
                    Height = 28,
                    CornerRadius = new CornerRadius(8),
                    Background = Theme.Brush(Color.FromArgb(0x2E, p.Accent.R, p.Accent.G, p.Accent.B)),
                    Margin = new Thickness(0, 0, 9, 0),
                    Child = Glyphs.Icon(icon, p.AccentStrong, 15),
                };
                header.Children.Add(badge);
            }
            var text = Theme.Text(title, 15.5, p.Ink, FontWeights.SemiBold);
            text.VerticalAlignment = VerticalAlignment.Center;
            header.Children.Add(text);
            holder.Children.Add(header);
            holder.Children.Add(Theme.Glass(18, content, new Thickness(16, 10, 16, 10)));
            return holder;
        }

        static UIElement Field(string label, UIElement control, string help = null)
        {
            var p = Theme.P;
            var row = new StackPanel { Margin = new Thickness(0, 8, 0, 8) };
            var name = Theme.Text(label, 12.5, p.InkMuted);
            name.Margin = new Thickness(0, 0, 0, 4);
            row.Children.Add(name);
            row.Children.Add(control);
            if (help != null)
            {
                var h = Theme.Text(help, 12, p.InkMuted);
                h.Margin = new Thickness(0, 4, 0, 0);
                row.Children.Add(h);
            }
            return row;
        }

        static UIElement SwitchRow(string label, bool value, Action<bool> set, string help = null)
        {
            var p = Theme.P;
            var row = new DockPanel { Margin = new Thickness(0, 8, 0, 8) };
            var sw = new MiniSwitch(value, label) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            sw.Toggled += set;
            DockPanel.SetDock(sw, Dock.Right);
            row.Children.Add(sw);
            var text = new StackPanel();
            text.Children.Add(Theme.Text(label, 13, p.Ink));
            if (help != null) text.Children.Add(Theme.Text(help, 12, p.InkMuted));
            row.Children.Add(text);
            return row;
        }

        TextBox Input(string value, Action<string> set)
        {
            var p = Theme.P;
            var box = new TextBox
            {
                Text = value,
                Padding = new Thickness(8, 6, 8, 6),
                Background = Theme.Brush(p.Field),
                Foreground = Theme.Brush(p.Ink),
                CaretBrush = Theme.Brush(p.Ink),
                BorderBrush = Theme.Brush(p.Hairline),
                FontSize = 13,
            };
            box.TextChanged += (s, e) =>
            {
                set(box.Text);
                SaveSoon();
            };
            return box;
        }

        PasswordBox Secret(string value, Action<string> set)
        {
            var p = Theme.P;
            var box = new PasswordBox
            {
                Password = value,
                Padding = new Thickness(8, 6, 8, 6),
                Background = Theme.Brush(p.Field),
                Foreground = Theme.Brush(p.Ink),
                CaretBrush = Theme.Brush(p.Ink),
                BorderBrush = Theme.Brush(p.Hairline),
                FontSize = 13,
            };
            box.PasswordChanged += (s, e) =>
            {
                set(box.Password);
                SaveSoon();
            };
            return box;
        }

        void SaveSoon()
        {
            saveSoon.Stop();
            saveSoon.Start();
        }

        TextBlock profileNote;

        void ShowProfileNote(string text)
        {
            if (profileNote == null) return;
            profileNote.Text = text;
            profileNote.Visibility = Visibility.Visible;
        }

        /// <summary>Profile picker, friendly name, accent swatches, add and remove. Server and account fields below belong to the active profile.</summary>
        UIElement ProfileSection()
        {
            var p = Theme.P;
            var s = new StackPanel();
            var options = Settings.Profiles
                .Select(prof => new KeyValuePair<string, string>(prof.Id, prof.DisplayName))
                .ToList();
            var picker = new Dropdown(options, Settings.ActiveId, L("Profil aktif", "Active profile"), v =>
            {
                if (v == Settings.ActiveId) return;
                var wasActive = VpnController.Shared.Phase.IsActive();
                Settings.SwitchProfile(v);
                Build();
                if (wasActive)
                {
                    var ui = Dispatcher;
                    VpnController.Shared.Disconnect(() => ui.BeginInvoke(new Action(VpnController.Shared.Connect)));
                }
            });
            s.Children.Add(Field(L("Profil aktif", "Active profile"), picker, L("Isi Server dan Akun di bawah milik profil ini.", "The Server and Account fields below belong to this profile.")));
            s.Children.Add(Field(L("Nama profil (opsional)", "Profile name (optional)"), Input(Settings.ActiveProfile.Name, v => Settings.SetProfileMeta(name: v.Trim())), L("Kosongkan untuk memakai nama pengguna@server.", "Leave empty to use username@server.")));

            var swatches = new WrapPanel();
            foreach (AccentId accent in Enum.GetValues(typeof(AccentId)))
            {
                var id = accent;
                var colors = ThemeTokens.Tokens(id, Theme.IsDark);
                var dot = new Border
                {
                    Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Margin = new Thickness(0, 0, 8, 0),
                    Background = new LinearGradientBrush(Theme.ColorOf(colors.Accent), Theme.ColorOf(colors.AccentEnd), 45),
                    BorderBrush = Theme.Brush(Settings.ActiveProfile.AccentId == id ? p.Ink : p.Hairline),
                    BorderThickness = new Thickness(Settings.ActiveProfile.AccentId == id ? 2 : 1),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = id.ToString(),
                    Focusable = true,
                };
                dot.MouseLeftButtonUp += (sender, e) => { Settings.SetProfileMeta(accent: ThemeTokens.Name(id)); Build(); };
                dot.KeyDown += (sender, e) => { if (e.Key == System.Windows.Input.Key.Enter || e.Key == System.Windows.Input.Key.Space) { Settings.SetProfileMeta(accent: ThemeTokens.Name(id)); Build(); } };
                AutomationProperties.SetName(dot, L("Warna ", "Color ") + id.ToString());
                swatches.Children.Add(dot);
            }
            s.Children.Add(Field(L("Warna tema profil", "Profile theme color"), swatches));

            var actions = new WrapPanel();
            var add = PillButton.OfText(L("Tambah profil", "Add profile"), false, "upload");
            add.Margin = new Thickness(0, 0, 8, 0);
            add.Clicked += () => { Settings.AddProfile(); Build(); };
            actions.Children.Add(add);
            if (Settings.Profiles.Count > 1)
            {
                var remove = PillButton.OfText(L("Hapus profil ini", "Remove this profile"), false, "trash");
                remove.Clicked += () =>
                {
                    var name = Settings.ActiveProfile.DisplayName;
                    if (System.Windows.MessageBox.Show(
                        L("Hapus profil \"" + name + "\" beserta kata sandi dan seed TOTP-nya?", "Remove profile \"" + name + "\" with its password and TOTP seed?"),
                        L("Hapus profil", "Remove profile"),
                        MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                    var wasActive = VpnController.Shared.Phase.IsActive();
                    Settings.RemoveActiveProfile();
                    Build();
                    if (wasActive)
                    {
                        var ui = Dispatcher;
                        VpnController.Shared.Disconnect(() => ui.BeginInvoke(new Action(VpnController.Shared.Connect)));
                    }
                };
                actions.Children.Add(remove);
            }
            s.Children.Add(Field("", actions));
            return s;
        }

        UIElement LanguageSection()
        {
            var options = new[]
            {
                new KeyValuePair<string, string>("system", L("Ikuti sistem", "Follow system")),
                new KeyValuePair<string, string>("id", "Bahasa Indonesia"),
                new KeyValuePair<string, string>("en", "English"),
            };
            return Field(L("Bahasa aplikasi", "App language"), new Dropdown(options, Settings.Language, L("Bahasa aplikasi", "App language"), v =>
            {
                Settings.Language = v;
                Settings.Save();
            }));
        }

        UIElement ServerSection()
        {
            var p = Theme.P;
            var s = new StackPanel();
            var host = Input(Settings.Host, v => Settings.Host = v.Trim());
            s.Children.Add(Field(L("Alamat server", "Server address"), host, L("Contoh: vpn.contoh.id", "Example: vpn.example.com")));
            s.Children.Add(Field("Port", Input(Settings.Port, v => Settings.Port = v.Trim())));
            s.Children.Add(Field(L("Protokol", "Protocol"), new Segmented(new[]
            {
                new KeyValuePair<string, string>("tcp-client", "TCP"),
                new KeyValuePair<string, string>("udp", "UDP"),
            }, Settings.Proto, v =>
            {
                Settings.Proto = v;
                Settings.Save();
                Build();
            })));

            var profile = new DockPanel();
            var choose = PillButton.OfText(L("Pilih", "Choose"), false, "folder");
            choose.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(choose, Dock.Right);
            profile.Children.Add(choose);
            var path = Theme.Text(Settings.ProfilePath.Length == 0 ? L("Belum dipilih", "Not selected") : Settings.ProfilePath, 13, Settings.ProfilePath.Length == 0 ? p.InkMuted : p.Ink);
            path.VerticalAlignment = VerticalAlignment.Center;
            path.TextTrimming = TextTrimming.CharacterEllipsis;
            path.TextWrapping = TextWrapping.NoWrap;
            path.ToolTip = Settings.ProfilePath;
            profile.Children.Add(path);
            choose.Clicked += () =>
            {
                var dialog = new Microsoft.Win32.OpenFileDialog { Filter = L("Profil OpenVPN", "OpenVPN profile") + " (*.ovpn;*.conf)|*.ovpn;*.conf|" + L("Semua berkas", "All files") + " (*.*)|*.*" };
                if (dialog.ShowDialog(this) != true) return;
                Settings.ProfilePath = dialog.FileName;
                // The profile knows its server: fill the address, port, and protocol from its first "remote".
                string filled = null;
                try
                {
                    var info = ProfileInfo.Parse(File.ReadAllText(dialog.FileName));
                    if (info.Host.Length > 0)
                    {
                        Settings.Host = info.Host;
                        Settings.Port = info.Port;
                        Settings.Proto = info.Proto;
                        filled = L("Server " + info.Host + ", port " + info.Port + ", dan protokol " + (info.Proto == "udp" ? "UDP" : "TCP") + " diisi dari profil.",
                                   "Server " + info.Host + ", port " + info.Port + ", and protocol " + (info.Proto == "udp" ? "UDP" : "TCP") + " filled in from the profile.");
                    }
                }
                catch (Exception) { }
                Settings.Save();
                Build();
                if (filled != null) ShowProfileNote(filled);
            };
            profileNote = Theme.Text("", 12, p.AccentStrong, FontWeights.Medium);
            profileNote.Visibility = Visibility.Collapsed;
            var profileBox = new StackPanel();
            profileBox.Children.Add(profile);
            profileNote.Margin = new Thickness(0, 6, 0, 0);
            profileBox.Children.Add(profileNote);
            s.Children.Add(Field(L("Profil .ovpn", ".ovpn profile"), profileBox, L("Server, port, dan protokol diisi otomatis dari profil.", "Server, port, and protocol are filled in from the profile.")));

            var exe = Settings.OpenVpnPath;
            var status = Theme.Text(exe ?? L("Belum terpasang. Jalankan ulang installer VPN Connect.", "Not installed. Run the VPN Connect installer again."), 13, exe == null ? p.Danger : p.InkMuted);
            s.Children.Add(Field("OpenVPN", status));
            return s;
        }

        UIElement AccountSection()
        {
            var p = Theme.P;
            var s = new StackPanel();
            s.Children.Add(Field(L("Nama pengguna", "Username"), Input(Settings.Username, v => Settings.Username = v.Trim())));
            s.Children.Add(Field(L("Kata sandi", "Password"), Secret(Settings.Password, v => Settings.Password = v)));
            s.Children.Add(Field("Seed TOTP", Secret(Settings.TotpSeed, v =>
            {
                Settings.TotpSeed = v.Trim();
                UpdateCode();
            }), L("Kode base32 dari aplikasi autentikator.", "Base32 code from your authenticator app.")));
            codeText = Theme.Text("", 13, p.Ink);
            Typography.SetNumeralAlignment(codeText, FontNumeralAlignment.Tabular);
            s.Children.Add(Field(L("Kode saat ini", "Current code"), codeText));
            UpdateCode();
            return s;
        }

        void UpdateCode()
        {
            if (codeText == null) return;
            var p = Theme.P;
            var now = Totp.Now();
            var code = Totp.Code(Settings.TotpSeed, now);
            if (code != null)
            {
                codeText.Text = L(code + ", berganti dalam " + Totp.SecondsRemaining(now) + " detik", code + ", changes in " + Totp.SecondsRemaining(now) + " seconds");
                codeText.Foreground = Theme.Brush(p.Ink);
            }
            else
            {
                codeText.Text = Settings.TotpSeed.Length == 0 ? L("Isi seed TOTP untuk melihat kode", "Enter the TOTP seed to see the code") : L("Seed bukan base32 yang valid", "Seed is not valid base32");
                codeText.Foreground = Theme.Brush(Settings.TotpSeed.Length == 0 ? p.InkMuted : p.Danger);
            }
        }

        UIElement BehaviorSection()
        {
            var s = new StackPanel();
            bool atLogin;
            try { atLogin = Settings.LaunchAtLogin; } catch (Exception) { atLogin = false; }
            s.Children.Add(SwitchRow(L("Buka saat Windows menyala", "Open when Windows starts"), atLogin, v =>
            {
                try { Settings.LaunchAtLogin = v; } catch (Exception) { }
            }));
            s.Children.Add(SwitchRow(L("Sambungkan otomatis saat app dibuka", "Connect automatically when the app opens"), Settings.AutoConnect, v =>
            {
                Settings.AutoConnect = v;
                Settings.Save();
            }));
            s.Children.Add(SwitchRow(L("Sambung ulang otomatis kalau koneksi putus", "Reconnect automatically when the connection drops"), Settings.AutoReconnect, v =>
            {
                Settings.AutoReconnect = v;
                Settings.Save();
            }, L("Juga menyambung ulang setelah ganti WiFi atau bangun dari tidur.", "Also reconnects after switching Wi-Fi or waking from sleep.")));
            s.Children.Add(SwitchRow(L("Minta Windows Hello sebelum menyambung", "Require Windows Hello before connecting"), Settings.LockConnect, v =>
            {
                Settings.LockConnect = v;
                Settings.Save();
            }, L("Menyambung VPN meminta wajah, sidik jari, atau PIN Windows.", "Connecting the VPN asks for your face, fingerprint, or Windows PIN.")));
            return s;
        }

        TextBlock backupMessage;
        Border backupIcon;

        UIElement BackupSection()
        {
            var p = Theme.P;
            var s = new StackPanel();
            s.Children.Add(Spaced(Theme.Text(L("Pindahkan server, akun, seed TOTP, dan profil .ovpn ke laptop lain. Berkas .vpnc dienkripsi dengan kata sandi yang kamu buat, dan bisa dibuka VPN Connect di Windows, Mac, maupun Android.",
                                               "Move the server, account, TOTP seed, and .ovpn profile to another computer. The .vpnc file is encrypted with a passphrase you choose and opens in VPN Connect on Windows, Mac, and Android."), 13, p.InkMuted), 8));
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 8) };
            var export = PillButton.OfText(L("Ekspor", "Export"), true, "upload");
            var import = PillButton.OfText(L("Impor", "Import"), false, "download");
            import.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(export);
            row.Children.Add(import);
            s.Children.Add(row);
            var messageRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            backupIcon = new Border { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(backupIcon, Dock.Left);
            messageRow.Children.Add(backupIcon);
            backupMessage = Theme.Text("", 12.5, p.Ink);
            backupMessage.Visibility = Visibility.Collapsed;
            messageRow.Children.Add(backupMessage);
            s.Children.Add(messageRow);
            export.Clicked += ExportBackup;
            import.Clicked += ImportBackup;
            return s;
        }

        void ShowBackupMessage(string text, bool ok)
        {
            if (backupMessage == null) return;
            backupMessage.Text = text;
            backupIcon.Child = ok ? Glyphs.Check(Theme.P.AccentStrong, 14) : null;
            backupMessage.Foreground = Theme.Brush(ok ? Theme.P.Ink : Theme.P.Danger);
            backupMessage.Visibility = Visibility.Visible;
        }

        void ExportBackup()
        {
            var backup = Settings.MakeBackup();
            string file = null;
            var dialog = new PassphraseDialog(this, true)
            {
                Work = secret =>
                {
                    try
                    {
                        file = Backup.Encrypt(backup, secret);
                        return null;
                    }
                    catch (Exception) { return L("Cadangan tidak bisa dibuat.", "Could not create the backup."); }
                },
            };
            if (dialog.ShowDialog() != true || file == null) return;
            var save = new Microsoft.Win32.SaveFileDialog
            {
                FileName = "VPN-Connect-" + DateTime.Now.ToString("yyyy-MM-dd") + Backup.Extension,
                DefaultExt = Backup.Extension,
                Filter = L("Cadangan VPN Connect", "VPN Connect backup") + " (*.vpnc)|*.vpnc",
            };
            if (save.ShowDialog(this) != true) return;
            try
            {
                File.WriteAllText(save.FileName, file);
                ShowBackupMessage(L("Cadangan tersimpan: ", "Backup saved: ") + Path.GetFileName(save.FileName), true);
            }
            catch (Exception e) { ShowBackupMessage(L("Berkas tidak bisa disimpan: ", "Could not save the file: ") + e.Message, false); }
        }

        void ImportBackup()
        {
            var open = new Microsoft.Win32.OpenFileDialog { Filter = L("Cadangan VPN Connect", "VPN Connect backup") + " (*.vpnc)|*.vpnc|" + L("Semua berkas", "All files") + " (*.*)|*.*" };
            if (open.ShowDialog(this) != true) return;
            string text;
            try { text = File.ReadAllText(open.FileName); }
            catch (Exception e)
            {
                ShowBackupMessage(e.Message, false);
                return;
            }
            BackupData backup = null;
            var dialog = new PassphraseDialog(this, false)
            {
                Work = secret =>
                {
                    try
                    {
                        backup = Backup.Decrypt(text, secret);
                        return null;
                    }
                    catch (BackupException e) when (e.WrongPassword) { return L("Kata sandi salah, atau berkasnya rusak.", "Wrong passphrase, or the file is damaged."); }
                    catch (BackupException e) when (e.Message.StartsWith("unsupported")) { return L("Berkas ini dibuat versi VPN Connect yang lebih baru. Perbarui app ini dulu.", "This file was made by a newer VPN Connect. Update this app first."); }
                    catch (Exception) { return L("Ini bukan berkas cadangan VPN Connect yang valid.", "This is not a valid VPN Connect backup file."); }
                },
            };
            if (dialog.ShowDialog() != true || backup == null) return;
            try
            {
                Settings.Apply(backup);
                var from = backup.ExportedFrom == "macos" ? "Mac" : backup.ExportedFrom == "windows" ? "Windows" : backup.ExportedFrom == "android" ? "Android" : backup.ExportedFrom;
                Build();
                ShowBackupMessage(L("Cadangan dari " + from + " dipasang.", "Backup from " + from + " restored."), true);
            }
            catch (Exception e) { ShowBackupMessage(L("Cadangan tidak bisa dipasang: ", "Could not restore the backup: ") + e.Message, false); }
        }

        /// "Restore internet" for when the internet stops working after disconnecting the VPN.
        UIElement NetworkSection()
        {
            var p = Theme.P;
            var s = new StackPanel();
            s.Children.Add(Spaced(Theme.Text(L("Internet tidak jalan setelah VPN diputus?", "No internet after disconnecting the VPN?"), 13, p.Ink, FontWeights.Medium), 8));
            var help = Theme.Text(L("Tombol ini membersihkan sisa sesi VPN: menghentikan OpenVPN yang masih tertinggal, menghapus rute VPN, memperbarui alamat adapter (hanya yang memakai DHCP), dan membersihkan cache DNS. Windows akan meminta izin admin sekali. Pengaturan VPN kamu tidak diubah.",
                                    "This cleans up what a VPN session left behind: stops a leftover OpenVPN, removes VPN routes, renews adapter addresses (only where DHCP is used), and flushes the DNS cache. Windows asks for admin approval once. Your VPN settings are not changed."), 12.5, p.InkMuted);
            help.TextWrapping = TextWrapping.Wrap;
            s.Children.Add(help);

            var row = new DockPanel { Margin = new Thickness(0, 10, 0, 8) };
            var repair = PillButton.OfText(L("Pulihkan koneksi", "Restore internet"), true, "refresh");
            repair.Margin = new Thickness(8, 0, 0, 0);
            repair.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(repair, Dock.Right);
            var status = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(repair);
            row.Children.Add(status);
            s.Children.Add(row);

            Action render = () =>
            {
                var active = VpnController.Shared.Phase.IsActive();
                var net = NetworkRepair.Shared;
                repair.IsEnabled = !active && !net.Working;
                status.Children.Clear();
                if (net.Working)
                {
                    status.Children.Add(new Spinner(14) { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
                    status.Children.Add(Theme.Text(L("Memulihkan koneksi", "Restoring the connection"), 12.5, p.InkMuted));
                }
                else if (net.Message != null)
                {
                    var icon = net.Ok ? Glyphs.Check(p.AccentStrong, 14) : Glyphs.Icon("warn", p.Danger, 14);
                    icon.Margin = new Thickness(0, 0, 8, 0);
                    status.Children.Add(icon);
                    var text = Theme.Text(net.Message, 12.5, net.Ok ? p.Ink : p.Danger);
                    text.TextWrapping = TextWrapping.Wrap;
                    status.Children.Add(text);
                }
                else if (active)
                {
                    var icon = Glyphs.Icon("info", p.InkMuted, 14);
                    icon.Margin = new Thickness(0, 0, 8, 0);
                    status.Children.Add(icon);
                    status.Children.Add(Theme.Text(L("Putus VPN dulu untuk memakai ini.", "Disconnect the VPN first to use this."), 12.5, p.InkMuted));
                }
            };
            repair.Clicked += async () => await NetworkRepair.Shared.Run();
            NetworkRepair.Shared.Changed += () => Dispatcher.BeginInvoke(new Action(render));
            VpnController.Shared.Changed += () => Dispatcher.BeginInvoke(new Action(render));
            render();

            var divider = new Border { Height = 1, Background = Theme.Brush(p.Hairline), Margin = new Thickness(0, 10, 0, 10) };
            s.Children.Add(divider);
            var relayRows = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            Action renderRelay = () =>
            {
                relayRows.Children.Clear();
                if (!EmulatorRelay.Enabled) return;
                foreach (var addr in EmulatorRelay.LocalAddresses())
                {
                    var line = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
                    var copy = PillButton.OfText(L("Salin", "Copy"), false, "copy");
                    copy.Margin = new Thickness(8, 0, 0, 0);
                    var target = addr + ":" + EmulatorRelay.Port;
                    copy.Clicked += () => { try { Clipboard.SetText(target); } catch (Exception) { } };
                    DockPanel.SetDock(copy, Dock.Right);
                    line.Children.Add(copy);
                    line.Children.Add(Theme.Text("http://" + target, 12.5, p.Ink));
                    relayRows.Children.Add(line);
                }
            };
            s.Children.Add(SwitchRow(L("Bagikan VPN ke emulator", "Share the VPN with emulators"), EmulatorRelay.Enabled, v =>
            {
                EmulatorRelay.Enabled = v;
                renderRelay();
            }));
            var relayHelp = Theme.Text(L("Emulator atau VM yang jaringannya melewati PC ini tidak ikut masuk VPN. Nyalakan ini, lalu isi proxy HTTP emulator dengan salah satu alamat di bawah, port " + EmulatorRelay.Port + ". Trafik emulator ikut masuk tunnel. Matikan lagi setelah selesai karena siapa pun di jaringan yang sama bisa memakainya. Windows mungkin meminta izin firewall sekali.",
                                       "An emulator or VM whose network bridges past this PC does not go through the VPN. Turn this on, then set the emulator's HTTP proxy to one of the addresses below, port " + EmulatorRelay.Port + ". Its traffic joins the tunnel. Turn it off again afterwards, since anyone on the same network can use it. Windows may ask for firewall approval once."), 12.5, p.InkMuted);
            relayHelp.TextWrapping = TextWrapping.Wrap;
            relayHelp.Margin = new Thickness(0, 2, 0, 4);
            s.Children.Add(relayHelp);
            s.Children.Add(relayRows);
            renderRelay();
            return s;
        }

        UIElement AppearanceSection()
        {
            var p = Theme.P;
            var s = new StackPanel();
            s.Children.Add(Field(L("Tema", "Theme"), new Segmented(new[]
            {
                new KeyValuePair<string, string>("system", "Auto"),
                new KeyValuePair<string, string>("light", L("Terang", "Light")),
                new KeyValuePair<string, string>("dark", L("Gelap", "Dark")),
            }, Settings.Theme, v =>
            {
                Settings.Theme = v;
                Settings.Save();
            })));
            var value = Theme.Text("", 12, p.InkMuted);
            var slider = new Slider { Minimum = 0, Maximum = 0.7, Value = 1 - Settings.Opacity, SmallChange = 0.05, LargeChange = 0.1, IsMoveToPointEnabled = true };
            System.Windows.Automation.AutomationProperties.SetName(slider, L("Transparansi aplikasi", "App transparency"));
            Action describe = () => value.Text = L("Sekarang " + (int)Math.Round(slider.Value * 100) + "%. Seluruh jendela ini dan panel tray ikut tembus pandang, termasuk teks dan tombolnya.",
                                                   "Now " + (int)Math.Round(slider.Value * 100) + "%. This whole window and the tray panel turn see-through, text and buttons included.");
            describe();
            slider.ValueChanged += (sender, e) =>
            {
                Settings.Opacity = 1 - slider.Value;
                describe();
                ApplyOpacity();
                SaveSoon();
            };
            var sliderRow = new StackPanel();
            sliderRow.Children.Add(slider);
            value.Margin = new Thickness(0, 4, 0, 0);
            sliderRow.Children.Add(value);
            s.Children.Add(Field(L("Transparansi aplikasi (0 sampai 70%)", "App transparency (0 to 70%)"), sliderRow));
            return s;
        }

        StackPanel updateBody;

        UIElement UpdateSection()
        {
            updateBody = new StackPanel();
            updateShape = null;
            RefreshUpdate();
            return updateBody;
        }

        TextBlock updateStatusText;
        string updateShape;

        public void RefreshUpdate()
        {
            if (updateBody == null) return;
            var p = Theme.P;
            var updater = Updater.Shared;
            // Progress ticks only change the status line; rebuilding would restart the spinner on every tick.
            var shape = updater.State + "|" + updater.DownloadDone + "|" + updater.Verifying + "|" + (updater.Error ?? "");
            if (shape == updateShape && updateStatusText != null)
            {
                updateStatusText.Text = UpdateStatus(updater);
                return;
            }
            updateShape = shape;
            updateBody.Children.Clear();
            updateBody.Children.Add(Field(L("Versi saat ini", "Current version"), Theme.Text(updater.CurrentVersion, 13, p.Ink)));
            updateBody.Children.Add(SwitchRow(L("Unduh pembaruan otomatis", "Download updates automatically"), Settings.AutoUpdate, v =>
            {
                Settings.AutoUpdate = v;
                Settings.Save();
            }, L("Versi baru diunduh di latar belakang. Klik Perbarui untuk memasang; Windows meminta izin admin sekali, lalu app dibuka ulang sendiri.",
                 "New versions download in the background. Click Update to install; Windows asks for admin approval once, then the app restarts by itself.")));
            var row = new DockPanel { Margin = new Thickness(0, 8, 0, 8) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            if (updater.State == UpdateState.Available || updater.State == UpdateState.Ready)
            {
                var now = PillButton.OfText(L("Perbarui sekarang", "Update now"), true, "download");
                now.Margin = new Thickness(8, 0, 0, 0);
                now.Clicked += () => ConfirmUpdateWindow.Ask(updater.Release?.Version ?? "", () => updater.UpdateNow());
                buttons.Children.Add(now);
            }
            else if (updater.State == UpdateState.Idle || updater.State == UpdateState.UpToDate || updater.State == UpdateState.Failed)
            {
                var check = PillButton.OfText(L("Cek update", "Check for updates"), false, "refresh");
                check.Margin = new Thickness(8, 0, 0, 0);
                check.Clicked += async () => await updater.Check();
                buttons.Children.Add(check);
            }
            buttons.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(buttons, Dock.Right);
            row.Children.Add(buttons);
            var busy = updater.State == UpdateState.Checking || updater.State == UpdateState.Installing || (updater.State == UpdateState.Downloading && !updater.DownloadDone);
            if (busy || updater.DownloadDone)
            {
                var icon = busy ? (FrameworkElement)new Spinner(14) : Glyphs.Check(p.AccentStrong, 14);
                icon.Margin = new Thickness(0, 0, 8, 0);
                icon.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(icon, Dock.Left);
                row.Children.Add(icon);
            }
            updateStatusText = Theme.Text(UpdateStatus(updater), 12.5, updater.State == UpdateState.Failed ? p.Danger : p.InkMuted);
            updateStatusText.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(updateStatusText);
            updateBody.Children.Add(row);
        }

        static string UpdateStatus(Updater updater)
        {
            string status;
            var version = updater.Release?.Version ?? "";
            switch (updater.State)
            {
                case UpdateState.Checking: status = L("Mengecek", "Checking"); break;
                case UpdateState.UpToDate: status = L("Sudah versi terbaru", "You have the latest version"); break;
                case UpdateState.Available: status = L("Versi " + version + " tersedia", "Version " + version + " available"); break;
                case UpdateState.Downloading:
                    if (updater.DownloadDone) status = L("Unduhan selesai 100%", "Download complete 100%");
                    else if (updater.Verifying) status = L("Memeriksa keamanan versi " + version, "Checking version " + version);
                    else
                    {
                        var percent = updater.Progress.HasValue ? " (" + (int)Math.Round(updater.Progress.Value * 100) + "%)" : "";
                        status = L("Mengunduh versi " + version + percent, "Downloading version " + version + percent);
                    }
                    break;
                case UpdateState.Ready: status = L("Versi " + version + " siap dipasang", "Version " + version + " is ready to install"); break;
                case UpdateState.Installing: status = L("Memasang pembaruan terbaru", "Installing the latest update"); break;
                case UpdateState.Failed: status = updater.Error; break;
                default: status = L("Belum dicek", "Not checked yet"); break;
            }
            if (updater.Error != null && updater.State != UpdateState.Failed) status += " " + updater.Error;
            return status;
        }

        TextBox logSearch;
        TextBlock logCount;

        UIElement LogSection()
        {
            var p = Theme.P;
            var s = new StackPanel();
            var searchRow = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            logCount = Theme.Text("", 12, p.InkMuted);
            logCount.VerticalAlignment = VerticalAlignment.Center;
            logCount.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(logCount, Dock.Right);
            searchRow.Children.Add(logCount);
            logSearch = new TextBox
            {
                Padding = new Thickness(8, 6, 8, 6),
                Background = Theme.Brush(p.Field),
                Foreground = Theme.Brush(p.Ink),
                CaretBrush = Theme.Brush(p.Ink),
                BorderBrush = Theme.Brush(p.Hairline),
                FontSize = 13,
            };
            System.Windows.Automation.AutomationProperties.SetName(logSearch, L("Cari di log", "Search the log"));
            var hint = Theme.Text(L("Cari di log", "Search the log"), 13, p.InkMuted);
            hint.IsHitTestVisible = false;
            hint.Margin = new Thickness(11, 0, 0, 0);
            hint.VerticalAlignment = VerticalAlignment.Center;
            var searchBox = new Grid();
            searchBox.Children.Add(logSearch);
            searchBox.Children.Add(hint);
            logSearch.TextChanged += (sender, e) =>
            {
                hint.Visibility = logSearch.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                RenderLog();
            };
            searchRow.Children.Add(searchBox);
            s.Children.Add(searchRow);
            logBox = new TextBox
            {
                IsReadOnly = true,
                FontFamily = Theme.Mono,
                FontSize = 11,
                Height = 220,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Theme.Brush(p.Field),
                Foreground = Theme.Brush(p.Ink),
                BorderBrush = Theme.Brush(p.Hairline),
                Margin = new Thickness(0, 8, 0, 8),
            };
            s.Children.Add(logBox);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            var copy = PillButton.OfText(L("Salin log", "Copy log"), false, "copy");
            copy.Clicked += () =>
            {
                try { Clipboard.SetText(string.Join("\r\n", ShownLogs().Select(Describe).ToArray())); } catch (Exception) { }
            };
            var clear = PillButton.OfText(L("Bersihkan", "Clear"), false, "trash");
            clear.Margin = new Thickness(8, 0, 0, 0);
            clear.Clicked += () =>
            {
                logSearch.Text = "";
                VpnController.Shared.ClearLog();
            };
            buttons.Children.Add(copy);
            buttons.Children.Add(clear);
            s.Children.Add(buttons);
            RenderLog();
            return s;
        }

        System.Collections.Generic.IEnumerable<LogLine> ShownLogs()
        {
            var q = logSearch?.Text.Trim() ?? "";
            var logs = VpnController.Shared.Logs;
            return q.Length == 0 ? logs : logs.Where(l => l.Text.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        void RenderLog()
        {
            if (logBox == null) return;
            var all = VpnController.Shared.Logs;
            var shown = ShownLogs().ToList();
            var searching = (logSearch?.Text.Trim().Length ?? 0) > 0;
            logCount.Text = searching ? L(shown.Count + " dari " + all.Count, shown.Count + " of " + all.Count) : "";
            logBox.Text = all.Count == 0
                ? L("Belum ada log. Baris dari OpenVPN muncul di sini setelah kamu menyambungkan VPN.", "No log yet. OpenVPN lines appear here after you connect the VPN.")
                : shown.Count == 0 ? L("Tidak ada baris yang cocok.", "No matching lines.")
                : string.Join("\n", shown.Select(Describe).ToArray());
            if (!searching) logBox.ScrollToEnd();
        }

        static string Describe(LogLine l) => l.Time.ToString("HH:mm:ss") + "  " + l.Text;

        void AppendLog(LogLine line)
        {
            var searching = logSearch != null && logSearch.Text.Trim().Length > 0;
            if (searching || VpnController.Shared.Logs.Count == 1 || logBox.LineCount > 600)
            {
                RenderLog();
                return;
            }
            var atEnd = logBox.VerticalOffset + logBox.ViewportHeight >= logBox.ExtentHeight - 4;
            logBox.AppendText("\n" + Describe(line));
            if (atEnd) logBox.ScrollToEnd();
        }

        UIElement QuitSection()
        {
            var p = Theme.P;
            var row = new DockPanel { Margin = new Thickness(0, 8, 0, 8) };
            var quit = PillButton.OfText(L("Keluar dari VPN Connect", "Quit VPN Connect"), false, "power");
            quit.VerticalAlignment = VerticalAlignment.Center;
            quit.Margin = new Thickness(12, 0, 0, 0);
            quit.Clicked += () => QuitRequested?.Invoke();
            DockPanel.SetDock(quit, Dock.Right);
            row.Children.Add(quit);
            row.Children.Add(Theme.Text(L("VPN diputus dan ikon di tray hilang. Menutup jendela ini saja tidak memutus VPN.", "The VPN disconnects and the tray icon goes away. Closing this window alone keeps the VPN up."), 12.5, p.InkMuted));
            return row;
        }

        UIElement HelpSection()
        {
            var p = Theme.P;
            var s = new StackPanel { Margin = new Thickness(0, 8, 0, 8) };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var gap = new Thickness(8, 0, 0, 0);
            var faq = PillButton.OfText("FAQ", false, "info");
            faq.Clicked += () => Open("https://fauzi.is-a.dev/vpn-connect/faq.html");
            var privacy = PillButton.OfText(L("Privasi", "Privacy"), false, "lock");
            privacy.Margin = gap;
            privacy.Clicked += () => Open("https://fauzi.is-a.dev/vpn-connect/privacy.html");
            var terms = PillButton.OfText(L("Ketentuan", "Terms"), false, "doc");
            terms.Margin = gap;
            terms.Clicked += () => Open("https://fauzi.is-a.dev/vpn-connect/terms.html");
            row.Children.Add(faq);
            row.Children.Add(privacy);
            row.Children.Add(terms);
            s.Children.Add(row);
            var hint = Theme.Text(L("Dibuka di browser. Termasuk jawaban soal emulator dan UDP/TCP.", "Opens in the browser. Includes the emulator and UDP/TCP answers."), 12.5, p.InkMuted);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(0, 8, 0, 0);
            s.Children.Add(hint);
            return s;
        }

        UIElement ChangelogSection()
        {
            var p = Theme.P;
            var row = new DockPanel { Margin = new Thickness(0, 8, 0, 8) };
            var open = PillButton.OfText(L("Lihat yang berubah", "View what changed"), false, "sparkle");
            open.VerticalAlignment = VerticalAlignment.Center;
            open.Margin = new Thickness(12, 0, 0, 0);
            open.Clicked += () => ChangelogWindow.ShowPopup(Updater.Shared.CurrentVersion);
            DockPanel.SetDock(open, Dock.Right);
            row.Children.Add(open);
            row.Children.Add(Theme.Text(L("Versi " + Updater.Shared.CurrentVersion + ". Riwayat perubahan tiap versi, dalam aplikasi.", "Version " + Updater.Shared.CurrentVersion + ". What changed in each version, inside the app."), 12.5, p.InkMuted));
            return row;
        }

        static void Open(string url)
        {
            try { Process.Start(url); } catch (Exception) { }
        }
    }
}
