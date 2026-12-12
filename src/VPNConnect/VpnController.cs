using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;
using VPNConnect.Core;
using static VPNConnect.S;

namespace VPNConnect
{
    sealed class LogLine
    {
        public DateTime Time;
        public string Text;
    }

    /// <summary>
    /// Runs one OpenVPN session and keeps it up. Modeled on the vpn-m1 CLI supervisor: a network change, a resume
    /// from sleep, a stalled attempt, or an unexpected exit all end in a full OpenVPN restart with backoff, because
    /// stale routes survive OpenVPN's own soft restart. Everything here runs on the UI thread.
    /// </summary>
    sealed class VpnController : Ui.IVpnView
    {
        public static readonly VpnController Shared = new VpnController();

        public Phase Phase { get; private set; } = Phase.Disconnected;
        public string FailMessage { get; private set; }
        public readonly RateSeries Series = new RateSeries(120);
        public DateTime? ConnectedAt { get; private set; }
        public string LocalIp { get; private set; }
        public string LastEvent { get; private set; }
        public readonly List<LogLine> Logs = new List<LogLine>();
        public IList<RateSample> Samples => Series.Samples;
        public ulong TotalDown => Series.TotalDown;
        public ulong TotalUp => Series.TotalUp;

        public event Action Changed;
        public event Action<LogLine> Logged;
        /// <summary>Progress markers for the --probe self-test.</summary>
        public event Action<string> Milestone;
        /// <summary>Every management line, for the --probe report.</summary>
        public event Action<string> Raw;
        public bool ForceDirect;
        /// <summary>Probe only: behave as if Windows refused to let the app watch the OpenVPN process.</summary>
        public bool SimulateNoExitEvents;

        AppSettings Settings => AppSettings.Current;
        Dispatcher dispatcher;
        LaunchResult launch;
        Process process;
        ManagementClient mgmt;
        bool wantsUp;
        int authFailures, restarts;
        bool authRejected;
        string lastFatal;
        readonly List<Action> exitWaiters = new List<Action>();
        int generation;

        string haltMessage;
        bool hasPending;
        int pendingDelay;
        int failures;
        bool everConnected;
        DateTime? stableSince, deadline, suspendedAt;
        string netFingerprint = "";
        bool netDown;
        DispatcherTimer netDebounce;

        static string ConfigPath => Path.Combine(AppSettings.LocalDir, "vpnconnect.ovpn");
        static string PasswordPath => Path.Combine(AppSettings.LocalDir, "mgmt.pw");
        static string SessionPath => Path.Combine(AppSettings.LocalDir, "session.txt");

        public bool HasProcess => process != null || launch != null;

        public void Start()
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += (s, e) => Supervise();
            timer.Start();
            netDebounce = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            netDebounce.Tick += (s, e) =>
            {
                netDebounce.Stop();
                Supervise();
            };
            NetworkChange.NetworkAddressChanged += (s, e) => dispatcher.BeginInvoke(new Action(() =>
            {
                netDebounce.Stop();
                netDebounce.Start();
            }));
            SystemEvents.PowerModeChanged += (s, e) => dispatcher.BeginInvoke(new Action(() =>
            {
                if (e.Mode == PowerModes.Suspend) suspendedAt = DateTime.UtcNow;
                else if (e.Mode == PowerModes.Resume) DidWake();
            }));
        }

        public void Launch()
        {
            TerminateStale();
            var resume = Updater.TakeResumeMarker();
            if (resume) Note(L("Diperbarui ke versi " + Updater.Shared.CurrentVersion + ", menyambung lagi", "Updated to version " + Updater.Shared.CurrentVersion + ", reconnecting"));
            if ((Settings.AutoConnect || resume) && Settings.Missing().Count == 0) Connect();
        }

        public void Toggle()
        {
            if (Phase == Phase.Disconnecting) return;
            if (Phase.IsActive()) Disconnect(); else Connect();
        }

        public void Connect()
        {
            if (Phase.IsActive()) return;
            var missing = Settings.Missing();
            if (missing.Count > 0)
            {
                SetPhase(Phase.Failed, L("Pengaturan belum lengkap: ", "Settings are incomplete: ") + string.Join(", ", missing.ToArray()) + ".");
                return;
            }
            wantsUp = true;
            authFailures = 0;
            restarts = 0;
            authRejected = false;
            lastFatal = null;
            haltMessage = null;
            hasPending = false;
            failures = 0;
            everConnected = false;
            netFingerprint = NetWatch.Fingerprint();
            netDown = false;
            Series.Reset();
            ConnectedAt = null;
            LocalIp = null;
            SetPhase(Phase.Preparing);
            generation++;
            var gen = generation;
            StartOpenVpn(gen);
        }

