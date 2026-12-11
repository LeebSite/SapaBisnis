import { Injectable } from '@nestjs/common';
import { BookingStatus, Prisma } from '@prisma/client';
import {
  conflictError,
  normalizePaging,
  notFoundError,
  validationError,
} from '../../common/errors';
import { PrismaService } from '../../common/prisma/prisma.service';
import type { PagedResult } from '../inbox/inbox.types';
import type { BookingDto, ListBookingsParams } from './bookings.types';
import type { CreateBookingDto } from './dto/bookings.dto';

const bookingInclude = {
  contact: true,
  catalogItem: true,
} as const;

// Use case Booking Tahap 4 v2, meniru handler Bookings v1: slot
// resource dengan penolakan double booking. Cek konflik di dalam
// transaksi Serializable (mulai lama < selesai baru DAN selesai lama
// > mulai baru, booking Cancelled tidak menghalangi), ditambah
// exclusion constraint database bookings_no_overlap di migrasi
// sebagai penjaga terakhir — lebih kuat dari v1.
@Injectable()
export class BookingsService {
  constructor(private readonly prisma: PrismaService) {}

  async list(
    params: ListBookingsParams,
  ): Promise<PagedResult<BookingDto>> {
    const { page, pageSize } = normalizePaging(params.page, params.pageSize);
    let status: BookingStatus | undefined;
    if (params.status?.trim()) {
      status =
        Object.values(BookingStatus).find(
          (s) => s.toLowerCase() === params.status!.trim().toLowerCase(),
        ) ?? undefined;
      if (!status) {
        throw validationError(
          'Status tidak dikenal. Isi Booked, Paid, atau Cancelled.',
        );
      }
    }
    let dateRange: { startAt: { lt: Date }; endAt: { gt: Date } } | undefined;
    if (params.date) {
      // Tanggal dibaca sebagai hari WIB (UTC+7), sama seperti dashboard v1.
      const start = new Date(`${params.date}T00:00:00+07:00`);
      if (Number.isNaN(start.getTime())) {
        throw validationError('Tanggal harus berformat yyyy-MM-dd.');
      }
      const end = new Date(start.getTime() + 24 * 60 * 60 * 1000);
      dateRange = { startAt: { lt: end }, endAt: { gt: start } };
    }
    const where = {
      ...(params.contactId ? { contactId: params.contactId } : {}),
      ...(params.resource?.trim()
        ? {
            resource: {
              contains: params.resource.trim(),
              mode: 'insensitive' as const,
            },
          }
        : {}),
      ...(status ? { status } : {}),
      ...(dateRange ?? {}),
    };
    const totalCount = await this.prisma.booking.count({ where });
    const bookings = await this.prisma.booking.findMany({
      where,
      include: bookingInclude,
      orderBy: { startAt: 'asc' },
      skip: (page - 1) * pageSize,
      take: pageSize,
    });
    return {
      items: bookings.map(toBookingDto),
      totalCount,
      page,
      pageSize,
    };
  }

  async getById(id: string): Promise<BookingDto> {
    const booking = await this.prisma.booking.findUnique({
      where: { id },
      include: bookingInclude,
    });
    if (!booking) throw notFoundError('Booking tidak ditemukan.');
    return toBookingDto(booking);
  }

  async create(dto: CreateBookingDto): Promise<BookingDto> {
    const startAt = new Date(dto.startAt);
    const endAt = new Date(dto.endAt);
    if (
      Number.isNaN(startAt.getTime()) ||
      Number.isNaN(endAt.getTime()) ||
      endAt <= startAt
    ) {
      throw validationError('Waktu selesai harus setelah waktu mulai.');
    }
    const contact = await this.prisma.contact.findUnique({
      where: { id: dto.contactId },
    });
    if (!contact) throw notFoundError('Kontak tidak ditemukan.');
    if (dto.catalogItemId) {
      const item = await this.prisma.catalogItem.findUnique({
        where: { id: dto.catalogItemId },
      });
      if (!item) throw notFoundError('Item katalog tidak ditemukan.');
    }
    if (dto.orderId) {
      const order = await this.prisma.order.findUnique({
        where: { id: dto.orderId },
      });
      if (!order) throw notFoundError('Order tidak ditemukan.');
    }
    const resource = dto.resource.trim();
    try {
      const booking = await this.prisma.$transaction(
        async (tx) => {
          const conflict = await tx.booking.findFirst({
            where: {
              resource: { equals: resource, mode: 'insensitive' },
              status: { not: BookingStatus.Cancelled },
              startAt: { lt: endAt },
              endAt: { gt: startAt },
            },
          });
          if (conflict) {
            throw conflictError(
              'Slot sudah dibooking pada waktu tersebut.',
            );
          }
          return tx.booking.create({
            data: {
              contactId: dto.contactId,
              catalogItemId: dto.catalogItemId ?? null,
              orderId: dto.orderId ?? null,
              resource,
              startAt,
              endAt,
              notes: dto.notes?.trim() || null,
            },
            include: bookingInclude,
          });
        },
        { isolationLevel: Prisma.TransactionIsolationLevel.Serializable },
      );
      return toBookingDto(booking);
    } catch (error) {
      // Exclusion constraint bookings_no_overlap (SQLSTATE 23P01)
      // atau konflik serialisasi (P2034): slot bentrok juga.
      if (isOverlapViolation(error)) {
        throw conflictError('Slot sudah dibooking pada waktu tersebut.');
      }
      throw error;
    }
  }

  async cancel(id: string): Promise<BookingDto> {
    const booking = await this.prisma.booking.findUnique({ where: { id } });
    if (!booking) throw notFoundError('Booking tidak ditemukan.');
    if (booking.status === BookingStatus.Paid) {
      throw conflictError('Booking yang sudah Paid tidak bisa dibatalkan.');
    }
    if (booking.status === BookingStatus.Cancelled) {
      throw conflictError('Booking sudah dibatalkan.');
    }
    const updated = await this.prisma.booking.update({
      where: { id },
      data: { status: BookingStatus.Cancelled },
      include: bookingInclude,
    });
    return toBookingDto(updated);
  }
}

function isOverlapViolation(error: unknown): boolean {
  if (typeof error !== 'object' || error === null) return false;
  const code = (error as { code?: unknown }).code;
  if (code === 'P2034') return true;
  const message = String((error as { message?: unknown }).message ?? '');
  return message.includes('bookings_no_overlap') || message.includes('23P01');
}

export function toBookingDto(booking: {
  id: string;
  contactId: string;
  catalogItemId: string | null;
  orderId: string | null;
  resource: string;
  startAt: Date;
  endAt: Date;
  status: string;
  notes: string | null;
  createdAt: Date;
  updatedAt: Date;
  contact: { name: string | null; phoneNumber: string };
  catalogItem: { name: string } | null;
}): BookingDto {
  return {
    id: booking.id,
    contactId: booking.contactId,
    contactName: booking.contact.name,
    phoneNumber: booking.contact.phoneNumber,
    catalogItemId: booking.catalogItemId,
    catalogItemName: booking.catalogItem?.name ?? null,
    orderId: booking.orderId,
    resource: booking.resource,
    startAt: booking.startAt.toISOString(),
    endAt: booking.endAt.toISOString(),
    status: booking.status,
    notes: booking.notes,
    createdAt: booking.createdAt.toISOString(),
    updatedAt: booking.updatedAt.toISOString(),
  };
}
