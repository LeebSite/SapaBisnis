import { BullModule } from '@nestjs/bullmq';
import { Module } from '@nestjs/common';
import { ConfigModule, ConfigService } from '@nestjs/config';
import { JwtModule } from '@nestjs/jwt';
import { InboxGateway } from './inbox.gateway';
import { IncomingMessageHooksService } from './incoming-message-hooks.service';
import { IncomingMessageService } from './incoming-message.service';
import { createWhatsAppProvider } from './providers/whatsapp-provider.factory';
import { WHATSAPP_PROVIDER } from './providers/whatsapp-provider.interface';
import {
  WHATSAPP_INBOUND_QUEUE,
  WhatsAppQueueService,
} from './whatsapp-queue';
import { WhatsAppInboundProcessor } from './whatsapp-inbound.processor';
import { WhatsAppWebhookController } from './whatsapp-webhook.controller';

// Modul WhatsApp Tahap 1 v2: provider aktif (fail fast bila token kosong),
// webhook masuk, antrean whatsapp-inbound, dan gateway inbox realtime.
@Module({
  imports: [
    BullModule.registerQueue({ name: WHATSAPP_INBOUND_QUEUE }),
    // JwtService untuk verifikasi token koneksi gateway inbox.
    JwtModule.registerAsync({
      imports: [ConfigModule],
      inject: [ConfigService],
      useFactory: (config: ConfigService) => {
        const secret = config.get<string>('jwt.secret');
        if (!secret) {
          throw new Error(
            'JWT_SECRET belum diisi. Salin .env.example menjadi .env lalu isi JWT_SECRET.',
          );
        }
        return { secret };
      },
    }),
  ],
  controllers: [WhatsAppWebhookController],
  providers: [
    {
      provide: WHATSAPP_PROVIDER,
      inject: [ConfigService],
      useFactory: (config: ConfigService) => createWhatsAppProvider(config),
    },
    WhatsAppQueueService,
    IncomingMessageService,
    IncomingMessageHooksService,
    WhatsAppInboundProcessor,
    InboxGateway,
  ],
  exports: [
    WHATSAPP_PROVIDER,
    IncomingMessageService,
    IncomingMessageHooksService,
    InboxGateway,
  ],
})
export class WhatsAppModule {}
