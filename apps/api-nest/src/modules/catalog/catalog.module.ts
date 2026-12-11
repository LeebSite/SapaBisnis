import { Module } from '@nestjs/common';
import { WhatsAppModule } from '../whatsapp/whatsapp.module';
import { CatalogController } from './catalog.controller';
import { CatalogService } from './catalog.service';

// Modul Katalog Tahap 4 v2: endpoint /api/catalog.
@Module({
  imports: [WhatsAppModule],
  controllers: [CatalogController],
  providers: [CatalogService],
  exports: [CatalogService],
})
export class CatalogModule {}
