# Arsitektur — SapaBisnis (Tahap 7 / v1.0.0)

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
- `Entities/CatalogItem`, `Order`, `OrderItem`, `Booking` — Tahap 4: item katalog (harga, status tersedia/habis — pengganti modul `Product` contoh dari fondasi), order dari chat (total dihitung server, status Created/Paid/Cancelled, item menyalin nama & harga katalog), dan slot booking (resource, rentang waktu, status Booked/Paid/Cancelled, kaitan opsional ke katalog & order)
- `Entities/Payment` — Tahap 5: satu percobaan bayar QRIS untuk satu order (nomor order Midtrans unik, `TransactionId`, status mentah Midtrans, nominal, URL gambar QR; kaitan opsional ke booking)
- `Entities/MessageTemplate`, `Broadcast`, `BroadcastRecipient`, `FaqDocument` — Tahap 6: template pesan (nama unik, kategori marketing/utility, isi dengan placeholder `{{nama}}`/`{{nomor}}`, nama template Meta bila sudah disetujui), broadcast (status Draft/Sending/Completed/Cancelled, label target, hitungan terkirim/gagal) + penerima per kontak (isi pesan yang sudah di-render, status Queued/Sent/Failed + pesan error), dan dokumen FAQ toko (pertanyaan, jawaban, keywords). `Conversation` mendapat `AiEnabled` (bawaan true — AI boleh membalas otomatis)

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
- `Features/Catalog` — Tahap 4: ListCatalogItems (cari, filter tersedia & kategori), GetCatalogItem, Create/Update/DeleteCatalogItem
- `Features/Orders` — Tahap 4: CreateOrder (total dihitung server dari harga katalog, item habis ditolak 409), ListOrders, GetOrder, CancelOrder (hanya Created)
- `Features/Bookings` — Tahap 4: CreateBooking (cek konflik slot + simpan dalam transaksi Serializable via `IAppDbContext.BeginTransactionAsync`; bentrok ditolak 409), ListBookings, GetBooking, CancelBooking (hanya Booked)
- `Features/Payments` — Tahap 5: CreateQrisPayment (charge Midtrans, pembayaran pending yang masih ada dikembalikan lagi), GetPaymentsForOrder, GetPayment, ProcessMidtransNotification (verifikasi signature, update status, settlement → order Paid + booking Paid + deal pindah "Lunas" dengan riwayat; idempotent)
- `Features/Templates` — Tahap 6: ListMessageTemplates (cari, filter aktif & kategori), GetMessageTemplate, Create/Update/DeleteMessageTemplate (nama unik 409; hapus ditolak bila dipakai broadcast draft) + `TemplateRenderer` (ganti `{{nama}}`/`{{nomor}}`)
- `Features/Faqs` — Tahap 6: ListFaqDocuments (cari, filter aktif), GetFaqDocument, Create/Update/DeleteFaqDocument + `FaqMatcher` (pencocokan kata kunci murni — skor minimal 2, di bawah itu AI harus handoff)
- `Features/Broadcasts` — Tahap 6: CreateBroadcast (target = kontak opt-in, boleh disaring label; isi di-render per kontak saat dibuat; melebihi `MaxRecipientsPerBroadcast` ditolak 400; tanpa target ditolak 400), SendBroadcast (Draft → Sending + antrekan per penerima dengan jeda `60/MessagesPerMinute` detik), CancelBroadcast (hanya Draft), ListBroadcasts, GetBroadcast (detail + status per kontak)
- `Features/AiAgent` — Tahap 6: HandleAiAutoReplyCommand (AI susun balasan → kirim via provider dulu, baru simpan sebagai `Message` Sender Ai; handoff → matikan AI + status Pending + catatan internal; saklar darurat `Ai:Enabled`)
- `Features/Dashboard` — Tahap 7: GetDashboardSummaryQuery (pesan hari ini, percakapan terbuka, order hari ini, pemasukan hari ini dari pembayaran settlement/capture, booking hari ini — semua dalam batas hari WIB — plus 5 percakapan dan 5 order terbaru)
- `Features/Inbox` — Tahap 6 menambah ToggleAiConversation (nyalakan/matikan AI per percakapan) dan HandoffConversation (serahkan ke manusia: AI mati + Pending + catatan)
- `Common/Interfaces/IBackgroundJobService` — Tahap 6: antrean pekerjaan latar (Hangfire di produksi, inline di test)
- `Common/Interfaces/IAiAgentService` + `AiReply` — Tahap 6: AI agent (rule-based bawaan / Semantic Kernel + OpenAI)
- `Common/Interfaces/IInboxNotifier` — Tahap 6: siaran SignalR untuk job latar
- `Common/Options/AiOptions`, `BroadcastOptions` — Tahap 6: konfigurasi AI dan broadcast

