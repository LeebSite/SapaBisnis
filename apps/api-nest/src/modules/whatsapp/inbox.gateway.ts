import { Logger } from '@nestjs/common';
import { ConfigService } from '@nestjs/config';
import { JwtService } from '@nestjs/jwt';
import {
  ConnectedSocket,
  MessageBody,
  SubscribeMessage,
  WebSocketGateway,
  WebSocketServer,
} from '@nestjs/websockets';
import type { Server, Socket } from 'socket.io';
import type {
  ConversationDetailDto,
  ConversationLabelDto,
  ConversationNoteDto,
  MessageDto,
} from '../inbox/inbox.types';
import type { IncomingMessageDto } from './whatsapp.types';

// Gateway inbox realtime, padanan SignalR InboxHub v1 (/hubs/inbox).
// Pesan masuk yang disimpan worker disiarkan sebagai event
// "MessageReceived" ke semua agent yang online, tanpa refresh.
// Tahap 2 menambah siaran perubahan inbox: "MessageSent" (balasan
// agent), "ConversationAssigned", "ConversationStatusChanged",
// "ConversationLabelAdded", dan "ConversationNoteAdded", nama event
// dan isinya sama dengan SignalR v1.
// Hanya untuk tim yang sudah login: client wajib mengirim access token
// JWT (handshake auth "token" atau query "access_token"), sama seperti
// [Authorize] di hub v1. Client bisa bergabung ke grup per percakapan
// ("conversation-{id}") lewat event JoinConversation/LeaveConversation.
@WebSocketGateway({
  namespace: '/hubs/inbox',
  cors: { origin: true },
})
export class InboxGateway {
  @WebSocketServer()
  private server!: Server;

  private readonly logger = new Logger(InboxGateway.name);

  constructor(
    private readonly jwt: JwtService,
    private readonly config: ConfigService,
  ) {}

  async handleConnection(client: Socket): Promise<void> {
    const token =
      (client.handshake.auth?.token as string | undefined) ??
      (client.handshake.query?.access_token as string | undefined);
    if (!token) {
      client.disconnect(true);
      return;
    }
    try {
      await this.jwt.verifyAsync(token, {
        issuer: this.config.get<string>('jwt.issuer'),
        audience: this.config.get<string>('jwt.audience'),
      });
    } catch {
      this.logger.warn('Koneksi inbox ditolak: token JWT tidak valid.');
      client.disconnect(true);
    }
  }

  @SubscribeMessage('JoinConversation')
  async joinConversation(
    @ConnectedSocket() client: Socket,
    @MessageBody() conversationId: string,
  ): Promise<void> {
    await client.join(`conversation-${conversationId}`);
  }

  @SubscribeMessage('LeaveConversation')
  async leaveConversation(
    @ConnectedSocket() client: Socket,
    @MessageBody() conversationId: string,
  ): Promise<void> {
    await client.leave(`conversation-${conversationId}`);
  }

  // Siaran pesan masuk baru ke semua agent online (Clients.All di v1).
  emitMessageReceived(message: IncomingMessageDto): void {
    this.server?.emit('MessageReceived', message);
  }

  // Balasan agent yang berhasil terkirim dan tersimpan (Tahap 2).
  emitMessageSent(message: MessageDto): void {
    this.server?.emit('MessageSent', message);
  }

  // Assign / lepas assign berubah, isi detail percakapan terbaru.
  emitConversationAssigned(detail: ConversationDetailDto): void {
    this.server?.emit('ConversationAssigned', detail);
  }

  // Status berubah, termasuk balasan yang membuka lagi percakapan
  // Resolved menjadi Open.
  emitConversationStatusChanged(detail: ConversationDetailDto): void {
    this.server?.emit('ConversationStatusChanged', detail);
  }

  emitConversationLabelAdded(
    conversationId: string,
    label: ConversationLabelDto,
  ): void {
    this.server?.emit('ConversationLabelAdded', { conversationId, label });
  }

  emitConversationNoteAdded(
    conversationId: string,
    note: ConversationNoteDto,
  ): void {
    this.server?.emit('ConversationNoteAdded', { conversationId, note });
  }

  // Tahap 3: kontak & pipeline. Nama event sama dengan SignalR v1;
  // payload diteruskan apa adanya dari DTO modul contacts/pipeline.
  emitContactChanged(contact: unknown): void {
    this.server?.emit('ContactChanged', contact);
  }

  emitDealCreated(deal: unknown): void {
    this.server?.emit('DealCreated', deal);
  }

  emitDealUpdated(deal: unknown): void {
    this.server?.emit('DealUpdated', deal);
  }

  emitDealMoved(deal: unknown): void {
    this.server?.emit('DealMoved', deal);
  }

  emitPipelineStageChanged(stage: unknown): void {
    this.server?.emit('PipelineStageChanged', stage);
  }

  // Tahap 4-5: katalog, order, booking, pembayaran.
  emitCatalogChanged(item: unknown): void {
    this.server?.emit('CatalogChanged', item);
    // Nama event v1, disiarkan juga agar client lama tetap menerima.
    this.server?.emit('CatalogItemChanged', item);
  }

  emitOrderCreated(order: unknown): void {
    this.server?.emit('OrderCreated', order);
    this.server?.emit('OrderChanged', order);
  }

  emitOrderUpdated(order: unknown): void {
    this.server?.emit('OrderUpdated', order);
    this.server?.emit('OrderChanged', order);
  }

  emitBookingCreated(booking: unknown): void {
    this.server?.emit('BookingCreated', booking);
    this.server?.emit('BookingChanged', booking);
  }

  emitBookingUpdated(booking: unknown): void {
    this.server?.emit('BookingUpdated', booking);
    this.server?.emit('BookingChanged', booking);
  }

  emitPaymentChanged(payment: unknown): void {
    this.server?.emit('PaymentChanged', payment);
  }

  emitPaymentCreated(payment: unknown): void {
    this.server?.emit('PaymentCreated', payment);
    this.server?.emit('PaymentChanged', payment);
  }

  emitPaymentUpdated(payment: unknown): void {
    this.server?.emit('PaymentUpdated', payment);
    this.server?.emit('PaymentChanged', payment);
  }

  // Tahap 6: template, FAQ, broadcast, dan handoff AI.
  emitTemplateChanged(template: unknown): void {
    this.server?.emit('TemplateChanged', template);
  }

  emitFaqChanged(faq: unknown): void {
    this.server?.emit('FaqChanged', faq);
  }

  emitBroadcastChanged(broadcast: unknown): void {
    this.server?.emit('BroadcastChanged', broadcast);
  }

  emitAiHandoff(detail: ConversationDetailDto): void {
    this.server?.emit('AiHandoff', detail);
    this.server?.emit('ConversationStatusChanged', detail);
  }
}