        public void Disconnect(Action done = null)
        {
            wantsUp = false;
            if (!HasProcess)
            {
                if (Phase.IsActive()) SetPhase(Phase.Disconnected);
                done?.Invoke();
                return;
            }
            SetPhase(Phase.Disconnecting);
            if (done != null) exitWaiters.Add(done);
            mgmt?.Send("signal SIGTERM");
            var gen = generation;
            After(8, () =>
            {
                if (gen != generation || !HasProcess) return;
                if (KillProcess()) return;
                SetPhase(Phase.Failed, L("OpenVPN tidak merespons perintah berhenti. Mulai ulang Windows kalau koneksi masih aktif.", "OpenVPN did not respond to the stop command. Restart Windows if the connection is still active."));
                FlushWaiters();
            });
        }

        async void StartOpenVpn(int gen)
        {
            try
            {
                await StartOpenVpnCore(gen);
            }
            catch (Exception e)
            {
                AddLog("[app] " + e);
                if (HasProcess && gen == generation)
                {
                    KillProcess();
                    StopLaunched(launch);
                    launch = null;
                    process = null;
                }
                Fail(L("Menyambung gagal karena kesalahan tak terduga: ", "Connecting failed with an unexpected error: ") + e.Message, gen);
            }
        }

        async Task StartOpenVpnCore(int gen)
        {
            TerminateStale();
            if (gen != generation || !wantsUp) return;
            var exe = Settings.OpenVpnPath;
            if (exe == null)
            {
                Fail(L("OpenVPN belum terpasang. Jalankan ulang installer VPN Connect.", "OpenVPN is not installed. Run the VPN Connect installer again."), gen);
                return;
            }
            string profile;
            int port;
            var password = RandomToken();
            try
            {
                Directory.CreateDirectory(AppSettings.LocalDir);
                profile = File.ReadAllText(Settings.ProfilePath);
                port = FreePort();
                File.WriteAllText(PasswordPath, password);
                File.WriteAllText(ConfigPath, ConfigBuilder.Build(profile, Settings.Host.Trim(), Settings.Port, Settings.Proto, port, PasswordPath));
            }
            catch (Exception e)
            {
                Fail(L("Konfigurasi OpenVPN tidak bisa disiapkan: ", "Could not prepare the OpenVPN config: ") + e.Message, gen);
                return;
            }
            var workdir = Path.GetDirectoryName(Path.GetFullPath(Settings.ProfilePath));

            LaunchResult result = ForceDirect ? null : await OpenVpnLauncher.ViaService(workdir, ConfigPath);
            if (result == null)
            {
                if (!OpenVpnLauncher.IsElevated)
                {
                    Fail(L("Layanan OpenVPN (OpenVPNServiceInteractive) tidak berjalan. Jalankan ulang installer VPN Connect, atau nyalakan layanan itu di services.msc.",
                           "The OpenVPN service (OpenVPNServiceInteractive) is not running. Run the VPN Connect installer again, or start that service in services.msc."), gen);
                    return;
                }
                Note(L("Layanan OpenVPN tidak tersedia, menjalankan openvpn.exe langsung", "OpenVPN service unavailable, starting openvpn.exe directly"));
                result = OpenVpnLauncher.Direct(exe, workdir, ConfigPath, line => dispatcher.BeginInvoke(new Action(() => Ingest(OpenVpnText.StripTimestamp(line), gen))));
            }
            if (gen != generation || !wantsUp)
            {
                if (result.Error == null) StopLaunched(result);
                return;
            }
            if (result.Error != null)
            {
                var hint = result.Error.Contains("OpenVPN Administrators")
                    ? L(" Akun Windows ini bukan admin: tambahkan ke grup \"OpenVPN Administrators\" lewat Computer Management, lalu keluar dan masuk lagi.",
                        " This Windows account is not an administrator: add it to the \"OpenVPN Administrators\" group in Computer Management, then sign out and back in.")
                    : "";
                Fail(L("OpenVPN tidak bisa dijalankan: ", "OpenVPN could not start: ") + result.Error + hint, gen);
                return;
            }

            launch = result;
            Milestone?.Invoke("launched");
            AttachProcess(result, gen);
            try { File.WriteAllText(SessionPath, result.Pid + " " + SafeStartTicks(process)); } catch (Exception) { }
            restarts = 0;
            deadline = DateTime.UtcNow.AddSeconds(Supervision.ConnectTimeout);
            Note(L("Memulai OpenVPN ke ", "Starting OpenVPN to ") + Settings.Host.Trim() + ":" + Settings.Port
                 + (result.Direct != null ? "" : L(" lewat layanan OpenVPN", " through the OpenVPN service")));
            SetPhase(Phase.Connecting);

            var client = new ManagementClient();
            mgmt = client;
            client.Ready += () =>
            {
                if (gen != generation) return;
                TryDelete(PasswordPath);
                Milestone?.Invoke("management");
                client.Send("state on");
                client.Send("bytecount 1");
                client.Send("log on");
                if (!wantsUp || hasPending) client.Send("signal SIGTERM");
            };
            client.Line += line => Handle(line, gen);
            client.Closed += () =>
            {
                if (gen != generation || mgmt != client) return;
                lastFatal = lastFatal ?? L("Sambungan ke manajemen OpenVPN terputus.", "Lost the connection to OpenVPN's management interface.");
                if (!exitWatched)
                {
                    // Without process events we cannot tell an exit from a lost connection; make sure it is gone.
                    try { process?.Kill(); } catch (Exception) { }
                    ProcessExited(-1, gen);
                }
            };
            client.Connect(port, password, DateTime.UtcNow.AddSeconds(15));
        }

