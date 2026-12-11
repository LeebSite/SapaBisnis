// Hasil susunan balasan AI: balas langsung, atau serahkan ke manusia.
export interface AiComposeResult {
  action: 'reply' | 'handoff';
  body: string;
  reason?: string;
}

export const HANDOFF_MESSAGE =
  'Baik, saya sambungkan ke admin kami ya. Mohon ditunggu sebentar.';
