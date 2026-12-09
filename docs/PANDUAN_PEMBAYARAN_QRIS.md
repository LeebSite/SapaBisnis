# Panduan Pembayaran QRIS Midtrans — SapaBisnis (Tahap 5)

Pembayaran QRIS Tahap 5: agent membuat charge QRIS dari order,
pelanggan scan kode QR dan bayar, webhook Midtrans mengubah status
order menjadi lunas secara otomatis dan memindah kartu deal ke tahap
"Lunas".

## Bukti selesai Tahap 5

- Charge QRIS dibuat lewat Midtrans Core API (`POST /v2/charge`,
  `payment_type: "qris"`) dan mengembalikan URL gambar QR yang
  ditampilkan di halaman order.
- Webhook Midtrans (`POST /api/webhooks/midtrans`) memverifikasi
  `signature_key` (SHA512) sebelum memproses apa pun; signature salah
  ditolak 401 dan tidak mengubah data.
- Notifikasi `settlement` mengubah order menjadi Paid, booking yang
  terikat menjadi Paid, dan kartu deal (bila order dibuat dari kanban)
  pindah ke tahap "Lunas" dengan riwayat perpindahan.
- Notifikasi yang sama yang datang dua kali tidak mengubah apa-apa
  (idempotent) — aman dari retry Midtrans.
- Order yang sudah lunas atau dibatalkan tidak bisa dibuatkan
  pembayaran baru; pembayaran pending yang masih ada dikembalikan
  lagi bila agent menekan "Bayar QRIS" dua kali (tidak charge ganda).

## Endpoint

### Pembayaran — `api/payments` (butuh JWT + permission `payments.*`)

| Method & path | Isi |
|---|---|
| `POST /api/payments/orders/{orderId}/qris` | Buat charge QRIS untuk order. Mengembalikan PaymentDto berisi `midtransOrderId`, `status` (`pending`), `grossAmount`, dan `qrCodeUrl` (gambar QR). Order lunas/dibatalkan ditolak 409; Midtrans tidak terjangkau ditolak 502 |
| `GET /api/payments/orders/{orderId}` | Riwayat pembayaran satu order, terbaru dulu |
| `GET /api/payments/{id}` | Detail satu pembayaran |

### Webhook — `api/webhooks/midtrans` (tanpa JWT)

| Method & path | Isi |
|---|---|
| `POST /api/webhooks/midtrans` | Terima notifikasi Midtrans (JSON). Field yang dipakai: `order_id`, `transaction_id`, `transaction_status`, `status_code`, `gross_amount`, `signature_key`. Selalu 200 bila signature valid (termasuk untuk order tidak dikenal, supaya Midtrans berhenti retry); 401 bila signature tidak valid; 400 bila field wajib hilang |

## Event SignalR (hub `/hubs/inbox`)

- `PaymentCreated` — charge QRIS baru dibuat
- `PaymentUpdated` — status pembayaran berubah lewat webhook
- `OrderUpdated` — order berubah jadi Paid setelah settlement (kartu deal yang pindah tidak disiarkan terpisah di tahap ini — refresh papan kanban)

## Cara kerja webhook — dan batasannya

1. Midtrans memanggil `POST /api/webhooks/midtrans` dengan JSON
   notifikasi. Handler menghitung
   `SHA512(order_id + status_code + gross_amount + ServerKey)` dan
   membandingkannya dengan `signature_key` yang dikirim. Tidak cocok
   → 401, tidak ada yang diubah.
2. Payment dicari lewat `MidtransOrderId` (kolom unik). Tidak ketemu
   → 200 dengan `error` di body, dicatat di log.
3. Status payment diperbarui. Bila status baru sama dengan yang sudah
   tersimpan dan `transaction_id` sama, tidak ada yang diubah
   (idempotent).
4. Bila `transaction_status` adalah `settlement` (QRIS) atau `capture`,
   order diubah menjadi Paid, booking yang terikat (bila ada) menjadi
   Paid, dan kartu deal (bila order dibuat dari kanban) dipindah ke
   tahap bernama "Lunas" — tahap itu berasal dari seed default Tahap 3.
   Bila owner menghapus/mengganti label tahap "Lunas", kartu tidak
   dipindah (order tetap lunas, hanya kanban yang tidak bergerak).
5. Semua perubahan disimpan dalam satu `SaveChanges`.

Batasan yang dicatat jujur:

- **Hanya QRIS.** Metode lain (VA, e-wallet, kartu) belum didukung —
  `payment_type` di-hardcode `"qris"` di client.
- **Tidak ada pengiriman tautan bayar lewat WhatsApp.** QR hanya
  tampil di halaman order; agent yang menunjukkannya ke pelanggan
  (atau mengirim gambarnya manual). Kirim QR otomatis lewat chat
  masuk Tahap 6 (template & broadcast).
- **Webhook butuh URL publik.** Midtrans tidak bisa memanggil
  `http://localhost:5000`. Untuk uji lokal, pakai ngrok/Cloudflare
  Tunnel ke API, atau uji settlement lewat test integration (client
  Midtrans palsu) — lihat bagian Uji di bawah.

## Konfigurasi Midtrans sandbox (langkah manual Muhammad)

Semua secret hanya placeholder `CHANGE_ME` di repo — tidak ada
Server Key / Client Key asli yang ter-commit.

1. **Buat akun sandbox Midtrans** di https://dashboard.midtrans.com
   (pilih mode Sandbox; akun sandbox gratis dan terpisah dari produksi).
