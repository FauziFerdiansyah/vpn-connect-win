VPN Connect untuk Windows.

## What's new / Yang baru
- Multiple VPN profiles: add servers in Settings > Profile, give each an optional name, and switch from the tray panel or Settings / Multi profil VPN: tambah server di Pengaturan > Profil, beri nama opsional, dan pindah dari panel tray atau Pengaturan
- Each profile has its own color theme (orange, blue, purple, red, yellow, green, gray), applied instantly to the whole app whether connected or not / Setiap profil punya warna tema sendiri (oren, biru, ungu, merah, kuning, hijau, abu), langsung diterapkan ke seluruh aplikasi baik saat tersambung maupun terputus
- The download trace uses the profile color at high contrast; upload stays gray / Grafik unduh memakai warna profil dengan kontras tinggi; unggah tetap abu-abu
- Switching profiles while connected disconnects and reconnects to the chosen profile / Pindah profil saat tersambung akan memutus lalu menyambung ke profil yang dipilih
- Your existing setup becomes the first profile automatically, including the encrypted password and TOTP seed / Pengaturan lama otomatis menjadi profil pertama, termasuk kata sandi dan seed TOTP terenkripsi
- Optional Windows Hello lock before a manual connect / Kunci Windows Hello opsional sebelum menyambung manual
- Now runs on .NET 8 (bundled, nothing extra to install), so Windows 10 or newer is required / Kini berjalan di .NET 8 (sudah termasuk), jadi butuh Windows 10 atau lebih baru

## Kebutuhan
- Windows 10 atau 11. Windows 8/8.1 tetap bisa memakai v1.0.16.
- Berkas profil `.ovpn`, nama pengguna, kata sandi, dan seed TOTP dari admin VPN.
- Akun Windows dengan hak admin (untuk memasang, dan untuk menyambung tanpa pengaturan tambahan).

## Cara pasang
1. Unduh `VPN-Connect-Setup-<versi>.exe` di bawah, lalu jalankan.
2. Windows mungkin menampilkan "Windows protected your PC" karena installer belum ditandatangani. Klik **More info**, lalu **Run anyway**.
3. Installer memasang VPN Connect dan, kalau belum ada, OpenVPN resmi 2.7.10. Jendela pemasangan OpenVPN muncul sebentar; biarkan selesai.
4. Buka VPN Connect, lalu isi Pengaturan: alamat server, port, berkas profil `.ovpn`, nama pengguna, kata sandi, dan seed TOTP. Profil tambahan bisa dibuat di Pengaturan > Profil.
5. Klik ikon siput di tray (pojok kanan bawah, dekat jam), lalu nyalakan sakelarnya.

Kata sandi dan seed TOTP setiap profil disimpan terenkripsi (Windows DPAPI) untuk akun Windows yang dipakai.
