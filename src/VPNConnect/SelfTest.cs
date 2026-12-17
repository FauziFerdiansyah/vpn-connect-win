using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using VPNConnect.Core;
using VPNConnect.Ui;

namespace VPNConnect
{
    /// <summary>
    /// Checks that run in CI on a real Windows machine. --snapshot renders the panel and the settings window to PNG
    /// files; --probe drives a real OpenVPN through the interactive service against an unreachable server and reports
    /// how far the session got.
    /// </summary>
    static class SelfTest
    {
        sealed class FakeView : IVpnView
        {
            public Phase Phase { get; set; }
            public string FailMessage { get; set; }
            public IList<RateSample> Samples { get; set; } = new List<RateSample>();
            public ulong TotalDown { get; set; }
            public ulong TotalUp { get; set; }
            public DateTime? ConnectedAt { get; set; }
            public string LocalIp { get; set; }
            public string LastEvent { get; set; }
        }

        public static int Snapshot(string dir)
        {
            Directory.CreateDirectory(dir);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var settings = AppSettings.Current;
            // CI seeds settings.ini first and checks this, so settings that never load at startup fail the build.
            File.WriteAllText(Path.Combine(dir, "loaded-host.txt"), settings.Host);
            settings.Persist = false;
            settings.Host = "vpn.contoh.id";
            settings.Port = "443";
            settings.Username = "pengguna";
            settings.Password = "secret";
            settings.TotpSeed = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
            var now = DateTime.UtcNow;
            var samples = Enumerable.Range(0, 58).Select(i =>
            {
                var wave = Math.Sin(i / 4.3) * 0.5 + Math.Sin(i / 1.9) * 0.5;
                var down = Math.Max(200000 + wave * 400000 + (i == 30 ? 5000000 : 0), 20000);
                return new RateSample(now.AddSeconds(i - 58), down, down / 6, 1);
            }).ToList();
            var connected = new FakeView { Phase = Phase.Connected, Samples = samples, TotalDown = 734003200, TotalUp = 52428800, ConnectedAt = now.AddSeconds(-3725), LocalIp = "172.27.239.207" };
            var off = new FakeView { Phase = Phase.Disconnected };
            var failed = new FakeView { Phase = Phase.Failed, FailMessage = "Layanan OpenVPN (OpenVPNServiceInteractive) tidak berjalan. Jalankan ulang installer VPN Connect." };
            var code = 0;
            app.Startup += (s, e) =>
            {
                try
                {
                    foreach (var dark in new[] { false, true })
                    {
                        Theme.ForceDark = dark;
                        var suffix = dark ? "dark" : "light";
                        foreach (var lang in new[] { "id", "en" })
                        {
                            S.English = lang == "en";
                            if (lang == "en" && !dark) continue;
                            var tag = suffix + (lang == "en" ? "-en" : "");
                            var on = new PanelView(connected);
                            on.Chart.FixedNow = now;
                            on.Refresh(false);
                            Save(on, Path.Combine(dir, "panel-connected-" + tag + ".png"), 360);
                            Save(new PanelView(off), Path.Combine(dir, "panel-disconnected-" + tag + ".png"), 360);
                        }
                        S.English = false;
                        var release = new ReleaseInfo { Version = "1.0.2", AssetName = "VPN-Connect-Setup-1.0.2.exe" };
                        foreach (var step in new[] { "available", "downloading", "done", "verifying", "installing" })
                        {
                            var updater = Updater.Shared;
                            if (step == "available") updater.SimulateForSnapshot(UpdateState.Available, release, null, 0, 0);
                            if (step == "downloading") updater.SimulateForSnapshot(UpdateState.Downloading, release, 0.63, 15204352, 24117248);
                            if (step == "done") updater.SimulateForSnapshot(UpdateState.Downloading, release, 1, 24117248, 24117248, false, true);
                            if (step == "verifying") updater.SimulateForSnapshot(UpdateState.Downloading, release, null, 24117248, 24117248, true);
                            if (step == "installing") updater.SimulateForSnapshot(UpdateState.Installing, release, null, 0, 0);
                            var panel = new PanelView(connected);
                            panel.Chart.FixedNow = now;
                            panel.Refresh(false);
                            Save(panel, Path.Combine(dir, "update-" + step + "-" + suffix + ".png"), 360);
                        }
                        Updater.Shared.SimulateForSnapshot(UpdateState.Idle, null, null, 0, 0);
                        var lines = new[] { "Encrypted .vpnc backup: export your setup and import it on a new computer / Cadangan .vpnc terenkripsi: ekspor pengaturan lalu impor di komputer baru", "Smoother update flow / Alur pembaruan lebih mulus" };
                        S.English = !dark;
                        Save(UpdatedWindow.ContentForSnapshot("1.0.6", lines), Path.Combine(dir, "updated-popup-" + suffix + ".png"), 384);
                        S.English = false;
                        Save(PassphraseDialog.ContentForSnapshot(true), Path.Combine(dir, "backup-export-" + suffix + ".png"), 384);
                        Save(PassphraseDialog.ContentForSnapshot(false), Path.Combine(dir, "backup-import-" + suffix + ".png"), 384);
                        Save(PassphraseDialog.ContentForSnapshot(false, 1), Path.Combine(dir, "backup-working-" + suffix + ".png"), 384);
                        Save(PassphraseDialog.ContentForSnapshot(false, 2), Path.Combine(dir, "backup-done-" + suffix + ".png"), 384);
                        Save(new PanelView(failed), Path.Combine(dir, "panel-failed-" + suffix + ".png"), 360);
                        foreach (var english in new[] { false, true })
                        {
                            S.English = english;
                            var window = new SettingsWindow();
                            var content = (UIElement)window.Content;
                            window.Content = null;
                            Save((FrameworkElement)content, Path.Combine(dir, "settings-" + suffix + (english ? "-en" : "") + ".png"), 600);
                            window.Close();
                        }
                        S.English = false;
                    }
                }
                catch (Exception ex)
                {
                    File.WriteAllText(Path.Combine(dir, "error.txt"), ex.ToString());
                    code = 1;
                }
                app.Shutdown(code);
            };
            app.Run();
            return code;
        }

