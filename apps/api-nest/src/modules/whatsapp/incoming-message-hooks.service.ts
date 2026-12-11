import { Injectable, Logger } from '@nestjs/common';
import type { IncomingMessageDto } from './whatsapp.types';

// Registry hook pesan masuk: modul lain (AI agent Tahap 6) mendaftarkan
// handler tanpa membuat modul WhatsApp bergantung padanya (arah
// dependensi tetap AI -> WhatsApp). Handler hanya dipanggil untuk
// pesan baru (isNew), duplikat webhook tidak memicu handler lagi.
export type IncomingMessageHook = (
  message: IncomingMessageDto,
) => Promise<void>;

@Injectable()
export class IncomingMessageHooksService {
  private readonly logger = new Logger(IncomingMessageHooksService.name);
  private readonly hooks: IncomingMessageHook[] = [];

  register(hook: IncomingMessageHook): void {
    this.hooks.push(hook);
  }

  async run(message: IncomingMessageDto): Promise<void> {
    if (!message.isNew) return;
    for (const hook of this.hooks) {
      try {
        await hook(message);
      } catch (error) {
        // Hook gagal tidak boleh menggagalkan penyimpanan pesan masuk.
        this.logger.warn(
          `Hook pesan masuk gagal: ${error instanceof Error ? error.message : error}`,
        );
      }
    }
  }
}
