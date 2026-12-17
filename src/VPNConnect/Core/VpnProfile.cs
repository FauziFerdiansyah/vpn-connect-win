using System;

namespace VPNConnect.Core
{
    /// <summary>
    /// One connectable VPN: server endpoint plus its .ovpn path and username. The password and TOTP seed are
    /// not stored here; they live in DPAPI files keyed by <see cref="Id"/>. Empty <see cref="Name"/> displays
    /// "username@host", and empty <see cref="Accent"/> is the default orange theme.
    /// </summary>
    public sealed class VpnProfile
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Name = "";
        public string Accent = "";
        public string Host = "", Port = "", Proto = "tcp-client", ProfilePath = "", Username = "";

        public AccentId AccentId => ThemeTokens.ParseAccent(Accent);

        public string DisplayName
        {
            get
            {
                if (Name.Length > 0) return Name;
                if (Username.Length > 0 && Host.Length > 0) return Username + "@" + Host;
                return Host.Length == 0 ? "VPN" : Host;
            }
        }

        public string Subtitle
        {
            get
            {
                var s = (Username.Length > 0 ? Username + "@" : "") + (Host.Length == 0 ? "-" : Host);
                return Port.Length == 0 ? s : s + ":" + Port;
            }
        }
    }
}
