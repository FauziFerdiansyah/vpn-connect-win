# VPN Connect for Windows

<p align="center"><a href="README.id.md">Bahasa Indonesia</a> · <b>English</b></p>

[![CI](https://github.com/FauziFerdiansyah/vpn-connect-win/actions/workflows/build.yml/badge.svg)](https://github.com/FauziFerdiansyah/vpn-connect-win/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/FauziFerdiansyah/vpn-connect-win)](https://github.com/FauziFerdiansyah/vpn-connect-win/releases/latest)
[![License: GPL v3](https://img.shields.io/badge/license-GPL--3.0-blue)](LICENSE)

A one-click VPN app in the Windows tray for OpenVPN servers that ask for a password **and** a TOTP code at every login. The app computes the 6-digit code itself, so you never open an authenticator app, copy the code, and paste it before the 30 seconds run out.

<p>
  <img src="docs/disconnected-en.png" width="260" alt="Tray panel while disconnected, dark theme">
  &nbsp;
  <img src="docs/connected-en.png" width="260" alt="Tray panel while connected, dark theme, with the traffic chart">
</p>

[Download the latest installer](../../releases/latest) · Windows 8, 8.1, 10, 11 · x64, x86, ARM64

## Other versions

| Platform | Repo | Download |
| --- | --- | --- |
| Android | [vpn-connect-android](https://github.com/FauziFerdiansyah/vpn-connect-android) | [APK](https://github.com/FauziFerdiansyah/vpn-connect-android/releases/latest) |
| macOS | [vpn-connect-mac](https://github.com/FauziFerdiansyah/vpn-connect-mac) | [DMG](https://github.com/FauziFerdiansyah/vpn-connect-mac/releases/latest) |
| Windows | [vpn-connect-win](https://github.com/FauziFerdiansyah/vpn-connect-win) (this repo) | [Installer .exe](https://github.com/FauziFerdiansyah/vpn-connect-win/releases/latest) |

All three share the same login method, reconnect behavior, and look.

## Features

- **No OTP copy and paste.** The TOTP code (RFC 6238) is generated when connecting and sent with the password in SCRV1 format (OpenVPN static challenge).
- **Understands one-time codes.** If the server rejects a code, the app waits for the next 30-second window and tries again. After 3 rejections it stops and tells you why.
- **Automatic reconnect.** Switching Wi-Fi, plugging in a LAN cable, or waking from sleep reconnects over the new network right away, with growing pauses between attempts (0, 2, 5, 10, 20, 30, 60 seconds). When the network is gone, the app waits until it comes back.
- **No need to run as admin.** OpenVPN is started through its official interactive service, so there is no UAC prompt every time you connect.
- **Complete installer.** The official OpenVPN is installed too if it is missing: 2.7.10 on Windows 10/11, 2.6.23 on Windows 8/8.1.
- **Updates from inside the app.** New versions on the Releases page are checked and downloaded automatically, then installed with one "Update" click, with no manual reinstall. Downloads are checked against GitHub's SHA-256 hash, and the VPN reconnects after the app restarts.
- **Live traffic chart.** Download and upload for the last 60 seconds, moving smoothly.
- **`.vpnc` backups.** Export the server, account, TOTP seed, and `.ovpn` profile into one encrypted file (locked with a passphrase you choose), then import it on a new computer. The file opens in VPN Connect on Windows, Mac, and Android ([format](docs/vpnc-format.md)).
- **Copyable app log**, handy when asking the VPN admin for help.
- **English and Indonesian**, chosen from a dropdown in Settings (English by default, or follow the Windows language).
- **Light, dark, and automatic theme**, with adjustable window transparency.

## Privacy

- No accounts, analytics, ads, or trackers. No third-party dependencies in the app.
- The password and TOTP seed are stored encrypted with Windows DPAPI for the signed-in Windows account.
- Credentials reach OpenVPN over a local management interface protected by a one-time password and are never written to an auth file.
- The installer on the Releases page is empty: it contains nobody's account, server, or certificates.

## How to use

1. Download `VPN-Connect-Setup-<version>.exe` from [Releases](../../releases/latest) and run it.
2. The installer is not signed yet, so Windows may show "Windows protected your PC". Click **More info**, then **Run anyway**.
3. Open VPN Connect and fill in Settings:
   - Server address, port, and protocol (TCP/UDP)
   - The `.ovpn` file from the VPN admin
   - Username, password, and TOTP seed (base32, the same key Google Authenticator scans from the QR code)
4. Click the snail icon in the tray (next to the clock) and turn on the switch.

A standard (non-admin) Windows account has to be added to the "OpenVPN Administrators" group once, in Computer Management.

## Requirements

- Windows 8 or later (Windows 8/8.1 use OpenVPN 2.6, which OpenVPN no longer officially supports on those Windows versions)
- .NET Framework 4.5 or later, built into Windows 8 and later
- An OpenVPN server that uses password + TOTP through static challenge (SCRV1)

## Build from source

Requires the .NET 8 SDK; works on Windows, macOS, or Linux.

```bash
dotnet test tests/VPNConnect.Tests          # unit tests
dotnet build src/VPNConnect -c Release      # VPNConnect.exe
```

The installer is built with Inno Setup in CI (`.github/workflows/build.yml`), which also renders screenshots, installs the setup, and tests a connection to a real OpenVPN. A `v<version>` tag publishes a release automatically.

## How it works

`OpenVpnLauncher` asks the OpenVPN interactive service (`\\.\pipe\openvpn\service`) to start `openvpn.exe` with a config built by `ConfigBuilder`: your profile plus the server, keepalive, and management settings. `VpnController` then drives OpenVPN through the management interface on 127.0.0.1, answers the credential prompt with SCRV1, and watches the network, sleep, and connection deadlines. The pure logic lives in `src/VPNConnect/Core` and is unit tested.

## Contributing

Bug reports, ideas, and pull requests are very welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) to get started, and ask questions in [Discussions](../../discussions). Every pull request is tested by CI.

## Support the project

If the app saves you time, support through [Saweria](https://saweria.co/fauzi18) helps keep development going.

## License

The app code is licensed under the [GNU GPL v3](LICENSE). You may use, change, and distribute it, commercially too, as long as you keep the original copyright and release the source of derived versions under the same license.

## Third-party licenses

The installer carries the official [OpenVPN Community](https://openvpn.net/community-downloads/) MSI packages unmodified (SHA-256 hashes checked in `scripts/openvpn-msi.txt`). OpenVPN is licensed under the GNU GPL v2; its source code is available at [github.com/OpenVPN/openvpn](https://github.com/OpenVPN/openvpn).

VPN Connect is not affiliated with OpenVPN Inc.

---

Made by [fauzi-is-a.dev](https://fauzi-is-a.dev)
