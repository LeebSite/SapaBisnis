// Nama queue BullMQ SapaBisnis v2. Queue fitur (broadcast, AI,
// WhatsApp masuk) ditambah per tahap berikutnya; Tahap 0 baru
// menyediakan infrastruktur dan queue sistem untuk cek kesehatan.
export const SYSTEM_QUEUE = 'system';

export interface SystemPingJob {
  requestedAt: string;
}
