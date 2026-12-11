import { describe, expect, it, vi } from 'vitest';
import { matchFaq, scoreFaq } from '../faqs/faq-matcher';
import { renderTemplate } from '../templates/template-renderer';
import { TemplatesService } from '../templates/templates.service';

// Test template + FAQ Tahap 6 v2 dengan Prisma palsu in-memory.
describe('renderTemplate', () => {
  it('mengganti {{nama}} dan {{nomor}}', () => {
    expect(
      renderTemplate('Halo {{nama}}, nomor {{nomor}}', {
        name: 'Budi',
        phoneNumber: '628123',
      }),
    ).toBe('Halo Budi, nomor 628123');
  });

  it('nama kosong menjadi Pelanggan', () => {
    expect(
      renderTemplate('Halo {{nama}}', { name: null, phoneNumber: '628' }),
    ).toBe('Halo Pelanggan');
  });
});

describe('faq matcher', () => {
  const faqs = [
    {
      question: 'Jam berapa toko buka?',
      keywords: 'jam buka, operasional',
    },
    { question: 'Bagaimana cara memesan?', keywords: 'cara pesan, order' },
  ];

  it('frasa keyword utuh memberi skor cukup', () => {
    const found = matchFaq('kak jam buka toko jam berapa ya', faqs);
    expect(found?.faq.question).toContain('Jam berapa');
    expect(found!.score).toBeGreaterThanOrEqual(2);
  });

  it('satu kata sama saja tidak cukup (skor minimal 2)', () => {
    expect(scoreFaq('toko', faqs[0])).toBeLessThan(2);
    expect(matchFaq('toko', faqs)).toBeNull();
  });
});

describe('TemplatesService', () => {
  it('nama duplikat ditolak 409', async () => {
    const prisma = {
      messageTemplate: {
        create: vi.fn(async () => {
          throw { code: 'P2002' };
        }),
      },
    };
    const service = new TemplatesService(prisma as never);
    await expect(
      service.create({ name: 'Promo', body: 'Halo' }),
    ).rejects.toMatchObject({ status: 409 });
  });

  it('template dipakai broadcast draft tidak bisa dihapus', async () => {
    const prisma = {
      messageTemplate: {
        findFirst: vi.fn(async () => ({ id: 't1', deletedAt: null })),
        update: vi.fn(),
      },
      broadcast: { findFirst: vi.fn(async () => ({ id: 'b1' })) },
    };
    const service = new TemplatesService(prisma as never);
    await expect(service.remove('t1')).rejects.toMatchObject({
      status: 409,
    });
    expect(prisma.messageTemplate.update).not.toHaveBeenCalled();
  });
});
