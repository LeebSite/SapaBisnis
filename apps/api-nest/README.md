# SapaBisnis v2 — edisi TypeScript (NestJS)

Edisi TypeScript dari [SapaBisnis](../../README.md): self-hosted WhatsApp
CRM + AI agent untuk UMKM Indonesia. Kontrak API, kunci permission, dan
perilaku fitur dibuat sama dengan v1 (edisi .NET di root repo) agar
frontend Next.js yang sama bisa diarahkan ke backend mana pun.

> Status: **Tahap 0 — fondasi.** Baru ada health check, auth JWT +
> permission, dan infrastruktur antrean BullMQ. Fitur WhatsApp, inbox,
> pipeline, katalog/order/booking, QRIS, template/broadcast/AI, dan
> dashboard menyusul per tahap, mengikuti urutan Tahap 1–7 v1.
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

## Endpoint Tahap 0

| Method | Path | Keterangan |
|---|---|---|
| GET | `/api/health` | Status layanan |
| POST | `/api/auth/login` | Login email + password → access + refresh token |
| POST | `/api/auth/refresh` | Rotasi refresh token → pasangan token baru |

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
prisma/
  schema.prisma  User, Role, Permission, RefreshToken (Tahap 0)
  migrations/    migrasi awal 20261211000000_init
  seed.ts        permission + role + akun admin (idempotent)
```

## Catatan

- Migrasi awal dibuat dari skema tanpa database hidup
  (`prisma migrate diff`); jalankan `prisma migrate deploy` di mesinmu
  untuk menerapkannya.
- Restruktur repo (v1 pindah ke `apps/api-dotnet/`) direncanakan
  setelah v2 selesai; selama pengembangan v2, v1 tetap di root.
