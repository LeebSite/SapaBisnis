import { afterEach, describe, expect, it, vi } from 'vitest';
import { CloudWhatsAppProvider } from './cloud-whatsapp.provider';
import { EvolutionWhatsAppProvider } from './evolution-whatsapp.provider';
import { createWhatsAppProvider } from './whatsapp-provider.factory';

function makeConfig(values: Record<string, string>) {
  return { get: vi.fn((key: string) => values[key]) } as never;
}

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('createWhatsAppProvider (fail fast)', () => {
  it('cloud tanpa token gagal dengan pesan jelas', () => {
    const config = makeConfig({ 'whatsapp.provider': 'cloud' });
    expect(() => createWhatsAppProvider(config)).toThrow(
      'WHATSAPP_CLOUD_TOKEN belum diisi',
    );
  });

  it('cloud token CHANGE_ME dianggap belum diisi', () => {
    const config = makeConfig({
      'whatsapp.provider': 'cloud',
      'whatsapp.cloudToken': 'CHANGE_ME',
      'whatsapp.cloudPhoneNumberId': '123',
    });
    expect(() => createWhatsAppProvider(config)).toThrow(
      'WHATSAPP_CLOUD_TOKEN belum diisi',
    );
  });

  it('cloud tanpa phone number id gagal', () => {
    const config = makeConfig({
      'whatsapp.provider': 'cloud',
      'whatsapp.cloudToken': 'token-asli',
    });
    expect(() => createWhatsAppProvider(config)).toThrow(
      'WHATSAPP_CLOUD_PHONE_NUMBER_ID belum diisi',
    );
  });

  it('evolution tanpa API key gagal', () => {
    const config = makeConfig({ 'whatsapp.provider': 'evolution' });
    expect(() => createWhatsAppProvider(config)).toThrow(
      'EVOLUTION_API_KEY belum diisi',
    );
  });

  it('provider tidak dikenal gagal', () => {
    const config = makeConfig({ 'whatsapp.provider': 'telegram' });
    expect(() => createWhatsAppProvider(config)).toThrow('tidak dikenal');
  });

  it('konfigurasi lengkap membuat provider yang benar', () => {
    const cloud = createWhatsAppProvider(
      makeConfig({
        'whatsapp.provider': 'cloud',
        'whatsapp.cloudToken': 'token-asli',
        'whatsapp.cloudPhoneNumberId': '123',
      }),
    );
    expect(cloud.providerName).toBe('cloud');
    const evolution = createWhatsAppProvider(
      makeConfig({
        'whatsapp.provider': 'evolution',
        'whatsapp.evolutionApiKey': 'kunci-asli',
      }),
    );
    expect(evolution.providerName).toBe('evolution');
  });
});

describe('CloudWhatsAppProvider.sendTextMessage', () => {
  it('POST ke Graph API dengan nomor ternormalisasi dan Bearer token', async () => {
    const fetchMock = vi.fn(async () => new Response('{}', { status: 200 }));
    vi.stubGlobal('fetch', fetchMock);
    const provider = new CloudWhatsAppProvider(
      makeConfig({
        'whatsapp.cloudToken': 'token-asli',
        'whatsapp.cloudPhoneNumberId': '12345',
      }),
    );

    await provider.sendTextMessage('0812-3456-7890', 'Halo');

    expect(fetchMock).toHaveBeenCalledOnce();
    const [url, init] = fetchMock.mock.calls[0] as unknown as [
      string,
      RequestInit,
    ];
    expect(url).toBe('https://graph.facebook.com/v21.0/12345/messages');
    expect(init.method).toBe('POST');
    expect((init.headers as Record<string, string>).Authorization).toBe(
      'Bearer token-asli',
    );
    expect(JSON.parse(init.body as string)).toEqual({
      messaging_product: 'whatsapp',
      recipient_type: 'individual',
      to: '6281234567890',
      type: 'text',
      text: { body: 'Halo' },
    });
  });

  it('ditolak provider menjadi error yang jelas', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => new Response('nope', { status: 401 })),
    );
    const provider = new CloudWhatsAppProvider(
      makeConfig({
        'whatsapp.cloudToken': 'token-asli',
        'whatsapp.cloudPhoneNumberId': '12345',
      }),
    );
    await expect(
      provider.sendTextMessage('6281234567890', 'Halo'),
    ).rejects.toThrow('Meta Cloud API menolak pesan (401)');
  });

  it('nomor atau isi kosong ditolak sebelum HTTP', async () => {
    const provider = new CloudWhatsAppProvider(makeConfig({}));
    await expect(provider.sendTextMessage('', 'Halo')).rejects.toThrow(
      'wajib diisi',
    );
    await expect(
      provider.sendTextMessage('6281234567890', '  '),
    ).rejects.toThrow('wajib diisi');
  });
});

describe('EvolutionWhatsAppProvider.sendTextMessage', () => {
  it('POST message/sendText/{instance} dengan header apikey', async () => {
    const fetchMock = vi.fn(async () => new Response('{}', { status: 201 }));
    vi.stubGlobal('fetch', fetchMock);
    const provider = new EvolutionWhatsAppProvider(
      makeConfig({
        'whatsapp.evolutionUrl': 'http://evolution:8080/',
        'whatsapp.evolutionInstance': 'default',
        'whatsapp.evolutionApiKey': 'kunci-asli',
      }),
    );

    await provider.sendTextMessage('+62 812-3456-7890', 'Halo');

    const [url, init] = fetchMock.mock.calls[0] as unknown as [
      string,
      RequestInit,
    ];
    expect(url).toBe('http://evolution:8080/message/sendText/default');
    expect((init.headers as Record<string, string>).apikey).toBe(
      'kunci-asli',
    );
    expect(JSON.parse(init.body as string)).toEqual({
      number: '6281234567890',
      text: 'Halo',
    });
  });
});