        /// <summary>True when the Exited event works for this process. OpenVPN started by the interactive service may
        /// refuse the access that needs; then the service pipe and the management socket closing tell us it ended.</summary>
        bool exitWatched;

        void AttachProcess(LaunchResult result, int gen)
        {
            exitWatched = false;
            process = result.Direct;
            if (process == null)
            {
                try { process = Process.GetProcessById(result.Pid); } catch (Exception) { process = null; }
            }
            if (process != null)
            {
                var watched = process;
                try
                {
                    if (SimulateNoExitEvents) throw new System.ComponentModel.Win32Exception(5);
                    watched.Exited += (s, e) => dispatcher.BeginInvoke(new Action(() =>
                    {
                        int code;
                        try { code = watched.ExitCode; } catch (Exception) { code = -1; }
                        ProcessExited(code, gen);
                    }));
                    watched.EnableRaisingEvents = true;
                    exitWatched = true;
                }
                catch (Exception)
                {
                    AddLog("[app] " + L("Proses OpenVPN tidak bisa diawasi langsung, memakai sinyal dari layanan OpenVPN", "Cannot watch the OpenVPN process directly, using signals from the OpenVPN service"));
                }
            }
            if (result.ServicePipe != null) WatchServicePipe(result, gen);
            if (!exitWatched && result.ServicePipe == null) PollForExit(result.Pid, gen);
        }

        /// <summary>Last resort when neither the Exited event nor the service pipe can tell us OpenVPN ended.</summary>
        async void PollForExit(int pid, int gen)
        {
            while (gen == generation && HasProcess)
            {
                await Task.Delay(1000);
                bool alive;
                try { alive = !Process.GetProcessById(pid).HasExited; }
                catch (ArgumentException) { alive = false; }
                catch (Exception) { alive = true; }
                if (!alive)
                {
                    ProcessExited(-1, gen);
                    return;
                }
            }
        }

        async void WatchServicePipe(LaunchResult result, int gen)
        {
            try
            {
                while (true)
                {
                    var message = await OpenVpnLauncher.ReadMessage(result.ServicePipe, System.Threading.Timeout.InfiniteTimeSpan);
                    if (message.Length == 0) break;
                    int pid;
                    string error;
                    ConfigBuilder.ParseServiceReply(message, out pid, out error);
                    if (gen != generation) return;
                    Note(L("Layanan OpenVPN: ", "OpenVPN service: ") + error);
                    lastFatal = lastFatal ?? error;
                }
            }
            catch (Exception) { }
            if (gen == generation && !exitWatched && launch == result) ProcessExited(-1, gen);
        }

