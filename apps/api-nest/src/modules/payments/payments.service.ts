import { HttpException, HttpStatus, Inject, Injectable, Logger } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import { BookingStatus, OrderStatus } from '@prisma/client';
import { createHash, randomBytes, timingSafeEqual } from 'node:crypto';
import {
  conflictError,
  notFoundError,
  validationError,
} from '../../common/errors';
import { PrismaService } from '../../common/prisma/prisma.service';
import {
  MIDTRANS_CLIENT,
  MidtransError,
  type IMidtransClient,
} from './midtrans.client';
import type {
  MidtransNotification,
  PaymentDto,
  WebhookResult,
} from './payments.types';

// Use case Pembayaran QRIS Tahap 5 v2, meniru handler Payments v1:
// buat charge QRIS dari order (pending yang ada dikembalikan lagi,
// tidak charge ganda), baca pembayaran, proses webhook Midtrans
// (verifikasi signature SHA512, idempotent, settlement/capture
// mengubah order + booking terkait jadi Paid dan memindah kartu
// deal ke tahap "Lunas" berriwayat).
@Injectable()
export class PaymentsService {
  private readonly logger = new Logger(PaymentsService.name);

  constructor(
    private readonly prisma: PrismaService,
    private readonly config: ConfigService,
    @Inject(MIDTRANS_CLIENT)
    private readonly midtrans: IMidtransClient,
  ) {}

  async createQrisCharge(orderId: string): Promise<PaymentDto> {
    const order = await this.prisma.order.findUnique({
      where: { id: orderId },
      include: { contact: true },
    });
    if (!order) throw notFoundError('Order tidak ditemukan.');
    if (order.status === OrderStatus.Paid) {
      throw conflictError('Order sudah lunas.');
    }
    if (order.status === OrderStatus.Cancelled) {
      throw conflictError('Order sudah dibatalkan.');
    }
    const pending = await this.prisma.payment.findFirst({
      where: { orderId, status: 'pending' },
      orderBy: { createdAt: 'desc' },
    });
    if (pending) return toPaymentDto(pending);

    const midtransOrderId = generateMidtransOrderId();
    const grossAmount = Number(order.total);
    let charge;
    try {
      charge = await this.midtrans.chargeQris({
        midtransOrderId,
        grossAmount,
        customerName: order.contact.name,
        customerPhone: order.contact.phoneNumber,
      });
    } catch (error) {
      if (error instanceof MidtransError) {
        throw new HttpException(
          { code: 'midtrans_failed', message: error.message },
          HttpStatus.BAD_GATEWAY,
        );
      }
      throw error;
    }
    const payment = await this.prisma.payment.create({
      data: {
        orderId,
        midtransOrderId,
        transactionId: charge.transactionId,
        status: charge.status,
        grossAmount,
        paymentType: 'qris',
        qrCodeUrl: charge.qrCodeUrl,
      },
    });
    return toPaymentDto(payment);
  }

  async listByOrder(orderId: string): Promise<PaymentDto[]> {
    const order = await this.prisma.order.findUnique({
      where: { id: orderId },
    });
    if (!order) throw notFoundError('Order tidak ditemukan.');
    const payments = await this.prisma.payment.findMany({
      where: { orderId },
      orderBy: { createdAt: 'desc' },
    });
    return payments.map(toPaymentDto);
  }

  async getById(id: string): Promise<PaymentDto> {
    const payment = await this.prisma.payment.findUnique({ where: { id } });
    if (!payment) throw notFoundError('Pembayaran tidak ditemukan.');
    return toPaymentDto(payment);
  }

