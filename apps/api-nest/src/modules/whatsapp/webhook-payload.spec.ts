import { createHmac } from 'node:crypto';
import { describe, expect, it } from 'vitest';
import {
  parseCloudWebhook,
  parseEvolutionWebhook,
  verifyCloudSignature,
} from './webhook-payload';

const cloudPayload = {
  entry: [
    {
      changes: [
        {
          value: {
            contacts: [{ profile: { name: 'Budi' }, wa_id: '6281234567890' }],
            messages: [
              {
                from: '6281234567890',
                id: 'wamid.1',
                timestamp: '1765497600',
                type: 'text',
                text: { body: 'Halo, mau pesan' },
              },
              {
                from: '6281234567890',
                id: 'wamid.2',
                timestamp: '1765497660',
                type: 'image',
                image: { id: 'media-1' },
              },
            ],
          },
        },
      ],
    },
  ],
};

describe('parseCloudWebhook', () => {
  it('membaca pesan teks dan nama pengirim', () => {
    const messages = parseCloudWebhook(cloudPayload);
    expect(messages).toHaveLength(2);
    expect(messages[0]).toMatchObject({
      provider: 'cloud',
      externalMessageId: 'wamid.1',
      fromPhoneNumber: '6281234567890',
      senderName: 'Budi',
      body: 'Halo, mau pesan',
      messageType: 'text',
    });
    expect(messages[0].sentAt).toBe(
      new Date(1765497600 * 1000).toISOString(),
    );
  });

  it('pesan media menjadi placeholder [Pesan image]', () => {
    const messages = parseCloudWebhook(cloudPayload);
    expect(messages[1].body).toBe('[Pesan image]');
    expect(messages[1].messageType).toBe('image');
  });

  it('payload status (tanpa messages) menghasilkan daftar kosong', () => {
    expect(
      parseCloudWebhook({ entry: [{ changes: [{ value: { statuses: [] } }] }] }),
    ).toEqual([]);
    expect(parseCloudWebhook(null)).toEqual([]);
    expect(parseCloudWebhook({})).toEqual([]);
  });
});

const evolutionPayload = {
  event: 'messages.upsert',
  data: {
    key: {
      remoteJid: '6281234567890@s.whatsapp.net',
      fromMe: false,
      id: 'evo-1',
    },
    pushName: 'Sari',
    message: { conversation: 'Halo dari Evolution' },
    messageTimestamp: 1765497600,
  },
};

describe('parseEvolutionWebhook', () => {
  it('membaca messages.upsert', () => {
    expect(parseEvolutionWebhook(evolutionPayload)).toMatchObject({
      provider: 'evolution',
      externalMessageId: 'evo-1',
      fromPhoneNumber: '6281234567890@s.whatsapp.net',
      senderName: 'Sari',
      body: 'Halo dari Evolution',
      messageType: 'text',
    });
  });

  it('membaca extendedTextMessage dan caption gambar', () => {
    const extended = structuredClone(evolutionPayload);
    extended.data.message = {
      extendedTextMessage: { text: 'teks panjang' },
    } as never;
    expect(parseEvolutionWebhook(extended)?.body).toBe('teks panjang');

    const image = structuredClone(evolutionPayload);
    image.data.message = { imageMessage: { caption: 'foto menu' } } as never;
    expect(parseEvolutionWebhook(image)?.body).toBe('foto menu');
  });

  it('mengabaikan event lain dan pesan dari nomor sendiri', () => {
    expect(
      parseEvolutionWebhook({ ...evolutionPayload, event: 'messages.update' }),
    ).toBeNull();
    const fromMe = structuredClone(evolutionPayload);
    fromMe.data.key.fromMe = true;
    expect(parseEvolutionWebhook(fromMe)).toBeNull();
    expect(parseEvolutionWebhook(null)).toBeNull();
  });
});

describe('verifyCloudSignature', () => {
  const secret = 'app-secret-uji';
  const raw = Buffer.from(JSON.stringify({ halo: 'dunia' }), 'utf8');
  const valid =
    'sha256=' + createHmac('sha256', secret).update(raw).digest('hex');

  it('signature benar diterima', () => {
    expect(verifyCloudSignature(raw, valid, secret)).toBe(true);
  });

  it('signature salah, hilang, atau tanpa prefix ditolak', () => {
    expect(verifyCloudSignature(raw, 'sha256=deadbeef', secret)).toBe(false);
    expect(verifyCloudSignature(raw, undefined, secret)).toBe(false);
    expect(verifyCloudSignature(raw, valid.slice(7), secret)).toBe(false);
    expect(
      verifyCloudSignature(Buffer.from('{}'), valid, secret),
    ).toBe(false);
  });
});
