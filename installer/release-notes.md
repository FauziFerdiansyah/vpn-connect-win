VPN Connect untuk Windows.

## What's new / Yang baru
- Animated backup import and export with a success check / Animasi saat impor dan ekspor cadangan, dengan tanda berhasil
- Icons next to every Settings section and on buttons / Ikon di setiap bagian Pengaturan dan di tombol
- Update checks no longer hit GitHub's rate limit / Pengecekan pembaruan tidak lagi terkena batas GitHub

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
