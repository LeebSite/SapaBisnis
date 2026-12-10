# Panduan Template, Broadcast & AI Agent — SapaBisnis (Tahap 6)

Tahap 6 menambah tiga hal ke SapaBisnis: **template pesan** (isi pesan yang
dipakai ulang), **broadcast** (kirim satu template ke banyak kontak opt-in
lewat antrean Hangfire), dan **AI agent dasar** (menjawab FAQ, katalog, dan
slot booking — lalu menyerahkan ke manusia bila di luar cakupannya).

## Template pesan

Template adalah isi pesan yang disimpan sekali dan dipakai ulang — untuk
broadcast maupun balasan cepat.

| Endpoint | Keterangan |
|---|---|
| `GET /api/templates` | Daftar template. `?search=` cari nama/isi, `?activeOnly=true` hanya aktif, `?category=marketing\|utility` filter kategori |
| `GET /api/templates/{id}` | Detail satu template |
| `POST /api/templates` | Buat template (hanya Admin, permission `templates.manage`) |
| `PUT /api/templates/{id}` | Ubah template (hanya Admin) |
| `DELETE /api/templates/{id}` | Hapus template / soft delete (hanya Admin) |

Isi template mendukung placeholder:

| Placeholder | Diganti dengan |
|---|---|
| `{{nama}}` | Nama kontak, atau "Pelanggan" bila kosong |
| `{{nomor}}` | Nomor WhatsApp kontak |

Kategori template: `utility` (info/order) atau `marketing` (promo).
`MetaTemplateName` diisi bila template ini sudah disetujui Meta untuk pesan
template resmi (di luar jendela 24 jam). Pengiriman v1 memakai isi `Body`
sebagai pesan teks biasa — pengiriman template resmi Meta
(`type=template`) masuk iterasi berikutnya, bukan v1.

Nama template harus unik. Template yang masih dipakai broadcast draft
tidak bisa dihapus — batalkan dulu broadcast-nya.

Halaman web: `http://localhost:3000/templates` (buat/ubah/hapus + cari).

## FAQ toko (sumber jawaban AI)

FAQ adalah dokumen pertanyaan-jawaban toko yang menjadi sumber jawaban AI.

| Endpoint | Keterangan |
|---|---|
| `GET /api/faqs` | Daftar FAQ. `?search=` cari, `?activeOnly=true` hanya aktif |
| `GET /api/faqs/{id}` | Detail satu FAQ |
| `POST /api/faqs` | Buat FAQ (hanya Admin, permission `faq.manage`) |
| `PUT /api/faqs/{id}` | Ubah FAQ (hanya Admin) |
| `DELETE /api/faqs/{id}` | Hapus FAQ / soft delete (hanya Admin) |

`Keywords` berisi kata kunci tambahan yang dipisah koma, mis.
"jam buka, operasional". AI mencocokkan pesan pelanggan dengan pertanyaan
+ keywords (lihat `FaqMatcher`): skor dihitung dari kata isi yang sama,
ditambah 2 bila ada frasa keyword yang muncul utuh. Skor minimal 2 —
di bawah itu AI tidak boleh menjawab dari FAQ (harus handoff), supaya AI
tidak mengarang jawaban dari satu kata yang kebetulan sama.

Tiga FAQ contoh ikut di-seed saat pertama jalan (jam buka, cara memesan,
pengiriman). **Isinya contoh umum — ganti dengan info usahamu sendiri**
di halaman FAQ atau lewat API sebelum AI dipakai melayani pelanggan.

## Broadcast

Broadcast mengirim satu template aktif ke kontak-kontak yang **opt-in**
(`Contact.OptInBroadcast = true`), boleh disaring per label kontak.

