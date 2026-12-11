VPN Connect untuk Windows.

## What's new / Yang baru
- Encrypted .vpnc backup: export your setup and import it on a new computer, also from a Mac / Cadangan .vpnc terenkripsi: ekspor pengaturan lalu impor di komputer baru, termasuk dari Mac
- After an update, the panel shows what changed / Setelah pembaruan, panel menampilkan apa yang berubah
- Smoother update flow with a full bar at 100% and spinners / Alur pembaruan lebih mulus dengan bar penuh di 100% dan spinner

## Kebutuhan
- Windows 8, 8.1, 10, atau 11 (64-bit, 32-bit, atau ARM64).
- Berkas profil `.ovpn`, nama pengguna, kata sandi, dan seed TOTP dari admin VPN.
- Akun Windows dengan hak admin (untuk memasang, dan untuk menyambung tanpa pengaturan tambahan).

## Cara pasang
1. Unduh `VPN-Connect-Setup-<versi>.exe` di bawah, lalu jalankan.
2. Windows mungkin menampilkan "Windows protected your PC" karena installer belum ditandatangani. Klik **More info**, lalu **Run anyway**.
3. Installer memasang VPN Connect dan, kalau belum ada, OpenVPN resmi (2.7.10 untuk Windows 10/11, 2.6.23 untuk Windows 8/8.1). Jendela pemasangan OpenVPN muncul sebentar; biarkan selesai.
4. Buka VPN Connect, lalu isi Pengaturan: alamat server, port, berkas profil `.ovpn`, nama pengguna, kata sandi, dan seed TOTP.
5. Klik ikon siput di tray (pojok kanan bawah, dekat jam), lalu nyalakan sakelarnya.

Kata sandi dan seed TOTP disimpan terenkripsi (Windows DPAPI) untuk akun Windows yang dipakai.
