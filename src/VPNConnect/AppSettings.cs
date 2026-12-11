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
        public bool AutoConnect, AutoReconnect = true, AutoUpdate = true;
        public string Theme = "system", Language = "en";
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
                    Theme = get("theme", Theme);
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
                        { "theme", Theme }, { "language", Language },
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
                    if (value) key.SetValue("VPNConnect", "\"" + System.Reflection.Assembly.GetEntryAssembly().Location + "\" --background");
                    else key.DeleteValue("VPNConnect", false);
                }
            }
        }

        /// <summary>Copies what it can from the vpn-m1 CLI script and reports what it took.</summary>
        public string ImportCli(string text, out bool ok)
        {
            var cfg = CliImport.Parse(text);
            var taken = new List<string>();
            Action<string, string, Action<string>> take = (value, label, set) =>
            {
                if (string.IsNullOrEmpty(value)) return;
                set(value);
                taken.Add(label);
            };
            take(cfg.Host, L("server", "server"), v => Host = v);
            take(cfg.Port, "port", v => Port = v);
            take(ConfigBuilder.Protocols.Contains(cfg.Proto) ? cfg.Proto : "", L("protokol", "protocol"), v => Proto = v);
            take(cfg.Username, L("nama pengguna", "username"), v => Username = v);
            take(cfg.Password, L("kata sandi", "password"), v => Password = v);
            take(cfg.TotpSeed, "seed TOTP", v => TotpSeed = v);
            ok = taken.Count > 0;
            if (!ok) return L("Skrip itu tidak berisi pengaturan VPN yang dikenali.", "That script has no VPN settings this app recognizes.");
            Save();
            return L("Tersalin: ", "Copied: ") + string.Join(", ", taken.ToArray()) + ".";
        }
    }
}
