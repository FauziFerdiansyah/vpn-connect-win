using System;
using System.Globalization;

namespace VPNConnect.Core
{
    public enum EventKind { Hold, PasswordNeeded, PasswordFailed, State, ByteCount, Fatal, Log, Other }

    /// <summary>One line from OpenVPN's management interface.</summary>
    public sealed class ManagementEvent
    {
        public EventKind Kind = EventKind.Other;
        public string Name = "";
        public string Detail = "";
        public string LocalIp;
        public ulong Rx, Tx;

        static readonly ManagementEvent OtherEvent = new ManagementEvent();

        public static ManagementEvent Parse(string line)
        {
            if (line == null) return OtherEvent;
            if (line.StartsWith(">HOLD:", StringComparison.Ordinal)) return new ManagementEvent { Kind = EventKind.Hold };
            string rest;
            if (Body(line, ">PASSWORD:", out rest))
            {
                var parts = rest.Split('\'');
                var kind = parts.Length > 1 ? parts[1] : "";
                if (rest.StartsWith("Need ", StringComparison.Ordinal)) return new ManagementEvent { Kind = EventKind.PasswordNeeded, Name = kind };
                if (rest.StartsWith("Verification Failed", StringComparison.Ordinal)) return new ManagementEvent { Kind = EventKind.PasswordFailed, Name = kind };
                return OtherEvent;
            }
            if (Body(line, ">STATE:", out rest))
            {
                var f = rest.Split(',');
                if (f.Length < 2) return OtherEvent;
                return new ManagementEvent
                {
                    Kind = EventKind.State,
                    Name = f[1],
                    Detail = f.Length > 2 ? f[2] : "",
                    LocalIp = f.Length > 3 && f[3].Length > 0 ? f[3] : null,
                };
            }
            if (Body(line, ">BYTECOUNT:", out rest))
            {
                var f = rest.Split(',');
                ulong rx, tx;
                if (f.Length != 2 || !ulong.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out rx)
                    || !ulong.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out tx)) return OtherEvent;
                return new ManagementEvent { Kind = EventKind.ByteCount, Rx = rx, Tx = tx };
            }
            if (Body(line, ">FATAL:", out rest)) return new ManagementEvent { Kind = EventKind.Fatal, Detail = rest };
            if (Body(line, ">LOG:", out rest))
            {
                // ">LOG:1700000000,I,message", the message itself may contain commas.
                var first = rest.IndexOf(',');
                var second = first < 0 ? -1 : rest.IndexOf(',', first + 1);
                if (second < 0) return OtherEvent;
                return new ManagementEvent { Kind = EventKind.Log, Name = rest.Substring(first + 1, second - first - 1), Detail = rest.Substring(second + 1) };
            }
            return OtherEvent;
        }

        static bool Body(string line, string prefix, out string rest)
        {
            rest = line.StartsWith(prefix, StringComparison.Ordinal) ? line.Substring(prefix.Length) : null;
            return rest != null;
        }

        /// <summary>Quote an argument for the management interface, which treats backslash and double quote as special.</summary>
        public static string Quote(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    public enum Phase { Disconnected, Preparing, Connecting, Connected, Reconnecting, Disconnecting, AuthFailed, Failed }

    public static class PhaseInfo
    {
        public static bool IsActive(this Phase p) =>
            p == Phase.Preparing || p == Phase.Connecting || p == Phase.Connected || p == Phase.Reconnecting || p == Phase.Disconnecting;

        public static bool IsWorking(this Phase p) =>
            p == Phase.Preparing || p == Phase.Connecting || p == Phase.Reconnecting || p == Phase.Disconnecting;

        public static Phase? FromOpenVpnState(string name)
        {
            switch (name)
            {
                case "CONNECTED": return Phase.Connected;
                case "RECONNECTING": return Phase.Reconnecting;
                case "CONNECTING": case "WAIT": case "AUTH": case "GET_CONFIG": case "ASSIGN_IP":
                case "ADD_ROUTES": case "RESOLVE": case "TCP_CONNECT": case "AUTH_PENDING":
                    return Phase.Connecting;
                default: return null;
            }
        }
    }

    /// <summary>Retry timing shared with the CLI supervisor and the Mac app.</summary>
    public static class Supervision
    {
        public static readonly int[] BackoffSeconds = { 0, 2, 5, 10, 20, 30, 60 };
        public const int MaxAuthFailures = 3;
        public const double ConnectTimeout = 45;
        public const double SoftRestartGrace = 20;
        public const double StableAfter = 30;
        public const double LongSleep = 40;

        public static int Backoff(int failures) => BackoffSeconds[Math.Min(Math.Max(failures, 0), BackoffSeconds.Length - 1)];
    }

    public static class OpenVpnText
    {
        /// <summary>Console lines start with "2026-11-29 14:00:00 "; the log view shows its own clock.</summary>
        public static string StripTimestamp(string line)
        {
            if (line.Length > 20 && line[4] == '-' && line[7] == '-' && line[10] == ' ' && line[13] == ':' && line[16] == ':' && line[19] == ' ')
                return line.Substring(20);
            return line;
        }
    }
}
