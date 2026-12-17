using System.Collections.Generic;

namespace VPNConnect.Core
{
    /// <summary>One release in the changelog: version plus its highlights in both app languages.</summary>
    sealed class ChangelogEntry
    {
        public readonly string Version;
        public readonly string[] English;
        public readonly string[] Indonesian;

        public ChangelogEntry(string version, string[] english, string[] indonesian)
        {
            Version = version;
            English = english;
            Indonesian = indonesian;
        }

        public string[] Lines(bool english) => english ? English : Indonesian;
    }

    /// <summary>The app's own release history, embedded so it works offline. Newest first; add an entry at the top on each release.</summary>
    static class Changelog
    {
        public static readonly ChangelogEntry[] Entries =
        {
            new ChangelogEntry("1.2.2",
                new[] { "The Update, Export, Import, and close buttons in popups respond to clicks again (before, a click did nothing)" },
                new[] { "Tombol Perbarui, Ekspor, Impor, dan tutup di popup kembali bisa diklik (sebelumnya klik tidak ada aksi apa pun)" }),
            new ChangelogEntry("1.2.1",
                new[] { "Exporting and importing a .vpnc backup no longer freezes the app", "Fixed settings looking empty every time the app reopened (after End Task, Quit, or a restart): saved settings are now read at startup, and saving is crash-safe" },
                new[] { "Ekspor dan impor cadangan .vpnc tidak lagi membuat aplikasi tersendat", "Memperbaiki pengaturan yang tampak kosong setiap kali app dibuka ulang (setelah End Task, Tutup app, atau restart): pengaturan tersimpan kini dibaca saat app dibuka, dan penyimpanannya aman dari penutupan paksa" }),
            new ChangelogEntry("1.2.0",
                new[]
                {
                    "Multiple VPN profiles: add servers in Settings > Profile, give each an optional name, and switch from the tray panel or Settings",
                    "Each profile can pick its own color theme (orange, blue, purple, red, yellow, green, gray) that the whole app follows, and changes apply instantly",
                    "Switching profiles while connected disconnects and reconnects to the chosen profile",
                },
                new[]
                {
                    "Multi profil VPN: tambah server di Pengaturan > Profil, beri nama opsional, dan pindah dari panel tray atau Pengaturan",
                    "Setiap profil bisa memilih warna tema sendiri (oren, biru, ungu, merah, kuning, hijau, abu) yang diikuti seluruh aplikasi, dan perubahannya langsung terlihat",
                    "Pindah profil saat tersambung akan memutus lalu menyambung ke profil yang dipilih",
                }),
            new ChangelogEntry("1.1.0",
                new[]
                {
                    "Optional Windows Hello lock: connecting can ask for your face, fingerprint, or Windows PIN first",
                    "The app now runs on modern .NET 8, so Windows 10 or newer is required",
                },
                new[]
                {
                    "Kunci Windows Hello opsional: menyambung bisa meminta wajah, sidik jari, atau PIN Windows dulu",
                    "App kini berjalan di .NET 8 modern, jadi butuh Windows 10 atau lebih baru",
                }),
            new ChangelogEntry("1.0.16",
                new[]
                {
                    "Settings scrolls smoothly again while the VPN is connected; the ambient drift now runs at a lighter frame rate",
                },
                new[]
                {
                    "Pengaturan kembali gulir halus saat VPN tersambung; animasi latar kini berjalan lebih ringan",
                }),
            new ChangelogEntry("1.0.15",
                new[]
                {
                    "The Settings backdrop animates like the tray panel while the VPN is connected",
                    "When an update is available, only \"Update now\" is shown; \"Check for updates\" comes back after it is installed or a newer release appears",
                },
                new[]
                {
                    "Latar Pengaturan ikut bergerak seperti panel tray saat VPN tersambung",
                    "Saat ada versi baru hanya \"Perbarui sekarang\" yang tampil; \"Cek update\" kembali setelah terpasang atau ada rilis lebih baru",
                }),
            new ChangelogEntry("1.0.14",
                new[]
                {
                    "Switching themes now refreshes the backdrop right away with a smooth transition",
                    "Settings section cards are more clearly visible with larger titles and icons",
                },
                new[]
                {
                    "Ganti tema kini langsung memperbarui latar dengan transisi mulus",
                    "Kartu bagian Pengaturan kini terlihat lebih jelas dengan judul dan ikon lebih besar",
                }),
            new ChangelogEntry("1.0.13",
                new[]
                {
                    "Settings > Network > \"Share the VPN with emulators\" runs a local HTTP proxy so an emulator's traffic can ride the tunnel",
                    "Downloading an update now asks for confirmation first",
                    "Settings > Help opens the FAQ, privacy policy, and terms in your browser",
                },
                new[]
                {
                    "Pengaturan > Jaringan > \"Bagikan VPN ke emulator\" menjalankan proxy HTTP lokal agar trafik emulator ikut tunnel",
                    "Mengunduh pembaruan kini meminta konfirmasi dulu",
                    "Pengaturan > Bantuan membuka FAQ, kebijakan privasi, dan ketentuan di browser",
                }),
            new ChangelogEntry("1.0.12",
                new[]
                {
                    "A Changelog section at the bottom of Settings opens this history as a popup",
                },
                new[]
                {
                    "Bagian Catatan perubahan di paling bawah Pengaturan membuka riwayat ini sebagai popup",
                }),
            new ChangelogEntry("1.0.11",
                new[]
                {
                    "Backup, update, and post-update popups share one card style",
                    "Settings > Network > \"Restore internet\" cleans up the connection after a VPN drop",
                    "The main README is now in English",
                },
                new[]
                {
                    "Popup cadangan, pembaruan, dan selesai diperbarui memakai satu gaya kartu",
                    "Pengaturan > Jaringan > \"Pulihkan koneksi\" membersihkan koneksi setelah VPN terputus",
                    "README utama sekarang bahasa Inggris",
                }),
            new ChangelogEntry("1.0.10",
                new[]
                {
                    "Choosing an .ovpn profile fills the server, port, and protocol automatically",
                    "Fixed the app getting stuck in \"Preparing\" or \"Disconnecting\" on some PCs",
                },
                new[]
                {
                    "Memilih profil .ovpn mengisi server, port, dan protokol otomatis",
                    "Memperbaiki app yang tertahan di \"Menyiapkan\" atau \"Memutuskan\" di sebagian PC",
                }),
            new ChangelogEntry("1.0.9",
                new[]
                {
                    "Section titles and buttons have icons; no more text symbols or trailing dots",
                    "The update check now reads latest.json from the release, so it no longer hits GitHub's rate limit",
                    "Backup popup matches the update popup and animates while working",
                },
                new[]
                {
                    "Judul bagian dan tombol punya ikon; tidak ada lagi simbol teks atau titik-titik",
                    "Pengecekan update kini membaca latest.json dari rilis, jadi tidak kena batas GitHub",
                    "Popup cadangan menyamai popup update dan beranimasi saat bekerja",
                }),
            new ChangelogEntry("1.0.7",
                new[]
                {
                    "The \"Update complete\" popup appears in the middle of the screen after an update",
                    "Log search: matching lines are counted; the Copy button copies only the results",
                    "Backup passphrase is a single field with a show button",
                },
                new[]
                {
                    "Popup \"Berhasil diperbarui\" muncul di tengah layar setelah update",
                    "Cari di log: baris yang cocok dihitung; tombol Salin hanya menyalin hasilnya",
                    "Kata sandi cadangan satu kolom dengan tombol tampilkan",
                }),
            new ChangelogEntry("1.0.6",
                new[]
                {
                    "Encrypted .vpnc backups: export the whole setup to move PCs, and import it on Mac too",
                },
                new[]
                {
                    "Cadangan terenkripsi .vpnc: ekspor seluruh pengaturan untuk pindah PC, dan impor juga di Mac",
                }),
            new ChangelogEntry("1.0.4",
                new[]
                {
                    "After an update the app shows what changed, in the app's language",
                },
                new[]
                {
                    "Setelah update app menampilkan yang berubah, dalam bahasa aplikasi",
                }),
            new ChangelogEntry("1.0.3",
                new[]
                {
                    "In-app updates: check, download, verify, and install without leaving the app",
                    "Update progress bar with percentage, verification, and install states",
                },
                new[]
                {
                    "Pembaruan dari dalam app: cek, unduh, periksa, dan pasang tanpa keluar app",
                    "Bar progres update dengan persentase, pemeriksaan, dan status pemasangan",
                }),
        };
    }
}
