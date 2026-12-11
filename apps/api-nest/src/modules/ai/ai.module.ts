import { InjectQueue } from '@nestjs/bullmq';
import { BullModule } from '@nestjs/bullmq';
import { Injectable, Module, type OnModuleInit } from '@nestjs/common';
import { Queue } from 'bullmq';
import { FaqsModule } from '../faqs/faqs.module';
import { InboxModule } from '../inbox/inbox.module';
import { IncomingMessageHooksService } from '../whatsapp/incoming-message-hooks.service';
import { WhatsAppModule } from '../whatsapp/whatsapp.module';
import { AI_REPLY_QUEUE, type AiReplyJob } from './ai-queue';
import { AiAgentService } from './ai-agent.service';
import { AiController } from './ai.controller';
import { AiReplyProcessor } from './ai-reply.processor';
import { OpenAiService } from './openai-ai.service';
import { RuleBasedAiService } from './rule-based-ai.service';

// Mendaftarkan antrean balasan AI sebagai hook pesan masuk: pesan
// baru (bukan duplikat webhook) diantrekan dengan jobId = messageId.
@Injectable()
class AiIncomingHook implements OnModuleInit {
  constructor(
    private readonly hooks: IncomingMessageHooksService,
    @InjectQueue(AI_REPLY_QUEUE)
    private readonly queue: Queue<AiReplyJob>,
  ) {}

  onModuleInit(): void {
    this.hooks.register(async (message) => {
      if (!message.aiEnabled) return;
      await this.queue.add(
        'reply',
        {
          conversationId: message.conversationId,
          messageId: message.messageId,
          phoneNumber: message.phoneNumber,
          body: message.body,
        },
        {
          jobId: message.messageId,
          attempts: 2,
          backoff: { type: 'exponential', delay: 3_000 },
          removeOnComplete: true,
        },
      );
    });
  }
}

// Modul AI agent Tahap 6 v2.
@Module({
  imports: [
    BullModule.registerQueue({ name: AI_REPLY_QUEUE }),
    WhatsAppModule,
    FaqsModule,
    InboxModule,
  ],
  controllers: [AiController],
  providers: [
    RuleBasedAiService,
    OpenAiService,
    AiAgentService,
    AiReplyProcessor,
    AiIncomingHook,
  ],
  exports: [AiAgentService],
})
export class AiModule {}
