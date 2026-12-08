# Arsitektur — SapaBisnis (Tahap 0)

SapaBisnis memakai Clean Architecture versi sederhana — 4 project, monolit modular, bukan microservices. Fondasinya diadaptasi dari NusaStarter, lalu databasenya dipindah ke PostgreSQL sesuai kebutuhan produk.

## Diagram dependensi

```text
Api → Application → Domain
Api → Infrastructure → Application → Domain
Infrastructure → Domain
```

Aturan utama: **Domain tidak boleh bergantung ke project lain.** Application hanya tahu Domain dan interface-nya sendiri. Infrastructure yang mengimplementasikan interface itu. Api hanya memanggil MediatR dan mengatur HTTP.

## Layer

### Domain — `SapaBisnis.Domain`

Entity dan aturan bisnis paling dasar. Tidak ada dependensi ke EF Core, MediatR, atau framework lain — kecuali `Microsoft.Extensions.Identity.Core` untuk `AppUser` / `AppRole`.

Isinya:

- `Common/BaseEntity` — `Id Guid`
- `Common/AuditableEntity` — `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `IsDeleted`, `DeletedAt`
- `Identity/AppUser`, `AppRole`, `Permission`, `RolePermission`, `RefreshToken`
- `Entities/Product` — contoh entity dari fondasi; di Tahap 4 diganti menjadi modul Katalog
- `Entities/Contact`, `Conversation`, `Message` — Tahap 1: kontak per nomor WhatsApp, percakapan per kontak, dan pesan chat (arah masuk/keluar, pengirim pelanggan/agent/AI, `ExternalId` untuk dedupe)

### Application — `SapaBisnis.Application`

Tempat use case. Satu fitur = satu folder di `Features/`, berisi Command/Query, Validator, Handler, dan DTO.

Isinya:

- `Common/Models/Result`, `Result<T>`, `Error`, `PagedResult<T>`, `PaginationParams`
- `Common/Interfaces/IAppDbContext`, `ICurrentUserService`, `ITokenService`, `IDateTimeService`
- `Common/Interfaces/IFeatureGate` + `Common/Features/CoreFeatureGate` — titik ekstensi Pro (Blueprint Bab 3). Di v1 Core selalu aktif, belum ada paywall.
- `Common/Behaviors/ValidationBehavior`, `LoggingBehavior` (pipeline MediatR)
- `Features/Auth` — Register, Login, RefreshToken, Logout
- `Features/Products` — contoh lengkap (Create, Update, Delete, GetById, List)
- `Features/Users` — GetMe, ListUsers

Handler selalu async, menerima `CancellationToken`, dan hanya memakai `IAppDbContext` — tidak pernah memakai `DbContext` langsung.

### Infrastructure — `SapaBisnis.Infrastructure`

Implementasi teknis: database PostgreSQL, Identity, JWT, dan waktu.

Isinya:

- `Persistence/AppDbContext` — `IdentityDbContext<AppUser, AppRole, Guid>`, query filter soft-delete untuk `Product`, audit otomatis di `SaveChangesAsync`
- `Persistence/Configurations/` — konfigurasi EF per entity, termasuk `ContactConfiguration` (nomor unik), `ConversationConfiguration`, dan `MessageConfiguration` (index unik `Provider + ExternalId` untuk dedupe)
- `Persistence/Seed/SeedData` — role Owner/Admin/Agent (diwarisi sebagai Admin/User dari fondasi; peran Agent dirinci di Tahap 2), permission, admin demo, produk contoh
- `WhatsApp/` — Tahap 1: `CloudWhatsAppProvider` (Meta Graph API v21.0), `EvolutionWhatsAppProvider` (Evolution API), dan `WhatsAppServiceExtensions.AddWhatsApp` (binding `WhatsAppOptions` + pemilihan provider dari konfigurasi)
- `Services/DateTimeService`, `CurrentUserService`, `TokenService`

Seed memakai `MigrateAsync` bila migrasi sudah ada, dan fallback `EnsureCreatedAsync` (dengan warning) bila migrasi belum ada — supaya run pertama tetap jalan tanpa mengulangi bug migrasi yang belum ada.

### Api — `SapaBisnis.Api`

Lapisan HTTP saja: controller tipis, `Program.cs`, middleware, dan konfigurasi.

Isinya:

- `Controllers/AuthController`, `ProductsController`, `UsersController`
- `Controllers/WhatsAppWebhookController` — Tahap 1: verifikasi webhook Meta (GET), pesan masuk Cloud API dan Evolution API (POST), tanpa JWT
- `Hubs/InboxHub` — Tahap 1: SignalR `/hubs/inbox`, menyiarkan `MessageReceived` ke semua client yang online
- Rate limiting auth (5/menit), CORS dari konfigurasi, health check `/health`, Serilog, OpenAPI + Scalar (Development)

### Web — `web/`

Next.js + React. Tahap 0 hanya berisi halaman login yang memanggil `POST /api/auth/login`. Inbox, pipeline, dan dashboard dibangun bertahap mulai Tahap 1–2.

## Layanan di Docker Compose

| Service | Isi |
|---|---|
| `api` | ASP.NET Core 10 (port 5000) |
| `web` | Next.js (port 3000) |
| `postgres` | PostgreSQL 17 (port 5432) |
| `redis` | Redis 8 (port 6379) — cache/antrean, dipakai penuh mulai Tahap 6 |
| `evolution` | Evolution API (port 8082) — Tahap 1: dihubungkan ke API lewat webhook `POST /api/webhooks/whatsapp/evolution` dan provider `EvolutionWhatsAppProvider` |