| Endpoint | Keterangan |
|---|---|
| `GET /api/broadcasts` | Daftar broadcast. `?status=Draft\|Sending\|Completed\|Cancelled` |
| `GET /api/broadcasts/{id}` | Detail + status kirim per kontak |
| `POST /api/broadcasts` | Buat broadcast draft dari template aktif (hanya Admin, permission `broadcasts.manage`) |
| `POST /api/broadcasts/{id}/send` | Mulai kirim draft lewat antrean Hangfire (hanya Admin) |
| `POST /api/broadcasts/{id}/cancel` | Batalkan broadcast draft (hanya Admin) |

Alur:

1. Buat broadcast: pilih template aktif + label target (kosong = semua
   kontak opt-in). Isi pesan di-render per kontak saat itu juga
   (`{{nama}}`/`{{nomor}}` diganti), dan penerima disimpan dengan status
   `Queued`. Broadcast dibuat sebagai `Draft` — belum mengirim apa-apa.
2. Tekan **Kirim**: status jadi `Sending`, setiap penerima diantrekan ke
   Hangfire dengan jeda antar pesan sesuai `Broadcast:MessagesPerMinute`
   (bawaan 20 pesan/menit).
3. Job Hangfire mengirim satu penerima per eksekusi. Berhasil → `Sent`,
   gagal (mis. token ditolak, nomor di luar jendela 24 jam) → `Failed`
   beserta pesan errornya. Bila tidak ada lagi penerima `Queued`,
   broadcast jadi `Completed`.
4. Broadcast yang sama tidak bisa dikirim dua kali (kirim ulang → 409).

Aturan anti-spam v1 (Blueprint Bab 5): hanya kontak opt-in, laju kirim
dibatasi, dan mode Evolution API diberi peringatan risiko pembatasan nomor
di `docs/PANDUAN_WHATSAPP.md`. Jangan naikkan `MessagesPerMinute` jauh
di atas 20 tanpa memahami aturan template Meta.

Batas penerima per broadcast: `Broadcast:MaxRecipientsPerBroadcast`
(bawaan 500). Bila target melebihi batas, buat broadcast ditolak 400 —
persempit dengan label target.

Halaman web: `http://localhost:3000/broadcasts` (buat, kirim, batalkan,
detail per penerima; status diperbarui otomatis tiap 15 detik selama
masih `Sending`).

Dashboard antrean Hangfire: `http://localhost:5000/hangfire` — hanya
untuk akun role Admin yang sudah login.

## AI agent dasar

AI membalas pesan masuk secara otomatis **bila percakapan masih mode AI**
(`Conversation.AiEnabled = true`, bawaan untuk percakapan baru).

Alur (Blueprint Bab 7): pesan masuk disimpan webhook → balasan AI
diantrekan sebagai job latar (supaya webhook tetap cepat) → AI menyusun
balasan → pesan dikirim dulu lewat provider → hanya bila terkirim, pesan
disimpan sebagai `Message` arah keluar (`Sender = Ai`).

AI menjawab dari tiga sumber saja, berurutan:

1. **Minta manusia** ("admin", "manusia", "customer service", "operator",
   "sambungkan") → handoff.
2. **Sapaan singkat** ("halo", "selamat pagi") → sambutan + tawaran bantuan.
3. **FAQ toko** (cocok → jawaban FAQ dikirim apa adanya).
4. **Katalog & harga** ("harga", "menu", nama produk) → daftar item
   tersedia (maksimal 5) atau detail satu item; item habis dijawab habis.
5. **Slot booking** ("slot", "booking", "jadwal", "kosong") → slot kosong
   09.00–21.00 WIB pada tanggal yang disebut ("hari ini", "besok",
   "lusa", atau dd/mm/yyyy).
6. **Di luar ketiganya** → handoff.

Handoff berarti: AI mengirim pesan "Baik, saya sambungkan ke admin kami
ya…", mode AI percakapan dimatikan (`AiEnabled = false`), status jadi
`Pending` bila masih `Open`, dan catatan internal "AI menyerahkan ke
manusia: …" ditambahkan supaya agent tahu kenapa AI menyerahkan.

### Dua provider AI

