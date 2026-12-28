<div align="center">
  <img src="Docs/assets/r18-avatar.png" width="80" alt="">
  <h1>PES 2018 Revived Connect</h1>
  <p>Launcher Windows untuk <a href="https://github.com/FirdausNova/pes2018-revived">PES 2018 Revived</a> di PC.<br>
  Sambungkan game ke server komunitas, kelola patch, dan ikuti skor pertandingan.</p>
  <p>
    <a href="README.md"><strong>English</strong></a> &nbsp; · &nbsp;
    <a href="#mulai-bermain">Mulai</a> &nbsp; · &nbsp;
    <a href="#pemeriksaan-cpk">Patch Manager</a> &nbsp; · &nbsp;
    <a href="Docs/Server.md">Panduan server</a> &nbsp; · &nbsp;
    <a href="Docs/API.md">Kontrak API</a>
  </p>
  <img src="Docs/assets/home-id.png" width="100%" alt="Beranda Revived Connect dengan tombol Play, Play Offline, dan contoh skor laga langsung">
</div>

## Mulai dari mana?

**Untuk pemain**, siapkan PES 2018 PC milikmu. Minta `Revived.Connect.exe` beserta `Revived.json` dari pengelola komunitas. Revived Connect 1.3.0 berjalan di Windows x64 dengan .NET Framework 4.8 dan Microsoft Edge WebView2 Runtime.

