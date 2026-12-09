# Panduan Kontak & Pipeline — SapaBisnis (Tahap 3)

Kontak dan pipeline kanban Tahap 3: daftar kontak per nomor WhatsApp,
riwayat chat per kontak, dan papan kanban (tahap bisa diganti labelnya,
kartu deal bisa pindah tahap dan tercatat riwayatnya).

## Bukti selesai Tahap 3

- Kontak bisa dibuat/diubah/dihapus, dicari lewat nama/nomor, dan
  disaring per label — nomor duplikat ditolak 409.
- Detail kontak menampilkan riwayat chat per kontak (semua percakapan
  beserta pesannya) dan kartu deal-nya.
- Papan kanban di `http://localhost:3000/pipeline` menampilkan kolom
  per tahap; kartu berpindah tahap dan tercatat riwayatnya
  (`DealStageHistory`), dan tahap bisa dibuat/diubah namanya/disusun
  ulang — bukti selesai Tahap 3.
- Halaman kontak ada di `http://localhost:3000/contacts`.

## Endpoint

Semua endpoint butuh JWT + permission `contacts.*` atau `pipeline.*`
(role User/Agent mendapat keempatnya dari seed).

### Kontak — `api/contacts`

| Method & path | Isi |
|---|---|
| `GET /api/contacts?search=&label=&optInBroadcast=&page=&pageSize=` | Daftar kontak, terbaru dulu. `search` cari nama/nomor, `label` cocok persis tanpa huruf besar-kecil, `optInBroadcast` untuk memilih target broadcast Tahap 6 |
| `GET /api/contacts/{id}` | Detail + riwayat chat per kontak + kartu deal-nya |
| `POST /api/contacts` | Buat kontak: `phoneNumber`, `name`, `source`, `optInBroadcast`, `labels`. Nomor dinormalisasi seperti pesan masuk Tahap 1; duplikat 409 |
| `PUT /api/contacts/{id}` | Ubah kontak. `labels` null = label tidak diubah, selain itu replace-all |
| `DELETE /api/contacts/{id}` | Hapus (soft delete kontak + deal + percakapannya) |

### Pipeline — `api/pipeline`

| Method & path | Isi |
|---|---|
| `GET /api/pipeline/board` | Papan kanban lengkap: kolom per tahap + kartu deal di dalamnya |
| `GET /api/pipeline/deals/{id}` | Detail kartu deal + riwayat pindah tahapnya, terbaru dulu |
| `POST /api/pipeline/stages` | Buat tahap: `name`, `sortOrder` (null = paling akhir) |
| `PUT /api/pipeline/stages/{id}` | Ubah nama tahap (label tahap bisa diganti) |
| `DELETE /api/pipeline/stages/{id}` | Hapus tahap. Ditolak 409 bila tahap masih berisi kartu |
| `POST /api/pipeline/stages/reorder` | Susun ulang kolom: `stageIds` harus berisi tepat semua tahap |
| `POST /api/pipeline/deals` | Buat kartu: `contactId`, `pipelineStageId`, `title`, `value`, `notes`. Posisi = terbesar + 1 di tahap itu |
| `PUT /api/pipeline/deals/{id}` | Ubah judul, nilai, atau catatan kartu |
| `DELETE /api/pipeline/deals/{id}` | Hapus kartu deal |
| `POST /api/pipeline/deals/{id}/move` | Pindah kartu: `toPipelineStageId`, `position` (null = paling bawah). Pindah disimpan dalam satu `SaveChanges` + satu baris `DealStageHistory` (nama tahap asal/tujuan ikut disimpan supaya tetap terbaca walau label diubah) |

## Event SignalR (hub `/hubs/inbox`)

- `ContactChanged` — kontak dibuat/diubah/dihapus
- `DealCreated`, `DealUpdated`, `DealMoved` — kartu deal dibuat/diubah/dipindah
- `PipelineStageChanged` — tahap dibuat/diubah/dihapus/disusun ulang

## Tahap default

Seed tahap default toko online (Blueprint Bab 2): **Lead – Order –
Lunas – Terkirim**, hanya bila belum ada tahap. Label tahap bisa
diganti per usaha (mis. futsal: Lead – Booking – DP – Lunas).

## Migrasi

Tabel/field baru Tahap 3 (`PipelineStages`, `Deals`,
`DealStageHistory`, `ContactLabels`, dan `Contacts.Labels`/`Deals`)
belum dibuat migrasinya karena `dotnet ef` tidak tersedia di
lingkungan ini. Bila migrasi `InitialCreate` belum dibuat, jalankan
`dotnet ef migrations add InitialCreate` seperti biasa — tabel baru
ikut di dalamnya. Bila sudah dibuat, tambahkan migrasi baru:

```bash
dotnet ef migrations add Tahap3Pipeline --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef database update --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
```

## Uji manual di laptop

1. `dotnet build`, `dotnet test`, buat migrasi di atas, lalu
   `docker compose up --build`.
2. Login sebagai admin demo, buka `http://localhost:3000/contacts`:
   buat kontak, cari lewat nama/nomor, filter label, buka detail —
   riwayat chat dan kartu deal-nya harus tampil.
3. Buka `http://localhost:3000/pipeline`: buat kartu dari kontak,
   pindah kartu ke tahap lain, buka detail kartu — riwayat pindah
   tahap harus tercatat. Buat tahap baru, ubah namanya, susun ulang
   kolom.
4. Coba hapus tahap yang masih berisi kartu — harus ditolak 409.
5. Buka dua browser sebagai dua agent: pindah kartu di satu browser,
   papan di browser lain harus ikut berubah setelah refresh otomatis
   (polling 15 detik; client SignalR realtime menyusul).

## Troubleshooting

- **Kontak duplikat 409** — nomor dinormalisasi dulu (`+62 812-...`
  dan `0812...` dianggap sama). Pakai nomor lain atau ubah kontak
  yang sudah ada.
- **Papan kosong** — tahap default hanya di-seed bila belum ada
  tahap. Bila database dibuat sebelum Tahap 3, jalankan migrasi
  `Tahap3Pipeline` lalu restart API supaya seed jalan.
- **Pindah kartu 404** — kartu atau tahap tujuan tidak ditemukan
  (mungkin sudah dihapus di browser lain). Muat ulang papan.
- **Reorder 400** — daftar `stageIds` harus berisi tepat semua tahap,
  tanpa yang hilang atau duplikat.
