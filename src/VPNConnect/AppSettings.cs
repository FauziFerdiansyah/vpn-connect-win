using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using VPNConnect.Core;
using static VPNConnect.S;

namespace VPNConnect
{
    /// <summary>
    /// Plain settings live in %APPDATA%\VPNConnect\settings.ini. The password and TOTP seed are encrypted with
    /// Windows DPAPI for the current user and never written in the clear.
    /// </summary>
    sealed class AppSettings
    {
        public static readonly AppSettings Current = new AppSettings();

        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VPNConnect");
        public static readonly string LocalDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VPNConnect");
        static readonly string IniPath = Path.Combine(Dir, "settings.ini");
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("VPNConnect secrets v1");
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public string Host = "", Port = "", Proto = "tcp-client", ProfilePath = "", Username = "", OpenVpnOverride = "";
        public bool AutoConnect, AutoReconnect = true, AutoUpdate = true, EmulatorRelay, LockConnect;
        public string Theme = "system", Language = "en";
        public string LastRunVersion = "";
        public double Opacity = 1;
        public string Password = "", TotpSeed = "";
        /// <summary>Probe and snapshot runs work on an in-memory copy and must not touch the user's files.</summary>
        public bool Persist = true;

        public event Action Changed;

        AppSettings() { Load(); }