        /// <summary>The SCRV1 password waiting for OpenVPN to confirm the username. Sending both lines back to back
        /// sometimes lost the password, leaving OpenVPN waiting forever.</summary>
        string pendingPassword;

        void SendPendingPassword()
        {
            var password = pendingPassword;
            pendingPassword = null;
            if (password != null) mgmt?.Send("password \"Auth\" " + ManagementEvent.Quote(password));
        }

        void Handle(string line, int gen)
        {
            if (gen != generation || mgmt == null) return;
            Raw?.Invoke(line);
            if (pendingPassword != null && line.StartsWith("SUCCESS: 'Auth' username entered", StringComparison.Ordinal))
            {
                SendPendingPassword();
                return;
            }
            var ev = ManagementEvent.Parse(line);
            switch (ev.Kind)
            {
                case EventKind.Hold:
                    if (!wantsUp)
                    {
                        mgmt.Send("signal SIGTERM");
                        return;
                    }
                    if (restarts == 0 && authFailures == 0)
                    {
                        restarts = 1;
                        mgmt.Send("hold release");
                        return;
                    }
                    if (!Settings.AutoReconnect && authFailures == 0)
                    {
                        haltMessage = L("Koneksi terputus dan sambung ulang otomatis dimatikan.", "The connection dropped and automatic reconnect is off.");
                        mgmt.Send("signal SIGTERM");
                        return;
                    }
                    // A rejected code is retried in the next TOTP window, since servers refuse a code they have already seen.
                    var delay = authFailures > 0 ? Totp.SecondsRemaining(Totp.Now()) + 1 : Supervision.Backoff(restarts);
                    restarts++;
                    SetPhase(Phase.Reconnecting);
                    Note(delay > 0 ? L("Menyambung ulang dalam " + delay + " detik", "Reconnecting in " + delay + " seconds") : L("Menyambung ulang", "Reconnecting"));
                    var client = mgmt;
                    After(delay, () => { if (gen == generation && wantsUp) client.Send("hold release"); });
                    break;
                case EventKind.PasswordNeeded:
                    var otp = Totp.Code(Settings.TotpSeed);
                    if (ev.Name != "Auth" || otp == null)
                    {
                        haltMessage = L("OpenVPN meminta kredensial '" + ev.Name + "' yang tidak didukung app ini.", "OpenVPN asked for '" + ev.Name + "' credentials, which this app does not support.");
                        mgmt.Send("signal SIGTERM");
                        return;
                    }
                    pendingPassword = Totp.Scrv1Password(Settings.Password, otp);
                    mgmt.Send("username \"Auth\" " + ManagementEvent.Quote(Settings.Username));
                    // If the confirmation never shows up, send the password anyway.
                    After(3, () => { if (gen == generation) SendPendingPassword(); });
                    Milestone?.Invoke("password");
                    break;
                case EventKind.PasswordFailed:
                    authFailures++;
                    if (authFailures >= Supervision.MaxAuthFailures)
                    {
                        authRejected = true;
                        mgmt.Send("signal SIGTERM");
                    }
                    else Note(L("Server menolak login (" + authFailures + " dari " + Supervision.MaxAuthFailures + "), mencoba dengan kode baru",
                                "Server rejected the login (" + authFailures + " of " + Supervision.MaxAuthFailures + "), retrying with a new code"));
                    break;
                case EventKind.State:
                    Milestone?.Invoke("state:" + ev.Name);
                    var next = PhaseInfo.FromOpenVpnState(ev.Name);
                    if (next == null || !wantsUp) return;
                    if (next == Phase.Connected)
                    {
                        authFailures = 0;
                        restarts = 1;
                        ConnectedAt = ConnectedAt ?? DateTime.UtcNow;
                        everConnected = true;
                        stableSince = DateTime.UtcNow;
                        deadline = null;
                        LocalIp = ev.LocalIp;
                        if (Phase != Phase.Connected) Note(L("Tersambung, IP tunnel ", "Connected, tunnel IP ") + (ev.LocalIp ?? L("tidak diketahui", "unknown")));
                    }
                    else if (Phase == Phase.Connected)
                    {
                        stableSince = null;
                        deadline = DateTime.UtcNow.AddSeconds(Supervision.SoftRestartGrace);
                        Note(L("Koneksi terputus (" + ev.Detail + "), menyambung ulang", "Connection dropped (" + ev.Detail + "), reconnecting"));
                    }
                    if (!hasPending) SetPhase(next.Value);
                    break;
                case EventKind.ByteCount:
                    Series.Record(ev.Rx, ev.Tx, DateTime.UtcNow);
                    Changed?.Invoke();
                    break;
                case EventKind.Fatal:
                    lastFatal = ev.Detail;
                    break;
                case EventKind.Log:
                    Ingest(ev.Detail, gen);
                    if (ev.Name.Contains("F")) lastFatal = ev.Detail;
                    break;
                default:
                    break;
            }
        }

