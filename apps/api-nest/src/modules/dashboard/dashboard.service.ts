import { Injectable } from '@nestjs/common';
import { BookingStatus, ConversationStatus } from '@prisma/client';
import { PrismaService } from '../../common/prisma/prisma.service';
import type { DashboardSummaryDto } from './dashboard.types';

// Ringkasan dashboard Tahap 7 v2, meniru GetDashboardSummaryQuery v1:
// angka hari ini dalam batas hari WIB (UTC+7) + 5 percakapan dan
// 5 order terbaru. Pemasukan = pembayaran settlement/capture menurut
// waktu baris pembayaran dibuat; booking hari ini menurut StartAt
// slotnya dan yang batal tidak dihitung.
@Injectable()
export class DashboardService {
  constructor(private readonly prisma: PrismaService) {}

  async summary(now = new Date()): Promise<DashboardSummaryDto> {
    const { start, end } = wibDayBounds(now);
    const today = { gte: start, lt: end };

    const [
      messagesToday,
      openConversations,
      ordersToday,
      revenue,
      bookingsToday,
      conversations,
      orders,
    ] = await Promise.all([
      this.prisma.message.count({ where: { createdAt: today } }),
      this.prisma.conversation.count({
        where: { status: ConversationStatus.Open },
      }),
      this.prisma.order.count({ where: { createdAt: today } }),
      this.prisma.payment.aggregate({
        where: {
          status: { in: ['settlement', 'capture'] },
          createdAt: today,
        },
        _sum: { grossAmount: true },
      }),
      this.prisma.booking.count({
        where: {
          startAt: today,
          status: { not: BookingStatus.Cancelled },
        },
      }),
      this.prisma.conversation.findMany({
        include: {
          contact: { select: { name: true, phoneNumber: true } },
          messages: {
            orderBy: { createdAt: 'desc' },
            take: 1,
            select: { body: true },
          },
        },
        orderBy: [{ lastMessageAt: 'desc' }, { createdAt: 'desc' }],
        take: 5,
      }),
      this.prisma.order.findMany({
        include: {
          contact: { select: { name: true, phoneNumber: true } },
        },
        orderBy: { createdAt: 'desc' },
        take: 5,
      }),
    ]);

    return {
      messagesToday,
      openConversations,
      ordersToday,
      revenueToday: Number(revenue._sum.grossAmount ?? 0),
      bookingsToday,
      recentConversations: conversations.map((conversation) => ({
        conversationId: conversation.id,
        contactName:
          conversation.contact.name ?? conversation.contact.phoneNumber,
        contactPhone: conversation.contact.phoneNumber,
        status: conversation.status,
        lastMessage: conversation.messages[0]?.body ?? null,
        lastMessageAt: conversation.lastMessageAt?.toISOString() ?? null,
      })),
      recentOrders: orders.map((order) => ({
        orderId: order.id,
        contactName: order.contact.name ?? order.contact.phoneNumber,
        total: Number(order.total),
        status: order.status,
        createdAt: order.createdAt.toISOString(),
      })),
    };
  }
}

// Batas hari WIB (00.00-24.00 UTC+7) sebagai instant UTC.
export function wibDayBounds(now: Date): { start: Date; end: Date } {
  const wibNow = new Date(now.getTime() + 7 * 60 * 60 * 1000);
  const start = new Date(
    Date.UTC(
      wibNow.getUTCFullYear(),
      wibNow.getUTCMonth(),
      wibNow.getUTCDate(),
    ) -
      7 * 60 * 60 * 1000,
  );
  return { start, end: new Date(start.getTime() + 24 * 60 * 60 * 1000) };
}
