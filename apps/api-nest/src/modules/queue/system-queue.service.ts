import { InjectQueue } from '@nestjs/bullmq';
import { Injectable } from '@nestjs/common';
import { Queue } from 'bullmq';
import { SYSTEM_QUEUE, type SystemPingJob } from './queue.constants';

// Pintu masuk antrean sistem. Job fitur tahap berikutnya punya
// service antreannya sendiri mengikuti pola ini.
@Injectable()
export class SystemQueueService {
  constructor(
    @InjectQueue(SYSTEM_QUEUE) private readonly queue: Queue<SystemPingJob>,
  ) {}

  async enqueuePing(): Promise<string> {
    const job = await this.queue.add(
      'ping',
      { requestedAt: new Date().toISOString() },
      {
        attempts: 3,
        backoff: { type: 'exponential', delay: 1000 },
        removeOnComplete: 100,
        removeOnFail: 100,
      },
    );
    return String(job.id);
  }
}
