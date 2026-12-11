import { Injectable } from '@nestjs/common';
import { OrderStatus } from '@prisma/client';
import {
  conflictError,
  normalizePaging,
  notFoundError,
  validationError,
} from '../../common/errors';
import { PrismaService } from '../../common/prisma/prisma.service';
import type { PagedResult } from '../inbox/inbox.types';
import type { CreateOrderDto } from './dto/orders.dto';
import type { ListOrdersParams, OrderDto } from './orders.types';

const orderInclude = {
  contact: true,
  items: { orderBy: { createdAt: 'asc' } },
} as const;

// Use case Order Tahap 4 v2, meniru handler Orders v1: total selalu
// dihitung server dari harga katalog saat order dibuat, nama dan
// harga disalin ke OrderItem, item habis ditolak 409, order Paid
// tidak bisa dibatalkan.
@Injectable()
export class OrdersService {
  constructor(private readonly prisma: PrismaService) {}

  async list(params: ListOrdersParams): Promise<PagedResult<OrderDto>> {
    const { page, pageSize } = normalizePaging(params.page, params.pageSize);
    let status: OrderStatus | undefined;
    if (params.status?.trim()) {
      status = parseOrderStatus(params.status) ?? undefined;
      if (!status) {
        throw validationError(
          'Status tidak dikenal. Isi Created, Paid, atau Cancelled.',
        );
      }
    }
    const where = {
      ...(params.contactId ? { contactId: params.contactId } : {}),
      ...(status ? { status } : {}),
    };
    const totalCount = await this.prisma.order.count({ where });
    const orders = await this.prisma.order.findMany({
      where,
      include: orderInclude,
      orderBy: { createdAt: 'desc' },
      skip: (page - 1) * pageSize,
      take: pageSize,
    });
    return { items: orders.map(toOrderDto), totalCount, page, pageSize };
  }

  async getById(id: string): Promise<OrderDto> {
    const order = await this.prisma.order.findUnique({
      where: { id },
      include: orderInclude,
    });
    if (!order) throw notFoundError('Order tidak ditemukan.');
    return toOrderDto(order);
  }

  async create(dto: CreateOrderDto): Promise<OrderDto> {
    const contact = await this.prisma.contact.findUnique({
      where: { id: dto.contactId },
    });
    if (!contact) throw notFoundError('Kontak tidak ditemukan.');
    if (dto.conversationId) {
      const conversation = await this.prisma.conversation.findUnique({
        where: { id: dto.conversationId },
      });
      if (!conversation) throw notFoundError('Percakapan tidak ditemukan.');
    }
    if (dto.dealId) {
      const deal = await this.prisma.deal.findUnique({
        where: { id: dto.dealId },
      });
      if (!deal) throw notFoundError('Kartu deal tidak ditemukan.');
    }
    // Item yang sama disebut dua kali digabung jumlahnya.
    const quantities = new Map<string, number>();
    for (const item of dto.items) {
      quantities.set(
        item.catalogItemId,
        (quantities.get(item.catalogItemId) ?? 0) + item.quantity,
      );
    }
    const catalogItems = await this.prisma.catalogItem.findMany({
      where: { id: { in: [...quantities.keys()] } },
    });
    if (catalogItems.length !== quantities.size) {
      throw notFoundError('Item katalog tidak ditemukan.');
    }
    const unavailable = catalogItems.find((item) => !item.isAvailable);
    if (unavailable) {
      throw conflictError(`Item "${unavailable.name}" sedang habis.`);
    }
    const lines = catalogItems.map((item) => {
      const quantity = quantities.get(item.id)!;
      const price = Number(item.price);
      return {
        catalogItemId: item.id,
        name: item.name,
        price,
        quantity,
        subtotal: price * quantity,
      };
    });
    const total = lines.reduce((sum, line) => sum + line.subtotal, 0);
    const order = await this.prisma.order.create({
      data: {
        contactId: dto.contactId,
        conversationId: dto.conversationId ?? null,
        dealId: dto.dealId ?? null,
        notes: dto.notes?.trim() || null,
        total,
        items: { create: lines },
      },
      include: orderInclude,
    });
    return toOrderDto(order);
  }

  async cancel(id: string): Promise<OrderDto> {
    const order = await this.prisma.order.findUnique({ where: { id } });
    if (!order) throw notFoundError('Order tidak ditemukan.');
    if (order.status === OrderStatus.Paid) {
      throw conflictError('Order yang sudah Paid tidak bisa dibatalkan.');
    }
    if (order.status === OrderStatus.Cancelled) {
      throw conflictError('Order sudah dibatalkan.');
    }
    const updated = await this.prisma.order.update({
      where: { id },
      data: { status: OrderStatus.Cancelled },
      include: orderInclude,
    });
    return toOrderDto(updated);
  }
}

export function parseOrderStatus(raw: string): OrderStatus | null {
  const found = Object.values(OrderStatus).find(
    (status) => status.toLowerCase() === raw.trim().toLowerCase(),
  );
  return found ?? null;
}

export function toOrderDto(order: {
  id: string;
  contactId: string;
  conversationId: string | null;
  dealId: string | null;
  status: string;
  total: unknown;
  notes: string | null;
  createdAt: Date;
  updatedAt: Date;
  contact: { name: string | null; phoneNumber: string };
  items: {
    id: string;
    catalogItemId: string | null;
    name: string;
    price: unknown;
    quantity: number;
    subtotal: unknown;
  }[];
}): OrderDto {
  return {
    id: order.id,
    contactId: order.contactId,
    contactName: order.contact.name,
    phoneNumber: order.contact.phoneNumber,
    conversationId: order.conversationId,
    dealId: order.dealId,
    status: order.status,
    total: Number(order.total),
    notes: order.notes,
    items: order.items.map((item) => ({
      id: item.id,
      catalogItemId: item.catalogItemId,
      name: item.name,
      price: Number(item.price),
      quantity: item.quantity,
      subtotal: Number(item.subtotal),
    })),
    createdAt: order.createdAt.toISOString(),
    updatedAt: order.updatedAt.toISOString(),
  };
}
