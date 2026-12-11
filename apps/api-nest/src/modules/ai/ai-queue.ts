// Antrean balasan AI Tahap 6 v2: jobId = messageId pesan masuk,
// jadi webhook duplikat tidak memicu balasan AI kedua.
export const AI_REPLY_QUEUE = 'ai-reply';

export interface AiReplyJob {
  conversationId: string;
  messageId: string;
  phoneNumber: string;
  body: string;
}
