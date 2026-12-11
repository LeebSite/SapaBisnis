import { Processor, WorkerHost } from '@nestjs/bullmq';
import { Job } from 'bullmq';
import { AI_REPLY_QUEUE, type AiReplyJob } from './ai-queue';
import { AiAgentService } from './ai-agent.service';

// Worker antrean ai-reply: menyusun dan mengirim balasan AI di latar
// belakang supaya webhook WhatsApp tetap cepat, sama seperti job
// latar AI di v1.
@Processor(AI_REPLY_QUEUE, { concurrency: 5 })
export class AiReplyProcessor extends WorkerHost {
  constructor(private readonly ai: AiAgentService) {
    super();
  }

  async process(
    job: Job<AiReplyJob>,
  ): Promise<{ replied: boolean; handoff: boolean }> {
    return this.ai.handleIncoming(job.data);
  }
}
