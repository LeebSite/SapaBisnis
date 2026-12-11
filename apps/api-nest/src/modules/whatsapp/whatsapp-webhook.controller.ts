import {
  BadRequestException,
  Body,
  Controller,
  ForbiddenException,
  Get,
  Header,
  HttpCode,
  Logger,
  Post,
  Query,
  Req,
} from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import { SkipThrottle } from '@nestjs/throttler';
import type { Request } from 'express';
import {
  parseCloudWebhook,
  parseEvolutionWebhook,
  verifyCloudSignature,
} from './webhook-payload';
import { WhatsAppQueueService } from './whatsapp-queue';

// Webhook penerima pesan WhatsApp masuk, tanpa autentikasi JWT karena
// Meta/Evolution memanggilnya tanpa token pengguna. Keamanan: verifikasi
// token (GET), signature X-Hub-Signature-256 untuk Cloud (403 bila salah
// dan App Secret terisi; warning + tetap terima bila App Secret belum
// terisi, development saja). Pesan masuk diantrekan ke BullMQ
// whatsapp-inbound lalu webhook menjawab 200 dengan cepat; Meta mengirim
// ulang bila responsnya bukan 2xx dan dedupe di worker mencegah ganda.
@SkipThrottle()
@Controller('webhooks/whatsapp')
export class WhatsAppWebhookController {
  private readonly logger = new Logger(WhatsAppWebhookController.name);

  constructor(
    private readonly config: ConfigService,
    private readonly queue: WhatsAppQueueService,
  ) {}

  // Verifikasi webhook Meta: GET hub.mode=subscribe, hub.verify_token,
  // hub.challenge. Token harus sama dengan WHATSAPP_CLOUD_VERIFY_TOKEN.
  @Get()
  @Header('Content-Type', 'text/plain')
  verify(
    @Query('hub.mode') mode?: string,
    @Query('hub.verify_token') verifyToken?: string,
    @Query('hub.challenge') challenge?: string,
  ): string {
    const expected = this.config.get<string>('whatsapp.verifyToken');
    if (
      mode === 'subscribe' &&
      expected &&
      verifyToken === expected &&
      challenge
    ) {
      return challenge;
    }
    throw new ForbiddenException('Token verifikasi webhook tidak cocok.');
  }

  // Pesan masuk Meta Cloud API. POST ke path dasar juga diterima karena
  // Meta memakai Callback URL yang sama untuk GET verifikasi dan POST.
  @Post()
  @HttpCode(200)
  async cloudWebhookRoot(
    @Req() request: Request & { rawBody?: Buffer },
  ): Promise<{ received: number }> {
    return this.handleCloud(request);
  }

  @Post('cloud')
  @HttpCode(200)
  async cloudWebhook(
    @Req() request: Request & { rawBody?: Buffer },
  ): Promise<{ received: number }> {
    return this.handleCloud(request);
  }

  // Pesan masuk Evolution API (event messages.upsert). Pesan dari nomor
  // sendiri (fromMe) diabaikan, itu pesan keluar.
  @Post('evolution')
  @HttpCode(200)
  async evolutionWebhook(
    @Body() payload: unknown,
  ): Promise<{ received: number; ignored?: boolean }> {
    const message = parseEvolutionWebhook(payload);
    if (!message) {
      return { received: 0, ignored: true };
    }
    await this.queue.enqueueIncoming(message);
    return { received: 1 };
  }

  private async handleCloud(
    request: Request & { rawBody?: Buffer },
  ): Promise<{ received: number }> {
    // Signature dihitung dari byte body apa adanya, bukan JSON hasil parse.
    const rawBody = request.rawBody ?? Buffer.from(JSON.stringify(request.body ?? {}));
    const appSecret = this.config.get<string>('whatsapp.cloudAppSecret');
    if (!appSecret) {
      this.logger.warn(
        'WHATSAPP_CLOUD_APP_SECRET belum dikonfigurasi, signature webhook Cloud tidak diverifikasi.',
      );
    } else if (
      !verifyCloudSignature(
        rawBody,
        request.headers['x-hub-signature-256'] as string | undefined,
        appSecret,
      )
    ) {
      throw new ForbiddenException('Signature webhook tidak valid.');
    }

    let payload: unknown;
    try {
      payload = JSON.parse(rawBody.toString('utf8'));
    } catch {
      throw new BadRequestException('Payload JSON tidak valid.');
    }

    const messages = parseCloudWebhook(payload);
    for (const message of messages) {
      await this.queue.enqueueIncoming(message);
    }
    return { received: messages.length };
  }
}
