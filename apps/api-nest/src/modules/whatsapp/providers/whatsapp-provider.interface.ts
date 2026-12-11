import type { WhatsAppProviderName } from '../whatsapp.types';

// Token DI untuk provider aktif (dipilih dari WHATSAPP_PROVIDER).
export const WHATSAPP_PROVIDER = 'WHATSAPP_PROVIDER';

// Kegagalan kirim dari provider, membawa code yang sama dengan v1:
// "whatsapp_send_failed" (provider menolak, mis. token salah / di luar
// jendela 24 jam) atau "whatsapp_unreachable" (API tidak bisa dihubungi).
// Inbox meneruskannya sebagai HTTP 502 dan balasan tidak disimpan.
export class WhatsAppSendError extends Error {
  constructor(
    readonly code: 'whatsapp_send_failed' | 'whatsapp_unreachable',
    message: string,
  ) {
    super(message);
    this.name = 'WhatsAppSendError';
  }
}

// Pengirim pesan WhatsApp. Satu interface, dua implementasi:
// Meta Cloud API (utama, resmi) dan Evolution API / WAHA (scan QR).
// Ganti provider cukup dari konfigurasi WHATSAPP_PROVIDER,
// tanpa mengubah modul lain. Meniru IWhatsAppProvider v1.
export interface IWhatsAppProvider {
  // Nama provider aktif: "cloud" atau "evolution".
  readonly providerName: WhatsAppProviderName;

  // Kirim pesan teks ke satu nomor. Nomor boleh dalam format apa saja,
  // implementasi menormalkannya dulu. Melempar WhatsAppSendError bila
  // provider tidak terjangkau atau menolak pesan, dan Error biasa bila
  // nomor/isi kosong.
  sendTextMessage(toPhoneNumber: string, body: string): Promise<void>;
}
