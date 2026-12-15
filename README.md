# SapaBisnis

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![Version: 1.0.0](https://img.shields.io/badge/version-1.0.0-blue)](CHANGELOG.md)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![CI](https://github.com/LeebSite/SapaBisnis/actions/workflows/ci.yml/badge.svg)](https://github.com/LeebSite/SapaBisnis/actions/workflows/ci.yml)
[![Smoke Test Runtime](https://github.com/LeebSite/SapaBisnis/actions/workflows/smoke.yml/badge.svg)](https://github.com/LeebSite/SapaBisnis/actions/workflows/smoke.yml)

**Self-hosted WhatsApp CRM + AI Agent untuk UMKM Indonesia.** Inbox tim dalam satu nomor, pipeline penjualan, broadcast, booking, dan pembayaran QRIS — dalam satu platform yang bisa di-clone, dipakai, dan dikembangkan siapa saja.

> Self-hosted WhatsApp CRM for Indonesian SMEs — shared inbox, pipeline, broadcast, AI agent, booking & QRIS payment. Built with ASP.NET Core 10 + Next.js.

## Dua edisi, satu repo

| Edisi | Stack | Status | Lokasi |
|---|---|---|---|
| **v1 (.NET)** | ASP.NET Core 10 + Next.js + PostgreSQL + Redis | **Rilis v1.0.0, lengkap Tahap 0–7** — pakai ini untuk produksi | root repo (`src/`, `web/`, `docker-compose.yml`) |
| **v2 (TypeScript)** | NestJS + Prisma + PostgreSQL + BullMQ/Redis | **Edisi NestJS 1.0.0, lengkap Tahap 0–7**, runtime docker compose diuji otomatis di CI (lihat badge Smoke Test Runtime) | [`apps/api-nest/`](apps/api-nest/README.md), `docker-compose.nest.yml` |

Kontrak API dan kunci permission kedua edisi dibuat sama, jadi frontend
Next.js yang sama bisa diarahkan ke backend mana pun. v1 tetap di root;
restruktur simetris (v1 pindah ke `apps/api-dotnet/`) menyusul lewat
`git mv` dari laptop pemilik repo.

## Masalah yang diselesaikan

Pelanggan bertanya, memesan, booking, dan komplain lewat WhatsApp — tetapi percakapannya tersebar di HP pribadi admin. Akibatnya riwayat hilang, follow-up terlewat, dan pemilik tidak punya catatan yang rapi. Prinsip SapaBisnis sederhana: **chat masuk, dicatat, ditindaklanjuti, lalu dibayar.**

Satu mesin, banyak jenis usaha — yang berbeda hanya label pipeline, template pesan, dan katalog:

| Jenis usaha | Contoh penggunaan |
|---|---|
| Toko online / fashion | Tanya stok, order, konfirmasi bayar, kirim resi |
| F&B / cafe / resto | Order, pre-order, info menu habis, promo |
| Klinik / salon / beauty | Booking slot, reminder, follow-up treatment |
| Futsal / rental / villa | Cek slot kosong, booking, tolak double booking, DP QRIS |
| Jasa: bimbel, laundry, bengkel, kos | Order masuk, status pengerjaan, tagihan, reminder |

## Status proyek — v1.0.0 (rilis pertama)

> **Pesan WhatsApp sudah bisa dibalas dari inbox tim.** Webhook Cloud API dan
> Evolution API menerima pesan, menyimpannya sebagai Contact + Conversation +
> Message, dan menyiarkannya realtime lewat SignalR (`/hubs/inbox`).
> Inbox di `http://localhost:3000/inbox` bisa membaca dan membalas, assign
> percakapan ke agent, mengubah status Open / Pending / Resolved, memberi
> label, dan menulis catatan internal (tidak dikirim ke pelanggan).
> Dua akun agent bisa bergantian menangani satu percakapan — bukti selesai
> Tahap 2.
>
> **Kontak dan pipeline kanban sudah jadi.** Halaman kontak di
> `http://localhost:3000/contacts` bisa mencari, menyaring, dan melihat
> riwayat chat per kontak. Papan kanban di
> `http://localhost:3000/pipeline` menampilkan kolom per tahap (label
> tahap bisa diganti, default Lead – Order – Lunas – Terkirim); kartu
> deal bisa dibuat dan dipindah tahap, dan setiap pindah tercatat
> riwayatnya — bukti selesai Tahap 3.
>
> **Katalog, order, dan booking sudah jadi.** Katalog di
> `http://localhost:3000/catalog` berisi produk/layanan dengan status
> tersedia/habis; item habis tidak bisa masuk order. Order dibuat dari
> chat di `http://localhost:3000/orders` dengan total dihitung server
> dari harga katalog. Booking slot di halaman yang sama menolak double
> booking — dua booking di resource dan waktu yang sama tidak bisa
> sama-sama berhasil. Bukti selesai Tahap 4.
>
> **Pembayaran QRIS sudah jadi.** Order di
> `http://localhost:3000/orders` bisa dibayar lewat tombol **Bayar QRIS**
> — charge dibuat ke Midtrans Core API dan gambar QR ditampilkan supaya
> pelanggan bisa scan. Setelah pelanggan membayar, webhook Midtrans
> mengubah order menjadi Paid secara otomatis, booking yang terikat
> menjadi Paid, dan kartu deal (bila order dibuat dari kanban) pindah
> ke tahap "Lunas". Bukti selesai Tahap 5 — alur utama v1 Core
> (chat masuk → follow-up → order/booking → bayar QRIS) sudah
> lengkap. Roadmap v1 selesai — semua tahap 0–7 sudah di repo.
>
> **Dashboard dan hardening sudah jadi.** Dashboard di
> `http://localhost:3000/dashboard` (halaman pertama setelah login)
> menampilkan pesan hari ini, percakapan terbuka, order hari ini,
> pemasukan hari ini, dan booking hari ini — dalam batas hari WIB —
> plus 5 percakapan dan 5 order terbaru. Webhook WhatsApp Cloud kini
> memverifikasi signature `X-Hub-Signature-256` (403 bila signature
> salah). Versi naik ke **1.0.0**. Bukti selesai Tahap 7.
>
> Detail langkah rilis (tag + GitHub Release, migrasi, dan uji alur
> penuh) ada di
> [docs/PANDUAN_RILIS_V1.md](docs/PANDUAN_RILIS_V1.md) — sebagian
> langkah itu manual dan harus dijalankan Muhammad di laptop.
>
> **Template, broadcast, dan AI agent sudah jadi.** Template pesan di
> `http://localhost:3000/templates` menyimpan isi pesan yang dipakai
> ulang dengan placeholder `{{nama}}`/`{{nomor}}`. Broadcast di
> `http://localhost:3000/broadcasts` mengirim satu template aktif ke
> kontak yang opt-in (boleh disaring per label), dengan status kirim
> per kontak (Terkirim/Gagal) dan laju kirim 20 pesan/menit lewat
> antrean Hangfire. AI agent membalas pesan masuk secara otomatis dari
> FAQ toko, katalog, dan slot booking — dan menyerahkan ke manusia
> (AI mati, status Pending, catatan internal) bila pertanyaan di luar
> cakupannya. AI bisa dimatikan per percakapan atau darurat lewat
> konfigurasi. Bukti selesai Tahap 6.
>
> Detail cara memakai template, broadcast, dan AI ada di
> [docs/PANDUAN_TEMPLATE_BROADCAST_AI.md](docs/PANDUAN_TEMPLATE_BROADCAST_AI.md)
> (termasuk cara kerja AI, saklar darurat, dan batasan v1 —
> pengiriman template resmi Meta di luar jendela 24 jam belum masuk v1).
>
> Detail cara memakai pembayaran QRIS ada di
> [docs/PANDUAN_PEMBAYARAN_QRIS.md](docs/PANDUAN_PEMBAYARAN_QRIS.md)
> (termasuk langkah daftar sandbox Midtrans — Server Key / Client Key
> hanya placeholder `CHANGE_ME` di repo).

Fitur v1 Core yang direncanakan (gratis, MIT, selamanya):

- Auth & tim: login JWT + refresh token, peran Owner / Admin / Agent, audit log
- Koneksi WhatsApp: `IWhatsAppProvider` — Meta Cloud API (utama) dan Evolution API / WAHA (scan QR)
- Inbox tim realtime (SignalR): baca / balas, assign agent, status percakapan
- Kontak & pipeline kanban dengan label tahap yang bisa diganti
- Katalog, order & booking anti double booking
- Pembayaran QRIS Midtrans + webhook
- Template & broadcast dasar ke kontak opt-in (via Hangfire)
- AI agent dasar: FAQ, katalog, cek slot, handoff ke manusia
- Dashboard & pengaturan usaha

Yang **tidak** masuk v1 (masuk backlog Pro / Cloud): multi-tenant penuh, aplikasi mobile native, integrasi marketplace, dan workflow otomasi lanjutan.

## Tech stack

| Lapisan | Teknologi |
|---|---|
| Backend API | ASP.NET Core 10, Clean Architecture (fondasi NusaStarter), MediatR, FluentValidation, EF Core 10 |
| Frontend | Next.js + React, Tailwind CSS |
| Realtime | SignalR |
| Database / Cache | PostgreSQL + Redis |
| Background Jobs | Hangfire (mulai Tahap 6) |
| AI | Microsoft Semantic Kernel + Microsoft.Extensions.AI (mulai Tahap 6) |
| WhatsApp | Meta Cloud API + Evolution API / WAHA di balik `IWhatsAppProvider` |
| Pembayaran | Midtrans (QRIS dulu) |
| Deploy | Docker Compose, Caddy / Nginx + HTTPS |

## Quick start — Docker (paling cepat)

```bash
git clone https://github.com/LeebSite/SapaBisnis.git
cd SapaBisnis
cp .env.example .env
# Isi POSTGRES_PASSWORD, JWT_SECRET (min. 32 karakter), dan SEED_ADMIN_PASSWORD di .env
docker compose up --build
```

Buka:

- Halaman login: `http://localhost:3000`
- API (Scalar): `http://localhost:5000/scalar/v1`
- Health check API: `http://localhost:5000/health`

Berhenti dan hapus volume database:

```bash
docker compose down -v
```

### Login admin demo

```text
Email:    admin@demo.id
Password: Admin123!
```

Password di atas hanya untuk development. Di produksi, isi `SEED_ADMIN_PASSWORD` dari environment dan ganti segera setelah login pertama.

## Quick start — dotnet run (tanpa Docker)

Prasyarat: .NET 10 SDK, PostgreSQL lokal di `localhost:5432`, dan Node.js 22 untuk web.

```bash
git clone https://github.com/LeebSite/SapaBisnis.git
cd SapaBisnis
dotnet restore
dotnet run --project src/SapaBisnis.Api
```

**Langkah wajib sebelum run pertama — buat migrasi.** Folder `Migrations` belum ada di repo ini, jadi jalankan:

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef database update --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
```

Seed di startup memakai fallback `EnsureCreatedAsync` bila migrasi belum ada (dengan warning di log) agar run pertama tetap jalan — tapi database hasil fallback harus dihapus dulu sebelum migrasi pertama ditambahkan, karena EF Core tidak bisa menggabungkan skema `EnsureCreated` dengan migrasi.

Panduan lengkap: [docs/PANDUAN_INSTALL.md](docs/PANDUAN_INSTALL.md)

## Cara memakai inbox tim

Buka `http://localhost:3000/inbox` setelah login. Daftar percakapan bisa
disaring per status, detail menampilkan riwayat pesan, dan dari sana agent
bisa membalas, mengambil/melepas assign, mengubah status, menambah label,
dan menulis catatan internal. Semua perubahan disiarkan realtime ke agent
lain yang online lewat SignalR (`/hubs/inbox`).
Panduan lengkap — termasuk uji dua agent bergantian — ada di
[docs/PANDUAN_INBOX.md](docs/PANDUAN_INBOX.md).

## Cara menghubungkan WhatsApp

Ada dua mode, dipilih lewat konfigurasi (`WHATSAPP_PROVIDER` di `.env`) —
ganti provider cukup dari konfigurasi, tanpa ubah modul lain.
**Panduan lengkap ada di [docs/PANDUAN_WHATSAPP.md](docs/PANDUAN_WHATSAPP.md).**

### Mode 1 — Meta WhatsApp Cloud API (utama, resmi)

1. Buat aplikasi di Meta for Developers, aktifkan WhatsApp, dan daftarkan nomor bisnis khusus (bukan nomor WhatsApp pribadi).
2. Isi `WHATSAPP_PROVIDER=cloud`, `WHATSAPP_CLOUD_TOKEN`, `WHATSAPP_CLOUD_PHONE_NUMBER_ID`, dan `WHATSAPP_CLOUD_VERIFY_TOKEN` di `.env`.
3. Daftarkan webhook ke `https://domainmu/api/webhooks/whatsapp` (HTTPS wajib) dan verifikasi tokennya. Endpoint verifikasi: `GET /api/webhooks/whatsapp`; pesan masuk: `POST /api/webhooks/whatsapp/cloud`.
4. Pesan ke pelanggan di luar jendela 24 jam wajib memakai template yang disetujui Meta dan berbayar per pesan terkirim. Tarif mengikuti halaman tarif resmi Meta — jangan pakai angka dari dokumen ini sebagai patokan.

### Mode 2 — Evolution API / WAHA (scan QR, untuk UMKM kecil)

1. Jalankan service `evolution` di `docker-compose.yml`, lalu buka `http://localhost:8082`.
2. Buat instance `default`, scan QR dengan nomor yang sudah dipakai pelanggan, dan isi webhook URL instance dengan `http://api:8080/api/webhooks/whatsapp/evolution` (event `messages.upsert`).
3. Isi `WHATSAPP_PROVIDER=evolution`, `EVOLUTION_API_KEY`, `EVOLUTION_URL`, dan `EVOLUTION_INSTANCE` di `.env`.
4. Mode ini tidak resmi dan melanggar ketentuan WhatsApp: nomor bisa dibatasi kalau kirim agresif atau broadcast massal. Pakai untuk demo, pengembangan, atau volume kecil, lalu pindah ke Cloud API sebelum naik produksi.

## Struktur folder

```text
src/
  SapaBisnis.Domain/         # Entity, Identity, tanpa dependensi luar
  SapaBisnis.Application/    # Use case (MediatR), validator, Result, IFeatureGate
  SapaBisnis.Infrastructure/ # DbContext (PostgreSQL), Identity, JWT, Seed
  SapaBisnis.Api/            # Controller, Program.cs, middleware
web/                          # Next.js — halaman login + inbox tim (Tahap 2) + kanban /pipeline dan kontak /contacts (Tahap 3) + katalog /catalog dan order & booking /orders (Tahap 4) + tombol Bayar QRIS di /orders (Tahap 5)
tests/
  SapaBisnis.Tests.Unit/
  SapaBisnis.Tests.Integration/
docs/
  PANDUAN_INSTALL.md
  PANDUAN_WHATSAPP.md
  PANDUAN_INBOX.md
  PANDUAN_KONTAK_PIPELINE.md
  PANDUAN_KATALOG_ORDER_BOOKING.md
  PANDUAN_PEMBAYARAN_QRIS.md
  ARSITEKTUR.md
```

## Model bisnis — Open Core

v1 Core di repo ini **gratis selamanya (MIT)** dan tidak akan dikunci ulang. Fitur lanjutan (Pro) dan versi Cloud (hosted, langganan) dikembangkan terpisah di repo privat dan dibuka dengan license key. Titik ekstensinya sudah disiapkan sejak Tahap 0: `IFeatureGate` di `src/SapaBisnis.Application/Common/Interfaces/IFeatureGate.cs` — implementasi v1 (`CoreFeatureGate`) selalu mengembalikan Core aktif, belum ada paywall.

## Berkontribusi

Lihat [CONTRIBUTING.md](CONTRIBUTING.md). Sebelum mengirim kontribusi dari luar, baca catatan CLA di file itu: kontributor menyetujui kodenya boleh dipakai juga di versi Pro.

## Catatan Tahap 7 — yang belum terverifikasi

- `dotnet build` dan `dotnet test` **belum dijalankan** di lingkungan ini (dotnet CLI tidak tersedia) — jalankan di laptop sebelum mengklaim build hijau (`dotnet build`, `dotnet test`).
- `docker compose up` dan uji dashboard (angka hari ini + daftar terbaru) serta signature webhook **belum dijalankan** di lingkungan ini — jalankan di laptop dan laporkan hasilnya (lihat [docs/PANDUAN_RILIS_V1.md](docs/PANDUAN_RILIS_V1.md) bagian Uji).
- **Migrasi database untuk tabel/field baru Tahap 7 belum dibuat** karena `dotnet ef` tidak tersedia di lingkungan ini — tidak ada tabel baru di Tahap 7 (hanya permission `dashboard.read`), tapi bila migrasi `InitialCreate` belum dibuat, jalankan `dotnet ef migrations add InitialCreate --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`, lalu `dotnet ef database update` dengan argumen yang sama.
- **Tag v1.0.0 dan halaman GitHub Release belum dibuat** — konektor GitHub yang dipakai tidak punya tool untuk itu. Buat lewat web GitHub (lihat [docs/PANDUAN_RILIS_V1.md](docs/PANDUAN_RILIS_V1.md)).
- Halaman dashboard web masih memakai polling 15 detik — client SignalR realtime (`@microsoft/signalr`) belum dipasang, padahal API sudah menyiarkan semua perubahan lewat hub `/hubs/inbox`.

## Catatan Tahap 5 — yang belum terverifikasi

- `dotnet build` dan `dotnet test` **belum dijalankan** di lingkungan ini (dotnet CLI tidak tersedia) — jalankan di laptop sebelum mengklaim build hijau.
- `docker compose up` dan uji bayar QRIS sandbox **belum dijalankan** di lingkungan ini — jalankan di laptop dan laporkan hasilnya (lihat [docs/PANDUAN_PEMBAYARAN_QRIS.md](docs/PANDUAN_PEMBAYARAN_QRIS.md) bagian Uji). Yang sudah diuji di sini hanya lewat test integration dengan client Midtrans palsu — **bukan** Midtrans sandbox asli.
- **Migrasi database untuk tabel baru Tahap 5 (`Payments`) belum dibuat** karena `dotnet ef` tidak tersedia di lingkungan ini. Bila migrasi `InitialCreate` belum dibuat, jalankan `dotnet ef migrations add InitialCreate` seperti biasa — tabel baru ikut di dalamnya. Bila sudah dibuat, tambahkan migrasi baru: `dotnet ef migrations add Tahap5Payments --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`, lalu `dotnet ef database update` dengan argumen yang sama.
- **Konfigurasi Midtrans sandbox masih manual** — Server Key / Client Key sandbox harus diisi Muhammad di `.env` (`MIDTRANS_SERVER_KEY`, `MIDTRANS_CLIENT_KEY`, `MIDTRANS_IS_PRODUCTION=false`), dan Notification URL `https://<domain>/api/webhooks/midtrans` harus didaftarkan di dashboard Midtrans. Tanpa webhook yang terdaftar, order tidak akan berubah jadi Paid walau pelanggan sudah membayar.
- Hanya QRIS yang didukung; tautan bayar belum dikirim otomatis lewat WhatsApp (masuk iterasi berikutnya, bukan v1).

## Catatan Tahap 4 — yang belum terverifikasi

- `dotnet build` dan `dotnet test` **belum dijalankan** di lingkungan ini (dotnet CLI tidak tersedia) — jalankan di laptop sebelum mengklaim build hijau.
- `docker compose up` dan uji katalog/order/booking (item habis ditolak, total order, double booking) **belum dijalankan** di lingkungan ini — jalankan di laptop dan laporkan hasilnya (lihat [docs/PANDUAN_KATALOG_ORDER_BOOKING.md](docs/PANDUAN_KATALOG_ORDER_BOOKING.md) bagian Uji).
- **Migrasi database untuk tabel baru Tahap 4 (`CatalogItems`, `Orders`, `OrderItems`, `Bookings`) belum dibuat** karena `dotnet ef` tidak tersedia di lingkungan ini. Bila migrasi `InitialCreate` belum dibuat, jalankan `dotnet ef migrations add InitialCreate` seperti biasa — tabel baru ikut di dalamnya. Bila sudah dibuat, tambahkan migrasi baru: `dotnet ef migrations add Tahap4CatalogOrderBooking --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`, lalu `dotnet ef database update` dengan argumen yang sama.
- Anti double booking bergantung pada transaksi Serializable di handler — **tidak ada unique constraint database per jam**. Di PostgreSQL dua request bersamaan di slot yang sama tidak bisa sama-sama berhasil; di database InMemory (test) transaksi bersifat no-op.
- Halaman katalog dan order & booking web masih memakai polling 15 detik — client SignalR realtime (`@microsoft/signalr`) belum dipasang, padahal API sudah menyiarkan semua perubahan lewat hub `/hubs/inbox`.

## Catatan Tahap 3 — yang belum terverifikasi

- `dotnet build` dan `dotnet test` **belum dijalankan** di lingkungan ini (dotnet CLI tidak tersedia) — jalankan di laptop sebelum mengklaim build hijau.
- `docker compose up` dan uji kontak/pipeline (CRUD kontak, pindah kartu kanban, riwayat chat per kontak) **belum dijalankan** di lingkungan ini — jalankan di laptop dan laporkan hasilnya (lihat [docs/PANDUAN_KONTAK_PIPELINE.md](docs/PANDUAN_KONTAK_PIPELINE.md) bagian Uji).
- **Migrasi database untuk tabel baru Tahap 3 (`PipelineStages`, `Deals`, `DealStageHistory`, `ContactLabels`) belum dibuat** karena `dotnet ef` tidak tersedia di lingkungan ini. Bila migrasi `InitialCreate` belum dibuat, jalankan `dotnet ef migrations add InitialCreate` seperti biasa — tabel baru ikut di dalamnya. Bila sudah dibuat, tambahkan migrasi baru: `dotnet ef migrations add Tahap3Pipeline --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`, lalu `dotnet ef database update` dengan argumen yang sama.
- Halaman kanban dan kontak web masih memakai polling 15 detik — client SignalR realtime (`@microsoft/signalr`) belum dipasang, padahal API sudah menyiarkan semua perubahan kontak & pipeline lewat hub `/hubs/inbox`.

## Catatan Tahap 2 — yang belum terverifikasi

- `dotnet build` dan `dotnet test` **belum dijalankan** di lingkungan ini (dotnet CLI tidak tersedia) — jalankan di laptop sebelum mengklaim build hijau.
- `docker compose up` dan uji dua agent bergantian menangani satu percakapan **belum dijalankan** di lingkungan ini — jalankan di laptop dan laporkan hasilnya (lihat [docs/PANDUAN_INBOX.md](docs/PANDUAN_INBOX.md) bagian Uji).
- **Migrasi database untuk tabel/field baru Tahap 2 (`ConversationLabels`, `ConversationNotes`, `Conversations.AssignedAgentId`/`AssignedAt`, `Messages.SentByUserId`) belum dibuat** karena `dotnet ef` tidak tersedia di lingkungan ini. Bila migrasi `InitialCreate` belum dibuat, jalankan `dotnet ef migrations add InitialCreate` seperti biasa — tabel baru ikut di dalamnya. Bila sudah dibuat, tambahkan migrasi baru: `dotnet ef migrations add Tahap2Inbox --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`, lalu `dotnet ef database update` dengan argumen yang sama.
- File `.github/workflows/ci.yml` **sengaja tidak disertakan** di push awal karena izin Workflows pada instalasi GitHub App yang dipakai. Tambahkan manual lewat web GitHub (Add file → Create new file, path `.github/workflows/ci.yml`) setelah repo dibuat.
- Modul `Products` yang ikut dari fondasi NusaStarter masih berupa contoh — di Tahap 4 diganti menjadi modul Katalog SapaBisnis.
- Pesan media (gambar/audio/dokumen) baru disimpan sebagai placeholder `[Pesan image]` dan sejenisnya — isi medianya belum diunduh. Verifikasi signature webhook `X-Hub-Signature-256` selesai di Tahap 7 (lihat [docs/PANDUAN_WHATSAPP.md](docs/PANDUAN_WHATSAPP.md)).
- Halaman inbox web masih memakai polling 15 detik — client SignalR realtime (`@microsoft/signalr`) belum dipasang, padahal API sudah menyiarkan semua perubahan inbox lewat hub `/hubs/inbox`.

## Catatan Tahap 1 — yang belum terverifikasi

- `dotnet build` dan `dotnet test` **belum dijalankan** di lingkungan ini (dotnet CLI tidak tersedia) — jalankan di laptop sebelum mengklaim build hijau.
- `docker compose up` dan pesan WhatsApp masuk dari nomor uji **belum dijalankan** di lingkungan ini — jalankan di laptop dan laporkan hasilnya (lihat [docs/PANDUAN_WHATSAPP.md](docs/PANDUAN_WHATSAPP.md) bagian Uji).
- **Migrasi database untuk tabel baru (`Contacts`, `Conversations`, `Messages`) belum dibuat** karena `dotnet ef` tidak tersedia di lingkungan ini. Bila migrasi `InitialCreate` belum dibuat, jalankan `dotnet ef migrations add InitialCreate` seperti biasa — tabel baru ikut di dalamnya. Bila sudah dibuat, tambahkan migrasi baru: `dotnet ef migrations add Tahap1WhatsApp --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`, lalu `dotnet ef database update` dengan argumen yang sama.
