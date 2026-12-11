using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VPNConnect.Core
{
    /// <summary>
    /// Builds the config OpenVPN runs with. The interactive service accepts only a short list of options on the
    /// command line, so everything the app needs goes into this file: the user's profile, with the lines the app
    /// owns taken out, followed by the server, keepalive, and management settings.
    /// </summary>
    public static class ConfigBuilder
    {
        static readonly HashSet<string> Owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "remote", "proto", "remote-random", "port", "rport", "connection",
            "management", "management-hold", "management-query-passwords", "management-client-user",
            "management-client-group", "management-client", "management-signal", "auth-retry",
            "log", "log-append", "daemon", "ping", "ping-restart", "ping-exit", "resolv-retry",
            "keepalive", "auth-user-pass", "verb",
        };

        public static readonly string[] Protocols = { "tcp-client", "udp" };

        public static bool ValidHost(string host) => !string.IsNullOrEmpty(host) && host.Length <= 253 && Regex.IsMatch(host, @"^[A-Za-z0-9.\-:]+$");

        public static bool ValidPort(string port)
        {
            int p;
            return int.TryParse(port, out p) && p >= 1 && p <= 65535 && port.Trim() == p.ToString();
        }

        public static string Build(string profile, string host, string port, string proto, int managementPort, string managementPasswordFile)
        {
            if (!ValidHost(host)) throw new ArgumentException("host");
            if (!ValidPort(port)) throw new ArgumentException("port");
            if (!Protocols.Contains(proto)) throw new ArgumentException("proto");

            var sb = new StringBuilder();
            string block = null;
            bool skipping = false;
            foreach (var raw in (profile ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                var t = line.Trim();
                if (block != null)
                {
                    sb.Append(line).Append("\r\n");
                    if (t.Equals("</" + block + ">", StringComparison.OrdinalIgnoreCase)) block = null;
                    continue;
                }
                if (skipping)
                {
                    if (t.Equals("</connection>", StringComparison.OrdinalIgnoreCase)) skipping = false;
                    continue;
                }
                if (t.StartsWith("<", StringComparison.Ordinal) && !t.StartsWith("</", StringComparison.Ordinal) && t.EndsWith(">", StringComparison.Ordinal))
                {
                    var name = t.Substring(1, t.Length - 2);
                    // A <connection> block carries its own remote, which would bypass the server the app picks.
                    if (name.Equals("connection", StringComparison.OrdinalIgnoreCase)) { skipping = true; continue; }
                    block = name;
                    sb.Append(line).Append("\r\n");
                    continue;
                }
                if (t.Length > 0 && t[0] != '#' && t[0] != ';' && Owned.Contains(FirstToken(t).TrimStart('-'))) continue;
                sb.Append(line).Append("\r\n");
            }

            sb.Append("\r\n# Added by VPN Connect\r\n");
            foreach (var line in new[]
            {
                "proto " + proto,
                "remote " + host + " " + port.Trim() + " " + proto,
                "auth-user-pass",
                "auth-retry interact",
                "ping 5",
                "ping-restart 15",
                "resolv-retry infinite",
                "persist-key",
                "management 127.0.0.1 " + managementPort + " " + QuotePath(managementPasswordFile),
                "management-hold",
                "management-query-passwords",
                "verb 3",
            }) sb.Append(line).Append("\r\n");
            return sb.ToString();
        }

        static string FirstToken(string line)
        {
            int i = 0;
            while (i < line.Length && !char.IsWhiteSpace(line[i])) i++;
            return line.Substring(0, i);
        }

        /// <summary>OpenVPN config syntax: backslash escapes inside double quotes.</summary>
        public static string QuotePath(string path) => "\"" + path.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

        /// <summary>Command line for the interactive service, parsed there with CommandLineToArgvW.</summary>
        public static string ServiceOptions(string configPath) => "--config \"" + configPath + "\"";

        /// <summary>The service's reply: "0x00000000\n0x0000abcd\nProcess ID" or "0x&lt;error&gt;\n&lt;function&gt;\n&lt;message&gt;".</summary>
        public static bool ParseServiceReply(string reply, out int pid, out string error)
        {
            pid = 0;
            error = null;
            var lines = (reply ?? "").TrimEnd('\0').Split('\n');
            uint code;
            if (lines.Length < 2 || !lines[0].StartsWith("0x", StringComparison.Ordinal)
                || !uint.TryParse(lines[0].Substring(2), System.Globalization.NumberStyles.HexNumber, null, out code))
            {
                error = (reply ?? "").Trim();
                return false;
            }
            if (code == 0 && lines[1].StartsWith("0x", StringComparison.Ordinal))
            {
                pid = Convert.ToInt32(lines[1].Substring(2), 16);
                return true;
            }
            error = string.Join(" ", lines.Skip(1).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray()) + " (0x" + code.ToString("x8") + ")";
            return false;
        }
    }
}
