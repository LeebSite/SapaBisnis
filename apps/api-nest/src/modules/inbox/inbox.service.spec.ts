import { HttpException } from '@nestjs/common';
import { describe, expect, it, vi } from 'vitest';
import { WhatsAppSendError } from '../whatsapp/providers/whatsapp-provider.interface';
import { InboxController } from './inbox.controller';
import { InboxService } from './inbox.service';

// Test Inbox Tim Tahap 2 v2 dengan Prisma palsu in-memory: satu
// percakapan, dua agent (A dan B) bergantian menangani, meniru uji
// manual dua agent di docs/PANDUAN_INBOX.md v1. Provider WhatsApp
// juga palsu, jadi tidak ada pesan yang benar-benar terkirim.

const agentA = { id: 'agent-a', fullName: 'Agent A' };
const agentB = { id: 'agent-b', fullName: 'Agent B' };

function makeWorld(status = 'Open') {
  const users = [agentA, agentB];
  const contact = {
    id: 'contact-1',
    phoneNumber: '6281234567890',
    name: 'Budi',
  };
  const conversation: Record<string, unknown> = {
    id: 'conv-1',
    contactId: contact.id,
    status,
    assignedAgentId: null,
    assignedAt: null,
    lastMessageAt: null,
    aiEnabled: true,
    createdAt: new Date('2026-12-11T07:00:00.000Z'),
    updatedAt: new Date('2026-12-11T07:00:00.000Z'),
  };
  const labels: Record<string, unknown>[] = [];
  const notes: Record<string, unknown>[] = [];
  const messages: Record<string, unknown>[] = [
    {
      id: 'msg-in-1',
      conversationId: 'conv-1',
      direction: 'In',
      sender: 'Customer',
      sentByUserId: null,
      type: 'text',
      body: 'Halo, mau pesan',
      provider: 'cloud',
      externalId: 'wamid.1',
      isRead: false,
      sentAt: new Date('2026-12-11T07:00:00.000Z'),
      createdAt: new Date('2026-12-11T07:00:00.000Z'),
    },
  ];
  let seq = 0;

  const prisma = {
    conversation: {
      findUnique: vi.fn(async ({ where, include }: never) => {
        if ((where as { id: string }).id !== conversation.id) return null;
        const inc = (include ?? {}) as Record<string, unknown>;
        return {
          ...conversation,
          ...(inc.contact ? { contact } : {}),
          ...(inc.labels ? { labels: [...labels] } : {}),
          ...(inc.notes ? { notes: [...notes].reverse() } : {}),
          ...(inc.messages ? { messages: [...messages] } : {}),
        };
      }),
      update: vi.fn(async ({ data }: never) => {
        Object.assign(conversation, data);
        return { ...conversation };
      }),
      count: vi.fn(async () => 1),
      findMany: vi.fn(async () => [
        { ...conversation, contact, labels: [...labels] },
      ]),
    },
    message: {
      create: vi.fn(async ({ data }: never) => {
        const message = {
          id: `msg-out-${++seq}`,
          externalId: null,
          isRead: false,
          createdAt: new Date(),
          ...(data as Record<string, unknown>),
        };
        messages.push(message);
        return message;
      }),
      updateMany: vi.fn(async ({ where, data }: never) => {
        const ids = (where as { id: { in: string[] } }).id.in;
        for (const m of messages) {
          if (ids.includes(m.id as string)) Object.assign(m, data);
        }
        return { count: ids.length };
      }),
      findMany: vi.fn(async () => [...messages].reverse()),
    },
    conversationLabel: {
      create: vi.fn(async ({ data }: never) => {
        const d = data as { label: string };
        if (labels.some((l) => l.label === d.label)) {
          throw Object.assign(new Error('unique'), { code: 'P2002' });
        }
        const label = {
          id: `label-${++seq}`,
          createdAt: new Date(),
          ...d,
        };
        labels.push(label);
        return label;
      }),
    },
    conversationNote: {
      create: vi.fn(async ({ data }: never) => {
        const note = { id: `note-${++seq}`, createdAt: new Date(), ...data };
        notes.push(note);
        return note;
      }),
    },
    user: {
      findUnique: vi.fn(async ({ where }: never) => {
        const user = users.find((u) => u.id === (where as { id: string }).id);
        return user ? { id: user.id } : null;
      }),
      findMany: vi.fn(async ({ where }: never) => {
        const ids = (where as { id: { in: string[] } }).id.in;
        return users.filter((u) => ids.includes(u.id));
      }),
    },
  };

  const provider = {
    providerName: 'cloud' as const,
    sendTextMessage: vi.fn(async () => undefined),
  };

  const service = new InboxService(prisma as never, provider as never);
  return { service, prisma, provider, conversation, labels, notes, messages };
}

