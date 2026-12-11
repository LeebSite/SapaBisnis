// Antrean broadcast Tahap 6 v2: satu job per penerima, jobId
// broadcastId:contactId supaya idempotent (tidak terkirim ganda).
export const BROADCAST_QUEUE = 'broadcast';

export interface BroadcastSendJob {
  broadcastId: string;
  recipientId: string;
}
