import { Injectable } from '@nestjs/common';
import { normalizePaging, notFoundError } from '../../common/errors';
import { PrismaService } from '../../common/prisma/prisma.service';
import type { PagedResult } from '../inbox/inbox.types';
import type { CatalogItemDto, ListCatalogParams } from './catalog.types';
import type {
  CreateCatalogItemDto,
  UpdateCatalogItemDto,
} from './dto/catalog.dto';

// Use case Katalog Tahap 4 v2, meniru handler Catalog v1: CRUD item,
// status tersedia/habis, cari nama, saring kategori dan yang tersedia.
// Hapus item adalah hard delete; order lama tidak berubah karena nama
// dan harga sudah disalin ke OrderItem (catalogItemId menjadi null).
@Injectable()
export class CatalogService {
  constructor(private readonly prisma: PrismaService) {}

  async list(
    params: ListCatalogParams,
  ): Promise<PagedResult<CatalogItemDto>> {
    const { page, pageSize } = normalizePaging(params.page, params.pageSize);
    const search = params.search?.trim();
    const category = params.category?.trim();
    const where = {
      ...(search
        ? { name: { contains: search, mode: 'insensitive' as const } }
        : {}),
      ...(category
        ? { category: { equals: category, mode: 'insensitive' as const } }
        : {}),
      ...(params.availableOnly ? { isAvailable: true } : {}),
    };
    const totalCount = await this.prisma.catalogItem.count({ where });
    const items = await this.prisma.catalogItem.findMany({
      where,
      orderBy: { createdAt: 'desc' },
      skip: (page - 1) * pageSize,
      take: pageSize,
    });
    return { items: items.map(toCatalogItemDto), totalCount, page, pageSize };
  }

  async getById(id: string): Promise<CatalogItemDto> {
    const item = await this.prisma.catalogItem.findUnique({ where: { id } });
    if (!item) throw notFoundError('Item katalog tidak ditemukan.');
    return toCatalogItemDto(item);
  }

  async create(dto: CreateCatalogItemDto): Promise<CatalogItemDto> {
    const item = await this.prisma.catalogItem.create({
      data: {
        name: dto.name.trim(),
        description: dto.description?.trim() || null,
        category: dto.category?.trim() || null,
        price: dto.price ?? 0,
        isAvailable: dto.isAvailable ?? true,
      },
    });
    return toCatalogItemDto(item);
  }

  async update(
    id: string,
    dto: UpdateCatalogItemDto,
  ): Promise<CatalogItemDto> {
    const existing = await this.prisma.catalogItem.findUnique({
      where: { id },
    });
    if (!existing) throw notFoundError('Item katalog tidak ditemukan.');
    const item = await this.prisma.catalogItem.update({
      where: { id },
      data: {
        ...(dto.name !== undefined ? { name: dto.name.trim() } : {}),
        ...(dto.description !== undefined
          ? { description: dto.description?.trim() || null }
          : {}),
        ...(dto.category !== undefined
          ? { category: dto.category?.trim() || null }
          : {}),
        ...(dto.price !== undefined ? { price: dto.price } : {}),
        ...(dto.isAvailable !== undefined
          ? { isAvailable: dto.isAvailable }
          : {}),
      },
    });
    return toCatalogItemDto(item);
  }

  async remove(id: string): Promise<void> {
    const existing = await this.prisma.catalogItem.findUnique({
      where: { id },
    });
    if (!existing) throw notFoundError('Item katalog tidak ditemukan.');
    await this.prisma.catalogItem.delete({ where: { id } });
  }
}

export function toCatalogItemDto(item: {
  id: string;
  name: string;
  description: string | null;
  category: string | null;
  price: unknown;
  isAvailable: boolean;
  createdAt: Date;
  updatedAt: Date;
}): CatalogItemDto {
  return {
    id: item.id,
    name: item.name,
    description: item.description,
    category: item.category,
    price: Number(item.price),
    isAvailable: item.isAvailable,
    createdAt: item.createdAt.toISOString(),
    updatedAt: item.updatedAt.toISOString(),
  };
}
