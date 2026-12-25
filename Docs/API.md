# API untuk PES 2018 Revived Connect 1.3

Dokumen ini mengikuti kode yang dipakai EXE di folder Release/1.3.0. Client menggunakan **HTTP GET untuk membaca data publik**. Launcher tidak mengirim kredensial, tidak mengakses database game dan tidak membutuhkan token admin. Seluruh nama, statistik dan tanggal di folder `examples` adalah contoh.

## Mulai dari tiga layanan

| Kunci di Revived.json | Nilai bawaan | Tanggung jawab |
|---|---|---|
| server | 127.0.0.1 | IPv4 game untuk HOSTS, HTTP, Gate dan STUN |
| httpPort | 8080 | Endpoint kesehatan milik server Python |
| gatePort | 10000 | Gate TCP |
| stunPort | 3478 | STUN UDP |
| relayPort | 15000 | Port GameRelay yang ditampilkan di Koneksi |
| portal | http://127.0.0.1:4321 | Situs Astro. Buka /id/account/ dan /id/rankings/ melalui browser |
| news | http://127.0.0.1:4324/api/editor/public/news | Artikel terbit dari server editor Node |
| community | http://127.0.0.1:8080/api/community/v1 | URL dasar API komunitas yang perlu disediakan |
| launcherVersion | http://127.0.0.1:8080/api/launcher/version | Kebijakan versi launcher dan metadata EXE |
| manifest | http://127.0.0.1:8080/dlc/patch_manifest.json | Daftar paket CPK |
| requireCatalogForOnline | false | Jika true, Play online perlu katalog yang berhasil dibaca saat itu |
| externalHosts | [] | Daftar nama host HTTPS yang boleh memasok file eksternal |

Letakkan `Revived.json` di samping EXE. Tutup launcher, ubah konfigurasi, lalu buka kembali. Tanpa berkas ini EXE memakai nilai bawaan di atas. Ubah URL layanan satu per satu jika pindah host. Mengubah `server` saja tidak mengganti `news`, `portal`, `manifest`, `launcherVersion` atau `community`.

**Saran urutan backend.** Uji /health dan /api/launcher/version dulu. Berikutnya sediakan status, lobbies, live dan results. Lanjutkan dengan rankings, leaderboards, competitions lalu statistik myClub. Berita dan patch bisa dikerjakan terpisah. Layanan komunitas dapat berjalan sebagai proses terpisah pada port sendiri. Arahkan `community` ke URL tersebut. Tidak perlu menaruh data publik di bawah rute admin Python yang meminta token.

**Saat deploy.** Gunakan alamat yang dapat dijangkau PC pemain. Pada PC pemain 127.0.0.1 berarti komputer pemain sendiri. Periksa `public_host` di konfigurasi game. HOSTS hanya mengarahkan nama ke alamat IP. HOSTS tidak mengubah port HTTP game. Contoh README server menggunakan 80, sedangkan config lokal yang diperiksa menggunakan 8080. Bila game meminta 80, pastikan layanan atau penerusan yang sesuai tersedia. Perubahan konfigurasi atau server tidak dilakukan oleh launcher.

## Kontrak layanan

Semua path relatif terhadap `community` kecuali baris bertanda URL penuh atau server game. Setiap nama berkas di kolom contoh bisa dibuka untuk melihat bentuk JSON lengkap.

| GET | Contoh JSON | Pemakaian | Ketersediaan berdasarkan source |
|---|---|---|---|
| /health pada server game | [health](examples/health.json) | Status HTTP | Sudah ada di pes18_server/http_server.py |
| URL news | [news](examples/news.json) | Kabar Revived | Sudah ada di server/admin.mjs pada portal |
| /status | [status](examples/status.json) | Angka pemain online | Kontrak portal |
| /lobbies | [lobbies](examples/lobbies.json) | Ruang aktif dan kapasitas | Kontrak portal |
| /live | [live](examples/live.json) | Laga berlangsung | Kontrak portal |
| /results | [results](examples/results.json) | Riwayat skor | Kontrak portal |
| /competitions | [competitions](examples/competitions.json) | Tur, piala, kualifikasi, babak gugur | Kontrak portal |
| /rankings | [rankings](examples/rankings.json) | Divisi Online | Kontrak portal |
| /leaderboards | [leaderboards](examples/leaderboards.json) | Pengguna, tim dan pesepak bola | Kontrak portal |
| /myclub/pvp | [PvP](examples/myclub/pvp.json) | myClub antarpemain | Endpoint baru yang perlu dibuat |
| /myclub/vscom | [VS COM](examples/myclub/vscom.json) | myClub melawan komputer | Endpoint baru yang perlu dibuat |
| URL launcherVersion | [launcher_version](examples/launcher_version.json) | Versi wajib atau opsional | Perlu disediakan pemilik server |
| URL manifest | [patch_manifest](examples/patch_manifest.json) | Daftar CPK | Server Python bisa menyajikan bila berkas diterbitkan |
| /dlc/nama.cpk pada server game | Biner CPK | Unduhan langsung | Sudah ada di server Python |

