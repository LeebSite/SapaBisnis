import { Injectable } from '@nestjs/common';
import {
  ConversationStatus,
  MessageDirection,
  MessageSender,
} from '@prisma/client';
import { PrismaService } from '../../common/prisma/prisma.service';
import { normalizeWhatsAppPhone } from './whatsapp-phone';
import type {
  IncomingMessageDto,
  IncomingWhatsAppMessage,
} from './whatsapp.types';

// Menyimpan satu pesan WhatsApp masuk: cari/buat Contact + Conversation,
// simpan Message, dan tolak duplikat berdasarkan ID pesan dari provider
// (idempotent, Meta/Evolution mengirim ulang webhook bila respons bukan 200).
// Meniru ProcessIncomingWhatsAppMessageCommand v1; di v2 dipanggil worker
// antrean whatsapp-inbound, bukan langsung dari webhook.
@Injectable()
export class IncomingMessageService {
  constructor(private readonly prisma: PrismaService) {}

  async process(
    input: IncomingWhatsAppMessage,
  ): Promise<IncomingMessageDto> {
    const phone = normalizeWhatsAppPhone(input.fromPhoneNumber);
    if (!phone) {
      throw new Error('Nomor pengirim tidak valid.');
    }
    if (!input.body.trim()) {
      throw new Error('Isi pesan kosong.');
    }
    const sentAt = new Date(input.sentAt);

    // Dedupe: webhook yang dikirim ulang tidak boleh menyimpan pesan ganda.
    if (input.externalMessageId) {
      const existing = await this.findByExternalId(
        input.provider,
        input.externalMessageId,
      );
      if (existing) {
        return existing;
      }
    }

    const now = new Date();
    const senderName = input.senderName?.trim() || null;

    let contact = await this.prisma.contact.findUnique({
      where: { phoneNumber: phone },
    });
    if (!contact) {
      try {
        contact = await this.prisma.contact.create({
          data: {
            phoneNumber: phone,
            name: senderName,
            source: input.provider,
            lastSeenAt: now,
          },
        });
      } catch (error) {
        // Balapan dua webhook pertama bersamaan: kontak sudah dibuat
        // proses lain, ambil barisnya.
        if (!isUniqueViolation(error)) throw error;
        contact = await this.prisma.contact.findUniqueOrThrow({
          where: { phoneNumber: phone },
        });
      }
    } else {
      contact = await this.prisma.contact.update({
        where: { id: contact.id },
        data: {
          lastSeenAt: now,
          // Nama hanya diisi bila kontak belum punya nama (seperti v1).
          ...(contact.name ? {} : senderName ? { name: senderName } : {}),
        },
      });
    }

    // Percakapan aktif terakhir kontak ini; yang sudah Resolved tidak
    // dipakai lagi, pesan baru membuka percakapan baru (seperti v1).
    let conversation = await this.prisma.conversation.findFirst({
      where: {
        contactId: contact.id,
        status: { not: ConversationStatus.Resolved },
      },
      orderBy: [{ lastMessageAt: 'desc' }, { createdAt: 'desc' }],
    });
    if (!conversation) {
      conversation = await this.prisma.conversation.create({
        data: { contactId: contact.id, status: ConversationStatus.Open },
      });
    }

    let message;
    try {
      message = await this.prisma.message.create({
        data: {
          conversationId: conversation.id,
          direction: MessageDirection.In,
          sender: MessageSender.Customer,
          type: input.messageType,
          body: input.body,
          provider: input.provider,
          externalId: input.externalMessageId,
          sentAt,
        },
      });
    } catch (error) {
      // Unique (provider, external_id): duplikat yang lolos cek awal
      // karena balapan antar-worker. Kembalikan pesan yang sudah ada.
      if (isUniqueViolation(error) && input.externalMessageId) {
        const existing = await this.findByExternalId(
          input.provider,
          input.externalMessageId,
        );
        if (existing) return existing;
      }
      throw error;
    }

    await this.prisma.conversation.update({
      where: { id: conversation.id },
      data: { lastMessageAt: sentAt },
    });

    return {
      conversationId: conversation.id,
      messageId: message.id,
      phoneNumber: phone,
      contactName: contact.name,
      body: message.body,
      messageType: message.type,
      sentAt: message.sentAt.toISOString(),
      aiEnabled: conversation.aiEnabled,
      isNew: true,
    };
  }

  private async findByExternalId(
    provider: string,
    externalId: string,
  ): Promise<IncomingMessageDto | null> {
    const existing = await this.prisma.message.findFirst({
      where: { provider, externalId },
      include: { conversation: { include: { contact: true } } },
    });
    if (!existing) return null;
    return {
      conversationId: existing.conversationId,
      messageId: existing.id,
      phoneNumber: existing.conversation.contact.phoneNumber,
      contactName: existing.conversation.contact.name,
      body: existing.body,
      messageType: existing.type,
      sentAt: existing.sentAt.toISOString(),
      aiEnabled: existing.conversation.aiEnabled,
      isNew: false,
    };
  }
}

function isUniqueViolation(error: unknown): boolean {
  return (
    typeof error === 'object' &&
    error !== null &&
    'code' in error &&
    (error as { code?: unknown }).code === 'P2002'
  );
}
