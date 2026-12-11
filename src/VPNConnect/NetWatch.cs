using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using VPNConnect.Core;

namespace VPNConnect
{
    static class NetWatch
    {
        public static string Fingerprint()
        {
            try
            {
                var candidates = NetworkInterface.GetAllNetworkInterfaces().Select(nic =>
                {
                    var props = nic.GetIPProperties();
                    var ip = props.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork);
                    var gw = props.GatewayAddresses.FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
                    var type = nic.NetworkInterfaceType;
                    return new NetCandidate
                    {
                        Name = nic.Name,
                        Description = nic.Description,
                        IsUp = nic.OperationalStatus == OperationalStatus.Up,
                        IsVirtualType = type == NetworkInterfaceType.Loopback || type == NetworkInterfaceType.Tunnel || type == NetworkInterfaceType.Ppp,
                        Rank = type == NetworkInterfaceType.Ethernet ? 0 : type == NetworkInterfaceType.Wireless80211 ? 1 : 2,
                        Ipv4 = ip?.Address.ToString() ?? "",
                        Gateway = gw?.Address.ToString() ?? "",
                    };
                }).ToList();
                return NetPick.Fingerprint(candidates);
            }
            catch (Exception)
            {
                return "";
            }
        }
    }
}