“Kontrak portal” berarti `src/data/community.ts` pada web sudah mendefinisikan bentuk respons. Implementasi feed publik tersebut belum ditemukan di proyek server yang diperiksa. Menjalankan server game saja belum menghasilkan seluruh layar komunitas.

### Aturan HTTP

- Kirim HTTP 200, JSON UTF-8, idealnya `Content-Type: application/json; charset=utf-8`. Hindari redirect, halaman HTML login, cookie dan token. Hanya GET, tanpa body atau query wajib.
- Berita serta feed komunitas menggunakan objek `{"items":[...]}`. Kirim `{"items":[]}` jika layanan berfungsi tetapi belum ada baris. Gunakan 503 bila sumber sedang bermasalah. Status selain 200, respons rusak atau timeout ditampilkan sebagai data tidak tersedia. Jangan mengubah data gagal menjadi angka 0.
- Batas JSON 1 MiB per endpoint sebelum parsing, maksimal 500 item dibaca. Kembalikan yang paling baru lebih dahulu. Tidak ada pagination di 1.3. Kirim JSON biasa tanpa kompresi HTTP. Respons kesehatan maksimal 3 detik, feed dan manifest 6 detik. Launcher menyegarkan feed komunitas sekitar 30 detik saat aktif. Katalog patch diperiksa terpisah. Gunakan snapshot terkini. Skor lama tidak boleh terus diberi label live oleh server.
- Patuhi tipe data pada contoh. Angka dikirim sebagai number. Waktu memakai ISO 8601 dengan zona waktu, misalnya `2026-12-26T12:00:00Z`. Launcher menampilkan waktu lokal. Gunakan ID stabil, nama tampilan publik dan teks biasa. Tidak perlu mencantumkan alamat IP pemain, SteamID, token, atau data login.
- HTTP kesehatan memakai `{"status":"ok","game":"PES2018"}`. Gate menerima koneksi TCP. STUN menjawab Binding Request RFC 5389. Status relay hanya informatif. Sukses HTTP tidak membuktikan bahwa game bisa menyelesaikan pertandingan.
- Connect memasang 8 domain sesuai README Revived. Pemain dapat melihat daftar tepatnya di `Client/HostsBackend.ps1` pada paket source. Play online memeriksa HTTP, Gate, instalasi dan delapan entri HOSTS. Gangguan feed web tidak memblokir game.

## Arti data per endpoint

### Berita, aktivitas dan pertandingan

- **news** — `id` unik, `category` salah satu dari `event`, `maintenance`, `data`, `announcement`. Isi `title`, `summary`, `body` dengan objek bahasa seperti `{"id":"Piala","en":"Cup"}`. Untuk respons editor cukup tiga teks dan kategori. `at`, `expires` dan `priority` opsional bagi launcher. Hanya tampilkan artikel terbit. Artikel maintenance tidak menentukan status koneksi.
- **status** — satu elemen. `state` menggunakan online, maintenance atau offline. `checkedAt` adalah waktu snapshot. `onlinePlayers` dan `divisionsPlayers` menghitung pemain unik. Jumlah ruang dan pertandingan berasal dari panjang lobbies dan live.
- **lobbies** — satu item per ruang aktif. Wajib ada name, mode, players, capacity dan locked. Gunakan bilangan bulat dan boolean. Jangan kirim kata sandi. Launcher merangkum lima lobi pertama.
- **live** — satu baris per laga. Kirim id, mode, home, away. `score` adalah pasangan [gol kandang, gol tandang], `minute` opsional. Bila belum tahu skor, hilangkan score. Jangan mengisi [0,0] jika hasil belum diketahui. Laga selesai pindah ke results.
- **results** — tambahkan playedAt dan status final atau interrupted. `penalties` opsional, misalnya [4,3], disimpan terpisah dari skor pertandingan. Urutkan terbaru dahulu.
- **competitions** — id, name, startsAt dan status upcoming, open, in_progress atau completed. Opsional phase dalam bentuk teks lokal, nextMatch, qualifiers, playoffs dan results. Setiap babak playoffs memiliki round serta matches. Pertandingan memakai home, away dan opsional startsAt, score, penalties. Fitur Ikuti menyimpan tanda favorit lokal di launcher.

