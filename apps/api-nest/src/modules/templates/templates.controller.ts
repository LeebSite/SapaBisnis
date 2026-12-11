import {
  Body,
  Controller,
  Delete,
  Get,
  HttpCode,
  Param,
  ParseUUIDPipe,
  Post,
  Put,
  Query,
  UseGuards,
} from '@nestjs/common';
import { Permissions } from '../auth/decorators/permissions.decorator';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { PermissionsGuard } from '../auth/guards/permissions.guard';
import type { PagedResult } from '../inbox/inbox.types';
import { InboxGateway } from '../whatsapp/inbox.gateway';
import {
  CreateTemplateDto,
  ListTemplatesQueryDto,
  UpdateTemplateDto,
} from './dto/templates.dto';
import { TemplatesService } from './templates.service';
import type { MessageTemplateDto } from './templates.types';

// Template pesan Tahap 6 v2: endpoint dan permission sama dengan
// TemplatesController v1. Baca untuk Agent, kelola hanya Admin.
@Controller('templates')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class TemplatesController {
  constructor(
    private readonly templates: TemplatesService,
    private readonly gateway: InboxGateway,
  ) {}

  @Get()
  @Permissions('templates.read')
  list(
    @Query() query: ListTemplatesQueryDto,
  ): Promise<PagedResult<MessageTemplateDto>> {
    return this.templates.list(query);
  }

  @Get(':id')
  @Permissions('templates.read')
  getById(
    @Param('id', ParseUUIDPipe) id: string,
  ): Promise<MessageTemplateDto> {
    return this.templates.getById(id);
  }

  @Post()
  @Permissions('templates.manage')
  async create(
    @Body() dto: CreateTemplateDto,
  ): Promise<MessageTemplateDto> {
    const item = await this.templates.create(dto);
    this.gateway.emitTemplateChanged(item);
    return item;
  }

  @Put(':id')
  @Permissions('templates.manage')
  async update(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: UpdateTemplateDto,
  ): Promise<MessageTemplateDto> {
    const item = await this.templates.update(id, dto);
    this.gateway.emitTemplateChanged(item);
    return item;
  }

  @Delete(':id')
  @HttpCode(204)
  @Permissions('templates.manage')
  async remove(@Param('id', ParseUUIDPipe) id: string): Promise<void> {
    await this.templates.remove(id);
    this.gateway.emitTemplateChanged({ id, deleted: true });
  }
}
