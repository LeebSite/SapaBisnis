// Daftar permission SapaBisnis — kunci yang sama dengan v1 (.NET)
// agar kontrak API dan halaman web tidak berubah antar-edisi.
export const PERMISSION_KEYS = [
  'users.read',
  'users.manage',
  'products.read',
  'products.create',
  'products.update',
  'products.delete',
  // Inbox Tim (Tahap 2 v1)
  'inbox.read',
  'inbox.reply',
  'inbox.assign',
  'inbox.manage',
  // Kontak & Pipeline (Tahap 3 v1)
  'contacts.read',
  'contacts.manage',
  'pipeline.read',
  'pipeline.manage',
  // Katalog, Order & Booking (Tahap 4 v1)
  'catalog.read',
  'catalog.manage',
  'orders.read',
  'orders.manage',
  'bookings.read',
  'bookings.manage',
  // Pembayaran QRIS (Tahap 5 v1)
  'payments.read',
  'payments.manage',
  // Template, broadcast, FAQ & AI agent (Tahap 6 v1)
  'templates.read',
  'templates.manage',
  'broadcasts.read',
  'broadcasts.manage',
  'faq.read',
  'faq.manage',
  'ai.manage',
  // Dashboard ringkasan (Tahap 7 v1)
  'dashboard.read',
] as const;

export type PermissionKey = (typeof PERMISSION_KEYS)[number];

// Role User adalah peran Agent: inbox, kontak/pipeline, katalog/order/
// booking, pembayaran, template/FAQ baca, dan dashboard — meniru seed v1.
// Broadcast dan kelola AI hanya untuk Admin (keputusan bisnis).
export const USER_ROLE_PERMISSION_KEYS: PermissionKey[] = [
  'products.read',
  'inbox.read',
  'inbox.reply',
  'inbox.assign',
  'inbox.manage',
  'contacts.read',
  'contacts.manage',
  'pipeline.read',
  'pipeline.manage',
  'catalog.read',
  'catalog.manage',
  'orders.read',
  'orders.manage',
  'bookings.read',
  'bookings.manage',
  'payments.read',
  'payments.manage',
  'templates.read',
  'faq.read',
  'dashboard.read',
];
