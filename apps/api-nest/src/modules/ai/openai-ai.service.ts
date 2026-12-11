import { Injectable, Logger } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import { PrismaService } from '../../common/prisma/prisma.service';
import { FaqsService } from '../faqs/faqs.service';
import { HANDOFF_MESSAGE, type AiComposeResult } from './ai.types';

// AI agent provider "openai" (opsional), padanan Semantic Kernel v1:
// model hanya boleh menjawab dari konteks toko (FAQ aktif + katalog
// tersedia) yang disisipkan ke prompt, dan wajib menjawab
// "HANDOFF: <alasan>" bila di luar cakupan. Dipanggil lewat HTTP
// chat completions yang kompatibel OpenAI, tanpa SDK tambahan.
// AI_API_KEY kosong/CHANGE_ME = gagal cepat (dicek AiAgentService).
@Injectable()
export class OpenAiService {
  private readonly logger = new Logger(OpenAiService.name);

  constructor(
    private readonly prisma: PrismaService,
    private readonly faqs: FaqsService,
    private readonly config: ConfigService,
  ) {}

  async compose(message: string): Promise<AiComposeResult> {
    const apiKey = this.config.get<string>('ai.apiKey') ?? '';
    const model = this.config.get<string>('ai.model') ?? 'gpt-4o-mini';
    const baseUrl = (
      this.config.get<string>('ai.baseUrl') ?? 'https://api.openai.com/v1'
    ).replace(/\/$/, '');

    const [faqList, catalog] = await Promise.all([
      this.faqs.list({ page: 1, pageSize: 50, activeOnly: true }),
      this.prisma.catalogItem.findMany({
        where: { isAvailable: true },
        orderBy: { name: 'asc' },
        take: 20,
      }),
    ]);
    const context = [
      'FAQ toko:',
      ...faqList.items.map((faq) => `- ${faq.question} => ${faq.answer}`),
      'Katalog tersedia:',
      ...catalog.map(
        (item) => `- ${item.name}: Rp${Number(item.price).toLocaleString('id-ID')}`,
      ),
    ].join('\n');

    let response: Response;
    try {
      response = await fetch(`${baseUrl}/chat/completions`, {
        method: 'POST',
        headers: {
          'content-type': 'application/json',
          authorization: `Bearer ${apiKey}`,
        },
        body: JSON.stringify({
          model,
          messages: [
            {
              role: 'system',
              content:
                'Kamu AI agent toko di WhatsApp. Jawab singkat dan sopan dalam Bahasa Indonesia HANYA dari konteks toko berikut. Jangan mengarang harga, stok, atau jadwal. Bila pertanyaan di luar konteks, pelanggan meminta manusia, atau kamu ragu, jawab persis format: HANDOFF: <alasan singkat>. Kamu tidak membuat order atau booking.\n\n' +
                context,
            },
            { role: 'user', content: message },
          ],
          temperature: 0.2,
        }),
      });
    } catch (error) {
      this.logger.warn(
        `AI OpenAI tidak terjangkau: ${error instanceof Error ? error.message : error}`,
      );
      return {
        action: 'handoff',
        body: HANDOFF_MESSAGE,
        reason: 'Provider AI tidak terjangkau.',
      };
    }
    if (!response.ok) {
      this.logger.warn(`AI OpenAI menolak: HTTP ${response.status}.`);
      return {
        action: 'handoff',
        body: HANDOFF_MESSAGE,
        reason: `Provider AI menolak (HTTP ${response.status}).`,
      };
    }
    const data = (await response.json()) as {
      choices?: Array<{ message?: { content?: string } }>;
    };
    const content = data.choices?.[0]?.message?.content?.trim() ?? '';
    if (!content || content.toUpperCase().startsWith('HANDOFF')) {
      return {
        action: 'handoff',
        body: HANDOFF_MESSAGE,
        reason:
          content.replace(/^HANDOFF:?\s*/i, '').trim() ||
          'AI menyerahkan ke manusia.',
      };
    }
    return { action: 'reply', body: content };
  }
}