**Untuk pengelola komunitas**, ikuti [panduan server](Docs/Server.md) dan sesuaikan [contoh konfigurasi](Docs/examples/Revived.server.json). Kamu bisa mengganti server tanpa membangun ulang launcher. Server game dan [situs pemain](https://github.com/FirdausNova/pes2018-revived-web) berjalan terpisah.

**Untuk pengembang**, lihat [cara membangun dan menguji launcher](#panduan-pengembang) atau [coba linimasa gol](#detail-laga) dengan data contoh.

## Mulai bermain

> [!IMPORTANT]
> Konfigurasi bawaan mengarah ke `127.0.0.1`, yaitu PC kamu sendiri. Jika server berada di komputer lain, periksa semua URL layanan di `Revived.json`. Mengganti nilai `server` saja tidak mengubah URL yang sudah tertulis.

1. Ekstrak ketiga file ZIP ke satu folder yang bisa kamu tulisi. Jika memperbarui launcher, cadangkan dulu `Revived.json` lama. Untuk bermain di server komunitas, gunakan `Revived.json` dari pengelola di samping `Revived.Connect.exe`. Simpan `Credits.txt` di folder yang sama.
2. Jalankan launcher. Di **Beranda**, pilih **Connect**, lalu cari `PES2018.exe` jika diminta.
3. Periksa alamat server sebelum menyetujui permintaan administrator Windows. Launcher mengarahkan delapan domain game melalui HOSTS. Pengaturan ini tetap aktif setelah launcher ditutup.
4. Selesaikan pembaruan wajib, lalu pilih **Play**. Launcher memeriksa versi, folder game, delapan entri HOSTS, layanan HTTP, dan koneksi Gate.

**Main offline** — Pilih **Pilih folder** lalu **Play Offline**. Pilih mode offline di dalam game jika diminta. Cara ini melewati pemeriksaan online dan tidak mengubah HOSTS.

**Putuskan koneksi** — Pilih **Disconnect** di Beranda atau Setelan untuk memulihkan HOSTS dari cadangan. Jika program lain sudah mengedit HOSTS setelah kamu terhubung, launcher menghentikan pemulihan otomatis agar perubahan itu tetap aman.

**Pindah ke versi 1.3** — Tutup launcher lama, ekstrak versi baru ke folder baru, lalu salin `Revived.json` milikmu. Periksa [alamat layanan](Docs/Server.md#2-configure-the-launcher) sebelum menyambung kembali. Pilihan folder game dan catatan patch tetap tersimpan.

| Menu | Yang bisa kamu lakukan |
| --- | --- |
| **Aktivitas** | Lihat lobi, laga langsung, hasil terbaru, serta peringkat pemain dan klub. Nama pemenang dicetak tebal. |
| **Laga** | Ikuti skor langsung, jadwal turnamen, dan hasil akhir. Mode serta waktu pertandingan muncul di bawah papan skor jika tersedia. |
| **Peringkat** | Bandingkan klasemen Divisi Online, myClub PvP, dan myClub VS COM. |
| **Unduhan** | Periksa CPK lokal, pasang pembaruan, dan pulihkan paket yang hilang. |
| **Koneksi** | Periksa HTTP, Gate, dan STUN. Port relay ditampilkan sebagai informasi. |
| **Setelan** | Ganti folder game atau bahasa, cek pembaruan, dan buka profil. |

## Masuk lewat launcher

Buka **Setelan → Profil** untuk melihat akun di browser bawaan. Jika server mendukungnya, launcher meminta [kode sekali pakai](Docs/API.md#account-login) dan menyertakannya di bagian URL setelah tanda `#`. Jika login otomatis gagal, launcher menampilkan pemberitahuan dan tetap membuka halaman akun untuk login manual. Tombol **Peringkat** langsung membuka klasemen publik.

Launcher tersedia dalam bahasa Indonesia, Inggris, Spanyol, Portugis, Bulgaria, dan Arab. Dalam bahasa Arab, antarmuka dibaca dari kanan ke kiri. Tim tuan rumah tetap di kiri papan skor dan linimasa.

## Detail laga

> **Daftar pencetak gol dan assist** memerlukan [PES 2018 Revived Server v1.2.0](https://github.com/FirdausNova/pes2018-revived/releases/tag/v1.2.0) atau lebih baru. Di detail laga, nama pemberi assist hanya muncul jika server mengirimkannya untuk gol tersebut.

Buka **Laga → Hasil akhir** dan pilih baris bertanda panah. Linimasa menampilkan pencetak gol di sisi timnya, termasuk waktu tambahan (`45+2′`) dan babak perpanjangan waktu (`104′`). Jika tersedia, nama pemberi assist muncul di bawah pencetak gol. Jika nama pencetak kosong, launcher menampilkan **Gol**. Hasil adu penalti ditampilkan terpisah.

Jika jumlah gol salah satu tim berbeda dari skor, muncul catatan **Detail gol tidak lengkap**. Skor tetap mengikuti hasil pertandingan. Baris tanpa data gol yang valid tidak bisa dibuka. Tekan **Esc** atau pilih **×** untuk kembali.

<details>
<summary><strong>Lihat contoh laga dengan perpanjangan waktu dan adu penalti</strong></summary>

![Contoh hasil 2–2 dengan empat gol dan skor adu penalti 4–3](Docs/assets/match-id.png)

</details>

## Pemeriksaan CPK

Tutup PES 2018 dan pilih folder game sebelum mengunduh. Launcher mencocokkan isi folder `download` dengan katalog, `DpFileList.bin`, dan catatan instalasi. Hash dihitung di latar belakang. Selama sesi yang sama, launcher memakai kembali hasilnya jika ukuran dan waktu modifikasi file tidak berubah.

| Status di Unduhan | Arti dan tindakan |
| --- | --- |
| **Sudah ada** | Nama, ukuran, dan hash cocok. Pilih **Daftarkan** untuk memakai file tanpa mengunduh ulang. |
| **Bentrok** | Nama sama, isi berbeda. Pilih **Tinjau** dan periksa nama file sebelum menyetujui penimpaan. Launcher menghitung ulang hash sebelum mengganti file. |
| **Duplikat** | File dengan nama lain memiliki isi yang sama. Periksa nama yang ditampilkan. Launcher tidak menghapus duplikat secara otomatis. |
| **Terdaftar · File hilang** | Entri ada di `DpFileList.bin`, tetapi file CPK tidak ditemukan. |
| **Belum terdaftar** | File ada di folder game tanpa entri yang sesuai. Jika statusnya juga **Sudah ada**, pilih **Daftarkan**. |

**Jika paket wajib bentrok**, antrean berhenti sebelum mengunduh paket itu dan tetap dijeda saat launcher dibuka kembali. Pilih **Tinjau** untuk mengambil keputusan. Kamu tetap bisa memilih **Play Offline** selama antrean menunggu.

### Unduhan dan pemulihan

- **Pasang atau perbarui** — Pilih **Unduh** lalu **Pasang** untuk paket baru, atau **Update** untuk paket yang sudah terpasang. Beranda bisa memasang seluruh paket wajib beserta prasyaratnya dalam satu antrean. Pilih **Play** setelah selesai.
- **Jeda dan lanjutkan** — Unduhan yang terputus akan dilanjutkan saat launcher dibuka lagi jika sumber mendukungnya. Antrean yang kamu jeda sendiri menunggu **Lanjutkan**. Jika semua sumber hanya melayani file utuh, unduhan dimulai dari awal. **Batalkan** meminta konfirmasi sebelum menghapus data parsial.
- **Verify & Repair** — Pilih paket terkelola yang hilang atau berubah untuk dipulihkan dari cache lokal atau versi yang cocok di katalog. CPK lain tidak disentuh.
- **Pembaruan launcher** — Pembaruan opsional muncul di Setelan dan pembaruan wajib di Beranda. Launcher memeriksa hash serta tanda tangan file sebelum memulai ulang. Jika gagal berjalan, launcher mencoba memulihkan versi sebelumnya.

<details>
<summary><strong>Cadangan dan pemulihan file asli</strong></summary>

Jika kamu mendaftarkan CPK yang sudah cocok, file aslinya tetap ada saat paket dicopot. Jika kamu menyetujui penimpaan, **Copot** mengembalikan CPK asli beserta entri lamanya di `DpFileList.bin` jika sebelumnya terdaftar. Launcher mempertahankan isi dan urutan relatif entri manual lain serta melindungi file `dt80_*` dan `LIVE*`.

Setelah operasi berhasil, launcher menyimpan hingga lima cadangan per lokasi. Cadangan yang dilindungi dihitung lebih dulu, lalu slot tersisa diisi cadangan terbaru.

| Lokasi | Selalu disimpan |
| --- | --- |
| `%SystemRoot%\System32\drivers\etc\R18Connect-backups` | HOSTS pertama dan cadangan yang dirujuk `LastChange.json`. File `.bak` dan `.bak.json` dihitung sebagai satu pasangan. |
| `download\.revived-backups` di folder game | Semua file asli yang masih diperlukan untuk mencopot paket, meski jumlahnya melebihi lima folder. |

Launcher melewati file asing dan folder yang tidak dikenali. Cadangan terkunci bisa tersisa sampai operasi berikutnya berhasil. Kegagalan pembersihan tidak membatalkan operasi utama.

</details>

<details>
<summary><strong>Jika tombol Play belum tersedia</strong></summary>

Periksa **Koneksi**. Jika HTTP dan Gate sudah terjangkau, cek folder game, entri HOSTS, dan pembaruan wajib. Launcher juga memerlukan [kebijakan versi](Docs/API.md#windows-application-updates) yang valid. Saat layanan terganggu, data tersimpan untuk URL yang sama bisa dipakai jika usianya kurang dari 24 jam. Pilih **Cek lagi** atau **Play Offline** jika data belum tersedia.

Lokasi game, preferensi, dan cache unduhan disimpan di `%LOCALAPPDATA%\Revived\Connect`.

</details>

## Panduan pengembang

Gunakan PowerShell 5.1 atau 7 di Windows x64 dengan Visual Studio Build Tools dan Roslyn. Aplikasi WinForms menyertakan [antarmuka WebView2](Client/UI) dan memakai SDK di `Client/SDK`. Jalankan dari root repo.

```powershell
.\build.ps1 -Test
```

Hasil build ada di `Release/1.3.0/Revived.Connect.exe`. Untuk ZIP publik, ambil EXE hasil build, [Client/Revived.json](Client/Revived.json), dan [Client/Credits.txt](Client/Credits.txt). Build mempertahankan konfigurasi lokal di folder Release, jadi jangan salin konfigurasi dari sana. Tes memakai layanan lokal sementara, HOSTS tiruan, dan folder game tiruan.

Untuk pemeriksaan tambahan dengan Node.js dan WebView2, jalankan skrip berikut.

```powershell
.\Tests\Views.ps1
.\Tests\MatchDetail.ps1
.\Tests\Resume.ps1
.\Tests\UpdateFlow.ps1
```

Ikuti [panduan pratinjau lokal](Docs/API.md#previewing-sample-data-without-modifying-the-game-server) untuk mencoba UI tanpa backend aktif. Di **Laga → Hasil akhir**, [data contoh](Docs/examples/results.json) memuat pertandingan dengan linimasa lengkap, sebagian, dan tanpa data gol.

---

[Kredit foto dan lisensi](Client/Credits.txt) · [Situs pemain](https://github.com/FirdausNova/pes2018-revived-web) · Tangkapan layar Revived Connect 1.3.0 dengan data contoh

Proyek penggemar tidak resmi. Pemain perlu memiliki salinan PES 2018 sendiri.
