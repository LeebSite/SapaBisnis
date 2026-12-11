import { Injectable } from '@nestjs/common';
import type { FaqDocument } from '@prisma/client';
import { normalizePaging, notFoundError } from '../../common/errors';
import { PrismaService } from '../../common/prisma/prisma.service';
import type { PagedResult } from '../inbox/inbox.types';
import type { CreateFaqDto, UpdateFaqDto } from './dto/faqs.dto';
import { matchFaq } from './faq-matcher';
import type { FaqDto, ListFaqsParams } from './faqs.types';

// FAQ toko Tahap 6 v2: sumber jawaban AI agent. CRUD soft delete
// seperti v1; match() dipakai AI agent untuk mencari FAQ yang cocok.
@Injectable()
export class FaqsService {
  constructor(private readonly prisma: PrismaService) {}

  async list(params: ListFaqsParams): Promise<PagedResult<FaqDto>> {
    const { page, pageSize } = normalizePaging(params.page, params.pageSize);
    const search = params.search?.trim();
    const where = {
      deletedAt: null,
      ...(params.activeOnly ? { isActive: true } : {}),
      ...(search
        ? {
            OR: [
              { question: { contains: search, mode: 'insensitive' as const } },
              { answer: { contains: search, mode: 'insensitive' as const } },
              { keywords: { contains: search, mode: 'insensitive' as const } },
            ],
          }
        : {}),
    };
    const [totalCount, rows] = await Promise.all([
      this.prisma.faqDocument.count({ where }),
      this.prisma.faqDocument.findMany({
        where,
        orderBy: { createdAt: 'asc' },
        skip: (page - 1) * pageSize,
        take: pageSize,
      }),
    ]);
    return { items: rows.map(toDto), totalCount, page, pageSize };
  }

  async getById(id: string): Promise<FaqDto> {
    return toDto(await this.ensureExists(id));
  }

  async create(dto: CreateFaqDto): Promise<FaqDto> {
    const row = await this.prisma.faqDocument.create({
      data: {
        question: dto.question.trim(),
        answer: dto.answer,
        keywords: dto.keywords?.trim() || null,
        isActive: dto.isActive ?? true,
      },
    });
    return toDto(row);
  }

  async update(id: string, dto: UpdateFaqDto): Promise<FaqDto> {
    await this.ensureExists(id);
    const row = await this.prisma.faqDocument.update({
      where: { id },
      data: {
        question: dto.question.trim(),
        answer: dto.answer,
        keywords: dto.keywords?.trim() || null,
        isActive: dto.isActive ?? true,
      },
    });
    return toDto(row);
  }

  async remove(id: string): Promise<void> {
    await this.ensureExists(id);
    await this.prisma.faqDocument.update({
      where: { id },
      data: { deletedAt: new Date(), isActive: false },
    });
  }

  // FAQ aktif yang paling cocok dengan pesan pelanggan, atau null
  // bila tidak ada yang mencapai skor minimal (AI harus handoff).
  async match(message: string): Promise<FaqDto | null> {
    const faqs = await this.prisma.faqDocument.findMany({
      where: { deletedAt: null, isActive: true },
    });
    const found = matchFaq(message, faqs);
    return found ? toDto(found.faq) : null;
  }

  private async ensureExists(id: string): Promise<FaqDocument> {
    const row = await this.prisma.faqDocument.findFirst({
      where: { id, deletedAt: null },
    });
    if (!row) throw notFoundError('FAQ tidak ditemukan.');
    return row;
  }
}

function toDto(row: FaqDocument): FaqDto {
  return {
    id: row.id,
    question: row.question,
    answer: row.answer,
    keywords: row.keywords,
    isActive: row.isActive,
    createdAt: row.createdAt.toISOString(),
    updatedAt: row.updatedAt.toISOString(),
  };
}
