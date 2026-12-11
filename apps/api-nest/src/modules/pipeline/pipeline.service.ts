import { Injectable } from '@nestjs/common';
import {
  conflictError,
  notFoundError,
  validationError,
} from '../../common/errors';
import { PrismaService } from '../../common/prisma/prisma.service';
import type {
  CreateDealDto,
  CreateStageDto,
  MoveDealDto,
  UpdateDealDto,
  UpdateStageDto,
} from './dto/pipeline.dto';
import type {
  BoardDto,
  DealDetailDto,
  DealDto,
  PipelineStageDto,
} from './pipeline.types';

const dealInclude = {
  contact: true,
  pipelineStage: true,
} as const;

// Use case Pipeline Tahap 3 v2, meniru handler Pipeline v1: papan
// kanban per tahap, tahap CRUD + susun ulang, kartu deal CRUD + pindah
// tahap tercatat riwayatnya (nama tahap asal/tujuan ikut disimpan).
@Injectable()
export class PipelineService {
  constructor(private readonly prisma: PrismaService) {}

  async board(): Promise<BoardDto> {
    const stages = await this.prisma.pipelineStage.findMany({
      orderBy: [{ sortOrder: 'asc' }, { createdAt: 'asc' }],
      include: {
        deals: {
          orderBy: [{ position: 'asc' }, { createdAt: 'asc' }],
          include: dealInclude,
        },
      },
    });
    return {
      columns: stages.map((stage) => ({
        stage: toStageDto(stage, stage.deals.length),
        deals: stage.deals.map(toDealDto),
      })),
    };
  }

  async createStage(dto: CreateStageDto): Promise<PipelineStageDto> {
    const name = dto.name.trim();
    let sortOrder = dto.sortOrder ?? null;
    if (sortOrder === null) {
      const last = await this.prisma.pipelineStage.findFirst({
        orderBy: { sortOrder: 'desc' },
      });
      sortOrder = (last?.sortOrder ?? -1) + 1;
    }
    const stage = await this.prisma.pipelineStage.create({
      data: { name, sortOrder },
    });
    return toStageDto(stage, 0);
  }

  async updateStage(
    id: string,
    dto: UpdateStageDto,
  ): Promise<PipelineStageDto> {
    const existing = await this.prisma.pipelineStage.findUnique({
      where: { id },
      include: { _count: { select: { deals: true } } },
    });
    if (!existing) throw notFoundError('Tahap pipeline tidak ditemukan.');
    const stage = await this.prisma.pipelineStage.update({
      where: { id },
      data: { name: dto.name.trim() },
    });
    return toStageDto(stage, existing._count.deals);
  }

  async deleteStage(id: string): Promise<void> {
    const existing = await this.prisma.pipelineStage.findUnique({
      where: { id },
      include: { _count: { select: { deals: true } } },
    });
    if (!existing) throw notFoundError('Tahap pipeline tidak ditemukan.');
    if (existing._count.deals > 0) {
      throw conflictError(
        'Tahap masih berisi kartu deal, pindahkan kartunya dulu.',
      );
    }
    await this.prisma.pipelineStage.delete({ where: { id } });
  }

  // Susun ulang kolom: stageIds harus berisi tepat semua tahap,
  // tanpa yang hilang atau duplikat, sama seperti v1 (400 bila tidak).
  async reorderStages(stageIds: string[]): Promise<BoardDto> {
    const stages = await this.prisma.pipelineStage.findMany({
      select: { id: true },
    });
    const all = new Set(stages.map((s) => s.id));
    const unique = new Set(stageIds);
    if (
      stageIds.length !== all.size ||
      unique.size !== stageIds.length ||
      stageIds.some((id) => !all.has(id))
    ) {
      throw validationError(
        'Daftar stageIds harus berisi tepat semua tahap pipeline.',
      );
    }
    await this.prisma.$transaction(
      stageIds.map((id, index) =>
        this.prisma.pipelineStage.update({
          where: { id },
          data: { sortOrder: index },
        }),
      ),
    );
    return this.board();
  }

  async createDeal(
    dto: CreateDealDto,
    movedByUserId: string,
  ): Promise<DealDetailDto> {
    const contact = await this.prisma.contact.findUnique({
      where: { id: dto.contactId },
    });
    if (!contact) throw notFoundError('Kontak tidak ditemukan.');
    const stage = await this.prisma.pipelineStage.findUnique({
      where: { id: dto.pipelineStageId },
    });
    if (!stage) throw notFoundError('Tahap pipeline tidak ditemukan.');
    const last = await this.prisma.deal.findFirst({
      where: { pipelineStageId: stage.id },
      orderBy: { position: 'desc' },
    });
    const deal = await this.prisma.$transaction(async (tx) => {
      const created = await tx.deal.create({
        data: {
          contactId: dto.contactId,
          pipelineStageId: stage.id,
          title: dto.title.trim(),
          value: dto.value ?? 0,
          notes: dto.notes?.trim() || null,
          position: (last?.position ?? -1) + 1,
        },
      });
      await tx.dealStageHistory.create({
        data: {
          dealId: created.id,
          fromPipelineStageId: null,
          fromStageName: null,
          toPipelineStageId: stage.id,
          toStageName: stage.name,
          movedByUserId,
        },
      });
      return created;
    });
    return this.getDeal(deal.id);
  }

