import { Injectable } from '@nestjs/common';
import {
  conflictError,
  isUniqueViolation,
  normalizePaging,
  notFoundError,
  validationError,
} from '../../common/errors';
import { PrismaService } from '../../common/prisma/prisma.service';
import type { PagedResult } from '../inbox/inbox.types';
import { normalizeWhatsAppPhone } from '../whatsapp/whatsapp-phone';
import type {
  ContactDetailDto,
  ContactListDto,
  CreateContactInput,
  ListContactsParams,
  UpdateContactInput,
} from './contacts.types';

// Use case Kontak Tahap 3 v2, meniru handler Contacts v1: CRUD kontak
// per nomor WhatsApp, cari nama/nomor, saring label dan opt-in
// broadcast, detail berisi riwayat chat per kontak + kartu deal-nya.
// Beda dengan v1: hapus kontak di v2 adalah hard delete (baris kontak
// beserta percakapan, label, dan deal-nya ikut terhapus lewat cascade)
// karena skema v2 tidak punya kolom soft delete.
@Injectable()
export class ContactsService {
  constructor(private readonly prisma: PrismaService) {}

  async list(
    params: ListContactsParams,
  ): Promise<PagedResult<ContactListDto>> {
    const { page, pageSize } = normalizePaging(params.page, params.pageSize);
    const search = params.search?.trim();
    const label = params.label?.trim();
    const where = {
      ...(search
        ? {
            OR: [
              { name: { contains: search, mode: 'insensitive' as const } },
              { phoneNumber: { contains: search } },
            ],
          }
        : {}),
      ...(label
        ? {
            labels: {
              some: { label: { equals: label, mode: 'insensitive' as const } },
            },
          }
        : {}),
      ...(params.optInBroadcast !== undefined
        ? { optInBroadcast: params.optInBroadcast }
        : {}),
    };
    const totalCount = await this.prisma.contact.count({ where });
    const contacts = await this.prisma.contact.findMany({
      where,
      include: {
        labels: { orderBy: { createdAt: 'asc' } },
        _count: { select: { conversations: true, deals: true } },
      },
      orderBy: { createdAt: 'desc' },
      skip: (page - 1) * pageSize,
      take: pageSize,
    });
    return {
      items: contacts.map(toContactListDto),
      totalCount,
      page,
      pageSize,
    };
  }

  async getDetail(id: string): Promise<ContactDetailDto> {
    const contact = await this.prisma.contact.findUnique({
      where: { id },
      include: {
        labels: { orderBy: { createdAt: 'asc' } },
        _count: { select: { conversations: true, deals: true } },
        conversations: {
          orderBy: { lastMessageAt: 'desc' },
          include: { messages: { orderBy: { sentAt: 'asc' } } },
        },
        deals: {
          orderBy: { createdAt: 'desc' },
          include: { pipelineStage: true },
        },
      },
    });
    if (!contact) throw notFoundError('Kontak tidak ditemukan.');
    return {
      ...toContactListDto(contact),
      conversations: contact.conversations.map((c) => ({
        id: c.id,
        status: c.status,
        assignedAgentId: c.assignedAgentId,
        lastMessageAt: c.lastMessageAt?.toISOString() ?? null,
        messages: c.messages.map((m) => ({
          id: m.id,
          conversationId: m.conversationId,
          direction: m.direction,
          sender: m.sender,
          type: m.type,
          body: m.body,
          sentAt: m.sentAt.toISOString(),
        })),
      })),
      deals: contact.deals.map((d) => ({
        id: d.id,
        pipelineStageId: d.pipelineStageId,
        stageName: d.pipelineStage.name,
        title: d.title,
        value: Number(d.value),
        notes: d.notes,
        position: d.position,
        createdAt: d.createdAt.toISOString(),
        updatedAt: d.updatedAt.toISOString(),
      })),
    };
  }

  async create(input: CreateContactInput): Promise<ContactDetailDto> {
    const phoneNumber = normalizeWhatsAppPhone(input.phoneNumber);
    if (!phoneNumber) {
      throw validationError('Nomor WhatsApp wajib diisi.');
    }
    const labels = normalizeLabels(input.labels);
    const existing = await this.prisma.contact.findUnique({
      where: { phoneNumber },
    });
    if (existing) {
      throw conflictError('Nomor WhatsApp sudah terdaftar sebagai kontak.');
    }
    try {
      const contact = await this.prisma.contact.create({
        data: {
          phoneNumber,
          name: input.name?.trim() || null,
          source: input.source?.trim() || 'manual',
          optInBroadcast: input.optInBroadcast ?? false,
          labels: { create: labels.map((label) => ({ label })) },
        },
      });
      return this.getDetail(contact.id);
    } catch (error) {
      if (isUniqueViolation(error)) {
        throw conflictError('Nomor WhatsApp sudah terdaftar sebagai kontak.');
      }
      throw error;
    }
  }

  async update(
    id: string,
    input: UpdateContactInput,
  ): Promise<ContactDetailDto> {
    const existing = await this.prisma.contact.findUnique({ where: { id } });
    if (!existing) throw notFoundError('Kontak tidak ditemukan.');
    const labels =
      input.labels === undefined || input.labels === null
        ? null
        : normalizeLabels(input.labels);
    await this.prisma.$transaction(async (tx) => {
      await tx.contact.update({
        where: { id },
        data: {
          ...(input.name !== undefined
            ? { name: input.name?.trim() || null }
            : {}),
          ...(input.source !== undefined
            ? { source: input.source.trim() || existing.source }
            : {}),
          ...(input.optInBroadcast !== undefined
            ? { optInBroadcast: input.optInBroadcast }
            : {}),
        },
      });
      if (labels !== null) {
        await tx.contactLabel.deleteMany({ where: { contactId: id } });
        if (labels.length > 0) {
          await tx.contactLabel.createMany({
            data: labels.map((label) => ({ contactId: id, label })),
          });
        }
      }
    });
    return this.getDetail(id);
  }

  async remove(id: string): Promise<void> {
    const existing = await this.prisma.contact.findUnique({ where: { id } });
    if (!existing) throw notFoundError('Kontak tidak ditemukan.');
    await this.prisma.contact.delete({ where: { id } });
  }
}

// Label di-trim, yang kosong dibuang, duplikat tanpa huruf
// besar-kecil dibuang, sama seperti v1.
export function normalizeLabels(labels?: string[] | null): string[] {
  if (!labels) return [];
  const seen = new Set<string>();
  const result: string[] = [];
  for (const raw of labels) {
    const label = raw.trim();
    if (!label) continue;
    const key = label.toLowerCase();
    if (seen.has(key)) continue;
    seen.add(key);
    result.push(label);
  }
  return result;
}

function toContactListDto(contact: {
  id: string;
  phoneNumber: string;
  name: string | null;
  source: string;
  optInBroadcast: boolean;
  lastSeenAt: Date | null;
  createdAt: Date;
  updatedAt: Date;
  labels: { label: string }[];
  _count: { conversations: number; deals: number };
}): ContactListDto {
  return {
    id: contact.id,
    phoneNumber: contact.phoneNumber,
    name: contact.name,
    source: contact.source,
    optInBroadcast: contact.optInBroadcast,
    lastSeenAt: contact.lastSeenAt?.toISOString() ?? null,
    labels: contact.labels.map((l) => l.label),
    conversationCount: contact._count.conversations,
    dealCount: contact._count.deals,
    createdAt: contact.createdAt.toISOString(),
    updatedAt: contact.updatedAt.toISOString(),
  };
}
