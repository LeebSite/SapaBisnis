import {
  HttpException,
  HttpStatus,
  Inject,
  Injectable,
} from '@nestjs/common';
import { ConversationStatus, MessageDirection, MessageSender } from '@prisma/client';
import { PrismaService } from '../../common/prisma/prisma.service';
import {
  WHATSAPP_PROVIDER,
  WhatsAppSendError,
  type IWhatsAppProvider,
} from '../whatsapp/providers/whatsapp-provider.interface';
import type {
  ConversationDetailDto,
  ConversationLabelDto,
  ConversationListDto,
  ConversationNoteDto,
  ListConversationsParams,
  MessageDto,
  PagedResult,
  ReplyResult,
} from './inbox.types';

// Use case Inbox Tim Tahap 2 v2, meniru handler MediatR v1
// (src/SapaBisnis.Application/Features/Inbox): daftar/detail percakapan,
// balas lewat provider aktif, assign agent, ubah status, label, dan
// catatan internal. Error dikembalikan sebagai { code, message } dengan
// code yang sama seperti Error v1 (not_found, validation, conflict,
// whatsapp_send_failed, whatsapp_unreachable).
@Injectable()
export class InboxService {
  constructor(
    private readonly prisma: PrismaService,
    @Inject(WHATSAPP_PROVIDER)
    private readonly provider: IWhatsAppProvider,
  ) {}

  // Daftar percakapan, terbaru dulu. Bisa disaring per status
  // ("Open"/"Pending"/"Resolved", tanpa huruf besar-kecil) dan dicari
  // lewat nama / nomor kontak. Meniru ListConversationsQuery v1.
  async list(
    params: ListConversationsParams,
  ): Promise<PagedResult<ConversationListDto>> {
    let status: ConversationStatus | undefined;
    if (params.status?.trim()) {
      status = parseStatus(params.status) ?? undefined;
      if (!status) {
        throw validationError(
          'Status tidak dikenal. Isi Open, Pending, atau Resolved.',
        );
      }
    }

    // Paginasi meniru PaginationParams v1: page minimal 1, pageSize
    // bawaan 10 dan maksimal 100.
    const page = !params.page || params.page < 1 ? 1 : Math.floor(params.page);
    const pageSize =
      !params.pageSize || params.pageSize < 1
        ? 10
        : Math.min(Math.floor(params.pageSize), 100);
    const search = params.search?.trim();

    const where = {
      ...(status ? { status } : {}),
      ...(search
        ? {
            contact: {
              OR: [
                { name: { contains: search, mode: 'insensitive' as const } },
                { phoneNumber: { contains: search } },
              ],
            },
          }
        : {}),
    };

    const totalCount = await this.prisma.conversation.count({ where });
    const conversations = await this.prisma.conversation.findMany({
      where,
      include: { contact: true, labels: { orderBy: { createdAt: 'asc' } } },
      // v1 mengurutkan dari LastMessageAt ?? CreatedAt menurun; Prisma
      // tidak bisa coalesce, jadi yang belum ada pesan ditaruh terakhir
      // lalu diurutkan dari CreatedAt.
      orderBy: [
        { lastMessageAt: { sort: 'desc', nulls: 'last' } },
        { createdAt: 'desc' },
      ],
      skip: (page - 1) * pageSize,
      take: pageSize,
    });

    const ids = conversations.map((c) => c.id);
    const messages =
      ids.length === 0
        ? []
        : await this.prisma.message.findMany({
            where: { conversationId: { in: ids } },
            orderBy: { sentAt: 'desc' },
          });
    const agentNames = await this.loadAgentNames(
      conversations.map((c) => c.assignedAgentId),
    );

    const items = conversations.map((c) => {
      const own = messages.filter((m) => m.conversationId === c.id);
      const unreadCount = own.filter(
        (m) => m.direction === MessageDirection.In && !m.isRead,
      ).length;
      return {
        id: c.id,
        contactId: c.contactId,
        contactName: c.contact.name,
        phoneNumber: c.contact.phoneNumber,
        status: c.status,
        aiEnabled: c.aiEnabled,
        assignedAgentId: c.assignedAgentId,
        assignedAgentName: c.assignedAgentId
          ? (agentNames.get(c.assignedAgentId) ?? null)
          : null,
        lastMessageAt: c.lastMessageAt?.toISOString() ?? null,
        lastMessageBody: own[0]?.body ?? null,
        unreadCount,
        labels: c.labels.map((l) => l.label),
        createdAt: c.createdAt.toISOString(),
      } satisfies ConversationListDto;
    });

    return { items, totalCount, page, pageSize };
  }

  // Detail percakapan + riwayat pesan. Membaca detail menandai pesan
  // masuk yang belum dibaca sebagai sudah dibaca, supaya jumlah belum
  // dibaca di daftar selalu akurat. Meniru GetConversationQuery v1.
  async getDetail(conversationId: string): Promise<ConversationDetailDto> {
    return this.loadDetail(conversationId, true);
  }

