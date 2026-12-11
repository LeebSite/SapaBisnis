import { Processor, WorkerHost } from '@nestjs/bullmq';
import { Logger } from '@nestjs/common';
import { Job } from 'bullmq';
import { InboxGateway } from './inbox.gateway';
import { IncomingMessageHooksService } from './incoming-message-hooks.service';
import { IncomingMessageService } from './incoming-message.service';
import { WHATSAPP_INBOUND_QUEUE } from './whatsapp-queue';
import type {
  IncomingMessageDto,
  IncomingWhatsAppMessage,
} from './whatsapp.types';

// Worker antrean whatsapp-inbound: simpan pesan masuk lalu siarkan
// MessageReceived ke inbox. Di v1 langkah ini sinkron di webhook;
// di v2 webhook menjawab cepat dan worker yang mengerjakan.
@Processor(WHATSAPP_INBOUND_QUEUE)
export class WhatsAppInboundProcessor extends WorkerHost {
  private readonly logger = new Logger(WhatsAppInboundProcessor.name);

  constructor(
    private readonly incoming: IncomingMessageService,
    private readonly inbox: InboxGateway,
    private readonly hooks: IncomingMessageHooksService,
  ) {
    super();
  }

  async process(
    job: Job<IncomingWhatsAppMessage>,
  ): Promise<IncomingMessageDto> {
    const result = await this.incoming.process(job.data);
    this.inbox.emitMessageReceived(result);
    // Hook Tahap 6 (AI agent) hanya untuk pesan baru, bukan duplikat.
    await this.hooks.run(result);
    if (!result.isNew) {
      this.logger.log(
        `Pesan ${job.data.provider} ${job.data.externalMessageId ?? '-'} duplikat, tidak disimpan ulang.`,
      );
    }
    return result;
  }
}
