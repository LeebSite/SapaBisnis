import { describe, expect, it, vi } from 'vitest';
import { IncomingMessageHooksService } from '../whatsapp/incoming-message-hooks.service';
import { AiAgentService } from './ai-agent.service';
import { RuleBasedAiService } from './rule-based-ai.service';

// Test AI agent Tahap 6 v2 dengan Prisma/provider palsu.
function makeRuleWorld() {
  const prisma = {
    catalogItem: {
      findMany: vi.fn(async () => [
        {
          id: 'i1',
          name: 'Kaos Polos',
          description: 'Katun combed',
          price: 75000,
          isAvailable: true,
        },
        {
          id: 'i2',
          name: 'Hoodie',
          description: null,
          price: 150000,
          isAvailable: false,
        },
      ]),
    },
    booking: { findMany: vi.fn(async () => []) },
  };
  const faqs = {
    match: vi.fn(async (message: string) =>
      message.toLowerCase().includes('jam buka')
        ? { answer: 'Kami buka 09.00-21.00 WIB.' }
        : null,
    ),
  };
  return new RuleBasedAiService(prisma as never, faqs as never);
}

describe('RuleBasedAiService', () => {
  it('minta manusia -> handoff', async () => {
    const result = await makeRuleWorld().compose('sambungkan ke admin dong');
    expect(result.action).toBe('handoff');
  });

  it('sapaan singkat -> sambutan', async () => {
    const result = await makeRuleWorld().compose('halo');
    expect(result.action).toBe('reply');
    expect(result.body).toContain('selamat datang');
  });

  it('FAQ cocok -> jawaban FAQ apa adanya', async () => {
    const result = await makeRuleWorld().compose('jam buka toko kapan?');
    expect(result.body).toBe('Kami buka 09.00-21.00 WIB.');
  });

  it('tanya harga -> daftar katalog tersedia saja', async () => {
    const result = await makeRuleWorld().compose('harga produk apa saja?');
    expect(result.body).toContain('Kaos Polos');
    expect(result.body).not.toContain('Hoodie');
  });

  it('item habis dijawab habis', async () => {
    const result = await makeRuleWorld().compose('hoodie masih ada?');
    expect(result.body).toContain('sedang habis');
  });

  it('tanya slot besok -> jam kosong WIB', async () => {
    const result = await makeRuleWorld().compose('slot booking besok kosong?');
    expect(result.action).toBe('reply');
    expect(result.body).toContain('09.00-10.00');
  });

  it('di luar cakupan -> handoff', async () => {
    const result = await makeRuleWorld().compose('cuaca di mars bagaimana?');
    expect(result.action).toBe('handoff');
  });
});

function makeAgentWorld(options: {
  enabled?: boolean;
  aiEnabled?: boolean;
  composeAction?: 'reply' | 'handoff';
}) {
  const conversation: Record<string, unknown> = {
    id: 'conv-1',
    status: 'Open',
    aiEnabled: options.aiEnabled ?? true,
    contact: { phoneNumber: '6281', name: 'Budi' },
  };
  const notes: Record<string, unknown>[] = [];
  const prisma = {
    conversation: {
      findUnique: vi.fn(async () => conversation),
      update: vi.fn(async ({ data }: never) => {
        Object.assign(conversation, data as object);
        return conversation;
      }),
    },
    message: {
      create: vi.fn(async ({ data }: never) => ({
        id: 'msg-out',
        createdAt: new Date(),
        ...(data as object),
      })),
    },
    conversationNote: {
      create: vi.fn(async ({ data }: never) => {
        notes.push(data as object);
        return data;
      }),
    },
  };
  const config = {
    get: vi.fn((key: string) =>
      key === 'ai.enabled'
        ? (options.enabled ?? true)
        : key === 'ai.provider'
          ? 'rule'
          : undefined,
    ),
  };
  const ruleBased = {
    compose: vi.fn(async () => ({
      action: options.composeAction ?? 'reply',
      body: 'Jawaban AI',
      reason: 'alasan uji',
    })),
  };
  const provider = {
    providerName: 'cloud',
    sendTextMessage: vi.fn(async () => undefined),
  };
  const gateway = {
    emitMessageSent: vi.fn(),
    emitAiHandoff: vi.fn(),
  };
  const inbox = {
    getDetail: vi.fn(async () => ({ id: 'conv-1' })),
  };
  const service = new AiAgentService(
    prisma as never,
    config as never,
    ruleBased as never,
    {} as never,
    inbox as never,
    gateway as never,
    provider as never,
  );
  return { service, conversation, notes, provider };
}

describe('AiAgentService', () => {
  it('saklar darurat mati -> AI tidak membalas', async () => {
    const world = makeAgentWorld({ enabled: false });
    const result = await world.service.handleIncoming({
      conversationId: 'conv-1',
      body: 'halo',
    });
    expect(result.replied).toBe(false);
    expect(world.provider.sendTextMessage).not.toHaveBeenCalled();
  });

  it('saklar per percakapan mati -> AI tidak membalas', async () => {
    const world = makeAgentWorld({ aiEnabled: false });
    const result = await world.service.handleIncoming({
      conversationId: 'conv-1',
      body: 'halo',
    });
    expect(result.replied).toBe(false);
  });

  it('handoff mematikan AI, status Pending, catatan internal', async () => {
    const world = makeAgentWorld({ composeAction: 'handoff' });
    const result = await world.service.handleIncoming({
      conversationId: 'conv-1',
      body: 'admin',
    });
    expect(result).toEqual({ replied: true, handoff: true });
    expect(world.conversation.aiEnabled).toBe(false);
    expect(world.conversation.status).toBe('Pending');
    expect(world.notes[0].body).toContain('AI menyerahkan ke manusia');
  });
});

describe('dedupe hook pesan masuk', () => {
  it('pesan duplikat tidak memicu hook AI kedua', async () => {
    const hooks = new IncomingMessageHooksService();
    const handler = vi.fn(async () => undefined);
    hooks.register(handler);
    const base = {
      conversationId: 'c1',
      messageId: 'm1',
      phoneNumber: '6281',
      contactName: null,
      body: 'halo',
      messageType: 'text',
      sentAt: new Date().toISOString(),
      aiEnabled: true,
    };
    await hooks.run({ ...base, isNew: true });
    await hooks.run({ ...base, isNew: false });
    expect(handler).toHaveBeenCalledTimes(1);
  });
});
