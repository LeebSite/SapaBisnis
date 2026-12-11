# Changelog

Semua perubahan penting pada proyek ini dicatat di file ini.

Format mengikuti [Keep a Changelog](https://keepachangelog.com/id/1.1.0/).

## [v2 NestJS 1.0.0] - 2026-12-12

Rilis pertama edisi TypeScript (NestJS) di `apps/api-nest/`: lengkap
Tahap 0–7 meniru v1 — fondasi auth/permission/antrean, WhatsApp
masuk, inbox tim, kontak & pipeline, katalog/order/booking, QRIS
Midtrans, template/broadcast/AI agent, dashboard ringkasan WIB.
Detail per tahap ada di bagian Tahap 0–7 di bawah. Tag dan halaman
Release GitHub edisi ini dibuat manual oleh pemilik repo (nama tag
usul `nest-v1.0.0` atau `v2.0.0`); panduan uji dan rilis di
`docs/PANDUAN_RILIS_V2.md`. Build hijau dan 98 unit test Vitest lolos
di lingkungan pengembangan; Docker/PostgreSQL/Redis nyata dan
sandbox WhatsApp/Midtrans belum terverifikasi, uji di mesin pemilik.

### Ditambahkan — v2 edisi TypeScript (NestJS), Tahap 7

- Dashboard ringkasan harian WIB `GET /api/dashboard/summary`
  (permission `dashboard.read`): pesan hari ini, percakapan terbuka,
  order hari ini, pemasukan settlement/capture hari ini, booking
  hari ini (batal tidak dihitung), 5 percakapan + 5 order terbaru,
  bentuk sama dengan v1. Unit test batas hari WIB + ringkasan
- Versi `apps/api-nest` naik ke 1.0.0, README dua edisi diperbarui
  status v2 lengkap, `docker-compose.nest.yml` meneruskan env
  broadcast + AI, panduan baru `docs/PANDUAN_RILIS_V2.md`

### Ditambahkan — v2 edisi TypeScript (NestJS), Tahap 6

- Template, Broadcast & AI agent di `apps/api-nest/`: entitas Prisma
  MessageTemplate, Broadcast, BroadcastRecipient, FaqDocument +
  migrasi `20261212030000_tahap6_template_broadcast_ai`, seed 3 FAQ
  contoh (wajib diganti pemilik bisnis)
- Endpoint `/api/templates` dan `/api/faqs` sama dengan v1: CRUD soft
  delete, placeholder `{{nama}}`/`{{nomor}}`, pencocok FAQ skor
  minimal 2. Permission `templates.read/manage`, `faq.read/manage`
- Broadcast opt-in via antrean BullMQ `broadcast`: draft me-render
  isi per kontak, kirim berjeda `BROADCAST_MESSAGES_PER_MINUTE`
  (bawaan 20), job idempotent per broadcast+kontak, retry backoff,
  status per kontak, batas `BROADCAST_MAX_RECIPIENTS` (bawaan 500).
  Isi template dikirim sebagai teks biasa; template resmi Meta di
  luar jendela 24 jam bukan tahap ini
- AI agent dasar via antrean `ai-reply` (jobId id pesan, dedupe
  webhook tidak memicu balasan kedua): provider `rule` bawaan tanpa
  kunci (minta manusia, sapaan, FAQ, katalog, slot 09.00-21.00 WIB,
  selebihnya handoff) dan provider `openai` opsional `AI_API_KEY`
  (fail fast bila kosong/CHANGE_ME). Handoff mematikan mode AI,
  status Pending, catatan internal. Saklar per percakapan
  `POST /api/inbox/{id}/ai` + `/handoff` (`ai.manage`) dan saklar
  darurat `AI_ENABLED=false`. AI tidak membuat order/booking
- Event realtime `TemplateChanged`, `FaqChanged`, `BroadcastChanged`,
  `AiHandoff`; panduan baru `docs/PANDUAN_TEMPLATE_BROADCAST_AI_V2.md`.
  Unit test Vitest template/broadcast/AI (96 test lolos)

### Ditambahkan — v2 edisi TypeScript (NestJS), Tahap 5

- Pembayaran QRIS Midtrans di `apps/api-nest/`: entitas Prisma
  Payment + migrasi `20261212020000_tahap5_pembayaran_qris` dari
  `prisma migrate diff`, konfigurasi `MIDTRANS_SERVER_KEY`,
  `MIDTRANS_CLIENT_KEY`, `MIDTRANS_IS_PRODUCTION` (placeholder
  `CHANGE_ME`), diteruskan docker-compose.nest.yml
- Client Midtrans Core API QRIS (`POST /v2/charge`,
  `payment_type: "qris"`, Basic Server Key, QR dari action
  generate-qr-code, sandbox/produksi dari env)
- Endpoint `/api/payments` sama dengan v1: buat charge QRIS (pending
  yang ada dikembalikan lagi, order lunas/dibatalkan 409, Midtrans
  gagal 502), riwayat per order, detail. Permission
  `payments.read/manage`
- Webhook `POST /api/webhooks/midtrans` tanpa JWT: verifikasi
  `signature_key` SHA512 (salah 401), order tak dikenal 200 + error,
  idempotent, settlement/capture mengubah order dan booking terikat
  jadi Paid dan memindah kartu deal ke tahap "Lunas" berriwayat
- Event realtime `PaymentCreated`, `PaymentUpdated`, `OrderUpdated`;
  panduan baru `docs/PANDUAN_PEMBAYARAN_QRIS_V2.md`. Unit test Vitest
  dengan client Midtrans palsu

### Ditambahkan — v2 edisi TypeScript (NestJS), Tahap 4

- Katalog, Order & Booking di `apps/api-nest/`: entitas Prisma
  CatalogItem, Order, OrderItem, Booking + migrasi
  `20261212010000_tahap4_katalog_order_booking` dari
  `prisma migrate diff`, termasuk exclusion constraint database
  `bookings_no_overlap` (btree_gist) anti double booking
- Endpoint `/api/catalog` sama dengan v1: CRUD item, status
  tersedia/habis, cari/filter kategori dan availableOnly. Permission
  `catalog.read/manage`
- Endpoint `/api/orders` sama dengan v1: buat order total dihitung
  server dari harga katalog, nama/harga disalin ke OrderItem, item
  habis ditolak 409, batalkan order Created (Paid tidak bisa).
  Permission `orders.read/manage`
- Endpoint `/api/bookings` sama dengan v1: slot resource anti double
  booking (transaksi Serializable + exclusion constraint, bentrok
  409, Cancelled membebaskan slot), daftar per tanggal WIB.
  Permission `bookings.read/manage`
- Event realtime `CatalogItemChanged`, `OrderCreated`,
  `OrderUpdated`, `BookingCreated`, `BookingUpdated`; panduan baru
  `docs/PANDUAN_KATALOG_ORDER_BOOKING_V2.md`. Unit test Vitest
  katalog, order, dan booking

### Ditambahkan — v2 edisi TypeScript (NestJS), Tahap 3

- Kontak & Pipeline di `apps/api-nest/`: entitas Prisma ContactLabel,
  PipelineStage, Deal, DealStageHistory + migrasi
  `20261211233000_tahap3_kontak_pipeline` dari `prisma migrate diff`,
  seed tahap default Lead – Order – Lunas – Terkirim
- Endpoint `/api/contacts` sama dengan v1: daftar cari/filter
  label/opt-in, detail + riwayat chat per kontak + kartu deal, buat
  (nomor dinormalisasi, duplikat 409), ubah (labels replace-all), hapus
  hard delete beserta relasinya. Permission `contacts.read/manage`
- Endpoint `/api/pipeline` sama dengan v1: papan kanban, tahap
  CRUD + reorder (stageIds harus tepat semua tahap), kartu deal CRUD,
  pindah kartu satu transaksi + riwayat nama tahap asal/tujuan, hapus
  tahap berisi kartu ditolak 409. Permission `pipeline.read/manage`
- Event realtime `ContactChanged`, `DealCreated`, `DealUpdated`,
  `DealMoved`, `PipelineStageChanged`; panduan baru
  `docs/PANDUAN_KONTAK_PIPELINE_V2.md`. Unit test Vitest kontak dan
  pipeline

### Ditambahkan — v2 edisi TypeScript (NestJS), Tahap 2

- Inbox Tim di `apps/api-nest/`: entitas Prisma ConversationLabel dan
  ConversationNote + migrasi `20261211220000_tahap2_inbox` dari
  `prisma migrate diff` (assign agent dan pengirim balasan memakai kolom
  Tahap 1)
- Endpoint `/api/inbox` sama dengan v1: daftar/detail percakapan
  (membaca menandai pesan masuk sudah dibaca), balas lewat provider
  aktif (provider gagal = 502 dan balasan tidak disimpan; membalas
  Resolved membukanya lagi), assign/lepas agent, ubah status, label
  anti-duplikat 409, catatan internal. Permission `inbox.read`,
  `inbox.reply`, `inbox.assign`, `inbox.manage`
- Event realtime Socket.IO namespace `/hubs/inbox`: `MessageSent`,
  `ConversationAssigned`, `ConversationStatusChanged`,
  `ConversationLabelAdded`, `ConversationNoteAdded`; panduan baru
  `docs/PANDUAN_INBOX_V2.md`. Unit test Vitest inbox termasuk skenario
  dua agent bergantian

### Ditambahkan — v2 edisi TypeScript (NestJS), Tahap 1

- WhatsApp masuk di `apps/api-nest/`: entitas Prisma Contact, Conversation,
  dan Message (enum status/direction/sender meniru v1, unique
  `(provider, external_id)` untuk dedupe) + migrasi
  `20261211140000_tahap1_whatsapp` dari `prisma migrate diff`
- `IWhatsAppProvider` dengan implementasi Meta Cloud API (Graph API kirim
  teks) dan Evolution API (`POST message/sendText/{instance}`), dipilih
  dari `WHATSAPP_PROVIDER`, fail fast bila token kosong/`CHANGE_ME`,
  normalisasi nomor WhatsApp meniru v1
- Webhook tanpa JWT: `GET /api/webhooks/whatsapp` verifikasi Meta,
  `POST /api/webhooks/whatsapp/cloud` dan
  `POST /api/webhooks/whatsapp/evolution` (`messages.upsert`), verifikasi
  signature `X-Hub-Signature-256` HMAC-SHA256 (403 bila salah dan App
  Secret terisi; warning + tetap terima bila App Secret belum terisi).
  Pesan masuk diproses antrean BullMQ `whatsapp-inbound` (webhook jawab
  cepat), find/create Contact + Conversation, dedupe ExternalId, media
  placeholder `[Pesan image]`
- Gateway WebSocket inbox (Socket.IO, namespace `/hubs/inbox`, wajib JWT)
  menyiarkan event `MessageReceived`; panduan baru
  `docs/PANDUAN_WHATSAPP_V2.md`. Unit test Vitest untuk normalisasi nomor,
  provider, parsing webhook, signature, controller webhook, dan dedupe
  pesan masuk

### Ditambahkan — v2 edisi TypeScript (NestJS), Tahap 0

- Fondasi `apps/api-nest/`: NestJS 12 modular + Prisma 6 + PostgreSQL,
  skema awal User/Role/Permission/RefreshToken (hash SHA-256) dan seed
  31 permission + role Admin dan User/Agent meniru v1, migrasi awal
  `20261211000000_init`, health check `GET /api/health`
- Auth: `POST /api/auth/login` dan `POST /api/auth/refresh` (JWT access
  token + refresh token berotasi), guard JWT + guard permission dengan
  decorator `@Permissions(...)`, rate limit login/refresh
- Infrastruktur antrean BullMQ + Redis (queue sistem + worker contoh;
  processor fitur menyusul per tahap), `docker-compose.nest.yml`,
  README dua edisi. Unit test Vitest untuk health, auth, dan guard
  permission

## [1.0.0] - 2026-12-10

Rilis pertama SapaBisnis — v1 Core lengkap (Tahap 0–7): fondasi,
WhatsApp masuk, inbox tim, kontak & pipeline, katalog/order/booking,
pembayaran QRIS, template/broadcast/AI agent, dashboard, dan hardening.
Detail per tahap ada di bagian Tahap 0–7 di bawah.

### Ditambahkan — Tahap 7

- Dashboard ringkasan (`GET /api/dashboard/summary`, JWT + permission
  `dashboard.read`; role User/Agent mendapatnya dari seed): pesan hari
  ini, percakapan terbuka, order hari ini, pemasukan hari ini
  (pembayaran settlement/capture), booking hari ini — semua dalam
  batas hari WIB — plus 5 percakapan dan 5 order terbaru.
  Halaman web `/dashboard` (kartu statistik + daftar terbaru, polling
  15 detik) menjadi halaman pertama setelah login; tautan Dashboard
  ditambahkan ke navigasi semua halaman
- Hardening webhook WhatsApp Cloud: verifikasi signature
  `X-Hub-Signature-256` (HMAC-SHA256 atas body mentah dengan
  `WhatsApp:CloudAppSecret`) — 403 bila signature salah dan App
  Secret sudah dikonfigurasi; warning di log + tetap menerima pesan
  bila App Secret belum dikonfigurasi (development saja). Konfigurasi
  di appsettings, `.env.example`, dan docker-compose; cara mengambil
  App Secret di `docs/PANDUAN_WHATSAPP.md`
- Test: ringkasan dashboard (delta angka hari ini + booking batal
  tidak dihitung + Agent boleh baca) dan signature webhook (403
  tanpa/salah signature, 200 + pesan tersimpan bila benar, 200 bila
  App Secret belum dikonfigurasi) — integration, provider WhatsApp
  palsu
- Rilis v1.0.0: versi naik ke 1.0.0 (`Directory.Build.props` +
  `web/package.json` + badge README), `docs/PANDUAN_RILIS_V1.md`
  baru (langkah manual: tag v1.0.0 + GitHub Release lewat web,
  migrasi `InitialCreate`, `dotnet build/test`, `docker compose up`,
  alur demo penuh, konfigurasi Midtrans/AI/WhatsApp)

### Catatan — Tahap 7 / Rilis v1.0.0

- **Tag v1.0.0 dan halaman GitHub Release BELUM dibuat** — konektor
  GitHub yang dipakai tidak punya tool untuk itu. Buat lewat web
  GitHub (lihat `docs/PANDUAN_RILIS_V1.md`).
- **Build, test, dan `docker compose up` belum terverifikasi di
  lingkungan ini** — jalankan `dotnet build`, `dotnet test`, dan
  `docker compose up --build` di laptop, lalu uji alur demo penuh
  (lihat `docs/PANDUAN_RILIS_V1.md`).
- **Migrasi database belum dibuat** (`dotnet ef` tidak tersedia di
  lingkungan ini): bila migrasi `InitialCreate` belum dibuat,
  tabel semua tahap ikut di dalamnya; bila sudah dibuat, tambahkan
  migrasi per tahap (`Tahap1WhatsApp`, `Tahap2Inbox`,
  `Tahap3Pipeline`, `Tahap4CatalogOrderBooking`,
  `Tahap5Payments`, `Tahap6TemplateBroadcastAi`).
- **`.github/workflows/ci.yml` sengaja tidak disertakan** (izin
  Workflows pada instalasi GitHub App yang dipakai) — tambahkan
  manual lewat web GitHub.
- Yang **tidak** masuk v1.0.0 (backlog Pro / iterasi berikutnya):
  pengiriman template resmi Meta di luar jendela 24 jam, tautan
  bayar QRIS otomatis lewat WhatsApp, unduh media pesan masuk,
  client SignalR realtime di halaman web (masih polling 15 detik),
  unique constraint database per jam untuk anti double booking
  (saat ini transaksi Serializable di handler).

## Tahap 6: Template, Broadcast & AI agent

Kerangka awal SapaBisnis, disiapkan 2026-12-08. Target rilis: **v1.0.0** (lihat roadmap di bawah).

### Ditambahkan — Tahap 6

- Entitas template, broadcast, dan FAQ: `MessageTemplate` (nama unik,
  kategori marketing/utility, isi dengan placeholder `{{nama}}` /
  `{{nomor}}`, `MetaTemplateName` untuk template resmi Meta),
  `Broadcast` + `BroadcastRecipient` (status Draft/Sending/
  Completed/Cancelled; status per kontak Queued/Sent/Failed + pesan
  error; index unik BroadcastId + ContactId), `FaqDocument`
  (pertanyaan, jawaban, keywords) + konfigurasi EF Core dan `DbSet`
  di `IAppDbContext`; `Conversation.AiEnabled` (bawaan true)
- Konfigurasi `Ai` (Enabled, Provider rule/openai, ApiKey, Model,
  Endpoint, MaxReplyLength, BusinessName, BusinessInfo), `Broadcast`
  (MessagesPerMinute 20, MaxRecipientsPerBroadcast 500), dan
  `Hangfire` (Enabled) di appsettings, `.env.example`, dan
  docker-compose (tanpa secret asli — semua kunci lewat environment)
- Use case template pesan (`Features/Templates`): daftar (cari, filter
  aktif & kategori), detail, buat, ubah, hapus (nama unik 409; hapus
  ditolak bila dipakai broadcast draft) + `TemplateRenderer`
  (ganti placeholder per kontak) — endpoint `TemplatesController`
  (`api/templates`, JWT + permission `templates.*`)
- Use case FAQ (`Features/Faqs`): daftar (cari, filter aktif), detail,
  buat, ubah, hapus + `FaqMatcher` (pencocokan kata kunci murni —
  skor minimal 2, di bawah itu AI harus handoff, supaya AI tidak
  mengarang jawaban dari satu kata yang kebetulan sama) — endpoint
  `FaqsController` (`api/faqs`, JWT + permission `faq.*`)
- Use case broadcast (`Features/Broadcasts`): buat draft dari template
  aktif (target = kontak opt-in, boleh disaring label; isi di-render
  per kontak saat dibuat; tanpa target atau melebihi
  `MaxRecipientsPerBroadcast` ditolak 400), kirim (Draft → Sending +
  antrekan per penerima dengan jeda `60/MessagesPerMinute` detik),
  batalkan (hanya Draft), daftar, detail + status per kontak —
  endpoint `BroadcastsController` (`api/broadcasts`, JWT + permission
  `broadcasts.*`)
- Antrean pekerjaan latar Hangfire (`Features/Jobs`): interface
  `IBackgroundJobService` (Hangfire di produksi via
  `HangfireBackgroundJobService` dengan storage PostgreSQL, inline di
  test via `InlineBackgroundJobService`), `BroadcastJob` (kirim satu
  penerima: idempotent, perbarui status + hitungan, broadcast jadi
  Completed bila tidak ada lagi Queued), dashboard `/hangfire`
  (hanya bila `Hangfire:Enabled = true`, hanya role Admin)
- AI agent dasar (`Features/AiAgent`): `IAiAgentService` +
  `HandleAiAutoReplyCommand` (AI susun balasan → kirim via provider
  dulu, baru simpan sebagai `Message` Sender Ai; handoff → matikan
  AI + status Pending + catatan internal; saklar darurat `Ai:Enabled`),
  `RuleBasedAiAgentService` (provider `rule`: sapaan, FAQ, katalog,
  slot WIB 09.00–21.00, handoff di luar cakupan),
  `SemanticKernelAiAgentService` + `TokoPlugin` (provider `openai`:
  tool `CariFaq`/`CariKatalog`/`CekSlot`, handoff via
  `HANDOFF: <alasan>`; gagal cepat bila `AI_API_KEY` kosong),
  `AiReplyJob` (jalankan balasan AI dari antrean supaya webhook
  tetap cepat), webhook masuk mengantrekan balasan AI untuk
  percakapan yang masih mode AI (webhook duplikat tidak memicu
  balasan kedua)
- Endpoint AI di `InboxController`: `POST /api/inbox/{id}/ai`
  (saklar AI per percakapan) dan `POST /api/inbox/{id}/handoff`
  (serahkan ke manusia), permission `ai.manage`
- Permission baru `templates.read`/`templates.manage`,
  `broadcasts.read`/`broadcasts.manage`, `faq.read`/`faq.manage`,
  `ai.manage`; role User (Agent) mendapat `templates.read`,
  `broadcasts.read`, `faq.read`, `ai.manage` (membuat
  template/FAQ/broadcast hanya Admin); seed 3 FAQ contoh (jam buka,
  cara memesan, pengiriman — wajib diganti pemilik usaha)
- Halaman web: `/templates` (daftar + cari, buat/ubah/hapus dengan
  placeholder), `/broadcasts` (buat dari template + label target,
  kirim, batalkan, detail status per kontak), saklar AI di `/inbox`
  (status AI per percakapan, tombol nyalakan/matikan AI, serahkan ke
  manusia, label "AI" pada pesan balasan AI) + tautan Template/
  Broadcast di navigasi halaman utama
- Dokumentasi: `docs/PANDUAN_TEMPLATE_BROADCAST_AI.md` baru
  (template, FAQ, broadcast, AI agent, konfigurasi, migrasi
  `Tahap6TemplateBroadcastAi`, uji manual, troubleshooting), README
  diperbarui ke status Tahap 6, ARSITEKTUR diperbarui (entitas,
  use case, job, AI, controller, halaman web Tahap 6)
- Test: renderer template, pencocokan FAQ, validator template
  (unit); broadcast (hanya opt-in + label, render per kontak,
  kirim → `Sent` + `Completed`, tanpa opt-in → 400, Agent → 403,
  kirim dua kali → 409) dan balasan otomatis AI (FAQ → balasan AI,
  di luar cakupan → handoff + AI mati + Pending + catatan, webhook
  duplikat → balasan sekali, saklar AI mati → tidak ada balasan
  berikutnya, handoff manual) dengan provider WhatsApp palsu
  (integration)

### Catatan — Tahap 6

- **Migrasi database untuk tabel baru belum dibuat** karena
  `dotnet ef` tidak tersedia di lingkungan ini. Bila migrasi
  `InitialCreate` belum dibuat, tabel baru ikut di dalamnya. Bila sudah
  dibuat, tambahkan migrasi baru:
  `dotnet ef migrations add Tahap6TemplateBroadcastAi --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`,
  lalu `dotnet ef database update` dengan argumen yang sama.
- **Build, test, dan `docker compose up` belum terverifikasi di lingkungan ini**
  — jalankan `dotnet build`, `dotnet test`, dan `docker compose up --build` di
  laptop, lalu uji template/broadcast/AI mengikuti
  `docs/PANDUAN_TEMPLATE_BROADCAST_AI.md`. Paket baru Tahap 6
  (`Hangfire.AspNetCore` 1.8.22, `Hangfire.PostgreSql` 1.20.13,
  `Microsoft.SemanticKernel` 1.82.0,
  `Microsoft.SemanticKernel.Connectors.OpenAI` 1.82.0) sudah diverifikasi
  ada di NuGet pada 2026-12-10 — jalankan `dotnet restore` dulu.
  Test integration memakai provider WhatsApp palsu dan job inline
  (`Hangfire:Enabled = false`) — **bukan** Hangfire + Meta asli.
- **Konfigurasi AI masih manual**: provider bawaan `rule` tanpa kunci
  API; bila memakai `openai`, isi `AI_API_KEY` di `.env` (dan
  `AI_BUSINESS_INFO` dengan info usahamu supaya jawaban AI benar).
  FAQ contoh dari seed wajib diganti dengan info usahamu sendiri.
- Broadcast v1 mengirim isi template sebagai pesan teks biasa —
  pengiriman template resmi Meta (`type=template`, di luar jendela
  24 jam) belum masuk v1; tautan bayar QRIS belum dikirim otomatis
  lewat WhatsApp (masuk iterasi berikutnya).
- AI v1 tidak membuat order / booking — hanya memberi info dari FAQ,
  katalog, dan slot. Di luar itu AI menyerahkan ke manusia.

## Tahap 5: Pembayaran QRIS Midtrans

Kerangka awal SapaBisnis, disiapkan 2026-12-08. Target rilis: **v1.0.0** (lihat roadmap di bawah).

### Ditambahkan — Tahap 5

- Entitas pembayaran: `Payment` (nomor order Midtrans unik
  `SB-xxxxxxxx-yyyyMMddHHmmss`, `TransactionId`, `PaymentType`
  `"qris"`, status mentah Midtrans, `GrossAmount`, `QrCodeUrl`) +
  konfigurasi EF Core dan `DbSet` di `IAppDbContext`
- Client Midtrans Core API (`IMidtransClient` /
  `MidtransClient`, HttpClient "midtrans"): charge QRIS
  (`POST /v2/charge`, auth Basic Server Key, sandbox
  `api.sandbox.midtrans.com` / produksi `api.midtrans.com`),
  URL gambar QR diambil dari action `generate-qr-code`;
  verifikasi `signature_key` notifikasi
  (SHA512 order_id + status_code + gross_amount + Server Key).
  Gagal cepat bila Server Key masih `CHANGE_ME`
- Konfigurasi `Midtrans` (Server Key, Client Key, IsProduction) di
  appsettings (placeholder saja), `.env.example`, dan docker-compose
- Use case Pembayaran (`Features/Payments`): buat charge QRIS untuk
  order (order lunas/dibatalkan ditolak 409; pembayaran pending yang
  masih ada dikembalikan lagi, tidak charge ganda), daftar pembayaran
  per order, detail pembayaran, proses notifikasi webhook
  (verifikasi signature 401 bila salah; settlement/capture →
  order Paid + booking terikat Paid + kartu deal pindah ke tahap
  "Lunas" dengan riwayat; notifikasi ganda idempotent)
- Endpoint `PaymentsController` (`api/payments`, JWT + permission
  `payments.*`): buat QRIS, daftar per order, detail. Siaran SignalR
  `PaymentCreated`/`PaymentUpdated`/`OrderUpdated` (via `InboxHub`)
- Webhook `MidtransWebhookController` (`POST /api/webhooks/midtrans`,
  tanpa JWT — keamanan lewat signature): 200 bila signature valid,
  401 bila signature salah, 200 dengan error bila order tidak
  dikenal (supaya Midtrans berhenti retry)
- Permission baru `payments.read`/`payments.manage`; role User
  (Agent) mendapat keduanya dari seed
- Halaman order web (`/orders`): tombol **Bayar QRIS** per order
  (hanya yang masih Created) menampilkan gambar QR + status
  pembayaran, tombol **Cek pembayaran** memuat pembayaran terakhir.
  Daftar diperbarui otomatis tiap 15 detik (client SignalR realtime
  menyusul)
- Dokumentasi: `docs/PANDUAN_PEMBAYARAN_QRIS.md` baru (endpoint,
  webhook + signature, cara kerja & batasan, konfigurasi sandbox
  Midtrans langkah demi langkah, migrasi `Tahap5Payments`, uji
  manual, troubleshooting), README diperbarui ke status Tahap 5,
  ARSITEKTUR diperbarui (entitas, use case, client, controller,
  halaman web Tahap 5)
- Test: validator pembayaran QRIS & notifikasi (unit); endpoint
  pembayaran (tanpa token 401, charge 201 + URL QR, charge kedua
  mengembalikan pembayaran yang sama) dan webhook (settlement
  melunasi order + pindah deal ke Lunas + webhook ganda aman, order
  lunas tidak bisa dibayar lagi 409, signature salah 401, order
  tidak dikenal 200 + error) dengan client Midtrans palsu
  (integration)

### Catatan — Tahap 5

- **Migrasi database untuk tabel baru belum dibuat** karena
  `dotnet ef` tidak tersedia di lingkungan ini. Bila migrasi
  `InitialCreate` belum dibuat, tabel baru ikut di dalamnya. Bila sudah
  dibuat, tambahkan migrasi baru:
  `dotnet ef migrations add Tahap5Payments --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`,
  lalu `dotnet ef database update` dengan argumen yang sama.
- **Build, test, dan `docker compose up` belum terverifikasi di lingkungan ini**
  — jalankan `dotnet build`, `dotnet test`, dan `docker compose up --build` di
  laptop, lalu uji bayar QRIS sandbox
  (lihat `docs/PANDUAN_PEMBAYARAN_QRIS.md`). Test integration memakai
  client Midtrans palsu — **bukan** Midtrans sandbox asli.
- **Konfigurasi Midtrans sandbox masih manual**: Server Key / Client
  Key sandbox di `.env` dan Notification URL
  `https://<domain>/api/webhooks/midtrans` di dashboard Midtrans.
  Tanpa webhook yang terdaftar, order tidak berubah jadi Paid walau
  pelanggan sudah membayar.
- Hanya QRIS yang didukung; tautan bayar belum dikirim otomatis lewat
  WhatsApp (masuk Tahap 6).

## Tahap 4: Katalog, Order & Booking

Kerangka awal SapaBisnis, disiapkan 2026-12-08. Target rilis: **v1.0.0** (lihat roadmap di bawah).

### Ditambahkan — Tahap 4

- Entitas katalog, order & booking: `CatalogItem` (nama, harga,
  deskripsi, kategori, status tersedia/habis — pengganti modul
  `Product` contoh dari fondasi, yang tetap ada sebagai contoh),
  `Order` + `OrderItem` (nama & harga disalin/snapshot dari katalog,
  total dihitung server), `Booking` (resource, rentang slot waktu,
  status Booked/Paid/Cancelled, kaitan opsional ke katalog & order) +
  konfigurasi EF Core dan `DbSet` di `IAppDbContext`
- Use case Katalog (`Features/Catalog`, MediatR + FluentValidation):
  daftar (cari nama/deskripsi, filter tersedia & kategori), detail,
  buat, ubah (termasuk tandai habis), hapus (soft delete)
- Use case Order (`Features/Orders`): buat dari chat (kontak +
  item katalog; total dihitung server dari harga katalog, item habis
  ditolak 409), daftar (filter kontak & status), detail + item,
  batalkan (hanya yang masih Created; yang sudah Paid tidak bisa)
- Use case Booking (`Features/Bookings`): buat slot dengan anti double
  booking — cek konflik dan simpan dalam satu transaksi Serializable
  (`IAppDbContext.BeginTransactionAsync`, diimplementasikan
  `AppDbContext`); slot bentrok ditolak 409; daftar (filter kontak,
  resource, status, tanggal), detail, batalkan (hanya yang masih
  Booked; slot yang dibatalkan tidak lagi menghalangi)
- Endpoint `CatalogController` (`api/catalog`, JWT + permission
  `catalog.*`), `OrdersController` (`api/orders`, JWT + permission
  `orders.*`), `BookingsController` (`api/bookings`, JWT + permission
  `bookings.*`). Siaran SignalR ke agent online:
  `CatalogItemChanged`, `OrderCreated`, `OrderUpdated`,
  `BookingCreated`, `BookingUpdated` (via `InboxHub`)
- Permission baru `catalog.read`/`catalog.manage`,
  `orders.read`/`orders.manage`, `bookings.read`/`bookings.manage`;
  role User (Agent) mendapat keenamnya dari seed
- Halaman katalog minimal di web Next.js (`/catalog`): daftar + cari,
  filter hanya tersedia, tambah item, tandai habis/tersedia, hapus.
  Halaman order & booking (`/orders`): pilih kontak, keranjang item
  katalog (hanya yang tersedia), buat order dengan total, daftar
  order; buat slot booking + daftar booking. Daftar diperbarui otomatis
  tiap 15 detik (client SignalR realtime menyusul)
- Dokumentasi: `docs/PANDUAN_KATALOG_ORDER_BOOKING.md` baru (endpoint,
  event SignalR, cara kerja & batasan anti double booking, migrasi
  `Tahap4CatalogOrderBooking`, uji manual, troubleshooting), README
  diperbarui ke status Tahap 4, ARSITEKTUR diperbarui (entitas, use
  case, controller, halaman web Tahap 4)
- Test: validator katalog, order & booking (unit); endpoint katalog
  (tandai habis), order (total dihitung server 45000, item habis 409,
  batalkan lalu batalkan lagi 409) dan booking (slot bentrok 409,
  resource lain boleh, batalkan lalu booking ulang boleh) (integration)

### Catatan — Tahap 4

- **Migrasi database untuk tabel baru belum dibuat** karena
  `dotnet ef` tidak tersedia di lingkungan ini. Bila migrasi
  `InitialCreate` belum dibuat, tabel baru ikut di dalamnya. Bila sudah
  dibuat, tambahkan migrasi baru:
  `dotnet ef migrations add Tahap4CatalogOrderBooking --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`,
  lalu `dotnet ef database update` dengan argumen yang sama.
- **Build, test, dan `docker compose up` belum terverifikasi di lingkungan ini**
  — jalankan `dotnet build`, `dotnet test`, dan `docker compose up --build` di
  laptop, lalu uji item habis, total order, dan double booking
  (lihat `docs/PANDUAN_KATALOG_ORDER_BOOKING.md`).
- Anti double booking bergantung pada transaksi Serializable —
  **tidak ada unique constraint database per jam**. Di database
  InMemory (test), transaksi bersifat no-op.
- Halaman katalog dan order & booking web masih memakai polling 15 detik — client SignalR
  realtime (`@microsoft/signalr`) belum dipasang.

## Tahap 3: Kontak & Pipeline

Kerangka awal SapaBisnis, disiapkan 2026-12-08. Target rilis: **v1.0.0** (lihat roadmap di bawah).

### Ditambahkan — Tahap 3

- Entitas pipeline: `PipelineStage` (label tahap bisa diganti,
  `SortOrder`), `Deal` (kartu per kontak: judul, nilai rupiah, catatan,
  `Position` dalam tahap), `DealStageHistory` (riwayat perpindahan kartu
  — nama tahap asal/tujuan ikut disimpan supaya tetap terbaca walau label
  diubah), `ContactLabel` (label menempel di kontak). `Contact` mendapat
  koleksi `Labels`/`Deals` + konfigurasi EF Core dan `DbSet` di
  `IAppDbContext`
- Seed tahap default toko online (Blueprint Bab 2): Lead – Order –
  Lunas – Terkirim, hanya bila belum ada tahap
- Use case Kontak (`Features/Contacts`, MediatR + FluentValidation):
  daftar (cari nama/nomor lewat `PaginationParams.Search`, filter label
  & opt-in broadcast), detail + riwayat chat per kontak + kartu deal-nya,
  buat (nomor dinormalisasi, duplikat 409), ubah (label replace-all,
  null = tidak diubah), hapus (soft delete kontak + deal +
  percakapannya)
- Use case Pipeline (`Features/Pipeline`): tahap CRUD + reorder (daftar
  harus berisi tepat semua tahap, hapus ditolak 409 bila masih berisi
  kartu), deal CRUD (posisi = terbesar + 1, riwayat dibuat sejak kartu
  dibuat), pindah tahap/susun ulang dalam satu `SaveChanges` + baris
  `DealStageHistory`, papan kanban lengkap + detail deal dengan riwayat
- Endpoint `ContactsController` (`api/contacts`, JWT + permission
  `contacts.*`) dan `PipelineController` (`api/pipeline`, JWT +
  permission `pipeline.*`): daftar, detail, buat, ubah, hapus, papan,
  reorder, pindah kartu. Siaran SignalR ke agent online:
  `ContactChanged`, `DealCreated`, `DealUpdated`, `DealMoved`,
  `PipelineStageChanged` (via `InboxHub`)
- Permission baru `contacts.read`/`contacts.manage` dan
  `pipeline.read`/`pipeline.manage`; role User (Agent) mendapat
  keempatnya dari seed
- Halaman kanban minimal di web Next.js (`/pipeline`): kolom per tahap
  + kartu deal, buat kartu, pindah kartu, buat tahap, detail + riwayat
  pindah tahap. Halaman kontak (`/contacts`): cari nama/nomor, filter
  label, detail + riwayat chat + kartu deal, buat/hapus kontak.
  Daftar diperbarui otomatis tiap 15 detik (client SignalR realtime
  menyusul)
- Dokumentasi: `docs/PANDUAN_KONTAK_PIPELINE.md` baru (endpoint, event
  SignalR, tahap default, migrasi `Tahap3Pipeline`, uji manual,
  troubleshooting), README diperbarui ke status Tahap 3, ARSITEKTUR
  diperbarui (entitas, use case, controller, halaman web Tahap 3)
- Test: validator kontak & pipeline (unit); endpoint kontak (duplikat
  409, cari + filter label, detail riwayat chat + deal, soft delete
  lalu detail 404) dan pipeline (papan tahap default seed, pindah kartu
  + riwayat, hapus tahap berisi kartu 409, reorder kolom) (integration)

### Catatan — Tahap 3

- **Migrasi database untuk tabel baru belum dibuat** karena
  `dotnet ef` tidak tersedia di lingkungan ini. Bila migrasi
  `InitialCreate` belum dibuat, tabel baru ikut di dalamnya. Bila sudah
  dibuat, tambahkan migrasi baru:
  `dotnet ef migrations add Tahap3Pipeline --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`,
  lalu `dotnet ef database update` dengan argumen yang sama.
- **Build, test, dan `docker compose up` belum terverifikasi di lingkungan ini**
  — jalankan `dotnet build`, `dotnet test`, dan `docker compose up --build` di
  laptop, lalu uji CRUD kontak, pindah kartu kanban, dan riwayat chat per
  kontak (lihat `docs/PANDUAN_KONTAK_PIPELINE.md`).
- Halaman kanban dan kontak web masih memakai polling 15 detik — client SignalR
  realtime (`@microsoft/signalr`) belum dipasang.

## Tahap 2: Inbox Tim

Kerangka awal SapaBisnis, disiapkan 2026-12-08. Target rilis: **v1.0.0** (lihat roadmap di bawah).

### Ditambahkan — Tahap 2

- Entitas inbox: `Conversation` mendapat `AssignedAgentId` + `AssignedAt`
  dan koleksi `Labels`/`Notes`; `Message` mendapat `SentByUserId` (agent
  pengirim balasan). Entitas baru `ConversationLabel` dan
  `ConversationNote` (AuditableEntity, soft delete) + konfigurasi EF Core
  dan `DbSet` di `IAppDbContext`
- Use case inbox (`Features/Inbox`, MediatR + FluentValidation): daftar
  percakapan (filter status Open/Pending/Resolved, cari nama/nomor),
  detail + riwayat pesan (membaca menandai pesan masuk sudah dibaca),
  balas, assign/lepas agent, ubah status, tambah label (anti duplikat),
  dan catatan internal (tidak dikirim ke pelanggan)
- Balas pesan lewat `IWhatsAppProvider` aktif: provider gagal (502)
  berarti balasan tidak disimpan; balas percakapan Resolved membukanya
  lagi menjadi Open; pengirim balasan dicatat di `SentByUserId`
- Endpoint `InboxController` (`api/inbox`, JWT + permission `inbox.*`):
  daftar, detail, balas, assign, status, label, catatan. Siaran SignalR
  ke agent online: `MessageSent`, `ConversationAssigned`,
  `ConversationStatusChanged`, `ConversationLabelAdded`,
  `ConversationNoteAdded`. `InboxHub` kini `[Authorize]` supaya catatan
  internal tidak sampai ke client anonim
- Permission baru `inbox.read`/`inbox.reply`/`inbox.assign`/`inbox.manage`;
  role User (Agent) mendapat keempatnya dari seed
- Halaman inbox minimal di web Next.js (`/inbox`): daftar + filter status,
  detail + riwayat pesan, kirim balasan, ambil/lepas assign, ubah status,
  tambah label, catatan internal. Login kini menyimpan token dan
  mengarahkan ke `/inbox`. Daftar diperbarui otomatis tiap 15 detik
  (client SignalR realtime menyusul)
- Dokumentasi: `docs/PANDUAN_INBOX.md` baru (endpoint, event SignalR,
  aturan balasan, uji dua agent bergantian, migrasi, troubleshooting),
  README diperbarui ke status Tahap 2
- Test: validator inbox (unit); endpoint daftar/detail/assign/status/
  label/catatan, balas kosong 400, balas saat provider menolak 502 tanpa
  menyimpan (integration); balasan tersimpan + bukti Tahap 2 — dua akun
  agent bergantian menangani satu percakapan (integration, provider palsu)

### Catatan — Tahap 2

- **Migrasi database untuk tabel/field baru belum dibuat** karena
  `dotnet ef` tidak tersedia di lingkungan ini. Bila migrasi
  `InitialCreate` belum dibuat, tabel baru ikut di dalamnya. Bila sudah
  dibuat, tambahkan migrasi baru:
  `dotnet ef migrations add Tahap2Inbox --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`,
  lalu `dotnet ef database update` dengan argumen yang sama.
- **Build, test, dan `docker compose up` belum terverifikasi di lingkungan ini**
  — jalankan `dotnet build`, `dotnet test`, dan `docker compose up --build` di
  laptop, lalu uji dua agent bergantian menangani satu percakapan
  (lihat `docs/PANDUAN_INBOX.md`).
- Halaman inbox web masih memakai polling 15 detik — client SignalR
  realtime (`@microsoft/signalr`) belum dipasang.

### Ditambahkan — Tahap 1

- Entitas WhatsApp: `Contact` (nomor unik, opt-in broadcast), `Conversation`
  (status Open/Pending/Resolved), dan `Message` (arah, pengirim, tipe,
  `ExternalId` untuk dedupe) + konfigurasi EF Core dan `DbSet` di `IAppDbContext`
- `IWhatsAppProvider` dengan dua implementasi di balik satu interface:
  Meta Cloud API (`CloudWhatsAppProvider`, Graph API v21.0) dan Evolution API
  (`EvolutionWhatsAppProvider`, `POST message/sendText/{instance}`).
  Pemilihan provider dari konfigurasi `WhatsApp:Provider` (`cloud`/`evolution`),
  gagal cepat bila provider tidak dikenal atau token belum diisi
- Webhook penerima pesan masuk: `GET /api/webhooks/whatsapp` (verifikasi token
  Meta), `POST /api/webhooks/whatsapp/cloud` (payload Cloud API), dan
  `POST /api/webhooks/whatsapp/evolution` (event `messages.upsert`).
  Pesan disimpan lewat `ProcessIncomingWhatsAppMessageCommand` (MediatR):
  Contact + Conversation dicari/dibuat, pesan didedupe berdasarkan ID provider
- SignalR `InboxHub` (`/hubs/inbox`): setiap pesan masuk disiarkan sebagai
  event `MessageReceived` ke semua client yang terhubung — fondasi inbox
  realtime (UI inbox dan balasan menyusul Tahap 2)
- Konfigurasi: section `WhatsApp` di `appsettings.json`, variabel
  `WHATSAPP_*`/`EVOLUTION_*` di `.env.example` dan `docker-compose.yml`
  (service `api`), tanpa secret asli
- Dokumentasi: `docs/PANDUAN_WHATSAPP.md` baru (kedua mode, webhook,
  troubleshooting), README diperbarui ke status Tahap 1
- Test: verifikasi webhook, pesan Cloud + Evolution tersimpan, dedupe,
  pemilihan provider, dan normalisasi nomor (lihat catatan di bawah)

### Catatan — Tahap 1

- **Migrasi database untuk tabel baru belum dibuat** karena `dotnet ef` tidak
  tersedia di lingkungan ini. Bila migrasi `InitialCreate` belum dibuat, tabel
  baru ikut di dalamnya. Bila sudah dibuat, tambahkan migrasi baru:
  `dotnet ef migrations add Tahap1WhatsApp --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api`,
  lalu `dotnet ef database update` dengan argumen yang sama.
- **Build, test, dan `docker compose up` belum terverifikasi di lingkungan ini**
  — jalankan `dotnet build`, `dotnet test`, dan `docker compose up --build` di
  laptop, lalu uji kirim pesan dari nomor uji (lihat `docs/PANDUAN_WHATSAPP.md`).
- Pesan media baru disimpan sebagai placeholder (`[Pesan image]` dan
  sejenisnya). Verifikasi signature webhook `X-Hub-Signature-256` masuk
  hardening Tahap 7. Balasan pesan dari aplikasi menyusul Tahap 2.

### Ditambahkan — Tahap 0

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
