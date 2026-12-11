import { createHash } from 'node:crypto';
import { describe, expect, it, vi } from 'vitest';
import {
  generateMidtransOrderId,
  PaymentsService,
} from './payments.service';

// Test Pembayaran QRIS Tahap 5 v2 dengan Prisma + client Midtrans
// palsu: charge pending tidak ganda, signature salah 401, settlement
// mengubah order/booking Paid dan deal pindah Lunas, idempotent.
const SERVER_KEY = 'SB-Mid-server-test';

function sign(orderId: string, statusCode: string, gross: string): string {
  return createHash('sha512')
    .update(`${orderId}${statusCode}${gross}${SERVER_KEY}`)
    .digest('hex');
}

function makeWorld() {
  const contact = {
    id: 'contact-1',
    name: 'Budi',
    phoneNumber: '6281234567890',
  };
  const stages = [
    { id: 'stage-order', name: 'Order' },
    { id: 'stage-lunas', name: 'Lunas' },
  ];
  const deal: Record<string, unknown> = {
    id: 'deal-1',
    pipelineStageId: 'stage-order',
    position: 0,
  };
  const order: Record<string, unknown> = {
    id: 'order-1',
    contactId: contact.id,
    dealId: 'deal-1',
    status: 'Created',
    total: 150000,
    contact,
  };
  const booking: Record<string, unknown> = {
    id: 'booking-1',
    orderId: 'order-1',
    status: 'Booked',
  };
  const payments: Record<string, unknown>[] = [];
  const history: Record<string, unknown>[] = [];
  let seq = 0;
  const prisma = {
    order: {
      findUnique: vi.fn(async ({ where }: never) =>
        (where as { id: string }).id === order.id ? order : null,
      ),
      update: vi.fn(async ({ data }: never) => {
        Object.assign(order, data);
        return order;
      }),
    },
    payment: {
      findFirst: vi.fn(async ({ where }: never) => {
        const w = where as { orderId: string; status: string };
        return (
          payments.find(
            (p) => p.orderId === w.orderId && p.status === w.status,
          ) ?? null
        );
      }),
      findMany: vi.fn(async () => payments),
      findUnique: vi.fn(async ({ where }: never) => {
        const w = where as { id?: string; midtransOrderId?: string };
        const found = payments.find(
          (p) => p.id === w.id || p.midtransOrderId === w.midtransOrderId,
        );
        return found ? { ...found, order } : null;
      }),
      create: vi.fn(async ({ data }: never) => {
        const payment = {
          id: `payment-${++seq}`,
          createdAt: new Date(),
          updatedAt: new Date(),
          ...(data as Record<string, unknown>),
        };
        payments.push(payment);
        return payment;
      }),
      update: vi.fn(async ({ where, data }: never) => {
        const p = payments.find(
          (x) => x.id === (where as { id: string }).id,
        )!;
        Object.assign(p, data);
        return p;
      }),
    },
    booking: {
      updateMany: vi.fn(async ({ data }: never) => {
        Object.assign(booking, data);
        return { count: 1 };
      }),
    },
    deal: {
      findUnique: vi.fn(async () => ({
        ...deal,
        pipelineStage: stages.find((s) => s.id === deal.pipelineStageId),
      })),
      findFirst: vi.fn(async () => null),
      update: vi.fn(async ({ data }: never) => {
        Object.assign(deal, data);
        return deal;
      }),
    },
    pipelineStage: {
      findFirst: vi.fn(async ({ where }: never) =>
        stages.find((s) => s.name === (where as { name: string }).name) ??
        null,
      ),
    },
    dealStageHistory: {
      create: vi.fn(async ({ data }: never) => {
        const row = { id: `history-${++seq}`, ...(data as object) };
        history.push(row);
        return row;
      }),
    },
    $transaction: vi.fn(async (fn: (tx: unknown) => Promise<unknown>) =>
      fn(prisma),
    ),
  };
  const config = {
    get: vi.fn((key: string) =>
      key === 'midtrans.serverKey' ? SERVER_KEY : undefined,
    ),
  };
  const midtrans = {
    chargeQris: vi.fn(async () => ({
      transactionId: 'trx-1',
      status: 'pending',
      qrCodeUrl: 'https://example.test/qr.png',
    })),
  };
  const service = new PaymentsService(
    prisma as never,
    config as never,
    midtrans as never,
  );
  return { service, prisma, midtrans, order, booking, deal, payments, history };
}

