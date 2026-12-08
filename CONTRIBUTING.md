# Berkontribusi

Terima kasih sudah mau berkontribusi ke **SapaBisnis**.

## Cara kontribusi

1. Fork repo ini, lalu buat branch dari `main`:
   `git checkout -b feat/nama-fitur` atau `fix/nama-bug`
2. Jalankan `dotnet build` dan `dotnet test` sebelum push. Pastikan keduanya hijau.
3. Ikuti pola yang sudah ada: satu fitur = satu folder di `Features/`, handler async, validator FluentValidation, dan test untuk validator/handler yang diubah.
4. Tulis pesan commit Bahasa Indonesia yang jelas, contoh: `feat: tambah filter produk berdasarkan stok`
5. Buat Pull Request ke `main` dan jelaskan perubahan + cara mengujinya.

## Hal yang dijaga

- Jangan commit secret, password, token, atau connection string asli.
- Jangan ubah struktur Clean Architecture (Domain tidak boleh bergantung ke Infrastructure/Api).
- Komentar seperlunya saja, kode harus bisa dibaca tanpa penjelasan panjang.
- Broadcast hanya ke kontak yang opt-in; jangan menambahkan fitur spam atau pengirim massal tanpa batas laju.

## Catatan CLA (Contributor License Agreement) — sederhana

Dengan mengirim Pull Request ke repo ini, kontributor menyetujui bahwa:

1. Kode yang dikirim adalah karya sendiri (atau kontributor berhak mengirimkannya).
2. Kode tersebut dilisensikan di bawah lisensi MIT, sama seperti repo ini.
3. Pemilik proyek (Muhammad Ghalib Pradipa) boleh memakai kode tersebut juga di versi Pro / Cloud SapaBisnis yang bersifat tertutup, tanpa kewajiban membayar royalti.

Catatan ini dibuat agar jalur Open Core tetap jelas sejak awal: v1 Core gratis selamanya, sedangkan fitur Pro dikembangkan terpisah dan tidak mengunci ulang fitur Core.

## Issue pertama

Cari label `good first issue` kalau baru pertama kali kontribusi. Kalau ragu, buka issue dulu untuk diskusi sebelum coding.
