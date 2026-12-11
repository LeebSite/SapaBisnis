import { Inject, Injectable, Logger } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import {
  ConversationStatus,
  MessageDirection,
  MessageSender,
} from '@prisma/client';
import { notFoundError } from '../../common/errors';
import { PrismaService } from '../../common/prisma/prisma.service';
import { InboxService } from '../inbox/inbox.service';
import type { ConversationDetailDto } from '../inbox/inbox.types';
import { InboxGateway } from '../whatsapp/inbox.gateway';
import {
  WHATSAPP_PROVIDER,
  type IWhatsAppProvider,
} from '../whatsapp/providers/whatsapp-provider.interface';
import { OpenAiService } from './openai-ai.service';
import { RuleBasedAiService } from './rule-based-ai.service';

// AI agent dasar Tahap 6 v2, meniru alur v1: pesan masuk baru
// diantrekan (queue ai-reply), AI menyusun balasan, pesan dikirim
// dulu lewat provider, hanya bila terkirim disimpan sebagai Message
// Sender=Ai. Handoff mematikan mode AI percakapan, status jadi
// Pending bila masih Open, dan catatan internal ditambahkan.
// Saklar darurat AI_ENABLED=false mematikan AI di semua percakapan;
// saklar per percakapan adalah Conversation.aiEnabled.
@Injectable()
export class AiAgentService {
  private readonly logger = new Logger(AiAgentService.name);

  constructor(
    private readonly prisma: PrismaService,
    private readonly config: ConfigService,
    private readonly ruleBased: RuleBasedAiService,
    private readonly openAi: OpenAiService,
    private readonly inbox: InboxService,
    private readonly gateway: InboxGateway,
    @Inject(WHATSAPP_PROVIDER)
    private readonly provider: IWhatsAppProvider,
  ) {
    // Gagal cepat seperti v1: provider openai tanpa kunci tidak boleh
    // jalan diam-diam.
    if (this.providerName() === 'openai') {
      const apiKey = this.config.get<string>('ai.apiKey') ?? '';
      if (!apiKey || apiKey === 'CHANGE_ME') {
        throw new Error(
          'AI_PROVIDER=openai membutuhkan AI_API_KEY asli. Isi di .env atau pakai AI_PROVIDER=rule.',
        );
      }
    }
  }

  providerName(): string {
    return (this.config.get<string>('ai.provider') ?? 'rule').toLowerCase();
  }

  isGloballyEnabled(): boolean {
    return this.config.get<boolean>('ai.enabled') !== false;
  }

  // Tangani satu pesan masuk baru dari antrean ai-reply.
  async handleIncoming(job: {
    conversationId: string;
    body: string;
  }): Promise<{ replied: boolean; handoff: boolean }> {
    if (!this.isGloballyEnabled()) {
      return { replied: false, handoff: false };
    }
    const conversation = await this.prisma.conversation.findUnique({
      where: { id: job.conversationId },
      include: { contact: true },
    });
    if (!conversation || !conversation.aiEnabled) {
      return { replied: false, handoff: false };
    }
    if (conversation.status === ConversationStatus.Resolved) {
      return { replied: false, handoff: false };
    }

    const composed =
      this.providerName() === 'openai'
        ? await this.openAi.compose(job.body)
        : await this.ruleBased.compose(job.body);

    // Kirim dulu; gagal kirim = tidak disimpan, AI menyerahkan ke
    // manusia lewat catatan internal saja (tanpa pesan keluar).
    try {
      await this.provider.sendTextMessage(
        conversation.contact.phoneNumber,
        composed.body,
      );
    } catch (error) {
      this.logger.warn(
        `Balasan AI gagal terkirim: ${error instanceof Error ? error.message : error}`,
      );
      await this.applyHandoff(
        conversation.id,
        'Balasan AI gagal terkirim lewat provider WhatsApp.',
        false,
      );
      return { replied: false, handoff: true };
    }

    const now = new Date();
    const message = await this.prisma.message.create({
      data: {
        conversationId: conversation.id,
        direction: MessageDirection.Out,
        sender: MessageSender.Ai,
        type: 'text',
        body: composed.body,
        provider: this.provider.providerName,
        sentAt: now,
      },
    });
    await this.prisma.conversation.update({
      where: { id: conversation.id },
      data: { lastMessageAt: now },
    });
    this.gateway.emitMessageSent({
      id: message.id,
      direction: message.direction,
      sender: message.sender,
      type: message.type,
      body: message.body,
      provider: message.provider,
      sentByUserId: null,
      isRead: true,
      sentAt: message.sentAt.toISOString(),
      createdAt: message.createdAt.toISOString(),
    });

    if (composed.action === 'handoff') {
      await this.applyHandoff(
        conversation.id,
        composed.reason ?? 'AI menyerahkan ke manusia.',
        true,
      );
      return { replied: true, handoff: true };
    }
    return { replied: true, handoff: false };
  }

  // Saklar AI per percakapan (POST /api/inbox/{id}/ai).
  async setConversationAi(
    conversationId: string,
    aiEnabled: boolean,
  ): Promise<ConversationDetailDto> {
    const conversation = await this.prisma.conversation.findUnique({
      where: { id: conversationId },
    });
    if (!conversation) throw notFoundError('Percakapan tidak ditemukan.');
    await this.prisma.conversation.update({
      where: { id: conversationId },
      data: { aiEnabled },
    });
    return this.inbox.getDetail(conversationId);
  }

  // Handoff manual dari inbox (POST /api/inbox/{id}/handoff).
  async handoff(
    conversationId: string,
    reason?: string,
  ): Promise<ConversationDetailDto> {
    const conversation = await this.prisma.conversation.findUnique({
      where: { id: conversationId },
    });
    if (!conversation) throw notFoundError('Percakapan tidak ditemukan.');
    await this.applyHandoff(
      conversationId,
      reason?.trim() || 'Diserahkan ke manusia oleh agent.',
      true,
    );
    return this.inbox.getDetail(conversationId);
  }

  private async applyHandoff(
    conversationId: string,
    reason: string,
    emit: boolean,
  ): Promise<void> {
    const conversation = await this.prisma.conversation.findUnique({
      where: { id: conversationId },
    });
    if (!conversation) return;
    await this.prisma.conversation.update({
      where: { id: conversationId },
      data: {
        aiEnabled: false,
        ...(conversation.status === ConversationStatus.Open
          ? { status: ConversationStatus.Pending }
          : {}),
      },
    });
    await this.prisma.conversationNote.create({
      data: {
        conversationId,
        body: `AI menyerahkan ke manusia: ${reason}`,
      },
    });
    if (emit) {
      const detail = await this.inbox.getDetail(conversationId);
      this.gateway.emitAiHandoff(detail);
    }
  }
}