| Provider | Cara kerja | Kapan dipakai |
|---|---|---|
| `rule` (bawaan) | Aturan deterministik di `RuleBasedAiAgentService`: FAQ + katalog + slot dari database, tanpa kunci API, tanpa biaya | Bawaan. Jawaban bisa diprediksi; cocok untuk kebanyakan UMKM |
| `openai` | Semantic Kernel + OpenAI (`SemanticKernelAiAgentService`): model memanggil tool toko (`CariFaq`, `CariKatalog`, `CekSlot`) dan harus menjawab `HANDOFF: <alasan>` bila di luar cakupan | Bila ingin jawaban yang lebih luwes (tetap dibatasi tool toko). Butuh `AI_API_KEY` |

Pilih lewat konfigurasi `Ai:Provider`. Provider `openai` gagal cepat
saat startup bila `AI_API_KEY` kosong.

### Saklar AI

| Saklar | Cara |
|---|---|
| Per percakapan | Halaman inbox: tombol **Matikan AI** / **Nyalakan AI**, atau **Serahkan ke manusia** (handoff manual). Endpoint `POST /api/inbox/{id}/ai` (`{"aiEnabled": false}`) dan `POST /api/inbox/{id}/handoff` (`{"reason": "..."}`), permission `ai.manage` |
| Darurat (semua percakapan) | `Ai:Enabled = false` di konfigurasi / `AI_ENABLED=false` di `.env`. AI tidak membalas sama sekali |

Percakapan yang sudah Resolved tidak dibuka lagi oleh AI — balasan AI
hanya jalan untuk pesan masuk baru di percakapan yang masih mode AI.

### Batasan AI v1

- AI tidak membuat order / booking — ia hanya memberi info. Order dan
  booking tetap dibuat agent dari halaman `/orders`.
- AI tidak menjawab di luar FAQ + katalog + slot. Bila FAQ belum diisi
  dengan info usaha yang benar, AI akan sering handoff — itu sengaja.
- Provider `openai` butuh kunci API berbayar (biaya token ditanggung
  pemilik, lihat Blueprint Bab 3). Provider `rule` gratis selamanya.
- Webhook yang dikirim ulang Meta (duplikat) tidak memicu balasan AI
  kedua — dedupe di `ProcessIncomingWhatsAppMessageCommand` menandai
  pesan lama (`IsNew = false`).

## Konfigurasi

Tambahkan ke `.env` (lihat `.env.example`):

```env
# AI — "rule" (bawaan) atau "openai" (butuh AI_API_KEY)
AI_ENABLED=true
AI_PROVIDER=rule
AI_API_KEY=
AI_MODEL=gpt-4o-mini
AI_ENDPOINT=
AI_MAX_REPLY_LENGTH=1000
AI_BUSINESS_NAME=
AI_BUSINESS_INFO=

# Broadcast
BROADCAST_MESSAGES_PER_MINUTE=20
BROADCAST_MAX_RECIPIENTS=500

# Hangfire — "false" hanya untuk integration test
HANGFIRE_ENABLED=true
```

Di `appsettings.json` nilainya ada di section `Ai`, `Broadcast`, dan
`Hangfire` (tanpa secret asli — semua kunci lewat environment).

## Migrasi

Entitas baru Tahap 6: `MessageTemplate`, `Broadcast`,
`BroadcastRecipient`, `FaqDocument`, plus kolom `Conversation.AiEnabled`.

- Bila migrasi `InitialCreate` belum dibuat, tabel baru ikut di dalamnya.
- Bila sudah dibuat, tambahkan migrasi baru:

```bash
dotnet ef migrations add Tahap6TemplateBroadcastAi --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef database update --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
```

## Uji manual

1. `docker compose up --build`, buka `http://localhost:3000/templates`,
   buat template "Promo uji" berisi `Halo {{nama}}, ada promo!`
   (kategori `marketing`).
