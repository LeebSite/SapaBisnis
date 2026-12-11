import { InjectQueue } from '@nestjs/bullmq';
import { Injectable } from '@nestjs/common';
import { Queue } from 'bullmq';
import type { IncomingWhatsAppMessage } from './whatsapp.types';

// Antrean pesan WhatsApp masuk. Webhook hanya memasukkan job lalu
// menjawab 200 dengan cepat; penyimpanan ke database dikerjakan worker
// (WhatsAppInboundProcessor) supaya retry Meta/Evolution tidak menumpuk
// di request webhook.
export const WHATSAPP_INBOUND_QUEUE = 'whatsapp-inbound';

@Injectable()
export class WhatsAppQueueService {
  constructor(
    @InjectQueue(WHATSAPP_INBOUND_QUEUE)
    private readonly queue: Queue<IncomingWhatsAppMessage>,
  ) {}

  async enqueueIncoming(message: IncomingWhatsAppMessage): Promise<string> {
    const job = await this.queue.add('incoming', message, {
      attempts: 3,
      backoff: { type: 'exponential', delay: 1000 },
      removeOnComplete: 100,
      removeOnFail: 100,
    });
    return String(job.id);
  }
}
