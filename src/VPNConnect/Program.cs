using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using VPNConnect.Core;
using VPNConnect.Ui;
using static VPNConnect.S;

namespace VPNConnect
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            var snapshot = Arg(args, "--snapshot");
            if (snapshot != null) return SelfTest.Snapshot(snapshot);
            var updateFrom = Arg(args, "--update-test");
            if (updateFrom != null) return SelfTest.UpdateTest(updateFrom, Arg(args, "--report") ?? "update.txt");
            var clicks = Arg(args, "--click-test");
            if (clicks != null) return SelfTest.ClickTest(clicks);
            var probe = Arg(args, "--probe");
            if (probe != null) return SelfTest.Probe(probe, Arg(args, "--report") ?? "probe.txt", args.Contains("--direct"), args.Contains("--no-exit-events"));

            if (args.Contains("--quit")) return QuitRunning();

            // One copy per Windows account: two would fight over the tunnel.
            bool created;
            using (var mutex = new Mutex(true, @"Local\VPNConnect-single-instance", out created))
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VPNConnect-show"))
            {
                if (!created)
                {
                    wake.Set();
                    return 0;
                }
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Crash(e.ExceptionObject as Exception);
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.DispatcherUnhandledException += (s, e) =>
                {
                    Crash(e.Exception);
                    e.Handled = true;
                };
                var host = new AppHost(app, background: args.Contains("--background"));
                // The second copy signals this event so the existing panel opens instead.
                ThreadPool.RegisterWaitForSingleObject(wake, (state, timedOut) => app.Dispatcher.BeginInvoke(new Action(host.ShowFromSecondLaunch)), null, -1, false);
                // The installer and uninstaller signal this one to disconnect and close the running app.
                var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEvent);
                ThreadPool.RegisterWaitForSingleObject(quit, (state, timedOut) => app.Dispatcher.BeginInvoke(new Action(host.Quit)), null, -1, true);
                app.Startup += (s, e) => host.Start();
                app.Run();
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        const string QuitEvent = @"Local\VPNConnect-quit";

        /// <summary>Asks a running copy to disconnect and exit, and waits up to 15 seconds for it to go.</summary>
        static int QuitRunning()
        {
            EventWaitHandle quit;
            if (!EventWaitHandle.TryOpenExisting(QuitEvent, out quit)) return 0;
            using (quit) quit.Set();
            try
            {
                using (var mutex = Mutex.OpenExisting(@"Local\VPNConnect-single-instance"))
                {
                    if (mutex.WaitOne(15000)) mutex.ReleaseMutex();
                }
            }
            catch (WaitHandleCannotBeOpenedException) { }
            catch (AbandonedMutexException) { }
            return 0;
        }

        static string Arg(string[] args, string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static void Crash(Exception e)
        {
            try
            {
                Directory.CreateDirectory(AppSettings.LocalDir);
                File.AppendAllText(Path.Combine(AppSettings.LocalDir, "crash.log"), DateTime.Now.ToString("s") + " " + e + Environment.NewLine);
            }
            catch (Exception) { }
        }
    }

    /// <summary>Owns the tray icon, the panel, and the settings window.</summary>
    sealed class AppHost
    {
        readonly Application app;
        readonly bool background;
        readonly VpnController vpn = VpnController.Shared;
        Tray tray;
        PopupWindow popup;
        SettingsWindow settingsWindow;
        string lastLook;
        bool quitting;

        public AppHost(Application app, bool background)
        {
            this.app = app;
            this.background = background;
        }

        public void Start()
        {
            vpn.Start();
            EmulatorRelay.StartIfEnabled();
            lastLook = Look();
            popup = new PopupWindow(vpn);
            popup.Panel.Toggle += OnToggle;
            popup.Panel.OpenSettings += OpenSettings;
            popup.Panel.ProfileSwitched += OnProfileSwitched;
            tray = new Tray();
            tray.Clicked += () => popup.ToggleNearTray();
            tray.OpenPanel += () => popup.ShowNearTray();
            tray.OpenSettings += () => OpenSettings(false);
            tray.ToggleVpn += OnToggle;
            tray.Quit += Quit;
            tray.Update(vpn.Phase);

            vpn.Changed += () =>
            {
                tray.Update(vpn.Phase);
                if (popup.IsVisible) popup.Panel.Refresh();
            };
            AppSettings.Current.Changed += OnSettingsChanged;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += (s, e) => app.Dispatcher.BeginInvoke(new Action(() =>
            {
                tray.Update(vpn.Phase);
                OnSettingsChanged();
            }));
            Microsoft.Win32.SystemEvents.SessionEnding += (s, e) => vpn.Disconnect();

            Updater.Shared.Changed += () =>
            {
                popup.Panel.RefreshUpdate();
                settingsWindow?.RefreshUpdate();
                UpdatedWindow.ShowOrUpdate();
            };
            Updater.Shared.Start();
            vpn.Launch();
            if (AppSettings.Current.Missing().Count > 0) OpenSettings(false);
            else if (!background) popup.ShowNearTray();
        }

        static string Look() => Theme.IsDark + "|" + S.English + "|" + AppSettings.Current.ActiveId + "|" + AppSettings.Current.ActiveProfile.Accent;

        void OnSettingsChanged()
        {
            var look = Look();
            popup.ApplyOpacity();
            settingsWindow?.ApplyOpacity();
            if (look != lastLook)
            {
                lastLook = look;
                popup.Panel.Build();
                settingsWindow?.Build();
                tray.Rebuild();
                tray.Update(vpn.Phase);
            }
            else
            {
                popup.Panel.Refresh();
                settingsWindow?.RefreshSetup();
            }
        }

        async void OnToggle()
        {
            if (!vpn.Phase.IsActive() && AppSettings.Current.Missing().Count > 0)
            {
                OpenSettings(false);
                return;
            }
            // A manual connect can ask Windows Hello first; automatic starts never prompt, and a PC
            // without Hello configured connects straight through instead of locking the user out.
            if (!vpn.Phase.IsActive() && AppSettings.Current.LockConnect &&
                await HelloLock.Available() &&
                !await HelloLock.Verify(L("Konfirmasi untuk menyambungkan VPN Connect", "Confirm to connect VPN Connect")))
                return;
            vpn.Toggle();
        }

        /// <summary>A profile change while connected drops the tunnel and reconnects to the new profile.</summary>
        void OnProfileSwitched()
        {
            if (!vpn.Phase.IsActive()) return;
            var ui = app.Dispatcher;
            vpn.Disconnect(() => ui.BeginInvoke(new Action(vpn.Connect)));
        }

        public void ShowFromSecondLaunch()
        {
            if (AppSettings.Current.Missing().Count > 0) OpenSettings(false);
            else popup.ShowNearTray();
        }

        void OpenSettings(bool revealLog)
        {
            if (settingsWindow == null)
            {
                settingsWindow = new SettingsWindow();
                settingsWindow.QuitRequested += Quit;
                settingsWindow.Closed += (s, e) => settingsWindow = null;
            }
            settingsWindow.Show();
            if (settingsWindow.WindowState == WindowState.Minimized) settingsWindow.WindowState = WindowState.Normal;
            settingsWindow.Activate();
            if (revealLog) settingsWindow.RevealLog();
        }

        /// <summary>Quitting disconnects first, so no tunnel is left behind without its app.</summary>
        public void Quit()
        {
            if (quitting) return;
            quitting = true;
            var done = false;
            Action finish = () =>
            {
                if (done) return;
                done = true;
                tray.Dispose();
                app.Shutdown();
            };
            vpn.Disconnect(finish);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                finish();
            };
            timer.Start();
        }
    }
}