2. Buka `http://localhost:3000/contacts`, buat 2 kontak opt-in
   (centang opt-in broadcast) dan 1 kontak tidak opt-in.
3. Buka `http://localhost:3000/broadcasts`, buat broadcast dari template
   tadi (tanpa label) → total penerima harus 2, bukan 3. Buka detail →
   isi pesan masing-masing sudah berisi nama kontaknya.
4. Tekan **Kirim** → dalam beberapa detik status penerima jadi `Sent`
   (bila nomor WhatsApp terhubung) dan broadcast jadi `Completed`.
   Bila provider belum dikonfigurasi, penerima jadi `Failed` beserta
   pesan errornya — itu bukti pencatatan per kontak jalan.
5. Kirim pesan WhatsApp "Jam berapa toko buka?" ke nomor usaha → AI
   membalas dari FAQ contoh. Kirim "Berapa gaji karyawan toko?" → AI
   mengirim pesan handoff, dan di inbox percakapan jadi `Pending`
   dengan AI mati.
6. Di inbox, nyalakan lagi AI untuk percakapan itu, lalu kirim "halo" →
   AI menyapa.

## Test otomatis

- Unit: `TemplateRendererTests` (placeholder), `FaqMatcherTests`
  (cocok/tidak cocok/ambang skor), `TemplateValidatorTests` (kategori).
- Integration (provider WhatsApp palsu): `BroadcastTests` (hanya
  opt-in + label, render per kontak, kirim → `Sent` + `Completed`,
  tanpa opt-in → 400, Agent → 403, kirim dua kali → 409) dan
  `AiAutoReplyTests` (FAQ → balasan AI, di luar cakupan → handoff +
  AI mati + Pending + catatan, webhook duplikat → balasan sekali,
  saklar AI mati → tidak ada balasan berikutnya, handoff manual).

Jalankan: `dotnet test` (lihat catatan verifikasi di bawah).

## Catatan verifikasi

- **Build, test, dan `docker compose up` belum terverifikasi di
  lingkungan ini** — jalankan `dotnet build`, `dotnet test`, dan
  `docker compose up --build` di laptop.
  (`dotnet ef` tidak tersedia di lingkungan ini.)
- **Perhatian**: paket baru Tahap 6 (`Hangfire.AspNetCore` 1.8.22,
  `Hangfire.PostgreSql` 1.20.13, `Microsoft.SemanticKernel` 1.82.0,
  `Microsoft.SemanticKernel.Connectors.OpenAI` 1.82.0) harus di-restore
  dulu (`dotnet restore`); versinya sudah diverifikasi ada di NuGet
  pada 2026-12-10.
- Integration test memakai provider WhatsApp palsu dan job inline
  (`Hangfire:Enabled = false`) — **bukan** Hangfire + Meta asli.
  Antrean Hangfire produksi (PostgreSQL + dashboard `/hangfire`)
  hanya teruji lewat `docker compose up` di laptop.

## Troubleshooting

| Gejala | Kemungkinan penyebab |
|---|---|
| Broadcast macet di `Sending` | Server Hangfire tidak jalan (cek log API: `Hangfire:Enabled` harus `true` di produksi; dashboard `/hangfire` menampilkan job yang gagal) |
| Semua penerima `Failed` | Provider WhatsApp belum dikonfigurasi / token ditolak / nomor di luar jendela 24 jam (cek `ErrorMessage` per penerima di detail broadcast) |
| AI tidak membalas | Cek `Ai:Enabled` (harus `true`), `AiEnabled` percakapan (tombol di inbox), dan log API. Bila provider `openai`, cek `AI_API_KEY` |
| AI menjawab ngawur / di luar FAQ | Provider `rule` tidak pernah mengarang — pastikan tidak ada FAQ yang jawabannya salah. Provider `openai`: periksa prompt sistem di `SemanticKernelAiAgentService` |
| Template tidak muncul di pilihan broadcast | Template harus `IsActive = true` |
