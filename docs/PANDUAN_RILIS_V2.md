# Panduan Rilis Edisi NestJS (v2) — SapaBisnis

Edisi TypeScript (NestJS) di `apps/api-nest/` sudah lengkap Tahap 0–7
dan versinya dinaikkan ke **1.0.0**. Panduan ini berisi langkah uji
dan rilis yang harus dijalankan pemilik repo di mesinnya sendiri,
karena verifikasi Docker/PostgreSQL/Redis nyata belum pernah jalan di
lingkungan pengembangan.

## 1. Uji dengan Docker Compose (dari root repo)

```bash
cp .env.example .env
# isi JWT_SECRET, POSTGRES_PASSWORD, SEED_ADMIN_PASSWORD di .env
docker compose -f docker-compose.nest.yml up --build
```

API hidup di `http://localhost:5001`, cek `GET /api/health`.
Migrasi Prisma (`prisma migrate deploy`) dan seed (31 permission,
role Admin + User/Agent, tahap pipeline Lead–Order–Lunas–Terkirim,
3 FAQ contoh, akun admin dari `SEED_ADMIN_EMAIL` /
`SEED_ADMIN_PASSWORD`) berjalan saat container start.

Uji alur demo penuh lewat API (login dulu, pakai access token):

1. Login `POST /api/auth/login`, refresh `POST /api/auth/refresh`.
2. WhatsApp masuk lewat webhook (lihat `docs/PANDUAN_WHATSAPP_V2.md`),
   pesan muncul di `GET /api/inbox`, balas, assign, label, catatan.
3. Kontak + pipeline: buat kontak, kartu deal, pindah tahap, kanban.
4. Katalog/order/booking: item habis ditolak 409, total dari server,
   booking bentrok ditolak 409 (exclusion constraint database).
5. QRIS: charge order, webhook Midtrans settlement, order Paid dan
   deal pindah "Lunas" (lihat `docs/PANDUAN_PEMBAYARAN_QRIS_V2.md`).
6. Template/broadcast/AI: buat template, broadcast ke kontak opt-in,
   AI membalas FAQ/katalog/slot, handoff mematikan mode AI (lihat
   `docs/PANDUAN_TEMPLATE_BROADCAST_AI_V2.md`). Ganti 3 FAQ contoh
   dengan info usaha sendiri sebelum AI melayani pelanggan.
7. Dashboard: `GET /api/dashboard/summary` angka hari ini WIB.

## 2. Konfigurasi layanan luar

- **WhatsApp**: `WHATSAPP_PROVIDER=cloud` + token, phone number id,
  verify token, dan `WHATSAPP_CLOUD_APP_SECRET` (jangan kosong di
  produksi), atau `evolution` + URL/API key/instance. Webhook ke
  `https://<domain>/api/webhooks/whatsapp`.
- **Midtrans**: `MIDTRANS_SERVER_KEY` / `MIDTRANS_CLIENT_KEY` dari
  dashboard sandbox, daftarkan Payment Notification URL publik ke
  `https://<domain>/api/webhooks/midtrans`, uji settlement simulator.
- **AI**: bawaan `AI_PROVIDER=rule` tanpa kunci. `AI_PROVIDER=openai`
  butuh `AI_API_KEY` asli (startup gagal cepat bila kosong/CHANGE_ME).
  `AI_ENABLED=false` adalah saklar darurat semua percakapan.

## 3. Langkah manual lewat web GitHub (pemilik repo)

Konektor yang dipakai pengembangan tidak bisa membuat tag/release,
workflow, atau topics — lakukan manual:

1. **Tag + Release edisi NestJS** di
   https://github.com/LeebSite/SapaBisnis/releases/new — nama tag
   belum diputuskan pemilik: usul `nest-v1.0.0` atau `v2.0.0`,
   target branch `main`, judul "SapaBisnis edisi NestJS 1.0.0",
   catatan rilis salin dari CHANGELOG bagian rilis v2. Jangan
   menimpa tag `v1.0.0` edisi .NET yang sudah terbit.
2. **Topics & deskripsi repo** di Settings → About, mis. `whatsapp`,
   `crm`, `umkm`, `indonesia`, `aspnet-core`, `nestjs`, `nextjs`,
   `self-hosted`, `ai-agent`.
3. **CI workflow** `.github/workflows/ci.yml` lewat Add file →
   Create new file (izin Workflows tidak dimiliki instalasi GitHub
   App pengembangan).

## 4. Backlog setelah rilis edisi NestJS

- Frontend khusus v2 (halaman template/broadcast/dashboard dan
  saklar AI di inbox; frontend Next.js yang ada menargetkan v1).
- Template resmi Meta di luar jendela 24 jam (pengiriman sekarang
  memakai isi template sebagai teks biasa).
- Tautan bayar QRIS otomatis lewat WhatsApp.
- Unduh media pesan masuk (sekarang placeholder `[Pesan image]`).
- Restruktur simetris repo: v1 pindah ke `apps/api-dotnet/` lewat
  `git mv` dari laptop pemilik, satu commit bersih.