### Peringkat

**rankings** memakai rank, player, division (1–12), points dan rating. Launcher mengurutkan berdasarkan rank dari server. Gunakan aturan seri yang konsisten.

**leaderboards** memakai `metric`, `name`, `detail` dan `value`. Kirim semua kategori di satu array. Launcher menampilkan enam teratas per kategori.

| metric | name | value dan urutan |
|---|---|---|
| active | Nama pengguna | Jumlah laga selesai, tertinggi dulu |
| goals | Nama pengguna | Jumlah gol, tertinggi dulu |
| defence | Nama pengguna | Rata-rata kebobolan per laga, terendah dulu. Usulan minimal 5 laga |
| teams | Nama tim | Frekuensi tim dipilih, tertinggi dulu |
| scorers | Pesepak bola | Gol, tertinggi dulu |
| assists | Pesepak bola | Assist, tertinggi dulu |

**myclub/pvp dan myclub/vscom** memiliki bentuk yang sama, tetapi data wajib dipisahkan di backend. Gunakan satu baris per entitas dan metrik. Urutkan nilai tertinggi dahulu. Berikan urutan stabil untuk nilai seri.

| metric | name | detail | value |
|---|---|---|---|
| teamGoals | Nama klub | Manajer | Gol tim dari hasil final |
| scorers | Nama pesepak bola | Klub pemilik | Gol untuk klub tersebut |
| assists | Nama pesepak bola | Klub pemilik | Assist untuk klub tersebut |
| wins | Nama manajer | Klub | Jumlah kemenangan |

**Contoh logika agregasi.** Ketika sebuah laga final dicatat, gunakan ID pertandingan untuk mencegah duplikasi. Pisahkan mode sebelum menghitung. Untuk pencetak gol gunakan identitas pemilik dan ID pemain dalam skuad, jangan kelompokkan berdasarkan nama saja. Simpan gol tim dari hasil final, karena pemain bisa dijual. Jangan menjumlahkan penalti adu tendang sebagai gol biasa. Hasil terputus tidak masuk klasemen sampai disahkan.

Di server yang diperiksa, `myclub_store/vscom.py` memanggil `progression.py` untuk gol dan assist. `divisions.py` mencatat skor tim. Belum terverifikasi bahwa data gol individual PvP tersedia. Jika mode atau pencetak gol tidak bisa dipastikan, hilangkan kategori yang belum didukung. Jangan menyalin angka VS COM ke PvP.

## Pembaruan aplikasi Windows

### GET /api/launcher/version

Arahkan `launcherVersion` di Revived.json ke endpoint ini. Jika kuncinya belum ada di konfigurasi lama, client memakai `http://<server>:<httpPort>/api/launcher/version`. Server hanya perlu menyajikan JSON publik. Tidak ada token, data akun atau unggahan dari PC pemain. Sediakan layanan ini sebelum membagikan client ke pemain.

**Untuk mencoba v1.3.0**, sajikan [contoh JSON versi bertanda tangan](examples/launcher_version.json) apa adanya di endpoint lokal. File tersebut cocok dengan EXE yang dibagikan bersama dokumen ini. Jika ingin uji cepat, gunakan juga server contoh Node.js di akhir dokumen. Contoh menggunakan localhost dan `minimum_version` 1.3.0. Pada deployment, tentukan URL HTTPS publik yang benar untuk endpoint dan file unduhan. Kunci alamat server game saja tidak mengubah semua URL lain di Revived.json.

