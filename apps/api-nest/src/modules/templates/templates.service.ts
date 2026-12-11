import { Injectable } from '@nestjs/common';
import { BroadcastStatus, type MessageTemplate } from '@prisma/client';
import {
  conflictError,
  isUniqueViolation,
  normalizePaging,
  notFoundError,
} from '../../common/errors';
import { PrismaService } from '../../common/prisma/prisma.service';
import type { PagedResult } from '../inbox/inbox.types';
import type {
  CreateTemplateDto,
  UpdateTemplateDto,
} from './dto/templates.dto';
import type {
  ListTemplatesParams,
  MessageTemplateDto,
} from './templates.types';

// Template pesan Tahap 6 v2, meniru perilaku v1: nama unik, kategori
// marketing/utility, soft delete, dan template yang masih dipakai
// broadcast Draft tidak bisa dihapus (409).
@Injectable()
export class TemplatesService {
  constructor(private readonly prisma: PrismaService) {}

  async list(
    params: ListTemplatesParams,
  ): Promise<PagedResult<MessageTemplateDto>> {
    const { page, pageSize } = normalizePaging(params.page, params.pageSize);
    const search = params.search?.trim();
    const where = {
      deletedAt: null,
      ...(params.activeOnly ? { isActive: true } : {}),
      ...(params.category ? { category: params.category } : {}),
      ...(search
        ? {
            OR: [
              { name: { contains: search, mode: 'insensitive' as const } },
              { body: { contains: search, mode: 'insensitive' as const } },
            ],
          }
        : {}),
    };
    const [totalCount, rows] = await Promise.all([
      this.prisma.messageTemplate.count({ where }),
      this.prisma.messageTemplate.findMany({
        where,
        orderBy: { name: 'asc' },
        skip: (page - 1) * pageSize,
        take: pageSize,
      }),
    ]);
    return { items: rows.map(toDto), totalCount, page, pageSize };
  }

  async getById(id: string): Promise<MessageTemplateDto> {
    return toDto(await this.ensureExists(id));
  }

  async create(dto: CreateTemplateDto): Promise<MessageTemplateDto> {
    try {
      const row = await this.prisma.messageTemplate.create({
        data: {
          name: dto.name.trim(),
          category: dto.category ?? 'utility',
          body: dto.body,
          language: dto.language?.trim() || 'id',
          metaTemplateName: dto.metaTemplateName?.trim() || null,
          isActive: dto.isActive ?? true,
        },
      });
      return toDto(row);
    } catch (error) {
      if (isUniqueViolation(error)) {
        throw conflictError('Nama template sudah dipakai.');
      }
      throw error;
    }
  }

  async update(
    id: string,
    dto: UpdateTemplateDto,
  ): Promise<MessageTemplateDto> {
    await this.ensureExists(id);
    try {
      const row = await this.prisma.messageTemplate.update({
        where: { id },
        data: {
          name: dto.name.trim(),
          category: dto.category ?? 'utility',
          body: dto.body,
          language: dto.language?.trim() || 'id',
          metaTemplateName: dto.metaTemplateName?.trim() || null,
          isActive: dto.isActive ?? true,
        },
      });
      return toDto(row);
    } catch (error) {
      if (isUniqueViolation(error)) {
        throw conflictError('Nama template sudah dipakai.');
      }
      throw error;
    }
  }

  async remove(id: string): Promise<void> {
    await this.ensureExists(id);
    const draft = await this.prisma.broadcast.findFirst({
      where: { messageTemplateId: id, status: BroadcastStatus.Draft },
    });
    if (draft) {
      throw conflictError(
        'Template masih dipakai broadcast draft. Batalkan dulu broadcast-nya.',
      );
    }
    await this.prisma.messageTemplate.update({
      where: { id },
      data: { deletedAt: new Date(), isActive: false },
    });
  }

  private async ensureExists(id: string): Promise<MessageTemplate> {
    const row = await this.prisma.messageTemplate.findFirst({
      where: { id, deletedAt: null },
    });
    if (!row) throw notFoundError('Template tidak ditemukan.');
    return row;
  }
}

function toDto(row: MessageTemplate): MessageTemplateDto {
  return {
    id: row.id,
    name: row.name,
    category: row.category,
    body: row.body,
    language: row.language,
    metaTemplateName: row.metaTemplateName,
    isActive: row.isActive,
    createdAt: row.createdAt.toISOString(),
    updatedAt: row.updatedAt.toISOString(),
  };
}
