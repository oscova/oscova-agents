### Baru

- Agen Anda dapat menelepon Anda. Minta langsung atau tuliskan panggilan itu dalam tugas, lalu jawab atau tolak pada kartu. Panggilan memerlukan plugin Live Voice. Untuk agen yang sudah Anda miliki, aktifkan dulu `call__start` dan `call__end` di pengaturannya.

  ![Kartu yang menunjukkan asisten sedang menelepon, dengan Tolak dan Jawab](whats-new-voice-call.webp)

- Tugas dapat memeriksa apakah ada pekerjaan sebelum berjalan. Tambahkan pemeriksaan **Jalankan hanya jika**, dan tugas terjadwal yang tidak punya pekerjaan akan dilewati sebelum memanggil model Anda. Ini menghemat token.

  ![Tugas dengan pemeriksaan Jalankan hanya jika di bawah jadwalnya](whats-new-run-only-if.webp)

- Sembunyikan nama dan teks pribadi lain dari agen Anda. Tambahkan sebagai **Kata tersamar** di **Pengaturan > Akun & Akses > Privasi**. Agen melihat teks pengganti saat menggunakan alat file Oscova, dan file Anda tetap menyimpan teks aslinya. Pesan chat, lampiran, dan perintah shell tidak tercakup.
- Ketik `/permissions` untuk melihat atau mengubah persetujuan alat dalam chat, atau `/resume` untuk membuka kembali chat terbaru. Keduanya juga berfungsi di Discord, Telegram, pesan langsung Slack, Gmail, dan Outlook.

  ![Perintah /permissions dan /resume di kotak pesan](whats-new-chat-commands.webp)

- Instal plugin agen satu kali, lalu pilih agen mana yang menggunakannya. Operator juga dapat membagikan plugin kepada pengguna lain.
- Minta agen di chat untuk mengimpor keterampilan dari folder atau menggunakan plugin yang sudah Anda instal. Untuk agen yang sudah Anda miliki, aktifkan dulu `skillauthoring__import` dan `agentplugin__assign` di pengaturannya.
- Buka bilah sisi dari tepinya untuk melihat nama di samping setiap ikon.

  ![Bilah sisi dengan nama di samping setiap ikon](whats-new-sidebar-names.webp)

- Lihat perubahan di jendela ini setelah setiap pembaruan. Buka lagi kapan saja dari menu akun Anda.

### Ditingkatkan

- Perintah shell dan skrip kini hanya dapat mengakses keterampilan yang ditetapkan untuk agennya. Jika sebuah perintah bergantung pada keterampilan lain, tetapkan keterampilan itu untuk agen tersebut.
- Chat baru dimulai dengan mode persetujuan yang terakhir Anda pilih.
- Daily Memory, Dreaming, dan Night Shift melewati proses saat tidak ada yang baru.
- Tautan di chat, **Artefak**, dan **File** membuka dokumen yang sama di ruang kerja, lengkap dengan gambar dan pratinjau PDF.
- Riwayat notifikasi Anda kini dienkripsi saat Anda membuka brankas.
- Frasa pemicu bawaan Live Voice kini "Hey Agent". Frasa yang sudah Anda simpan tidak berubah.

### Diperbaiki

- Anda dapat melanjutkan chat setelah beralih ke penyedia model lain.
- Balasan terus berjalan saat alat file memperbarui progresnya.
- Rekaman tanpa suara tidak lagi dikirim ke agen sebagai pesan.
- Teks dan tautan panjang kini dibungkus di dalam chat, dan halaman Tugas muat di jendela yang lebih kecil.