| Field | Kontrak |
|---|---|
| `minimum_version` | String seperti `1.3.0`. Pemain di bawah versi ini harus memperbarui launcher sebelum bermain online. |
| `latest_version` | String versi tertinggi yang ditawarkan. Harus sama atau lebih tinggi dari minimum. Perbandingan numerik menerima 3 atau 4 komponen. |
| `download_url` | Tautan langsung ke EXE. HTTPS atau HTTP loopback untuk pengujian, tanpa autentikasi atau redirect. |
| `size` | Jumlah byte EXE, 4096 sampai 268435456. |
| `sha256` | 64 digit heksadesimal untuk file EXE final. |
| `signature` | Tanda tangan EXE dalam Base64 yang dihasilkan oleh alat penerbitan. |
| `changelog` | Array opsional maksimal 50 string, masing-masing maksimal 500 karakter. Enam catatan pertama ditampilkan saat konfirmasi. |

Selalu terbitkan seluruh metadata. Jika versi terbaru lebih tinggi dari versi client, URL, ukuran, digest dan tanda tangan harus tersedia. Jangan mengirim pembungkus `items`. Sajikan HTTP 200, UTF-8 dan `Cache-Control: no-store`. Batas waktu pembacaan versi 5 detik. Jangan menyajikan halaman login atau HTML pada rute ini.

| Kondisi | Perilaku launcher |
|---|---|
| Versi pemain di bawah minimum | **Update Launcher** didahulukan dari update CPK. Play Offline tetap tersedia. |
| Pemain memenuhi minimum dan ada versi baru | **Play** mengikuti pemeriksaan game dan patch. Pembaruan opsional ditawarkan di **Setelan**. |
| Pemain setara atau lebih baru dari versi terbaru | Tidak ada tawaran downgrade. |
| API bermasalah dan aturan terakhir untuk URL ini masih berumur kurang dari 24 jam | Terapkan minimum dan versi terbaru terakhir yang valid. Setelan menandai penggunaan data tersimpan. |
| Belum ada data atau sudah 24 jam | Cek lagi dan Play Offline. Online menunggu respons valid. |

Launcher memeriksa saat mulai, selama aktif kira-kira setiap 30 detik, sebelum Play online dan sebelum mengunduh EXE baru. Hasil valid disimpan per URL di `%LOCALAPPDATA%\Revived\Connect\version-*.json`. Pemeriksaan gagal dan restart tidak memperpanjang umur cache. Data versi memakai kebijakan terpisah dari `requireCatalogForOnline`. Pembatasan online di launcher perlu diikuti pemeriksaan kompatibilitas di layanan game jika aturan harus berlaku untuk semua client.

### Menerbitkan EXE baru

1. Gunakan paket source pada akun Windows penerbit. Sesuaikan versi assembly, file, label UI, lokasi hasil build dan tes. Bangun dan uji rilis x64. Pastikan nama file `Revived.Connect.exe`. Jika menambahkan tanda tangan Windows, lakukan sebelum membuat metadata di bawah.
2. Di PowerShell 7, jalankan perintah berikut dari root source. Contoh berikut membuat metadata untuk rilis 1.3.0. Untuk rilis selanjutnya ubah lokasi, URL dan minimum sesuai kebutuhan.
   
```powershell
./Client/Publish.ps1 -Exe ./Release/1.3.0/Revived.Connect.exe -Minimum 1.3.0 -Url 'https://cdn.example.org/releases/1.3.0/Revived.Connect.exe' -Notes @('Pembaruan launcher','Perbaikan unduhan') | Set-Content -Encoding utf8 ./launcher_version.json
```

