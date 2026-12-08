# Panduan Inbox Tim — SapaBisnis (Tahap 2)

Panduan memakai inbox tim: membaca dan membalas percakapan WhatsApp dari
satu nomor, assign ke agent, status, label, dan catatan internal.
Pesan masuk dan cara menghubungkan nomor ada di
[docs/PANDUAN_WHATSAPP.md](PANDUAN_WHATSAPP.md).

## Cara kerja

```text
Pelanggan kirim chat (Tahap 1)
  → Inbox GET /api/inbox — daftar percakapan, terbaru dulu
  → Inbox GET /api/inbox/{id} — detail + riwayat pesan (pesan masuk ditandai sudah dibaca)
  → Agent balas POST /api/inbox/{id}/reply
  → API kirim lewat IWhatsAppProvider aktif (Cloud / Evolution)
  → Bila provider berhasil, balasan disimpan (Direction Out, Sender Agent)
  → SignalR menyiarkan "MessageSent" ke semua agent yang online
```

## Endpoint

Semua endpoint butuh JWT (`Authorization: Bearer <token>`) dan permission
`inbox.*`. Role **User** adalah peran Agent: seed memberi keempat permission
inbox (`inbox.read`, `inbox.reply`, `inbox.assign`, `inbox.manage`).
Role **Admin** mendapat semua permission.

| Endpoint | Permission | Keterangan |
|---|---|---|
| `GET /api/inbox?status=Open&search=...&page=1&pageSize=10` | `inbox.read` | Daftar percakapan, terbaru dulu. `status` boleh `Open`, `Pending`, atau `Resolved` |
| `GET /api/inbox/{id}` | `inbox.read` | Detail + riwayat pesan + label + catatan internal. Membaca menandai pesan masuk belum dibaca sebagai sudah dibaca |
| `POST /api/inbox/{id}/reply` `{"body": "..."}` | `inbox.reply` | Balas lewat provider aktif. Maksimal 4000 karakter |
| `POST /api/inbox/{id}/assign` `{"agentId": "<guid>"}` | `inbox.assign` | Assign ke agent. `agentId: null` = lepas assign |
| `POST /api/inbox/{id}/status` `{"status": "Pending"}` | `inbox.manage` | Ubah status: `Open`, `Pending`, atau `Resolved` |
| `POST /api/inbox/{id}/labels` `{"label": "vip"}` | `inbox.manage` | Tambah label (maksimal 50 karakter, tidak boleh duplikat di satu percakapan) |
| `POST /api/inbox/{id}/notes` `{"body": "..."}` | `inbox.manage` | Catatan internal (maksimal 2000 karakter) — hanya tampil di inbox, tidak dikirim ke pelanggan |

## Event SignalR (hub `/hubs/inbox`, butuh JWT)

| Event | Isi | Kapan dikirim |
|---|---|---|
| `MessageReceived` | `IncomingMessageDto` | Pesan masuk dari webhook (Tahap 1) |
| `MessageSent` | `MessageDto` balasan | Agent membalas dari inbox |
| `ConversationAssigned` | `ConversationDetailDto` | Assign / lepas assign berubah |
| `ConversationStatusChanged` | `ConversationDetailDto` | Status berubah (termasuk saat balasan membuka lagi percakapan Resolved) |
| `ConversationLabelAdded` | `{conversationId, label}` | Label ditambahkan |
| `ConversationNoteAdded` | `{conversationId, note}` | Catatan internal ditambahkan |

Klien boleh bergabung ke grup satu percakapan lewat
`JoinConversation(conversationId)` (grup `conversation-{id}`).

## Aturan balasan

- **Provider gagal = balasan tidak disimpan.** Bila Meta/Evolution menolak
  (mis. token salah, nomor di luar jendela 24 jam dan belum pakai template),
  API menjawab **502** dengan `code` provider (`whatsapp_send_failed` /
  `whatsapp_unreachable`) dan tidak ada `Message` baru di database.
  Perbaiki konfigurasi / kirim template dulu, lalu balas ulang.
- **Membalas percakapan Resolved membukanya lagi** menjadi `Open`,
  supaya pelanggan yang chat lagi tidak tertahan di status selesai.
- Balasan dicatat pengirimnya (`SentByUserId`) — riwayat menunjukkan
  agent mana yang membalas apa, berguna saat dua agent bergantian.

## Uji manual — dua agent bergantian (bukti selesai Tahap 2)

1. Buat dua akun agent (register lewat `POST /api/auth/register`,
   keduanya mendapat role `User` + permission inbox), atau pakai admin
   dan satu agent.
2. Kirim pesan dari nomor uji ke nomor bisnis (lihat
   [docs/PANDUAN_WHATSAPP.md](PANDUAN_WHATSAPP.md) bagian Uji).
3. Buka `http://localhost:3000/inbox` sebagai **Agent A** →
   percakapan tampil → klik **Ambil percakapan ini** → balas
   "Halo, saya Agent A."
4. Buka inbox sebagai **Agent B** (browser / tab berbeda) →
   percakapan tampil dengan penanggung jawab Agent A → klik
   **Ambil percakapan ini** → balas "Saya Agent B, lanjutkan ya."
5. Cek di database: tabel `Messages` berisi dua baris `Direction = Out`
   dengan `SentByUserId` yang berbeda (A lalu B), dan `Conversations`
   berisi `AssignedAgentId` = Agent B. Pesan diterima pelanggan di
   WhatsApp (cek HP nomor uji).

## Halaman web

Halaman `/inbox` (Next.js) berisi daftar percakapan + filter status,
detail + riwayat pesan, form balasan, tombol ambil/lepas assign, ubah
status, tambah label, dan catatan internal. Daftar diperbarui otomatis
tiap 15 detik; client SignalR realtime (`@microsoft/signalr`) belum
dipasang — API sudah menyiarkan semua perubahan lewat hub.

## Migrasi database

Tabel/field baru Tahap 2 (`ConversationLabels`, `ConversationNotes`,
`Conversations.AssignedAgentId`, `Conversations.AssignedAt`,
`Messages.SentByUserId`):

- Bila migrasi `InitialCreate` **belum dibuat**, tabel baru ikut di
  dalamnya — jalankan seperti biasa (lihat README).
- Bila **sudah dibuat**, tambahkan migrasi baru:

```bash
dotnet ef migrations add Tahap2Inbox --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef database update --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
```

## Troubleshooting

| Gejala | Kemungkinan penyebab |
|---|---|
| Balasan menjawab 502 | Provider menolak kirim — cek log API (`whatsapp_send_failed` = Meta/Evolution menolak; `whatsapp_unreachable` = API tidak bisa dihubungi). Periksa token dan `WHATSAPP_*` di `.env` |
| Balasan menjawab 401 | Token JWT habis (15 menit) — masuk lagi di halaman login |
| Balasan menjawab 403 | Akun tidak punya permission inbox — akun harus role Admin atau User (seed terbaru); akun lama perlu seed ulang permission atau dibuat baru |
| Percakapan tidak muncul di daftar | Pesan masuk belum tersimpan — cek dulu lewat [docs/PANDUAN_WHATSAPP.md](PANDUAN_WHATSAPP.md) |
| Label duplikat menjawab 409 | Label yang sama (tanpa memperhatikan huruf besar-kecil) sudah ada di percakapan itu |
| Catatan tidak sampai ke pelanggan | Memang begitu — catatan internal hanya tampil di inbox tim |
