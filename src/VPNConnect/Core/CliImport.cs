using System;
using System.Collections.Generic;

namespace VPNConnect.Core
{
    public sealed class CliConfig
    {
        public string TotpSeed = "", Username = "", Password = "", Host = "", Port = "", Proto = "";
    }

    public static class CliImport
    {
        /// <summary>Reads the plain KEY="value" assignments at the top of the vpn-m1 CLI's auto-connect-vpn.sh.</summary>
        public static CliConfig Parse(string text)
        {
            var cfg = new CliConfig();
            var setters = new Dictionary<string, Action<string>>
            {
                { "TOTP_SEED", v => { if (cfg.TotpSeed.Length == 0) cfg.TotpSeed = v; } },
                { "VPN_USERNAME", v => { if (cfg.Username.Length == 0) cfg.Username = v; } },
                { "VPN_PASSWORD", v => { if (cfg.Password.Length == 0) cfg.Password = v; } },
                { "VPN_REMOTE_HOST", v => { if (cfg.Host.Length == 0) cfg.Host = v; } },
                { "VPN_REMOTE_PORT", v => { if (cfg.Port.Length == 0) cfg.Port = v; } },
                { "VPN_REMOTE_PROTO", v => { if (cfg.Proto.Length == 0) cfg.Proto = v; } },
            };
            foreach (var raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith("export ", StringComparison.Ordinal)) line = line.Substring(7).Trim();
                var eq = line.IndexOf('=');
                Action<string> set;
                if (eq <= 0 || !setters.TryGetValue(line.Substring(0, eq), out set)) continue;
                var value = line.Substring(eq + 1);
                if (value.Length > 0 && (value[0] == '"' || value[0] == '\''))
                {
                    var end = value.IndexOf(value[0], 1);
                    if (end < 0) continue;
                    value = value.Substring(1, end - 1);
                }
                else
                {
                    var hash = value.IndexOf('#');
                    value = (hash >= 0 ? value.Substring(0, hash) : value).Trim();
                }
                set(value);
            }
            return cfg;
        }
    }
}
