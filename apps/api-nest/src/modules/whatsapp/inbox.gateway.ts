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
import type { IncomingMessageDto } from './whatsapp.types';

// Gateway inbox realtime, padanan SignalR InboxHub v1 (/hubs/inbox).
// Pesan masuk yang disimpan worker disiarkan sebagai event
// "MessageReceived" ke semua agent yang online, tanpa refresh.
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
}