  // Webhook Midtrans tanpa JWT, keamanannya signature_key SHA512
  // (order_id + status_code + gross_amount + ServerKey). Signature
  // salah 401 dan tidak mengubah data; order tidak dikenal tetap
  // 200 + error supaya Midtrans berhenti retry, sama seperti v1.
  async processNotification(
    notification: MidtransNotification,
  ): Promise<WebhookResult> {
    const {
      order_id: midtransOrderId,
      transaction_id: transactionId,
      transaction_status: transactionStatus,
      status_code: statusCode,
      gross_amount: grossAmount,
      signature_key: signatureKey,
    } = notification;
    if (
      !midtransOrderId ||
      !transactionStatus ||
      !statusCode ||
      !grossAmount ||
      !signatureKey
    ) {
      throw validationError('Field notifikasi Midtrans tidak lengkap.');
    }
    const serverKey = this.config.get<string>('midtrans.serverKey') ?? '';
    const expected = createHash('sha512')
      .update(`${midtransOrderId}${statusCode}${grossAmount}${serverKey}`)
      .digest('hex');
    if (!safeEqualHex(expected, signatureKey)) {
      throw new HttpException(
        { code: 'invalid_signature', message: 'Signature tidak valid.' },
        HttpStatus.UNAUTHORIZED,
      );
    }
    const payment = await this.prisma.payment.findUnique({
      where: { midtransOrderId },
      include: { order: true },
    });
    if (!payment) {
      this.logger.warn(
        `Notifikasi Midtrans untuk order tidak dikenal: ${midtransOrderId}`,
      );
      return { payment: null, orderPaid: false, error: 'order_not_found' };
    }
    // Idempotent: status dan transaction_id sama = tidak diubah.
    if (
      payment.status === transactionStatus &&
      (payment.transactionId ?? null) === (transactionId ?? null)
    ) {
      return {
        payment: toPaymentDto(payment),
        orderPaid: payment.order.status === OrderStatus.Paid,
      };
    }
    const isPaid =
      transactionStatus === 'settlement' || transactionStatus === 'capture';
    const updated = await this.prisma.$transaction(async (tx) => {
      const updatedPayment = await tx.payment.update({
        where: { id: payment.id },
        data: {
          status: transactionStatus,
          transactionId: transactionId ?? payment.transactionId,
        },
      });
      if (isPaid && payment.order.status !== OrderStatus.Paid) {
        await tx.order.update({
          where: { id: payment.orderId },
          data: { status: OrderStatus.Paid },
        });
        await tx.booking.updateMany({
          where: {
            orderId: payment.orderId,
            status: { not: BookingStatus.Cancelled },
          },
          data: { status: BookingStatus.Paid },
        });
        // Kartu deal pindah ke tahap "Lunas" bila tahap itu masih ada
        // dengan nama persis itu; label diganti owner = tidak dipindah.
        if (payment.order.dealId) {
          const deal = await tx.deal.findUnique({
            where: { id: payment.order.dealId },
            include: { pipelineStage: true },
          });
          const lunas = await tx.pipelineStage.findFirst({
            where: { name: 'Lunas' },
          });
          if (deal && lunas && deal.pipelineStageId !== lunas.id) {
            const last = await tx.deal.findFirst({
              where: { pipelineStageId: lunas.id },
              orderBy: { position: 'desc' },
            });
            await tx.deal.update({
              where: { id: deal.id },
              data: {
                pipelineStageId: lunas.id,
                position: (last?.position ?? -1) + 1,
              },
            });
            await tx.dealStageHistory.create({
              data: {
                dealId: deal.id,
                fromPipelineStageId: deal.pipelineStageId,
                fromStageName: deal.pipelineStage.name,
                toPipelineStageId: lunas.id,
                toStageName: lunas.name,
                movedByUserId: null,
              },
            });
          }
        }
      }
      return updatedPayment;
    });
    return { payment: toPaymentDto(updated), orderPaid: isPaid };
  }
}

// SB-xxxxxxxx-yyyyMMddHHmmss, sama seperti v1.
export function generateMidtransOrderId(now = new Date()): string {
  const random = randomBytes(4).toString('hex');
  const pad = (n: number) => String(n).padStart(2, '0');
  const stamp =
    `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}` +
    `${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`;
  return `SB-${random}-${stamp}`;
}

function safeEqualHex(a: string, b: string): boolean {
  const bufA = Buffer.from(a.toLowerCase());
  const bufB = Buffer.from(b.toLowerCase());
  return bufA.length === bufB.length && timingSafeEqual(bufA, bufB);
}

export function toPaymentDto(payment: {
  id: string;
  orderId: string;
  midtransOrderId: string;
  transactionId: string | null;
  status: string;
  grossAmount: unknown;
  paymentType: string;
  qrCodeUrl: string | null;
  createdAt: Date;
  updatedAt: Date;
}): PaymentDto {
  return {
    id: payment.id,
    orderId: payment.orderId,
    midtransOrderId: payment.midtransOrderId,
    transactionId: payment.transactionId,
    status: payment.status,
    grossAmount: Number(payment.grossAmount),
    paymentType: payment.paymentType,
    qrCodeUrl: payment.qrCodeUrl,
    createdAt: payment.createdAt.toISOString(),
    updatedAt: payment.updatedAt.toISOString(),
  };
}