        void Ingest(string text, int gen)
        {
            if (gen != generation) return;
            AddLog(text);
        }

        void ProcessExited(int status, int gen)
        {
            if (gen != generation || !HasProcess) return;
            pendingPassword = null;
            mgmt?.Close();
            mgmt = null;
            try { launch?.ServicePipe?.Dispose(); } catch (Exception) { }
            launch = null;
            process = null;
            TryDelete(PasswordPath);
            TryDelete(SessionPath);
            ConnectedAt = null;
            LocalIp = null;
            stableSince = null;
            deadline = null;
            Milestone?.Invoke("exited");
            if (authRejected)
            {
                SetPhase(Phase.AuthFailed);
                Note(L("Login ditolak " + Supervision.MaxAuthFailures + " kali, berhenti mencoba", "Login rejected " + Supervision.MaxAuthFailures + " times, giving up"));
            }
            else if (haltMessage != null)
            {
                SetPhase(Phase.Failed, haltMessage);
            }
            else if (wantsUp && (hasPending || (Settings.AutoReconnect && everConnected)))
            {
                int delay;
                if (hasPending) delay = pendingDelay;
                else
                {
                    delay = Supervision.Backoff(failures);
                    failures++;
                    Note(L("OpenVPN berhenti (kode " + status + "), memulai ulang dalam " + delay + " detik", "OpenVPN exited (code " + status + "), restarting in " + delay + " seconds"));
                }
                hasPending = false;
                SetPhase(Phase.Reconnecting);
                generation++;
                var next = generation;
                RestartWhenNetworkIsBack(next, delay);
                return;
            }
            else if (wantsUp)
            {
                SetPhase(Phase.Failed, lastFatal ?? L("OpenVPN berhenti dengan kode " + status + ". Buka Log di Pengaturan untuk detailnya.", "OpenVPN exited with code " + status + ". Open the Log in Settings for details."));
            }
            else
            {
                SetPhase(Phase.Disconnected);
                Note(L("Terputus", "Disconnected"));
            }
            wantsUp = false;
            FlushWaiters();
        }

        async void RestartWhenNetworkIsBack(int gen, int delay)
        {
            await Task.Delay(TimeSpan.FromSeconds(delay));
            while (gen == generation && wantsUp && NetWatch.Fingerprint().Length == 0) await Task.Delay(1000);
            if (gen != generation || !wantsUp) return;
            StartOpenVpn(gen);
        }

        /// <summary>Runs every two seconds, and shortly after Windows reports an address change.</summary>
        void Supervise()
        {
            if (!wantsUp || !Settings.AutoReconnect) return;
            var fingerprint = NetWatch.Fingerprint();
            if (fingerprint.Length == 0)
            {
                if (!netDown)
                {
                    netDown = true;
                    Note(L("Jaringan terputus, menunggu jaringan kembali", "Network is down, waiting for it to come back"));
                }
                return;
            }
            netDown = false;
            if (netFingerprint.Length > 0 && fingerprint != netFingerprint)
            {
                netFingerprint = fingerprint;
                Restart(L("Jaringan berubah", "Network changed"), 0);
                return;
            }
            netFingerprint = fingerprint;
            if (stableSince.HasValue && (DateTime.UtcNow - stableSince.Value).TotalSeconds >= Supervision.StableAfter) failures = 0;
            if (deadline.HasValue && DateTime.UtcNow > deadline.Value && Phase != Phase.Connected)
            {
                var delay = Supervision.Backoff(failures);
                failures++;
                Restart(L("Belum tersambung setelah batas waktu", "Still not connected after the time limit"), delay);
            }
        }

