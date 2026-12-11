import { Module } from '@nestjs/common';
import { WhatsAppModule } from '../whatsapp/whatsapp.module';
import { ContactsController } from './contacts.controller';
import { ContactsService } from './contacts.service';

// Modul Kontak Tahap 3 v2: endpoint /api/contacts, event realtime
// memakai gateway inbox dari modul WhatsApp.
@Module({
  imports: [WhatsAppModule],
  controllers: [ContactsController],
  providers: [ContactsService],
  exports: [ContactsService],
})
export class ContactsModule {}
