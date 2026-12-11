import { Injectable } from '@nestjs/common';
import { BookingStatus } from '@prisma/client';
import { PrismaService } from '../../common/prisma/prisma.service';
import { FaqsService } from '../faqs/faqs.service';
import { HANDOFF_MESSAGE, type AiComposeResult } from './ai.types';

// AI agent provider "rule" (bawaan, tanpa kunci API), meniru
// RuleBasedAiAgentService v1. Urutan jawaban:
// 1. minta manusia -> handoff
// 2. sapaan singkat -> sambutan
// 3. FAQ toko cocok -> jawaban FAQ apa adanya
// 4. katalog & harga -> daftar item tersedia / detail item
// 5. slot booking -> jam kosong 09.00-21.00 WIB tanggal yang disebut
// 6. di luar itu -> handoff
// AI hanya memberi informasi, tidak membuat order/booking.
const HUMAN_KEYWORDS = [
  'admin',
  'manusia',
  'customer service',
  'operator',
  'sambungkan',
  'cs',
];
const GREETINGS = [
  'halo',
  'hai',
  'hello',
  'selamat pagi',
  'selamat siang',
  'selamat sore',
  'selamat malam',
  'assalamualaikum',
];
const CATALOG_KEYWORDS = ['harga', 'menu', 'katalog', 'produk', 'daftar'];
const SLOT_KEYWORDS = ['slot', 'booking', 'jadwal', 'kosong', 'reservasi'];

@Injectable()
export class RuleBasedAiService {
  constructor(
    private readonly prisma: PrismaService,
    private readonly faqs: FaqsService,
  ) {}

  async compose(message: string): Promise<AiComposeResult> {
    const text = message.toLowerCase().trim();

    if (HUMAN_KEYWORDS.some((word) => containsWord(text, word))) {
      return {
        action: 'handoff',
        body: HANDOFF_MESSAGE,
        reason: 'Pelanggan meminta disambungkan ke manusia.',
      };
    }

    if (
      GREETINGS.some((word) => text === word || text.startsWith(`${word} `)) &&
      text.split(/\s+/).length <= 4
    ) {
      return {
        action: 'reply',
        body: 'Halo, selamat datang. Ada yang bisa kami bantu? Kakak bisa bertanya soal produk, harga, atau jadwal booking.',
      };
    }

    const faq = await this.faqs.match(message);
    if (faq) {
      return { action: 'reply', body: faq.answer };
    }

    const catalog = await this.catalogReply(text);
    if (catalog) return catalog;

    if (SLOT_KEYWORDS.some((word) => containsWord(text, word))) {
      return { action: 'reply', body: await this.slotReply(text) };
    }

    return {
      action: 'handoff',
      body: HANDOFF_MESSAGE,
      reason: 'Pertanyaan di luar cakupan FAQ, katalog, dan slot booking.',
    };
  }

  private async catalogReply(
    text: string,
  ): Promise<AiComposeResult | null> {
    const items = await this.prisma.catalogItem.findMany({
      orderBy: { name: 'asc' },
      take: 50,
    });
    const named = items.find((item) =>
      text.includes(item.name.toLowerCase()),
    );
    if (named) {
      return {
        action: 'reply',
        body: named.isAvailable
          ? `${named.name} tersedia, harganya ${formatRupiah(Number(named.price))}.${named.description ? ` ${named.description}` : ''}`
          : `Maaf, ${named.name} sedang habis.`,
      };
    }
    if (!CATALOG_KEYWORDS.some((word) => containsWord(text, word))) {
      return null;
    }
    const available = items.filter((item) => item.isAvailable).slice(0, 5);
    if (available.length === 0) {
      return {
        action: 'reply',
        body: 'Maaf, saat ini belum ada item yang tersedia.',
      };
    }
    const lines = available.map(
      (item) => `- ${item.name}: ${formatRupiah(Number(item.price))}`,
    );
    return {
      action: 'reply',
      body: `Berikut daftar kami:\n${lines.join('\n')}\nSilakan beri tahu bila ingin memesan, admin kami akan membantu.`,
    };
  }

  private async slotReply(text: string): Promise<string> {
    const date = parseRequestedDate(text);
    const dayStartWib = wibDayStartUtc(date);
    const dayEndWib = new Date(dayStartWib.getTime() + 24 * 60 * 60 * 1000);
    const bookings = await this.prisma.booking.findMany({
      where: {
        status: { not: BookingStatus.Cancelled },
        startAt: { lt: dayEndWib },
        endAt: { gt: dayStartWib },
      },
    });
    const freeHours: string[] = [];
    for (let hour = 9; hour < 21; hour += 1) {
      const slotStart = new Date(
        dayStartWib.getTime() + hour * 60 * 60 * 1000,
      );
      const slotEnd = new Date(slotStart.getTime() + 60 * 60 * 1000);
      const booked = bookings.some(
        (booking) => booking.startAt < slotEnd && booking.endAt > slotStart,
      );
      if (!booked) {
        freeHours.push(
          `${String(hour).padStart(2, '0')}.00-${String(hour + 1).padStart(2, '0')}.00`,
        );
      }
    }
    const label = date.toLocaleDateString('id-ID', {
      weekday: 'long',
      day: 'numeric',
      month: 'long',
      year: 'numeric',
      timeZone: 'Asia/Jakarta',
    });
    if (freeHours.length === 0) {
      return `Maaf, jadwal ${label} sudah penuh. Silakan coba tanggal lain.`;
    }
    return `Slot kosong ${label} (WIB): ${freeHours.join(', ')}. Beri tahu jam pilihan Kakak, admin kami akan membantu booking.`;
  }
}

function containsWord(text: string, word: string): boolean {
  return new RegExp(`(^|[^a-z0-9])${escapeRegExp(word)}([^a-z0-9]|$)`).test(
    text,
  );
}

function escapeRegExp(value: string): string {
  return value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

function formatRupiah(value: number): string {
  return `Rp${value.toLocaleString('id-ID')}`;
}

// Tanggal yang disebut pelanggan: "hari ini", "besok", "lusa", atau
// dd/mm/yyyy. Bawaan hari ini (WIB).
export function parseRequestedDate(text: string, now = new Date()): Date {
  const match = text.match(/(\d{1,2})[/-](\d{1,2})[/-](\d{4})/);
  if (match) {
    const [, day, month, year] = match;
    return new Date(Date.UTC(Number(year), Number(month) - 1, Number(day)));
  }
  const wibNow = new Date(now.getTime() + 7 * 60 * 60 * 1000);
  const base = new Date(
    Date.UTC(wibNow.getUTCFullYear(), wibNow.getUTCMonth(), wibNow.getUTCDate()),
  );
  if (text.includes('lusa')) base.setUTCDate(base.getUTCDate() + 2);
  else if (text.includes('besok')) base.setUTCDate(base.getUTCDate() + 1);
  return base;
}

// Awal hari WIB (UTC+7) sebagai instant UTC untuk tanggal kalender
// yang diwakili Date UTC tengah malam.
function wibDayStartUtc(calendarDate: Date): Date {
  return new Date(calendarDate.getTime() - 7 * 60 * 60 * 1000);
}