async function expectHttpError(
  promise: Promise<unknown>,
  status: number,
  code: string,
) {
  const error = await promise.catch((e: unknown) => e);
  expect(error).toBeInstanceOf(HttpException);
  expect((error as HttpException).getStatus()).toBe(status);
  expect((error as HttpException).getResponse()).toMatchObject({ code });
}

describe('InboxService — dua agent bergantian', () => {
  it('assign A, balas A, lalu assign B dan balas B', async () => {
    const w = makeWorld();

    const assignedA = await w.service.assign('conv-1', agentA.id);
    expect(assignedA.assignedAgentId).toBe(agentA.id);
    expect(assignedA.assignedAgentName).toBe('Agent A');

    const replyA = await w.service.reply(
      'conv-1',
      'Halo, saya Agent A.',
      agentA.id,
    );
    expect(replyA.message).toMatchObject({
      direction: 'Out',
      sender: 'Agent',
      sentByUserId: agentA.id,
      body: 'Halo, saya Agent A.',
    });
    expect(w.provider.sendTextMessage).toHaveBeenCalledWith(
      '6281234567890',
      'Halo, saya Agent A.',
    );

    // Agent B mengambil alih percakapan yang sama.
    const assignedB = await w.service.assign('conv-1', agentB.id);
    expect(assignedB.assignedAgentId).toBe(agentB.id);
    expect(assignedB.assignedAgentName).toBe('Agent B');

    const replyB = await w.service.reply(
      'conv-1',
      'Saya Agent B, lanjutkan ya.',
      agentB.id,
    );
    expect(replyB.message.sentByUserId).toBe(agentB.id);

    // Riwayat menunjukkan dua balasan keluar dari agent yang berbeda,
    // penanggung jawab terakhir Agent B.
    const detail = await w.service.getDetail('conv-1');
    const keluar = detail.messages.filter((m) => m.direction === 'Out');
    expect(keluar.map((m) => m.sentByUserId)).toEqual([agentA.id, agentB.id]);
    expect(detail.assignedAgentId).toBe(agentB.id);
    expect(w.provider.sendTextMessage).toHaveBeenCalledTimes(2);
  });

  it('lepas assign mengembalikan percakapan tidak bertuan', async () => {
    const w = makeWorld();
    await w.service.assign('conv-1', agentA.id);
    const detail = await w.service.assign('conv-1', null);
    expect(detail.assignedAgentId).toBeNull();
    expect(detail.assignedAgentName).toBeNull();
    expect(w.conversation.assignedAt).toBeNull();
  });

  it('assign ke agent yang tidak ada ditolak 404', async () => {
    const w = makeWorld();
    await expectHttpError(
      w.service.assign('conv-1', 'agent-hantu'),
      404,
      'not_found',
    );
  });
});

describe('InboxService — label dan catatan', () => {
  it('label duplikat (tanpa huruf besar-kecil) ditolak 409', async () => {
    const w = makeWorld();
    const label = await w.service.addLabel('conv-1', ' vip ', agentA);
    expect(label).toMatchObject({ label: 'vip', createdBy: 'Agent A' });

    // Agent lain menambah label yang sama dengan huruf berbeda.
    await expectHttpError(
      w.service.addLabel('conv-1', 'VIP', agentB),
      409,
      'conflict',
    );
    expect(w.labels).toHaveLength(1);
  });

  it('catatan internal tersimpan dengan nama penulisnya', async () => {
    const w = makeWorld();
    const note = await w.service.addNote(
      'conv-1',
      'Pelanggan minta dikirim besok pagi.',
      agentB,
    );
    expect(note).toMatchObject({
      body: 'Pelanggan minta dikirim besok pagi.',
      createdByUserId: agentB.id,
      createdBy: 'Agent B',
    });
    // Catatan tidak dikirim ke pelanggan.
    expect(w.provider.sendTextMessage).not.toHaveBeenCalled();

    const detail = await w.service.getDetail('conv-1');
    expect(detail.notes).toHaveLength(1);
    expect(detail.notes[0].createdBy).toBe('Agent B');
  });
});

