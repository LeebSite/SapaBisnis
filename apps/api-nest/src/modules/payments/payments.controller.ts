import {
  Body,
  Controller,
  Get,
  HttpCode,
  Param,
  ParseUUIDPipe,
  Post,
  UseGuards,
} from '@nestjs/common';
import { Permissions } from '../auth/decorators/permissions.decorator';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { PermissionsGuard } from '../auth/guards/permissions.guard';
import { InboxGateway } from '../whatsapp/inbox.gateway';
import { PaymentsService } from './payments.service';
import type { MidtransNotification, PaymentDto } from './payments.types';

// Pembayaran QRIS Tahap 5 v2: endpoint dan permission sama dengan
// PaymentsController v1; event PaymentCreated/PaymentUpdated dan
// OrderUpdated setelah settlement.
@Controller('payments')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class PaymentsController {
  constructor(
    private readonly payments: PaymentsService,
    private readonly gateway: InboxGateway,
  ) {}

  @Post('orders/:orderId/qris')
  @HttpCode(200)
  @Permissions('payments.manage')
  async createQris(
    @Param('orderId', ParseUUIDPipe) orderId: string,
  ): Promise<PaymentDto> {
    const payment = await this.payments.createQrisCharge(orderId);
    this.gateway.emitPaymentCreated(payment);
    return payment;
  }

  @Get('orders/:orderId')
  @Permissions('payments.read')
  listByOrder(
    @Param('orderId', ParseUUIDPipe) orderId: string,
  ): Promise<PaymentDto[]> {
    return this.payments.listByOrder(orderId);
  }

  @Get(':id')
  @Permissions('payments.read')
  getById(@Param('id', ParseUUIDPipe) id: string): Promise<PaymentDto> {
    return this.payments.getById(id);
  }
}

// Webhook Midtrans tanpa JWT; keamanannya signature_key SHA512 yang
// diverifikasi di service. Selalu 200 bila signature valid.
@Controller('webhooks/midtrans')
export class MidtransWebhookController {
  constructor(
    private readonly payments: PaymentsService,
    private readonly gateway: InboxGateway,
  ) {}

  @Post()
  @HttpCode(200)
  async notification(
    @Body() body: MidtransNotification,
  ): Promise<{ status: string; error?: string }> {
    const result = await this.payments.processNotification(body);
    if (result.payment) {
      this.gateway.emitPaymentUpdated(result.payment);
      if (result.orderPaid) {
        this.gateway.emitOrderUpdated({
          id: result.payment.orderId,
          status: 'Paid',
        });
      }
    }
    return result.error
      ? { status: 'ok', error: result.error }
      : { status: 'ok' };
  }
}
