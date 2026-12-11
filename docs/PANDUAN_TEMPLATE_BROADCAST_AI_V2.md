# Panduan Template, Broadcast & AI Agent — SapaBisnis v2 (NestJS, Tahap 6)

Tahap 6 edisi TypeScript menambah tiga hal yang sama dengan v1:
**template pesan**, **broadcast** ke kontak opt-in lewat antrean
BullMQ (pengganti Hangfire), dan **AI agent dasar** (FAQ, katalog,
slot booking, lalu handoff ke manusia). Endpoint dan permission sama
dengan v1, jadi frontend yang sama bisa dipakai kedua edisi.

## Template pesan

| Endpoint | Keterangan |
|---|---|
| `GET /api/templates` | Daftar template. `?search=`, `?activeOnly=true`, `?category=marketing\|utility` |
| `GET /api/templates/{id}` | Detail satu template |
| `POST /api/templates` | Buat template (Admin, `templates.manage`) |
| `PUT /api/templates/{id}` | Ubah template (Admin) |
| `DELETE /api/templates/{id}` | Hapus lunak / soft delete (Admin) |

Placeholder isi template: `{{nama}}` diganti nama kontak (atau
"Pelanggan" bila kosong), `{{nomor}}` diganti nomor WhatsApp kontak.
Nama template unik. Template yang masih dipakai broadcast Draft tidak
bisa dihapus (409) — batalkan dulu broadcast-nya.

`metaTemplateName` diisi bila template sudah disetujui Meta.
Pengiriman Tahap 6 memakai isi template sebagai **pesan teks biasa**;
template resmi Meta (`type=template`) di luar jendela 24 jam bukan
bagian tahap ini dan masuk backlog iterasi berikutnya.

## FAQ toko (sumber jawaban AI)

| Endpoint | Keterangan |
|---|---|
| `GET /api/faqs` | Daftar FAQ. `?search=`, `?activeOnly=true` |
| `GET /api/faqs/{id}` | Detail satu FAQ |
| `POST /api/faqs` | Buat FAQ (Admin, `faq.manage`) |
| `PUT /api/faqs/{id}` | Ubah FAQ (Admin) |
| `DELETE /api/faqs/{id}` | Hapus lunak (Admin) |

AI mencocokkan pesan pelanggan dengan pertanyaan + `keywords`
(dipisah koma): skor dari kata isi yang sama, ditambah 2 bila frasa
keyword muncul utuh. Skor minimal 2 — di bawah itu AI tidak menjawab
dari FAQ dan harus handoff, supaya tidak mengarang jawaban.

Tiga FAQ contoh ikut di-seed (jam buka, cara memesan, pengiriman).
**Isinya contoh umum — ganti dengan info usahamu sendiri** lewat API
sebelum AI dipakai melayani pelanggan.

## Broadcast

Hanya kontak opt-in (`optInBroadcast = true`), boleh disaring per
label kontak.

| Endpoint | Keterangan |
|---|---|
| `GET /api/broadcasts` | Daftar broadcast. `?status=Draft\|Sending\|Completed\|Cancelled` |
| `GET /api/broadcasts/{id}` | Detail + status kirim per kontak |
| `POST /api/broadcasts` | Buat draft dari template aktif (Admin, `broadcasts.manage`) |
| `POST /api/broadcasts/{id}/send` | Mulai kirim lewat antrean BullMQ (Admin) |
| `POST /api/broadcasts/{id}/cancel` | Batalkan draft (Admin) |

Alur: buat broadcast me-render isi per kontak dan menyimpan penerima
status `Queued` sebagai Draft. Tekan kirim: status `Sending`, tiap
penerima diantrekan ke queue `broadcast` dengan jeda antar pesan
sesuai `BROADCAST_MESSAGES_PER_MINUTE` (bawaan 20/menit) dan jobId
`broadcastId:contactId` (idempotent, tidak terkirim ganda). Worker
mengirim satu penerima per job, retry 3 kali backoff eksponensial;
berhasil `Sent`, gagal terakhir `Failed` + pesan error. Tidak ada
lagi `Queued` = `Completed`. Kirim ulang broadcast yang sama = 409.

Batas penerima per broadcast `BROADCAST_MAX_RECIPIENTS` (bawaan 500);
melebihi batas ditolak 400, persempit dengan label target. Jangan
naikkan laju kirim jauh di atas 20/menit tanpa memahami aturan
template Meta; mode Evolution API berisiko pembatasan nomor.

## AI agent dasar

AI membalas pesan masuk baru secara otomatis bila percakapan masih
mode AI (`aiEnabled = true`, bawaan percakapan baru) dan saklar
darurat `AI_ENABLED` tidak mati. Pesan masuk diantrekan ke queue
`ai-reply` dengan jobId = id pesan, jadi webhook duplikat tidak
memicu balasan AI kedua. Balasan dikirim dulu lewat provider; hanya
bila terkirim disimpan sebagai pesan keluar `sender = Ai`.

Urutan jawaban provider `rule` (bawaan, tanpa kunci API):

1. Minta manusia ("admin", "manusia", "customer service", "operator",
   "sambungkan") → handoff.
2. Sapaan singkat → sambutan + tawaran bantuan.
3. FAQ cocok → jawaban FAQ apa adanya.
4. Katalog & harga ("harga", "menu", nama produk) → item tersedia
   (maksimal 5) atau detail item; item habis dijawab habis.
5. Slot booking ("slot", "booking", "jadwal", "kosong") → jam kosong
   09.00–21.00 WIB pada tanggal yang disebut ("hari ini", "besok",
   "lusa", atau dd/mm/yyyy).
6. Di luar itu → handoff.

AI hanya memberi informasi, **tidak membuat order atau booking**.

Handoff: AI mengirim pesan sambungan ke admin, mode AI percakapan
dimatikan, status jadi `Pending` bila masih `Open`, dan catatan
internal "AI menyerahkan ke manusia: …" ditambahkan.

### Dua provider AI

| Provider | Cara kerja | Kapan dipakai |
|---|---|---|
| `rule` (bawaan) | Aturan deterministik dari FAQ + katalog + slot database, tanpa kunci, tanpa biaya | Bawaan |
| `openai` | HTTP chat completions kompatibel OpenAI; model hanya boleh menjawab dari konteks FAQ + katalog yang disisipkan dan wajib menjawab `HANDOFF: <alasan>` di luar cakupan | Jawaban lebih luwes. Butuh `AI_API_KEY` asli, model dari `AI_MODEL` |

Pilih lewat `AI_PROVIDER`. Provider `openai` gagal cepat saat
startup bila `AI_API_KEY` kosong atau masih `CHANGE_ME`.

### Saklar AI

| Saklar | Cara |
|---|---|
| Per percakapan | `POST /api/inbox/{id}/ai` (`{"aiEnabled": false}`) dan `POST /api/inbox/{id}/handoff` (`{"reason": "..."}`), permission `ai.manage` |
| Darurat (semua) | `AI_ENABLED=false` di `.env`. AI tidak membalas sama sekali |

Event realtime: `TemplateChanged`, `FaqChanged`, `BroadcastChanged`,
`MessageSent` (balasan AI), `AiHandoff`.
