# Changelog

Semua perubahan penting pada proyek ini dicatat di file ini.

Format mengikuti [Keep a Changelog](https://keepachangelog.com/id/1.1.0/).

## [Unreleased] — Tahap 0: Fondasi

Kerangka awal SapaBisnis, disiapkan 2026-12-08. Target rilis: **v1.0.0** (lihat roadmap di bawah).

### Ditambahkan

- Solution `SapaBisnis.sln` dari fondasi NusaStarter, diadaptasi penuh ke SapaBisnis: Clean Architecture 4 layer (Domain, Application, Infrastructure, Api), .NET 10, C# 14
- Auth JWT (access token 15 menit) + refresh token (7 hari) dengan ASP.NET Core Identity, Role + Permission dan otorisasi berbasis policy permission
- Audit otomatis, soft delete, pagination + search + sorting generik, FluentValidation, Result pattern, ProblemDetails, global exception handler
- Rate limiting login, register, dan refresh (5/menit), health check `/health`, Serilog, Swagger/OpenAPI + Scalar
- Database beralih ke **PostgreSQL** (dari SQL Server di fondasi) — package `Npgsql.EntityFrameworkCore.PostgreSQL`, `UseNpgsql`, dan service `postgres` di Docker Compose
- Titik ekstensi Pro sejak hari pertama: `IFeatureGate` + `CoreFeatureGate` (v1 selalu Core aktif, belum ada paywall)
- Docker Compose: `api`, `web`, `postgres`, `redis`, `evolution` (Evolution API sebagai placeholder, belum dihubungkan ke API — penyambungan di Tahap 1)
- Web Next.js minimal: halaman login yang memanggil `POST /api/auth/login` di API
- Dokumentasi: `README.md` Bahasa Indonesia, `docs/PANDUAN_INSTALL.md`, `docs/ARSITEKTUR.md`, `CONTRIBUTING.md` (termasuk catatan CLA), dan `.env.example` tanpa secret asli

### Catatan

- **Tahap 0 baru fondasi — belum ada inbox, WhatsApp aktif, pipeline, katalog, order, booking, atau pembayaran.** Fitur CRM dikerjakan bertahap mulai Tahap 1.
- **Build, test, dan `docker compose up` belum terverifikasi di lingkungan ini** — jalankan `dotnet build`, `dotnet test`, dan `docker compose up --build` di laptop, lalu buka halaman login di `http://localhost:3000`.
- **Folder `Migrations` belum ada di repo.** Sebelum run pertama, wajib buat migrasi pertama: `dotnet ef migrations add InitialCreate --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`, lalu `dotnet ef database update` dengan argumen yang sama. Startup memakai fallback `EnsureCreatedAsync` bila migrasi belum ada, tapi database hasil fallback harus dihapus dulu sebelum migrasi pertama ditambahkan.
- **`.github/workflows/ci.yml` sengaja tidak disertakan** di push awal karena izin Workflows pada instalasi GitHub App. Tambahkan manual lewat web GitHub (Add file → Create new file, path `.github/workflows/ci.yml`) setelah repo dibuat.
- Modul `Products` yang ikut dari fondasi masih berupa contoh — di Tahap 4 diganti menjadi modul Katalog SapaBisnis.

## Roadmap menuju 1.0.0

| Tahap | Isi | Bukti selesai |
|---|---|---|
| 0. Fondasi | Repo, Docker Compose jalan, README awal + LICENSE MIT + topics GitHub | `docker compose up` membuka halaman login |
| 1. WhatsApp Masuk | `IWhatsAppProvider`, webhook Cloud API + Evolution API, simpan pesan, inbox realtime SignalR | Pesan dari nomor uji tampil di inbox tanpa refresh |
| 2. Inbox Tim | Balas pesan, assign agent, status percakapan, label, catatan internal | Dua akun agent bisa bergantian menangani satu percakapan |
| 3. Kontak & Pipeline | CRUD kontak, kanban dengan label tahap yang bisa diganti | Kartu berpindah tahap dan tercatat riwayatnya |
| 4. Katalog, Order, Booking | Katalog, order dari chat, booking anti double booking | Uji dua booking bersamaan di slot yang sama: satu ditolak |
| 5. Pembayaran QRIS | Integrasi Midtrans sandbox, webhook, status order otomatis | Pembayaran sandbox mengubah order menjadi lunas |
| 6. Template, Broadcast, AI | Template pesan, broadcast opt-in via Hangfire, AI FAQ + katalog + handoff | Broadcast uji tercatat per kontak; AI menyerahkan chat di luar cakupannya |
| 7. Rilis v1.0.0 | Dashboard, hardening, test, dokumentasi, CHANGELOG, tag + GitHub Release | Checklist launch seluruhnya tercentang |
