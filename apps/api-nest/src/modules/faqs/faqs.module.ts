import { Module } from '@nestjs/common';
import { WhatsAppModule } from '../whatsapp/whatsapp.module';
import { FaqsController } from './faqs.controller';
import { FaqsService } from './faqs.service';

// Modul FAQ toko Tahap 6 v2; FaqsService dipakai AI agent.
@Module({
  imports: [WhatsAppModule],
  controllers: [FaqsController],
  providers: [FaqsService],
  exports: [FaqsService],
})
export class FaqsModule {}
