import { Injectable, Logger } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import { normalizeWhatsAppPhone } from '../whatsapp-phone';
import {
  WhatsAppSendError,
  type IWhatsAppProvider,
} from './whatsapp-provider.interface';

// Implementasi utama (resmi): Meta WhatsApp Cloud API via Graph API.
// POST https://graph.facebook.com/v21.0/{phone-number-id}/messages
// dengan Bearer token, sama seperti CloudWhatsAppProvider v1.
@Injectable()
export class CloudWhatsAppProvider implements IWhatsAppProvider {
  readonly providerName = 'cloud' as const;
  private readonly logger = new Logger(CloudWhatsAppProvider.name);

  constructor(private readonly config: ConfigService) {}

  async sendTextMessage(toPhoneNumber: string, body: string): Promise<void> {
    const to = normalizeWhatsAppPhone(toPhoneNumber);
    if (!to || !body.trim()) {
      throw new Error('Nomor tujuan dan isi pesan wajib diisi.');
    }

    const phoneNumberId = this.config.get<string>(
      'whatsapp.cloudPhoneNumberId',
    );
    const token = this.config.get<string>('whatsapp.cloudToken');

    let response: Response;
    try {
      response = await fetch(
        `https://graph.facebook.com/v21.0/${phoneNumberId}/messages`,
        {
          method: 'POST',
          headers: {
            Authorization: `Bearer ${token}`,
            'Content-Type': 'application/json',
          },
          body: JSON.stringify({
            messaging_product: 'whatsapp',
            recipient_type: 'individual',
            to,
            type: 'text',
            text: { body },
          }),
          signal: AbortSignal.timeout(30_000),
        },
      );
    } catch (error) {
      this.logger.error('Gagal menghubungi Meta Cloud API.', error as Error);
      throw new WhatsAppSendError(
        'whatsapp_unreachable',
        'Tidak bisa menghubungi Meta Cloud API.',
      );
    }

    if (!response.ok) {
      const detail = await response.text().catch(() => '');
      this.logger.warn(
        `Meta Cloud API menolak kirim pesan ke ${to}: ${response.status} ${detail}`,
      );
      throw new WhatsAppSendError(
        'whatsapp_send_failed',
        `Meta Cloud API menolak pesan (${response.status}).`,
      );
    }
  }
}