2. **Ambil kunci**: di dashboard sandbox, buka Settings → Access Keys,
   salin **Server Key** dan **Client Key** (sandbox).
3. **Isi `.env`** (salin dari `.env.example` bila belum ada):
   ```
   MIDTRANS_SERVER_KEY=SB-Mid-server-xxxx
   MIDTRANS_CLIENT_KEY=SB-Mid-client-xxxx
   MIDTRANS_IS_PRODUCTION=false
   ```
   Jangan isi kunci produksi selama `MIDTRANS_IS_PRODUCTION=false`.
4. **Daftarkan webhook**: di dashboard sandbox, buka Settings →
   Configuration, isi **Payment Notification URL** dengan URL publik
   API SapaBisnis + `/api/webhooks/midtrans`, mis.
   `https://api-contoh.ngrok-free.app/api/webhooks/midtrans`.
   Tanpa langkah ini Midtrans tidak akan memberi tahu saat pelanggan
   membayar — order tetap `Created` walau uang sudah masuk.
5. **Jalankan API** (`dotnet run` atau `docker compose up --build`)
   dan pastikan `.env` terbaca (docker compose sudah meneruskan
   `Midtrans__ServerKey` dkk. ke container API).
6. **Uji bayar**: buat order di `http://localhost:3000/orders`, tekan
   **Bayar QRIS**, scan QR dengan aplikasi apa pun yang mendukung
   QRIS (atau pakai simulator di dashboard sandbox: buka detail
   transaksi → simulasikan pembayaran → pilih **settlement**).
   Setelah settlement, order harus berubah jadi Paid (refresh halaman
   atau tunggu polling 15 detik) dan kartu deal pindah ke kolom Lunas.
7. **Produksi (nanti, setelah v1 stabil)**: ajukan aktivasi produksi
   di dashboard Midtrans (verifikasi bisnis), ganti kunci dengan kunci
   produksi, dan ubah `MIDTRANS_IS_PRODUCTION=true`. Jangan pernah
   memakai kunci produksi di sandbox atau sebaliknya.

## Migrasi

Tabel baru Tahap 5 (`Payments`) belum dibuat migrasinya karena
`dotnet ef` tidak tersedia di lingkungan ini. Bila migrasi
`InitialCreate` belum dibuat, jalankan
`dotnet ef migrations add InitialCreate` seperti biasa — tabel baru
ikut di dalamnya. Bila sudah dibuat, tambahkan migrasi baru:

```bash
dotnet ef migrations add Tahap5Payments --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef database update --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
```

## Uji manual di laptop

1. `dotnet build`, `dotnet test`, buat migrasi di atas, lalu
   `docker compose up --build`.
2. Isi `MIDTRANS_SERVER_KEY` sandbox di `.env` (lihat langkah di atas)
   dan restart container API.
3. Buka `http://localhost:3000/orders`: buat order, tekan **Bayar QRIS**
   — gambar QR harus muncul. Tekan lagi — pembayaran yang sama yang
   kembali (tidak ada charge kedua).
4. Simulasikan settlement dari dashboard sandbox (atau bayar QR
   sungguhan dengan nominal kecil). Refresh halaman order — status
   harus **Paid**. Buka `http://localhost:3000/pipeline` — kartu deal
   (bila order dibuat dari kanban) harus ada di kolom **Lunas**.
5. Buat order baru lalu batalkan (bila ada tombol batal di halaman,
   atau lewat API `POST /api/orders/{id}/cancel`), lalu tekan Bayar
   QRIS — harus ditolak.
6. Uji webhook tanpa kunci: kirim notifikasi dengan `signature_key`
   sembarangan ke `/api/webhooks/midtrans` — harus 401 dan order tetap
   `Created`.

## Troubleshooting

- **Bayar QRIS gagal 500 `midtrans_not_configured`** — Server Key
  masih `CHANGE_ME` atau kosong. Isi `MIDTRANS_SERVER_KEY` di `.env`
  dan restart API.
- **Bayar QRIS gagal 502 `midtrans_unreachable` / `midtrans_charge_failed`**
  — API tidak bisa menghubungi Midtrans (cek internet/DNS) atau
  Midtrans menolak charge (cek Server Key sandbox vs produksi, dan
  nominal `gross_amount` harus bilangan bulat rupiah — total order
  dibulatkan ke bawah ke rupiah penuh).
- **Order tidak berubah jadi Paid setelah bayar** — hampir pasti
  webhook belum terdaftar/terjangkau: cek Notification URL di
  dashboard Midtrans, pastikan URL publik mengarah ke API yang sedang
  jalan, dan cek log API (baris "Webhook Midtrans ... tidak dikenal"
  berarti `order_id` tidak cocok — kemungkinan charge dibuat di
  environment lain).
- **Webhook 401** — `signature_key` tidak cocok: Server Key di API
  tidak sama dengan yang dipakai dashboard Midtrans untuk
  menandatangani notifikasi. Pastikan keduanya dari environment yang
  sama (sandbox dengan sandbox).
- **QR tidak tampil di halaman** — `qrCodeUrl` dari Midtrans kosong
  atau gagal dimuat. Cek respons `POST /api/payments/orders/{id}/qris`
  langsung (apakah `qrCodeUrl` ada); bila kosong, cek log API —
  kemungkinan respons Midtrans tidak berisi action
  `generate-qr-code`.
- **Kartu deal tidak pindah ke Lunas** — cek nama tahap di papan
  kanban: harus persis "Lunas" (tidak case-sensitive, tapi harus
  kata itu). Bila label diubah, ganti kembali atau pindahkan manual.
