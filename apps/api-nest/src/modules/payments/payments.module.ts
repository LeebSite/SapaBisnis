import { Module } from '@nestjs/common';
import { WhatsAppModule } from '../whatsapp/whatsapp.module';
import { MIDTRANS_CLIENT, MidtransClient } from './midtrans.client';
import {
  MidtransWebhookController,
  PaymentsController,
} from './payments.controller';
import { PaymentsService } from './payments.service';

// Modul Pembayaran QRIS Tahap 5 v2: endpoint /api/payments dan
// webhook /api/webhooks/midtrans.
@Module({
  imports: [WhatsAppModule],
  controllers: [PaymentsController, MidtransWebhookController],
  providers: [
    PaymentsService,
    { provide: MIDTRANS_CLIENT, useClass: MidtransClient },
  ],
  exports: [PaymentsService],
})
export class PaymentsModule {}
