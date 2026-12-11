# Berkontribusi ke VPN Connect

Terima kasih sudah mau ikut membangun aplikasi ini. Laporan bug, ide, terjemahan, perbaikan kode, dan bantuan menjawab pertanyaan orang lain semuanya berarti.

## Cara ikut serta

- **Menemukan bug?** Buka [issue baru](../../issues/new/choose) dengan template "Laporan bug".
- **Punya ide?** Pakai template "Usulan fitur". Untuk ide besar, diskusikan dulu di issue sebelum menulis kode supaya tidak ada kerja yang terbuang.
- **Butuh bantuan memakai aplikasi?** Tanyakan di [Discussions](../../discussions).
- **Menemukan celah keamanan?** Jangan buka issue publik; ikuti [SECURITY.md](SECURITY.md).
- **Ingin mulai dari yang kecil?** Cari issue berlabel `good first issue`.

## Menyiapkan proyek

Butuh .NET SDK 8. Unit test dan build exe bisa dijalankan di Windows, macOS, maupun Linux; menjalankan app butuh Windows.

```bash
git clone https://github.com/<akun-anda>/vpn-connect-win.git
cd vpn-connect-win
dotnet test tests/VPNConnect.Tests
dotnet build src/VPNConnect -c Release
```

Hasilnya `src/VPNConnect/bin/Release/net45/VPNConnect.exe`. Untuk menyambung, OpenVPN Community harus terpasang (installer VPN Connect memasangnya otomatis).

## Rilis dan pembaruan otomatis

Maintainer merilis versi baru dengan menaikkan `<Version>` di `src/VPNConnect/VPNConnect.csproj` lalu mendorong tag `v<versi>`; CI membangun installer dan menerbitkannya di Releases. App yang sudah terpasang mengecek rilis terbaru, mencocokkan hash SHA-256 dari GitHub, lalu memasangnya diam-diam. Uji alur ini lewat `VPNConnect.exe --update-test 1.0.0` (dijalankan otomatis di CI).

## Alur pull request

1. Fork repo ini dan buat branch dari `main`, misalnya `fix/reconnect-loop` atau `feat/widget`.
2. Buat perubahan sekecil mungkin yang menyelesaikan satu hal.
3. Pastikan `dotnet test tests/VPNConnect.Tests` dan `dotnet build src/VPNConnect -c Release` lolos di lokal.
4. Buka pull request ke `main` dan isi templatenya.

Setiap pull request otomatis dicek CI di Windows: unit test, render screenshot, build installer, pasang diam-diam, uji koneksi ke OpenVPN sungguhan lewat layanan interaktifnya, lalu copot. Installer dan screenshot hasil build bisa diunduh dari halaman run CI. Pull request digabung setelah CI hijau dan disetujui maintainer.

## Panduan kode

- C# untuk .NET Framework 4.5 (supaya jalan di Windows 8), UI WPF yang dibangun di kode tanpa XAML.
- Logika murni taruh di `src/VPNConnect/Core` lalu beri unit test di `tests/VPNConnect.Tests`. Folder itu tidak boleh memakai API khusus Windows.
- Jangan pakai API yang tidak ada di .NET Framework 4.5 (ValueTuple, record, `Task.CompletedTask`, `Array.Empty`).
- Semua teks UI lewat `S.L("indonesia", "english")`; bahasa Indonesia jadi bawaan.
- Hindari menambah library baru tanpa diskusi. Kalau memang perlu, pilih versi yang sudah rilis minimal 7 hari.

## Data pribadi

Aplikasi ini mengurus kredensial VPN. Jangan pernah memasukkan password, TOTP seed, isi file `.ovpn`, atau alamat server sungguhan ke kode, test, issue, maupun screenshot. Pakai nilai contoh seperti `vpn.example.com` dan seed test RFC 6238.

## Lisensi

Dengan mengirim kontribusi, Anda setuju kontribusi itu dirilis di bawah lisensi [GPL-3.0](LICENSE) yang sama dengan proyek ini.
