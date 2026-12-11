# SapaBisnis v2 — edisi TypeScript (NestJS)

Edisi TypeScript dari [SapaBisnis](../../README.md): self-hosted WhatsApp
CRM + AI agent untuk UMKM Indonesia. Kontrak API, kunci permission, dan
perilaku fitur dibuat sama dengan v1 (edisi .NET di root repo) agar
frontend Next.js yang sama bisa diarahkan ke backend mana pun.

> Status: **Tahap 2 — Inbox Tim.** Sudah ada health check, auth JWT +
> permission, infrastruktur antrean BullMQ, provider WhatsApp Cloud +
> Evolution, webhook pesan masuk lewat antrean `whatsapp-inbound`,
> gateway WebSocket inbox, dan inbox tim (daftar/detail percakapan,
> balas, assign agent, status, label, catatan internal). Pipeline,
> katalog/order/booking, QRIS, template/broadcast/AI, dan dashboard
> menyusul per tahap, mengikuti urutan Tahap 3–7 v1.
> Untuk pemakaian nyata hari ini, pakai v1 (rilis v1.0.0).

## Stack

- NestJS 12 (TypeScript, modular: controller tipis → service → Prisma)
- Prisma 6 + PostgreSQL 17
- BullMQ + Redis 8 (pengganti Hangfire di v1)
- JWT access token + refresh token hash SHA-256 dengan rotasi
- Vitest untuk unit test

## Menjalankan dengan Docker (dari root repo)

```bash
cp .env.example .env   # lalu isi JWT_SECRET dan password
docker compose -f docker-compose.nest.yml up --build
```

API hidup di `http://localhost:5001`, cek `GET /api/health`.
Migrasi dan seed (permission, role Admin + User/Agent, akun admin dari
`SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD`) berjalan otomatis saat
container start. Tambahkan `--profile web` untuk ikut menjalankan
frontend di `http://localhost:3001` (catatan: `NEXT_PUBLIC_API_URL`
di Next.js tertanam saat build, jadi sesuaikan sebelum build web).

## Menjalankan lokal tanpa Docker

Butuh Node.js ≥ 22, PostgreSQL, dan Redis yang hidup.

```bash
cd apps/api-nest
cp .env.example .env   # isi DATABASE_URL, REDIS_URL, JWT_SECRET
npm install
npx prisma generate
npx prisma migrate deploy
npm run prisma:seed
npm run start:dev
```

## Endpoint Tahap 0–5

| Method | Path | Keterangan |
|---|---|---|
| GET | `/api/health` | Status layanan |
| POST | `/api/auth/login` | Login email + password → access + refresh token |
| POST | `/api/auth/refresh` | Rotasi refresh token → pasangan token baru |
| GET | `/api/webhooks/whatsapp` | Verifikasi webhook Meta (`hub.challenge`) |
| POST | `/api/webhooks/whatsapp/cloud` | Pesan masuk Meta Cloud API (signature `X-Hub-Signature-256`) |
| POST | `/api/webhooks/whatsapp/evolution` | Pesan masuk Evolution API (`messages.upsert`) |
| GET | `/api/inbox` | Daftar percakapan (JWT + `inbox.read`) |
| GET | `/api/inbox/:id` | Detail + riwayat pesan + label + catatan |
| POST | `/api/inbox/:id/reply` | Balas lewat provider aktif (`inbox.reply`) |
| POST | `/api/inbox/:id/assign` | Assign agent, `agentId: null` = lepas (`inbox.assign`) |
| POST | `/api/inbox/:id/status` | Ubah status Open/Pending/Resolved (`inbox.manage`) |
| POST | `/api/inbox/:id/labels` | Tambah label percakapan (`inbox.manage`) |
| POST | `/api/inbox/:id/notes` | Catatan internal agent (`inbox.manage`) |
| GET/POST | `/api/contacts` | Daftar/buat kontak (`contacts.read`/`contacts.manage`) |
| GET/PUT/DELETE | `/api/contacts/:id` | Detail + riwayat chat, ubah, hapus kontak |
| GET | `/api/pipeline/board` | Papan kanban deal (`pipeline.read`) |
| POST/PUT/DELETE | `/api/pipeline/stages[/:id]` | Tahap pipeline (`pipeline.manage`) |
| POST | `/api/pipeline/stages/reorder` | Susun ulang kolom kanban |
| POST/PUT/DELETE | `/api/pipeline/deals[/:id]` | Kartu deal (`pipeline.manage`) |
| POST | `/api/pipeline/deals/:id/move` | Pindah kartu + catat riwayat |
| GET/POST | `/api/catalog` | Daftar/buat item katalog (`catalog.read`/`catalog.manage`) |
| GET/PUT/DELETE | `/api/catalog/:id` | Detail, ubah, hapus item |
| GET/POST | `/api/orders` | Daftar/buat order, total dari server (`orders.read`/`orders.manage`) |
| GET | `/api/orders/:id` | Detail order + item |
| POST | `/api/orders/:id/cancel` | Batalkan order Created |
| GET/POST | `/api/bookings` | Daftar/buat booking anti double booking (`bookings.read`/`bookings.manage`) |
| GET | `/api/bookings/:id` | Detail booking |
| POST | `/api/bookings/:id/cancel` | Batalkan booking Booked |
| POST | `/api/payments/orders/:orderId/qris` | Buat charge QRIS (`payments.manage`) |
| GET | `/api/payments/orders/:orderId` | Riwayat pembayaran order (`payments.read`) |
| GET | `/api/payments/:id` | Detail pembayaran |
| POST | `/api/webhooks/midtrans` | Webhook Midtrans, verifikasi signature SHA512 (tanpa JWT) |