Handler selalu async, menerima `CancellationToken`, dan hanya memakai `IAppDbContext` — tidak pernah memakai `DbContext` langsung.

### Infrastructure — `SapaBisnis.Infrastructure`

Implementasi teknis: database PostgreSQL, Identity, JWT, dan waktu.

Isinya:

- `Persistence/AppDbContext` — `IdentityDbContext<AppUser, AppRole, Guid>`, query filter soft-delete untuk `Product`, audit otomatis di `SaveChangesAsync`
- `Persistence/Configurations/` — konfigurasi EF per entity, termasuk `ContactConfiguration` (nomor unik), `ConversationConfiguration`, dan `MessageConfiguration` (index unik `Provider + ExternalId` untuk dedupe), plus `ConversationLabelConfiguration` dan `ConversationNoteConfiguration` (Tahap 2), plus `PipelineStageConfiguration`, `DealConfiguration` (nilai `decimal(18,2)`, relasi tahap→deal Restrict), `DealStageHistoryConfiguration`, dan `ContactLabelConfiguration` (index unik `ContactId + Label`) (Tahap 3), plus `CatalogItemConfiguration`, `OrderConfiguration` + `OrderItemConfiguration` (harga `decimal(18,2)`, `Subtotal` diabaikan sebagai kolom), dan `BookingConfiguration` (index `Resource` + `Resource/StartAt/EndAt`; tanpa unique constraint per jam — anti double booking lewat transaksi di handler) (Tahap 4), plus `PaymentConfiguration` (index unik `MidtransOrderId`, nominal `decimal(18,2)`, relasi order Restrict) (Tahap 5)
- `Persistence/Seed/SeedData` — role Owner/Admin/Agent (diwarisi sebagai Admin/User dari fondasi; peran Agent dirinci di Tahap 2 — role User mendapat permission `inbox.read`/`inbox.reply`/`inbox.assign`/`inbox.manage`), permission, admin demo, produk contoh. Tahap 3: role User juga mendapat `contacts.read`/`contacts.manage` dan `pipeline.read`/`pipeline.manage`, plus seed tahap default Lead – Order – Lunas – Terkirim bila belum ada tahap. Tahap 4: role User juga mendapat `catalog.read`/`catalog.manage`, `orders.read`/`orders.manage`, dan `bookings.read`/`bookings.manage`. Tahap 5: role User juga mendapat `payments.read`/`payments.manage`. Tahap 6: permission baru `templates.read`/`templates.manage`, `broadcasts.read`/`broadcasts.manage`, `faq.read`/`faq.manage`, `ai.manage`; role User mendapat `templates.read`, `broadcasts.read`, `faq.read`, `ai.manage` (membuat template/FAQ/broadcast hanya Admin) + seed 3 FAQ contoh (jam buka, cara memesan, pengiriman — wajib diganti pemilik usaha)
- `Jobs/` — Tahap 6: `IBackgroundJobService` (Hangfire di produksi via `HangfireBackgroundJobService`, inline di test via `InlineBackgroundJobService`), `BroadcastJob` (kirim satu penerima: idempotent, perbarui status + hitungan, broadcast jadi Completed bila tidak ada lagi Queued), `AiReplyJob` (jalankan `HandleAiAutoReplyCommand` + siarkan `MessageSent`/`AiHandoff`), `HangfireServiceExtensions.AddBroadcastJobs` (storage PostgreSQL; mati bila `Hangfire:Enabled = false`), `HangfireDashboardAuthorizationFilter` (dashboard `/hangfire` hanya Admin)
- `Ai/` — Tahap 6: `RuleBasedAiAgentService` (provider `rule`: sapaan, FAQ via `FaqMatcher`, katalog, slot WIB 09.00–21.00, handoff di luar cakupan), `SemanticKernelAiAgentService` + `TokoPlugin` (provider `openai`: tool `CariFaq`/`CariKatalog`/`CekSlot`, handoff via `HANDOFF: <alasan>`), `AiServiceExtensions.AddAiServices` (pilih provider dari `Ai:Provider`; openai tanpa kunci gagal cepat)
- `WhatsApp/` — Tahap 1: `CloudWhatsAppProvider` (Meta Graph API v21.0), `EvolutionWhatsAppProvider` (Evolution API), dan `WhatsAppServiceExtensions.AddWhatsApp` (binding `WhatsAppOptions` + pemilihan provider dari konfigurasi)
- `Services/DateTimeService`, `CurrentUserService`, `TokenService`

