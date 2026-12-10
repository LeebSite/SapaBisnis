# Panduan Rilis v1.0.0 — SapaBisnis

Rilis pertama SapaBisnis (v1 Core, gratis selamanya, MIT). Kode Tahap 0–7
sudah di branch `main` di GitHub; yang tersisa adalah langkah manual
di bawah — sebagian besar harus dijalankan Muhammad di laptop, karena
lingkungan ini tidak punya dotnet CLI / Docker dan konektor GitHub yang
dipakai tidak bisa membuat tag atau Release.

## 1. Verifikasi build & test di laptop

```bash
cd SapaBisnis
dotnet build
dotnet test
```

Keduanya harus hijau sebelum lanjut. Bila ada test yang gagal, perbaiki
dulu — jangan rilis dengan test merah.

## 2. Migrasi database

Migrasi `InitialCreate` belum ada di repo. Bila belum pernah dibuat:

```bash
dotnet ef migrations add InitialCreate --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
```

Lalu:

```bash
dotnet ef database update --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
```

Bila migrasi `InitialCreate` sudah dibuat sebelumnya, tambahkan migrasi
per tahap (hanya yang belum ada):

```bash
dotnet ef migrations add Tahap1WhatsApp --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef migrations add Tahap2Inbox --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef migrations add Tahap3Pipeline --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef migrations add Tahap4CatalogOrderBooking --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef migrations add Tahap5Payments --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef migrations add Tahap6TemplateBroadcastAi --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef database update --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
```

Catatan: startup memakai fallback `EnsureCreatedAsync` bila migrasi
belum ada, tapi database hasil fallback harus dihapus dulu sebelum
migrasi pertama ditambahkan.

## 3. Konfigurasi (`.env`)

```bash
cp .env.example .env
```

Isi minimal sebelum demo:

| Variabel | Keterangan |
|---|---|
| `JWT_SECRET` | Secret JWT minimal 32 karakter, ganti dari placeholder |
| `WHATSAPP_PROVIDER` | `cloud` (Meta, resmi) atau `evolution` (scan QR) |
| `WHATSAPP_CLOUD_TOKEN`, `WHATSAPP_CLOUD_PHONE_NUMBER_ID` | Dari Meta for Developers (lihat `docs/PANDUAN_WHATSAPP.md`) |
| `WHATSAPP_CLOUD_APP_SECRET` | App Secret aplikasi Meta — verifikasi signature webhook (Tahap 7). Jangan kosong di produksi |
| `WHATSAPP_CLOUD_VERIFY_TOKEN` | Harus sama dengan yang diisi di Meta saat mendaftarkan webhook |
| `MIDTRANS_SERVER_KEY`, `MIDTRANS_CLIENT_KEY` | Sandbox dulu (`MIDTRANS_IS_PRODUCTION=false`) — lihat `docs/PANDUAN_PEMBAYARAN_QRIS.md` |
| `AI_PROVIDER` | `rule` (bawaan, gratis) atau `openai` (butuh `AI_API_KEY`) |
| `AI_BUSINESS_INFO` | Info usahamu supaya jawaban AI benar |
| `BROADCAST_MESSAGES_PER_MINUTE` | Bawaan 20 — jangan naikkan jauh tanpa memahami aturan template Meta |

## 4. Jalankan & uji alur demo penuh

```bash
docker compose up --build
```

Buka `http://localhost:3000`, login dengan akun admin demo
(`admin@demo.id` / password dari `Seed:AdminPassword`).

Uji alur utama v1 dari ujung ke ujung:

1. **WhatsApp masuk** — kirim pesan ke nomor usaha → muncul di inbox
   (`/inbox`) tanpa refresh. Cek log API: tidak ada warning
   signature bila App Secret sudah diisi.
2. **Inbox tim** — balas dari inbox, assign ke agent kedua, ubah
   status, tambah label + catatan internal.
3. **AI agent** — kirim "Jam berapa toko buka?" → AI membalas dari
   FAQ. Kirim "Berapa gaji karyawan toko?" → AI handoff (status
   Pending, AI mati, catatan internal). Ganti FAQ contoh di seed
   dengan info usahamu sendiri sebelum dipakai pelanggan.
4. **Kontak & pipeline** — buat kontak, buat kartu deal, pindah tahap,
   cek riwayat pindah.
5. **Katalog, order, booking** — tambah item katalog, buat order dari
   chat, buat booking; uji dua booking bersamaan di slot yang sama —
   satu harus ditolak.
6. **Pembayaran QRIS** — buat charge QRIS untuk order, scan QR sandbox,
   bayar → order jadi Paid, booking terikat jadi Paid, deal pindah
   ke "Lunas".
7. **Template & broadcast** — buat template dengan `{{nama}}`, buat
   broadcast ke kontak opt-in, kirim, cek status per kontak.
8. **Dashboard** — buka `/dashboard`: angka hari ini (pesan, percakapan
   terbuka, order, pemasukan, booking) + 5 percakapan dan 5 order
   terbaru harus sesuai dengan yang baru diuji.

## 5. Tag v1.0.0 & GitHub Release (lewat web GitHub)

Konektor GitHub yang dipakai tidak punya tool untuk tag/release — buat
manual:

1. Buka https://github.com/LeebSite/SapaBisnis/releases/new
2. **Choose a tag** → ketik `v1.0.0` → **Create new tag** (target: `main`)
3. **Release title**: `v1.0.0`
4. **Describe this release** — salin ringkasan dari `CHANGELOG.md`
   bagian `## [1.0.0] - 2026-12-10` (atau klik **Generate release
   notes** lalu rapikan)
5. Centang **Set as the latest release**, lalu **Publish release**

## 6. Langkah manual lain (sekali saja)

- **CI workflow** — `.github/workflows/ci.yml` sengaja tidak ada di
  repo (izin Workflows pada instalasi GitHub App yang dipakai).
  Tambahkan manual lewat web GitHub (Add file → Create new file,
  path `.github/workflows/ci.yml`). Isi contoh ada di
  `docs/PANDUAN_INSTALL.md` (bila belum ada, pakai workflow standar
  .NET: `dotnet build` + `dotnet test` pada push ke `main`).
- **Topics & deskripsi GitHub** — pastikan deskripsi repo dan topics
  (`whatsapp`, `crm`, `aspnet-core`, `nextjs`, `umkm`, `indonesia`)
  sudah terisi di halaman repo (Settings → About).
- **LICENSE MIT** — sudah di repo sejak Tahap 0; pastikan tetap ada.

## Yang tidak masuk v1.0.0

- Pengiriman template resmi Meta (`type=template`, di luar jendela
  24 jam) — broadcast v1 memakai pesan teks biasa
- Tautan bayar QRIS otomatis lewat WhatsApp
- Unduh media pesan masuk (gambar/audio/dokumen masih placeholder)
- Client SignalR realtime di halaman web (masih polling 15 detik)
- Unique constraint database per jam untuk anti double booking
  (saat ini transaksi Serializable di handler)
- Multi-tenant penuh, aplikasi mobile native, integrasi marketplace
  (backlog Pro / Cloud)
