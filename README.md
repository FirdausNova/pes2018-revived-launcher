# PES 2018 Revived Connect 1.3.0

Launcher pemain untuk Windows x64 dengan .NET Framework 4.8 dan Microsoft Edge WebView2 Runtime. Versi ini memakai jendela WinForms dan tampilan WebView2 yang tertanam di EXE. Tautan profil dan peringkat web dibuka di browser.

## Sebelum pindah ke v1.3

Tutup launcher lama. Ekstrak v1.3 di folder baru yang dapat ditulis oleh pemain. Pertahankan nama `Revived.Connect.exe`. Jika sudah memakai konfigurasi khusus, pindahkan `Revived.json` milik sendiri lalu tambahkan `launcherVersion` sesuai [panduan backend](Docs/API.md). Folder game, preferensi dan catatan patch lama tetap digunakan.

**Untuk bermain online, pemilik server perlu menyediakan GET /api/launcher/version.** Alamat bawaan memakai localhost. Jika layanan sedang bermasalah, launcher menggunakan aturan versi terakhir yang valid selama kurang dari 24 jam. Jika belum ada data atau sudah kedaluwarsa, pilih **Cek lagi** atau **Play Offline**.

## Mulai bermain

1. Ekstrak paket aplikasi. Jalankan `Revived.Connect.exe` dan simpan `Revived.json` di sampingnya. Konfigurasi bawaan mengarah ke komputer sendiri (`127.0.0.1`).
2. Di **Beranda**, klik **Connect**. Pilih `PES2018.exe` jika diminta. Periksa alamat server dalam dialog sebelum menyetujui perubahan HOSTS dan permintaan administrator Windows.
3. Pengaturan delapan domain tetap tersimpan setelah launcher ditutup. **Play** tersedia jika versi didukung, paket wajib sesuai, HOSTS benar, HTTP sehat dan Gate merespons. Gunakan **Koneksi** untuk melihat pemeriksaan HTTP, Gate dan STUN. Port relay ditampilkan sebagai informasi.
4. Untuk melewati pemeriksaan online, gunakan **Pilih folder** lalu **Play Offline** saat server belum siap atau HOSTS belum terhubung. Opsi ini membuka game tanpa mengubah HOSTS. Pilih mode offline di dalam game jika diminta.
5. Pilih **Disconnect** di Beranda atau Setelan untuk mengembalikan cadangan HOSTS dari launcher. Jika HOSTS berubah lagi, pemulihan otomatis dibatalkan agar perubahan pihak lain tetap aman. Cadangan tersimpan di `%SystemRoot%\System32\drivers\etc\R18Connect-backups`.

## Unduhan dan pemulihan

- **Jeda** menyimpan bagian unduhan yang sudah diterima. **Lanjutkan** meneruskan antrean. Jika launcher ditutup saat transfer masih aktif, launcher mencoba melanjutkannya ketika dibuka lagi. File yang sengaja dijeda tetap dijeda. **Batalkan** meminta persetujuan sebelum membuang bagian file yang belum selesai.
- Kecepatan dan perkiraan sisa waktu tampil di Beranda dan Unduhan selama transfer. Jika server tidak mendukung unduhan parsial, launcher mencoba sumber cadangan. Jika semua sumber hanya menyediakan file lengkap, file aktif diunduh dari awal.
- Pilih **Unduhan → Verify & Repair**. Centang paket hilang atau berubah yang ingin diperbaiki dan konfirmasi. CPK lain tidak ikut diganti. Pemulihan memerlukan salinan asli dari cache atau katalog. Tutup PES sebelum memperbaiki file.
- Pembaruan EXE opsional ditawarkan di **Setelan**. Jika versi sudah di bawah batas minimum, **Update Launcher** muncul di Beranda. Saat dikonfirmasi, aplikasi memeriksa file dan tanda tangan rilis, lalu membuka kembali launcher. Jika startup gagal, pembaru mencoba memulihkan versi sebelumnya.

## Komunitas dan data tambahan

- **Aktivitas** menampilkan lobi, laga live, hasil, pengguna, tim dan pemain. **Laga** memuat jadwal turnamen. **Peringkat** memisahkan Divisi Online, myClub PvP dan myClub VS COM.
- **Unduh patch** membuka Patch Manager. Pilih **Unduh** lalu **Pasang** untuk paket baru. Untuk versi berikutnya pilih **Update** dan konfirmasi. Tutup game sebelum pemasangan. Launcher mengunduh, memeriksa dan mengganti CPK miliknya tanpa mencopot versi lama lebih dulu. Cadangan ada di `download\.revived-backups`. Jika ada pembaruan, **Copot** ada di bagian rincian paket.
- Setelah memilih folder game, **Update** di Beranda muncul jika paket wajib atau prasyaratnya perlu dipasang atau diperbarui. Konfirmasi sekali untuk memproses antrean. Bar menunjukkan urutan paket, ukuran dan persentase file saat ini. Paket yang selesai dipasang tetap tersimpan. Setelah semua persyaratan terpenuhi, **Play** kembali jika koneksi siap. Game tidak dibuka otomatis.
- **Play Offline** tetap tersedia sebelum memulai antrean. Selama instalasi, tunggu hingga selesai sebelum membuka game. Katalog diperiksa otomatis sekitar 30 detik sekali saat launcher terlihat. Sumbernya ditentukan oleh `manifest` di `Revived.json`. Panel admin dikelola terpisah oleh pemilik server.
- Data komunitas dan katalog memerlukan layanan yang sesuai. Jika belum tersedia, launcher tidak mengisi tabel dengan angka contoh. Baca [panduan API](Docs/API.md) untuk format JSON, kebutuhan server dan cara mencoba server contoh dengan Node.js.
- Lokasi game, preferensi dan cache ada di `%LOCALAPPDATA%\Revived\Connect`. Foto, sumber font dan lisensi tercantum di `Credits.txt`.

## Build dari paket source

Gunakan PowerShell 7 dan Visual Studio Build Tools dengan Roslyn di Windows x64. Dependensi WebView2 ada di `Client/SDK`. Kode aktif ada di `Client`, pengujian di `Tests`, dokumentasi di `Docs`.

```powershell
./build.ps1 -Test
# Pemeriksaan tambahan dengan Node.js dan WebView2
./Tests/Views.ps1
./Tests/Resume.ps1
./Tests/UpdateFlow.ps1
```

Hasil build ada di `Release/1.3.0`. Kompilasi berikutnya mempertahankan konfigurasi yang sudah ada di sana. Untuk mengganti nilai bawaan yang tertanam, edit `Client/Revived.json` sebelum build. Pengujian memakai layanan lokal sementara, HOSTS uji dan folder game tiruan.