describe('PaymentsService Tahap 5 v2', () => {
  it('charge QRIS membuat payment pending ber-QR, charge kedua tidak ganda', async () => {
    const { service, midtrans, payments } = makeWorld();
    const first = await service.createQrisCharge('order-1');
    const second = await service.createQrisCharge('order-1');
    expect(first.status).toBe('pending');
    expect(first.qrCodeUrl).toContain('qr.png');
    expect(first.midtransOrderId).toMatch(/^SB-[0-9a-f]{8}-\d{14}$/);
    expect(second.id).toBe(first.id);
    expect(midtrans.chargeQris).toHaveBeenCalledTimes(1);
    expect(payments).toHaveLength(1);
  });

  it('order Paid tidak bisa dibuatkan pembayaran baru', async () => {
    const { service, order } = makeWorld();
    order.status = 'Paid';
    await expect(service.createQrisCharge('order-1')).rejects.toMatchObject({
      status: 409,
    });
  });

  it('webhook signature salah ditolak 401 dan tidak mengubah data', async () => {
    const { service, order } = makeWorld();
    const payment = await service.createQrisCharge('order-1');
    await expect(
      service.processNotification({
        order_id: payment.midtransOrderId,
        transaction_id: 'trx-1',
        transaction_status: 'settlement',
        status_code: '200',
        gross_amount: '150000.00',
        signature_key: 'salah',
      }),
    ).rejects.toMatchObject({ status: 401 });
    expect(order.status).toBe('Created');
  });

  it('settlement: order dan booking Paid, deal pindah Lunas berriwayat, idempotent', async () => {
    const { service, order, booking, deal, history } = makeWorld();
    const payment = await service.createQrisCharge('order-1');
    const notification = {
      order_id: payment.midtransOrderId,
      transaction_id: 'trx-1',
      transaction_status: 'settlement',
      status_code: '200',
      gross_amount: '150000.00',
      signature_key: sign(payment.midtransOrderId, '200', '150000.00'),
    };
    const result = await service.processNotification(notification);
    expect(result.orderPaid).toBe(true);
    expect(order.status).toBe('Paid');
    expect(booking.status).toBe('Paid');
    expect(deal.pipelineStageId).toBe('stage-lunas');
    expect(history).toHaveLength(1);
    expect(history[0].fromStageName).toBe('Order');
    expect(history[0].toStageName).toBe('Lunas');

    const again = await service.processNotification(notification);
    expect(again.orderPaid).toBe(true);
    expect(history).toHaveLength(1);
  });

  it('webhook order tidak dikenal: 200 + error, bukan throw', async () => {
    const { service } = makeWorld();
    const result = await service.processNotification({
      order_id: 'SB-tidakada-20261212000000',
      transaction_id: 'trx-x',
      transaction_status: 'settlement',
      status_code: '200',
      gross_amount: '1000.00',
      signature_key: sign('SB-tidakada-20261212000000', '200', '1000.00'),
    });
    expect(result.payment).toBeNull();
    expect(result.error).toBe('order_not_found');
  });

  it('generateMidtransOrderId berformat SB-xxxxxxxx-yyyyMMddHHmmss', () => {
    expect(generateMidtransOrderId(new Date(2026, 11, 12, 1, 2, 3))).toMatch(
      /^SB-[0-9a-f]{8}-20261212010203$/,
    );
  });
});
