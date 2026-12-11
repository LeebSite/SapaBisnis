import { ConfigService } from '@nestjs/config';
import { CloudWhatsAppProvider } from './cloud-whatsapp.provider';
import { EvolutionWhatsAppProvider } from './evolution-whatsapp.provider';
import type { IWhatsAppProvider } from './whatsapp-provider.interface';

// Pemilihan implementasi IWhatsAppProvider dari WHATSAPP_PROVIDER.
// Provider yang tidak dikenal atau konfigurasinya belum diisi akan gagal
// cepat (fail fast) dengan pesan yang jelas saat modul dibuat,
// meniru WhatsAppServiceExtensions v1.
export function createWhatsAppProvider(
  config: ConfigService,
): IWhatsAppProvider {
  const raw = config.get<string>('whatsapp.provider') ?? 'cloud';
  const provider = raw.trim().toLowerCase();

  switch (provider) {
    case 'cloud': {
      const token = config.get<string>('whatsapp.cloudToken');
      if (!token || token.trim() === '' || token === 'CHANGE_ME') {
        throw new Error(
          'WHATSAPP_CLOUD_TOKEN belum diisi. Isi di .env (lihat .env.example).',
        );
      }
      const phoneNumberId = config.get<string>(
        'whatsapp.cloudPhoneNumberId',
      );
      if (!phoneNumberId || phoneNumberId.trim() === '') {
        throw new Error(
          'WHATSAPP_CLOUD_PHONE_NUMBER_ID belum diisi. Isi di .env (lihat .env.example).',
        );
      }
      return new CloudWhatsAppProvider(config);
    }
    case 'evolution': {
      const apiKey = config.get<string>('whatsapp.evolutionApiKey');
      if (!apiKey || apiKey.trim() === '' || apiKey === 'CHANGE_ME') {
        throw new Error(
          'EVOLUTION_API_KEY belum diisi. Isi di .env (lihat .env.example).',
        );
      }
      return new EvolutionWhatsAppProvider(config);
    }
    default:
      throw new Error(
        `WHATSAPP_PROVIDER '${raw}' tidak dikenal. Isi "cloud" atau "evolution" di konfigurasi.`,
      );
  }
}
