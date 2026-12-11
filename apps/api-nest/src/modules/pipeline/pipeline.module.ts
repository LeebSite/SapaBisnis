import { Module } from '@nestjs/common';
import { WhatsAppModule } from '../whatsapp/whatsapp.module';
import { PipelineController } from './pipeline.controller';
import { PipelineService } from './pipeline.service';

// Modul Pipeline Tahap 3 v2: endpoint /api/pipeline (kanban deal),
// event realtime memakai gateway inbox dari modul WhatsApp.
@Module({
  imports: [WhatsAppModule],
  controllers: [PipelineController],
  providers: [PipelineService],
  exports: [PipelineService],
})
export class PipelineModule {}
