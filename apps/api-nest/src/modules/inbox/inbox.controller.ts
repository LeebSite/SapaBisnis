import {
  Body,
  Controller,
  Get,
  HttpCode,
  Param,
  ParseUUIDPipe,
  Post,
  Query,
  UseGuards,
} from '@nestjs/common';
import type { AuthenticatedUser } from '../auth/auth.types';
import { CurrentUser } from '../auth/decorators/current-user.decorator';
import { Permissions } from '../auth/decorators/permissions.decorator';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { PermissionsGuard } from '../auth/guards/permissions.guard';
import { InboxGateway } from '../whatsapp/inbox.gateway';
import {
  AddLabelDto,
  AddNoteDto,
  AssignDto,
  ChangeStatusDto,
  ListConversationsQueryDto,
  ReplyDto,
} from './dto/inbox.dto';
import { InboxService } from './inbox.service';
import type {
  ConversationDetailDto,
  ConversationLabelDto,
  ConversationListDto,
  ConversationNoteDto,
  MessageDto,
  PagedResult,
} from './inbox.types';

// Inbox Tim Tahap 2 v2: daftar dan detail percakapan, balas pesan,
// assign agent, ubah status, label, dan catatan internal. Endpoint,
// permission, dan event WebSocket sama persis dengan InboxController v1
// (saklar AI dan handoff menyusul Tahap 6). Semua endpoint butuh JWT +
// permission inbox.* (role User/Agent mendapat keempatnya dari seed).
// Setiap perubahan disiarkan lewat gateway /hubs/inbox supaya semua
// agent yang online melihatnya tanpa refresh.
@Controller('inbox')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class InboxController {
  constructor(
    private readonly inbox: InboxService,
    private readonly gateway: InboxGateway,
  ) {}

  // Daftar percakapan, terbaru dulu.
  // Filter opsional: ?status=Open|Pending|Resolved&search=...&page=1&pageSize=10
  @Get()
  @Permissions('inbox.read')
  list(
    @Query() query: ListConversationsQueryDto,
  ): Promise<PagedResult<ConversationListDto>> {
    return this.inbox.list(query);
  }

  // Detail percakapan + riwayat pesan, label, dan catatan internal.
  // Membaca menandai pesan masuk belum dibaca sebagai sudah dibaca.
  @Get(':id')
  @Permissions('inbox.read')
  getById(
    @Param('id', ParseUUIDPipe) id: string,
  ): Promise<ConversationDetailDto> {
    return this.inbox.getDetail(id);
  }

  // Balas pesan dari inbox. Pesan dikirim lewat provider WhatsApp aktif,
  // lalu disimpan sebagai pesan keluar. Bila provider gagal, balasan
  // tidak disimpan dan error provider (502) dikembalikan.
  @Post(':id/reply')
  @HttpCode(200)
  @Permissions('inbox.reply')
  async reply(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: ReplyDto,
    @CurrentUser() user: AuthenticatedUser,
  ): Promise<MessageDto> {
    const result = await this.inbox.reply(id, dto.body, user.id);
    this.gateway.emitMessageSent(result.message);
    if (result.wasReopened) {
      const detail = await this.inbox.getDetail(id);
      this.gateway.emitConversationStatusChanged(detail);
    }
    return result.message;
  }

  // Assign percakapan ke agent. agentId null = lepas assign.
  @Post(':id/assign')
  @HttpCode(200)
  @Permissions('inbox.assign')
  async assign(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: AssignDto,
  ): Promise<ConversationDetailDto> {
    const detail = await this.inbox.assign(id, dto.agentId ?? null);
    this.gateway.emitConversationAssigned(detail);
    return detail;
  }

  // Ubah status percakapan: "Open", "Pending", atau "Resolved".
  @Post(':id/status')
  @HttpCode(200)
  @Permissions('inbox.manage')
  async changeStatus(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: ChangeStatusDto,
  ): Promise<ConversationDetailDto> {
    const detail = await this.inbox.changeStatus(id, dto.status);
    this.gateway.emitConversationStatusChanged(detail);
    return detail;
  }

  // Tambah label ke percakapan, mis. "vip" atau "komplain".
  @Post(':id/labels')
  @HttpCode(200)
  @Permissions('inbox.manage')
  async addLabel(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: AddLabelDto,
    @CurrentUser() user: AuthenticatedUser,
  ): Promise<ConversationLabelDto> {
    const label = await this.inbox.addLabel(id, dto.label, user);
    this.gateway.emitConversationLabelAdded(id, label);
    return label;
  }

  // Tambah catatan internal, hanya terlihat di inbox tim,
  // tidak dikirim ke pelanggan.
  @Post(':id/notes')
  @HttpCode(200)
  @Permissions('inbox.manage')
  async addNote(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: AddNoteDto,
    @CurrentUser() user: AuthenticatedUser,
  ): Promise<ConversationNoteDto> {
    const note = await this.inbox.addNote(id, dto.body, user);
    this.gateway.emitConversationNoteAdded(id, note);
    return note;
  }
}
