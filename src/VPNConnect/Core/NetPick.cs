using System;
using System.Collections.Generic;
using System.Linq;

namespace VPNConnect.Core
{
    public sealed class NetCandidate
    {
        public string Name = "", Description = "";
        public bool IsUp, IsVirtualType;
        /// <summary>Lower is preferred: wired before Wi-Fi before anything else.</summary>
        public int Rank;
        public string Ipv4 = "", Gateway = "";
    }

    /// <summary>
    /// Identifies the physical network the PC is on, such as "Wi-Fi:192.168.1.9>192.168.1.1". Empty when there is none.
    /// A change means the route to the VPN server is stale and the tunnel has to be rebuilt.
    /// </summary>
    public static class NetPick
    {
        static readonly string[] VirtualMarkers =
        {
            "tap-windows", "tap-win32", "openvpn", "wintun", "ovpn-dco", "data channel offload", "hyper-v virtual", "vmware",
            "virtualbox", "npcap", "loopback", "pseudo", "wan miniport", "teredo", "isatap", "zerotier", "tailscale", "wireguard",
        };

        public static bool IsVirtual(NetCandidate c)
        {
            var text = (c.Name + " " + c.Description).ToLowerInvariant();
            return c.IsVirtualType || VirtualMarkers.Any(text.Contains);
        }

        public static string Fingerprint(IEnumerable<NetCandidate> candidates)
        {
            var best = candidates
                .Where(c => c.IsUp && !IsVirtual(c) && c.Ipv4.Length > 0 && !c.Ipv4.StartsWith("169.254.", StringComparison.Ordinal)
                            && c.Gateway.Length > 0 && c.Gateway != "0.0.0.0")
                .OrderBy(c => c.Rank).ThenBy(c => c.Name, StringComparer.Ordinal)
                .FirstOrDefault();
            return best == null ? "" : best.Name + ":" + best.Ipv4 + ">" + best.Gateway;
        }
    }
}
