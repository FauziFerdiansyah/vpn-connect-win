# VPN Connect untuk Windows

<p align="center"><b>Bahasa Indonesia</b> · <a href="README.en.md">English</a></p>

[![CI](https://github.com/FauziFerdiansyah/vpn-connect-win/actions/workflows/build.yml/badge.svg)](https://github.com/FauziFerdiansyah/vpn-connect-win/actions/workflows/build.yml)
[![Rilis](https://img.shields.io/github/v/release/FauziFerdiansyah/vpn-connect-win)](https://github.com/FauziFerdiansyah/vpn-connect-win/releases/latest)
[![Lisensi: GPL v3](https://img.shields.io/badge/lisensi-GPL--3.0-blue)](LICENSE)

Aplikasi VPN satu klik di tray Windows untuk server OpenVPN yang meminta password **dan** kode TOTP setiap login. Kode 6 digitnya dihitung sendiri oleh aplikasi, jadi Anda tidak perlu membuka aplikasi authenticator, menyalin kode, lalu menempelkannya sebelum 30 detik habis.

<p>
  <img src="docs/disconnected.png" width="260" alt="Panel tray saat terputus, tema terang">
  &nbsp;
  <img src="docs/connected.png" width="260" alt="Panel tray saat tersambung, tema gelap, dengan grafik lalu lintas">
</p>

[Unduh installer terbaru](../../releases/latest) · Windows 8, 8.1, 10, 11 · x64, x86, ARM64

## Versi lain

| Platform | Repo | Unduh |
| --- | --- | --- |
| Android | [vpn-connect-android](https://github.com/FauziFerdiansyah/vpn-connect-android) | [APK](https://github.com/FauziFerdiansyah/vpn-connect-android/releases/latest) |
| macOS | [vpn-connect-mac](https://github.com/FauziFerdiansyah/vpn-connect-mac) | [DMG](https://github.com/FauziFerdiansyah/vpn-connect-mac/releases/latest) |
| Windows | [vpn-connect-win](https://github.com/FauziFerdiansyah/vpn-connect-win) (repo ini) | [Installer .exe](https://github.com/FauziFerdiansyah/vpn-connect-win/releases/latest) |

Ketiganya memakai cara login, perilaku sambung ulang, dan tampilan yang sama.

## Kelebihan

- **Tanpa salin-tempel OTP.** Kode TOTP (RFC 6238) dibuat saat menyambung dan dikirim bersama password dalam format SCRV1 (static challenge OpenVPN).
- **Paham aturan "kode sekali pakai".** Kalau server menolak kode, aplikasi menunggu jendela 30 detik berikutnya lalu mencoba lagi. Setelah 3 kali ditolak, aplikasi berhenti dan memberi tahu alasannya.
- **Sambung ulang otomatis.** Ganti WiFi, colok kabel LAN, atau bangun dari sleep langsung memicu sambung ulang lewat jaringan baru, dengan jeda bertahap (0, 2, 5, 10, 20, 30, 60 detik). Saat jaringan hilang, aplikasi menunggu sampai jaringan kembali.
- **Tidak perlu jalan sebagai admin.** OpenVPN dijalankan lewat layanan interaktif resminya, jadi tidak ada jendela UAC setiap kali menyambung.
- **Installer lengkap.** OpenVPN resmi ikut dipasang kalau belum ada: 2.7.10 untuk Windows 10/11, 2.6.23 untuk Windows 8/8.1.
- **Grafik lalu lintas langsung.** Unduh dan unggah 60 detik terakhir, bergerak mulus.
- **Pembaruan dari dalam app.** Versi baru di halaman Releases dicek dan diunduh otomatis, lalu dipasang dengan satu klik "Perbarui" tanpa instal ulang manual. Unduhan diverifikasi dengan hash SHA-256 dari GitHub, dan VPN tersambung lagi setelah app dibuka ulang.
- **Cadangan `.vpnc`.** Ekspor server, akun, seed TOTP, dan profil `.ovpn` ke satu berkas terenkripsi (dikunci kata sandi buatan kamu), lalu impor di laptop baru. Berkasnya bisa dibuka VPN Connect di Windows, Mac, dan Android ([format](docs/vpnc-format.md)).
- **Log aplikasi** yang bisa disalin, berguna saat bertanya ke admin VPN.
- **Bahasa Inggris dan Indonesia**, dipilih dari dropdown di Pengaturan (bawaannya English, atau ikuti bahasa Windows).
- **Tema terang, gelap, dan otomatis**, transparansi jendela bisa diatur.

## Privasi

- Tidak ada akun, analitik, iklan, atau pelacak. Tidak ada dependensi pihak ketiga di aplikasi.
- Password dan TOTP seed disimpan terenkripsi dengan Windows DPAPI untuk akun Windows yang dipakai.
- Kredensial dikirim ke OpenVPN lewat antarmuka management lokal yang dilindungi password sekali pakai, tidak pernah ditulis sebagai file auth.
- Installer di halaman Releases kosong: tidak berisi akun, server, atau sertifikat siapa pun.

## Cara pakai

1. Unduh `VPN-Connect-Setup-<versi>.exe` dari [Releases](../../releases/latest), lalu jalankan.
2. Installer belum ditandatangani, jadi Windows mungkin menampilkan "Windows protected your PC". Klik **More info**, lalu **Run anyway**.
3. Buka VPN Connect dan isi Pengaturan:
   - Alamat server, port, dan protokol (TCP/UDP)
   - File `.ovpn` dari admin VPN
   - Username, password, dan TOTP seed (base32, kunci yang sama dengan yang dipindai Google Authenticator dari QR code)
4. Klik ikon siput di tray (dekat jam), lalu nyalakan sakelarnya.

Akun Windows standar (bukan admin) perlu dimasukkan ke grup "OpenVPN Administrators" sekali lewat Computer Management.

## Kebutuhan

- Windows 8 atau lebih baru (Windows 8/8.1 memakai OpenVPN 2.6, yang tidak lagi didukung resmi oleh OpenVPN untuk versi Windows itu)
- .NET Framework 4.5 atau lebih baru, sudah bawaan Windows 8 ke atas
- Server OpenVPN yang memakai password + TOTP lewat static challenge (SCRV1)

## Build dari source

Butuh .NET SDK 8; bisa di Windows, macOS, atau Linux.

```bash
dotnet test tests/VPNConnect.Tests          # unit test
dotnet build src/VPNConnect -c Release      # VPNConnect.exe
```

Installer dibangun dengan Inno Setup di CI (`.github/workflows/build.yml`), yang juga merender screenshot, memasang installer, dan menguji koneksi ke OpenVPN sungguhan. Tag `v<versi>` menerbitkan rilis otomatis.

## Cara kerjanya

`OpenVpnLauncher` meminta layanan interaktif OpenVPN (`\\.\pipe\openvpn\service`) menjalankan `openvpn.exe` dengan konfigurasi yang disusun `ConfigBuilder`: profil Anda ditambah server, keepalive, dan pengaturan management. `VpnController` lalu mengendalikan OpenVPN lewat antarmuka management di 127.0.0.1, menjawab permintaan kredensial dengan SCRV1, dan mengawasi jaringan, sleep, serta batas waktu sambungan. Logika murninya ada di `src/VPNConnect/Core` dan diuji unit.

## Berkontribusi

Laporan bug, ide, dan pull request sangat diterima. Baca [CONTRIBUTING.md](CONTRIBUTING.md) untuk cara memulai, dan [Discussions](../../discussions) untuk bertanya. Setiap pull request otomatis diuji CI.

## Dukung proyek ini

Kalau aplikasi ini menghemat waktu Anda, dukungan lewat [Saweria](https://saweria.co/fauzi18) membantu pengembangannya tetap jalan.

## Lisensi

Kode aplikasi ini berlisensi [GNU GPL v3](LICENSE). Anda boleh memakai, mengubah, dan mendistribusikannya, termasuk untuk komersial, dengan syarat mencantumkan hak cipta asli dan merilis source code versi turunan di bawah lisensi yang sama.

## Lisensi pihak ketiga

Installer membawa paket MSI resmi [OpenVPN Community](https://openvpn.net/community-downloads/) tanpa diubah (hash SHA-256 dicek di `scripts/openvpn-msi.txt`). OpenVPN berlisensi GNU GPL v2; source code-nya tersedia di [github.com/OpenVPN/openvpn](https://github.com/OpenVPN/openvpn).

VPN Connect tidak berafiliasi dengan OpenVPN Inc.

---

Dibuat oleh [fauzi-is-a.dev](https://fauzi-is-a.dev)