  async getDeal(id: string): Promise<DealDetailDto> {
    const deal = await this.prisma.deal.findUnique({
      where: { id },
      include: {
        ...dealInclude,
        history: { orderBy: { createdAt: 'desc' }, include: { movedBy: true } },
      },
    });
    if (!deal) throw notFoundError('Kartu deal tidak ditemukan.');
    return {
      ...toDealDto(deal),
      history: deal.history.map((h) => ({
        id: h.id,
        fromPipelineStageId: h.fromPipelineStageId,
        fromStageName: h.fromStageName,
        toPipelineStageId: h.toPipelineStageId,
        toStageName: h.toStageName,
        movedByUserId: h.movedByUserId,
        movedByName: h.movedBy?.fullName ?? null,
        createdAt: h.createdAt.toISOString(),
      })),
    };
  }

  async updateDeal(id: string, dto: UpdateDealDto): Promise<DealDetailDto> {
    const existing = await this.prisma.deal.findUnique({ where: { id } });
    if (!existing) throw notFoundError('Kartu deal tidak ditemukan.');
    await this.prisma.deal.update({
      where: { id },
      data: {
        ...(dto.title !== undefined ? { title: dto.title.trim() } : {}),
        ...(dto.value !== undefined ? { value: dto.value } : {}),
        ...(dto.notes !== undefined
          ? { notes: dto.notes?.trim() || null }
          : {}),
      },
    });
    return this.getDeal(id);
  }

  async deleteDeal(id: string): Promise<void> {
    const existing = await this.prisma.deal.findUnique({ where: { id } });
    if (!existing) throw notFoundError('Kartu deal tidak ditemukan.');
    await this.prisma.deal.delete({ where: { id } });
  }

  // Pindah kartu dalam satu transaksi + satu baris riwayat, sama
  // seperti v1. Posisi null = paling bawah tahap tujuan.
  async moveDeal(
    id: string,
    dto: MoveDealDto,
    movedByUserId: string | null,
  ): Promise<DealDetailDto> {
    const deal = await this.prisma.deal.findUnique({
      where: { id },
      include: { pipelineStage: true },
    });
    if (!deal) throw notFoundError('Kartu deal tidak ditemukan.');
    const toStage = await this.prisma.pipelineStage.findUnique({
      where: { id: dto.toPipelineStageId },
    });
    if (!toStage) throw notFoundError('Tahap tujuan tidak ditemukan.');
    let position = dto.position ?? null;
    if (position === null) {
      const last = await this.prisma.deal.findFirst({
        where: { pipelineStageId: toStage.id },
        orderBy: { position: 'desc' },
      });
      position = (last?.position ?? -1) + 1;
    }
    await this.prisma.$transaction(async (tx) => {
      await tx.deal.update({
        where: { id },
        data: { pipelineStageId: toStage.id, position },
      });
      await tx.dealStageHistory.create({
        data: {
          dealId: id,
          fromPipelineStageId: deal.pipelineStageId,
          fromStageName: deal.pipelineStage.name,
          toPipelineStageId: toStage.id,
          toStageName: toStage.name,
          movedByUserId,
        },
      });
    });
    return this.getDeal(id);
  }
}

function toStageDto(
  stage: {
    id: string;
    name: string;
    sortOrder: number;
    createdAt: Date;
    updatedAt: Date;
  },
  dealCount: number,
): PipelineStageDto {
  return {
    id: stage.id,
    name: stage.name,
    sortOrder: stage.sortOrder,
    dealCount,
    createdAt: stage.createdAt.toISOString(),
    updatedAt: stage.updatedAt.toISOString(),
  };
}

function toDealDto(deal: {
  id: string;
  contactId: string;
  pipelineStageId: string;
  title: string;
  value: unknown;
  notes: string | null;
  position: number;
  createdAt: Date;
  updatedAt: Date;
  contact: { name: string | null; phoneNumber: string };
  pipelineStage: { name: string };
}): DealDto {
  return {
    id: deal.id,
    contactId: deal.contactId,
    contactName: deal.contact.name,
    phoneNumber: deal.contact.phoneNumber,
    pipelineStageId: deal.pipelineStageId,
    stageName: deal.pipelineStage.name,
    title: deal.title,
    value: Number(deal.value),
    notes: deal.notes,
    position: deal.position,
    createdAt: deal.createdAt.toISOString(),
    updatedAt: deal.updatedAt.toISOString(),
  };
}
