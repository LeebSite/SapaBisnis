import { describe, expect, it, vi } from 'vitest';
import { DashboardService, wibDayBounds } from './dashboard.service';

// Test dashboard Tahap 7 v2 dengan Prisma palsu in-memory.
describe('wibDayBounds', () => {
  it('batas hari WIB untuk instant UTC', () => {
    // 2026-12-12 01.00 WIB = 2026-12-11 18.00 UTC.
    const { start, end } = wibDayBounds(new Date('2026-12-11T18:00:00Z'));
    expect(start.toISOString()).toBe('2026-12-11T17:00:00.000Z');
    expect(end.toISOString()).toBe('2026-12-12T17:00:00.000Z');
  });
});

describe('DashboardService', () => {
  it('ringkasan hari ini + 5 terbaru', async () => {
    const prisma = {
      message: { count: vi.fn(async () => 12) },
      conversation: {
        count: vi.fn(async () => 3),
        findMany: vi.fn(async () => [
          {
            id: 'conv-1',
            status: 'Open',
            lastMessageAt: new Date('2026-12-12T02:00:00Z'),
            contact: { name: null, phoneNumber: '6281' },
            messages: [{ body: 'halo' }],
          },
        ]),
      },
      order: {
        count: vi.fn(async () => 2),
        findMany: vi.fn(async () => [
          {
            id: 'order-1',
            total: 150000,
            status: 'Paid',
            createdAt: new Date('2026-12-12T01:00:00Z'),
            contact: { name: 'Budi', phoneNumber: '6281' },
          },
        ]),
      },
      payment: {
        aggregate: vi.fn(async () => ({ _sum: { grossAmount: 150000 } })),
      },
      booking: { count: vi.fn(async () => 1) },
    };
    const service = new DashboardService(prisma as never);
    const summary = await service.summary(new Date('2026-12-12T03:00:00Z'));
    expect(summary.messagesToday).toBe(12);
    expect(summary.openConversations).toBe(3);
    expect(summary.ordersToday).toBe(2);
    expect(summary.revenueToday).toBe(150000);
    expect(summary.bookingsToday).toBe(1);
    expect(summary.recentConversations[0]).toMatchObject({
      contactName: '6281',
      lastMessage: 'halo',
    });
    expect(summary.recentOrders[0]).toMatchObject({
      contactName: 'Budi',
      total: 150000,
      status: 'Paid',
    });
    // Booking batal tidak dihitung: filter status bukan Cancelled.
    expect(prisma.booking.count.mock.calls[0][0].where.status).toEqual({
      not: 'Cancelled',
    });
  });
});
