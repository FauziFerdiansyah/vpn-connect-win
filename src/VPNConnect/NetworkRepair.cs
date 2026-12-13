using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using static VPNConnect.S;

namespace VPNConnect
{
    /// <summary>
    /// "Restore internet": cleans up what a VPN session can leave behind when the internet stops working after
    /// disconnecting. Stops a leftover OpenVPN started by this app, removes VPN routes, renews adapters that use
    /// DHCP (statically configured adapters are never touched), and flushes the DNS cache. The cleanup needs admin
    /// rights, so Windows asks once through UAC; nothing runs if the user declines.
    /// </summary>
    sealed class NetworkRepair
    {
        public static readonly NetworkRepair Shared = new NetworkRepair();
        NetworkRepair() { }

        public bool Working { get; private set; }
        public bool Ok { get; private set; }
        public string Message { get; private set; }
        public event Action Changed;

        // 1. A leftover OpenVPN from this app keeps traffic pointed at a dead tunnel; match only ours by its config path.
        // 2. VPN routes: the two halves of redirect-gateway, plus the host route to the VPN server.
        // 3. Renew the address only on adapters that got it from DHCP.
        // 4. Forget DNS answers cached while the VPN was up.
        const string Script = @"$ErrorActionPreference = 'SilentlyContinue'
Get-CimInstance Win32_Process -Filter ""Name='openvpn.exe'"" | Where-Object { $_.CommandLine -like '*VPNConnect*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
route delete 0.0.0.0 mask 128.0.0.0 | Out-Null
route delete 128.0.0.0 mask 128.0.0.0 | Out-Null
if ($args[0]) { route delete $args[0] | Out-Null }
Get-WmiObject Win32_NetworkAdapterConfiguration -Filter ""IPEnabled=TRUE AND DHCPEnabled=TRUE"" | ForEach-Object { $_.ReleaseDHCPLease() | Out-Null; $_.RenewDHCPLease() | Out-Null }
ipconfig /flushdns | Out-Null
";

        public async Task Run()
        {
            if (Working) return;
            Working = true;
            Message = null;
            Changed?.Invoke();

            var path = Path.Combine(Path.GetTempPath(), "vpnconnect-repair-" + Guid.NewGuid().ToString("N") + ".ps1");
            try { File.WriteAllText(path, Script); }
            catch (Exception)
            {
                Finish(false, L("Skrip pemulihan tidak bisa dibuat.", "Could not prepare the repair."));
                return;
            }

            var host = (AppSettings.Current.Host ?? "").Trim();
            IPAddress literal;
            var server = IPAddress.TryParse(host, out literal) ? host : "";
            var start = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + path + "\" " + server,
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            int exit;
            try
            {
                var proc = Process.Start(start);
                await Task.Run(delegate { proc.WaitForExit(); });
                exit = proc.ExitCode;
            }
            catch (Win32Exception) { exit = -1; } // UAC declined; nothing ran.
            catch (Exception) { exit = -2; }
            try { File.Delete(path); } catch (Exception) { }

            if (exit != 0)
            {
                Finish(false, exit == -1 ? L("Dibatalkan. Tidak ada yang diubah.", "Cancelled. Nothing was changed.")
                                        : L("Pemulihan gagal dijalankan.", "The repair could not run."));
                return;
            }
            // DHCP renewal takes a few seconds before the internet answers again.
            for (var i = 0; i < 6; i++)
            {
                if (Reachable())
                {
                    Finish(true, L("Internet kembali normal.", "The internet works again."));
                    return;
                }
                await Task.Delay(1500);
            }
            Finish(false, L("Sudah dibersihkan, tapi internet belum terjangkau. Coba matikan lalu nyalakan Wi-Fi, atau pindah jaringan.",
                            "Cleaned up, but the internet is still unreachable. Try turning Wi-Fi off and on, or switch networks."));
        }

        void Finish(bool ok, string message)
        {
            Working = false;
            Ok = ok;
            Message = message;
            Changed?.Invoke();
        }

        /// Microsoft's captive-portal check: plain HTTP, answers "Microsoft Connect Test" when the internet is really there.
        static bool Reachable()
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create("http://www.msftconnecttest.com/connecttest.txt");
                request.Timeout = 4000;
                request.Proxy = null;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                    return reader.ReadToEnd().Trim() == "Microsoft Connect Test";
            }
            catch (Exception) { return false; }
        }
    }
}
