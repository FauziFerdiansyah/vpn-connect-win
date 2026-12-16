using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VPNConnect
{
    /// <summary>
    /// A tiny HTTP CONNECT proxy that lets an emulator or VM borrow this PC's network (and therefore the VPN).
    /// Emulators on a virtual switch or a bridged adapter bypass the host routing table, so a TUN VPN cannot see
    /// their traffic; pointing the emulator at this proxy makes its connections leave through the host instead.
    /// Bound to every interface while enabled. The first listen may bring up the Windows firewall prompt once.
    /// </summary>
    static class EmulatorRelay
    {
        public const int Port = 8866;

        static TcpListener listener;
        static CancellationTokenSource cts;

        public static bool Enabled
        {
            get { return AppSettings.Current.EmulatorRelay; }
            set
            {
                AppSettings.Current.EmulatorRelay = value;
                AppSettings.Current.Save();
                if (value) Start(); else Stop();
            }
        }

        public static void StartIfEnabled() { if (Enabled) Start(); }

        public static void Start()
        {
            if (listener != null) return;
            cts = new CancellationTokenSource();
            listener = new TcpListener(IPAddress.Any, Port);
            try { listener.Start(); } catch (Exception) { listener = null; return; }
            var token = cts.Token;
            Task.Run(async () =>
            {
                while (!token.IsCancellationRequested)
                {
                    TcpClient client;
                    try { client = await listener.AcceptTcpClientAsync(); }
                    catch (Exception) { break; }
                    var _ = Serve(client);
                }
            });
        }

        public static void Stop()
        {
            try { cts?.Cancel(); } catch (Exception) { }
            try { listener?.Stop(); } catch (Exception) { }
            listener = null; cts = null;
        }

        /// <summary>One proxy client: read the request head, open the target, then pump bytes both ways.</summary>
        static async Task Serve(TcpClient client)
        {
            using (client)
            {
                try
                {
                    var net = client.GetStream();
                    var buffer = new byte[16384];
                    var head = new List<byte>();
                    int split = -1;
                    while (split < 0 && head.Count < buffer.Length)
                    {
                        int n = await net.ReadAsync(buffer, 0, buffer.Length);
                        if (n <= 0) return;
                        for (int i = 0; i < n; i++) head.Add(buffer[i]);
                        var text = Encoding.ASCII.GetString(head.ToArray());
                        split = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                    }
                    if (split < 0) return;
                    var headText = Encoding.ASCII.GetString(head.Take(split).ToArray());
                    var rest = head.Skip(split + 4).ToArray();

                    string targetHost; int targetPort; byte[] forward;
                    var line = headText.Split(new[] { "\r\n" }, StringSplitOptions.None)[0];
                    var parts = line.Split(' ');
                    if (parts.Length >= 2 && parts[0].Equals("CONNECT", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!HostPort(parts[1], 443, out targetHost, out targetPort)) return;
                        forward = null;
                    }
                    else if (parts.Length >= 3 && parts[1].StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                    {
                        // rewrite "GET http://h:8080/x" into "GET /x" for the origin server
                        var authority = parts[1].Substring("http://".Length);
                        var path = "/";
                        var slash = authority.IndexOf('/');
                        if (slash >= 0) { path = authority.Substring(slash); authority = authority.Substring(0, slash); }
                        if (!HostPort(authority, 80, out targetHost, out targetPort)) return;
                        var lines = headText.Split(new[] { "\r\n" }, StringSplitOptions.None);
                        lines[0] = parts[0] + " " + path + " " + parts[2];
                        var rewritten = Encoding.ASCII.GetBytes(string.Join("\r\n", lines) + "\r\n\r\n");
                        forward = rewritten.Concat(rest).ToArray();
                    }
                    else return;

                    using (var upstream = new TcpClient())
                    {
                        await upstream.ConnectAsync(targetHost, targetPort);
                        var up = upstream.GetStream();
                        if (forward == null)
                        {
                            var ok = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n");
                            await net.WriteAsync(ok, 0, ok.Length);
                            if (rest.Length > 0) await up.WriteAsync(rest, 0, rest.Length);
                        }
                        else await up.WriteAsync(forward, 0, forward.Length);
                        var a = up.CopyToAsync(net);
                        var b = net.CopyToAsync(up);
                        await Task.WhenAny(a, b);
                    }
                }
                catch (Exception) { }
            }
        }

        static bool HostPort(string authority, int defaultPort, out string host, out int port)
        {
            host = null; port = defaultPort;
            var trimmed = (authority ?? "").Trim();
            if (trimmed.Length == 0) return false;
            if (trimmed.StartsWith("["))   // [v6]:port
            {
                var end = trimmed.IndexOf(']');
                if (end < 0) return false;
                host = trimmed.Substring(1, end - 1);
                var tail = trimmed.Substring(end + 1);
                if (tail.StartsWith(":")) int.TryParse(tail.Substring(1), out port);
            }
            else
            {
                var colon = trimmed.LastIndexOf(':');
                int parsed;
                if (colon >= 0 && int.TryParse(trimmed.Substring(colon + 1), out parsed))
                {
                    host = trimmed.Substring(0, colon); port = parsed;
                }
                else host = trimmed;
            }
            return host.Length > 0 && port > 0 && port <= 65535;
        }

        /// <summary>IPv4 addresses an emulator on this network can reach: LAN/host-only, no loopback/link-local/TUN.</summary>
        public static string[] LocalAddresses()
        {
            try
            {
                var list = new List<string>();
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    var desc = (ni.Description + " " + ni.Name).ToLowerInvariant();
                    if (desc.Contains("tap") || desc.Contains("wintun") || desc.Contains("loopback") || desc.Contains("vpn")) continue;
                    foreach (var a in ni.GetIPProperties().UnicastAddresses)
                    {
                        var s = a.Address.ToString();
                        if (a.Address.AddressFamily == AddressFamily.InterNetwork
                            && !s.StartsWith("127.") && !s.StartsWith("169.254.")) list.Add(s);
                    }
                }
                return list.ToArray();
            }
            catch (Exception) { return new string[0]; }
        }
    }
}
