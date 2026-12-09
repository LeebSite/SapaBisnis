# Arsitektur — SapaBisnis (Tahap 3)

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
- `Entities/ConversationLabel`, `ConversationNote` — Tahap 2: label percakapan dan catatan internal agent (tidak dikirim ke pelanggan). `Conversation` mendapat `AssignedAgentId` + `AssignedAt`; `Message` mendapat `SentByUserId` (agent pengirim balasan)
- `Entities/PipelineStage`, `Deal`, `DealStageHistory`, `ContactLabel` — Tahap 3: tahap pipeline (label bisa diganti, `SortOrder`), kartu deal per kontak (judul, nilai rupiah, catatan, `Position`), riwayat perpindahan kartu (nama tahap asal/tujuan ikut disimpan), dan label yang menempel di kontak. `Contact` mendapat koleksi `Labels`/`Deals`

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
- `Features/Inbox` — Tahap 2: ListConversations, GetConversation, ReplyToConversation (kirim via `IWhatsAppProvider` dulu, baru simpan; gagal provider = tidak disimpan), AssignConversation, ChangeConversationStatus, AddConversationLabel, AddConversationNote
- `Features/Contacts` — Tahap 3: ListContacts (cari nama/nomor, filter label & opt-in), GetContact (detail + riwayat chat per kontak + deal), CreateContact (nomor dinormalisasi, duplikat 409), UpdateContact (label replace-all, null = tidak diubah), DeleteContact (soft delete kontak + deal + percakapan)
- `Features/Pipeline` — Tahap 3: Create/Update/Delete/ReorderPipelineStages, Create/Update/DeleteDeal, MoveDeal (pindah tahap/susun ulang dalam satu `SaveChanges` + baris `DealStageHistory`), GetPipelineBoard, GetDeal (detail + riwayat)

Handler selalu async, menerima `CancellationToken`, dan hanya memakai `IAppDbContext` — tidak pernah memakai `DbContext` langsung.

### Infrastructure — `SapaBisnis.Infrastructure`

Implementasi teknis: database PostgreSQL, Identity, JWT, dan waktu.

Isinya:

- `Persistence/AppDbContext` — `IdentityDbContext<AppUser, AppRole, Guid>`, query filter soft-delete untuk `Product`, audit otomatis di `SaveChangesAsync`
- `Persistence/Configurations/` — konfigurasi EF per entity, termasuk `ContactConfiguration` (nomor unik), `ConversationConfiguration`, dan `MessageConfiguration` (index unik `Provider + ExternalId` untuk dedupe), plus `ConversationLabelConfiguration` dan `ConversationNoteConfiguration` (Tahap 2), plus `PipelineStageConfiguration`, `DealConfiguration` (nilai `decimal(18,2)`, relasi tahap→deal Restrict), `DealStageHistoryConfiguration`, dan `ContactLabelConfiguration` (index unik `ContactId + Label`) (Tahap 3)
- `Persistence/Seed/SeedData` — role Owner/Admin/Agent (diwarisi sebagai Admin/User dari fondasi; peran Agent dirinci di Tahap 2 — role User mendapat permission `inbox.read`/`inbox.reply`/`inbox.assign`/`inbox.manage`), permission, admin demo, produk contoh. Tahap 3: role User juga mendapat `contacts.read`/`contacts.manage` dan `pipeline.read`/`pipeline.manage`, plus seed tahap default Lead – Order – Lunas – Terkirim bila belum ada tahap
- `WhatsApp/` — Tahap 1: `CloudWhatsAppProvider` (Meta Graph API v21.0), `EvolutionWhatsAppProvider` (Evolution API), dan `WhatsAppServiceExtensions.AddWhatsApp` (binding `WhatsAppOptions` + pemilihan provider dari konfigurasi)
- `Services/DateTimeService`, `CurrentUserService`, `TokenService`

Seed memakai `MigrateAsync` bila migrasi sudah ada, dan fallback `EnsureCreatedAsync` (dengan warning) bila migrasi belum ada — supaya run pertama tetap jalan tanpa mengulangi bug migrasi yang belum ada.

### Api — `SapaBisnis.Api`

Lapisan HTTP saja: controller tipis, `Program.cs`, middleware, dan konfigurasi.

Isinya:

- `Controllers/AuthController`, `ProductsController`, `UsersController`
- `Controllers/WhatsAppWebhookController` — Tahap 1: verifikasi webhook Meta (GET), pesan masuk Cloud API dan Evolution API (POST), tanpa JWT
- `Controllers/InboxController` — Tahap 2: `api/inbox` (JWT + permission `inbox.*`) — daftar, detail, balas, assign, status, label, catatan; setiap perubahan disiarkan lewat `InboxHub`
- `Controllers/ContactsController` — Tahap 3: `api/contacts` (JWT + permission `contacts.*`) — daftar (cari/filter), detail + riwayat chat, buat, ubah, hapus; perubahan disiarkan sebagai `ContactChanged`
- `Controllers/PipelineController` — Tahap 3: `api/pipeline` (JWT + permission `pipeline.*`) — papan kanban, detail deal, tahap CRUD + reorder, deal CRUD + pindah tahap; perubahan disiarkan sebagai `DealCreated`/`DealUpdated`/`DealMoved`/`PipelineStageChanged`
- `Hubs/InboxHub` — Tahap 1-3: SignalR `/hubs/inbox` (kini `[Authorize]`), menyiarkan `MessageReceived` (pesan masuk) plus `MessageSent`, `ConversationAssigned`, `ConversationStatusChanged`, `ConversationLabelAdded`, `ConversationNoteAdded`, `ContactChanged`, `DealCreated`, `DealUpdated`, `DealMoved`, `PipelineStageChanged`
- Rate limiting auth (5/menit), CORS dari konfigurasi, health check `/health`, Serilog, OpenAPI + Scalar (Development)

### Web — `web/`

Next.js + React. Tahap 0 hanya berisi halaman login yang memanggil `POST /api/auth/login`. Tahap 2 menambah halaman inbox (`/inbox`): daftar percakapan + filter status, detail + riwayat pesan, kirim balasan, ambil/lepas assign, ubah status, tambah label, dan catatan internal. Daftar diperbarui otomatis tiap 15 detik; client SignalR realtime menyusul. Tahap 3 menambah halaman kanban (`/pipeline`): kolom per tahap + kartu deal, buat kartu, pindah kartu, buat tahap, detail + riwayat pindah tahap — dan halaman kontak (`/contacts`): cari nama/nomor, filter label, detail + riwayat chat + kartu deal, buat/hapus kontak. Katalog, order, dan dashboard dibangun bertahap mulai Tahap 4.

## Layanan di Docker Compose

| Service | Isi |
|---|---|
| `api` | ASP.NET Core 10 (port 5000) |
| `web` | Next.js (port 3000) |
| `postgres` | PostgreSQL 17 (port 5432) |
| `redis` | Redis 8 (port 6379) — cache/antrean, dipakai penuh mulai Tahap 6 |
| `evolution` | Evolution API (port 8082) — Tahap 1: dihubungkan ke API lewat webhook `POST /api/webhooks/whatsapp/evolution` dan provider `EvolutionWhatsAppProvider` |
