using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Threading;
using VPNConnect.Core;
using static VPNConnect.S;

namespace VPNConnect
{
    public enum UpdateState { Idle, Checking, UpToDate, Available, Downloading, Ready, Installing, Failed }

    /// <summary>
    /// Keeps the app on the latest GitHub release. Checks at launch and every six hours, downloads the setup in the
    /// background, and verifies it against GitHub's SHA-256 digest. Installing runs that setup silently: it closes this
    /// app, replaces it, and opens it again, and a VPN that was up connects again. Windows asks for admin approval
    /// once per update because the app lives in Program Files.
    /// </summary>
    sealed class Updater
    {
        public static readonly Updater Shared = new Updater();
        const string LatestUrl = "https://api.github.com/repos/FauziFerdiansyah/vpn-connect-win/releases/latest";
        const string ManifestUrl = "https://github.com/FauziFerdiansyah/vpn-connect-win/releases/latest/download/latest.json";
        static string TagManifestUrl(string version) => "https://github.com/FauziFerdiansyah/vpn-connect-win/releases/download/v" + version + "/latest.json";

        /// <summary>latest.json first (no rate limit); the GitHub API only for releases made before the manifest existed.</summary>
        static async Task<ReleaseInfo> FetchLatest()
        {
            try
            {
                using (var client = Client())
                {
                    var manifest = Updates.ParseManifest(await client.DownloadStringTaskAsync(ManifestUrl));
                    if (manifest != null) return manifest;
                }
            }
            catch (WebException) { }
            using (var client = Client()) return Updates.ParseLatest(await client.DownloadStringTaskAsync(LatestUrl), ".exe");
        }
        static string ResumeMarker => Path.Combine(AppSettings.LocalDir, "resume-after-update");

        public UpdateState State { get; private set; } = UpdateState.Idle;
        public ReleaseInfo Release { get; private set; }
        public string Error { get; private set; }
        public event Action Changed;
        /// <summary>Download progress 0..1, or null while the size is unknown or the step has no measurable progress.</summary>
        public double? Progress { get; private set; }
        public long ReceivedBytes { get; private set; }
        public long TotalBytes { get; private set; }
        public bool Verifying { get; private set; }
        /// <summary>A short beat at 100% between the download and the checks, so the full bar registers.</summary>
        public bool DownloadDone { get; private set; }
        /// <summary>Used by the --update-test self-test to pretend to be an older version.</summary>
        public string VersionOverride;
        string staged;

        /// <summary>Puts the updater in a fixed state so the snapshot harness can render the update card.</summary>
        internal void SimulateForSnapshot(UpdateState state, ReleaseInfo release, double? progress, long received, long total, bool verifying = false, bool done = false)
        {
            DownloadDone = done;
            Release = release;
            Progress = progress;
            ReceivedBytes = received;
            TotalBytes = total;
            Verifying = verifying;
            State = state;
            Error = null;
        }

