import { BullModule } from '@nestjs/bullmq';
import { Module } from '@nestjs/common';
import { ConfigModule, ConfigService } from '@nestjs/config';
import { SYSTEM_QUEUE } from './queue.constants';
import { SystemQueueService } from './system-queue.service';
import { SystemProcessor } from './system.processor';

// Infrastruktur antrean BullMQ di atas Redis, pengganti Hangfire
// di v1. Koneksi dibaca dari REDIS_URL.
@Module({
  imports: [
    BullModule.forRootAsync({
      imports: [ConfigModule],
      inject: [ConfigService],
      useFactory: (config: ConfigService) => {
        const url = new URL(
          config.get<string>('redisUrl') ?? 'redis://localhost:6379',
        );
        return {
          connection: {
            host: url.hostname,
            port: parseInt(url.port || '6379', 10),
            username: url.username || undefined,
            password: url.password || undefined,
          },
        };
      },
    }),
    BullModule.registerQueue({ name: SYSTEM_QUEUE }),
  ],
  providers: [SystemQueueService, SystemProcessor],
  exports: [SystemQueueService],
})
export class QueueModule {}
