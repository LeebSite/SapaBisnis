# Panduan Install — SapaBisnis (Tahap 0)

Panduan singkat menjalankan fondasi SapaBisnis di laptop. Detail fitur CRM menyusul per tahap.

## Prasyarat

- Docker + Docker Compose (paling cepat), atau
- .NET 10 SDK + PostgreSQL lokal + Node.js 22 (untuk menjalankan tiap layanan terpisah)

## Opsi A: Docker Compose

```bash
git clone https://github.com/LeebSite/SapaBisnis.git
cd SapaBisnis
cp .env.example .env
```

Isi `.env` (wajib diganti dari nilai contoh):

| Variabel | Isi |
|---|---|
| `POSTGRES_PASSWORD` | Password PostgreSQL, bebas tapi kuat |
| `JWT_SECRET` | Secret acak minimal 32 karakter |
| `SEED_ADMIN_PASSWORD` | Password akun admin demo (development) |
| `EVOLUTION_API_KEY` | Kunci API untuk service Evolution (bebas, simpan baik-baik) |

Lalu jalankan:

```bash
docker compose up --build
```

Buka:

- Halaman login: `http://localhost:3000`
- API (Scalar): `http://localhost:5000/scalar/v1`
- Health check API: `http://localhost:5000/health`
- Evolution API: `http://localhost:8082` (placeholder Tahap 0, belum dihubungkan ke API)

Berhenti:

```bash
docker compose down        # berhenti, data database tetap ada
docker compose down -v     # berhenti dan hapus volume database
```

## Opsi B: Jalankan layanan terpisah

### 1. Database PostgreSQL

```bash
docker run --name sapabisnis-postgres -e POSTGRES_USER=sapabisnis \
  -e POSTGRES_PASSWORD=isi-sendiri -e POSTGRES_DB=SapaBisnisDb \
  -p 5432:5432 -d postgres:17-alpine
```

### 2. API

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef database update --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet restore
dotnet run --project src/SapaBisnis.Api
```

API jalan di `http://localhost:5000`. Isi connection string dan `Jwt:Secret` (minimal 32 karakter) di `src/SapaBisnis.Api/appsettings.Development.json` sebelum run.

> Catatan migrasi: kalau migrasi belum dibuat, startup memakai fallback `EnsureCreatedAsync` (dengan warning di log). Database hasil fallback harus dihapus dulu sebelum migrasi pertama ditambahkan.

### 3. Web (halaman login)

```bash
cd web
cp .env.local.example .env.local   # bila file contoh tersedia; kalau belum, buat dengan NEXT_PUBLIC_API_URL=http://localhost:5000
npm install
npm run dev
```

Web jalan di `http://localhost:3000`.

## Login admin demo

```text
Email:    admin@demo.id
Password: Admin123!
```

Hanya untuk development. Di produksi, isi `SEED_ADMIN_PASSWORD` dari environment dan ganti segera setelah login pertama.

## Masalah umum

- **API tidak bisa connect ke database:** pastikan `POSTGRES_PASSWORD` di `.env` sama dengan yang dipakai service `postgres`, dan service postgres sudah sehat (`docker compose ps`).
- **Port sudah dipakai:** ubah mapping port di `docker-compose.yml` (misalnya `5001:8080` untuk API) dan sesuaikan `NEXT_PUBLIC_API_URL`.
- **Login gagal 401:** pastikan API sudah jalan dan `NEXT_PUBLIC_API_URL` di web menunjuk ke alamat API yang benar.
- **Secret JWT terlalu pendek:** `Jwt:Secret` wajib minimal 32 karakter — API gagal start dengan pesan yang jelas kalau secret masih placeholder.
