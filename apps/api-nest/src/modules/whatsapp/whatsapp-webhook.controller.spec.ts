import { ForbiddenException } from '@nestjs/common';
import { createHmac } from 'node:crypto';
import { describe, expect, it, vi } from 'vitest';
import { WhatsAppWebhookController } from './whatsapp-webhook.controller';

function makeController(values: Record<string, string>) {
  const config = { get: vi.fn((key: string) => values[key]) };
  const queue = { enqueueIncoming: vi.fn(async () => 'job-1') };
  const controller = new WhatsAppWebhookController(
    config as never,
    queue as never,
  );
  return { controller, queue };
}

const cloudBody = {
  entry: [
    {
      changes: [
        {
          value: {
            contacts: [{ profile: { name: 'Budi' } }],
            messages: [
              {
                from: '6281234567890',
                id: 'wamid.1',
                timestamp: '1765497600',
                type: 'text',
                text: { body: 'Halo' },
              },
            ],
          },
        },
      ],
    },
  ],
};

function cloudRequest(secret?: string, signature?: string) {
  const rawBody = Buffer.from(JSON.stringify(cloudBody), 'utf8');
  const headers: Record<string, string> = {};
  if (signature !== undefined) {
    headers['x-hub-signature-256'] = signature;
  } else if (secret) {
    headers['x-hub-signature-256'] =
      'sha256=' + createHmac('sha256', secret).update(rawBody).digest('hex');
  }
  return { rawBody, headers, body: cloudBody } as never;
}

describe('WhatsAppWebhookController.verify', () => {
  it('token cocok mengembalikan hub.challenge', () => {
    const { controller } = makeController({
      'whatsapp.verifyToken': 'token-verify',
    });
    expect(controller.verify('subscribe', 'token-verify', '12345')).toBe(
      '12345',
    );
  });

  it('token salah ditolak 403', () => {
    const { controller } = makeController({
      'whatsapp.verifyToken': 'token-verify',
    });
    expect(() => controller.verify('subscribe', 'salah', '12345')).toThrow(
      ForbiddenException,
    );
  });
});

describe('WhatsAppWebhookController.cloudWebhook', () => {
  it('signature benar: pesan diantrekan, jawab received', async () => {
    const { controller, queue } = makeController({
      'whatsapp.cloudAppSecret': 'app-secret-uji',
    });
    const result = await controller.cloudWebhook(
      cloudRequest('app-secret-uji'),
    );
    expect(result).toEqual({ received: 1 });
    expect(queue.enqueueIncoming).toHaveBeenCalledWith(
      expect.objectContaining({
        provider: 'cloud',
        externalMessageId: 'wamid.1',
        body: 'Halo',
      }),
    );
  });

  it('signature salah: 403 dan tidak diantrekan', async () => {
    const { controller, queue } = makeController({
      'whatsapp.cloudAppSecret': 'app-secret-uji',
    });
    await expect(
      controller.cloudWebhook(cloudRequest(undefined, 'sha256=deadbeef')),
    ).rejects.toBeInstanceOf(ForbiddenException);
    expect(queue.enqueueIncoming).not.toHaveBeenCalled();
  });

  it('App Secret belum terisi: tetap diterima (warning di log)', async () => {
    const { controller, queue } = makeController({});
    const result = await controller.cloudWebhook(cloudRequest());
    expect(result).toEqual({ received: 1 });
    expect(queue.enqueueIncoming).toHaveBeenCalledOnce();
  });
});

describe('WhatsAppWebhookController.evolutionWebhook', () => {
  it('messages.upsert diantrekan', async () => {
    const { controller, queue } = makeController({});
    const result = await controller.evolutionWebhook({
      event: 'messages.upsert',
      data: {
        key: {
          remoteJid: '6281234567890@s.whatsapp.net',
          fromMe: false,
          id: 'evo-1',
        },
        pushName: 'Sari',
        message: { conversation: 'Halo' },
        messageTimestamp: 1765497600,
      },
    });
    expect(result).toEqual({ received: 1 });
    expect(queue.enqueueIncoming).toHaveBeenCalledWith(
      expect.objectContaining({ provider: 'evolution', body: 'Halo' }),
    );
  });

  it('event lain diabaikan', async () => {
    const { controller, queue } = makeController({});
    const result = await controller.evolutionWebhook({
      event: 'connection.update',
      data: {},
    });
    expect(result).toEqual({ received: 0, ignored: true });
    expect(queue.enqueueIncoming).not.toHaveBeenCalled();
  });
});