3. Alat menghitung ukuran, SHA-256, versi file dan tanda tangan RSA 3072 PKCS#1 v1.5 dengan SHA-256 atas byte EXE. [Kunci publik](Publisher.xml) tertanam dalam launcher. Kunci privat dilindungi Windows untuk akun penerbit di `%LOCALAPPDATA%\Revived\Publisher\connect-signing.dpapi`. Jangan bagikan kunci privat. Simpan akses ke profil penerbit. Salinan file terenkripsi saja belum tentu dapat dibuka di PC atau profil lain. Jangan membuat pasangan kunci baru untuk memperbarui client yang telah didistribusikan.
4. Unggah file EXE final, kemudian layani JSON di endpoint versi. Konfirmasi ukuran dan hash unduhan sama dengan keluaran alat. Untuk detail implementasi lihat [verifikasi RSA di .NET](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.rsa.verifydata?view=netframework-4.8) dan [ProtectedData](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.protecteddata?view=windowsdesktop-9.0). Tanda tangan ini khusus verifikasi updater Revived. Windows Authenticode adalah mekanisme terpisah. Sajikan kebijakan versi melalui HTTPS karena tanda tangan EXE tidak mencakup alamat, catatan rilis, atau minimum versi.
5. Uji rilis sebagai update opsional di PC uji sebelum menaikkan minimum. Client 1.2.0 bermigrasi ke 1.3.0 melalui ZIP manual. Tutup launcher lama dan pertahankan konfigurasi masing-masing pemain. EXE selanjutnya dapat diperbarui dari dalam aplikasi.

Saat pemain mengonfirmasi update, client memverifikasi SHA-256, tanda tangan, nama assembly, versi file dan versi assembly. Proses pembantu menunggu launcher lama keluar, membuat salinan `Revived.Update-*.bak`, lalu membuka versi baru. Jika startup gagal sebelum konfirmasi, helper mencoba memulihkan versi lama. Gunakan folder yang dapat ditulis pemain. Jika terhalang penguncian file, tutup launcher, periksa backup, dan gunakan ZIP yang diketahui baik untuk pemulihan manual. Update tidak mengganti Revived.json atau folder game.

## Unduhan CPK yang dapat dilanjutkan

Tambahkan `mirrors` ke masing-masing paket jika ada lebih dari satu lokasi. Contoh [manifest](examples/patch_manifest.json) menggunakan dua file dan host eksternal `cdn.example.org`. Ganti ukuran dan SHA-256 contoh. Izinkan host yang dipakai dalam `externalHosts` di konfigurasi client. Semua lokasi harus menyediakan isi file yang identik dengan digest yang sama.

- Launcher mencoba `url` utama lalu mirror sesuai urutan. Batas tiga putaran dengan jeda bertahap. Jika semua gagal, tombol Coba Lagi muncul. Transfer yang sedang aktif dapat dilanjutkan kembali setelah restart. Jeda tetap tersimpan. Batalkan meminta konfirmasi sebelum menghapus bagian yang belum selesai.
- File sementara disimpan berdasarkan digest dan ukuran di folder `Packages`. Perubahan URL saja tidak membatalkan progres. Rilis yang berbeda tidak digabungkan. Bila isi antrean untuk pemasangan berubah, launcher meminta konfirmasi lagi. Paket yang sudah selesai tetap ada. Gunakan SHA-256 untuk resume. Dukungan MD5 hanya untuk paket lama satu asal dan unduhan penuh.
- Saat melanjutkan file 12.345.678 byte dari byte 9.000.000, client mengirim `Range: bytes=9000000-`. Sumber yang mendukungnya memberi respons berikut, dilanjutkan byte sisanya.

```http
HTTP/1.1 206 Partial Content
Content-Type: application/octet-stream
Content-Range: bytes 9000000-12345677/12345678
Content-Length: 3345678
Accept-Ranges: bytes
```