        void Load()
        {
            try
            {
                if (File.Exists(IniPath))
                {
                    var map = File.ReadAllLines(IniPath)
                        .Select(l => l.Split(new[] { '=' }, 2))
                        .Where(p => p.Length == 2)
                        .ToDictionary(p => p[0].Trim(), p => Uri.UnescapeDataString(p[1].Trim()));
                    Func<string, string, string> get = (k, d) => map.ContainsKey(k) ? map[k] : d;
                    Host = get("host", Host);
                    Port = get("port", Port);
                    Proto = ConfigBuilder.Protocols.Contains(get("proto", Proto)) ? get("proto", Proto) : "tcp-client";
                    ProfilePath = get("profilePath", ProfilePath);
                    Username = get("username", Username);
                    OpenVpnOverride = get("openvpnOverride", OpenVpnOverride);
                    AutoConnect = get("autoConnect", "0") == "1";
                    AutoReconnect = get("autoReconnect", "1") == "1";
                    AutoUpdate = get("autoUpdate", "1") == "1";
                    EmulatorRelay = get("emulatorRelay", "0") == "1";
                    LockConnect = get("lockConnect", "0") == "1";
                    Theme = get("theme", Theme);
                    LastRunVersion = get("lastRunVersion", "");
                    Language = get("language", Language);
                    double opacity;
                    if (double.TryParse(get("opacity", "1"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out opacity))
                        Opacity = Math.Min(Math.Max(opacity, 0.3), 1);
                }
            }
            catch (Exception) { }
            Password = ReadSecret("password");
            TotpSeed = ReadSecret("totp");
            S.Apply(Language);
        }

        public void Save()
        {
            S.Apply(Language);
            if (Persist)
            {
                try
                {
                    Directory.CreateDirectory(Dir);
                    var lines = new Dictionary<string, string>
                    {
                        { "host", Host }, { "port", Port }, { "proto", Proto }, { "profilePath", ProfilePath },
                        { "username", Username }, { "openvpnOverride", OpenVpnOverride },
                        { "autoConnect", AutoConnect ? "1" : "0" }, { "autoReconnect", AutoReconnect ? "1" : "0" }, { "autoUpdate", AutoUpdate ? "1" : "0" },
                        { "emulatorRelay", EmulatorRelay ? "1" : "0" }, { "lockConnect", LockConnect ? "1" : "0" },
                        { "theme", Theme }, { "language", Language }, { "lastRunVersion", LastRunVersion },
                        { "opacity", Opacity.ToString(System.Globalization.CultureInfo.InvariantCulture) },
                    }.Select(kv => kv.Key + "=" + Uri.EscapeDataString(kv.Value ?? ""));
                    File.WriteAllLines(IniPath, lines.ToArray());
                    WriteSecret("password", Password);
                    WriteSecret("totp", TotpSeed);
                }
                catch (Exception) { }
            }
            Changed?.Invoke();
        }

        static string ReadSecret(string name)
        {
            try
            {
                var path = Path.Combine(Dir, name + ".bin");
                if (!File.Exists(path)) return "";
                var plain = ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception) { return ""; }
        }

        static void WriteSecret(string name, string value)
        {
            var path = Path.Combine(Dir, name + ".bin");
            if (string.IsNullOrEmpty(value))
            {
                if (File.Exists(path)) File.Delete(path);
                return;
            }
            File.WriteAllBytes(path, ProtectedData.Protect(Encoding.UTF8.GetBytes(value), Entropy, DataProtectionScope.CurrentUser));
        }

        public string OpenVpnPath => OpenVpnLauncher.Find(OpenVpnOverride);

        public List<string> Missing()
        {
            var out_ = new List<string>();
            if (!ConfigBuilder.ValidHost(Host.Trim())) out_.Add(L("alamat server", "server address"));
            if (!ConfigBuilder.ValidPort(Port)) out_.Add("port");
            if (!File.Exists(ProfilePath)) out_.Add(L("berkas profil .ovpn", ".ovpn profile file"));
            if (Username.Length == 0) out_.Add(L("nama pengguna", "username"));
            if (Password.Length == 0) out_.Add(L("kata sandi", "password"));
            if (Totp.Code(TotpSeed) == null) out_.Add("seed TOTP");
            if (OpenVpnPath == null) out_.Add(L("OpenVPN (pasang ulang VPN Connect)", "OpenVPN (reinstall VPN Connect)"));
            return out_;
        }

        /// <summary>Everything a new PC, Mac, or Android phone needs, ready to be encrypted into a .vpnc file.</summary>
        public BackupData MakeBackup()
        {
            var backup = new BackupData { ExportedFrom = "windows", ExportedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ") };
            backup.Server.Host = Host.Trim();
            backup.Server.Port = Port;
            backup.Server.Proto = Proto;
            backup.Account.Username = Username;
            backup.Account.Password = Password;
            backup.Account.TotpSeed = TotpSeed;
            try
            {
                if (File.Exists(ProfilePath)) backup.Profile = new BackupProfile { Name = Path.GetFileName(ProfilePath), Content = File.ReadAllText(ProfilePath) };
            }
            catch (Exception) { }
            backup.Preferences.AutoConnect = AutoConnect;
            backup.Preferences.AutoReconnect = AutoReconnect;
            backup.Preferences.Theme = Theme;
            backup.Preferences.Language = Language;
            return backup;
        }

        /// <summary>Replaces the current setup with a backup. The profile goes into this app's own folder.</summary>
        public void Apply(BackupData backup)
        {
            if (backup.Profile != null && !string.IsNullOrEmpty(backup.Profile.Content))
            {
                var dir = Path.Combine(Dir, "profiles");
                Directory.CreateDirectory(dir);
                var safe = new string(Path.GetFileName(backup.Profile.Name ?? "").Where(c => char.IsLetterOrDigit(c) || "._- ".IndexOf(c) >= 0).ToArray());
                var name = safe.Length == 0 || safe.StartsWith(".") ? "profile.ovpn" : safe;
                var path = Path.Combine(dir, name);
                File.WriteAllText(path, backup.Profile.Content);
                ProfilePath = path;
            }
            Host = backup.Server.Host ?? "";
            Port = backup.Server.Port ?? "";
            Proto = ConfigBuilder.Protocols.Contains(backup.Server.Proto) ? backup.Server.Proto : "tcp-client";
            Username = backup.Account.Username ?? "";
            Password = backup.Account.Password ?? "";
            TotpSeed = backup.Account.TotpSeed ?? "";
            AutoConnect = backup.Preferences.AutoConnect;
            AutoReconnect = backup.Preferences.AutoReconnect;
            if (new[] { "system", "light", "dark" }.Contains(backup.Preferences.Theme)) Theme = backup.Preferences.Theme;
            if (new[] { "system", "id", "en" }.Contains(backup.Preferences.Language)) Language = backup.Preferences.Language;
            Save();
        }

        public bool LaunchAtLogin
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey)) return key?.GetValue("VPNConnect") != null;
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue("VPNConnect", "\"" + Environment.ProcessPath + "\" --background");
                    else key.DeleteValue("VPNConnect", false);
                }
            }
        }
    }
}