Pesan masuk diantrekan ke BullMQ `whatsapp-inbound`, disimpan worker
(Contact + Conversation + Message, dedupe `external_id`), lalu disiarkan
sebagai event WebSocket `MessageReceived` di namespace `/hubs/inbox`
(wajib JWT). Panduan lengkap: [docs/PANDUAN_WHATSAPP_V2.md](../../docs/PANDUAN_WHATSAPP_V2.md).
Inbox tim Tahap 2 menyiarkan `MessageSent`, `ConversationAssigned`,
`ConversationStatusChanged`, `ConversationLabelAdded`, dan
`ConversationNoteAdded` di namespace yang sama; panduan:
[docs/PANDUAN_INBOX_V2.md](../../docs/PANDUAN_INBOX_V2.md).
Kontak & pipeline Tahap 3 menyiarkan `ContactChanged`, `DealCreated`,
`DealUpdated`, `DealMoved`, dan `PipelineStageChanged`; panduan:
[docs/PANDUAN_KONTAK_PIPELINE_V2.md](../../docs/PANDUAN_KONTAK_PIPELINE_V2.md).
Katalog/order/booking Tahap 4 menyiarkan `CatalogItemChanged`,
`OrderCreated`, `OrderUpdated`, `BookingCreated`, dan
`BookingUpdated`; panduan:
[docs/PANDUAN_KATALOG_ORDER_BOOKING_V2.md](../../docs/PANDUAN_KATALOG_ORDER_BOOKING_V2.md).
Pembayaran QRIS Tahap 5 menyiarkan `PaymentCreated`, `PaymentUpdated`,
dan `OrderUpdated` setelah settlement; panduan:
[docs/PANDUAN_PEMBAYARAN_QRIS_V2.md](../../docs/PANDUAN_PEMBAYARAN_QRIS_V2.md).

Endpoint berikutnya memakai `JwtAuthGuard` + `@Permissions('inbox.reply')`
dan seterusnya, dengan 31 kunci permission yang sama persis dengan v1
(lihat `src/common/permissions.ts`).

## Test

```bash
npm run build
npm test
```

## Struktur

```text
src/
  common/        config, Prisma, daftar permission
  modules/
    health/      GET /api/health
    auth/        login, refresh, guard JWT + permission
    queue/       infrastruktur BullMQ (queue sistem + worker contoh)
    whatsapp/    provider Cloud/Evolution, webhook, antrean inbound,
                 gateway inbox (Tahap 1)
    inbox/       inbox tim: balas, assign, status, label, catatan (Tahap 2)
    contacts/    kontak: CRUD, label, riwayat chat (Tahap 3)
    pipeline/    kanban deal: tahap, kartu, riwayat pindah (Tahap 3)
    catalog/     katalog: item tersedia/habis (Tahap 4)
    orders/      order: total dari server (Tahap 4)
    bookings/    booking: anti double booking (Tahap 4)
    payments/    QRIS Midtrans: charge + webhook (Tahap 5)
prisma/
  schema.prisma  User, Role, Permission, RefreshToken (Tahap 0),
                 Contact, Conversation, Message (Tahap 1),
                 ConversationLabel, ConversationNote (Tahap 2),
                 ContactLabel, PipelineStage, Deal, DealStageHistory (Tahap 3),
                 CatalogItem, Order, OrderItem, Booking (Tahap 4),
                 Payment (Tahap 5)
  migrations/    20261211000000_init, 20261211140000_tahap1_whatsapp,
                 20261211220000_tahap2_inbox,
                 20261211233000_tahap3_kontak_pipeline,
                 20261212010000_tahap4_katalog_order_booking,
                 20261212020000_tahap5_pembayaran_qris
  seed.ts        permission + role + akun admin (idempotent)
```

## Catatan

- Migrasi dibuat dari skema tanpa database hidup
  (`prisma migrate diff` skema lama ke baru); jalankan
  `prisma migrate deploy` di mesinmu untuk menerapkannya.
- Restruktur repo (v1 pindah ke `apps/api-dotnet/`) direncanakan
  setelah v2 selesai; selama pengembangan v2, v1 tetap di root.
