# Panduan Inbox Tim v2 (NestJS) — SapaBisnis Tahap 2

Panduan memakai inbox tim di edisi TypeScript (`apps/api-nest/`): membaca
dan membalas percakapan WhatsApp dari satu nomor, assign ke agent, status,
label, dan catatan internal. Endpoint, permission, nama event, dan aturan
balasannya sama persis dengan v1 — lihat [PANDUAN_INBOX.md](PANDUAN_INBOX.md)
untuk konsep dan uji manual dua agent. Dokumen ini hanya mencatat yang
khusus v2. Pesan masuk ada di [PANDUAN_WHATSAPP_V2.md](PANDUAN_WHATSAPP_V2.md).

## Cara kerja

```text
Pelanggan kirim chat (Tahap 1 v2, lewat antrean BullMQ)
  → GET /api/inbox — daftar percakapan, terbaru dulu
  → GET /api/inbox/{id} — detail + riwayat pesan (pesan masuk ditandai sudah dibaca)
  → Agent balas POST /api/inbox/{id}/reply
  → API kirim lewat provider WhatsApp aktif (Cloud / Evolution)
  → Bila provider berhasil, balasan disimpan (direction Out, sender Agent,
    sentByUserId = agent yang membalas)
  → WebSocket menyiarkan "MessageSent" ke semua agent yang online
```

Modulnya ada di `apps/api-nest/src/modules/inbox/` (controller tipis →
`InboxService` → Prisma), memakai provider dan gateway dari modul WhatsApp
Tahap 1. Tabel baru Tahap 2: `conversation_labels` dan
`conversation_notes` (migrasi `20261211220000_tahap2_inbox`); assign agent
memakai `conversations.assigned_agent_id` dan pengirim balasan memakai
`messages.sent_by_user_id` yang sudah ada sejak Tahap 1.

## Endpoint

Semua endpoint butuh JWT (`Authorization: Bearer <token>`) dan permission
`inbox.*`. Role **User** adalah peran Agent: seed memberi keempat permission
inbox (`inbox.read`, `inbox.reply`, `inbox.assign`, `inbox.manage`).
Role **Admin** mendapat semua permission. Error berbentuk
`{code, message}` dengan code yang sama seperti v1 (`not_found`,
`validation`, `conflict`, `whatsapp_send_failed`, `whatsapp_unreachable`).

| Endpoint | Permission | Keterangan |
|---|---|---|
| `GET /api/inbox?status=Open&search=...&page=1&pageSize=10` | `inbox.read` | Daftar percakapan, terbaru dulu. `status` boleh `Open`, `Pending`, atau `Resolved` (tanpa huruf besar-kecil); `search` mencari nama/nomor kontak |
| `GET /api/inbox/{id}` | `inbox.read` | Detail + riwayat pesan + label + catatan internal. Membaca menandai pesan masuk belum dibaca sebagai sudah dibaca |
| `POST /api/inbox/{id}/reply` `{"body": "..."}` | `inbox.reply` | Balas lewat provider aktif. Maksimal 4000 karakter |
| `POST /api/inbox/{id}/assign` `{"agentId": "<uuid>"}` | `inbox.assign` | Assign ke agent. `agentId: null` = lepas assign |
| `POST /api/inbox/{id}/status` `{"status": "Pending"}` | `inbox.manage` | Ubah status: `Open`, `Pending`, atau `Resolved` |
| `POST /api/inbox/{id}/labels` `{"label": "vip"}` | `inbox.manage` | Tambah label (maksimal 50 karakter, tidak boleh duplikat di satu percakapan) |
| `POST /api/inbox/{id}/notes` `{"body": "..."}` | `inbox.manage` | Catatan internal (maksimal 2000 karakter), hanya tampil di inbox, tidak dikirim ke pelanggan |

