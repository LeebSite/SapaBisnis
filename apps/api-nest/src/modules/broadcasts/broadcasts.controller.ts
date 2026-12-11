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
import { Permissions } from '../auth/decorators/permissions.decorator';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { PermissionsGuard } from '../auth/guards/permissions.guard';
import type { PagedResult } from '../inbox/inbox.types';
import { InboxGateway } from '../whatsapp/inbox.gateway';
import { BroadcastsService } from './broadcasts.service';
import type { BroadcastDto } from './broadcasts.types';
import {
  CreateBroadcastDto,
  ListBroadcastsQueryDto,
} from './dto/broadcasts.dto';

// Broadcast Tahap 6 v2: endpoint dan permission sama dengan v1.
// Baca untuk yang punya broadcasts.read, kelola hanya Admin.
@Controller('broadcasts')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class BroadcastsController {
  constructor(
    private readonly broadcasts: BroadcastsService,
    private readonly gateway: InboxGateway,
  ) {}

  @Get()
  @Permissions('broadcasts.read')
  list(
    @Query() query: ListBroadcastsQueryDto,
  ): Promise<PagedResult<BroadcastDto>> {
    return this.broadcasts.list(query);
  }

  @Get(':id')
  @Permissions('broadcasts.read')
  getById(@Param('id', ParseUUIDPipe) id: string): Promise<BroadcastDto> {
    return this.broadcasts.getById(id);
  }

  @Post()
  @Permissions('broadcasts.manage')
  async create(@Body() dto: CreateBroadcastDto): Promise<BroadcastDto> {
    const item = await this.broadcasts.create(dto);
    this.gateway.emitBroadcastChanged(item);
    return item;
  }

  @Post(':id/send')
  @HttpCode(200)
  @Permissions('broadcasts.manage')
  async send(@Param('id', ParseUUIDPipe) id: string): Promise<BroadcastDto> {
    const item = await this.broadcasts.send(id);
    this.gateway.emitBroadcastChanged(item);
    return item;
  }

  @Post(':id/cancel')
  @HttpCode(200)
  @Permissions('broadcasts.manage')
  async cancel(
    @Param('id', ParseUUIDPipe) id: string,
  ): Promise<BroadcastDto> {
    const item = await this.broadcasts.cancel(id);
    this.gateway.emitBroadcastChanged(item);
    return item;
  }
}
