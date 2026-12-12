using System;
using System.Linq;

namespace VPNConnect.Core
{
    /// <summary>Server address, port, and protocol read from an .ovpn profile, to fill in Settings when one is picked.</summary>
    public sealed class ProfileInfo
    {
        public string Host = "", Port = "", Proto = "";

        public static ProfileInfo Parse(string profile)
        {
            var info = new ProfileInfo();
            string defaultPort = null, defaultProto = null;
            foreach (var raw in (profile ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                var t = raw.Trim();
                if (t.Length == 0 || t[0] == '#' || t[0] == ';') continue;
                var parts = t.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                switch (parts[0].ToLowerInvariant())
                {
                    case "remote":
                        if (info.Host.Length > 0 || parts.Length < 2) break;
                        info.Host = parts[1];
                        if (parts.Length > 2 && ConfigBuilder.ValidPort(parts[2])) info.Port = parts[2];
                        if (parts.Length > 3) info.Proto = Normalize(parts[3]);
                        break;
                    case "port":
                    case "rport":
                        if (parts.Length > 1 && ConfigBuilder.ValidPort(parts[1])) defaultPort = defaultPort ?? parts[1];
                        break;
                    case "proto":
                        if (parts.Length > 1) defaultProto = defaultProto ?? Normalize(parts[1]);
                        break;
                }
            }
            // OpenVPN's own defaults when the profile does not say.
            if (info.Port.Length == 0) info.Port = defaultPort ?? "1194";
            if (info.Proto.Length == 0) info.Proto = defaultProto ?? "udp";
            if (!ConfigBuilder.ValidHost(info.Host)) info.Host = "";
            return info;
        }

        static string Normalize(string proto)
        {
            var p = proto.ToLowerInvariant();
            return p.StartsWith("tcp", StringComparison.Ordinal) ? "tcp-client" : p.StartsWith("udp", StringComparison.Ordinal) ? "udp" : "";
        }
    }
}