        void DidWake()
        {
            var slept = suspendedAt.HasValue ? (DateTime.UtcNow - suspendedAt.Value).TotalSeconds : 0;
            suspendedAt = null;
            if (!wantsUp || !Settings.AutoReconnect || (slept < Supervision.LongSleep && Phase == Phase.Connected)) return;
            Restart(L("Windows bangun dari tidur", "Windows woke from sleep"), 0);
        }

        void Restart(string reason, int delay)
        {
            if (!wantsUp || !HasProcess || hasPending || authRejected || haltMessage != null) return;
            hasPending = true;
            pendingDelay = delay;
            deadline = null;
            SetPhase(Phase.Reconnecting);
            Note(reason + L(", memulai ulang OpenVPN", ", restarting OpenVPN"));
            mgmt?.Send("signal SIGTERM");
            var gen = generation;
            After(8, () =>
            {
                if (gen != generation || !HasProcess || !hasPending) return;
                if (KillProcess()) return;
                hasPending = false;
                wantsUp = false;
                SetPhase(Phase.Failed, L("OpenVPN tidak merespons perintah berhenti. Mulai ulang Windows kalau koneksi masih aktif.", "OpenVPN did not respond to the stop command. Restart Windows if the connection is still active."));
            });
        }

        /// <summary>Last resort when SIGTERM is ignored. The service cleans up routes once the process is gone.</summary>
        bool KillProcess()
        {
            var p = process;
            if (p == null) return false;
            try
            {
                p.Kill();
                Note(L("OpenVPN tidak berhenti sendiri, prosesnya dihentikan paksa", "OpenVPN did not stop on its own, its process was killed"));
                // Without an Exited event, finish the stop here instead of waiting for one that never comes.
                if (!exitWatched)
                {
                    var gen = generation;
                    After(1.5, () => ProcessExited(-1, gen));
                }
                return true;
            }
            catch (Exception) { return false; }
        }

        static void StopLaunched(LaunchResult result)
        {
            try
            {
                (result.Direct ?? Process.GetProcessById(result.Pid)).Kill();
            }
            catch (Exception) { }
            try { result.ServicePipe?.Dispose(); } catch (Exception) { }
        }

        void Fail(string message, int gen)
        {
            if (gen != generation) return;
            wantsUp = false;
            SetPhase(Phase.Failed, message);
            Note(message);
            FlushWaiters();
        }

        void FlushWaiters()
        {
            var waiters = exitWaiters.ToList();
            exitWaiters.Clear();
            foreach (var w in waiters) w();
        }

        void SetPhase(Phase phase, string message = null)
        {
            Phase = phase;
            FailMessage = message;
            Changed?.Invoke();
        }

        void Note(string text)
        {
            LastEvent = text;
            AddLog("[app] " + text);
            Changed?.Invoke();
        }

        public void ClearLog()
        {
            Logs.Clear();
            LogCleared?.Invoke();
        }

        public event Action LogCleared;

        void AddLog(string text)
        {
            var line = new LogLine { Time = DateTime.Now, Text = text };
            Logs.Add(line);
            if (Logs.Count > 500) Logs.RemoveRange(0, Logs.Count - 500);
            Logged?.Invoke(line);
        }

        void After(double seconds, Action action)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(seconds, 0.01)) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                action();
            };
            timer.Start();
        }

        /// <summary>A crash can leave an OpenVPN process from this app behind; it holds the tunnel until it is stopped.</summary>
        void TerminateStale()
        {
            if (HasProcess || !File.Exists(SessionPath)) return;
            try
            {
                var parts = File.ReadAllText(SessionPath).Split(' ');
                var p = Process.GetProcessById(int.Parse(parts[0]));
                if (p.ProcessName.Equals("openvpn", StringComparison.OrdinalIgnoreCase) && SafeStartTicks(p) == parts[1])
                {
                    p.Kill();
                    p.WaitForExit(3000);
                    Note(L("Sesi OpenVPN lama dari app ini dihentikan", "Stopped a leftover OpenVPN session from this app"));
                }
            }
            catch (Exception) { }
            TryDelete(SessionPath);
        }

        static string SafeStartTicks(Process p)
        {
            try { return p == null ? "0" : p.StartTime.ToUniversalTime().Ticks.ToString(); } catch (Exception) { return "0"; }
        }

        static int FreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        static string RandomToken()
        {
            var bytes = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { }
        }
    }
}
