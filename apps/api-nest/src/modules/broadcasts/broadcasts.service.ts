import { InjectQueue } from '@nestjs/bullmq';
import { Injectable } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import {
  BroadcastRecipientStatus,
  BroadcastStatus,
  type Broadcast,
} from '@prisma/client';
import { Queue } from 'bullmq';
import {
  conflictError,
  normalizePaging,
  notFoundError,
  validationError,
} from '../../common/errors';
import { PrismaService } from '../../common/prisma/prisma.service';
import type { PagedResult } from '../inbox/inbox.types';
import { renderTemplate } from '../templates/template-renderer';
import {
  BROADCAST_QUEUE,
  type BroadcastSendJob,
} from './broadcast-queue';
import type {
  BroadcastDto,
  ListBroadcastsParams,
} from './broadcasts.types';
import type { CreateBroadcastDto } from './dto/broadcasts.dto';

// Broadcast Tahap 6 v2, meniru perilaku v1: hanya kontak opt-in,
// isi template di-render per kontak saat draft dibuat, kirim lewat
// antrean BullMQ dengan jeda sesuai messagesPerMinute, status per
// kontak, dan broadcast yang sama tidak bisa dikirim dua kali (409).
// Isi template dikirim sebagai pesan teks biasa; template resmi Meta
// di luar jendela 24 jam bukan bagian tahap ini.
@Injectable()
export class BroadcastsService {
  constructor(
    private readonly prisma: PrismaService,
    private readonly config: ConfigService,
    @InjectQueue(BROADCAST_QUEUE)
    private readonly queue: Queue<BroadcastSendJob>,
  ) {}

  async list(
    params: ListBroadcastsParams,
  ): Promise<PagedResult<BroadcastDto>> {
    const { page, pageSize } = normalizePaging(params.page, params.pageSize);
    const where = params.status
      ? { status: params.status as BroadcastStatus }
      : {};
    const [totalCount, rows] = await Promise.all([
      this.prisma.broadcast.count({ where }),
      this.prisma.broadcast.findMany({
        where,
        include: { messageTemplate: { select: { name: true } } },
        orderBy: { createdAt: 'desc' },
        skip: (page - 1) * pageSize,
        take: pageSize,
      }),
    ]);
    return {
      items: rows.map((row) => toDto(row, row.messageTemplate.name)),
      totalCount,
      page,
      pageSize,
    };
  }

  async getById(id: string): Promise<BroadcastDto> {
    const row = await this.prisma.broadcast.findUnique({
      where: { id },
      include: {
        messageTemplate: { select: { name: true } },
        recipients: {
          include: { contact: { select: { name: true, phoneNumber: true } } },
          orderBy: { createdAt: 'asc' },
        },
      },
    });
    if (!row) throw notFoundError('Broadcast tidak ditemukan.');
    return {
      ...toDto(row, row.messageTemplate.name),
      recipients: row.recipients.map((recipient) => ({
        id: recipient.id,
        contactId: recipient.contactId,
        contactName: recipient.contact.name,
        phoneNumber: recipient.contact.phoneNumber,
        renderedBody: recipient.renderedBody,
        status: recipient.status,
        errorMessage: recipient.errorMessage,
        sentAt: recipient.sentAt?.toISOString() ?? null,
      })),
    };
  }

  async create(dto: CreateBroadcastDto): Promise<BroadcastDto> {
    const template = await this.prisma.messageTemplate.findFirst({
      where: { id: dto.messageTemplateId, deletedAt: null },
    });
    if (!template) throw notFoundError('Template tidak ditemukan.');
    if (!template.isActive) {
      throw validationError('Template tidak aktif, tidak bisa di-broadcast.');
    }
    const targetLabel = dto.targetLabel?.trim() || null;
    const contacts = await this.prisma.contact.findMany({
      where: {
        optInBroadcast: true,
        ...(targetLabel
          ? { labels: { some: { label: targetLabel } } }
          : {}),
      },
      orderBy: { createdAt: 'asc' },
    });
    const maxRecipients =
      this.config.get<number>('broadcast.maxRecipients') ?? 500;
    if (contacts.length > maxRecipients) {
      throw validationError(
        `Target ${contacts.length} kontak melebihi batas ${maxRecipients} per broadcast. Persempit dengan label target.`,
      );
    }
    const row = await this.prisma.broadcast.create({
      data: {
        messageTemplateId: template.id,
        targetLabel,
        totalRecipients: contacts.length,
        recipients: {
          create: contacts.map((contact) => ({
            contactId: contact.id,
            renderedBody: renderTemplate(template.body, contact),
          })),
        },
      },
    });
    return this.getById(row.id);
  }

  async send(id: string): Promise<BroadcastDto> {
    const row = await this.prisma.broadcast.findUnique({
      where: { id },
      include: { recipients: { orderBy: { createdAt: 'asc' } } },
    });
    if (!row) throw notFoundError('Broadcast tidak ditemukan.');
    if (row.status !== BroadcastStatus.Draft) {
      throw conflictError('Broadcast ini sudah dikirim atau dibatalkan.');
    }
    await this.prisma.broadcast.update({
      where: { id },
      data: { status: BroadcastStatus.Sending, sentAt: new Date() },
    });
    const perMinute =
      this.config.get<number>('broadcast.messagesPerMinute') ?? 20;
    const spacingMs = Math.max(0, Math.floor(60_000 / Math.max(1, perMinute)));
    const queued = row.recipients.filter(
      (recipient) => recipient.status === BroadcastRecipientStatus.Queued,
    );
    for (const [index, recipient] of queued.entries()) {
      await this.queue.add(
        'send',
        { broadcastId: id, recipientId: recipient.id },
        {
          // Idempotent per broadcast+kontak: job yang sama tidak ganda.
          jobId: `${id}:${recipient.contactId}`,
          delay: index * spacingMs,
          attempts: 3,
          backoff: { type: 'exponential', delay: 5_000 },
          removeOnComplete: true,
        },
      );
    }
    if (queued.length === 0) {
      await this.prisma.broadcast.update({
        where: { id },
        data: { status: BroadcastStatus.Completed },
      });
    }
    return this.getById(id);
  }

  async cancel(id: string): Promise<BroadcastDto> {
    const row = await this.prisma.broadcast.findUnique({ where: { id } });
    if (!row) throw notFoundError('Broadcast tidak ditemukan.');
    if (row.status !== BroadcastStatus.Draft) {
      throw conflictError('Hanya broadcast draft yang bisa dibatalkan.');
    }
    await this.prisma.broadcast.update({
      where: { id },
      data: { status: BroadcastStatus.Cancelled },
    });
    return this.getById(id);
  }
}

function toDto(row: Broadcast, templateName: string | null): BroadcastDto {
  return {
    id: row.id,
    messageTemplateId: row.messageTemplateId,
    templateName,
    status: row.status,
    targetLabel: row.targetLabel,
    totalRecipients: row.totalRecipients,
    sentCount: row.sentCount,
    failedCount: row.failedCount,
    sentAt: row.sentAt?.toISOString() ?? null,
    createdAt: row.createdAt.toISOString(),
    updatedAt: row.updatedAt.toISOString(),
  };
}
