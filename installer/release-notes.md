VPN Connect untuk Windows.

## What's new / Yang baru
- The Update, Export, Import, and close buttons in popups respond to clicks again (before, a click did nothing) / Tombol Perbarui, Ekspor, Impor, dan tutup di popup kembali bisa diklik (sebelumnya klik tidak ada aksi apa pun)
- Exporting and importing a .vpnc backup no longer freezes the app / Ekspor dan impor cadangan .vpnc tidak lagi membuat aplikasi tersendat
- Fixed settings looking empty every time the app reopened (after End Task, Quit, or a restart): saved settings are now read at startup, and saving is crash-safe / Memperbaiki pengaturan yang tampak kosong setiap kali app dibuka ulang (setelah End Task, Tutup app, atau restart): pengaturan tersimpan kini dibaca saat app dibuka, dan penyimpanannya aman dari penutupan paksa
- Includes 1.2.0: multiple VPN profiles with a color theme each, Windows Hello lock, and .NET 8 / Termasuk 1.2.0: multi profil VPN dengan warna tema masing-masing, kunci Windows Hello, dan .NET 8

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
