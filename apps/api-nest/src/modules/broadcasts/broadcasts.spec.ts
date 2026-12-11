import { describe, expect, it, vi } from 'vitest';
import { BroadcastProcessor } from './broadcast.processor';
import { BroadcastsService } from './broadcasts.service';

// Test broadcast Tahap 6 v2 dengan Prisma + antrean palsu.
function makeBroadcastWorld() {
  const template = {
    id: 'tpl-1',
    name: 'Promo',
    body: 'Halo {{nama}}',
    isActive: true,
    deletedAt: null,
  };
  const contacts = [
    { id: 'c1', name: 'Budi', phoneNumber: '6281', optInBroadcast: true },
    { id: 'c2', name: null, phoneNumber: '6282', optInBroadcast: true },
  ];
  let broadcast: Record<string, unknown> | null = null;
  let recipients: Record<string, unknown>[] = [];
  const prisma = {
    messageTemplate: { findFirst: vi.fn(async () => template) },
    contact: { findMany: vi.fn(async () => contacts) },
    broadcast: {
      create: vi.fn(async ({ data }: never) => {
        const d = data as {
          recipients: { create: Record<string, unknown>[] };
        } & Record<string, unknown>;
        broadcast = {
          id: 'b1',
          status: 'Draft',
          sentCount: 0,
          failedCount: 0,
          sentAt: null,
          createdAt: new Date(),
          updatedAt: new Date(),
          ...d,
        };
        recipients = d.recipients.create.map((r, i) => ({
          id: `r${i + 1}`,
          status: 'Queued',
          errorMessage: null,
          sentAt: null,
          createdAt: new Date(),
          ...r,
        }));
        return broadcast;
      }),
      findUnique: vi.fn(async () =>
        broadcast
          ? {
              ...broadcast,
              messageTemplate: { name: template.name },
              recipients: recipients.map((r) => ({
                ...r,
                contact: contacts.find((c) => c.id === r.contactId),
              })),
            }
          : null,
      ),
      update: vi.fn(async ({ data }: never) => {
        Object.assign(broadcast!, data as object);
        return broadcast;
      }),
    },
    broadcastRecipient: {
      count: vi.fn(
        async ({ where }: never) =>
          recipients.filter(
            (r) => r.status === (where as { status: string }).status,
          ).length,
      ),
      findUnique: vi.fn(async ({ where }: never) => {
        const r = recipients.find(
          (x) => x.id === (where as { id: string }).id,
        );
        return r
          ? {
              ...r,
              contact: contacts.find((c) => c.id === r.contactId),
            }
          : null;
      }),
      update: vi.fn(async ({ where, data }: never) => {
        const r = recipients.find(
          (x) => x.id === (where as { id: string }).id,
        )!;
        Object.assign(r, data as object);
        return r;
      }),
    },
  };
  const config = { get: vi.fn(() => undefined) };
  const queue = { add: vi.fn(async () => ({})) };
  const service = new BroadcastsService(
    prisma as never,
    config as never,
    queue as never,
  );
  return { prisma, queue, service, getRecipients: () => recipients };
}

describe('BroadcastsService', () => {
  it('draft me-render isi per kontak opt-in', async () => {
    const world = makeBroadcastWorld();
    const draft = await world.service.create({
      messageTemplateId: 'tpl-1',
    });
    expect(draft.status).toBe('Draft');
    expect(draft.totalRecipients).toBe(2);
    expect(draft.recipients?.[0].renderedBody).toBe('Halo Budi');
    expect(draft.recipients?.[1].renderedBody).toBe('Halo Pelanggan');
  });

  it('kirim mengantrekan job idempotent dan kirim ulang ditolak 409', async () => {
    const world = makeBroadcastWorld();
    await world.service.create({ messageTemplateId: 'tpl-1' });
    const sent = await world.service.send('b1');
    expect(sent.status).toBe('Sending');
    expect(world.queue.add).toHaveBeenCalledTimes(2);
    expect(world.queue.add.mock.calls[0][2]).toMatchObject({
      jobId: 'b1:c1',
      attempts: 3,
    });
    await expect(world.service.send('b1')).rejects.toMatchObject({
      status: 409,
    });
  });
});

describe('BroadcastProcessor', () => {
  it('penerima terkirim menjadi Sent dan broadcast Completed', async () => {
    const world = makeBroadcastWorld();
    await world.service.create({ messageTemplateId: 'tpl-1' });
    await world.service.send('b1');
    const provider = {
      providerName: 'cloud',
      sendTextMessage: vi.fn(async () => undefined),
    };
    const gateway = { emitBroadcastChanged: vi.fn() };
    const processor = new BroadcastProcessor(
      world.prisma as never,
      provider as never,
      gateway as never,
    );
    const job = (recipientId: string) =>
      ({
        data: { broadcastId: 'b1', recipientId },
        opts: { attempts: 3 },
        attemptsMade: 0,
      }) as never;
    await processor.process(job('r1'));
    await processor.process(job('r2'));
    expect(provider.sendTextMessage).toHaveBeenCalledTimes(2);
    const detail = await world.service.getById('b1');
    expect(detail.status).toBe('Completed');
    expect(detail.sentCount).toBe(2);
    // Idempotent: job yang sama diproses lagi tidak mengirim ulang.
    await processor.process(job('r1'));
    expect(provider.sendTextMessage).toHaveBeenCalledTimes(2);
  });

  it('gagal di percobaan terakhir menjadi Failed + error', async () => {
    const world = makeBroadcastWorld();
    await world.service.create({ messageTemplateId: 'tpl-1' });
    await world.service.send('b1');
    const provider = {
      providerName: 'cloud',
      sendTextMessage: vi.fn(async () => {
        throw new Error('token ditolak');
      }),
    };
    const processor = new BroadcastProcessor(
      world.prisma as never,
      provider as never,
      { emitBroadcastChanged: vi.fn() } as never,
    );
    await processor.process({
      data: { broadcastId: 'b1', recipientId: 'r1' },
      opts: { attempts: 3 },
      attemptsMade: 2,
    } as never);
    const detail = await world.service.getById('b1');
    expect(detail.recipients?.[0].status).toBe('Failed');
    expect(detail.recipients?.[0].errorMessage).toContain('token ditolak');
  });
});
