import { Module } from '@nestjs/common';
import { WhatsAppModule } from '../whatsapp/whatsapp.module';
import { OrdersController } from './orders.controller';
import { OrdersService } from './orders.service';

// Modul Order Tahap 4 v2: endpoint /api/orders. OrdersService dipakai
// modul pembayaran Tahap 5 untuk menandai order Paid.
@Module({
  imports: [WhatsAppModule],
  controllers: [OrdersController],
  providers: [OrdersService],
  exports: [OrdersService],
})
export class OrdersModule {}
