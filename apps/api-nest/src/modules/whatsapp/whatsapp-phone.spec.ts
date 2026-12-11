import { describe, expect, it } from 'vitest';
import { normalizeWhatsAppPhone } from './whatsapp-phone';

describe('normalizeWhatsAppPhone', () => {
  it('membuang +, spasi, dan tanda hubung', () => {
    expect(normalizeWhatsAppPhone(' +62 812-3456-7890 ')).toBe(
      '6281234567890',
    );
  });

  it('mengambil nomor dari remoteJid Evolution', () => {
    expect(normalizeWhatsAppPhone('6281234567890@s.whatsapp.net')).toBe(
      '6281234567890',
    );
  });

  it('mengubah nomor lokal 08 menjadi 628', () => {
    expect(normalizeWhatsAppPhone('0812-3456-7890')).toBe('6281234567890');
  });

  it('mengembalikan string kosong bila tidak ada digit', () => {
    expect(normalizeWhatsAppPhone('')).toBe('');
    expect(normalizeWhatsAppPhone(null)).toBe('');
    expect(normalizeWhatsAppPhone(undefined)).toBe('');
    expect(normalizeWhatsAppPhone('bukan nomor')).toBe('');
  });
});