        public string CurrentVersion
        {
            get
            {
                if (VersionOverride != null) return VersionOverride;
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }

        /// <summary>Set once after the app starts on a newer version than last time; the panel shows what changed.</summary>
        public string JustUpdatedVersion { get; private set; }
        public string[] JustUpdatedHighlights { get; private set; } = new string[0];

        public void DismissUpdated()
        {
            JustUpdatedVersion = null;
            Changed?.Invoke();
        }

        /// <summary>Compares this version with the one that ran last time, so any update is announced once.</summary>
        async void AnnounceIfUpdated()
        {
            var settings = AppSettings.Current;
            // Versions before 1.0.4 did not record themselves; an existing setup means this is an update too.
            var previous = settings.LastRunVersion.Length > 0 ? settings.LastRunVersion : settings.Host.Length > 0 ? "0" : "";
            if (previous != CurrentVersion)
            {
                settings.LastRunVersion = CurrentVersion;
                settings.Save();
            }
            if (string.IsNullOrEmpty(previous) || !Updates.IsNewer(CurrentVersion, previous)) return;
            JustUpdatedVersion = CurrentVersion;
            Changed?.Invoke();
            try
            {
                string notes;
                try
                {
                    using (var client = Client()) notes = Updates.ParseManifest(await client.DownloadStringTaskAsync(TagManifestUrl(CurrentVersion)))?.Notes;
                }
                catch (WebException) { notes = null; }
                if (notes == null)
                    using (var client = Client()) notes = Updates.ParseBody(await client.DownloadStringTaskAsync("https://api.github.com/repos/FauziFerdiansyah/vpn-connect-win/releases/tags/v" + CurrentVersion));
                if (JustUpdatedVersion != CurrentVersion) return;
                JustUpdatedHighlights = Updates.Highlights(notes);
                Changed?.Invoke();
            }
            catch (Exception) { }
        }

        public void Start()
        {
            AnnounceIfUpdated();
            var first = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            first.Tick += async (s, e) =>
            {
                first.Stop();
                await Check();
            };
            first.Start();
            var every = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
            every.Tick += async (s, e) => await Check();
            every.Start();
        }

        void Set(UpdateState state, string error = null)
        {
            State = state;
            Error = error;
            Changed?.Invoke();
        }

        static WebClient Client()
        {
            // .NET 4.5 does not offer TLS 1.2 by default, and GitHub requires it.
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            var client = new WebClient();
            client.Headers[HttpRequestHeader.UserAgent] = "VPNConnect-win";
            client.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
            return client;
        }

        public async Task Check()
        {
            if (State == UpdateState.Checking || State == UpdateState.Downloading || State == UpdateState.Installing || State == UpdateState.Ready) return;
            Set(UpdateState.Checking);
            try
            {
                var release = await FetchLatest();
                if (release == null)
                {
                    Set(UpdateState.Failed, L("Info rilis di GitHub tidak terbaca.", "Could not read the release info on GitHub."));
                    return;
                }
                if (!Updates.IsNewer(release.Version, CurrentVersion))
                {
                    Set(UpdateState.UpToDate);
                    return;
                }
                Release = release;
                Set(UpdateState.Available);
                if (AppSettings.Current.AutoUpdate) await Download();
            }
            catch (Exception e)
            {
                Set(UpdateState.Failed, L("Tidak bisa mengecek pembaruan: ", "Could not check for updates: ") + e.Message);
            }
        }

        public async Task UpdateNow()
        {
            if (State == UpdateState.Available) await Download();
            if (State == UpdateState.Ready) Install();
        }

        async Task Download()
        {
            var release = Release;
            if (release?.Sha256 == null)
            {
                Set(UpdateState.Failed, L("Rilis tidak punya hash SHA-256, jadi tidak dipasang otomatis.", "The release has no SHA-256 hash, so it is not installed automatically."));
                return;
            }
            Progress = 0;
            ReceivedBytes = 0;
            TotalBytes = 0;
            Verifying = false;
            DownloadDone = false;
            Set(UpdateState.Downloading);
            var dir = Path.Combine(Path.GetTempPath(), "VPNConnect-update");
            var path = Path.Combine(dir, Path.GetFileName(release.AssetName));
            try
            {
                Directory.CreateDirectory(dir);
                if (File.Exists(path)) File.Delete(path);
                using (var client = Client())
                {
                    var lastReport = DateTime.MinValue;
                    client.DownloadProgressChanged += (s, e) =>
                    {
                        ReceivedBytes = e.BytesReceived;
                        TotalBytes = e.TotalBytesToReceive;
                        Progress = e.TotalBytesToReceive > 0 ? Math.Min(1.0, (double)e.BytesReceived / e.TotalBytesToReceive) : (double?)null;
                        // About ten updates a second is plenty for the progress bar.
                        if ((DateTime.UtcNow - lastReport).TotalMilliseconds < 100 && e.BytesReceived < e.TotalBytesToReceive) return;
                        lastReport = DateTime.UtcNow;
                        Changed?.Invoke();
                    };
                    await client.DownloadFileTaskAsync(release.AssetUrl, path);
                }
                Progress = 1;
                DownloadDone = true;
                Changed?.Invoke();
                await Task.Delay(900);
                DownloadDone = false;
                Progress = null;
                Verifying = true;
                Changed?.Invoke();
                await Task.Delay(400);
                string hash;
                using (var file = File.OpenRead(path))
                using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
                if (hash != release.Sha256)
                {
                    File.Delete(path);
                    Set(UpdateState.Failed, L("Hash unduhan tidak cocok dengan rilis di GitHub; tidak dipasang.", "The download's hash does not match the GitHub release; not installed."));
                    return;
                }
                staged = path;
                Set(UpdateState.Ready);
            }
            catch (Exception e)
            {
                Set(UpdateState.Failed, L("Pembaruan gagal diunduh: ", "Could not download the update: ") + e.Message);
            }
        }

        /// <summary>Starts the verified setup. It closes this app through --quit, so nothing else happens here.</summary>
        public Process Install()
        {
            if (State != UpdateState.Ready || staged == null) return null;
            try
            {
                if (VpnController.Shared.Phase.IsActive())
                {
                    Directory.CreateDirectory(AppSettings.LocalDir);
                    File.WriteAllText(ResumeMarker, DateTime.UtcNow.ToString("o"));
                }
                var process = Process.Start(new ProcessStartInfo(staged, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH=1") { UseShellExecute = true });
                Set(UpdateState.Installing);
                return process;
            }
            catch (Win32Exception e) when (e.NativeErrorCode == 1223)
            {
                TryDelete(ResumeMarker);
                Set(UpdateState.Ready, L("Pemasangan dibatalkan di jendela izin Windows.", "Installation was cancelled in the Windows permission prompt."));
            }
            catch (Exception e)
            {
                TryDelete(ResumeMarker);
                Set(UpdateState.Failed, L("Pembaruan tidak bisa dipasang: ", "Could not install the update: ") + e.Message);
            }
            return null;
        }

        /// <summary>After an update that interrupted a session, connect again once.</summary>
        public static bool TakeResumeMarker()
        {
            try
            {
                if (!File.Exists(ResumeMarker)) return false;
                var fresh = (DateTime.UtcNow - File.GetLastWriteTimeUtc(ResumeMarker)).TotalMinutes < 10;
                File.Delete(ResumeMarker);
                return fresh;
            }
            catch (Exception) { return false; }
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { }
        }
    }
}
