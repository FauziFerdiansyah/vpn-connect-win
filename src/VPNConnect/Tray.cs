using System;
using System.Drawing;
using System.Windows.Forms;
using VPNConnect.Core;
using VPNConnect.Ui;
using static VPNConnect.S;

namespace VPNConnect
{
    /// <summary>
    /// Snail icon in the notification area: black or white snail with a green dot when connected (picked from the
    /// taskbar's own light or dark setting), gray snail with a red dot when disconnected, plain snail while working.
    /// </summary>
    sealed class Tray : IDisposable
    {
        public event Action Clicked, OpenPanel, OpenSettings, ToggleVpn, Quit;
        readonly NotifyIcon icon = new NotifyIcon();
        ToolStripMenuItem toggleItem;
        string current;

        public Tray()
        {
            icon.MouseUp += (s, e) => { if (e.Button == MouseButtons.Left) Clicked?.Invoke(); };
            Rebuild();
            icon.Visible = true;
        }

        public void Rebuild()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add(L("Buka panel", "Open panel"), null, (s, e) => OpenPanel?.Invoke());
            toggleItem = new ToolStripMenuItem(L("Sambungkan", "Connect"), null, (s, e) => ToggleVpn?.Invoke());
            menu.Items.Add(toggleItem);
            menu.Items.Add(L("Pengaturan", "Settings"), null, (s, e) => OpenSettings?.Invoke());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(L("Keluar", "Quit"), null, (s, e) => Quit?.Invoke());
            var old = icon.ContextMenuStrip;
            icon.ContextMenuStrip = menu;
            old?.Dispose();
        }

        public void Update(Phase phase)
        {
            var light = Theme.TaskbarIsLight;
            string name;
            switch (phase)
            {
                case Phase.Connected: name = light ? "tray-on-light.ico" : "tray-on-dark.ico"; break;
                case Phase.Disconnected: case Phase.Failed: case Phase.AuthFailed: name = "tray-off.ico"; break;
                default: name = light ? "tray-busy-light.ico" : "tray-busy-dark.ico"; break;
            }
            if (name != current)
            {
                current = name;
                using (var stream = typeof(Tray).Assembly.GetManifestResourceStream(name))
                {
                    var old = icon.Icon;
                    icon.Icon = new Icon(stream, SystemInformation.SmallIconSize);
                    old?.Dispose();
                }
            }
            // Tooltips are limited to 63 characters.
            var tip = "VPN Connect, " + PhaseText.Title(phase);
            icon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            toggleItem.Text = phase.IsActive() ? L("Putuskan", "Disconnect") : L("Sambungkan", "Connect");
            toggleItem.Enabled = phase != Phase.Disconnecting;
        }

        public void Dispose()
        {
            icon.Visible = false;
            icon.Dispose();
        }
    }
}
