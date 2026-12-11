import { Module } from '@nestjs/common';
import { WhatsAppModule } from '../whatsapp/whatsapp.module';
import { TemplatesController } from './templates.controller';
import { TemplatesService } from './templates.service';

// Modul template pesan Tahap 6 v2.
@Module({
  imports: [WhatsAppModule],
  controllers: [TemplatesController],
  providers: [TemplatesService],
  exports: [TemplatesService],
})
export class TemplatesModule {}
