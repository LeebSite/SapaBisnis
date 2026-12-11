import { Injectable, Logger } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import { normalizeWhatsAppPhone } from '../whatsapp-phone';
import {
  WhatsAppSendError,
  type IWhatsAppProvider,
} from './whatsapp-provider.interface';

// Implementasi kedua: Evolution API / WAHA (scan QR, tidak resmi).
// Dipakai untuk demo dan UMKM kecil sebelum verifikasi bisnis Meta selesai.
// Peringatan risiko pembatasan nomor ada di docs/PANDUAN_WHATSAPP_V2.md.
// POST {EVOLUTION_URL}/message/sendText/{instance} dengan header apikey,
// sama seperti EvolutionWhatsAppProvider v1.
@Injectable()
export class EvolutionWhatsAppProvider implements IWhatsAppProvider {
  readonly providerName = 'evolution' as const;
  private readonly logger = new Logger(EvolutionWhatsAppProvider.name);

  constructor(private readonly config: ConfigService) {}

  async sendTextMessage(toPhoneNumber: string, body: string): Promise<void> {
    const to = normalizeWhatsAppPhone(toPhoneNumber);
    if (!to || !body.trim()) {
      throw new Error('Nomor tujuan dan isi pesan wajib diisi.');
    }

    const baseUrl = (
      this.config.get<string>('whatsapp.evolutionUrl') ??
      'http://localhost:8082'
    ).replace(/\/$/, '');
    const instance =
      this.config.get<string>('whatsapp.evolutionInstance') ?? 'default';
    const apiKey = this.config.get<string>('whatsapp.evolutionApiKey');

    let response: Response;
    try {
      response = await fetch(`${baseUrl}/message/sendText/${instance}`, {
        method: 'POST',
        headers: {
          apikey: apiKey ?? '',
          'Content-Type': 'application/json',
        },
        body: JSON.stringify({ number: to, text: body }),
        signal: AbortSignal.timeout(30_000),
      });
    } catch (error) {
      this.logger.error('Gagal menghubungi Evolution API.', error as Error);
      throw new WhatsAppSendError(
        'whatsapp_unreachable',
        'Tidak bisa menghubungi Evolution API.',
      );
    }

    if (!response.ok) {
      const detail = await response.text().catch(() => '');
      this.logger.warn(
        `Evolution API menolak kirim pesan ke ${to}: ${response.status} ${detail}`,
      );
      throw new WhatsAppSendError(
        'whatsapp_send_failed',
        `Evolution API menolak pesan (${response.status}).`,
      );
    }
  }
}
