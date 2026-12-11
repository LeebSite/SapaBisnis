import { Module } from '@nestjs/common';
import { WhatsAppModule } from '../whatsapp/whatsapp.module';
import { InboxController } from './inbox.controller';
import { InboxService } from './inbox.service';

// Modul Inbox Tim Tahap 2 v2: endpoint /api/inbox memakai provider
// WhatsApp aktif dan gateway realtime dari modul WhatsApp Tahap 1.
@Module({
  imports: [WhatsAppModule],
  controllers: [InboxController],
  providers: [InboxService],
  exports: [InboxService],
})
export class InboxModule {}