        static void Save(FrameworkElement element, string path, double width)
        {
            element.Measure(new Size(width, double.PositiveInfinity));
            var height = Math.Ceiling(element.DesiredSize.Height);
            element.Arrange(new Rect(0, 0, width, height));
            element.UpdateLayout();
            const double scale = 2;
            var bitmap = new RenderTargetBitmap((int)(width * scale), (int)(height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(element);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file = File.Create(path)) encoder.Save(file);
        }

        /// <summary>
        /// Pretends to be <paramref name="fromVersion"/>, then checks GitHub, downloads and verifies the latest setup,
        /// and runs it silently, the same way the Update button does. Reports the installed version afterwards.
        /// </summary>
        public static int UpdateTest(string fromVersion, string reportPath)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var report = new List<string>();
            Action<string> write = line =>
            {
                report.Add(DateTime.Now.ToString("HH:mm:ss.fff") + " " + line);
                File.WriteAllLines(reportPath, report.ToArray());
            };
            var code = 1;
            app.Startup += async (s, e) =>
            {
                AppSettings.Current.Persist = false;
                AppSettings.Current.AutoUpdate = true;
                var updater = Updater.Shared;
                updater.VersionOverride = fromVersion;
                updater.Changed += () => write("state: " + updater.State + (updater.Release != null ? " " + updater.Release.Version + " sha256=" + updater.Release.Sha256 : "") + (updater.Error != null ? " (" + updater.Error + ")" : ""));
                await updater.Check();
                var setup = updater.State == UpdateState.Ready ? updater.Install() : null;
                if (setup != null)
                {
                    await System.Threading.Tasks.Task.Run(() => setup.WaitForExit(180000));
                    write("setup exit: " + (setup.HasExited ? setup.ExitCode.ToString() : "timeout"));
                    var installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VPN Connect", "VPNConnect.exe");
                    var version = File.Exists(installed) ? FileVersionInfo.GetVersionInfo(installed).ProductVersion : "missing";
                    write("installed version: " + version);
                    code = setup.HasExited && setup.ExitCode == 0 && version != null && version.StartsWith(updater.Release.Version) ? 0 : 1;
                }
                write(code == 0 ? "PASS" : "FAIL");
                app.Shutdown(code);
            };
            app.Run();
            return code;
        }

        public static int Probe(string profile, string reportPath, bool direct, bool noExitEvents = false)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var report = new List<string>();
            var reached = new HashSet<string>();
            Action<string> write = line =>
            {
                report.Add(DateTime.Now.ToString("HH:mm:ss.fff") + " " + line);
                File.WriteAllLines(reportPath, report.ToArray());
            };
            var code = 1;
            app.Startup += (s, e) =>
            {
                var settings = AppSettings.Current;
                settings.Persist = false;
                settings.Host = "127.0.0.1";
                settings.Port = "1";
                settings.Proto = "tcp-client";
                settings.ProfilePath = Path.GetFullPath(profile);
                settings.Username = "probe";
                settings.Password = "probe";
                settings.TotpSeed = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
                settings.AutoReconnect = true;
                var vpn = VpnController.Shared;
                vpn.ForceDirect = direct;
                vpn.SimulateNoExitEvents = noExitEvents;
                vpn.Start();
                write("openvpn: " + (settings.OpenVpnPath ?? "not found") + ", elevated: " + OpenVpnLauncher.IsElevated + ", direct: " + direct + ", no exit events: " + noExitEvents);
                vpn.Logged += line => write("log: " + line.Text);
                vpn.Raw += line => { if (!line.StartsWith(">LOG:")) write("mgmt: " + line); };
                var stopping = false;
                Action finish = () =>
                {
                    var needed = new[] { "launched", "management", "password", "connecting", "exited" };
                    var missing = needed.Where(n => !reached.Contains(n)).ToArray();
                    write(missing.Length == 0 ? "PASS" : "FAIL, missing: " + string.Join(", ", missing));
                    code = missing.Length == 0 ? 0 : 1;
                    app.Shutdown(code);
                };
                vpn.Milestone += m =>
                {
                    write("milestone: " + m);
                    reached.Add(m.StartsWith("state:") && (m.Contains("TCP_CONNECT") || m.Contains("CONNECTING") || m.Contains("WAIT") || m.Contains("RESOLVE")) ? "connecting" : m);
                    if (m == "exited") finish();
                    if (!stopping && reached.Contains("password") && reached.Contains("connecting"))
                    {
                        stopping = true;
                        write("stopping");
                        vpn.Disconnect();
                    }
                };
                vpn.Changed += () => write("phase: " + vpn.Phase + (vpn.FailMessage != null ? " (" + vpn.FailMessage + ")" : ""));
                vpn.Connect();
                var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(90) };
                timeout.Tick += (a, b) =>
                {
                    timeout.Stop();
                    write("timeout");
                    if (!stopping) vpn.Disconnect(finish); else finish();
                };
                timeout.Start();
            };
            app.Run();
            return code;
        }
    }
}