  // Balasan agent dari inbox. Pesan dikirim dulu lewat provider WhatsApp
  // yang aktif; hanya bila provider berhasil, pesan disimpan sebagai
  // Message arah keluar (Direction Out, Sender Agent) dengan
  // sentByUserId = agent yang membalas. Bila provider gagal, balasan
  // TIDAK disimpan dan error provider (502) dikembalikan apa adanya.
  // Membalas percakapan Resolved membukanya kembali (Open).
  // Meniru ReplyToConversationCommand v1.
  async reply(
    conversationId: string,
    body: string,
    agentId: string,
  ): Promise<ReplyResult> {
    const conversation = await this.prisma.conversation.findUnique({
      where: { id: conversationId },
      include: { contact: true },
    });
    if (!conversation) {
      throw notFoundError('Percakapan tidak ditemukan.');
    }

    const trimmed = body.trim();
    try {
      await this.provider.sendTextMessage(
        conversation.contact.phoneNumber,
        trimmed,
      );
    } catch (error) {
      if (error instanceof WhatsAppSendError) {
        throw new HttpException(
          { code: error.code, message: error.message },
          HttpStatus.BAD_GATEWAY,
        );
      }
      throw new HttpException(
        {
          code: 'whatsapp_send_failed',
          message:
            error instanceof Error
              ? error.message
              : 'Gagal mengirim pesan WhatsApp.',
        },
        HttpStatus.BAD_GATEWAY,
      );
    }

    const now = new Date();
    const message = await this.prisma.message.create({
      data: {
        conversationId: conversation.id,
        direction: MessageDirection.Out,
        sender: MessageSender.Agent,
        type: 'text',
        body: trimmed,
        provider: this.provider.providerName,
        sentByUserId: agentId,
        sentAt: now,
      },
    });

    const wasReopened = conversation.status === ConversationStatus.Resolved;
    await this.prisma.conversation.update({
      where: { id: conversation.id },
      data: {
        lastMessageAt: now,
        ...(wasReopened ? { status: ConversationStatus.Open } : {}),
      },
    });

    return { message: toMessageDto(message), wasReopened };
  }

  // Assign percakapan ke satu agent. agentId null berarti melepas assign,
  // percakapan kembali tidak bertuan dan bisa diambil agent lain.
  // Meniru AssignConversationCommand v1.
  async assign(
    conversationId: string,
    agentId: string | null,
  ): Promise<ConversationDetailDto> {
    await this.ensureConversationExists(conversationId);
    if (agentId !== null) {
      const agent = await this.prisma.user.findUnique({
        where: { id: agentId },
        select: { id: true },
      });
      if (!agent) {
        throw notFoundError('Agent tidak ditemukan.');
      }
    }

    await this.prisma.conversation.update({
      where: { id: conversationId },
      data: {
        assignedAgentId: agentId,
        assignedAt: agentId === null ? null : new Date(),
      },
    });
    return this.loadDetail(conversationId, false);
  }

  // Ubah status percakapan: Open / Pending / Resolved.
  // Meniru ChangeConversationStatusCommand v1.
  async changeStatus(
    conversationId: string,
    statusInput: string,
  ): Promise<ConversationDetailDto> {
    const status = parseStatus(statusInput);
    if (!status) {
      throw validationError(
        'Status tidak dikenal. Isi Open, Pending, atau Resolved.',
      );
    }
    await this.ensureConversationExists(conversationId);
    await this.prisma.conversation.update({
      where: { id: conversationId },
      data: { status },
    });
    return this.loadDetail(conversationId, false);
  }

  // Tambah label ke percakapan, mis. "vip" atau "komplain". Label
  // disimpan apa adanya setelah di-trim; label yang sama (tanpa
  // memperhatikan huruf besar-kecil) tidak boleh ganda di satu
  // percakapan. Meniru AddConversationLabelCommand v1.
  async addLabel(
    conversationId: string,
    labelInput: string,
    agent: { id: string; fullName: string },
  ): Promise<ConversationLabelDto> {
    const conversation = await this.prisma.conversation.findUnique({
      where: { id: conversationId },
      include: { labels: true },
    });
    if (!conversation) {
      throw notFoundError('Percakapan tidak ditemukan.');
    }

    const label = labelInput.trim();
    const duplicate = conversation.labels.some(
      (l) => l.label.toLowerCase() === label.toLowerCase(),
    );
    if (duplicate) {
      throw conflictError('Label sudah ada di percakapan ini.');
    }

    try {
      const created = await this.prisma.conversationLabel.create({
        data: { conversationId, label, createdByUserId: agent.id },
      });
      return {
        id: created.id,
        label: created.label,
        createdAt: created.createdAt.toISOString(),
        createdBy: agent.fullName,
      };
    } catch (error) {
      // Index unik (conversation_id, label): balapan dua agent menambah
      // label yang sama persis bersamaan.
      if (isUniqueViolation(error)) {
        throw conflictError('Label sudah ada di percakapan ini.');
      }
      throw error;
    }
  }

