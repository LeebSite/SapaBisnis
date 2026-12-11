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
import { CreateFaqDto, ListFaqsQueryDto, UpdateFaqDto } from './dto/faqs.dto';
import { FaqsService } from './faqs.service';
import type { FaqDto } from './faqs.types';

// FAQ toko Tahap 6 v2: endpoint dan permission sama dengan v1.
// Baca untuk Agent, kelola hanya Admin.
@Controller('faqs')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class FaqsController {
  constructor(
    private readonly faqs: FaqsService,
    private readonly gateway: InboxGateway,
  ) {}

  @Get()
  @Permissions('faq.read')
  list(@Query() query: ListFaqsQueryDto): Promise<PagedResult<FaqDto>> {
    return this.faqs.list(query);
  }

  @Get(':id')
  @Permissions('faq.read')
  getById(@Param('id', ParseUUIDPipe) id: string): Promise<FaqDto> {
    return this.faqs.getById(id);
  }

  @Post()
  @Permissions('faq.manage')
  async create(@Body() dto: CreateFaqDto): Promise<FaqDto> {
    const item = await this.faqs.create(dto);
    this.gateway.emitFaqChanged(item);
    return item;
  }

  @Put(':id')
  @Permissions('faq.manage')
  async update(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: UpdateFaqDto,
  ): Promise<FaqDto> {
    const item = await this.faqs.update(id, dto);
    this.gateway.emitFaqChanged(item);
    return item;
  }

  @Delete(':id')
  @HttpCode(204)
  @Permissions('faq.manage')
  async remove(@Param('id', ParseUUIDPipe) id: string): Promise<void> {
    await this.faqs.remove(id);
    this.gateway.emitFaqChanged({ id, deleted: true });
  }
}
