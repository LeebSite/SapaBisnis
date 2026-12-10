# Panduan WhatsApp — SapaBisnis (Tahap 1)

Panduan menghubungkan nomor WhatsApp agar pesan masuk tersimpan di database
dan disiarkan realtime ke inbox (SignalR). UI inbox untuk membaca/membalas
menyusul di Tahap 2 — di Tahap 1, pesan bisa dicek lewat database atau log.

## Cara kerja

```text
Pelanggan kirim chat
  → Meta Cloud API / Evolution API
  → POST /api/webhooks/whatsapp/cloud  atau  /api/webhooks/whatsapp/evolution
  → Contact + Conversation dicari/dibuat, Message disimpan
  → SignalR "MessageReceived" ke semua agent yang online (hub /hubs/inbox)
```

Pilih provider lewat `WHATSAPP_PROVIDER` di `.env` (`cloud` atau `evolution`).
Ganti provider tidak mengubah modul lain — keduanya ada di balik
`IWhatsAppProvider` (`src/SapaBisnis.Application/Common/Interfaces/`).

## Mode 1 — Meta WhatsApp Cloud API (utama, resmi)

### 1. Siapkan aplikasi Meta

1. Buka [Meta for Developers](https://developers.facebook.com/), buat aplikasi
   tipe **Business**, tambahkan produk **WhatsApp**.
2. Di menu WhatsApp → API Setup, catat **Phone number ID** dan buat
   **Access Token** sementara (untuk produksi pakai System User token permanen).
3. Daftarkan **nomor bisnis khusus** — jangan pakai nomor WhatsApp pribadi.

### 2. Isi konfigurasi

```bash
WHATSAPP_PROVIDER=cloud
WHATSAPP_CLOUD_TOKEN=<token dari Meta>
WHATSAPP_CLOUD_PHONE_NUMBER_ID=<phone number id>
WHATSAPP_CLOUD_VERIFY_TOKEN=<token verifikasi bebas, mis. kata acak>
```

### 3. Daftarkan webhook

API harus bisa diakses publik lewat **HTTPS** (di lokal pakai ngrok / Cloudflare Tunnel):

```text
https://domainmu/api/webhooks/whatsapp
```

Di Meta for Developers → WhatsApp → Configuration → Webhook:

- **Callback URL:** `https://domainmu/api/webhooks/whatsapp`
- **Verify token:** sama persis dengan `WHATSAPP_CLOUD_VERIFY_TOKEN`
- Klik **Verify and save** — API menjawab `hub.challenge` bila token cocok.
- Subscribe field **`messages`** (wajib). Field `message_template_status_update`
  dan `phone_number_name_update` boleh ditambah, tapi diabaikan Tahap 1.

### 4. Uji

1. Kirim pesan dari nomor pribadi ke nomor bisnis.
2. Cek tabel `Messages` di database — harus ada satu baris `Direction = In`
   dengan `Provider = "cloud"`, plus `Contacts` dan `Conversations` terisi.
3. Kirim pesan yang sama dua kali dari Meta (atau panggil webhook dua kali
   dengan `id` yang sama) — pesan hanya tersimpan sekali (dedupe `ExternalId`).

### Biaya dan batasan

- Pesan di dalam jendela 24 jam setelah pelanggan chat (service) mengikuti
  kuota gratis Meta; pesan marketing / di luar jendela butuh template
  yang disetujui Meta dan berbayar per pesan terkirim.
- **Tarif berubah mengikuti kebijakan Meta** — selalu cek halaman tarif resmi
  Meta, jangan pakai angka dari dokumen ini sebagai patokan.

## Mode 2 — Evolution API / WAHA (scan QR, untuk UMKM kecil)

### 1. Jalankan service Evolution

Service `evolution` sudah ada di `docker-compose.yml`. Jalankan seperti biasa:

```bash
docker compose up --build
```

### 2. Scan QR dan buat instance

1. Buka `http://localhost:8082` (Evolution API Manager).
2. Buat instance bernama **`default`** (atau isi `EVOLUTION_INSTANCE` dengan
   nama lain), lalu scan QR dengan nomor WhatsApp yang sudah dipakai pelanggan.
3. Di pengaturan instance, isi **Webhook URL**:

```text
http://api:8080/api/webhooks/whatsapp/evolution
```

(dari dalam jaringan Docker; dari luar Docker: `http://localhost:5000/api/webhooks/whatsapp/evolution`)
dan aktifkan event **`messages.upsert`**.

### 3. Isi konfigurasi

```bash
WHATSAPP_PROVIDER=evolution
EVOLUTION_API_KEY=<AUTHENTICATION_API_KEY service evolution>
EVOLUTION_URL=http://evolution:8080
EVOLUTION_INSTANCE=default
```

### 4. Uji

Sama seperti Mode 1: kirim pesan ke nomor yang di-scan, lalu cek tabel
`Messages` (`Provider = "evolution"`).

### ⚠️ Peringatan risiko

Mode ini **tidak resmi dan melanggar ketentuan WhatsApp**. Nomor bisa dibatasi
bila kirim agresif, broadcast massal, atau dilaporkan pengguna. Pakai untuk
demo, pengembangan, atau volume kecil — pindah ke Cloud API sebelum naik
produksi. Broadcast di SapaBisnis hanya ke kontak yang opt-in (Tahap 6).

## Endpoint webhook

| Endpoint | Dipakai oleh |
|---|---|
| `GET /api/webhooks/whatsapp` | Verifikasi Meta (`hub.mode`, `hub.verify_token`, `hub.challenge`) |
| `POST /api/webhooks/whatsapp/cloud` | Pesan masuk Meta Cloud API |
| `POST /api/webhooks/whatsapp/evolution` | Event `messages.upsert` Evolution API |

Semua endpoint webhook **tanpa JWT** (Meta/Evolution tidak membawa token
pengguna). Webhook selalu menjawab 200 bila payload terbaca — Meta mengirim
ulang bila responsnya bukan 2xx.

## Verifikasi signature webhook (Tahap 7)

Tanpa verifikasi signature, siapa pun yang tahu URL webhook bisa
mengirim payload palsu dan membuat pesan masuk fiktif. Sejak Tahap 7,
webhook Cloud memverifikasi header `X-Hub-Signature-256` — `sha256=` +
hex HMAC-SHA256 (App Secret, isi body mentah) — sebelum payload dibaca:

- Signature benar → pesan diproses seperti biasa.
- Signature salah / header hilang → **403** dan payload diabaikan.
- App Secret belum dikonfigurasi → verifikasi dimatikan, webhook tetap
  menerima pesan, tapi API mencatat warning di log. Ini hanya untuk
  development — **jangan kosong di produksi**.

Cara mengisi App Secret:

1. Buka [Meta for Developers](https://developers.facebook.com/) →
   aplikasi WhatsApp-mu → **Settings → Basic**.
2. Salin **App Secret** (klik "Show" — butuh password akun Meta).
3. Isi `WHATSAPP_CLOUD_APP_SECRET` di `.env`, lalu restart API
   (`docker compose restart api` atau jalankan ulang `dotnet run`).
4. Uji: kirim pesan WhatsApp ke nomor usaha — pesan harus tetap masuk.
   Lalu uji negatif: kirim POST palsu ke
   `POST /api/webhooks/whatsapp/cloud` tanpa header signature —
   harus dibalas 403.

Webhook Evolution tidak memakai signature ini (Evolution punya kunci
API sendiri, `EvolutionApiKey`, untuk panggilan keluar).

## Troubleshooting

| Gejala | Kemungkinan penyebab |
|---|---|
| Verify di Meta gagal (403) | `WHATSAPP_CLOUD_VERIFY_TOKEN` di `.env` tidak sama dengan yang diisi di Meta; atau API belum restart setelah ubah `.env` |
| Pesan tidak tersimpan | Cek log API — `WHATSAPP_PROVIDER` salah, atau token/secret belum diisi sehingga provider gagal dibuat |
| Pesan ganda | Webhook terpanggil dua kali dengan `id` berbeda (bukan retry Meta) — cek `ExternalId` di tabel `Messages` |
| Evolution tidak kirim webhook | Event `messages.upsert` belum diaktifkan di instance, atau Webhook URL salah |
| `WhatsApp:Provider ... tidak dikenal` | Isi `WHATSAPP_PROVIDER` hanya `cloud` atau `evolution` |

## Yang belum ada di Tahap 1

- ~~Membalas pesan dari aplikasi (Tahap 2 — butuh `IWhatsAppProvider.SendTextMessageAsync`
  yang sudah tersedia, tinggal dipakai dari inbox).~~ **Selesai di Tahap 2**
  — lihat [docs/PANDUAN_INBOX.md](PANDUAN_INBOX.md).
- ~~Verifikasi signature webhook `X-Hub-Signature-256` (hardening Tahap 7).~~ **Selesai di Tahap 7** — lihat "Verifikasi signature webhook" di bawah.
- Pesan media (gambar/audio/dokumen): saat ini disimpan sebagai placeholder
  `[Pesan image]` dan sejenisnya — isi medianya belum diunduh.