Untuk bentuk permintaan dan respons byte, lihat [RFC 9110 bagian 14](https://www.rfc-editor.org/rfc/rfc9110.html#section-14).

Jika sumber memberi HTTP 200 penuh saat diminta rentang, launcher mencoba lokasi lain dulu. Jika perlu, launcher mengulang file dari awal. HTTP 416 memicu pemeriksaan file lokal dan percobaan sumber lain. Client menolak rentang yang tidak sesuai serta file dengan digest yang salah. Jangan aktifkan kompresi HTTP atau redirect untuk file paket.

Uji URL dari komputer pengembang dengan perintah berikut. Pastikan nilai awal, akhir dan ukuran total sesuai. Server yang hanya mengembalikan 200 tetap mendukung unduhan penuh.

```powershell
curl.exe -sS -D - -o NUL -H "Range: bytes=9000000-" "http://127.0.0.1:8080/dlc/revived_clubs.cpk"
```

### Verify & Repair

Pemain membuka **Unduhan → Verify & Repair** untuk membandingkan isi CPK dengan catatan versi terpasang. File yang sama besar tetapi berubah juga ditandai. Pilih baris hilang atau berubah, klik Perbaiki dan konfirmasi. File valid dan mod pribadi di luar catatan tidak ditulis. Perubahan manual daftar CPK menghentikan operasi.

Pemulihan memakai cache yang cocok atau unduhan versi yang sama dari katalog. Jika versi lama sudah ditarik dan tidak tersimpan di cache, tombol pemulihan untuk file itu dinonaktifkan. Simpan backup atau sediakan kembali rilis yang dibutuhkan. Launcher tidak menganggap versi lebih baru sebagai pengganti diam-diam. Tidak diperlukan endpoint perbaikan tersendiri.

## Patch Manager

Client 1.3 membaca **satu katalog publik**. Admin, penyimpanan dan proses penerbitan ada di sisi backend milikmu. Launcher hanya melakukan GET. Tidak ada permintaan untuk unggah, hapus, ubah paket atau mengirim daftar file pemain. Tampilan memakai ikon status bawaan. Backend tidak perlu menyediakan foto.

### Kontrak katalog

`GET /dlc/patch_manifest.json` mengembalikan HTTP 200 dengan JSON UTF-8. Objek terluar harus memuat `format: 1` dan `files` berupa array. Respons katalog kosong yang valid adalah `{"format":1,"files":[]}`. Jangan bungkus katalog di dalam `items`. Gunakan `Cache-Control: no-store` untuk manifest. Sajikan biner dengan HTTP 200 penuh atau 206 untuk rentang, tanpa redirect dan tanpa kompresi HTTP.

| Field di setiap elemen files | Jenis dan arti |
|---|---|
| `name` | String wajib. Identitas permanen sekaligus nama file di folder game. Nama dibandingkan tanpa membedakan huruf besar dan kecil. Mengganti nama membuat paket berbeda. |
| `title` | Teks maksimal 100 karakter. Default nama file. |
| `category` | Teks maksimal 48 karakter. Otomatis masuk filter. Default CPK. |
| `description` | Teks maksimal 500 karakter. Dua baris di daftar, sisanya terlihat saat rincian dibuka. |
| `changelog` | Teks maksimal 3.000 karakter. Gunakan `\n` untuk baris baru. Teks biasa tanpa HTML. |
| `version` | String maksimal 40 karakter, misalnya `"2.1"`. Label tampilan, tidak dibandingkan sebagai angka. |
| `url` | URL relatif terhadap manifest atau URL HTTPS dari host yang diizinkan. Maksimal 2.048 karakter. Default nama CPK di direktori manifest. |
| `size` | Integer wajib dalam byte, 4 hingga 34.359.738.368. Harus persis sesuai file. |
| `sha256` | SHA-256 file aktual dalam 64 digit heksadesimal. Wajib untuk CDN. Gunakan juga untuk paket satu server. |
| `mirrors` | Array opsional, maksimal 8 URL. Perlu SHA-256. Gunakan aturan host yang sama dengan `url`. |
| `required` | Boolean, default false. True mewajibkan paket dan seluruh dependensinya untuk Play online. Tidak memaksa unduhan atau instalasi diam-diam. |
| `requires` | Array nama CPK, default kosong. Maksimal 63. Semua prasyarat harus terdaftar di katalog. Siklus atau nama hilang membuat katalog ditolak. Pasang prasyarat lebih dulu. |
| `order` | Integer 0–99999, default 0. Angka lebih kecil ditempatkan lebih awal, prasyarat selalu didahulukan. Beri angka berbeda untuk urutan yang pasti. Urutan diterapkan di antara slot CPK milik launcher saat pemain memasang atau memperbarui paket terkait. |
| `dp_ver`, `exe_ver` | Integer, default 0. Rentang 0–400 dan 0–10502. Diperiksa saat pemasangan serta update. |

### Tombol Update di Beranda

Gunakan `"required": true` pada entri yang wajib untuk online. Kontrak manifest tetap format 1. Launcher menghitung kebutuhan setiap PC dari katalog dan catatan lokal. Tidak diperlukan endpoint progres atau perintah admin tambahan.

- Setelah pemain memilih game, **Update** menggantikan **Play** jika paket wajib belum ada atau perlu diperbarui. Semua prasyarat transitif ikut diperiksa meskipun bertanda opsional. Paket opsional lain tidak menghalangi Play.
- Launcher memeriksa katalog saat mulai, sekitar setiap 30 detik ketika jendela terlihat, ketika pengguna kembali dari kondisi tersembunyi, saat membuka Unduhan, saat memuat ulang, sebelum Update wajib dan sebelum Play online.
- Satu konfirmasi memulai antrean berurutan dari Beranda. Bar menunjukkan nomor paket, byte yang diterima dalam satuan B, KiB atau MiB, ukuran total dan persentase **file aktif**. Status berikutnya menunjukkan verifikasi dan pemasangan. Paket yang sudah ada dalam cache dapat langsung masuk verifikasi atau pemasangan.
- **Jeda** menyimpan progres. **Batalkan** menghapus bagian yang belum selesai setelah konfirmasi. Paket yang terpasang tetap ada. Cadangan berlaku per paket.
- Sesudah semua paket wajib terpasang, launcher menampilkan Play jika HOSTS dan server siap. Launcher tidak menjalankan game otomatis. Mode offline tidak mewajibkan patch. File milik launcher yang dihapus atau diubah manual mungkin perlu dipulihkan dari cadangan.

### Menerbitkan update

1. Pertahankan `name` asli, misalnya `revived_clubs.cpk`. Unggah versi baru lebih dahulu. URL file boleh berubah, misalnya `releases/2.1/clubs.cpk`. Biarkan URL lama tersedia selama transisi.
2. Hitung ulang ukuran dan SHA-256 dari CPK baru. Terbitkan seluruh manifest dalam satu langkah dengan `version`, `url`, `size`, `sha256` dan `changelog` terbaru. Cek bahwa URL file mengembalikan biner yang benar.
3. Perubahan digest atau ukuran memicu **Update**. Perubahan `order`, `requires`, `dp_ver` atau `exe_ver` juga memicu Update meski biner tetap sama. Mengubah judul, versi, deskripsi, kategori, status wajib, catatan, URL atau mirror saja tidak memicu unduh ulang. Tidak ada pembandingan versi semantik. Menerbitkan ulang digest lama menawarkan pengembalian versi via Update.
4. Pemain menutup game, memilih **Update** lalu menyetujui dialog. Launcher memakai cache yang sesuai atau mengunduh file baru, memverifikasi salinan, memeriksa file lama, mencadangkan dan mengganti file serta daftar CPK. Update tidak perlu mencopot prasyarat atau paket turunannya. Jika hanya metadata pemasangan berubah, CPK tidak perlu diunduh lagi. File lama yang dimodifikasi manual atau tidak tercatat tidak ditimpa.
5. Untuk menarik paket, hapus entri dari katalog beserta referensi dependensinya. Paket terpasang tetap ada di PC pemain dan dapat dicopot secara manual. Launcher tidak menghapus CPK lewat perintah server.

**Saat katalog bermasalah.** Dengan `requireCatalogForOnline: false`, Play menggunakan katalog terakhir yang valid dalam sesi itu. Tanpa katalog valid dalam sesi tersebut, Play tidak mewajibkan paket. Setel ke true pada konfigurasi distribusi jika katalog harus selalu tersedia sebelum Play. **Play Offline** tetap bisa dipakai. Pemeriksaan online memeriksa catatan instalasi, ukuran file dan daftar CPK. Pemeriksaan penuh isi file dilakukan saat memasang dan memperbarui. Untuk aturan kompetisi, validasi juga di server game karena pemeriksaan launcher berjalan di komputer pemain.

### Menyiapkan berkas

Berkas [contoh manifest](examples/patch_manifest.json) adalah templat dokumentasi. Ganti ukuran, URL dan digest sebelum diterbitkan. Nilai placeholder sengaja tidak lolos verifikasi.

1. Sediakan CPK yang memang boleh didistribusikan. Taruh di direktori `dlc` yang disajikan server. Setiap entri mewakili satu CPK. Batas versi ini 128 entri katalog dan 64 slot aktif atau tersimpan di daftar game.
2. Buat `patch_manifest.json` dengan `format` bernilai 1 dan array `files`. Server Revived menyediakan alat `tools/install_patch.py make-manifest`. Launcher juga mendukung SHA-256 untuk katalog yang dibuat sendiri.
3. Untuk setiap file isi `name`, `size` dalam byte, `dp_ver`, `exe_ver` dan `sha256` dari isi file. Format lama dengan md5 didukung untuk asal yang sama. Gunakan SHA-256 untuk rilis baru. Contoh PowerShell untuk memeriksa berkas lokal yang sudah kamu pilih.

```powershell
Get-Item .\revived_clubs.cpk | Select-Object Name,Length
Get-FileHash .\revived_clubs.cpk -Algorithm SHA256
```

4. Nama berkas maksimal 35 karakter ASCII termasuk ekstensi .cpk. Gunakan huruf, angka, garis bawah dan tanda hubung. Awalan dt80_ dan LIVE dengan angka dicadangkan. Untuk target DP 4.00 dan EXE 1.05.00 gunakan dp_ver 400 dan exe_ver 10500. Judul dan versi opsional. `requires` berisi nama CPK yang harus dipasang melalui launcher terlebih dahulu.
5. Tanpa url, file diambil relatif terhadap lokasi manifest. Untuk sumber eksternal, gunakan URL HTTPS langsung ke CPK, digest SHA-256 dan tambahkan host tepatnya ke `externalHosts` pada konfigurasi client, misalnya `["cdn.example.org"]`. Paket dari halaman login, redirect, ZIP, RAR atau EXE tidak didukung. Katalog dengan entri tidak valid ditolak.
6. Uji GET ke manifest dan satu berkas. Pastikan isi file cocok, tidak berupa halaman 404. Saat diperiksa folder dlc server lokal memiliki LiveUpdate dan belum memiliki manifest. Jangan mengubah nama LiveUpdate menjadi paket tambahan.

Launcher menyimpan cache di `%LOCALAPPDATA%\Revived\Connect\Packages`. Perubahan dilakukan ketika pemain memilih Pasang dan menyetujui konfirmasi. Targetnya `download\DpFileList.bin` yang sudah ada, panjang 3080 byte. Cadangan per operasi disimpan di `download\.revived-backups`. Catatan paket ada di `download\.revived-packages.json`. Jangan hapus catatan ini selama paket terpasang. Copot memindahkan file milik launcher ke cadangan. Jika daftar berubah secara manual, periksa konflik lebih dahulu. Pemulihan otomatis kegagalan berlaku untuk kesalahan yang tertangkap selama proses, bukan jaminan terhadap listrik padam.

## Mencoba data contoh tanpa mengubah server game

Dari folder yang memuat Docs, jalankan perintah berikut pada PC pengembang dengan Node.js. Server contoh hanya mendengar di loopback dan tidak membutuhkan npm install.

```powershell
node .\Docs\preview-server.cjs
```

Pada salinan terpisah dari folder aplikasi, ubah tiga nilai di Revived.json.

```json
{
  "launcherVersion": "http://127.0.0.1:18418/api/launcher/version",
  "community": "http://127.0.0.1:18418/api/community/v1",
  "news": "http://127.0.0.1:18418/api/editor/public/news"
}
```

Pertahankan kunci lain. Jalankan EXE dari salinan tersebut, buka Aktivitas dan Peringkat. Perbandingan C. Ronaldo di Garuda FC harus menunjukkan 24 gol PvP dan 32 gol VS COM. Ini data uji. Server contoh menyajikan metadata versi, berita dan data komunitas simulasi. Server contoh tidak menyediakan Gate, STUN, patch atau game. Tekan Ctrl+C untuk menghentikannya.

## Pemeriksaan cepat

```powershell
Invoke-RestMethod http://127.0.0.1:8080/health
Invoke-RestMethod http://127.0.0.1:18418/api/launcher/version
Invoke-RestMethod http://127.0.0.1:4324/api/editor/public/news
Invoke-RestMethod http://127.0.0.1:18418/api/community/v1/myclub/pvp
```

**Gejala umum.** Jika HTTP sehat tetapi Gate mati, periksa service TCP 10000. Jika berita tampil tetapi tabel belum tersedia, periksa URL community dan izin baca publik. Jika 401 terjadi pada /api/*, gunakan layanan publik terpisah atau adaptor server yang hanya mengembalikan data publik. Jangan menanam token admin di EXE atau Revived.json. Jika katalog gagal, cek path, JSON, versi, checksum serta daftar host eksternal.

