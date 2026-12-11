import { BullModule } from '@nestjs/bullmq';
import { Module } from '@nestjs/common';
import { WhatsAppModule } from '../whatsapp/whatsapp.module';
import { BROADCAST_QUEUE } from './broadcast-queue';
import { BroadcastProcessor } from './broadcast.processor';
import { BroadcastsController } from './broadcasts.controller';
import { BroadcastsService } from './broadcasts.service';

// Modul broadcast Tahap 6 v2: antrean BullMQ "broadcast" pengganti
// Hangfire di v1.
@Module({
  imports: [
    BullModule.registerQueue({ name: BROADCAST_QUEUE }),
    WhatsAppModule,
  ],
  controllers: [BroadcastsController],
  providers: [BroadcastsService, BroadcastProcessor],
  exports: [BroadcastsService],
})
export class BroadcastsModule {}