Seed memakai `MigrateAsync` bila migrasi sudah ada, dan fallback `EnsureCreatedAsync` (dengan warning) bila migrasi belum ada — supaya run pertama tetap jalan tanpa mengulangi bug migrasi yang belum ada.

### Api — `SapaBisnis.Api`

Lapisan HTTP saja: controller tipis, `Program.cs`, middleware, dan konfigurasi.

Isinya:

- `Controllers/AuthController`, `ProductsController`, `UsersController`
- `Controllers/WhatsAppWebhookController` — Tahap 1: verifikasi webhook Meta (GET), pesan masuk Cloud API dan Evolution API (POST), tanpa JWT. Tahap 6: pesan masuk baru yang percakapannya masih mode AI diantrekan ke job balasan AI (`IBackgroundJobService`); webhook duplikat (dedupe, `IsNew = false`) tidak memicu balasan kedua. Tahap 7: webhook Cloud memverifikasi signature `X-Hub-Signature-256` (HMAC-SHA256 atas body mentah dengan `CloudAppSecret`) — 403 bila salah dan App Secret sudah dikonfigurasi
- `Controllers/DashboardController` — Tahap 7: `GET api/dashboard/summary` (JWT + permission `dashboard.read`)
- `Controllers/InboxController` — Tahap 2: `api/inbox` (JWT + permission `inbox.*`) — daftar, detail, balas, assign, status, label, catatan; setiap perubahan disiarkan lewat `InboxHub`. Tahap 6: `POST api/inbox/{id}/ai` (saklar AI, permission `ai.manage`) dan `POST api/inbox/{id}/handoff` (serahkan ke manusia)
- `Controllers/TemplatesController` — Tahap 6: `api/templates` (JWT + permission `templates.*`) — daftar, detail, buat, ubah, hapus; perubahan disiarkan sebagai `MessageTemplateChanged`
- `Controllers/FaqsController` — Tahap 6: `api/faqs` (JWT + permission `faq.*`) — daftar, detail, buat, ubah, hapus; perubahan disiarkan sebagai `FaqDocumentChanged`
- `Controllers/BroadcastsController` — Tahap 6: `api/broadcasts` (JWT + permission `broadcasts.*`) — daftar, detail + status per kontak, buat draft, kirim, batalkan; perubahan disiarkan sebagai `BroadcastCreated`/`BroadcastUpdated`
- `Services/SignalRInboxNotifier` — Tahap 6: implementasi `IInboxNotifier` lewat hub SignalR, dipakai job latar
- `Controllers/ContactsController` — Tahap 3: `api/contacts` (JWT + permission `contacts.*`) — daftar (cari/filter), detail + riwayat chat, buat, ubah, hapus; perubahan disiarkan sebagai `ContactChanged`
- `Controllers/PipelineController` — Tahap 3: `api/pipeline` (JWT + permission `pipeline.*`) — papan kanban, detail deal, tahap CRUD + reorder, deal CRUD + pindah tahap; perubahan disiarkan sebagai `DealCreated`/`DealUpdated`/`DealMoved`/`PipelineStageChanged`
- `Controllers/CatalogController` — Tahap 4: `api/catalog` (JWT + permission `catalog.*`) — daftar, detail, buat, ubah, hapus; perubahan disiarkan sebagai `CatalogItemChanged`
- `Controllers/OrdersController` — Tahap 4: `api/orders` (JWT + permission `orders.*`) — daftar, detail, buat, batalkan; perubahan disiarkan sebagai `OrderCreated`/`OrderUpdated`
- `Controllers/BookingsController` — Tahap 4: `api/bookings` (JWT + permission `bookings.*`) — daftar, detail, buat, batalkan; perubahan disiarkan sebagai `BookingCreated`/`BookingUpdated`
- `Controllers/PaymentsController` — Tahap 5: `api/payments` (JWT + permission `payments.*`) — buat QRIS untuk order, daftar pembayaran per order, detail; perubahan disiarkan sebagai `PaymentCreated`
- `Controllers/MidtransWebhookController` — Tahap 5: `POST api/webhooks/midtrans` (tanpa JWT — keamanan lewat verifikasi signature SHA512 di handler) — proses notifikasi Midtrans; perubahan disiarkan sebagai `PaymentUpdated` dan, bila settlement, `OrderUpdated`
- `Hubs/InboxHub` — Tahap 1-5: SignalR `/hubs/inbox` (kini `[Authorize]`), menyiarkan `MessageReceived` (pesan masuk) plus `MessageSent`, `ConversationAssigned`, `ConversationStatusChanged`, `ConversationLabelAdded`, `ConversationNoteAdded`, `ContactChanged`, `DealCreated`, `DealUpdated`, `DealMoved`, `PipelineStageChanged`, `CatalogItemChanged`, `OrderCreated`, `OrderUpdated`, `BookingCreated`, `BookingUpdated`, `PaymentCreated`, `PaymentUpdated`. Tahap 6: `MessageTemplateChanged`, `FaqDocumentChanged`, `BroadcastCreated`, `BroadcastUpdated`, `ConversationAiChanged`, `AiHandoff`
- Rate limiting auth (5/menit), CORS dari konfigurasi, health check `/health`, Serilog, OpenAPI + Scalar (Development)
- Dashboard Hangfire `/hangfire` (Tahap 6, hanya bila `Hangfire:Enabled = true`, hanya role Admin)