describe('InboxService — status dan balasan', () => {
  it('membalas percakapan Resolved membukanya lagi menjadi Open', async () => {
    const w = makeWorld('Resolved');
    const result = await w.service.reply('conv-1', 'Masih ada stok?', agentA.id);
    expect(result.wasReopened).toBe(true);
    expect(w.conversation.status).toBe('Open');
  });

  it('provider gagal menjawab 502 dan balasan tidak tersimpan', async () => {
    const w = makeWorld('Resolved');
    w.provider.sendTextMessage.mockRejectedValueOnce(
      new WhatsAppSendError(
        'whatsapp_send_failed',
        'Meta menolak pesan: di luar jendela 24 jam.',
      ),
    );

    await expectHttpError(
      w.service.reply('conv-1', 'Halo lagi', agentA.id),
      502,
      'whatsapp_send_failed',
    );
    expect(w.prisma.message.create).not.toHaveBeenCalled();
    expect(w.messages).toHaveLength(1); // hanya pesan masuk awal
    expect(w.conversation.status).toBe('Resolved'); // tidak ikut berubah
  });

  it('ubah status dan status tidak dikenal ditolak 400', async () => {
    const w = makeWorld();
    const detail = await w.service.changeStatus('conv-1', 'pending');
    expect(detail.status).toBe('Pending');
    await expectHttpError(
      w.service.changeStatus('conv-1', 'Tutup'),
      400,
      'validation',
    );
  });

  it('membaca detail menandai pesan masuk sebagai sudah dibaca', async () => {
    const w = makeWorld();
    const detail = await w.service.getDetail('conv-1');
    expect(detail.messages[0].isRead).toBe(true);
    expect(w.prisma.message.updateMany).toHaveBeenCalledOnce();
  });

  it('percakapan tidak ditemukan ditolak 404', async () => {
    const w = makeWorld();
    await expectHttpError(w.service.getDetail('conv-hantu'), 404, 'not_found');
    await expectHttpError(
      w.service.reply('conv-hantu', 'Halo', agentA.id),
      404,
      'not_found',
    );
  });
});

describe('InboxController — event realtime', () => {
  it('balas, assign, label, dan catatan menyiarkan event gateway', async () => {
    const w = makeWorld('Resolved');
    const gateway = {
      emitMessageSent: vi.fn(),
      emitConversationAssigned: vi.fn(),
      emitConversationStatusChanged: vi.fn(),
      emitConversationLabelAdded: vi.fn(),
      emitConversationNoteAdded: vi.fn(),
    };
    const controller = new InboxController(w.service, gateway as never);
    const user = {
      ...agentA,
      email: 'a@demo.id',
      roles: ['User'],
      permissions: ['inbox.read', 'inbox.reply', 'inbox.assign', 'inbox.manage'],
    };

    // Balasan membuka lagi percakapan Resolved: dua event terkirim.
    await controller.reply('conv-1', { body: 'Halo lagi' }, user);
    expect(gateway.emitMessageSent).toHaveBeenCalledOnce();
    expect(gateway.emitConversationStatusChanged).toHaveBeenCalledWith(
      expect.objectContaining({ status: 'Open' }),
    );

    await controller.assign('conv-1', { agentId: agentB.id });
    expect(gateway.emitConversationAssigned).toHaveBeenCalledWith(
      expect.objectContaining({ assignedAgentId: agentB.id }),
    );

    await controller.addLabel('conv-1', { label: 'vip' }, user);
    expect(gateway.emitConversationLabelAdded).toHaveBeenCalledWith(
      'conv-1',
      expect.objectContaining({ label: 'vip' }),
    );

    await controller.addNote('conv-1', { body: 'Catatan A' }, user);
    expect(gateway.emitConversationNoteAdded).toHaveBeenCalledWith(
      'conv-1',
      expect.objectContaining({ body: 'Catatan A' }),
    );
  });
});
