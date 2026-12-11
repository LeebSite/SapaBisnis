// Pencocok FAQ untuk AI agent, meniru FaqMatcher v1: skor dihitung
// dari kata isi yang sama antara pesan pelanggan dan pertanyaan FAQ,
// ditambah 2 bila ada frasa keyword yang muncul utuh di pesan.
// Skor minimal 2 — di bawah itu AI tidak menjawab dari FAQ (handoff),
// supaya tidak mengarang jawaban dari satu kata yang kebetulan sama.

const STOPWORDS = new Set([
  'apa', 'apakah', 'ada', 'dan', 'atau', 'di', 'ke', 'dari', 'yang',
  'ini', 'itu', 'saya', 'aku', 'kami', 'kita', 'anda', 'kak', 'kakak',
  'min', 'admin', 'tolong', 'mohon', 'ingin', 'mau', 'bisa', 'boleh',
  'untuk', 'dengan', 'pada', 'juga', 'sudah', 'belum', 'tidak', 'ya',
  'iya', 'halo', 'hai', 'selamat', 'pagi', 'siang', 'sore', 'malam',
]);

export function tokenize(text: string): string[] {
  return text
    .toLowerCase()
    .replace(/[^a-z0-9\s]/g, ' ')
    .split(/\s+/)
    .filter((word) => word.length >= 3 && !STOPWORDS.has(word));
}

export interface FaqCandidate {
  question: string;
  keywords: string | null;
}

export function scoreFaq(message: string, faq: FaqCandidate): number {
  const messageWords = new Set(tokenize(message));
  if (messageWords.size === 0) return 0;
  let score = 0;
  for (const word of new Set(tokenize(faq.question))) {
    if (messageWords.has(word)) score += 1;
  }
  const normalized = ` ${message.toLowerCase().replace(/[^a-z0-9\s]/g, ' ')} `;
  for (const phrase of (faq.keywords ?? '')
    .split(',')
    .map((item) => item.trim().toLowerCase())
    .filter(Boolean)) {
    if (normalized.includes(` ${phrase} `) || normalized.includes(phrase)) {
      score += 2;
    }
  }
  return score;
}

export const FAQ_MIN_SCORE = 2;

export function matchFaq<T extends FaqCandidate>(
  message: string,
  faqs: T[],
): { faq: T; score: number } | null {
  let best: { faq: T; score: number } | null = null;
  for (const faq of faqs) {
    const score = scoreFaq(message, faq);
    if (score >= FAQ_MIN_SCORE && (!best || score > best.score)) {
      best = { faq, score };
    }
  }
  return best;
}