### Web — `web/`

Next.js + React. Tahap 0 hanya berisi halaman login yang memanggil `POST /api/auth/login`. Tahap 2 menambah halaman inbox (`/inbox`): daftar percakapan + filter status, detail + riwayat pesan, kirim balasan, ambil/lepas assign, ubah status, tambah label, dan catatan internal. Daftar diperbarui otomatis tiap 15 detik; client SignalR realtime menyusul. Tahap 3 menambah halaman kanban (`/pipeline`): kolom per tahap + kartu deal, buat kartu, pindah kartu, buat tahap, detail + riwayat pindah tahap — dan halaman kontak (`/contacts`): cari nama/nomor, filter label, detail + riwayat chat + kartu deal, buat/hapus kontak. Tahap 4 menambah halaman katalog (`/catalog`): daftar + cari, filter hanya tersedia, tambah item, tandai habis/tersedia, hapus — dan halaman order & booking (`/orders`): pilih kontak, keranjang item katalog, buat order dengan total, daftar order; buat slot booking + daftar booking. Tahap 5 menambah tombol **Bayar QRIS** di halaman order: menampilkan gambar QR Midtrans + status pembayaran per order. Tahap 6 menambah halaman template (`/templates`): daftar + cari, buat/ubah/hapus template dengan placeholder `{{nama}}`/`{{nomor}}` — dan halaman broadcast (`/broadcasts`): buat broadcast dari template aktif + label target, kirim, batalkan, dan detail status kirim per kontak; serta saklar AI di halaman inbox (`/inbox`): status AI per percakapan, tombol nyalakan/matikan AI, serahkan ke manusia, dan label "AI" pada pesan balasan AI. Tahap 7 menambah halaman dashboard (`/dashboard`): kartu statistik harian WIB + percakapan dan order terbaru, menjadi halaman pertama setelah login; login kini mengarah ke `/dashboard`, bukan `/inbox`.

## Layanan di Docker Compose

| Service | Isi |
|---|---|
| `api` | ASP.NET Core 10 (port 5000) |
| `web` | Next.js (port 3000) |
| `postgres` | PostgreSQL 17 (port 5432) |
| `redis` | Redis 8 (port 6379) — cache; antrean Hangfire Tahap 6 memakai PostgreSQL, bukan Redis |
| `evolution` | Evolution API (port 8082) — Tahap 1: dihubungkan ke API lewat webhook `POST /api/webhooks/whatsapp/evolution` dan provider `EvolutionWhatsAppProvider` |
