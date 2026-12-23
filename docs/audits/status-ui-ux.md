# Audit UI/UX Status dan Test Now

Audit awal berbasis kode Windows Forms dan pratinjau simulasi pada skala 100%. Penilaian awal bersifat sementara. Perbaikan kode sudah diterapkan. Tampilan nyata Windows, pembaca layar, tema kontras tinggi, dan DPI masih perlu diuji pada mesin Windows.

## Penilaian

| Aspek | Skor | Temuan |
|---|---:|---|
| Aksesibilitas | 2/4 | Tombol dan label tersedia. Hasil dinamis belum memiliki pengumuman khusus untuk pembaca layar. |
| Performa | 3/4 | Permintaan berjalan asinkron dan tes kecepatan dijalankan bergantian. Performa UI belum diukur di Windows. |
| Tampilan dan tema | 2/4 | Warna status tetap perlu diperiksa dalam mode kontras tinggi. |
| Kontrol Windows | 3/4 | Kontrol Windows Forms dan tombol pembatalan keyboard digunakan. |
| Skala dan ukuran | 2/4 | Ukuran dialog tetap perlu diperiksa pada DPI tinggi dan layar kecil. |
| **Total** | **12/20** | **Cukup, sementara** |

## Temuan dan tindak lanjut

- **P2 — Hasil dinamis.** Fokus dapat tetap pada tombol saat tes selesai. Periksa dengan Windows Narrator dan tambahkan pemberitahuan aksesibilitas bila hasil tidak terbaca. Lokasi: `MonitorForms.cs`, metode `RunTestAsync`.
- **P2 — Kontras tinggi.** Warna status yang ditentukan langsung mungkin kurang terbaca pada tema kontras tinggi. Uji tema Windows dan gunakan warna sistem jika diperlukan. Teks status juga menunjukkan keadaan. Lokasi: `Ui.cs`, metode `StateColor`.
- **P2 — Skala.** Dialog berukuran tetap berisiko terpotong pada layar kecil atau skala tinggi. Uji pada 100%, 150%, dan 200%. Bila terpotong, izinkan perubahan ukuran atau gulir pada konten sambil menjaga tombol tetap terlihat. Lokasi: `MonitorForms.cs`, konstruktor `StatusForm`.

## Yang sudah bekerja

Test Now tersedia di Status dan menu tray. Cancel Test menghentikan tes. Hasil hanya menampilkan Download dan Upload, serta penggunaan data diinformasikan sebelum tes. Help menempatkan Close di luar konten yang dapat digulir. Permintaan jaringan tidak memblokir antarmuka.

## Verifikasi berikutnya

1. Periksa navigasi Tab, Escape, serta pengumuman hasil dengan Narrator di Windows.
2. Periksa tema kontras tinggi, skala DPI, dan keterlihatan tombol pada layar kecil.
3. Jalankan audit ulang dan lakukan penyempurnaan akhir untuk temuan yang terkonfirmasi.

## Perbaikan yang diterapkan

- Label umpan balik memakai pengumuman UI Automation yang sopan. Nama aksesibel hasil mencantumkan Download dan Upload beserta nilainya.
- Mode kontras tinggi memakai warna teks sistem. Warna status diperbarui saat warna sistem berubah.
- Status dapat diubah ukurannya. Konten dapat digulir sementara tombol tetap berada di luar area gulir. Ukuran awal dibatasi ke area kerja layar.
- Tes Windows Forms mencakup hasil, pembatalan, kegagalan, penutupan, ukuran jendela, dan pemilihan warna kontras tinggi. Tes ini perlu dijalankan di Windows.
