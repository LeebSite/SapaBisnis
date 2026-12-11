import { describe, expect, it, vi } from 'vitest';
import { IncomingMessageService } from './incoming-message.service';
import type { IncomingWhatsAppMessage } from './whatsapp.types';

const input: IncomingWhatsAppMessage = {
  provider: 'cloud',
  externalMessageId: 'wamid.1',
  fromPhoneNumber: '+62 812-3456-7890',
  senderName: 'Budi',
  body: 'Halo, mau pesan',
  messageType: 'text',
  sentAt: '2026-12-11T07:00:00.000Z',
};

function makePrisma(overrides: Record<string, unknown> = {}) {
  const contact = {
    id: 'contact-1',
    phoneNumber: '6281234567890',
    name: 'Budi',
    source: 'cloud',
  };
  const conversation = {
    id: 'conv-1',
    contactId: 'contact-1',
    status: 'Open',
    aiEnabled: true,
  };
  const message = {
    id: 'msg-1',
    conversationId: 'conv-1',
    body: input.body,
    type: 'text',
    sentAt: new Date(input.sentAt),
  };
  return {
    contact: {
      findUnique: vi.fn(async () => null),
      findUniqueOrThrow: vi.fn(async () => contact),
      create: vi.fn(async () => contact),
      update: vi.fn(async () => contact),
    },
    conversation: {
      findFirst: vi.fn(async () => null),
      create: vi.fn(async () => conversation),
      update: vi.fn(async () => conversation),
    },
    message: {
      findFirst: vi.fn(async () => null),
      create: vi.fn(async () => message),
    },
    ...overrides,
  };
}

describe('IncomingMessageService.process', () => {
  it('pesan pertama membuat Contact + Conversation + Message', async () => {
    const prisma = makePrisma();
    const service = new IncomingMessageService(prisma as never);

    const result = await service.process(input);

    expect(prisma.contact.create).toHaveBeenCalledWith({
      data: expect.objectContaining({
        phoneNumber: '6281234567890',
        name: 'Budi',
        source: 'cloud',
      }),
    });
    expect(prisma.conversation.create).toHaveBeenCalledOnce();
    expect(prisma.message.create).toHaveBeenCalledWith({
      data: expect.objectContaining({
        conversationId: 'conv-1',
        direction: 'In',
        sender: 'Customer',
        provider: 'cloud',
        externalId: 'wamid.1',
        body: 'Halo, mau pesan',
      }),
    });
    expect(prisma.conversation.update).toHaveBeenCalledWith({
      where: { id: 'conv-1' },
      data: { lastMessageAt: new Date(input.sentAt) },
    });
    expect(result).toMatchObject({
      conversationId: 'conv-1',
      messageId: 'msg-1',
      phoneNumber: '6281234567890',
      contactName: 'Budi',
      isNew: true,
    });
  });

  it('duplikat ExternalId tidak disimpan ulang (isNew false)', async () => {
    const prisma = makePrisma();
    prisma.message.findFirst = vi.fn(async () => ({
      id: 'msg-1',
      conversationId: 'conv-1',
      body: input.body,
      type: 'text',
      sentAt: new Date(input.sentAt),
      conversation: {
        aiEnabled: true,
        contact: { phoneNumber: '6281234567890', name: 'Budi' },
      },
    })) as never;
    const service = new IncomingMessageService(prisma as never);

    const result = await service.process(input);

    expect(result.isNew).toBe(false);
    expect(result.messageId).toBe('msg-1');
    expect(prisma.message.create).not.toHaveBeenCalled();
    expect(prisma.contact.create).not.toHaveBeenCalled();
  });

  it('kontak lama dipakai lagi, nama kosong diisi dari pengirim', async () => {
    const prisma = makePrisma();
    const existing = {
      id: 'contact-1',
      phoneNumber: '6281234567890',
      name: null,
      source: 'cloud',
    };
    prisma.contact.findUnique = vi.fn(async () => existing) as never;
    prisma.contact.update = vi.fn(async () => ({
      ...existing,
      name: 'Budi',
    })) as never;
    prisma.conversation.findFirst = vi.fn(async () => ({
      id: 'conv-1',
      contactId: 'contact-1',
      status: 'Open',
      aiEnabled: true,
    })) as never;
    const service = new IncomingMessageService(prisma as never);

    const result = await service.process(input);

    expect(prisma.contact.create).not.toHaveBeenCalled();
    expect(prisma.contact.update).toHaveBeenCalledWith({
      where: { id: 'contact-1' },
      data: expect.objectContaining({ name: 'Budi' }),
    });
    expect(prisma.conversation.create).not.toHaveBeenCalled();
    expect(result.isNew).toBe(true);
  });

  it('nomor tidak valid dan isi kosong ditolak', async () => {
    const service = new IncomingMessageService(makePrisma() as never);
    await expect(
      service.process({ ...input, fromPhoneNumber: 'bukan nomor' }),
    ).rejects.toThrow('Nomor pengirim tidak valid');
    await expect(service.process({ ...input, body: '  ' })).rejects.toThrow(
      'Isi pesan kosong',
    );
  });
});
