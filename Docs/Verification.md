# Verifikasi Revived Connect v1.3.0

Pemeriksaan dilakukan pada Windows x64. Semua skenario di bawah lulus dengan server lokal atau file uji. Tidak ada pertandingan produksi, pemasangan ke folder game asli, atau perubahan HOSTS sistem selama pengujian.

| Pemeriksaan | Bukti |
|---|---|
| Unduhan terputus | Tes memutus respons pada 75%, meminta rentang yang tersisa lewat mirror dan membandingkan hasil dengan isi asli. HTTP 200 penuh, 206, 416 serta Content-Range yang keliru diuji. |
| Jeda dan restart | Tiga kali menjalankan aplikasi dengan profil terpisah dan CPK uji 4 MiB. Pada uji akhir permintaan mulai di byte 0, 589824 dan 2031616. Jeda bertahan setelah restart. Transfer yang aktif dilanjutkan otomatis. SHA-256 file akhir cocok. Posisi byte bisa bervariasi pada setiap pengujian. |
| Repair | Satu CPK hilang dan satu berubah dengan ukuran sama. Perbaikan terhadap satu pilihan membiarkan yang lain utuh. Pemulihan kedua menyimpan backup dan daftar CPK tetap cocok. |
| Kompatibilitas mod | Uji pasang dan copot memakai salinan daftar lokal berisi 12 entri. Daftar kembali identik per byte. Pemeriksaan kegagalan pencatatan mengembalikan paket lama. |
| Kebijakan versi | Perbandingan numerik, minimum tidak valid, API tidak tersedia, cache 23 jam 59 menit, batas tepat 24 jam, dan pemisahan alamat layanan. |
| Update EXE | Tanda tangan uji valid, penerbit berbeda ditolak, downgrade ditolak, file target terkunci, pemulihan ketika konfirmasi startup gagal. Uji proses terpisah menjalankan pembantu asli dengan dua EXE uji dan kunci sementara. File berganti, versi baru mengirim konfirmasi dan backup cocok. |
| UI | WebView2 memeriksa Beranda, Patch Manager, peringkat dan layar lain dalam enam bahasa. Status Update Launcher, versi kedaluwarsa, jeda, progres serta daftar perbaikan diperiksa dengan data simulasi. |
| Layanan | HTTP lokal, Gate TCP, STUN UDP, 10 feed serta data kosong. HOSTS tiruan mencakup konflik, pemasangan ulang dan pemulihan delapan domain. |
| Artefak | Ukuran, tanda tangan terpisah dan SHA-256 EXE dicocokkan dengan metadata. Kunci privat tidak disertakan. |

## Mengulangi pengujian

Ekstrak paket source dan jalankan dari root. Gunakan PowerShell 7, Visual Studio Build Tools dengan Roslyn, Node.js serta WebView2. Uji UI memerlukan sesi desktop Windows.

```powershell
./build.ps1 -Test
./Tests/Views.ps1
./Tests/Resume.ps1
./Tests/UpdateFlow.ps1
```

Jika ingin menyertakan daftar milik sendiri, atur variabel lingkungan `R18_LIST_FIXTURE` ke salinan DpFileList.bin sebelum build. Tes membaca file tersebut dan bekerja pada folder sementara. Gunakan salinan yang mengandung Data Pack 4.00 dan memiliki ruang setidaknya satu slot tambahan. Tutup PES 2018 selama pengujian.

## Batas pengujian

Server produksi, sertifikat CDN dan koleksi CPK publik dikelola terpisah. Uji koneksi dengan endpoint nyata dan satu paket yang boleh dibagikan sebelum peluncuran publik. Pengujian rollback mensimulasikan gagalnya startup. Uji jeda memakai salinan client dengan profil dan otomatisasi khusus, sedangkan uji layar menjalankan EXE distribusi. Tidak ada pengujian pemadaman listrik saat pergantian file.
