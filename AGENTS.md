# AGENTS.md - vpn-connect-win

## Overview
Windows tray app (C#, WPF built entirely in code, no XAML) for the OpenVPN SCRV1 + TOTP setup that the `vpn-m1` CLI in `../vpn-connect`, the Mac app in `../vpn-connect-mac`, and the Android app in `../vpn-connect-apps` drive. Targets .NET 8 self-contained single-file so it runs on Windows 10 and 11 without installing a runtime (Windows 8/8.1 users stay on the 1.0.x releases).

- `src/VPNConnect/Core`: pure logic with no Windows dependencies (TOTP/SCRV1, management parsing, config builder, interactive-service reply parsing, rate series, chart math, CLI importer, network fingerprint, theme tokens). Unit tested on any OS.
- `src/VPNConnect/VpnController.cs`: session + supervisor, ported from the Mac `VPNController` (network change, resume from sleep, connect timeout, backoff, TOTP-window retry after a rejected login).
- `src/VPNConnect/OpenVpnLauncher.cs`: starts openvpn.exe through OpenVPN's interactive service (`\\.\pipe\openvpn\service`, startup data = workdir, options, stdin as NUL-terminated UTF-16). Only `--config` is passed on the command line because the service whitelists options; everything else goes in the generated config. Falls back to a direct launch only when the app is elevated.
- `Updater.cs`: checks `releases/latest` on GitHub at launch and every 6 h, downloads the setup, verifies GitHub's `sha256:` asset digest, and runs it with `/VERYSILENT /RELAUNCH=1` (one UAC prompt). The setup closes the app via `--quit` and relaunches it; a `resume-after-update` marker in `%LOCALAPPDATA%\VPNConnect` reconnects a session that was up. CI exercises this with `--update-test 1.0.0`.
- Management interface on 127.0.0.1 with a random port and a one-time password file in `%LOCALAPPDATA%\VPNConnect`, deleted once OpenVPN has read it.
- `Ui/`: tray panel (`PanelView` in `PopupWindow`), `SettingsWindow`, `Backdrop`, `PowerToggle`, `TrafficChart`. Same look as the Mac and Android apps. `HeaderLogo` swaps to the animated turbo snail while connected (`assets/snail-turbo-strip.png`, 48 frames at 41 ms; WPF on .NET 4.5 cannot decode WebP).
- `installer/VPNConnect.iss`: Inno Setup. Bundles the official OpenVPN 2.7.10 MSIs (`scripts/openvpn-msi.txt`, SHA-256 pinned) for x64, ARM64, and x86.

- `Core/Backup.cs` + `Ui/PassphraseDialog.cs`: export/import of the whole setup as an encrypted `.vpnc` file (AES-256-CBC + HMAC-SHA256, PBKDF2-HMAC-SHA256 key). The format is shared with the Mac and Android apps; spec in `docs/vpnc-format.md`, and `tests/VPNConnect.Tests/reference.vpnc` / `mac.vpnc` must keep opening.

## Commands
- Unit tests (any OS): `dotnet test tests/VPNConnect.Tests`
- Build the exe (any OS, reference assemblies come from NuGet): `dotnet build src/VPNConnect -c Release`
- Everything Windows-only runs in CI (`.github/workflows/build.yml`): snapshots (`VPNConnect.exe --snapshot <dir>` renders the panel and settings window to PNG), setup build, silent install, `--probe` through the interactive service and with `--direct`, uninstall. Artifacts: installer, snapshots, probe reports.
- Release: bump `<Version>` in `src/VPNConnect/VPNConnect.csproj`, push a `v<version>` tag; CI publishes the single-file exe, builds the setup, and attaches it to a GitHub release.
- On this Mac, dotnet lives in `~/.dotnet` (`export PATH="$HOME/.dotnet:$PATH"`).

## Rules
- Never commit or print secrets from `../vpn-connect/auto-connect-vpn.sh`, profiles, or credentials. The password and TOTP seed are stored with DPAPI (CurrentUser) in `%APPDATA%\VPNConnect\*.bin`; `tests/probe/ca.pem` is a throwaway certificate with no key.
- The app ships .NET 8 self-contained (`dotnet publish -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true`); Core logic must stay platform-free for the net8.0 unit tests.
- UI copy is bilingual through `S.L("indonesia", "english")`; the language dropdown at the top of Settings offers Follow system, Bahasa Indonesia, English (same as Android), English is the default. No em dash characters in UI text.
