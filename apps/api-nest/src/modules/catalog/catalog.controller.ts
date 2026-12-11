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
import { CatalogService } from './catalog.service';
import type { CatalogItemDto } from './catalog.types';
import {
  CreateCatalogItemDto,
  ListCatalogQueryDto,
  UpdateCatalogItemDto,
} from './dto/catalog.dto';

// Katalog Tahap 4 v2: endpoint dan permission sama dengan
// CatalogController v1; perubahan disiarkan sebagai CatalogChanged
// (nama event v1: CatalogItemChanged, disiarkan keduanya agar client
// lama dan baru sama-sama menerima).
@Controller('catalog')
@UseGuards(JwtAuthGuard, PermissionsGuard)
export class CatalogController {
  constructor(
    private readonly catalog: CatalogService,
    private readonly gateway: InboxGateway,
  ) {}

  @Get()
  @Permissions('catalog.read')
  list(
    @Query() query: ListCatalogQueryDto,
  ): Promise<PagedResult<CatalogItemDto>> {
    return this.catalog.list(query);
  }

  @Get(':id')
  @Permissions('catalog.read')
  getById(
    @Param('id', ParseUUIDPipe) id: string,
  ): Promise<CatalogItemDto> {
    return this.catalog.getById(id);
  }

  @Post()
  @Permissions('catalog.manage')
  async create(
    @Body() dto: CreateCatalogItemDto,
  ): Promise<CatalogItemDto> {
    const item = await this.catalog.create(dto);
    this.gateway.emitCatalogChanged(item);
    return item;
  }

  @Put(':id')
  @Permissions('catalog.manage')
  async update(
    @Param('id', ParseUUIDPipe) id: string,
    @Body() dto: UpdateCatalogItemDto,
  ): Promise<CatalogItemDto> {
    const item = await this.catalog.update(id, dto);
    this.gateway.emitCatalogChanged(item);
    return item;
  }

  @Delete(':id')
  @HttpCode(204)
  @Permissions('catalog.manage')
  async remove(@Param('id', ParseUUIDPipe) id: string): Promise<void> {
    await this.catalog.remove(id);
    this.gateway.emitCatalogChanged({ id, deleted: true });
  }
}
