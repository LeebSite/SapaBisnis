import { Processor, WorkerHost } from '@nestjs/bullmq';
import { Logger } from '@nestjs/common';
import { Job } from 'bullmq';
import { SYSTEM_QUEUE, type SystemPingJob } from './queue.constants';

// Worker queue sistem. Job 'ping' membuktikan rantai producer ->
// Redis -> worker hidup; processor fitur menyusul per tahap.
@Processor(SYSTEM_QUEUE)
export class SystemProcessor extends WorkerHost {
  private readonly logger = new Logger(SystemProcessor.name);

  async process(
    job: Job<SystemPingJob>,
  ): Promise<{ ok: true; requestedAt: string }> {
    this.logger.log(`Job ${job.name} diterima (diminta ${job.data.requestedAt})`);
    return { ok: true, requestedAt: job.data.requestedAt };
  }
}