  // Catatan internal agent tentang percakapan. Hanya tersimpan di
  // database dan tampil di inbox tim, tidak pernah dikirim ke pelanggan.
  // Meniru AddConversationNoteCommand v1.
  async addNote(
    conversationId: string,
    body: string,
    agent: { id: string; fullName: string },
  ): Promise<ConversationNoteDto> {
    await this.ensureConversationExists(conversationId);
    const note = await this.prisma.conversationNote.create({
      data: {
        conversationId,
        body: body.trim(),
        createdByUserId: agent.id,
      },
    });
    return {
      id: note.id,
      body: note.body,
      createdByUserId: note.createdByUserId,
      createdBy: agent.fullName,
      createdAt: note.createdAt.toISOString(),
    };
  }

  private async ensureConversationExists(
    conversationId: string,
  ): Promise<void> {
    const exists = await this.prisma.conversation.findUnique({
      where: { id: conversationId },
      select: { id: true },
    });
    if (!exists) {
      throw notFoundError('Percakapan tidak ditemukan.');
    }
  }

  private async loadDetail(
    conversationId: string,
    markRead: boolean,
  ): Promise<ConversationDetailDto> {
    const conversation = await this.prisma.conversation.findUnique({
      where: { id: conversationId },
      include: {
        contact: true,
        labels: { orderBy: { createdAt: 'asc' } },
        notes: { orderBy: { createdAt: 'desc' } },
        messages: { orderBy: { sentAt: 'asc' } },
      },
    });
    if (!conversation) {
      throw notFoundError('Percakapan tidak ditemukan.');
    }

    if (markRead) {
      const unread = conversation.messages.filter(
        (m) => m.direction === MessageDirection.In && !m.isRead,
      );
      if (unread.length > 0) {
        await this.prisma.message.updateMany({
          where: { id: { in: unread.map((m) => m.id) } },
          data: { isRead: true },
        });
        for (const message of unread) {
          message.isRead = true;
        }
      }
    }

    const agentNames = await this.loadAgentNames([
      conversation.assignedAgentId,
      ...conversation.notes.map((n) => n.createdByUserId),
    ]);

    return {
      id: conversation.id,
      contactId: conversation.contactId,
      contactName: conversation.contact.name,
      phoneNumber: conversation.contact.phoneNumber,
      status: conversation.status,
      aiEnabled: conversation.aiEnabled,
      assignedAgentId: conversation.assignedAgentId,
      assignedAgentName: conversation.assignedAgentId
        ? (agentNames.get(conversation.assignedAgentId) ?? null)
        : null,
      lastMessageAt: conversation.lastMessageAt?.toISOString() ?? null,
      createdAt: conversation.createdAt.toISOString(),
      labels: conversation.labels.map((l) => l.label),
      notes: conversation.notes.map((n) => ({
        id: n.id,
        body: n.body,
        createdByUserId: n.createdByUserId,
        createdBy: n.createdByUserId
          ? (agentNames.get(n.createdByUserId) ?? null)
          : null,
        createdAt: n.createdAt.toISOString(),
      })),
      messages: conversation.messages.map(toMessageDto),
    };
  }

  // Nama agent untuk sekumpulan Id pengguna (assign + penulis catatan),
  // meniru InboxMapper.LoadAgentNamesAsync v1.
  private async loadAgentNames(
    userIds: (string | null)[],
  ): Promise<Map<string, string>> {
    const ids = [...new Set(userIds.filter((id): id is string => !!id))];
    if (ids.length === 0) {
      return new Map();
    }
    const users = await this.prisma.user.findMany({
      where: { id: { in: ids } },
      select: { id: true, fullName: true },
    });
    return new Map(users.map((u) => [u.id, u.fullName]));
  }
}

function parseStatus(input: string): ConversationStatus | null {
  const normalized = input.trim().toLowerCase();
  for (const status of Object.values(ConversationStatus)) {
    if (status.toLowerCase() === normalized) {
      return status;
    }
  }
  return null;
}

function toMessageDto(message: {
  id: string;
  direction: string;
  sender: string;
  type: string;
  body: string;
  provider: string;
  sentByUserId: string | null;
  isRead: boolean;
  sentAt: Date;
  createdAt: Date;
}): MessageDto {
  return {
    id: message.id,
    direction: message.direction,
    sender: message.sender,
    type: message.type,
    body: message.body,
    provider: message.provider,
    sentByUserId: message.sentByUserId,
    isRead: message.isRead,
    sentAt: message.sentAt.toISOString(),
    createdAt: message.createdAt.toISOString(),
  };
}

function notFoundError(message: string): HttpException {
  return new HttpException(
    { code: 'not_found', message },
    HttpStatus.NOT_FOUND,
  );
}

function validationError(message: string): HttpException {
  return new HttpException(
    { code: 'validation', message },
    HttpStatus.BAD_REQUEST,
  );
}

function conflictError(message: string): HttpException {
  return new HttpException(
    { code: 'conflict', message },
    HttpStatus.CONFLICT,
  );
}

function isUniqueViolation(error: unknown): boolean {
  return (
    typeof error === 'object' &&
    error !== null &&
    'code' in error &&
    (error as { code?: unknown }).code === 'P2002'
  );
}
