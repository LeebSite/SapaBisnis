import { Processor, WorkerHost } from '@nestjs/bullmq';
import { Inject, Logger } from '@nestjs/common';
import {
  BroadcastRecipientStatus,
  BroadcastStatus,
} from '@prisma/client';
import { Job } from 'bullmq';
import { PrismaService } from '../../common/prisma/prisma.service';
import { InboxGateway } from '../whatsapp/inbox.gateway';
import {
  WHATSAPP_PROVIDER,
  type IWhatsAppProvider,
} from '../whatsapp/providers/whatsapp-provider.interface';
import {
  BROADCAST_QUEUE,
  type BroadcastSendJob,
} from './broadcast-queue';

// Worker antrean broadcast: kirim satu penerima per job lewat provider
// WhatsApp aktif. Berhasil -> Sent; gagal di percobaan terakhir ->
// Failed + pesan error; gagal sementara dilempar ulang agar BullMQ
// retry dengan backoff. Penerima yang sudah Sent dilewati (idempotent).
// Bila tidak ada lagi penerima Queued, broadcast menjadi Completed.
@Processor(BROADCAST_QUEUE, { concurrency: 1 })
export class BroadcastProcessor extends WorkerHost {
  private readonly logger = new Logger(BroadcastProcessor.name);

  constructor(
    private readonly prisma: PrismaService,
    @Inject(WHATSAPP_PROVIDER)
    private readonly provider: IWhatsAppProvider,
    private readonly gateway: InboxGateway,
  ) {
    super();
  }

  async process(job: Job<BroadcastSendJob>): Promise<void> {
    const { broadcastId, recipientId } = job.data;
    const recipient = await this.prisma.broadcastRecipient.findUnique({
      where: { id: recipientId },
      include: { contact: { select: { phoneNumber: true } } },
    });
    if (!recipient) return;
    if (recipient.status === BroadcastRecipientStatus.Sent) return;

    try {
      await this.provider.sendTextMessage(
        recipient.contact.phoneNumber,
        recipient.renderedBody,
      );
    } catch (error) {
      const attempts = job.opts.attempts ?? 1;
      const isLastAttempt = job.attemptsMade + 1 >= attempts;
      if (!isLastAttempt) throw error;
      await this.prisma.broadcastRecipient.update({
        where: { id: recipientId },
        data: {
          status: BroadcastRecipientStatus.Failed,
          errorMessage:
            error instanceof Error ? error.message : 'Gagal mengirim.',
        },
      });
      this.logger.warn(
        `Broadcast ${broadcastId} gagal ke ${recipient.contact.phoneNumber}.`,
      );
      await this.refreshBroadcast(broadcastId);
      return;
    }

    await this.prisma.broadcastRecipient.update({
      where: { id: recipientId },
      data: {
        status: BroadcastRecipientStatus.Sent,
        sentAt: new Date(),
        errorMessage: null,
      },
    });
    await this.refreshBroadcast(broadcastId);
  }

  private async refreshBroadcast(broadcastId: string): Promise<void> {
    const [sentCount, failedCount, queuedCount] = await Promise.all([
      this.prisma.broadcastRecipient.count({
        where: { broadcastId, status: BroadcastRecipientStatus.Sent },
      }),
      this.prisma.broadcastRecipient.count({
        where: { broadcastId, status: BroadcastRecipientStatus.Failed },
      }),
      this.prisma.broadcastRecipient.count({
        where: { broadcastId, status: BroadcastRecipientStatus.Queued },
      }),
    ]);
    const row = await this.prisma.broadcast.update({
      where: { id: broadcastId },
      data: {
        sentCount,
        failedCount,
        ...(queuedCount === 0
          ? { status: BroadcastStatus.Completed }
          : {}),
      },
    });
    this.gateway.emitBroadcastChanged({
      id: row.id,
      status: row.status,
      sentCount: row.sentCount,
      failedCount: row.failedCount,
      totalRecipients: row.totalRecipients,
    });
  }
}
