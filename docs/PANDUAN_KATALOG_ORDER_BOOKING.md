# Panduan Katalog, Order & Booking — SapaBisnis (Tahap 4)

Katalog, order, dan booking Tahap 4: item katalog dengan status
tersedia/habis, order dari chat dengan total dihitung server, dan
slot booking dengan penolakan double booking.

## Bukti selesai Tahap 4

- Item katalog bisa dibuat/diubah/dihapus dan ditandai habis; item
  habis tidak bisa dimasukkan ke order (ditolak 409).
- Order dibuat dari kontak + item katalog; total dihitung server dari
  harga katalog — client tidak bisa memalsukan total.
- Dua booking di slot yang sama (resource dan waktu tumpang tindih)
  tidak bisa sama-sama berhasil: yang kedua ditolak 409. Booking yang
  dibatalkan tidak lagi menghalangi slot itu.
- Halaman katalog ada di `http://localhost:3000/catalog`, halaman
  order & booking di `http://localhost:3000/orders`.

## Endpoint

Semua endpoint butuh JWT + permission `catalog.*`, `orders.*`, atau
`bookings.*` (role User/Agent mendapat semuanya dari seed).

### Katalog — `api/catalog`

| Method & path | Isi |
|---|---|
| `GET /api/catalog?search=&availableOnly=&category=&page=&pageSize=` | Daftar item, terbaru dulu. `availableOnly=true` hanya yang tersedia (dipakai saat membuat order) |
| `GET /api/catalog/{id}` | Detail satu item |
| `POST /api/catalog` | Buat item: `name`, `description`, `category`, `price`, `isAvailable` |
| `PUT /api/catalog/{id}` | Ubah item, termasuk status tersedia/habis |
| `DELETE /api/catalog/{id}` | Hapus item (soft delete). Order lama tidak berubah — nama & harga sudah disalin ke `OrderItem` |

### Order — `api/orders`

| Method & path | Isi |
|---|---|
| `GET /api/orders?contactId=&status=&page=&pageSize=` | Daftar order, terbaru dulu. Status: Created / Paid / Cancelled |
| `GET /api/orders/{id}` | Detail order beserta item-itemnya |
| `POST /api/orders` | Buat order: `contactId`, `conversationId` (opsional, dari chat), `dealId` (opsional, dari kanban), `notes`, `items` (`catalogItemId` + `quantity`). Item habis ditolak 409 |
| `POST /api/orders/{id}/cancel` | Batalkan order yang masih Created. Order Paid tidak bisa dibatalkan |

### Booking — `api/bookings`

| Method & path | Isi |
|---|---|
| `GET /api/bookings?contactId=&resource=&status=&date=&page=&pageSize=` | Daftar booking, urut waktu mulai. `date=yyyy-MM-dd` = slot yang bersinggungan dengan tanggal itu |
| `GET /api/bookings/{id}` | Detail satu booking |
| `POST /api/bookings` | Buat slot: `contactId`, `catalogItemId` (opsional), `resource`, `startAt`, `endAt`, `notes`, `orderId` (opsional). Slot bentrok ditolak 409 |
| `POST /api/bookings/{id}/cancel` | Batalkan booking yang masih Booked. Booking Paid tidak bisa dibatalkan |

## Event SignalR (hub `/hubs/inbox`)

- `CatalogItemChanged` — item katalog dibuat/diubah/dihapus
- `OrderCreated`, `OrderUpdated` — order dibuat/dibatalkan (status Paid menyusul Tahap 5)
- `BookingCreated`, `BookingUpdated` — booking dibuat/dibatalkan

## Anti double booking — cara kerja & batasan

Cek konflik dilakukan di `CreateBookingCommand`: di dalam satu
transaksi database (Serializable), handler memeriksa apakah ada
booking aktif (`Booked`/`Paid`, bukan `Cancelled`) di resource yang
sama dengan rentang waktu yang tumpang tindih
(`mulai lama < selesai baru` DAN `selesai lama > mulai baru`). Bila
ada, transaksi di-rollback dan booking ditolak 409.

Batasan yang dicatat jujur:

- **Tidak ada unique constraint database per jam** — perlindungan
  sepenuhnya bergantung pada transaksi Serializable di handler.
  Di PostgreSQL, transaksi Serializable membuat dua request bersamaan
  di slot yang sama tidak bisa sama-sama berhasil.
- Di database InMemory (dipakai test), transaksi bersifat no-op
  sehingga uji dua booking bersamaan tidak bisa diuji seperti di
  PostgreSQL — test integration memakai dua request berurutan
  (yang kedua tetap ditolak 409 karena booking pertama sudah
  tersimpan).

## Migrasi

Tabel baru Tahap 4 (`CatalogItems`, `Orders`, `OrderItems`,
`Bookings`) belum dibuat migrasinya karena `dotnet ef` tidak tersedia
di lingkungan ini. Bila migrasi `InitialCreate` belum dibuat, jalankan
`dotnet ef migrations add InitialCreate` seperti biasa — tabel baru
ikut di dalamnya. Bila sudah dibuat, tambahkan migrasi baru:

```bash
dotnet ef migrations add Tahap4CatalogOrderBooking --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
dotnet ef database update --project src/SapaBisnis.Infrastructure --startup-project src/SapaBisnis.Api
```

## Uji manual di laptop

1. `dotnet build`, `dotnet test`, buat migrasi di atas, lalu
   `docker compose up --build`.
2. Buka `http://localhost:3000/catalog`: tambah item, tandai satu
   item habis.
3. Buka `http://localhost:3000/orders`: buat order berisi item yang
   tersedia — total harus sama dengan jumlah harga katalog × jumlah.
   Coba buat order berisi item habis — harus ditolak.
4. Di halaman yang sama, buat booking "Lapangan 1" jam 10.00–11.00
   besok. Buat lagi booking yang sama jam 10.30–11.30 — harus ditolak
   409. Buat booking jam yang sama di "Lapangan 2" — harus berhasil.
   Batalkan booking pertama, lalu booking ulang slot yang sama —
   harus berhasil.
5. Buka dua browser sebagai dua agent: buat order di satu browser,
   daftar order di browser lain harus ikut berubah setelah refresh
   otomatis (polling 15 detik; client SignalR realtime menyusul).

## Troubleshooting

- **Order ditolak 409** — salah satu item sedang habis atau sudah
  dihapus. Periksa status item di halaman katalog.
- **Booking ditolak 409** — slot sudah dibooking (atau ada booking
  aktif yang waktunya tumpang tindih, walau hanya 1 menit). Cek
  daftar booking di tanggal itu, atau pilih resource/waktu lain.
- **Total order tidak sesuai** — total selalu dihitung server dari
  harga katalog saat order dibuat. Bila harga katalog diubah setelah
  order dibuat, order lama tidak ikut berubah (harga sudah disalin).
- **Booking 400** — waktu selesai harus setelah waktu mulai, dan
  `resource` wajib diisi.
