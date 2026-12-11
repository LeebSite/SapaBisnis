import type { WhatsAppProviderName } from '../whatsapp.types';

// Token DI untuk provider aktif (dipilih dari WHATSAPP_PROVIDER).
export const WHATSAPP_PROVIDER = 'WHATSAPP_PROVIDER';

// Pengirim pesan WhatsApp. Satu interface, dua implementasi:
// Meta Cloud API (utama, resmi) dan Evolution API / WAHA (scan QR).
// Ganti provider cukup dari konfigurasi WHATSAPP_PROVIDER,
// tanpa mengubah modul lain. Meniru IWhatsAppProvider v1.
export interface IWhatsAppProvider {
  // Nama provider aktif: "cloud" atau "evolution".
  readonly providerName: WhatsAppProviderName;

  // Kirim pesan teks ke satu nomor. Nomor boleh dalam format apa saja,
  // implementasi menormalkannya dulu. Melempar Error dengan pesan jelas
  // bila nomor/isi kosong, provider tidak terjangkau, atau ditolak provider.
  sendTextMessage(toPhoneNumber: string, body: string): Promise<void>;
}
