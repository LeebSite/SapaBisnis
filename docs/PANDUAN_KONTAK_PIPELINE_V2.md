# Panduan Kontak & Pipeline v2 — SapaBisnis edisi NestJS (Tahap 3)

Kontak dan pipeline kanban Tahap 3 edisi TypeScript di
`apps/api-nest/`: daftar kontak per nomor WhatsApp, riwayat chat per
kontak, dan papan kanban (tahap bisa diganti labelnya, kartu deal
bisa pindah tahap dan tercatat riwayatnya). Endpoint, permission, dan
event sama persis dengan v1 (lihat `docs/PANDUAN_KONTAK_PIPELINE.md`);
halaman web `/contacts` dan `/pipeline` yang sama bisa diarahkan ke
API v2.

## Endpoint

Semua endpoint butuh JWT + permission `contacts.*` atau `pipeline.*`
(role User/Agent mendapat keempatnya dari seed).

### Kontak — `/api/contacts`

| Method & path | Isi |
|---|---|
| `GET /api/contacts?search=&label=&optInBroadcast=&page=&pageSize=` | Daftar kontak, terbaru dulu. `search` cari nama/nomor, `label` cocok persis tanpa huruf besar-kecil |
| `GET /api/contacts/:id` | Detail + riwayat chat per kontak + kartu deal-nya |
| `POST /api/contacts` | Buat kontak: `phoneNumber`, `name`, `source`, `optInBroadcast`, `labels`. Nomor dinormalisasi seperti pesan masuk Tahap 1; duplikat 409 |
| `PUT /api/contacts/:id` | Ubah kontak. `labels` null = label tidak diubah, selain itu replace-all |
| `DELETE /api/contacts/:id` | Hapus kontak beserta percakapan, label, dan deal-nya (hard delete; beda dengan soft delete v1) |

### Pipeline — `/api/pipeline`

| Method & path | Isi |
|---|---|
| `GET /api/pipeline/board` | Papan kanban lengkap: kolom per tahap + kartu deal di dalamnya |
| `GET /api/pipeline/deals/:id` | Detail kartu deal + riwayat pindah tahapnya, terbaru dulu |
| `POST /api/pipeline/stages` | Buat tahap: `name`, `sortOrder` (null = paling akhir) |
| `PUT /api/pipeline/stages/:id` | Ubah nama tahap |
| `DELETE /api/pipeline/stages/:id` | Hapus tahap. Ditolak 409 bila masih berisi kartu |
| `POST /api/pipeline/stages/reorder` | Susun ulang kolom: `stageIds` harus berisi tepat semua tahap (400 bila tidak) |
| `POST /api/pipeline/deals` | Buat kartu: `contactId`, `pipelineStageId`, `title`, `value`, `notes`. Posisi = terbesar + 1 |
| `PUT /api/pipeline/deals/:id` | Ubah judul, nilai, atau catatan kartu |
| `DELETE /api/pipeline/deals/:id` | Hapus kartu deal |
| `POST /api/pipeline/deals/:id/move` | Pindah kartu: `toPipelineStageId`, `position` (null = paling bawah). Satu transaksi + satu baris `DealStageHistory` |

## Event WebSocket (namespace `/hubs/inbox`)

- `ContactChanged` — kontak dibuat/diubah/dihapus
- `DealCreated`, `DealUpdated`, `DealMoved` — kartu deal dibuat/diubah/dipindah
- `PipelineStageChanged` — tahap dibuat/diubah/dihapus/disusun ulang

## Tahap default dan migrasi

Seed tahap default **Lead – Order – Lunas – Terkirim** hanya bila
belum ada tahap, sama seperti v1. Tabel Tahap 3
(`contact_labels`, `pipeline_stages`, `deals`, `deal_stage_history`)
ada di migrasi `20261211233000_tahap3_kontak_pipeline`, dibuat dari
`prisma migrate diff` tanpa database hidup; terapkan dengan
`npx prisma migrate deploy` lalu `npm run prisma:seed`.

## Verifikasi

Build dan unit test Vitest (Prisma palsu in-memory) hijau di
lingkungan pengembangan. Docker/PostgreSQL nyata belum terverifikasi
di lingkungan itu — uji `docker compose -f docker-compose.nest.yml
up --build`, migrasi, seed, lalu buat kontak, buat kartu, dan pindah
kartu di laptop masing-masing.
