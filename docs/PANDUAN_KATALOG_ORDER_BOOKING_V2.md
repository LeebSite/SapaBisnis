# Panduan Katalog, Order & Booking v2 — SapaBisnis edisi NestJS (Tahap 4)

Katalog, order, dan booking Tahap 4 edisi TypeScript di
`apps/api-nest/`: item katalog dengan status tersedia/habis, order
dengan total dihitung server, dan slot booking dengan penolakan
double booking. Endpoint, permission, dan event sama persis dengan
v1 (lihat `docs/PANDUAN_KATALOG_ORDER_BOOKING.md`).

## Endpoint

Semua endpoint butuh JWT + permission `catalog.*`, `orders.*`, atau
`bookings.*` (role User/Agent mendapat semuanya dari seed).

### Katalog — `/api/catalog`

| Method & path | Isi |
|---|---|
| `GET /api/catalog?search=&availableOnly=&category=&page=&pageSize=` | Daftar item, terbaru dulu |
| `GET /api/catalog/:id` | Detail satu item |
| `POST /api/catalog` | Buat item: `name`, `description`, `category`, `price`, `isAvailable` |
| `PUT /api/catalog/:id` | Ubah item, termasuk status tersedia/habis |
| `DELETE /api/catalog/:id` | Hapus item (hard delete). Order lama tidak berubah, nama & harga sudah disalin ke OrderItem |

### Order — `/api/orders`

| Method & path | Isi |
|---|---|
| `GET /api/orders?contactId=&status=&page=&pageSize=` | Daftar order, terbaru dulu. Status: Created / Paid / Cancelled |
| `GET /api/orders/:id` | Detail order beserta item-itemnya |
| `POST /api/orders` | Buat order: `contactId`, `conversationId` (opsional), `dealId` (opsional), `notes`, `items`. Item habis ditolak 409, total dihitung server |
| `POST /api/orders/:id/cancel` | Batalkan order Created. Order Paid tidak bisa dibatalkan |

### Booking — `/api/bookings`

| Method & path | Isi |
|---|---|
| `GET /api/bookings?contactId=&resource=&status=&date=&page=&pageSize=` | Daftar booking, urut waktu mulai. `date=yyyy-MM-dd` dibaca sebagai hari WIB |
| `GET /api/bookings/:id` | Detail satu booking |
| `POST /api/bookings` | Buat slot: `contactId`, `catalogItemId` (opsional), `resource`, `startAt`, `endAt`, `notes`, `orderId` (opsional). Slot bentrok ditolak 409 |
| `POST /api/bookings/:id/cancel` | Batalkan booking Booked. Booking Paid tidak bisa dibatalkan |

## Event WebSocket (namespace `/hubs/inbox`)

- `CatalogItemChanged` (+ alias `CatalogChanged`) — item dibuat/diubah/dihapus
- `OrderCreated`, `OrderUpdated` — order dibuat/dibatalkan (Paid menyusul Tahap 5)
- `BookingCreated`, `BookingUpdated` — booking dibuat/dibatalkan

## Anti double booking — lebih kuat dari v1

Dua lapis: (1) cek konflik di dalam transaksi Serializable di
service, seperti v1; (2) **exclusion constraint database**
`bookings_no_overlap` (btree_gist) di migrasi
`20261212010000_tahap4_katalog_order_booking` — dua booking aktif
pada resource yang sama tidak bisa tumpang tindih waktu, bahkan saat
request bersamaan. Booking Cancelled tidak menghalangi slot.

## Migrasi dan verifikasi

Migrasi dibuat dari `prisma migrate diff` tanpa database hidup;
terapkan dengan `npx prisma migrate deploy`. Build dan unit test
Vitest (Prisma palsu in-memory) hijau di lingkungan pengembangan.
Docker/PostgreSQL nyata dan exclusion constraint belum terverifikasi
di lingkungan itu — uji `docker compose -f docker-compose.nest.yml
up --build` lalu skenario katalog/order/booking di laptop
masing-masing.
