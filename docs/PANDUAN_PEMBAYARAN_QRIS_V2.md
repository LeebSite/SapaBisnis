# Panduan Pembayaran QRIS v2 — SapaBisnis edisi NestJS (Tahap 5)

Pembayaran QRIS Tahap 5 edisi TypeScript di `apps/api-nest/`: agent
membuat charge QRIS dari order, pelanggan scan kode QR dan bayar,
webhook Midtrans mengubah order menjadi lunas otomatis dan memindah
kartu deal ke tahap "Lunas". Endpoint, permission, dan event sama
persis dengan v1 (lihat `docs/PANDUAN_PEMBAYARAN_QRIS.md`).

## Endpoint

### Pembayaran — `/api/payments` (JWT + permission `payments.*`)

| Method & path | Isi |
|---|---|
| `POST /api/payments/orders/:orderId/qris` | Buat charge QRIS. Mengembalikan `midtransOrderId`, `status` pending, `grossAmount`, `qrCodeUrl`. Order lunas/dibatalkan 409, Midtrans gagal 502, pending yang ada dikembalikan lagi (tidak charge ganda) |
| `GET /api/payments/orders/:orderId` | Riwayat pembayaran satu order, terbaru dulu |
| `GET /api/payments/:id` | Detail satu pembayaran |

### Webhook — `/api/webhooks/midtrans` (tanpa JWT)

`POST` notifikasi Midtrans. `signature_key` diverifikasi SHA512
(`order_id + status_code + gross_amount + ServerKey`): salah = 401
dan tidak mengubah data, field wajib hilang = 400, order tidak
dikenal = 200 + `error` supaya Midtrans berhenti retry.
`settlement`/`capture` mengubah order dan booking terikat menjadi
Paid dan memindah kartu deal ke tahap bernama persis "Lunas" dengan
riwayat (label diganti owner = kartu tidak dipindah, order tetap
lunas). Notifikasi berulang idempotent.

## Event WebSocket (namespace `/hubs/inbox`)

- `PaymentCreated` — charge QRIS baru dibuat
- `PaymentUpdated` — status pembayaran berubah lewat webhook
- `OrderUpdated` — order berubah jadi Paid setelah settlement

## Konfigurasi Midtrans sandbox

Secret hanya placeholder `CHANGE_ME` di repo.

1. Buat akun sandbox di https://dashboard.midtrans.com, ambil
   **Server Key** dan **Client Key** di Settings → Access Keys.
2. Isi `.env`: `MIDTRANS_SERVER_KEY`, `MIDTRANS_CLIENT_KEY`,
   `MIDTRANS_IS_PRODUCTION=false` (docker-compose.nest.yml sudah
   meneruskannya ke container API).
3. Daftarkan **Payment Notification URL** di Settings →
   Configuration ke URL publik API + `/api/webhooks/midtrans`
   (butuh URL publik, mis. ngrok; tanpa ini order tidak akan lunas
   otomatis walau uang masuk).
4. Uji: buat order, `POST /api/payments/orders/:id/qris`, scan QR
   atau simulasikan settlement di dashboard sandbox, order harus
   berubah Paid dan kartu deal pindah ke Lunas.

## Batasan dan verifikasi

Hanya QRIS; tautan bayar belum dikirim otomatis lewat WhatsApp.
Migrasi `20261212020000_tahap5_pembayaran_qris` dibuat dari
`prisma migrate diff` tanpa database hidup. Build dan unit test
Vitest (client Midtrans palsu) hijau di lingkungan pengembangan;
Midtrans sandbox nyata, Docker, dan PostgreSQL nyata belum
terverifikasi di lingkungan itu — uji di laptop masing-masing.
