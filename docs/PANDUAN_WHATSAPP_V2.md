# Panduan WhatsApp v2 (NestJS) — SapaBisnis Tahap 1

Panduan menghubungkan nomor WhatsApp ke edisi TypeScript (`apps/api-nest/`)
agar pesan masuk tersimpan di database dan disiarkan realtime ke inbox.
Perilaku dan nama environment sama dengan v1, lihat
[PANDUAN_WHATSAPP.md](PANDUAN_WHATSAPP.md) untuk cara menyiapkan aplikasi
Meta dan instance Evolution. Dokumen ini hanya mencatat yang khusus v2.
UI inbox untuk membaca/membalas menyusul di Tahap 2 v2.

## Cara kerja

```text
Pelanggan kirim chat
  → Meta Cloud API / Evolution API
  → POST /api/webhooks/whatsapp/cloud  atau  /api/webhooks/whatsapp/evolution
  → job antrean BullMQ "whatsapp-inbound" (webhook langsung jawab 200)
  → worker: Contact + Conversation dicari/dibuat, Message disimpan,
    duplikat ExternalId ditolak
  → WebSocket event "MessageReceived" ke agent online (namespace /hubs/inbox)
```

Beda dengan v1: penyimpanan tidak lagi sinkron di webhook, melainkan lewat
antrean BullMQ + Redis, supaya webhook menjawab cepat dan retry
Meta/Evolution tidak menumpuk. Balasan `received` dari webhook berarti
jumlah pesan yang diantrekan.

Pilih provider lewat `WHATSAPP_PROVIDER` di `.env` (`cloud` atau
`evolution`). Keduanya ada di balik `IWhatsAppProvider`
(`apps/api-nest/src/modules/whatsapp/providers/`). Bila token provider
aktif kosong atau masih `CHANGE_ME`, API gagal start dengan pesan yang
jelas (fail fast), sama seperti v1.

## Konfigurasi

Nama env sama persis dengan v1, `.env` yang sama bisa dipakai kedua edisi:

```bash
WHATSAPP_PROVIDER=cloud
WHATSAPP_CLOUD_TOKEN=CHANGE_ME
WHATSAPP_CLOUD_PHONE_NUMBER_ID=
WHATSAPP_CLOUD_VERIFY_TOKEN=CHANGE_ME
WHATSAPP_CLOUD_APP_SECRET=
EVOLUTION_API_KEY=CHANGE_ME
EVOLUTION_URL=http://evolution:8080
EVOLUTION_INSTANCE=default
```

Untuk menjalankan lokal tanpa Docker, salin
`apps/api-nest/.env.example` menjadi `apps/api-nest/.env` lalu isi nilainya.
Jangan commit `.env` yang asli.

## Endpoint webhook

| Endpoint | Dipakai oleh |
|---|---|
| `GET /api/webhooks/whatsapp` | Verifikasi Meta (`hub.mode`, `hub.verify_token`, `hub.challenge`) |
| `POST /api/webhooks/whatsapp/cloud` | Pesan masuk Meta Cloud API |
| `POST /api/webhooks/whatsapp` | Alias POST Cloud (Meta memakai Callback URL yang sama untuk GET dan POST) |
| `POST /api/webhooks/whatsapp/evolution` | Event `messages.upsert` Evolution API |

Semua endpoint webhook tanpa JWT (Meta/Evolution tidak membawa token
pengguna) dan tanpa rate limit. API harus bisa diakses publik lewat HTTPS
untuk Meta (di lokal pakai ngrok / Cloudflare Tunnel), Callback URL
`https://domainmu/api/webhooks/whatsapp`, subscribe field `messages`.

Untuk Evolution, isi Webhook URL instance ke
`http://api:8080/api/webhooks/whatsapp/evolution` dari dalam jaringan
Docker (sesuaikan port dengan compose yang dipakai) dan aktifkan event
`messages.upsert`. Pesan dari nomor sendiri (`fromMe`) diabaikan.

## Verifikasi signature webhook

Webhook Cloud memverifikasi header `X-Hub-Signature-256`, yaitu `sha256=`
ditambah hex HMAC-SHA256 (App Secret, isi body mentah), sebelum payload
dibaca:

- Signature benar: pesan diantrekan seperti biasa.
- Signature salah atau header hilang: **403** dan payload diabaikan.
- `WHATSAPP_CLOUD_APP_SECRET` belum dikonfigurasi: verifikasi dimatikan,
  webhook tetap menerima pesan, tapi API mencatat warning di log. Ini
  hanya untuk development, **jangan kosong di produksi**.

Cara mengambil App Secret sama dengan v1: Meta for Developers, aplikasi
WhatsApp, Settings, Basic. Webhook Evolution tidak memakai signature ini.

## Realtime inbox

Gateway WebSocket (Socket.IO) di namespace `/hubs/inbox`, padanan SignalR
InboxHub v1. Hanya untuk tim yang sudah login: client wajib mengirim
access token JWT saat handshake, lewat `auth: { token }` atau query
`access_token`. Koneksi tanpa token valid langsung diputus.

Event dari server: `MessageReceived` dengan payload percakapan, pesan,
nomor, nama kontak, isi, jenis, waktu, dan `isNew` (false bila duplikat
webhook). Client bisa bergabung ke grup per percakapan dengan mengirim
event `JoinConversation` / `LeaveConversation` berisi id percakapan.

## Uji manual

1. Jalankan API + PostgreSQL + Redis, terapkan migrasi
   (`npx prisma migrate deploy` di `apps/api-nest/`), isi konfigurasi
   WhatsApp, lalu start API.
2. Kirim pesan dari nomor pribadi ke nomor bisnis.
3. Cek tabel `messages`: satu baris `direction = In` dengan
   `provider = cloud` (atau `evolution`), plus `contacts` dan
   `conversations` terisi.
4. Panggil webhook dua kali dengan `id` pesan yang sama: pesan hanya
   tersimpan sekali (dedupe `external_id`).
5. Uji negatif signature: POST palsu ke
   `POST /api/webhooks/whatsapp/cloud` tanpa header signature saat App
   Secret terisi harus dibalas 403.

Pesan media (gambar/audio/dokumen) disimpan sebagai placeholder
`[Pesan image]` dan sejenisnya, isi medianya belum diunduh, sama seperti
v1. Membalas pesan dari aplikasi menyusul di Tahap 2 v2 (inbox tim),
memakai `IWhatsAppProvider.sendTextMessage` yang sudah tersedia.

## Troubleshooting

| Gejala | Kemungkinan penyebab |
|---|---|
| Verify di Meta gagal (403) | `WHATSAPP_CLOUD_VERIFY_TOKEN` tidak sama dengan yang diisi di Meta, atau API belum restart setelah ubah `.env` |
| API gagal start, pesan token belum diisi | Provider aktif di `WHATSAPP_PROVIDER` tokennya kosong atau masih `CHANGE_ME` (fail fast) |
| Pesan tidak tersimpan | Cek log worker antrean `whatsapp-inbound` dan koneksi Redis/PostgreSQL |
| Pesan ganda | Webhook terpanggil dua kali dengan `id` berbeda (bukan retry), cek `external_id` di tabel `messages` |
| Evolution tidak kirim webhook | Event `messages.upsert` belum diaktifkan di instance, atau Webhook URL salah |
