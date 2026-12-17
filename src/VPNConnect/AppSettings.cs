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
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VPNConnect");
        public static readonly string LocalDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VPNConnect");
        static readonly string IniPath = Path.Combine(Dir, "settings.ini");
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("VPNConnect secrets v1");
        // Static initializers run top to bottom: Current must come after Dir/IniPath/Entropy, or Load() runs with
        // null paths, reads nothing, and every launch starts with empty settings.
        public static readonly AppSettings Current = new AppSettings();
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public string Host = "", Port = "", Proto = "tcp-client", ProfilePath = "", Username = "", OpenVpnOverride = "";
        public bool AutoConnect, AutoReconnect = true, AutoUpdate = true, EmulatorRelay, LockConnect;
        public string Theme = "system", Language = "en";
        public string LastRunVersion = "";
        public double Opacity = 1;
        public string Password = "", TotpSeed = "";
        /// <summary>The flat fields above always mirror the active profile, so existing reads keep working.</summary>
        public List<VpnProfile> Profiles = new List<VpnProfile>();
        public string ActiveId = "";
        /// <summary>Probe and snapshot runs work on an in-memory copy and must not touch the user's files.</summary>
        public bool Persist = true;

        public event Action Changed;

        AppSettings() { Load(); }

        void Load()
        {
            try
            {
                var ini = AtomicFile.ReadablePath(IniPath);
                if (File.Exists(ini))
                {
                    var map = File.ReadAllLines(ini)
                        .Select(l => l.Split(new[] { '=' }, 2))
                        .Where(p => p.Length == 2)
                        .GroupBy(p => p[0].Trim()).ToDictionary(g => g.Key, g => Uri.UnescapeDataString(g.Last()[1].Trim()));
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
            LoadProfiles();
            S.Apply(Language);
        }

        /// <summary>Reads "p.&lt;id&gt;.&lt;field&gt;" keys; without any, migrates the flat single profile.</summary>
        void LoadProfiles()
        {
            try
            {
                var ini = AtomicFile.ReadablePath(IniPath);
                if (File.Exists(ini))
                {
                    var map = File.ReadAllLines(ini)
                        .Select(l => l.Split(new[] { '=' }, 2))
                        .Where(kv => kv.Length == 2)
                        .GroupBy(kv => kv[0].Trim()).ToDictionary(g => g.Key, g => Uri.UnescapeDataString(g.Last()[1].Trim()));
                    var byId = new Dictionary<string, VpnProfile>();
                    foreach (var kv in map)
                    {
                        if (!kv.Key.StartsWith("p.", StringComparison.Ordinal)) continue;
                        var parts = kv.Key.Substring(2).Split(new[] { '.' }, 2);
                        if (parts.Length != 2 || parts[0].Length == 0) continue;
                        VpnProfile prof;
                        if (!byId.TryGetValue(parts[0], out prof)) byId[parts[0]] = prof = new VpnProfile { Id = parts[0] };
                        switch (parts[1])
                        {
                            case "name": prof.Name = kv.Value; break;
                            case "accent": prof.Accent = kv.Value; break;
                            case "host": prof.Host = kv.Value; break;
                            case "port": prof.Port = kv.Value; break;
                            case "proto": prof.Proto = kv.Value; break;
                            case "profilePath": prof.ProfilePath = kv.Value; break;
                            case "username": prof.Username = kv.Value; break;
                        }
                    }
                    Profiles = map.TryGetValue("order", out var order) && order.Length > 0
                        ? order.Split(',').Select(id => byId.TryGetValue(id, out var p) ? p : null).Where(p => p != null).ToList()
                        : byId.Values.ToList();
                    ActiveId = map.TryGetValue("activeId", out var a) ? a : "";
                }
            }
            catch (Exception) { }
            if (Profiles.Count == 0)
            {
                // First launch after the single-profile format: keep the same data as one named-less profile.
                var p = new VpnProfile { Host = Host, Port = Port, Proto = Proto, ProfilePath = ProfilePath, Username = Username };
                Profiles.Add(p);
                // Copy the shared secrets into the per-profile slots; the originals stay as a safety net.
                if (Persist)
                {
                    if (Password.Length > 0) WriteSecret(SecretName("password", p.Id), Password);
                    if (TotpSeed.Length > 0) WriteSecret(SecretName("totp", p.Id), TotpSeed);
                }
            }
            if (!Profiles.Any(p => p.Id == ActiveId)) ActiveId = Profiles[0].Id;
            SyncFromActive();
        }

        static string SecretName(string kind, string id) => "p-" + id + "-" + kind;

        public VpnProfile ActiveProfile => Profiles.FirstOrDefault(p => p.Id == ActiveId) ?? Profiles[0];

        /// <summary>Flat fields/secrets follow the active profile so every existing read keeps working.</summary>
        void SyncFromActive()
        {
            var p = ActiveProfile;
            Host = p.Host; Port = p.Port; Proto = p.Proto; ProfilePath = p.ProfilePath; Username = p.Username;
            var pw = ReadSecret(SecretName("password", p.Id));
            var seed = ReadSecret(SecretName("totp", p.Id));
            Password = pw.Length > 0 ? pw : Password;
            TotpSeed = seed.Length > 0 ? seed : TotpSeed;
        }

        /// <summary>Field edits land on the flat values first; fold them back into the active profile record.</summary>
        void SyncToActive()
        {
            var p = ActiveProfile;
            p.Host = Host; p.Port = Port; p.Proto = Proto; p.ProfilePath = ProfilePath; p.Username = Username;
            if (!Persist) return;
            WriteSecret(SecretName("password", p.Id), Password);
            WriteSecret(SecretName("totp", p.Id), TotpSeed);
        }

        /// <summary>Repoints the flat fields at another profile; reconnecting is the caller's job.</summary>
        public void SwitchProfile(string id)
        {
            if (id == ActiveId || Profiles.All(p => p.Id != id)) return;
            SyncToActive();
            ActiveId = id;
            Password = ""; TotpSeed = "";
            SyncFromActive();
            Save();
        }

        public void AddProfile()
        {
            SyncToActive();
            var p = new VpnProfile();
            Profiles.Add(p);
            ActiveId = p.Id;
            Password = ""; TotpSeed = "";
            SyncFromActive();
            Save();
        }

        public void RemoveActiveProfile()
        {
            if (Profiles.Count <= 1) return;
            var id = ActiveId;
            if (Persist)
            {
                WriteSecret(SecretName("password", id), "");
                WriteSecret(SecretName("totp", id), "");
            }
            Profiles.RemoveAll(p => p.Id == id);
            ActiveId = Profiles[0].Id;
            Password = ""; TotpSeed = "";
            SyncFromActive();
            Save();
        }

        /// <summary>Name and accent persist immediately so the theme follows the moment they are picked.</summary>
        public void SetProfileMeta(string name = null, string accent = null)
        {
            var p = ActiveProfile;
            if (name != null) p.Name = name;
            if (accent != null) p.Accent = accent;
            Save();
        }

        public void Save()
        {
            S.Apply(Language);
            SyncToActive();
            if (Persist)
            {
                try
                {
                    Directory.CreateDirectory(Dir);
                    var map = new Dictionary<string, string>
                    {
                        { "host", Host }, { "port", Port }, { "proto", Proto }, { "profilePath", ProfilePath },
                        { "username", Username }, { "openvpnOverride", OpenVpnOverride },
                        { "autoConnect", AutoConnect ? "1" : "0" }, { "autoReconnect", AutoReconnect ? "1" : "0" }, { "autoUpdate", AutoUpdate ? "1" : "0" },
                        { "emulatorRelay", EmulatorRelay ? "1" : "0" }, { "lockConnect", LockConnect ? "1" : "0" },
                        { "theme", Theme }, { "language", Language }, { "lastRunVersion", LastRunVersion },
                        { "opacity", Opacity.ToString(System.Globalization.CultureInfo.InvariantCulture) },
                        { "activeId", ActiveId }, { "order", string.Join(",", Profiles.Select(p => p.Id).ToArray()) },
                    };
                    foreach (var prof in Profiles)
                    {
                        var k = "p." + prof.Id + ".";
                        map[k + "name"] = prof.Name; map[k + "accent"] = prof.Accent;
                        map[k + "host"] = prof.Host; map[k + "port"] = prof.Port; map[k + "proto"] = prof.Proto;
                        map[k + "profilePath"] = prof.ProfilePath; map[k + "username"] = prof.Username;
                    }
                    AtomicFile.Write(IniPath, Encoding.UTF8.GetBytes(string.Join("\r\n", map.Select(kv => kv.Key + "=" + Uri.EscapeDataString(kv.Value ?? "")).ToArray()) + "\r\n"));
                    WriteSecret("password", Password);
                    WriteSecret("totp", TotpSeed);
                }
                catch (Exception) { }
            }
            Changed?.Invoke();
        }

        static string ReadSecret(string name)
        {
            var path = Path.Combine(Dir, name + ".bin");
            // A torn .bin fails to decrypt; fall back to the copy kept by the previous write.
            foreach (var candidate in new[] { path, path + ".bak" })
            {
                try
                {
                    if (!File.Exists(candidate)) continue;
                    return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(candidate), Entropy, DataProtectionScope.CurrentUser));
                }
                catch (Exception) { }
            }
            return "";
        }

        static void WriteSecret(string name, string value)
        {
            var path = Path.Combine(Dir, name + ".bin");
            if (string.IsNullOrEmpty(value))
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
                return;
            }
            AtomicFile.Write(path, ProtectedData.Protect(Encoding.UTF8.GetBytes(value), Entropy, DataProtectionScope.CurrentUser));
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
            backup.Account.DisplayName = ActiveProfile.Name;
            backup.Account.Accent = ActiveProfile.Accent;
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

        /// <summary>Replaces the active profile with a backup, keeping its custom name unless the file has one.</summary>
        public void Apply(BackupData backup)
        {
            var prof = ActiveProfile;
            prof.Name = backup.Account.DisplayName.Length > 0 ? backup.Account.DisplayName : prof.Name;
            prof.Accent = backup.Account.Accent.Length > 0 ? backup.Account.Accent : prof.Accent;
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