Nama field JSON camelCase sama dengan v1 (`assignedAgentId`,
`lastMessageBody`, `unreadCount`, dan seterusnya), status/arah/pengirim
dikirim sebagai string (`"Open"`, `"Out"`, `"Agent"`).

## Event realtime (WebSocket namespace `/hubs/inbox`, wajib JWT)

Pengganti SignalR v1 adalah Socket.IO dengan namespace dan nama event yang
sama. Client wajib mengirim access token JWT saat handshake (auth `token`
atau query `access_token`).

| Event | Isi | Kapan dikirim |
|---|---|---|
| `MessageReceived` | Pesan masuk | Pesan masuk dari webhook (Tahap 1) |
| `MessageSent` | `MessageDto` balasan | Agent membalas dari inbox |
| `ConversationAssigned` | `ConversationDetailDto` | Assign / lepas assign berubah |
| `ConversationStatusChanged` | `ConversationDetailDto` | Status berubah (termasuk saat balasan membuka lagi percakapan Resolved) |
| `ConversationLabelAdded` | `{conversationId, label}` | Label ditambahkan |
| `ConversationNoteAdded` | `{conversationId, note}` | Catatan internal ditambahkan |

Client boleh bergabung ke grup satu percakapan lewat event
`JoinConversation` dengan isi id percakapan (grup `conversation-{id}`),
dan keluar lewat `LeaveConversation`.

## Aturan balasan

Sama dengan v1:

- **Provider gagal = balasan tidak disimpan.** API menjawab **502** dengan
  `code` provider (`whatsapp_send_failed` / `whatsapp_unreachable`) dan
  tidak ada pesan baru di database. Perbaiki konfigurasi / kirim template
  dulu, lalu balas ulang.
- **Membalas percakapan Resolved membukanya lagi** menjadi `Open`, dan
  event `ConversationStatusChanged` ikut disiarkan.
- Balasan dicatat pengirimnya (`sentByUserId`) — riwayat menunjukkan agent
  mana yang membalas apa, berguna saat dua agent bergantian.
- Label yang sama (tanpa memperhatikan huruf besar-kecil) tidak boleh
  ganda di satu percakapan — ditolak **409** `conflict`.

## Uji

Unit test Vitest (`src/modules/inbox/inbox.service.spec.ts`, Prisma dan
provider palsu) menutup skenario dua agent bergantian (assign berganti,
balas tercatat per agent), label anti-duplikat 409, catatan internal,
Resolved dibuka lagi saat balas, provider gagal 502 tanpa balasan
tersimpan, dan event gateway dari controller:

```bash
cd apps/api-nest
npm run build
npm test
```

Uji manual dua agent dengan database dan WhatsApp nyata mengikuti langkah
di [PANDUAN_INBOX.md](PANDUAN_INBOX.md) bagian "Uji manual", dengan API v2
berjalan dari `docker-compose.nest.yml` (port 5001) atau `npm run start:dev`.
Jalankan migrasi dulu: `npx prisma migrate deploy`, lalu `npm run prisma:seed`.

## Frontend

Halaman web inbox v1 (Next.js, `/inbox`) belum diarahkan ke API v2 — client
realtime Socket.IO dan penyesuaian halaman menyusul setelah tahap-tahap
backend v2 selesai. Untuk pemakaian nyata hari ini, pakai v1 (rilis v1.0.0).

## Troubleshooting

| Gejala | Kemungkinan penyebab |
|---|---|
| Balasan menjawab 502 | Provider menolak kirim. Cek log API dan `WHATSAPP_*` di `.env` |
| Balasan menjawab 401 | Token JWT habis. Masuk lagi lewat `POST /api/auth/login` |
| Balasan menjawab 403 | Akun tidak punya permission inbox. Akun harus role Admin atau User (seed terbaru) |
| Label duplikat menjawab 409 | Label yang sama (tanpa huruf besar-kecil) sudah ada di percakapan itu |
| Catatan tidak sampai ke pelanggan | Memang begitu, catatan internal hanya tampil di inbox tim |
