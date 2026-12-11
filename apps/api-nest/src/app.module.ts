import { Module } from '@nestjs/common';
import { ConfigModule } from '@nestjs/config';
import { APP_GUARD } from '@nestjs/core';
import { ThrottlerGuard, ThrottlerModule } from '@nestjs/throttler';
import configuration from './common/config/configuration';
import { PrismaModule } from './common/prisma/prisma.module';
import { AiModule } from './modules/ai/ai.module';
import { AuthModule } from './modules/auth/auth.module';
import { BookingsModule } from './modules/bookings/bookings.module';
import { BroadcastsModule } from './modules/broadcasts/broadcasts.module';
import { CatalogModule } from './modules/catalog/catalog.module';
import { HealthModule } from './modules/health/health.module';
import { ContactsModule } from './modules/contacts/contacts.module';
import { DashboardModule } from './modules/dashboard/dashboard.module';
import { FaqsModule } from './modules/faqs/faqs.module';
import { TemplatesModule } from './modules/templates/templates.module';
import { InboxModule } from './modules/inbox/inbox.module';
import { OrdersModule } from './modules/orders/orders.module';
import { PaymentsModule } from './modules/payments/payments.module';
import { PipelineModule } from './modules/pipeline/pipeline.module';
import { QueueModule } from './modules/queue/queue.module';
import { WhatsAppModule } from './modules/whatsapp/whatsapp.module';

@Module({
  imports: [
    ConfigModule.forRoot({
      isGlobal: true,
      load: [configuration],
    }),
    // Rate limit umum; endpoint auth mengetatkannya lewat @Throttle.
    ThrottlerModule.forRoot([{ ttl: 60_000, limit: 120 }]),
    PrismaModule,
    QueueModule,
    AuthModule,
    HealthModule,
    WhatsAppModule,
    InboxModule,
    ContactsModule,
    PipelineModule,
    CatalogModule,
    OrdersModule,
    BookingsModule,
    PaymentsModule,
    TemplatesModule,
    FaqsModule,
    BroadcastsModule,
    AiModule,
    DashboardModule,
  ],
  providers: [{ provide: APP_GUARD, useClass: ThrottlerGuard }],
})
export class AppModule {}
